using Godot;
using Hausplaner.Core.Commands;
using Hausplaner.Core.Geometry;

namespace Hausplaner.App.Editor2D;

/// <summary>
/// Floor zone tool (P): drag a rectangle, or click the corners of a polygon and close it by clicking the first point,
/// double-clicking or pressing Enter. The new zone is selected; its height then changes with the mouse wheel.
/// </summary>
public sealed class ZoneTool(FloorPlanView view, EditorContext context) : ITool
{
    private const float DragThresholdPx = 4;
    private const float CloseRadiusPx = 10;

    private readonly List<Point2> _points = new();
    private Vector2 _pressScreen;
    private bool _pressed;
    private bool _dragging;
    private SnapResult? _hover;

    public string Hint => _points.Count == 0
        ? $"Podest/Bodenzone: Rechteck aufziehen oder Eckpunkte klicken · neue Höhe {Format.Height(context.NewZoneHeight)} · Mausrad über der Auswahl ändert die Höhe"
        : "Bodenzone: weitere Ecken klicken · erster Punkt, Doppelklick oder Enter schließt · Rücktaste entfernt den letzten Punkt · Esc bricht ab";

    public bool HandleInput(InputEvent @event)
    {
        switch (@event)
        {
            case InputEventMouseMotion motion:
                _hover = view.Snap(motion.Position, _points.Count > 0 && !_dragging ? _points[^1] : null);
                if (_pressed && _points.Count == 1 && motion.Position.DistanceTo(_pressScreen) >= DragThresholdPx) _dragging = true;
                return true;

            case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } press:
                var p = view.Snap(press.Position, _points.Count > 0 ? _points[^1] : null).Point;
                if (press.DoubleClick && _points.Count >= 3)
                {
                    Finish(_points.ToList());
                    return true;
                }
                if (_points.Count >= 3 && view.ToScreen(_points[0]).DistanceTo(press.Position) <= CloseRadiusPx)
                {
                    Finish(_points.ToList());
                    return true;
                }
                if (_points.Count == 0 || _points[^1] != p) _points.Add(p);
                _pressed = true;
                _pressScreen = press.Position;
                _dragging = false;
                return true;

            case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: false } release:
                _pressed = false;
                if (_dragging && _points.Count == 1)
                {
                    var c = _points[0];
                    var q = view.Snap(release.Position, null).Point;
                    _dragging = false;
                    if (c.X != q.X && c.Y != q.Y) Finish([c, new Point2(q.X, c.Y), q, new Point2(c.X, q.Y)]);
                    else _points.Clear();
                }
                return true;

            case InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true }:
                return Cancel();

            default:
                return false;
        }
    }

    public bool HandleKey(InputEventKey key)
    {
        if (_points.Count == 0) return false;
        switch (key.Keycode)
        {
            case Key.Enter or Key.KpEnter:
                if (_points.Count >= 3) Finish(_points.ToList());
                return true;
            case Key.Backspace:
                _points.RemoveAt(_points.Count - 1);
                return true;
            default:
                return false;
        }
    }

    private void Finish(List<Point2> polygon)
    {
        _points.Clear();
        _dragging = _pressed = false;
        var command = new AddFloorZoneCommand(context.Project, context.LevelId, polygon, context.NewZoneHeight, context.NewZoneEdge);
        if (context.Stack.Execute(command)) context.Select(null, null, null, command.ZoneId);
    }

    public void Draw()
    {
        if (_hover is not { } hover) return;
        var preview = _dragging && _points.Count == 1
            ? Rectangle(_points[0], hover.Point)
            : _points.Append(hover.Point).ToList();
        if (preview.Count >= 3)
        {
            var screen = preview.Select(view.ToScreen).ToArray();
            if (Geometry2D.TriangulatePolygon(screen).Length > 0)
                view.DrawColoredPolygon(screen, FloorPlanView.Accent with { A = 0.18f });
        }
        if (preview.Count >= 2)
        {
            var screen = preview.Select(view.ToScreen).ToList();
            if (_dragging) screen.Add(screen[0]);
            view.DrawPolyline(screen.ToArray(), FloorPlanView.Accent, 2, true);
            if (!_dragging && preview.Count >= 3)
                view.DrawDashedLine(screen[^1], screen[0], FloorPlanView.Accent with { A = 0.5f }, 1.5f, 6);
        }
        if (_points.Count >= 3 && !_dragging)
            view.DrawArc(view.ToScreen(_points[0]), CloseRadiusPx, 0, Mathf.Tau, 24, FloorPlanView.Accent, 1.5f, true);
        if (_dragging && _points.Count == 1)
        {
            var c = _points[0];
            var w = Math.Abs(hover.Point.X - c.X);
            var h = Math.Abs(hover.Point.Y - c.Y);
            view.DrawLabel(view.ToScreen((c.ToPointD() + hover.Point.ToPointD()) * 0.5),
                $"{Format.Metres(w)} × {Format.Metres(h)}", FloorPlanView.Accent);
        }
        else if (_points.Count > 0)
        {
            var last = _points[^1];
            view.DrawLabel(view.ToScreen((last.ToPointD() + hover.Point.ToPointD()) * 0.5) + new Vector2(0, -18),
                Format.Metres((hover.Point - last).Length), FloorPlanView.Accent);
        }
        view.DrawSnapMarker(hover);
    }

    private static List<Point2> Rectangle(Point2 c, Point2 q) => [c, new Point2(q.X, c.Y), q, new Point2(c.X, q.Y)];

    public bool Cancel()
    {
        if (_points.Count == 0) return false;
        _points.Clear();
        _dragging = _pressed = false;
        return true;
    }

    public void Deactivate()
    {
        Cancel();
        _hover = null;
    }
}
