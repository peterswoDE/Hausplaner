using Hausplaner.Core.Model;

namespace Hausplaner.Core.Geometry;

/// <summary>
/// Restores the wall graph invariants of docs/03-datenmodell.md after an edit:
/// no two nodes at the same position, no zero-length or duplicate walls,
/// walls meet only at nodes (T-junctions and crossings are split), no orphan nodes.
/// </summary>
internal static class WallGraph
{
    /// <summary>A node closer than this to a wall's axis is treated as lying on it (covers 1 mm rounding).</summary>
    public const double OnWallTolerance = 1.0;

    public static void Normalize(Level level)
    {
        for (var pass = 0; pass < 1000; pass++)
        {
            var changed = MergeCoincidentNodes(level);
            changed |= RemoveDegenerateAndDuplicateWalls(level);
            changed |= SplitWallsAtNodes(level);
            changed |= AddNodesAtCrossings(level);
            if (!changed) break;
        }
        level.NodeList.RemoveAll(n => !level.WallList.Exists(w => w.Touches(n.Id)));
    }

    private static bool MergeCoincidentNodes(Level level)
    {
        var keeper = new Dictionary<Point2, string>();
        var remap = new Dictionary<string, string>();
        foreach (var node in level.NodeList)
        {
            if (keeper.TryGetValue(node.Position, out var keep)) remap[node.Id] = keep;
            else keeper[node.Position] = node.Id;
        }
        if (remap.Count == 0) return false;

        level.NodeList.RemoveAll(n => remap.ContainsKey(n.Id));
        var walls = level.WallList;
        for (var i = 0; i < walls.Count; i++)
        {
            var w = walls[i];
            walls[i] = w with { A = remap.GetValueOrDefault(w.A, w.A), B = remap.GetValueOrDefault(w.B, w.B) };
        }
        return true;
    }

    private static bool RemoveDegenerateAndDuplicateWalls(Level level)
    {
        var seen = new HashSet<(string, string)>();
        var removed = level.WallList.RemoveAll(w =>
        {
            if (w.A == w.B) return true;
            var key = string.CompareOrdinal(w.A, w.B) < 0 ? (w.A, w.B) : (w.B, w.A);
            return !seen.Add(key);
        });
        return removed > 0;
    }

    private static bool SplitWallsAtNodes(Level level)
    {
        var changed = false;
        var walls = level.WallList;
        for (var i = 0; i < walls.Count; i++)
        {
            while (true)
            {
                var w = walls[i];
                var a = level.GetNode(w.A).Position.ToPointD();
                var b = level.GetNode(w.B).Position.ToPointD();
                var splitAt = FindNodeOnInterior(level, w, a, b);
                if (splitAt is null) break;

                walls[i] = w with { B = splitAt.Id };
                walls.Add(w with { Id = level.NewId("w"), A = splitAt.Id });
                changed = true;
            }
        }
        return changed;
    }

    private static WallNode? FindNodeOnInterior(Level level, Wall w, PointD a, PointD b)
    {
        WallNode? best = null;
        var bestT = double.MaxValue;
        foreach (var n in level.NodeList)
        {
            if (n.Id == w.A || n.Id == w.B) continue;
            var p = n.Position.ToPointD();
            var t = SegmentMath.ProjectParameter(p, a, b);
            if (t <= 0 || t >= 1) continue;
            if (SegmentMath.DistanceToSegment(p, a, b) > OnWallTolerance) continue;
            if (t < bestT) { bestT = t; best = n; }
        }
        return best;
    }

    private static bool AddNodesAtCrossings(Level level)
    {
        var walls = level.WallList;
        for (var i = 0; i < walls.Count; i++)
        {
            for (var j = i + 1; j < walls.Count; j++)
            {
                var w1 = walls[i];
                var w2 = walls[j];
                if (w1.Touches(w2.A) || w1.Touches(w2.B)) continue;

                var a = level.GetNode(w1.A).Position;
                var b = level.GetNode(w1.B).Position;
                var c = level.GetNode(w2.A).Position;
                var d = level.GetNode(w2.B).Position;
                if (!SegmentMath.ProperlyIntersect(a, b, c, d)) continue;

                var p = Point2.Round(SegmentMath.IntersectionPoint(a, b, c, d));
                if (level.NodeList.Exists(n => n.Position == p)) continue; // splitting at that node happens via SplitWallsAtNodes
                level.NodeList.Add(new WallNode(level.NewId("n"), p.X, p.Y));
                return true;
            }
        }
        return false;
    }
}
