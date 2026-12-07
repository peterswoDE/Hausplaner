using Hausplaner.Core.Geometry;

namespace Hausplaner.Core.Model;

/// <summary>
/// A piece of furniture (docs/03-datenmodell.md → Möbel): <see cref="Type"/> is a key of the built-in catalog
/// (<see cref="FurnitureCatalog"/>) or <c>glb:Datei.glb</c> for an imported model from the furniture library.
/// <see cref="Position"/> is the centre of its footprint; <see cref="Rotation"/> turns it counter-clockwise (degrees,
/// 0–359). Unrotated, the width runs along X and the back faces +Y. It stands on the floor at its centre.
/// </summary>
public sealed record Furniture(string Id, string Type, Point2 Position, int Rotation, int Width, int Depth, int Height)
{
    public const int MinSize = 10;
    public const int MaxSize = 20000;
    public const string ImportedPrefix = "glb:";

    public bool IsImported => Type.StartsWith(ImportedPrefix, StringComparison.Ordinal);

    /// <summary>File name of an imported model in the furniture library, or null.</summary>
    public string? ModelFile => IsImported ? Type[ImportedPrefix.Length..] : null;

    public static int NormalizeRotation(int degrees) => ((degrees % 360) + 360) % 360;

    public string DisplayName => IsImported
        ? Path.GetFileNameWithoutExtension(ModelFile!)
        : FurnitureCatalog.Find(Type)?.Name ?? Type;
}
