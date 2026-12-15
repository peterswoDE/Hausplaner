using Hausplaner.Core.Geometry;
using Hausplaner.Core.Model;

namespace Hausplaner.Core.Commands;

/// <summary>
/// Renames the room containing <paramref name="pointInRoom"/>. Creates its <see cref="RoomInfo"/> on first use,
/// anchored at the room's label point.
/// </summary>
public sealed class SetRoomNameCommand(Project project, string levelId, PointD pointInRoom, string name)
    : LevelEditCommand(project, levelId)
{
    public override string Description => "Raum umbenennen";

    protected override bool Apply(Level level)
    {
        var room = RoomDetection.RoomAt(RoomDetection.Detect(level), pointInRoom);
        if (room is null) return false;
        var trimmed = name.Trim();
        var infos = level.RoomInfoList;
        if (room.Info is { } info)
        {
            infos[infos.IndexOf(info)] = info with { Name = trimmed };
        }
        else
        {
            if (trimmed.Length == 0) return false;
            var anchor = Point2.Round(room.LabelPoint);
            infos.Add(new RoomInfo(level.NewId("r"), anchor.X, anchor.Y, trimmed));
        }
        return true;
    }
}

/// <summary>
/// Sets the floor material of the room containing <paramref name="pointInRoom"/> (key from
/// <see cref="MaterialCatalog.Floors"/>, null = default). Creates its <see cref="RoomInfo"/> on first use.
/// </summary>
public sealed class SetRoomFloorMaterialCommand(Project project, string levelId, PointD pointInRoom, string? material)
    : LevelEditCommand(project, levelId)
{
    public override string Description => "Bodenbelag ändern";

    protected override bool Apply(Level level)
    {
        var room = RoomDetection.RoomAt(RoomDetection.Detect(level), pointInRoom);
        if (room is null) return false;
        var key = material is null || material == MaterialCatalog.DefaultFloor ? null : material;
        var infos = level.RoomInfoList;
        if (room.Info is { } info)
        {
            infos[infos.IndexOf(info)] = info with { FloorMaterial = key };
        }
        else
        {
            if (key is null) return false;
            var anchor = Point2.Round(room.LabelPoint);
            infos.Add(new RoomInfo(level.NewId("r"), anchor.X, anchor.Y, "", key));
        }
        return true;
    }
}
