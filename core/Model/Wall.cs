namespace Hausplaner.Core.Model;

/// <summary>Straight wall between nodes <see cref="A"/> and <see cref="B"/>; the axis lies in the middle of its thickness.</summary>
public sealed record Wall(string Id, string A, string B, int Thickness, int? Height = null)
{
    public const int DefaultExteriorThickness = 240;
    public const int DefaultInteriorThickness = 115;

    public bool Touches(string nodeId) => A == nodeId || B == nodeId;

    public string Other(string nodeId) => nodeId == A ? B : A;
}
