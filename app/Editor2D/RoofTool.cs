using Godot;
using Hausplaner.Core.Commands;
using Hausplaner.Core.Geometry;
using Hausplaner.Core.Model;

namespace Hausplaner.App.Editor2D;

/// <summary>
/// Roof tool (A): drag a rectangle (or click two corners) along the outer walls → a roof of the last used form and pitch.
/// Double click covers all walls of the level. The walls on the eaves line get „Bis unters Dach“.
/// </summary>
public sealed class RoofTool(FloorPlanView view, EditorContext context) : ITool
{
    private const float DragThresholdPx = 4;

    private Point2? _corner;
    private Vector2 _pressScreen;
    private bool _dragging;
    private SnapResult? _hover;

    public string Hint => _corner is null
        ? $"Dach ({Roof.KindName(context.NewRoofKind)}): Rechteck über die Außenwände aufziehen · Doppelklick = ganzes Geschoss · Form und Neigung danach im Panel"
        : "Dach: gegenüberliegende Ecke klicken bzw. loslassen · Esc bricht ab";

    public bool HandleInput(InputEvent @event)
    {
        switch (@event)
        {
            case InputEventMouseMotion motion:
                _hover = view.Snap(motion.Position, null);
                if (_corner is not null && motion.Position.DistanceTo(_pressScreen) >= DragThresholdPx) _dragging = true;
                return true;

            case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true, DoubleClick: true }:
                _corner = null;
                _dragging = false;
                CoverLevel();
                return true;

            case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } press:
                var p = view.Snap(press.Position, null).Point;
                if (_corner is null)
                {
                    _corner = p;
                    _pressScreen = press.Position;
                    _dragging = false;
                }
                else if (p != _corner)
                {
                    Finish(p); // second click of click-click mode
                }
                return true;

            case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: false } release when _corner is not null && _dragging:
                Finish(view.Snap(release.Position, null).Point);
                return true;

            case InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true }:
                return Cancel();

            default:
                return false;
        }
    }

    /// <summary>Roof over the bounding rectangle of all wall axes of the level.</summary>
    private void CoverLevel()
    {
        var nodes = context.Level.Nodes;
        if (nodes.Count == 0) return;
        Add(new Point2(nodes.Min(n => n.X), nodes.Min(n => n.Y)), new Point2(nodes.Max(n => n.X), nodes.Max(n => n.Y)));
    }

    private void Finish(Point2 p)
    {
        if (_corner is { } c) Add(c, p);
        _corner = null;
        _dragging = false;
    }

    private void Add(Point2 a, Point2 b)
    {
        var command = new AddRoofCommand(context.Project, context.LevelId, a, b, context.NewRoofKind, context.NewRoofPitch);
        if (context.Stack.Execute(command)) context.Select(null, null, roofId: command.RoofId);
    }

    public void Draw()
    {
        if (_hover is not { } hover) return;
        if (_corner is { } c && c.X != hover.Point.X && c.Y != hover.Point.Y)
        {
            var roof = Roof.Create("preview", c, hover.Point, context.NewRoofKind, context.NewRoofPitch);
            var valid = RoofLayout.Validate(roof) is null;
            var color = valid ? FloorPlanView.Accent : FloorPlanView.Warning;
            var geometry = RoofLayout.Compute(roof, context.Level);
            view.FillPolygon(geometry.Outline, color with { A = 0.12f });
            view.OutlinePolygon(geometry.Outline, color, 1.5f);
            foreach (var (a, b) in geometry.Lines) view.DrawLine(view.ToScreen(a), view.ToScreen(b), color, 1.5f, true);
            PointD[] eaves = [roof.Min.ToPointD(), new(roof.Max.X, roof.Min.Y), roof.Max.ToPointD(), new(roof.Min.X, roof.Max.Y)];
            var screen = eaves.Select(view.ToScreen).Append(view.ToScreen(eaves[0])).ToArray();
            for (var i = 0; i + 1 < screen.Length; i++) view.DrawDashedLine(screen[i], screen[i + 1], color, 1, 6);
            view.DrawLabel(view.ToScreen((eaves[0] + eaves[1]) * 0.5) + new Vector2(0, 22), Format.Metres(roof.Width), color);
            view.DrawLabel(view.ToScreen((eaves[1] + eaves[2]) * 0.5) + new Vector2(44, 0), Format.Metres(roof.Depth), color);
            view.DrawLabel(view.ToScreen((eaves[0] + eaves[2]) * 0.5),
                valid ? $"{Roof.KindName(roof.Kind)} · First {Format.Metres(geometry.TopMm)}" : RoofLayout.Validate(roof)!, color);
        }
        view.DrawSnapMarker(hover);
    }

    public bool Cancel()
    {
        if (_corner is null) return false;
        _corner = null;
        _dragging = false;
        return true;
    }

    public void Deactivate()
    {
        _corner = null;
        _dragging = false;
        _hover = null;
    }
}
