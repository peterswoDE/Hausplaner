using Hausplaner.Core.Geometry;
using Hausplaner.Core.Model;

namespace Hausplaner.Core.Meshing;

/// <summary>
/// The terrain around the house: a large square slightly below the ground floor with the house outline
/// (<see cref="HouseOutline"/>) cut out, so sunken floor zones are not covered by the ground.
/// </summary>
public static class GroundMesher
{
    public const string MeshName = "Gelaende";
    public const int OffsetBelowFloor = 10; // mm, avoids z-fighting with floors at 0

    public static MeshData Build(Level level, WallFootprint? footprint = null, IReadOnlyList<Room>? rooms = null, double halfSizeMm = 200_000)
    {
        var h = halfSizeMm;
        PointD[] square = [new(-h, -h), new(h, -h), new(h, h), new(-h, h)];
        var ground = HouseOutline.Difference([square], HouseOutline.Compute(level, footprint, rooms));
        var mesh = new MeshBuilder(MeshName, MaterialKeys.Ground);
        mesh.HorizontalTriangles(Triangulation.Triangulate(ground.ToList<IReadOnlyList<PointD>>()), level.Elevation - OffsetBelowFloor);
        return mesh.Build();
    }
}
