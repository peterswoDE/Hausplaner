using Hausplaner.Core.Model;

namespace Hausplaner.Core.Geometry;

/// <summary>Picking of nodes and walls under the cursor.</summary>
public static class HitTest
{
    public static WallNode? NodeAt(Level level, PointD p, double tolerance)
    {
        WallNode? best = null;
        var bestDist = tolerance;
        foreach (var n in level.Nodes)
        {
            var d = PointD.Distance(n.Position.ToPointD(), p);
            if (d <= bestDist) { bestDist = d; best = n; }
        }
        return best;
    }

    /// <summary>Pipe whose line (or downpipe point) lies within the tolerance; the closest wins.</summary>
    public static Pipe? PipeAt(Level level, PointD p, double tolerance)
    {
        Pipe? best = null;
        var bestDist = tolerance;
        foreach (var pipe in level.Pipes)
        {
            var d = pipe.IsRiser
                ? PointD.Distance(p, pipe.Path[0].ToPointD())
                : Enumerable.Range(1, pipe.Path.Count - 1)
                    .Min(i => SegmentMath.DistanceToSegment(p, pipe.Path[i - 1].ToPointD(), pipe.Path[i].ToPointD()));
            if (d <= bestDist) { bestDist = d; best = pipe; }
        }
        return best;
    }

    /// <summary>Wall whose body (plus tolerance) contains the point; the closest centre line wins.</summary>
    public static Wall? WallAt(Level level, PointD p, double tolerance)
    {
        Wall? best = null;
        var bestDist = double.MaxValue;
        foreach (var w in level.Walls)
        {
            var a = level.GetNode(w.A).Position.ToPointD();
            var b = level.GetNode(w.B).Position.ToPointD();
            var shift = (b - a).Normalized().Left * w.CenterOffset;
            var d = SegmentMath.DistanceToSegment(p, a + shift, b + shift);
            if (d <= w.Thickness / 2.0 + tolerance && d < bestDist) { bestDist = d; best = w; }
        }
        return best;
    }
}
