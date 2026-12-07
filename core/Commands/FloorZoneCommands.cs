using Hausplaner.Core.Geometry;
using Hausplaner.Core.Model;

namespace Hausplaner.Core.Commands;

/// <summary>
/// Adds a floor zone on top of the existing ones. The polygon is stored counter-clockwise;
/// self-intersecting or degenerate polygons are rejected.
/// </summary>
public sealed class AddFloorZoneCommand(
    Project project, string levelId, IReadOnlyList<Point2> polygon, int heightOffset, EdgeStyle edgeStyle = EdgeStyle.Steps)
    : LevelEditCommand(project, levelId)
{
    public override string Description => heightOffset >= 0 ? "Podest anlegen" : "Absenkung anlegen";

    /// <summary>Id of the created zone (after a successful <see cref="ICommand.Do"/>).</summary>
    public string? ZoneId { get; private set; }

    protected override bool Apply(Level level)
    {
        var points = new List<Point2>();
        foreach (var p in polygon)
            if (points.Count == 0 || points[^1] != p) points.Add(p);
        while (points.Count > 1 && points[0] == points[^1]) points.RemoveAt(points.Count - 1);
        if (points.Count < 3) return false;

        var area2 = Polygons.SignedArea2(points);
        if (area2 == 0 || !IsSimple(points)) return false;
        if (area2 < 0) points.Reverse();

        ZoneId = level.NewId("z");
        level.FloorZoneList.Add(new FloorZone(ZoneId, points.ToArray(), heightOffset, null, edgeStyle));
        return true;
    }

    private static bool IsSimple(List<Point2> p)
    {
        for (var i = 0; i < p.Count; i++)
        for (var j = i + 2; j < p.Count; j++)
        {
            if (i == 0 && j == p.Count - 1) continue; // neighbours via wrap-around
            if (SegmentMath.ProperlyIntersect(p[i], p[(i + 1) % p.Count], p[j], p[(j + 1) % p.Count])) return false;
        }
        return true;
    }
}

/// <summary>Changes height, edge style and/or material of a floor zone.</summary>
public sealed class SetFloorZoneCommand(
    Project project, string levelId, string zoneId, int? heightOffset = null, EdgeStyle? edgeStyle = null, string? material = null)
    : LevelEditCommand(project, levelId)
{
    public override string Description => heightOffset is not null ? "Höhe ändern" : "Bodenzone ändern";

    public string ZoneId => zoneId;

    protected override bool Apply(Level level)
    {
        var zones = level.FloorZoneList;
        var i = zones.FindIndex(z => z.Id == zoneId);
        if (i < 0) return false;
        var z = zones[i];
        zones[i] = z with
        {
            HeightOffset = heightOffset ?? z.HeightOffset,
            EdgeStyle = edgeStyle ?? z.EdgeStyle,
            Material = material ?? z.Material,
        };
        return true;
    }
}

/// <summary>Moves a floor zone by a delta.</summary>
public sealed class MoveFloorZoneCommand(Project project, string levelId, string zoneId, Point2 delta)
    : LevelEditCommand(project, levelId)
{
    public override string Description => "Bodenzone verschieben";

    protected override bool Apply(Level level)
    {
        if (delta == default) return false;
        var zones = level.FloorZoneList;
        var i = zones.FindIndex(z => z.Id == zoneId);
        if (i < 0) return false;
        zones[i] = zones[i] with { Polygon = zones[i].Polygon.Select(p => p + delta).ToArray() };
        return true;
    }
}
