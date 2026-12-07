namespace Hausplaner.Core.Export;

/// <summary>Depth image ready for a 16-bit PNG: near = white, far = black, background (sky) = black.</summary>
public sealed record DepthImage(int Width, int Height, ushort[] Pixels, double Near, double Far);

public static class DepthMap
{
    /// <summary>
    /// Normalises camera distances (metres) linearly between the nearest and farthest visible surface.
    /// Values that are not finite, ≤ 0 or ≥ <paramref name="background"/> count as background.
    /// <paramref name="farLimit"/> caps the range (e.g. at the far side of the house), so distant terrain does not
    /// squeeze the house into a few grey levels; surfaces beyond it become black.
    /// </summary>
    public static DepthImage Encode(ReadOnlySpan<float> distances, int width, int height, double background, double? farLimit = null)
    {
        if (distances.Length != width * height) throw new ArgumentException("Pixelanzahl passt nicht zur Bildgröße.", nameof(distances));
        double near = double.MaxValue, far = double.MinValue;
        foreach (var d in distances)
        {
            if (!IsSurface(d, background)) continue;
            near = Math.Min(near, d);
            far = Math.Max(far, d);
        }
        var pixels = new ushort[distances.Length];
        if (near > far) return new DepthImage(width, height, pixels, 0, 0); // nothing visible
        if (farLimit is { } limit && limit > near) far = Math.Min(far, limit);
        var range = far - near;
        for (var i = 0; i < distances.Length; i++)
        {
            var d = distances[i];
            if (!IsSurface(d, background)) continue;
            pixels[i] = range <= 0 ? ushort.MaxValue : (ushort)Math.Round(Math.Max(far - d, 0) / range * ushort.MaxValue);
        }
        return new DepthImage(width, height, pixels, near, far);
    }

    private static bool IsSurface(float d, double background) => float.IsFinite(d) && d > 0 && d < background;
}
