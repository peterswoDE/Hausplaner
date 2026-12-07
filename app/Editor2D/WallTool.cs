using Godot;
using Hausplaner.Core.Commands;
using Hausplaner.Core.Geometry;

namespace Hausplaner.App.Editor2D;

/// <summary>
/// Wall tool (W): click-click-click draws a chain; double click, right click or Esc ends it;
/// clicking the chain's start point closes it.
/// </summary>
public sealed class WallTool(FloorPlanView view, EditorContext context) : ITool
{
    private Point2? _start;
    private Point2? _chainFirst;
    private SnapResult? _hover;

    public string Hint => _start is null
        ? "Wand: Startpunkt klicken · Alt = feiner Fang"
        : "Wand: nächsten Punkt klicken · Doppelklick, Rechtsklick oder Esc beendet · Klick auf Startpunkt schließt";

    public bool HandleInput(InputEvent @event)
    {
        switch (@event)
        {
            case InputEventMouseMotion motion:
                _hover = view.Snap(motion.Position, _start);
                return true;

            case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } click:
                if (click.DoubleClick)
                {
                    EndChain();
                    return true;
                }
                var p = view.Snap(click.Position, _start).Point;
                if (_start is not { } start)
                {
                    _start = _chainFirst = p;
                }
                else if (p != start)
                {
                    context.Execute(new AddWallCommand(context.Project, context.LevelId, start, p, context.WallThickness));
                    if (p == _chainFirst) EndChain();
                    else _start = p;
                }
                _hover = view.Snap(click.Position, _start);
                return true;

            case InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true }:
                EndChain();
                return true;

            default:
                return false;
        }
    }

    public void Draw()
    {
        if (_hover is not { } hover) return;
        if (_start is { } start && start != hover.Point)
        {
            var a = start.ToPointD();
            var b = hover.Point.ToPointD();
            var rect = FloorPlanView.WallRectangle(a, b, context.WallThickness);
            view.FillPolygon(rect, FloorPlanView.Accent with { A = 0.35f });
            view.OutlinePolygon(rect, FloorPlanView.Accent, 1.5f);
            view.DrawLabel(view.ToScreen((a + b) * 0.5) + new Vector2(0, -22), Format.Metres(PointD.Distance(a, b)), FloorPlanView.WallFill);
        }
        if (_chainFirst is { } first && _start is not null)
            view.DrawArc(view.ToScreen(first), 5, 0, Mathf.Tau, 16, FloorPlanView.Accent, 1.5f, true);
        view.DrawSnapMarker(hover);
    }

    public bool Cancel()
    {
        if (_start is null) return false;
        EndChain();
        return true;
    }

    public void Deactivate()
    {
        EndChain();
        _hover = null;
    }

    private void EndChain()
    {
        _start = null;
        _chainFirst = null;
    }
}
