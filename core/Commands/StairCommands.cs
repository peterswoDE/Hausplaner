using Hausplaner.Core.Geometry;
using Hausplaner.Core.Model;

namespace Hausplaner.Core.Commands;

/// <summary>Adds a stair (straight, L or U) leading to the level above; invalid paths are rejected (see <see cref="StairLayout.Validate"/>).</summary>
public sealed class AddStairCommand(Project project, string levelId, IReadOnlyList<Point2> path, int width)
    : LevelEditCommand(project, levelId)
{
    public override string Description => "Treppe anlegen";

    public string? StairId { get; private set; }

    protected override bool Apply(Level level)
    {
        if (StairLayout.Validate(path, width) is not null) return false;
        StairId = level.NewId("s");
        level.StairList.Add(new Stair(StairId, path.ToArray(), width));
        return true;
    }
}

/// <summary>Moves a stair by a delta, or changes its width.</summary>
public sealed class EditStairCommand(Project project, string levelId, string stairId, Point2 delta = default, int? width = null)
    : LevelEditCommand(project, levelId)
{
    public override string Description => width is not null ? "Treppenbreite ändern" : "Treppe verschieben";

    protected override bool Apply(Level level)
    {
        var stairs = level.StairList;
        var i = stairs.FindIndex(s => s.Id == stairId);
        if (i < 0) return false;
        var s = stairs[i];
        var changed = s with { Path = s.Path.Select(p => p + delta).ToArray(), Width = width ?? s.Width };
        if (StairLayout.Validate(changed.Path, changed.Width) is not null) return false;
        stairs[i] = changed;
        return true;
    }
}
