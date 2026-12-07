using Godot;
using Hausplaner.Core.Commands;
using Hausplaner.Core.Geometry;
using Hausplaner.Core.Model;

namespace Hausplaner.App.Editor2D;

/// <summary>
/// Door tool (D) and window tool (F): hovering a wall previews the opening at the cursor (centred on the wall when
/// close to its middle), click inserts it. Doors open to the side of the wall the cursor is on.
/// </summary>
public sealed class OpeningTool(FloorPlanView view, EditorContext context, OpeningKind kind) : ITool
{
    private Preview? _preview;

    private string Name => kind == OpeningKind.Door ? "Tür" : "Fenster";

    public string Hint => _preview is { Valid: false }
        ? $"{Name}: passt hier nicht (zu nah an einer Ecke oder einer anderen Öffnung)"
        : kind == OpeningKind.Door
            ? "Tür: auf eine Wand klicken · Aufschlag zur Seite des Mauszeigers · Wandmitte rastet ein · Alt = mm-genau"
            : "Fenster: auf eine Wand klicken · Wandmitte rastet ein · Alt = mm-genau";

    private int Width => kind == OpeningKind.Door ? Opening.DefaultDoorWidth : Opening.DefaultWindowWidth;
    private int Height => kind == OpeningKind.Door ? Opening.DefaultDoorHeight : Opening.DefaultWindowHeight;
    private int Sill => kind == OpeningKind.Door ? 0 : Opening.DefaultWindowSill;

    public bool HandleInput(InputEvent @event)
    {
        switch (@event)
        {
            case InputEventMouseMotion motion:
                _preview = Compute(view.ToWorld(motion.Position));
                return true;
            case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } press:
                _preview = Compute(view.ToWorld(press.Position));
                if (_preview is { Valid: true } p)
                {
                    var command = new AddOpeningCommand(context.Project, context.LevelId, p.Opening.WallId, kind, p.Opening.Offset,
                        Width, Height, Sill, p.Opening.Flip);
                    if (context.Stack.Execute(command)) context.Select(null, null, null, null, command.OpeningId);
                    _preview = Compute(view.ToWorld(press.Position));
                }
                return true;
            default:
                return false;
        }
    }

    private Preview? Compute(PointD cursor)
    {
        var level = context.Level;
        if (HitTest.WallAt(level, cursor, view.PickToleranceMm * 2) is not { } wall) return null;
        var along = OpeningPlacement.OffsetAlong(level, wall, cursor);
        var length = (level.GetNode(wall.A).Position - level.GetNode(wall.B).Position).Length;
        var step = FloorPlanView.FineMode ? 1 : 10;
        var desired = (int)(Math.Round(along / step) * step);
        if (!FloorPlanView.FineMode && Math.Abs(along - length / 2) <= view.SnapToleranceMm) desired = (int)Math.Round(length / 2);

        var a = level.GetNode(wall.A).Position.ToPointD();
        var b = level.GetNode(wall.B).Position.ToPointD();
        var flip = PointD.Dot(cursor - a, (b - a).Normalized().Left) < 0;
        var placed = OpeningPlacement.Place(level, wall.Id, desired, Width);
        var range = OpeningPlacement.Range(level, wall, Width);
        var offset = placed ?? (range is { } r ? Math.Clamp(desired, r.Min, r.Max) : (int)Math.Round(length / 2));
        var opening = new Opening("", wall.Id, kind, offset, Width, Height, Sill, flip);
        return new Preview(opening, placed is not null, range);
    }

    public void Draw()
    {
        if (_preview is not { } p) return;
        var frame = OpeningPlacement.Frame(context.Level, p.Opening);
        var color = p.Valid ? FloorPlanView.Accent : FloorPlanView.Warning;
        view.DrawOpening(frame, p.Opening, color, color with { A = 0.2f });
        if (p.Valid && p.Range is { } r)
            OpeningLabels.Draw(view, frame, p.Opening.Offset - r.Min, r.Max - p.Opening.Offset, color);
    }

    public bool Cancel() => false;

    public void Deactivate() => _preview = null;

    private sealed record Preview(Opening Opening, bool Valid, (int Min, int Max)? Range);
}

/// <summary>Clear distances from an opening to the next wall faces, written on the wall beside it.</summary>
public static class OpeningLabels
{
    public static void Draw(FloorPlanView view, OpeningFrame f, int before, int after, Color color)
    {
        if (before > 0) view.DrawLabel(view.ToScreen(f.At(-f.HalfWidth - before / 2.0, 0)), Format.Metres(before), color);
        if (after > 0) view.DrawLabel(view.ToScreen(f.At(f.HalfWidth + after / 2.0, 0)), Format.Metres(after), color);
    }
}
