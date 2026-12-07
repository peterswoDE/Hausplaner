using Hausplaner.Core.Geometry;
using Hausplaner.Core.Model;

namespace Hausplaner.Core.Commands;

/// <summary>
/// Adds a roof over the rectangle a–b. The walls on its eaves line get „Bis unters Dach“ (see
/// <see cref="RoofLayout.EaveWalls"/>), so gables and knee walls appear by themselves.
/// </summary>
public sealed class AddRoofCommand(Project project, string levelId, Point2 a, Point2 b, RoofKind kind,
    int pitch = Roof.DefaultPitch, int overhang = Roof.DefaultOverhang)
    : LevelEditCommand(project, levelId)
{
    public override string Description => $"{Roof.KindName(kind)} anlegen";

    public string? RoofId { get; private set; }

    protected override bool Apply(Level level)
    {
        var roof = Roof.Create(level.NewId("d"), a, b, kind, pitch, overhang);
        if (RoofLayout.Validate(roof) is not null) return false;
        RoofId = roof.Id;
        level.RoofList.Add(roof);
        var eaves = RoofLayout.EaveWalls(level, roof).Select(w => w.Id).ToHashSet();
        var walls = level.WallList;
        for (var i = 0; i < walls.Count; i++)
            if (eaves.Contains(walls[i].Id)) walls[i] = walls[i] with { ToRoof = true };
        return true;
    }
}

/// <summary>Replaces a roof's settings (kind, pitch, ridge, overhang, knee wall, position or size).</summary>
public sealed class SetRoofCommand(Project project, string levelId, Roof roof, string description)
    : LevelEditCommand(project, levelId)
{
    public override string Description => description;

    protected override bool Apply(Level level)
    {
        var i = level.RoofList.FindIndex(r => r.Id == roof.Id);
        if (i < 0 || RoofLayout.Validate(roof) is not null) return false;
        level.RoofList[i] = roof;
        return true;
    }
}
