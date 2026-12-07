using Hausplaner.Core.Geometry;
using Hausplaner.Core.Model;

namespace Hausplaner.Core.Meshing;

/// <summary>
/// Ceiling slab on top of a level (only built when a level exists above): the level's outline
/// (<see cref="HouseOutline"/>) minus the openings of its stairs, from the top of the walls up to the floor above.
/// </summary>
public static class SlabMesher
{
    /// <summary>The slab's top stays this far below the floor above, so it does not flicker with the room floors there.</summary>
    public const int TopGap = 5;

    public static MeshData Build(Level level, ProjectSettings settings, WallFootprint? footprint = null, IReadOnlyList<Room>? rooms = null)
    {
        var outline = HouseOutline.Compute(level, footprint, rooms);
        var holes = level.Stairs.SelectMany(s => StairLayout.Compute(s, level, settings).Footprint).ToList();
        var slab = holes.Count > 0 ? HouseOutline.Difference(outline, holes) : outline;
        var bottom = (double)level.Elevation + level.WallHeight;
        var top = bottom + Math.Max(level.SlabThickness - TopGap, 1);

        var mesh = new MeshBuilder($"{level.Name}_Decke", MaterialKeys.Slab);
        var triangles = Triangulation.Triangulate(slab.ToList<IReadOnlyList<PointD>>());
        mesh.HorizontalTriangles(triangles, top);
        var down = new Vec3(0, -1, 0);
        for (var i = 0; i + 2 < triangles.Length; i += 3)
        {
            var (a, b, c) = (triangles[i], triangles[i + 1], triangles[i + 2]);
            mesh.TriangleFacing(MeshBuilder.To3D(a, bottom), MeshBuilder.To3D(b, bottom), MeshBuilder.To3D(c, bottom), down,
                new((float)(a.X / 1000), (float)(a.Y / 1000)), new((float)(b.X / 1000), (float)(b.Y / 1000)), new((float)(c.X / 1000), (float)(c.Y / 1000)));
        }
        foreach (var path in slab) mesh.Sides(path, bottom, top);
        return mesh.Build();
    }
}
