using Godot;
using Hausplaner.Core.Commands;
using Hausplaner.Core.Geometry;

namespace Hausplaner.App.Editor2D;

/// <summary>
/// „Fluchten“ (K): click the reference wall, then each wall that should lie on its line; the clicked wall's ends move
/// perpendicularly onto the reference axis (removes offsets and kinks). Esc chooses a new reference.
/// </summary>
public sealed class AlignTool(FloorPlanView view, EditorContext context) : ITool
{
    private string? _referenceId;
    private string? _hoverId;

    public string Hint => _referenceId is null
        ? "Fluchten: zuerst die Wand anklicken, deren Linie gelten soll"
        : "Fluchten: Wände anklicken, die auf diese Linie sollen · Esc wählt eine neue Bezugswand";

    public bool HandleInput(InputEvent @event)
    {
        switch (@event)
        {
            case InputEventMouseMotion motion:
                _hoverId = HitTest.WallAt(context.Level, view.ToWorld(motion.Position), view.PickToleranceMm)?.Id;
                return true;
            case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } click:
                if (HitTest.WallAt(context.Level, view.ToWorld(click.Position), view.PickToleranceMm) is not { } wall) return true;
                if (_referenceId is null || context.Level.FindWall(_referenceId) is null) _referenceId = wall.Id;
                else if (wall.Id != _referenceId)
                    context.Execute(new AlignWallToCommand(context.Project, context.LevelId, _referenceId, wall.Id));
                return true;
            case InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true }:
                return Cancel();
            default:
                return false;
        }
    }

    public void Draw()
    {
        var outlines = context.Outlines.Walls;
        if (_referenceId is { } id && context.Level.FindWall(id) is { } reference)
        {
            if (outlines.TryGetValue(id, out var polygon)) view.FillPolygon(polygon, FloorPlanView.Accent);
            // The reference line, extended across the view.
            var a = context.Level.GetNode(reference.A).Position.ToPointD();
            var b = context.Level.GetNode(reference.B).Position.ToPointD();
            var dir = (b - a).Normalized();
            var far = 1e6;
            view.DrawDashedLine(view.ToScreen(a - dir * far), view.ToScreen(a + dir * far), FloorPlanView.Accent with { A = 0.7f }, 1.5f, 8);
        }
        if (_hoverId is { } hover && hover != _referenceId && outlines.TryGetValue(hover, out var hovered))
            view.OutlinePolygon(hovered, FloorPlanView.Hover, 2);
    }

    public bool Cancel()
    {
        if (_referenceId is null) return false;
        _referenceId = null;
        return true;
    }

    public void Deactivate()
    {
        _referenceId = null;
        _hoverId = null;
    }
}
