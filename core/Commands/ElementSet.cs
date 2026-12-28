using Hausplaner.Core.Geometry;
using Hausplaner.Core.Model;

namespace Hausplaner.Core.Commands;

/// <summary>
/// A group of elements of one level (multiple selection): walls with their nodes, openings, floor zones, stairs, roofs,
/// furniture and pipes, by id. Openings on selected walls belong to the group even when they are not listed.
/// </summary>
public sealed record ElementSet(
    IReadOnlySet<string> Walls, IReadOnlySet<string> Openings, IReadOnlySet<string> Zones, IReadOnlySet<string> Stairs,
    IReadOnlySet<string> Roofs, IReadOnlySet<string> Furniture, IReadOnlySet<string> Pipes)
{
    public static readonly ElementSet Empty = new(
        new HashSet<string>(), new HashSet<string>(), new HashSet<string>(), new HashSet<string>(),
        new HashSet<string>(), new HashSet<string>(), new HashSet<string>());

    public int Count => Walls.Count + Openings.Count + Zones.Count + Stairs.Count + Roofs.Count + Furniture.Count + Pipes.Count;
    public bool IsEmpty => Count == 0;

    public IEnumerable<string> All => Walls.Concat(Openings).Concat(Zones).Concat(Stairs).Concat(Roofs).Concat(Furniture).Concat(Pipes);

    public bool Contains(string id) => All.Contains(id);

    /// <summary>One element, found by its id in the level; empty if there is none.</summary>
    public static ElementSet Of(Level level, string id) => Empty.Toggle(level, id);

    /// <summary>The set with the element added, or removed if it was already in it. Unknown ids change nothing.</summary>
    public ElementSet Toggle(Level level, string id)
    {
        static IReadOnlySet<string> Flip(IReadOnlySet<string> set, string id)
        {
            var copy = set.ToHashSet();
            if (!copy.Remove(id)) copy.Add(id);
            return copy;
        }
        if (level.FindWall(id) is not null) return this with { Walls = Flip(Walls, id) };
        if (level.FindOpening(id) is not null) return this with { Openings = Flip(Openings, id) };
        if (level.FloorZones.Any(z => z.Id == id)) return this with { Zones = Flip(Zones, id) };
        if (level.FindStair(id) is not null) return this with { Stairs = Flip(Stairs, id) };
        if (level.FindRoof(id) is not null) return this with { Roofs = Flip(Roofs, id) };
        if (level.FindFurniture(id) is not null) return this with { Furniture = Flip(Furniture, id) };
        if (level.FindPipe(id) is not null) return this with { Pipes = Flip(Pipes, id) };
        return this;
    }

    public ElementSet Union(ElementSet other) => new(
        Walls.Union(other.Walls).ToHashSet(), Openings.Union(other.Openings).ToHashSet(), Zones.Union(other.Zones).ToHashSet(),
        Stairs.Union(other.Stairs).ToHashSet(), Roofs.Union(other.Roofs).ToHashSet(), Furniture.Union(other.Furniture).ToHashSet(),
        Pipes.Union(other.Pipes).ToHashSet());

    /// <summary>Only the ids that still exist in the level (after undo, delete …).</summary>
    public ElementSet ExistingIn(Level level) => new(
        Walls.Where(id => level.FindWall(id) is not null).ToHashSet(),
        Openings.Where(id => level.FindOpening(id) is not null).ToHashSet(),
        Zones.Where(id => level.FloorZones.Any(z => z.Id == id)).ToHashSet(),
        Stairs.Where(id => level.FindStair(id) is not null).ToHashSet(),
        Roofs.Where(id => level.FindRoof(id) is not null).ToHashSet(),
        Furniture.Where(id => level.FindFurniture(id) is not null).ToHashSet(),
        Pipes.Where(id => level.FindPipe(id) is not null).ToHashSet());

    /// <summary>
    /// Everything lying completely inside the rectangle (frame selection): walls with both ends, the openings on them,
    /// zones, stairs, roofs (with overhang), furniture and pipes with all their points.
    /// </summary>
    public static ElementSet InRectangle(Project project, Level level, PointD corner1, PointD corner2)
    {
        var min = new PointD(Math.Min(corner1.X, corner2.X), Math.Min(corner1.Y, corner2.Y));
        var max = new PointD(Math.Max(corner1.X, corner2.X), Math.Max(corner1.Y, corner2.Y));
        bool Inside(PointD p) => p.X >= min.X && p.X <= max.X && p.Y >= min.Y && p.Y <= max.Y;
        bool All(IEnumerable<PointD> points) => points.All(Inside);
        static IEnumerable<PointD> D(IEnumerable<Point2> points) => points.Select(p => p.ToPointD());

        var walls = level.Walls.Where(w => Inside(level.GetNode(w.A).Position.ToPointD()) && Inside(level.GetNode(w.B).Position.ToPointD()))
            .Select(w => w.Id).ToHashSet();
        return new ElementSet(
            walls,
            level.Openings.Where(o => walls.Contains(o.WallId)).Select(o => o.Id).ToHashSet(),
            level.FloorZones.Where(z => All(D(z.Polygon))).Select(z => z.Id).ToHashSet(),
            level.Stairs.Where(s => StairLayout.Compute(s, level, project.Settings).Footprint.All(All)).Select(s => s.Id).ToHashSet(),
            level.Roofs.Where(r => Inside(r.Min.ToPointD() - new PointD(r.Overhang, r.Overhang))
                                   && Inside(r.Max.ToPointD() + new PointD(r.Overhang, r.Overhang))).Select(r => r.Id).ToHashSet(),
            level.Furniture.Where(f => All(FurniturePlacement.Footprint(f))).Select(f => f.Id).ToHashSet(),
            level.Pipes.Where(p => All(D(p.Path))).Select(p => p.Id).ToHashSet());
    }

    /// <summary>Openings of the group: listed ones plus those on its walls.</summary>
    internal HashSet<string> OpeningsIn(Level level) =>
        level.Openings.Where(o => Openings.Contains(o.Id) || Walls.Contains(o.WallId)).Select(o => o.Id).ToHashSet();
}
