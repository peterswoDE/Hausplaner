using Clipper = Clipper2Lib.Clipper;
using FillRule = Clipper2Lib.FillRule;
using Hausplaner.Core.Geometry;
using Hausplaner.Core.Model;
using CPathD = Clipper2Lib.PathD;
using CPathsD = Clipper2Lib.PathsD;
using CPointD = Clipper2Lib.PointD;

namespace Hausplaner.Core.Meshing;

/// <summary>
/// The terrain around the house: a large square slightly below the ground floor with the house footprint
/// (walls and rooms) cut out, so sunken floor zones are not covered by the ground.
/// </summary>
public static class GroundMesher
{
    public const string MeshName = "Gelaende";
    public const int OffsetBelowFloor = 10; // mm, avoids z-fighting with floors at 0

    public static MeshData Build(Level level, WallFootprint? footprint = null, IReadOnlyList<Room>? rooms = null, double halfSizeMm = 200_000)
    {
        footprint ??= WallOutlines.Compute(level);
        rooms ??= RoomDetection.Detect(level, footprint);

        var house = new CPathsD();
        house.AddRange(footprint.Walls.Values.Select(ToPath));
        house.AddRange(footprint.Hubs.Values.Select(ToPath));
        // Outer axis paths only; holes (courtyards) remain ground.
        house.AddRange(rooms.SelectMany(r => r.Axis).Where(p => Polygons.SignedArea(p) > 0).Select(ToPath));
        house = Clipper.Union(house, FillRule.NonZero);

        var h = halfSizeMm;
        var square = new CPathsD { new CPathD { new(-h, -h), new(h, -h), new(h, h), new(-h, h) } };
        var ground = Clipper.Difference(square, house, FillRule.NonZero, 2);

        var paths = ground.Select(p => p.Select(q => new PointD(q.x, q.y)).ToArray()).ToList<IReadOnlyList<PointD>>();
        var mesh = new MeshBuilder(MeshName, MaterialKeys.Ground);
        mesh.HorizontalTriangles(Triangulation.Triangulate(paths), level.Elevation - OffsetBelowFloor);
        return mesh.Build();

        static CPathD ToPath(PointD[] polygon) => new(polygon.Select(p => new CPointD(p.X, p.Y)));
    }
}
