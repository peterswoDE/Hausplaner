namespace Hausplaner.Core.Model;

/// <summary>Straight wall between nodes <see cref="A"/> and <see cref="B"/>; the axis lies in the middle of its thickness.</summary>
/// <param name="LoadBearing">Load-bearing wall: drawn darker, copied into a new storey above.</param>
/// <param name="ToRoof">„Bis unters Dach“: under a roof of its level the wall's top follows the roof's underside
/// (gable triangles, the high side of a shed roof, knee walls).</param>
public sealed record Wall(string Id, string A, string B, int Thickness, int? Height = null, bool LoadBearing = false, bool ToRoof = false)
{
    public const int DefaultExteriorThickness = 240;
    public const int DefaultInteriorThickness = 115;

    public bool Touches(string nodeId) => A == nodeId || B == nodeId;

    public string Other(string nodeId) => nodeId == A ? B : A;
}
