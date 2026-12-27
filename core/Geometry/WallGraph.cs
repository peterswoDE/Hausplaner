using Hausplaner.Core.Model;

namespace Hausplaner.Core.Geometry;

/// <summary>
/// Restores the wall graph invariants of docs/03-datenmodell.md after an edit:
/// no two nodes at the same position, no zero-length or duplicate walls,
/// walls meet only at nodes (T-junctions and crossings are split), no orphan nodes.
/// Openings follow their wall: into the split piece that holds their centre, onto the surviving duplicate,
/// and they are removed with their wall; offsets are clamped to the wall length.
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
        CleanUpOpenings(level);
    }

    /// <summary>
    /// Joins two walls that meet in a node with no other wall when they are collinear and alike (thickness, height,
    /// load-bearing, to roof). Openings move onto the joined wall. Used when copying walls into a new storey and after
    /// deleting a wall that split another one (T-junction); <paramref name="onlyNodes"/> limits it to those nodes.
    /// </summary>
    internal static void MergeCollinear(Level level, IReadOnlySet<string>? onlyNodes = null)
    {
        var merged = true;
        while (merged)
        {
            merged = false;
            foreach (var node in level.NodeList.ToList())
            {
                if (onlyNodes is not null && !onlyNodes.Contains(node.Id)) continue;
                var walls = level.WallsAt(node.Id).ToList();
                if (walls.Count != 2) continue;
                var (w1, w2) = (walls[0], walls[1]);
                if (w1.Thickness != w2.Thickness || w1.Height != w2.Height || w1.LoadBearing != w2.LoadBearing || w1.ToRoof != w2.ToRoof
                    || w1.Locked != w2.Locked || w1.Material != w2.Material) continue;
                // Alignment seen along the joined wall (a → node → b) must match.
                var align = w1.A == w1.Other(node.Id) ? w1.Align : Wall.Reverse(w1.Align);
                if (align != (w2.A == node.Id ? w2.Align : Wall.Reverse(w2.Align))) continue;
                var bias = w1.A == w1.Other(node.Id) ? w1.Bias : -w1.Bias;
                if (bias != (w2.A == node.Id ? w2.Bias : -w2.Bias)) continue;
                var a = level.GetNode(w1.Other(node.Id)).Position;
                var b = level.GetNode(w2.Other(node.Id)).Position;
                if (Point2.Cross(node.Position - a, b - node.Position) != 0 || Point2.Dot(node.Position - a, b - node.Position) <= 0) continue;
                // The joined wall runs a → node → b. Openings keep their place; a reversed piece flips their sides.
                var length1 = Length(level, w1);
                var length2 = Length(level, w2);
                var openings = level.OpeningList;
                for (var k = 0; k < openings.Count; k++)
                {
                    var o = openings[k];
                    if (o.WallId == w1.Id && w1.A != w1.Other(node.Id))
                        openings[k] = o with { Offset = length1 - o.Offset, Flip = !o.Flip, HingeAtB = !o.HingeAtB };
                    else if (o.WallId == w2.Id)
                        openings[k] = w2.A == node.Id
                            ? o with { WallId = w1.Id, Offset = length1 + o.Offset }
                            : o with { WallId = w1.Id, Offset = length1 + length2 - o.Offset, Flip = !o.Flip, HingeAtB = !o.HingeAtB };
                }
                var i = level.WallList.IndexOf(w1);
                level.WallList[i] = w1 with { A = w1.Other(node.Id), B = w2.Other(node.Id), Align = align, Bias = bias };
                level.WallList.Remove(w2);
                level.NodeList.Remove(node);
                merged = true;
                break;
            }
        }
    }

    private static void CleanUpOpenings(Level level)
    {
        var openings = level.OpeningList;
        openings.RemoveAll(o => level.FindWall(o.WallId) is null);
        for (var i = 0; i < openings.Count; i++)
        {
            var o = openings[i];
            var length = Length(level, level.GetWall(o.WallId));
            var half = o.Width / 2;
            var offset = length < o.Width ? length / 2 : Math.Clamp(o.Offset, half, length - (o.Width - half));
            if (offset != o.Offset) openings[i] = o with { Offset = offset };
        }
    }

    internal static int Length(Level level, Wall w) =>
        (int)Math.Round((level.GetNode(w.A).Position - level.GetNode(w.B).Position).Length);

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
        var seen = new Dictionary<(string, string), Wall>();
        var removed = level.WallList.RemoveAll(w =>
        {
            if (w.A == w.B) return true;
            var key = string.CompareOrdinal(w.A, w.B) < 0 ? (w.A, w.B) : (w.B, w.A);
            if (seen.TryAdd(key, w)) return false;
            MoveOpenings(level, w, seen[key]);
            return true;
        });
        return removed > 0;
    }

    /// <summary>Re-attaches the openings of a removed duplicate wall to the wall that stays.</summary>
    private static void MoveOpenings(Level level, Wall from, Wall to)
    {
        var reversed = from.A != to.A;
        var length = Length(level, to);
        var openings = level.OpeningList;
        for (var k = 0; k < openings.Count; k++)
        {
            var o = openings[k];
            if (o.WallId != from.Id) continue;
            openings[k] = o with
            {
                WallId = to.Id,
                Offset = reversed ? length - o.Offset : o.Offset,
                Flip = reversed ? !o.Flip : o.Flip,
                HingeAtB = reversed ? !o.HingeAtB : o.HingeAtB,
            };
        }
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
                var rest = w with { Id = level.NewId("w"), A = splitAt.Id };
                walls.Add(rest);
                var at = (int)Math.Round(PointD.Distance(a, splitAt.Position.ToPointD()));
                var openings = level.OpeningList;
                for (var k = 0; k < openings.Count; k++)
                    if (openings[k].WallId == w.Id && openings[k].Offset > at)
                        openings[k] = openings[k] with { WallId = rest.Id, Offset = openings[k].Offset - at };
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
