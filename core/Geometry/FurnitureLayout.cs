using Hausplaner.Core.Model;

namespace Hausplaner.Core.Geometry;

public static class FurnitureLayout
{
    /// <summary>Null if valid, otherwise the reason (German).</summary>
    public static string? Validate(Furniture f)
    {
        if (string.IsNullOrWhiteSpace(f.Type)) return "Möbeltyp fehlt.";
        if (!f.IsImported && FurnitureCatalog.Find(f.Type) is null) return $"Unbekannter Möbeltyp „{f.Type}“.";
        if (f.IsImported && (f.ModelFile!.Length == 0 || f.ModelFile.IndexOfAny(['/', '\\']) >= 0)) return "Ungültige Modelldatei.";
        int[] sizes = [f.Width, f.Depth, f.Height];
        if (sizes.Any(s => s < Furniture.MinSize || s > Furniture.MaxSize)) return "Ungültige Möbelmaße.";
        if (f.Rotation is < 0 or > 359) return "Ungültige Drehung.";
        return null;
    }

    /// <summary>Floor height (mm above the level's floor) under a point: the floor region there (podest, pit), else 0.</summary>
    public static int FloorHeightAt(IReadOnlyList<RoomFloor> floors, PointD p) =>
        floors.SelectMany(f => f.Regions).FirstOrDefault(r => Polygons.Contains(r.Paths, p))?.Height ?? 0;
}
