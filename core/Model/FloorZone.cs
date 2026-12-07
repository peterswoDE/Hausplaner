namespace Hausplaner.Core.Model;

public enum EdgeStyle { Steps, Wall, Ramp }

/// <summary>Floor area with a height offset (platform, sunken area). Persisted already; editing follows in M4.</summary>
public sealed record FloorZone(
    string Id, IReadOnlyList<Geometry.Point2> Polygon, int HeightOffset, string? Material = null, EdgeStyle EdgeStyle = EdgeStyle.Steps);
