using Hausplaner.Core.Geometry;
using Hausplaner.Core.Model;

namespace Hausplaner.Core.Commands;

/// <summary>Adds a straight wall; it connects to existing nodes and splits walls it touches or crosses.</summary>
public sealed class AddWallCommand(Project project, string levelId, Point2 start, Point2 end, int thickness, bool loadBearing = false,
    WallAlign align = WallAlign.Center)
    : LevelEditCommand(project, levelId)
{
    public override string Description => "Wand zeichnen";

    protected override bool Apply(Level level) => AddWalls(level, [(start, end)], thickness, loadBearing, align);

    internal static bool AddWalls(Level level, IEnumerable<(Point2 Start, Point2 End)> segments, int thickness, bool loadBearing = false,
        WallAlign align = WallAlign.Center)
    {
        if (thickness <= 0) return false;
        var added = false;
        foreach (var (start, end) in segments)
        {
            if (start == end) continue;
            var a = NodeAt(level, start);
            var b = NodeAt(level, end);
            level.WallList.Add(new Wall(level.NewId("w"), a, b, thickness, LoadBearing: loadBearing, Align: align));
            added = true;
        }
        return added;
    }
}

/// <summary>Where the walls of a drawn rectangle lie: centred on it, inside it (rectangle = outer faces) or outside it.</summary>
public enum RectangleAlign { Center, Inside, Outside }

/// <summary>Room tool: a rectangle of four walls between two opposite corners; joins existing walls like single walls.</summary>
public sealed class AddRectangleCommand(Project project, string levelId, Point2 corner1, Point2 corner2, int thickness, bool loadBearing = false,
    RectangleAlign align = RectangleAlign.Center)
    : LevelEditCommand(project, levelId)
{
    public override string Description => "Raum zeichnen";

    protected override bool Apply(Level level)
    {
        if (corner1.X == corner2.X || corner1.Y == corner2.Y) return false;
        var a = corner1;
        var b = new Point2(corner2.X, corner1.Y);
        var c = corner2;
        var d = new Point2(corner1.X, corner2.Y);
        // a → b → c → d runs counter-clockwise when its signed area is positive: the inside is then to the left.
        var ccw = (long)(b.X - a.X) * (c.Y - a.Y) - (long)(b.Y - a.Y) * (c.X - a.X) > 0;
        var wallAlign = align switch
        {
            RectangleAlign.Inside => ccw ? WallAlign.Left : WallAlign.Right,
            RectangleAlign.Outside => ccw ? WallAlign.Right : WallAlign.Left,
            _ => WallAlign.Center,
        };
        return AddWallCommand.AddWalls(level, [(a, b), (b, c), (c, d), (d, a)], thickness, loadBearing, wallAlign);
    }
}

/// <summary>Moves nodes by a delta. Dropping a node onto another merges them; new crossings are split.</summary>
public sealed class MoveNodesCommand(Project project, string levelId, IReadOnlyCollection<string> nodeIds, Point2 delta)
    : LevelEditCommand(project, levelId)
{
    public override string Description => nodeIds.Count == 1 ? "Knoten verschieben" : "Wand verschieben";

    protected override bool Apply(Level level)
    {
        if (delta == default || nodeIds.Count == 0) return false;
        var ids = nodeIds.ToHashSet();
        if (level.WallList.Exists(w => w.Locked && (ids.Contains(w.A) || ids.Contains(w.B)))) return false; // fixed walls stay
        var nodes = level.NodeList;
        for (var i = 0; i < nodes.Count; i++)
        {
            var n = nodes[i];
            if (ids.Contains(n.Id)) nodes[i] = n with { X = n.X + delta.X, Y = n.Y + delta.Y };
        }
        // A move that collapses a wall to length 0 is not allowed.
        return !level.WallList.Exists(w => level.GetNode(w.A).Position == level.GetNode(w.B).Position);
    }
}

/// <summary>Deletes walls, nodes (a deleted node takes its walls with it) and floor zones.</summary>
public sealed class DeleteElementsCommand(
    Project project, string levelId, IReadOnlyCollection<string> wallIds, IReadOnlyCollection<string> nodeIds,
    IReadOnlyCollection<string>? zoneIds = null, IReadOnlyCollection<string>? openingIds = null,
    IReadOnlyCollection<string>? stairIds = null, IReadOnlyCollection<string>? roofIds = null,
    IReadOnlyCollection<string>? furnitureIds = null, IReadOnlyCollection<string>? pipeIds = null)
    : LevelEditCommand(project, levelId)
{
    public override string Description => "Löschen";

    protected override bool Apply(Level level)
    {
        var walls = wallIds.ToHashSet();
        var nodes = nodeIds.ToHashSet();
        var zones = (zoneIds ?? []).ToHashSet();
        var openings = (openingIds ?? []).ToHashSet();
        var stairs = (stairIds ?? []).ToHashSet();
        var roofs = (roofIds ?? []).ToHashSet();
        var furniture = (furnitureIds ?? []).ToHashSet();
        var pipes = (pipeIds ?? []).ToHashSet();
        // End nodes of removed walls: a wall split there by the removed one (T-junction) becomes one wall again.
        var ends = level.WallList.Where(w => walls.Contains(w.Id) || nodes.Contains(w.A) || nodes.Contains(w.B))
            .SelectMany(w => new[] { w.A, w.B }).Where(n => !nodes.Contains(n)).ToHashSet();
        var removed = level.WallList.RemoveAll(w => walls.Contains(w.Id) || nodes.Contains(w.A) || nodes.Contains(w.B));
        removed += level.NodeList.RemoveAll(n => nodes.Contains(n.Id));
        removed += level.FloorZoneList.RemoveAll(z => zones.Contains(z.Id));
        removed += level.OpeningList.RemoveAll(o => openings.Contains(o.Id)); // openings of deleted walls go in Normalize
        removed += level.StairList.RemoveAll(s => stairs.Contains(s.Id));
        removed += level.RoofList.RemoveAll(r => roofs.Contains(r.Id));
        removed += level.FurnitureList.RemoveAll(f => furniture.Contains(f.Id));
        removed += level.PipeList.RemoveAll(p => pipes.Contains(p.Id));
        if (ends.Count > 0) Geometry.WallGraph.MergeCollinear(level, ends);
        return removed > 0;
    }
}

/// <summary>Sets the surface material of walls (key from <see cref="MaterialCatalog.Walls"/>, null = white plaster).</summary>
public sealed class SetWallMaterialCommand(Project project, string levelId, IReadOnlyCollection<string> wallIds, string? material)
    : LevelEditCommand(project, levelId)
{
    public override string Description => "Wandoberfläche ändern";

    protected override bool Apply(Level level)
    {
        var key = material is null || material == MaterialCatalog.DefaultWall ? null : material;
        var changed = false;
        var walls = level.WallList;
        for (var i = 0; i < walls.Count; i++)
        {
            if (!wallIds.Contains(walls[i].Id) || walls[i].Material == key) continue;
            walls[i] = walls[i] with { Material = key };
            changed = true;
        }
        return changed;
    }
}

/// <summary>Locks walls against moving („Fixiert“) or releases them.</summary>
public sealed class SetWallLockedCommand(Project project, string levelId, IReadOnlyCollection<string> wallIds, bool locked)
    : LevelEditCommand(project, levelId)
{
    public override string Description => locked ? "Wand fixieren" : "Wand lösen";

    protected override bool Apply(Level level)
    {
        var changed = false;
        var walls = level.WallList;
        for (var i = 0; i < walls.Count; i++)
        {
            if (!wallIds.Contains(walls[i].Id) || walls[i].Locked == locked) continue;
            walls[i] = walls[i] with { Locked = locked };
            changed = true;
        }
        return changed;
    }
}

/// <summary>Sets on which side of their axis walls lie (centre, left, right).</summary>
public sealed class SetWallAlignCommand(Project project, string levelId, IReadOnlyCollection<string> wallIds, WallAlign align)
    : LevelEditCommand(project, levelId)
{
    public override string Description => "Wandausrichtung ändern";

    protected override bool Apply(Level level)
    {
        var changed = false;
        var walls = level.WallList;
        for (var i = 0; i < walls.Count; i++)
        {
            if (!wallIds.Contains(walls[i].Id) || walls[i].Align == align) continue;
            walls[i] = walls[i] with { Align = align, Bias = 0 };
            changed = true;
        }
        return changed;
    }
}

/// <summary>Sets the thickness of walls.</summary>
public sealed class SetWallThicknessCommand(Project project, string levelId, IReadOnlyCollection<string> wallIds, int thickness)
    : LevelEditCommand(project, levelId)
{
    public override string Description => "Wanddicke ändern";

    protected override bool Apply(Level level)
    {
        if (thickness <= 0) return false;
        var ids = wallIds.ToHashSet();
        var walls = level.WallList;
        for (var i = 0; i < walls.Count; i++)
            if (ids.Contains(walls[i].Id)) walls[i] = walls[i] with { Thickness = thickness };
        return true;
    }
}

/// <summary>
/// Makes walls thicker (or thinner) on one side only – left or right of each wall's direction A→B – e.g. for a lining
/// for pipes; the other face stays flush.
/// </summary>
public sealed class ThickenWallCommand(Project project, string levelId, string wallId, int delta, bool left)
    : LevelEditCommand(project, levelId)
{
    public override string Description => delta >= 0 ? "Wand einseitig verdicken" : "Wand einseitig verdünnen";

    protected override bool Apply(Level level)
    {
        var walls = level.WallList;
        var i = walls.FindIndex(w => w.Id == wallId);
        if (i < 0 || delta == 0 || walls[i].Thickened(delta, left) is not { } changed) return false;
        walls[i] = changed;
        return true;
    }
}

/// <summary>Switches „Bis unters Dach“ (the wall's top follows the roof) on or off.</summary>
public sealed class SetWallToRoofCommand(Project project, string levelId, IReadOnlyCollection<string> wallIds, bool toRoof)
    : LevelEditCommand(project, levelId)
{
    public override string Description => toRoof ? "Wand bis unters Dach" : "Wand auf Raumhöhe";

    protected override bool Apply(Level level)
    {
        var ids = wallIds.ToHashSet();
        var walls = level.WallList;
        for (var i = 0; i < walls.Count; i++)
            if (ids.Contains(walls[i].Id)) walls[i] = walls[i] with { ToRoof = toRoof };
        return true;
    }
}

/// <summary>Marks walls as load-bearing or not.</summary>
public sealed class SetWallLoadBearingCommand(Project project, string levelId, IReadOnlyCollection<string> wallIds, bool loadBearing)
    : LevelEditCommand(project, levelId)
{
    public override string Description => loadBearing ? "Als tragend markieren" : "Als nicht tragend markieren";

    protected override bool Apply(Level level)
    {
        var ids = wallIds.ToHashSet();
        var walls = level.WallList;
        for (var i = 0; i < walls.Count; i++)
            if (ids.Contains(walls[i].Id)) walls[i] = walls[i] with { LoadBearing = loadBearing };
        return true;
    }
}

/// <summary>
/// Turns a wall around one of its nodes (<paramref name="pivotNodeId"/>) so it points in
/// <paramref name="directionDegrees"/> (0° = +X, counter-clockwise); its length stays, walls at the moved node follow.
/// </summary>
public sealed class SetWallDirectionCommand(Project project, string levelId, string wallId, string pivotNodeId, double directionDegrees)
    : LevelEditCommand(project, levelId)
{
    public override string Description => "Wandwinkel ändern";

    protected override bool Apply(Level level)
    {
        if (level.FindWall(wallId) is not { } wall || !wall.Touches(pivotNodeId)) return false;
        var pivot = level.GetNode(pivotNodeId).Position;
        var moving = wall.Other(pivotNodeId);
        var length = (level.GetNode(moving).Position - pivot).Length;
        var rad = directionDegrees * Math.PI / 180;
        var target = new Point2(pivot.X + (int)Math.Round(length * Math.Cos(rad)), pivot.Y + (int)Math.Round(length * Math.Sin(rad)));
        return MoveNodeTo(level, moving, target);
    }

    /// <summary>Moves one node like <see cref="MoveNodesCommand"/> (fixed walls refuse, the length must not become 0).</summary>
    internal static bool MoveNodeTo(Level level, string nodeId, Point2 target)
    {
        var node = level.GetNode(nodeId);
        if (node.Position == target) return false;
        if (level.WallList.Exists(w => w.Locked && w.Touches(nodeId))) return false;
        var i = level.NodeList.IndexOf(node);
        level.NodeList[i] = node with { X = target.X, Y = target.Y };
        return !level.WallList.Exists(w => level.GetNode(w.A).Position == level.GetNode(w.B).Position);
    }

    /// <summary>Direction of a wall leaving <paramref name="fromNodeId"/>, in degrees 0–360 (0° = +X, counter-clockwise).</summary>
    public static double Direction(Level level, Wall wall, string fromNodeId)
    {
        var a = level.GetNode(fromNodeId).Position;
        var b = level.GetNode(wall.Other(fromNodeId)).Position;
        var deg = Math.Atan2(b.Y - a.Y, b.X - a.X) * 180 / Math.PI;
        return deg < 0 ? deg + 360 : deg;
    }
}

/// <summary>
/// „Fluchten“: moves both nodes of a wall perpendicularly onto the axis line of a reference wall, so both walls lie on
/// one straight line (removes small offsets and kinks). Walls at the moved nodes follow.
/// </summary>
public sealed class AlignWallToCommand(Project project, string levelId, string referenceWallId, string wallId)
    : LevelEditCommand(project, levelId)
{
    public override string Description => "Wand fluchten";

    protected override bool Apply(Level level)
    {
        if (referenceWallId == wallId || level.FindWall(referenceWallId) is not { } reference || level.FindWall(wallId) is not { } wall)
            return false;
        var a = level.GetNode(reference.A).Position.ToPointD();
        var b = level.GetNode(reference.B).Position.ToPointD();
        var moved = false;
        foreach (var nodeId in new[] { wall.A, wall.B })
        {
            if (reference.Touches(nodeId)) continue;
            var p = level.GetNode(nodeId).Position.ToPointD();
            var t = SegmentMath.ProjectParameter(p, a, b);
            var q = a + (b - a) * t;
            var target = new Point2((int)Math.Round(q.X), (int)Math.Round(q.Y));
            if (target == level.GetNode(nodeId).Position) continue;
            if (!SetWallDirectionCommand.MoveNodeTo(level, nodeId, target)) return false;
            moved = true;
        }
        return moved;
    }
}
