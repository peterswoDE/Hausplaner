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

    /// <summary>The door tool inserts doors, passages or gates (<see cref="EditorContext.NewDoorKind"/>).</summary>
    private OpeningKind Kind => kind == OpeningKind.Window ? OpeningKind.Window : context.NewDoorKind;

    private string Name => Kind switch { OpeningKind.Window => "Fenster", OpeningKind.Gate => "Tor", OpeningKind.Passage => "Durchgang", _ => "Tür" };

    public string Hint => _preview is { Valid: false }
        ? $"{Name}: passt hier nicht (zu nah an einer Ecke oder einer anderen Öffnung)"
        : Kind switch
        {
            OpeningKind.Door => $"Tür {Width / 10.0:0.#} × {Height / 10.0:0.#} cm: auf eine Wand klicken · Aufschlag zur Seite des Mauszeigers · Wandmitte rastet ein · Alt = mm-genau · Format rechts im Panel",
            OpeningKind.Gate => $"Tor {Width / 10.0:0.#} × {Height / 10.0:0.#} cm: auf eine Wand klicken · das Tor sitzt auf der Seite des Mauszeigers (innen) · Maße rechts im Panel",
            OpeningKind.Passage => $"Durchgang {Width / 10.0:0.#} × {Height / 10.0:0.#} cm: auf eine Wand klicken · Maße rechts im Panel",
            _ => $"Fenster {Width / 10.0:0.#} × {Height / 10.0:0.#} cm: auf eine Wand klicken · Wandmitte rastet ein · Alt = mm-genau · Maße rechts im Panel",
        };

    private int Width => Kind switch { OpeningKind.Window => context.NewWindowWidth, OpeningKind.Gate => context.NewGateWidth, _ => context.NewDoorWidth };
    private int Height => Kind switch { OpeningKind.Window => context.NewWindowHeight, OpeningKind.Gate => context.NewGateHeight, _ => context.NewDoorHeight };
    private int Sill => Kind == OpeningKind.Window ? context.NewWindowSill : 0;
    private DoorStyle Style => Kind == OpeningKind.Door ? context.NewDoorStyle : DoorStyle.Single;
    private bool Glazed => Kind == OpeningKind.Door && context.NewDoorGlazed;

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
                    var command = new AddOpeningCommand(context.Project, context.LevelId, p.Opening.WallId, Kind, p.Opening.Offset,
                        Width, Height, Sill, p.Opening.Flip, style: Style, glazed: Glazed);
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
        var flip = PointD.Dot(cursor - a, (b - a).Normalized().Left) < wall.CenterOffset;
        var placed = OpeningPlacement.Place(level, wall.Id, desired, Width);
        var range = OpeningPlacement.Range(level, wall, Width);
        var offset = placed ?? (range is { } r ? Math.Clamp(desired, r.Min, r.Max) : (int)Math.Round(length / 2));
        var opening = new Opening("", wall.Id, Kind, offset, Width, Height, Sill, flip, Style: Style, Glazed: Glazed);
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
