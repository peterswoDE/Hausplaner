using Hausplaner.Core.Geometry;
using Hausplaner.Core.Model;

namespace Hausplaner.Core.Commands;

/// <summary>A copied wall: its end points and the wall itself as a template (ids are replaced on paste).</summary>
public sealed record ClipWall(Point2 A, Point2 B, Wall Template);

/// <summary>A copied opening on the copied wall at <see cref="WallIndex"/>.</summary>
public sealed record ClipOpening(int WallIndex, Opening Template);

/// <summary>
/// Detached copy of a group of elements (clipboard, „In Geschoss kopieren“): later changes to the originals do not
/// affect it. Openings are copied with their walls only; room names travel with rooms whose walls are all copied.
/// </summary>
public sealed record ElementClip(
    IReadOnlyList<ClipWall> Walls, IReadOnlyList<ClipOpening> Openings, IReadOnlyList<FloorZone> Zones, IReadOnlyList<Stair> Stairs,
    IReadOnlyList<Roof> Roofs, IReadOnlyList<Furniture> Furniture, IReadOnlyList<Pipe> Pipes, IReadOnlyList<RoomInfo> RoomInfos,
    string SourceLevelId)
{
    public int Count => Walls.Count + Openings.Count + Zones.Count + Stairs.Count + Roofs.Count + Furniture.Count + Pipes.Count;

    public static ElementClip From(Level level, ElementSet set)
    {
        var walls = level.Walls.Where(w => set.Walls.Contains(w.Id)).ToList();
        var wallIndex = walls.Select((w, i) => (w.Id, i)).ToDictionary(x => x.Id, x => x.i);
        var rooms = set.Walls.Count == 0 ? [] : RoomDetection.Detect(level);
        return new ElementClip(
            walls.Select(w => new ClipWall(level.GetNode(w.A).Position, level.GetNode(w.B).Position, w)).ToList(),
            level.Openings.Where(o => wallIndex.ContainsKey(o.WallId)).Select(o => new ClipOpening(wallIndex[o.WallId], o)).ToList(),
            level.FloorZones.Where(z => set.Zones.Contains(z.Id)).ToList(),
            level.Stairs.Where(s => set.Stairs.Contains(s.Id)).ToList(),
            level.Roofs.Where(r => set.Roofs.Contains(r.Id)).ToList(),
            level.Furniture.Where(f => set.Furniture.Contains(f.Id)).ToList(),
            level.Pipes.Where(p => set.Pipes.Contains(p.Id)).ToList(),
            rooms.Where(r => r.Info is not null && r.WallIds.All(set.Walls.Contains)).Select(r => r.Info!).ToList(),
            level.Id);
    }

    /// <summary>All points of the copied elements (for the paste position).</summary>
    public IEnumerable<Point2> Points =>
        Walls.SelectMany(w => new[] { w.A, w.B })
            .Concat(Zones.SelectMany(z => z.Polygon)).Concat(Stairs.SelectMany(s => s.Path))
            .Concat(Roofs.SelectMany(r => new[] { r.Min, r.Max })).Concat(Furniture.Select(f => f.Position))
            .Concat(Pipes.SelectMany(p => p.Path));

    /// <summary>Centre of the bounding box of all points.</summary>
    public Point2 Centre
    {
        get
        {
            var points = Points.ToList();
            if (points.Count == 0) return default;
            return new Point2((points.Min(p => p.X) + points.Max(p => p.X)) / 2, (points.Min(p => p.Y) + points.Max(p => p.Y)) / 2);
        }
    }
}

/// <summary>
/// Moves a group (multiple selection) by a delta: the nodes of its walls (walls joining from outside stretch along),
/// zones, stairs, roofs, furniture and pipes; room names of rooms enclosed by moved walls only go with them.
/// Fails if a fixed wall would move.
/// </summary>
public sealed class MoveElementsCommand(Project project, string levelId, ElementSet set, Point2 delta)
    : LevelEditCommand(project, levelId)
{
    public override string Description => "Auswahl verschieben";

    protected override bool Apply(Level level)
    {
        if (delta == default || set.IsEmpty) return false;
        var nodes = level.Walls.Where(w => set.Walls.Contains(w.Id)).SelectMany(w => new[] { w.A, w.B }).ToHashSet();
        if (level.WallList.Exists(w => w.Locked && (nodes.Contains(w.A) || nodes.Contains(w.B)))) return false;
        var infos = nodes.Count == 0
            ? []
            : RoomDetection.Detect(level).Where(r => r.Info is not null && r.WallIds.All(set.Walls.Contains)).Select(r => r.Info!.Id).ToHashSet();

        for (var i = 0; i < level.NodeList.Count; i++)
            if (nodes.Contains(level.NodeList[i].Id))
                level.NodeList[i] = level.NodeList[i] with { X = level.NodeList[i].X + delta.X, Y = level.NodeList[i].Y + delta.Y };
        Update(level.RoomInfoList, r => infos.Contains(r.Id), r => r with { AnchorX = r.AnchorX + delta.X, AnchorY = r.AnchorY + delta.Y });
        Update(level.FloorZoneList, z => set.Zones.Contains(z.Id), z => z with { Polygon = z.Polygon.Select(p => p + delta).ToArray() });
        Update(level.StairList, s => set.Stairs.Contains(s.Id), s => s with { Path = s.Path.Select(p => p + delta).ToArray() });
        Update(level.RoofList, r => set.Roofs.Contains(r.Id), r => r with { Min = r.Min + delta, Max = r.Max + delta });
        Update(level.FurnitureList, f => set.Furniture.Contains(f.Id), f => f with { Position = f.Position + delta });
        Update(level.PipeList, p => set.Pipes.Contains(p.Id), p => p with { Path = p.Path.Select(q => q + delta).ToArray() });
        return !level.WallList.Exists(w => level.GetNode(w.A).Position == level.GetNode(w.B).Position);
    }

    internal static void Update<T>(List<T> list, Func<T, bool> match, Func<T, T> change)
    {
        for (var i = 0; i < list.Count; i++)
            if (match(list[i])) list[i] = change(list[i]);
    }
}

/// <summary>
/// Inserts a copied group into a level, shifted by <paramref name="offset"/> (Strg+V, „In Geschoss kopieren“).
/// Walls join existing ones like drawn walls. <see cref="Pasted"/> holds the new elements afterwards.
/// </summary>
public sealed class PasteElementsCommand(Project project, string levelId, ElementClip clip, Point2 offset, string description = "Einfügen")
    : LevelEditCommand(project, levelId)
{
    private HashSet<string> _wallsBefore = [];
    private readonly HashSet<string> _added = [];

    public override string Description => description;

    /// <summary>The inserted elements (walls after joining), valid after the first successful <see cref="ICommand.Do"/>.</summary>
    public ElementSet Pasted { get; private set; } = ElementSet.Empty;

    protected override bool Apply(Level level)
    {
        if (clip.Count == 0) return false;
        _wallsBefore = level.Walls.Select(w => w.Id).ToHashSet();
        string Add(string id)
        {
            _added.Add(id);
            return id;
        }
        var wallIds = new List<string>();
        foreach (var w in clip.Walls)
        {
            var id = level.NewId("w");
            level.WallList.Add(w.Template with { Id = id, A = NodeAt(level, w.A + offset), B = NodeAt(level, w.B + offset) });
            wallIds.Add(id);
        }
        foreach (var o in clip.Openings) level.OpeningList.Add(o.Template with { Id = Add(level.NewId("o")), WallId = wallIds[o.WallIndex] });
        foreach (var z in clip.Zones) level.FloorZoneList.Add(z with { Id = Add(level.NewId("z")), Polygon = z.Polygon.Select(p => p + offset).ToArray() });
        foreach (var s in clip.Stairs) level.StairList.Add(s with { Id = Add(level.NewId("s")), Path = s.Path.Select(p => p + offset).ToArray() });
        foreach (var r in clip.Roofs) level.RoofList.Add(r with { Id = Add(level.NewId("d")), Min = r.Min + offset, Max = r.Max + offset });
        foreach (var f in clip.Furniture) level.FurnitureList.Add(f with { Id = Add(level.NewId("m")), Position = f.Position + offset });
        foreach (var p in clip.Pipes) level.PipeList.Add(p with { Id = Add(level.NewId("p")), Path = p.Path.Select(q => q + offset).ToArray() });
        foreach (var r in clip.RoomInfos)
            level.RoomInfoList.Add(r with { Id = level.NewId("r"), AnchorX = r.AnchorX + offset.X, AnchorY = r.AnchorY + offset.Y });
        return true;
    }

    private protected override void AfterNormalize(Level level)
    {
        // New walls on a pasted segment (a crossed old wall's split piece is new too, but not pasted).
        var segments = clip.Walls.Select(w => ((w.A + offset).ToPointD(), (w.B + offset).ToPointD())).ToList();
        var walls = level.Walls.Where(w =>
        {
            if (_wallsBefore.Contains(w.Id)) return false;
            var mid = (level.GetNode(w.A).Position.ToPointD() + level.GetNode(w.B).Position.ToPointD()) * 0.5;
            return segments.Any(s => SegmentMath.DistanceToSegment(mid, s.Item1, s.Item2) <= WallGraph.OnWallTolerance);
        }).Select(w => w.Id).ToHashSet();
        Pasted = new ElementSet(
            walls,
            level.Openings.Where(o => _added.Contains(o.Id)).Select(o => o.Id).ToHashSet(),
            level.FloorZones.Where(z => _added.Contains(z.Id)).Select(z => z.Id).ToHashSet(),
            level.Stairs.Where(s => _added.Contains(s.Id)).Select(s => s.Id).ToHashSet(),
            level.Roofs.Where(r => _added.Contains(r.Id)).Select(r => r.Id).ToHashSet(),
            level.Furniture.Where(f => _added.Contains(f.Id)).Select(f => f.Id).ToHashSet(),
            level.Pipes.Where(p => _added.Contains(p.Id)).Select(p => p.Id).ToHashSet());
    }
}
