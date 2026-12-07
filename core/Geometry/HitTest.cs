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

    /// <summary>Wall whose body (axis ± half thickness, plus tolerance) contains the point; the closest axis wins.</summary>
    public static Wall? WallAt(Level level, PointD p, double tolerance)
    {
        Wall? best = null;
        var bestDist = double.MaxValue;
        foreach (var w in level.Walls)
        {
            var a = level.GetNode(w.A).Position.ToPointD();
            var b = level.GetNode(w.B).Position.ToPointD();
            var d = SegmentMath.DistanceToSegment(p, a, b);
            if (d <= w.Thickness / 2.0 + tolerance && d < bestDist) { bestDist = d; best = w; }
        }
        return best;
    }
}
