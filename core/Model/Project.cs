namespace Hausplaner.Core.Model;

/// <summary>Root of a house design. All lengths in integer millimetres (see docs/03-datenmodell.md).</summary>
public sealed class Project
{
    public const int CurrentFormatVersion = 1;

    public int FormatVersion { get; set; } = CurrentFormatVersion;
    public string Name { get; set; } = "Neues Haus";
    public List<Level> Levels { get; } = new();
}

/// <summary>A storey. Walls, floor zones etc. are added in milestones M1-M4.</summary>
public sealed class Level
{
    public required string Id { get; init; }
    public string Name { get; set; } = "EG";
    public int Elevation { get; set; }
    public int WallHeight { get; set; } = 2500;
    public int SlabThickness { get; set; } = 200;
}
