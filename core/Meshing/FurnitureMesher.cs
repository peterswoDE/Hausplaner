using Hausplaner.Core.Geometry;
using Hausplaner.Core.Model;

namespace Hausplaner.Core.Meshing;

/// <summary>
/// Meshes of a built-in piece of furniture: one mesh per material, <c>{Level}_{Name}_{id}_{material}</c>.
/// Imported models are loaded by the app (empty result here).
/// </summary>
public static class FurnitureMesher
{
    /// <param name="floorMm">Floor height under the furniture, relative to the level (see <see cref="FurnitureLayout.FloorHeightAt"/>).</param>
    public static IReadOnlyList<MeshData> Build(Level level, Furniture f, int floorMm = 0)
    {
        if (f.IsImported || FurnitureCatalog.Find(f.Type) is not { } type) return [];
        var centre = f.Position.ToPointD();
        var a = f.Rotation * Math.PI / 180;
        var dir = new PointD(Math.Cos(a), Math.Sin(a));
        var back = dir.Left;
        var baseMm = (double)level.Elevation + floorMm;
        var builders = new Dictionary<string, MeshBuilder>();
        foreach (var box in type.Boxes(f.Width, f.Depth, f.Height))
        {
            if (!builders.TryGetValue(box.Material, out var builder))
                builders[box.Material] = builder = new MeshBuilder($"{level.Name}_{type.Name}_{f.Id}_{Suffix(box.Material)}", box.Material);
            builder.Box(centre, dir, back, box.X0, box.X1, box.Y0, box.Y1, baseMm + box.Z0, baseMm + box.Z1);
        }
        return builders.Values.Where(b => !b.IsEmpty).Select(b => b.Build()).ToList();
    }

    /// <summary>Top view of the boxes, for the floor plan symbol (rotated rectangles, lower boxes first).</summary>
    public static IReadOnlyList<PointD[]> PlanOutlines(Furniture f)
    {
        if (f.IsImported || FurnitureCatalog.Find(f.Type) is not { } type) return [FurniturePlacement.Footprint(f)];
        var centre = f.Position.ToPointD();
        return type.Boxes(f.Width, f.Depth, f.Height)
            .OrderBy(b => b.Z1)
            .Select(b => FurniturePlacement.Rectangle(centre, f.Rotation, b.X0, b.X1, b.Y0, b.Y1))
            .ToList();
    }

    private static string Suffix(string material) => material.Replace("furniture_", "");
}
