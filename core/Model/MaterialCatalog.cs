namespace Hausplaner.Core.Model;

/// <summary>A material preset the user can choose: key (stored in the file, see MaterialKeys) and German name.</summary>
public sealed record MaterialInfo(string Key, string Name);

/// <summary>
/// Choosable surface materials (docs/06-rendering.md → Materialien). The app maps the keys to textured Godot
/// materials; unknown keys from newer files fall back to the default floor or wall material.
/// </summary>
public static class MaterialCatalog
{
    public const string DefaultFloor = "floor";
    public const string DefaultWall = "wall";

    public static readonly IReadOnlyList<MaterialInfo> Floors =
    [
        new(DefaultFloor, "Holz hell"),
        new("oak", "Eiche"),
        new("walnut", "Nussbaum"),
        new("tile", "Fliesen hell"),
        new("slate", "Schiefer"),
        new("terrazzo", "Terrazzo"),
        new("concrete", "Beton"),
        new("carpet", "Teppich"),
    ];

    public static readonly IReadOnlyList<MaterialInfo> Walls =
    [
        new(DefaultWall, "Putz weiß"),
        new("plaster_sand", "Putz sand"),
        new("plaster_grey", "Putz grau"),
        new("brick", "Klinker"),
        new("concrete_wall", "Sichtbeton"),
        new("wood_wall", "Holzverschalung"),
    ];

    public static bool IsFloor(string key) => Floors.Any(m => m.Key == key);

    public static bool IsWall(string key) => Walls.Any(m => m.Key == key);
}
