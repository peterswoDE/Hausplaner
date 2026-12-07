namespace Hausplaner.Core.Geometry;

/// <summary>Polygon helpers. Polygons are closed implicitly (last point connects to the first).</summary>
public static class Polygons
{
    /// <summary>Signed area (positive = counter-clockwise, Y up).</summary>
    public static double SignedArea(IReadOnlyList<PointD> polygon)
    {
        double sum = 0;
        for (var i = 0; i < polygon.Count; i++) sum += PointD.Cross(polygon[i], polygon[(i + 1) % polygon.Count]);
        return sum / 2;
    }

    /// <summary>Twice the signed area, exact for integer polygons.</summary>
    public static long SignedArea2(IReadOnlyList<Point2> polygon)
    {
        long sum = 0;
        for (var i = 0; i < polygon.Count; i++) sum += Point2.Cross(polygon[i], polygon[(i + 1) % polygon.Count]);
        return sum;
    }

    /// <summary>Even-odd point test over one or more paths (outer boundaries and holes).</summary>
    public static bool Contains(IEnumerable<IReadOnlyList<PointD>> paths, PointD p)
    {
        var inside = false;
        foreach (var path in paths)
        {
            for (int i = 0, j = path.Count - 1; i < path.Count; j = i++)
            {
                var a = path[i];
                var b = path[j];
                if ((a.Y > p.Y) != (b.Y > p.Y) && p.X < (b.X - a.X) * (p.Y - a.Y) / (b.Y - a.Y) + a.X)
                    inside = !inside;
            }
        }
        return inside;
    }

    public static bool Contains(IReadOnlyList<PointD> polygon, PointD p) => Contains([polygon], p);

    /// <summary>
    /// A point well inside the area described by <paramref name="paths"/> (even-odd), suitable for labels and anchors:
    /// the middle of the widest horizontal span over several scan lines.
    /// </summary>
    public static PointD InteriorPoint(IReadOnlyList<IReadOnlyList<PointD>> paths)
    {
        var all = paths.SelectMany(p => p).ToList();
        if (all.Count == 0) return default;
        var minY = all.Min(p => p.Y);
        var maxY = all.Max(p => p.Y);
        PointD best = all[0];
        var bestWidth = -1.0;
        const int lines = 15;
        for (var k = 1; k <= lines; k++)
        {
            // Scan lines symmetric around the middle first, so symmetric shapes get a centred label.
            var t = 0.5 + (k % 2 == 0 ? 1 : -1) * (k / 2) / (double)(lines + 1);
            var y = minY + (maxY - minY) * t;
            var xs = new List<double>();
            foreach (var path in paths)
            {
                for (int i = 0, j = path.Count - 1; i < path.Count; j = i++)
                {
                    var a = path[i];
                    var b = path[j];
                    if ((a.Y > y) != (b.Y > y)) xs.Add(a.X + (y - a.Y) * (b.X - a.X) / (b.Y - a.Y));
                }
            }
            xs.Sort();
            for (var i = 0; i + 1 < xs.Count; i += 2)
            {
                var width = xs[i + 1] - xs[i];
                if (width > bestWidth * 1.05) // prefer earlier (more central) lines on near ties
                {
                    bestWidth = width;
                    best = new PointD((xs[i] + xs[i + 1]) / 2, y);
                }
            }
        }
        return best;
    }
}
