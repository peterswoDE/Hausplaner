using System.Globalization;
using System.IO.Compression;
using System.Text;

namespace Hausplaner.Core.Export;

/// <summary>
/// Writes a one-page PDF that shows an RGB bitmap across the whole page (floor plan export).
/// Hand-written on purpose: Godot has no PDF output and the page needs nothing else.
/// </summary>
public static class PdfWriter
{
    /// <param name="rgb">Width × height × 3 bytes, rows top to bottom.</param>
    public static void WriteImagePage(Stream output, double widthPt, double heightPt, int width, int height, ReadOnlySpan<byte> rgb, string? title = null)
    {
        if (width <= 0 || height <= 0) throw new ArgumentOutOfRangeException(nameof(width), "Bildgröße muss positiv sein.");
        if (rgb.Length != width * height * 3) throw new ArgumentException("Pixelanzahl passt nicht zur Bildgröße.", nameof(rgb));

        byte[] image;
        using (var buffer = new MemoryStream())
        {
            using (var z = new ZLibStream(buffer, CompressionLevel.Optimal, leaveOpen: true)) z.Write(rgb);
            image = buffer.ToArray();
        }

        var w = Num(widthPt);
        var h = Num(heightPt);
        var content = Encoding.ASCII.GetBytes($"q {w} 0 0 {h} 0 0 cm /Im0 Do Q\n");

        var offsets = new List<long>();
        var pdf = new MemoryStream();
        void Ascii(string s) => pdf.Write(Encoding.ASCII.GetBytes(s));
        void Begin() { offsets.Add(pdf.Position); Ascii($"{offsets.Count} 0 obj\n"); }

        Ascii("%PDF-1.4\n");
        pdf.Write([(byte)'%', 0xE2, 0xE3, 0xCF, 0xD3, (byte)'\n']); // marks the file as binary
        Begin(); Ascii("<< /Type /Catalog /Pages 2 0 R >>\nendobj\n");
        Begin(); Ascii("<< /Type /Pages /Kids [3 0 R] /Count 1 >>\nendobj\n");
        Begin(); Ascii($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {w} {h}] /Resources << /XObject << /Im0 5 0 R >> >> /Contents 4 0 R >>\nendobj\n");
        Begin(); Ascii($"<< /Length {content.Length} >>\nstream\n"); pdf.Write(content); Ascii("endstream\nendobj\n");
        Begin();
        Ascii($"<< /Type /XObject /Subtype /Image /Width {width} /Height {height} /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /FlateDecode /Length {image.Length} >>\nstream\n");
        pdf.Write(image);
        Ascii("\nendstream\nendobj\n");
        Begin(); Ascii($"<< /Producer {Text("Hausplaner")}{(title is null ? "" : $" /Title {Text(title)}")} >>\nendobj\n");

        var xref = pdf.Position;
        Ascii($"xref\n0 {offsets.Count + 1}\n0000000000 65535 f \n");
        foreach (var offset in offsets) Ascii($"{offset:D10} 00000 n \n");
        Ascii($"trailer\n<< /Size {offsets.Count + 1} /Root 1 0 R /Info {offsets.Count} 0 R >>\nstartxref\n{xref}\n%%EOF\n");
        pdf.Position = 0;
        pdf.CopyTo(output);
    }

    public static void WriteImagePage(string path, double widthPt, double heightPt, int width, int height, ReadOnlySpan<byte> rgb, string? title = null)
    {
        using var file = File.Create(path);
        WriteImagePage(file, widthPt, heightPt, width, height, rgb, title);
    }

    private static string Num(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);

    /// <summary>Text string as UTF-16BE hex with byte order mark, so umlauts survive.</summary>
    private static string Text(string s) =>
        "<FEFF" + Convert.ToHexString(Encoding.BigEndianUnicode.GetBytes(s)) + ">";
}
