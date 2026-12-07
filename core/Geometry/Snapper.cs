using Hausplaner.Core.Model;

namespace Hausplaner.Core.Geometry;

public enum SnapKind { None, Grid, Node, WallMidpoint, Wall, Angle, AngleOnWall }

/// <param name="Point">Snapped model point.</param>
/// <param name="Kind">What was snapped to (for the marker in the UI).</param>
/// <param name="GuideFrom">For angle snaps: start of the guide line.</param>
public readonly record struct SnapResult(Point2 Point, SnapKind Kind, Point2? GuideFrom = null);

/// <param name="GridSize">Grid step in mm (100 by default, 10 with Alt).</param>
/// <param name="Tolerance">Capture radius in mm (the UI converts a pixel radius).</param>
/// <param name="AngleSnap">Snap to 0/45/90° relative to the previous point.</param>
public sealed record SnapOptions(int GridSize = 100, double Tolerance = 150, bool AngleSnap = true);

/// <summary>
/// Snapping for drawing tools. Priority: node, wall midpoint, angle ray on a wall, wall, angle ray, grid.
/// </summary>
public static class Snapper
{
    public static SnapResult Snap(
        Level level, PointD cursor, Point2? from, SnapOptions options, IReadOnlySet<string>? excludeNodes = null)
    {
        bool Excluded(string nodeId) => excludeNodes?.Contains(nodeId) == true;
        var tol = options.Tolerance;

        // 1. Nodes
        WallNode? bestNode = null;
        var bestDist = tol;
        foreach (var n in level.Nodes)
        {
            if (Excluded(n.Id)) continue;
            var dist = PointD.Distance(n.Position.ToPointD(), cursor);
            if (dist <= bestDist) { bestDist = dist; bestNode = n; }
        }
        if (bestNode is not null) return new SnapResult(bestNode.Position, SnapKind.Node);

        var walls = level.Walls
            .Where(w => !Excluded(w.A) && !Excluded(w.B))
            .Select(w => (Wall: w, A: level.GetNode(w.A).Position.ToPointD(), B: level.GetNode(w.B).Position.ToPointD()))
            .ToList();

        // 2. Wall midpoints
        foreach (var (_, a, b) in walls)
        {
            var mid = (a + b) * 0.5;
            if (PointD.Distance(mid, cursor) <= tol * 0.75) return new SnapResult(Point2.Round(mid), SnapKind.WallMidpoint);
        }

        // 3. Angle ray from the previous point
        (PointD Origin, PointD Dir)? ray = null;
        if (from is { } f && options.AngleSnap)
        {
            var origin = f.ToPointD();
            var v = cursor - origin;
            if (v.Length > tol)
            {
                var step = Math.PI / 4;
                var angle = Math.Round(Math.Atan2(v.Y, v.X) / step) * step;
                var dir = new PointD(Math.Cos(angle), Math.Sin(angle));
                var along = PointD.Dot(v, dir);
                var off = Math.Abs(PointD.Cross(dir, v));
                if (along > 0 && off <= tol) ray = (origin, dir);
            }
        }

        // 4. Walls (with the angle ray: the exact crossing of ray and wall)
        (PointD P, double D)? bestOnWall = null;
        foreach (var (_, a, b) in walls)
        {
            var c = SegmentMath.ClosestPoint(cursor, a, b);
            var d = PointD.Distance(c, cursor);
            if (d <= tol && (bestOnWall is null || d < bestOnWall.Value.D)) bestOnWall = (c, d);

            if (ray is { } r && SegmentMath.IntersectLines(r.Origin, r.Dir, a, b - a) is { } x)
            {
                var t = SegmentMath.ProjectParameter(x, a, b);
                if (t >= 0 && t <= 1 && PointD.Distance(x, cursor) <= tol && PointD.Dot(x - r.Origin, r.Dir) > 0)
                    return new SnapResult(Point2.Round(x), SnapKind.AngleOnWall, from);
            }
        }
        if (bestOnWall is { } onWall) return new SnapResult(Point2.Round(onWall.P), SnapKind.Wall);

        // 5. Angle ray with length on the grid
        if (ray is { } ar)
        {
            var len = Math.Round(PointD.Dot(cursor - ar.Origin, ar.Dir) / options.GridSize) * options.GridSize;
            if (len > 0) return new SnapResult(Point2.Round(ar.Origin + ar.Dir * len), SnapKind.Angle, from);
        }

        // 6. Grid
        var g = options.GridSize;
        return new SnapResult(
            new Point2((int)(Math.Round(cursor.X / g) * g), (int)(Math.Round(cursor.Y / g) * g)), SnapKind.Grid);
    }
}
