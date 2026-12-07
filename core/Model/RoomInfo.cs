namespace Hausplaner.Core.Model;

/// <summary>
/// User settings of a derived room. Assigned to the room whose area contains the anchor point
/// (docs/03-datenmodell.md → Räume).
/// </summary>
public sealed record RoomInfo(string Id, int AnchorX, int AnchorY, string Name, string? FloorMaterial = null, int? CeilingHeight = null);
