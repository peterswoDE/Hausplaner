using Hausplaner.Core.Model;
using Clipper = Clipper2Lib.Clipper;
using CPathD = Clipper2Lib.PathD;
using CPathsD = Clipper2Lib.PathsD;
using CPointD = Clipper2Lib.PointD;
using FillRule = Clipper2Lib.FillRule;

namespace Hausplaner.Core.Geometry;

/// <summary>Plan outline of a level: walls, joints and rooms (courtyards stay open). Used for terrain and ceilings.</summary>
public static class HouseOutline
{
    /// <summary>Outer paths counter-clockwise, holes clockwise (plan mm).</summary>
    public static IReadOnlyList<PointD[]> Compute(Level level, WallFootprint? footprint = null, IReadOnlyList<Room>? rooms = null)
    {
        footprint ??= WallOutlines.Compute(level);
        rooms ??= RoomDetection.Detect(level, footprint);
        var paths = new CPathsD();
        paths.AddRange(footprint.Walls.Values.Select(ToPath));
        paths.AddRange(footprint.Hubs.Values.Select(ToPath));
        paths.AddRange(rooms.SelectMany(r => r.Axis).Where(p => Polygons.SignedArea(p) > 0).Select(ToPath));
        return FromPaths(Clipper.Union(paths, FillRule.NonZero));
    }

    /// <summary><paramref name="subject"/> minus <paramref name="cut"/>, both as plan paths.</summary>
    public static IReadOnlyList<PointD[]> Difference(IReadOnlyList<PointD[]> subject, IReadOnlyList<PointD[]> cut) =>
        FromPaths(Clipper.Difference(new CPathsD(subject.Select(ToPath)), new CPathsD(cut.Select(ToPath)), FillRule.NonZero, 2));

    private static CPathD ToPath(PointD[] polygon) => new(polygon.Select(p => new CPointD(p.X, p.Y)));

    private static IReadOnlyList<PointD[]> FromPaths(CPathsD paths) =>
        paths.Select(p => p.Select(q => new PointD(q.x, q.y)).ToArray()).ToList();
}
