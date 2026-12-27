using Hausplaner.Core.Geometry;
using Hausplaner.Core.Model;

namespace Hausplaner.Core.Commands;

/// <summary>
/// Inserts a door, window or passage into a wall. The offset is clamped into the allowed range
/// (<see cref="OpeningPlacement.Range"/>); overlapping another opening or a too short wall rejects the command.
/// </summary>
public sealed class AddOpeningCommand(
    Project project, string levelId, string wallId, OpeningKind kind, int offset, int width, int height, int sillHeight,
    bool flip = false, bool hingeAtB = false, DoorStyle style = DoorStyle.Single, bool glazed = false)
    : LevelEditCommand(project, levelId)
{
    public override string Description => kind switch
    {
        OpeningKind.Door => "Tür einsetzen",
        OpeningKind.Window => "Fenster einsetzen",
        OpeningKind.Gate => "Tor einsetzen",
        _ => "Durchgang einsetzen",
    };

    /// <summary>Id of the created opening (after a successful <see cref="ICommand.Do"/>).</summary>
    public string? OpeningId { get; private set; }

    protected override bool Apply(Level level)
    {
        if (height <= 0 || sillHeight < 0) return false;
        if (OpeningPlacement.Place(level, wallId, offset, width) is not { } placed) return false;
        OpeningId = level.NewId("o");
        level.OpeningList.Add(new Opening(OpeningId, wallId, kind, placed, width, height, sillHeight, flip, hingeAtB, style, glazed));
        return true;
    }
}

/// <summary>Moves an opening along its wall (clamped; rejected if it would overlap another opening).</summary>
public sealed class MoveOpeningCommand(Project project, string levelId, string openingId, int offset)
    : LevelEditCommand(project, levelId)
{
    public override string Description => "Öffnung verschieben";

    protected override bool Apply(Level level)
    {
        var openings = level.OpeningList;
        var i = openings.FindIndex(o => o.Id == openingId);
        if (i < 0) return false;
        var o = openings[i];
        if (OpeningPlacement.Place(level, o.WallId, offset, o.Width, o.Id) is not { } placed) return false;
        openings[i] = o with { Offset = placed };
        return true;
    }
}

/// <summary>Changes kind, size, sill, swing or door style of an opening. A wider opening that no longer fits is rejected.</summary>
public sealed class SetOpeningCommand(
    Project project, string levelId, string openingId, OpeningKind? kind = null, int? width = null, int? height = null,
    int? sillHeight = null, bool? flip = null, bool? hingeAtB = null, DoorStyle? style = null, bool? glazed = null)
    : LevelEditCommand(project, levelId)
{
    public override string Description => "Öffnung ändern";

    protected override bool Apply(Level level)
    {
        var openings = level.OpeningList;
        var i = openings.FindIndex(o => o.Id == openingId);
        if (i < 0) return false;
        var o = openings[i];
        var changed = o with
        {
            Kind = kind ?? o.Kind,
            Width = width ?? o.Width,
            Height = height ?? o.Height,
            SillHeight = sillHeight ?? o.SillHeight,
            Flip = flip ?? o.Flip,
            HingeAtB = hingeAtB ?? o.HingeAtB,
            Style = style ?? o.Style,
            Glazed = glazed ?? o.Glazed,
        };
        if (changed.Height <= 0 || changed.SillHeight < 0) return false;
        if (OpeningPlacement.Place(level, o.WallId, o.Offset, changed.Width, o.Id) is not { } placed) return false;
        openings[i] = changed with { Offset = placed };
        return true;
    }
}
