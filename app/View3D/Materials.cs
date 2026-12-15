using Godot;
using Hausplaner.Core.Meshing;
using Hausplaner.Core.Model;

namespace Hausplaner.App.View3D;

/// <summary>Maps the core's material keys to simple Godot materials (docs/06-rendering.md → Materialien).</summary>
public static class Materials
{
    private static readonly Dictionary<string, StandardMaterial3D> Cache = new();

    private static readonly Dictionary<string, (string Color, float Roughness)> Presets = new()
    {
        [MaterialKeys.Wall] = ("f2f0eb", 0.9f),     // Putz weiß
        [MaterialKeys.WallCut] = ("3b4048", 0.8f),  // dark like the floor plan
        [MaterialKeys.Floor] = ("d8c3a0", 0.7f),    // light wood
        ["oak"] = ("c49a63", 0.6f),
        ["walnut"] = ("6f4a32", 0.55f),
        ["tile"] = ("e4e4df", 0.3f),
        ["slate"] = ("55585c", 0.5f),
        ["terrazzo"] = ("e9e5dc", 0.35f),
        ["concrete"] = ("b4b2ad", 0.85f),
        ["carpet"] = ("8d9aa5", 1.0f),
        ["plaster_sand"] = ("e8dcc2", 0.9f),
        ["plaster_grey"] = ("b9bbbb", 0.9f),
        ["brick"] = ("9a4b33", 0.85f),
        ["concrete_wall"] = ("a9a8a4", 0.85f),
        ["wood_wall"] = ("b48a5a", 0.7f),
        ["ground"] = ("c5ccbb", 1.0f),
        [MaterialKeys.Frame] = ("fbfbf8", 0.45f),    // white frames
        [MaterialKeys.DoorLeaf] = ("ece6da", 0.55f),
        [MaterialKeys.Gate] = ("d9dcdf", 0.4f),     // light grey steel sectional door
        [MaterialKeys.Glass] = ("bcd6e4", 0.05f),
        [MaterialKeys.Slab] = ("e9e7e2", 0.9f),
        [MaterialKeys.Stair] = ("c49a63", 0.6f),   // oak
        [MaterialKeys.Roof] = ("a4533c", 0.8f),    // clay tiles
        [MaterialKeys.RoofFlat] = ("8f8d88", 0.95f), // gravel
        [MaterialKeys.RoofUnder] = ("dcc7a1", 0.7f), // wooden boarding
        [FurnitureCatalog.Fabric] = ("8e9a9f", 1.0f),
        [FurnitureCatalog.Wood] = ("b38a5c", 0.6f),
        [FurnitureCatalog.White] = ("f4f3ef", 0.5f),
        [FurnitureCatalog.Dark] = ("4a4845", 0.6f),
        [FurnitureCatalog.Ceramic] = ("fafaf8", 0.15f),
        ["furniture_missing"] = ("e0a458", 0.9f), // placeholder for a missing imported model
    };

    public static Material Get(string key)
    {
        if (Cache.TryGetValue(key, out var cached)) return cached;
        var (color, roughness) = Presets.TryGetValue(key, out var preset) ? preset : Presets[MaterialKeys.Floor];
        // Named after the key, so materials are easy to find and replace after a glTF export (Blender).
        var material = new StandardMaterial3D { ResourceName = key, AlbedoColor = new Color(color), Roughness = roughness };
        if (Presets.ContainsKey(key) && Textures.Create(key) is { } pattern)
        {
            // The texture carries the colour; UVs are metres, the pattern covers pattern.Size metres.
            material.AlbedoColor = Colors.White;
            material.AlbedoTexture = ImageTexture.CreateFromImage(pattern.Image);
            material.Uv1Scale = new Vector3(1 / pattern.Size.X, 1 / pattern.Size.Y, 1);
            material.TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic;
        }
        if (key == MaterialKeys.Glass)
        {
            material.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
            material.AlbedoColor = new Color(color) with { A = 0.28f };
            material.Metallic = 0.2f;
            material.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
        }
        Cache[key] = material;
        return material;
    }
}
