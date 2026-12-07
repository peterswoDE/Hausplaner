using Hausplaner.Core.Geometry;
using Hausplaner.Core.Model;

namespace Hausplaner.Core.Meshing;

/// <summary>Solid stairs: every tread and landing is a block from the level's floor up to its height.</summary>
public static class StairMesher
{
    public static MeshData Build(Level level, StairGeometry stair)
    {
        var mesh = new MeshBuilder($"{level.Name}_Treppe_{stair.Stair.Id}", MaterialKeys.Stair);
        var baseMm = (double)level.Elevation;
        foreach (var step in stair.Steps)
        {
            // Solid stair: every step down to the floor. Floating stair: only a tread slab.
            var bottom = stair.Stair.Floating ? Math.Max(0, step.Height - Stair.TreadThickness) : 0;
            mesh.Prism(step.Polygon, baseMm + bottom, baseMm + step.Height, mesh);
        }
        return mesh.Build();
    }
}
