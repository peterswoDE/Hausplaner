using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using Hausplaner.Core.Export;
using Hausplaner.Core.Geometry;
using Xunit;

namespace Hausplaner.Core.Tests.Export;

public class PlanPageTests
{
    [Fact]
    public void SmallHouse_FitsA4LandscapeAt1To100()
    {
        var page = PlanPage.Fit(new PointD(0, 0), new PointD(12000, 9000));
        Assert.True(page.Landscape);
        Assert.Equal(100, page.ScaleDenominator);
        Assert.Equal(3508, page.PixelWidth);
        Assert.Equal(2480, page.PixelHeight);
    }

    [Fact]
    public void SingleRoom_Uses1To50()
    {
        var page = PlanPage.Fit(new PointD(0, 0), new PointD(5000, 4000));
        Assert.Equal(50, page.ScaleDenominator);
    }

    [Fact]
    public void TallPlan_UsesPortrait()
    {
        var page = PlanPage.Fit(new PointD(0, 0), new PointD(9000, 20000));
        Assert.False(page.Landscape);
        Assert.Equal(100, page.ScaleDenominator);
    }

    [Fact]
    public void LargePlan_FallsBackToSmallerScale()
    {
        var page = PlanPage.Fit(new PointD(0, 0), new PointD(40000, 25000));
        Assert.Equal(200, page.ScaleDenominator);
    }

    [Fact]
    public void ToPixel_KeepsScaleAndCentresContent()
    {
        var page = PlanPage.Fit(new PointD(0, 0), new PointD(10000, 8000));
        var a = page.ToPixel(new PointD(0, 0));
        var b = page.ToPixel(new PointD(1000, 1000));
        Assert.Equal(50, page.ScaleDenominator);
        // 1 m at 1:50 = 20 mm on paper = 300/25.4*20 px.
        Assert.Equal(600 / 2.54, b.X - a.X, 6);
        Assert.Equal(-600 / 2.54, b.Y - a.Y, 6); // model Y up, pixel Y down
        var centre = page.ToPixel(new PointD(5000, 4000));
        var area = page.DrawingArea;
        Assert.Equal((area.X + area.Width / 2) * page.PixelsPerPaperMm, centre.X, 6);
    }

    [Theory]
    [InlineData(50, 2000)]
    [InlineData(100, 5000)]
    [InlineData(200, 10000)]
    public void ScaleBar_IsRoundLength(int scale, int expected)
    {
        var page = new PlanPage(297, 210, scale, 300, new PointD(0, 0));
        Assert.Equal(expected, page.ScaleBarModelMm());
    }
}

public class PngWriterTests
{
    [Fact]
    public void Gray16_RoundTrips()
    {
        ushort[] pixels = [0, 1, 256, 65535, 4660, 22136];
        var stream = new MemoryStream();
        PngWriter.WriteGray16(stream, 3, 2, pixels);
        var bytes = stream.ToArray();

        Assert.Equal(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }, bytes[..8]);
        var chunks = ReadChunks(bytes);
        Assert.Equal(["IHDR", "IDAT", "IEND"], chunks.Select(c => c.Type));
        var ihdr = chunks[0].Data;
        Assert.Equal(3, BinaryPrimitives.ReadInt32BigEndian(ihdr));
        Assert.Equal(2, BinaryPrimitives.ReadInt32BigEndian(ihdr.AsSpan(4)));
        Assert.Equal(16, ihdr[8]);
        Assert.Equal(0, ihdr[9]);

        var raw = Inflate(chunks[1].Data);
        Assert.Equal(2 * (1 + 3 * 2), raw.Length);
        var decoded = new List<ushort>();
        for (var y = 0; y < 2; y++)
        {
            Assert.Equal(0, raw[y * 7]); // filter: none
            for (var x = 0; x < 3; x++) decoded.Add(BinaryPrimitives.ReadUInt16BigEndian(raw.AsSpan(y * 7 + 1 + x * 2)));
        }
        Assert.Equal(pixels, decoded);
    }

    [Fact]
    public void Crc_MatchesKnownValue()
    {
        Assert.Equal(0xCBF43926u, Crc32.Compute(Encoding.ASCII.GetBytes("123456789")));
        Assert.Equal(0xAE426082u, Crc32.Compute(Encoding.ASCII.GetBytes("IEND")));
    }

    [Fact]
    public void WrongPixelCount_Throws() =>
        Assert.Throws<ArgumentException>(() => PngWriter.WriteGray16(new MemoryStream(), 2, 2, new ushort[3]));

    private static List<(string Type, byte[] Data)> ReadChunks(byte[] bytes)
    {
        var result = new List<(string, byte[])>();
        var pos = 8;
        while (pos < bytes.Length)
        {
            var length = BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(pos));
            var type = Encoding.ASCII.GetString(bytes, pos + 4, 4);
            var data = bytes[(pos + 8)..(pos + 8 + length)];
            var crc = BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(pos + 8 + length));
            Assert.Equal(Crc32.Compute(bytes.AsSpan(pos + 4, 4 + length)), crc);
            result.Add((type, data));
            pos += 12 + length;
        }
        return result;
    }

    internal static byte[] Inflate(byte[] data)
    {
        using var z = new ZLibStream(new MemoryStream(data), CompressionMode.Decompress);
        var output = new MemoryStream();
        z.CopyTo(output);
        return output.ToArray();
    }
}

public class PdfWriterTests
{
    [Fact]
    public void ImagePage_HasValidStructure()
    {
        var rgb = new byte[4 * 2 * 3];
        for (var i = 0; i < rgb.Length; i++) rgb[i] = (byte)(i * 10);
        var stream = new MemoryStream();
        PdfWriter.WriteImagePage(stream, 841.89, 595.276, 4, 2, rgb, "Grundriss Erdgeschoß");
        var bytes = stream.ToArray();
        var text = Encoding.Latin1.GetString(bytes);

        Assert.StartsWith("%PDF-1.4", text);
        Assert.EndsWith("%%EOF\n", text);
        Assert.Contains("/MediaBox [0 0 841.89 595.276]", text);
        Assert.Contains("/Width 4 /Height 2", text);

        // startxref points at the xref table, and every entry points at its object.
        var startxref = int.Parse(Regex.Match(text, @"startxref\n(\d+)").Groups[1].Value);
        Assert.StartsWith("xref", text[startxref..]);
        var entries = Regex.Matches(text[startxref..], @"(\d{10}) 00000 n").Select(m => int.Parse(m.Groups[1].Value)).ToList();
        Assert.Equal(6, entries.Count);
        for (var i = 0; i < entries.Count; i++) Assert.StartsWith($"{i + 1} 0 obj", text[entries[i]..]);

        // The image stream inflates back to the pixels.
        var image = Regex.Match(text, @"/Subtype /Image[^>]*/Length (\d+) >>\nstream\n");
        var length = int.Parse(image.Groups[1].Value);
        var start = image.Index + image.Length;
        Assert.Equal(rgb, PngWriterTests.Inflate(bytes[start..(start + length)]));

        // Title with umlaut as UTF-16BE.
        Assert.Contains("/Title <FEFF" + Convert.ToHexString(Encoding.BigEndianUnicode.GetBytes("Grundriss Erdgeschoß")) + ">", text);
    }
}

public class DepthMapTests
{
    [Fact]
    public void Encode_NearIsWhite_FarIsBlack_BackgroundIsBlack()
    {
        float[] d = [2f, 4f, 3f, float.PositiveInfinity, 1000f, 0f];
        var image = DepthMap.Encode(d, 3, 2, background: 400);
        Assert.Equal(2, image.Near);
        Assert.Equal(4, image.Far);
        Assert.Equal(new ushort[] { 65535, 0, 32768, 0, 0, 0 }, image.Pixels);
    }

    [Fact]
    public void Encode_FarLimit_ClampsDistantSurfacesToBlack()
    {
        var image = DepthMap.Encode([2f, 4f, 30f], 3, 1, background: 400, farLimit: 4);
        Assert.Equal(4, image.Far);
        Assert.Equal(new ushort[] { 65535, 0, 0 }, image.Pixels);
    }

    [Fact]
    public void Encode_SingleDistance_IsWhite()
    {
        var image = DepthMap.Encode([5f, 5f], 2, 1, 100);
        Assert.All(image.Pixels, p => Assert.Equal(ushort.MaxValue, p));
    }

    [Fact]
    public void Encode_NothingVisible_IsBlack()
    {
        var image = DepthMap.Encode([float.NaN, 500f], 2, 1, 100);
        Assert.All(image.Pixels, p => Assert.Equal(0, p));
    }

    [Fact]
    public void Camera_RoundTripsAsJson()
    {
        var camera = new RenderCamera([1, 2, 3], [0, 0, 0], 55, 1920, 1080, 2.5, 30);
        var json = camera.ToJson();
        Assert.Contains("\"fovYDegrees\": 55", json);
        var back = RenderCamera.FromJson(json);
        Assert.Equal(camera.Position, back.Position);
        Assert.Equal(30, back.DepthFar);
        Assert.DoesNotContain("depthNear", new RenderCamera([0, 0, 0], [0, 0, 0], 55, 1, 1).ToJson());
    }
}
