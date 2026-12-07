using Hausplaner.Core.Model;

namespace Hausplaner.Core.Geometry;

/// <summary>
/// Computes the footprint polygon of every wall with clean joints: at each node the walls are sorted by angle and
/// neighbouring wall sides are mitred (2 walls: miter, 3+: the union of the polygons gives clean T/X joints).
/// Free ends are cut square. Where three or more walls meet (or a miter falls back), a hub polygon fills the
/// joint, so T- and X-junctions look like one solid wall body.
/// </summary>
/// <param name="Walls">Wall id → counter-clockwise polygon (4 corners) in mm.</param>
/// <param name="Hubs">Node id → counter-clockwise joint polygon; drawn/meshed together with the walls.</param>
public sealed record WallFootprint(IReadOnlyDictionary<string, PointD[]> Walls, IReadOnlyDictionary<string, PointD[]> Hubs);

/// <summary>Computes <see cref="WallFootprint"/>s.</summary>
public static class WallOutlines
{
    /// <summary>Miters longer than this multiple of the half thickness fall back to a square cut.</summary>
    private const double MiterLimit = 4.0;

    public static WallFootprint Compute(Level level)
    {
        var positions = level.Nodes.ToDictionary(n => n.Id, n => n.Position.ToPointD());
        var ends = new Dictionary<string, List<WallEnd>>();
        foreach (var w in level.Walls)
        {
            var a = positions[w.A];
            var b = positions[w.B];
            var d = (b - a).Normalized();
            Add(ends, w.A, new WallEnd(w, AtA: true, d, w.LeftExtent, w.RightExtent));
            Add(ends, w.B, new WallEnd(w, AtA: false, d * -1, w.RightExtent, w.LeftExtent));
        }

        // (wall id, at A) → corners on the left/right side of the outgoing direction
        var corners = new Dictionary<(string, bool), (PointD Left, PointD Right)>();
        var hubs = new Dictionary<string, PointD[]>();
        foreach (var (nodeId, list) in ends)
        {
            var p = positions[nodeId];
            list.Sort((x, y) => Math.Atan2(x.Dir.Y, x.Dir.X).CompareTo(Math.Atan2(y.Dir.Y, y.Dir.X)));
            var left = new PointD[list.Count];
            var right = new PointD[list.Count];
            for (var i = 0; i < list.Count; i++)
            {
                left[i] = p + list[i].Dir.Left * list[i].LeftHalf;
                right[i] = p + list[i].Dir.Right * list[i].RightHalf;
            }
            if (list.Count > 1)
            {
                for (var i = 0; i < list.Count; i++)
                {
                    var cur = list[i];
                    var j = (i + 1) % list.Count;
                    var next = list[j];
                    var corner = SegmentMath.IntersectLines(left[i], cur.Dir, p + next.Dir.Right * next.RightHalf, next.Dir);
                    var limit = MiterLimit * Math.Max(cur.Wall.Thickness, next.Wall.Thickness) / 2;
                    if (corner is { } c && PointD.Distance(c, p) <= limit)
                    {
                        left[i] = c;
                        right[j] = c;
                    }
                }
            }
            for (var i = 0; i < list.Count; i++)
                corners[(list[i].Wall.Id, list[i].AtA)] = (left[i], right[i]);

            if (list.Count > 1 && Hub(right, left) is { } hub) hubs[nodeId] = hub;
        }

        var result = new Dictionary<string, PointD[]>();
        foreach (var w in level.Walls)
        {
            var atA = corners[(w.Id, true)];
            var atB = corners[(w.Id, false)];
            result[w.Id] = [atA.Right, atB.Left, atB.Right, atA.Left];
        }
        return new WallFootprint(result, hubs);
    }

    /// <summary>Polygon through all wall corners around a node (right, left of each wall in angle order = CCW).</summary>
    private static PointD[]? Hub(PointD[] right, PointD[] left)
    {
        var points = new List<PointD>();
        for (var i = 0; i < right.Length; i++)
        {
            foreach (var p in new[] { right[i], left[i] })
                if (points.Count == 0 || PointD.Distance(points[^1], p) > 1e-6) points.Add(p);
        }
        if (points.Count > 1 && PointD.Distance(points[0], points[^1]) <= 1e-6) points.RemoveAt(points.Count - 1);
        if (points.Count < 3) return null;

        double area = 0;
        for (var i = 0; i < points.Count; i++) area += PointD.Cross(points[i], points[(i + 1) % points.Count]);
        return area > 1e-6 ? points.ToArray() : null;
    }

    private static void Add(Dictionary<string, List<WallEnd>> ends, string nodeId, WallEnd end)
    {
        if (!ends.TryGetValue(nodeId, out var list)) ends[nodeId] = list = new List<WallEnd>();
        list.Add(end);
    }

    /// <summary>A wall leaving a node in <see cref="Dir"/>, with its body's extent left and right of that direction.</summary>
    private sealed record WallEnd(Wall Wall, bool AtA, PointD Dir, double LeftHalf, double RightHalf);
}
