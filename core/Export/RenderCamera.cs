using System.Text.Json;
using System.Text.Json.Serialization;

namespace Hausplaner.Core.Export;

/// <summary>
/// Camera of an exported 3D image (docs/06-rendering.md → Stufe 3), stored next to the pictures as JSON.
/// Metres, Y up, the same axes as the glTF export.
/// </summary>
public sealed record RenderCamera(
    double[] Position,
    double[] Target,
    double FovYDegrees,
    int Width,
    int Height,
    double? DepthNear = null,
    double? DepthFar = null)
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public string ToJson() => JsonSerializer.Serialize(this, Options);

    public static RenderCamera FromJson(string json) =>
        JsonSerializer.Deserialize<RenderCamera>(json, Options) ?? throw new JsonException("Leere Kameradatei.");
}
