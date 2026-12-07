using Godot;
using Hausplaner.Core.Meshing;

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
        ["tile"] = ("e4e4df", 0.3f),
        ["concrete"] = ("b4b2ad", 0.85f),
        ["carpet"] = ("8d9aa5", 1.0f),
        ["ground"] = ("c5ccbb", 1.0f),
    };

    public static Material Get(string key)
    {
        if (Cache.TryGetValue(key, out var cached)) return cached;
        var (color, roughness) = Presets.TryGetValue(key, out var preset) ? preset : Presets[MaterialKeys.Floor];
        var material = new StandardMaterial3D { AlbedoColor = new Color(color), Roughness = roughness };
        Cache[key] = material;
        return material;
    }
}
