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
    /// A point well inside the area described by <paramref name="paths"/> (even-odd), suitable for labels and anchors.
    /// Candidates are span midpoints on several scan lines, re-centred vertically; the one with the largest
    /// clearance (smaller of horizontal and vertical extent through it) wins.
    /// </summary>
    public static PointD InteriorPoint(IReadOnlyList<IReadOnlyList<PointD>> paths)
    {
        var all = paths.SelectMany(p => p).ToList();
        if (all.Count == 0) return default;
        var minY = all.Min(p => p.Y);
        var maxY = all.Max(p => p.Y);
        PointD best = all[0];
        var bestScore = -1.0;
        const int lines = 15;
        for (var k = 0; k < lines; k++)
        {
            var y = minY + (maxY - minY) * (k + 0.5) / lines;
            var xs = Crossings(paths, y, horizontal: true);
            for (var i = 0; i + 1 < xs.Count; i += 2)
            {
                var x = (xs[i] + xs[i + 1]) / 2;
                if (Span(Crossings(paths, x, horizontal: false), y) is not var (y0, y1)) continue;
                var cy = (y0 + y1) / 2;
                if (Span(Crossings(paths, cy, horizontal: true), x) is not var (x0, x1)) continue;
                var score = Math.Min(x1 - x0, y1 - y0);
                if (score > bestScore + 1e-6)
                {
                    bestScore = score;
                    best = new PointD((x0 + x1) / 2, cy);
                }
            }
        }
        return best;
    }

    /// <summary>Sorted crossings of a horizontal (y = c) or vertical (x = c) line with all path edges.</summary>
    private static List<double> Crossings(IReadOnlyList<IReadOnlyList<PointD>> paths, double c, bool horizontal)
    {
        var result = new List<double>();
        foreach (var path in paths)
        {
            for (int i = 0, j = path.Count - 1; i < path.Count; j = i++)
            {
                var (a, b) = (path[i], path[j]);
                var (ac, bc, ao, bo) = horizontal ? (a.Y, b.Y, a.X, b.X) : (a.X, b.X, a.Y, b.Y);
                if ((ac > c) != (bc > c)) result.Add(ao + (c - ac) * (bo - ao) / (bc - ac));
            }
        }
        result.Sort();
        return result;
    }

    /// <summary>The inside interval (even-odd) containing <paramref name="v"/>, if any.</summary>
    private static (double, double)? Span(List<double> crossings, double v)
    {
        for (var i = 0; i + 1 < crossings.Count; i += 2)
            if (crossings[i] <= v && v <= crossings[i + 1]) return (crossings[i], crossings[i + 1]);
        return null;
    }
}
