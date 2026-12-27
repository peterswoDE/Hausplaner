using Hausplaner.Core.Model;

namespace Hausplaner.Core.Serialization;

// File format DTOs (docs/03-datenmodell.md → Dateiformat). Property names map to camelCase JSON.

internal sealed class ProjectDto
{
    public int FormatVersion { get; set; }
    public string Name { get; set; } = "";
    public SettingsDto? Settings { get; set; }
    public List<LevelDto> Levels { get; set; } = new();
}

internal sealed class SettingsDto
{
    public int MaxRiser { get; set; } = 180;
    public int Tread { get; set; } = 280;
    public int GridSize { get; set; } = 100;
    public int NorthAngle { get; set; } // optional (missing = north is up)
}

internal sealed class LevelDto
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public int Elevation { get; set; }
    public int WallHeight { get; set; } = 2500;
    public int SlabThickness { get; set; } = 200;
    public List<NodeDto> Nodes { get; set; } = new();
    public List<WallDto> Walls { get; set; } = new();
    public List<OpeningDto> Openings { get; set; } = new();
    public List<FloorZoneDto> FloorZones { get; set; } = new();
    public List<RoomInfoDto> RoomInfos { get; set; } = new();
    public List<StairDto> Stairs { get; set; } = new(); // optional, added in M6
    public List<RoofDto> Roofs { get; set; } = new(); // optional, added with the roof tool
    public List<FurnitureDto> Furniture { get; set; } = new(); // optional, added with furniture
    public List<PipeDto>? Pipes { get; set; } // optional, written only when the level has pipes
}

internal sealed class PipeDto
{
    public string Id { get; set; } = "";
    public PipeKind Kind { get; set; }
    public List<PointDto> Path { get; set; } = new();
}

internal sealed class FurnitureDto
{
    public string Id { get; set; } = "";
    public string Type { get; set; } = "";
    public int X { get; set; }
    public int Y { get; set; }
    public int Rotation { get; set; }
    public int Width { get; set; }
    public int Depth { get; set; }
    public int Height { get; set; }
}

internal sealed class RoofDto
{
    public string Id { get; set; } = "";
    public PointDto Min { get; set; } = new();
    public PointDto Max { get; set; } = new();
    public RoofKind Kind { get; set; }
    public int Pitch { get; set; }
    public bool RidgeAlongY { get; set; }
    public int Overhang { get; set; }
    public bool Flip { get; set; }
    public int KneeWall { get; set; }
}

internal sealed class StairDto
{
    public string Id { get; set; } = "";
    public List<PointDto> Path { get; set; } = new();
    public int Width { get; set; }
    public bool? Floating { get; set; } // optional, written only when true
}

internal sealed class NodeDto
{
    public string Id { get; set; } = "";
    public int X { get; set; }
    public int Y { get; set; }
}

internal sealed class WallDto
{
    public string Id { get; set; } = "";
    public string A { get; set; } = "";
    public string B { get; set; } = "";
    public int Thickness { get; set; }
    public int? Height { get; set; }
    public bool LoadBearing { get; set; } // optional, added in M6 (missing = false)
    public bool ToRoof { get; set; } // optional, added with the roof tool (missing = false)
    public WallAlign? Align { get; set; } // optional (missing = center)
    public bool? Locked { get; set; } // optional, written only when true
    public string? Material { get; set; } // optional, written only when not white plaster
    public int? Bias { get; set; } // optional, written only when not 0 (wall thickened to one side, half millimetres)
}

internal sealed class OpeningDto
{
    public string Id { get; set; } = "";
    public string WallId { get; set; } = "";
    public OpeningKind Kind { get; set; }
    public int Offset { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
    public int SillHeight { get; set; }
    public bool Flip { get; set; }
    public bool HingeAtB { get; set; } // optional, added in M5 (missing = false)
    public DoorStyle? Style { get; set; } // optional, written only when not a single leaf
    public bool? Glazed { get; set; } // optional, written only when true
}

internal sealed class PointDto
{
    public int X { get; set; }
    public int Y { get; set; }
}

internal sealed class FloorZoneDto
{
    public string Id { get; set; } = "";
    public List<PointDto> Polygon { get; set; } = new();
    public int HeightOffset { get; set; }
    public string? Material { get; set; }
    public EdgeStyle EdgeStyle { get; set; } = EdgeStyle.Steps;
}

internal sealed class RoomInfoDto
{
    public string Id { get; set; } = "";
    public int AnchorX { get; set; }
    public int AnchorY { get; set; }
    public string Name { get; set; } = "";
    public string? FloorMaterial { get; set; }
    public int? CeilingHeight { get; set; }
}
