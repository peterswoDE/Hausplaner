using Godot;
using Hausplaner.Core.Commands;
using Hausplaner.Core.Geometry;

namespace Hausplaner.App.Editor2D;

/// <summary>
/// Stair tool (T): click the bottom of the stair, then the walking direction follows the cursor. The last flight gets
/// the length the stair needs (from max. riser and tread). A click at or beyond the end finishes the stair (straight);
/// a click before the end sets a corner with a landing there (L, up to two: U). Double-click or Enter finishes too;
/// Backspace removes the last corner. Stairs lead to the level above.
/// </summary>
public sealed class StairTool(FloorPlanView view, EditorContext context) : ITool
{
    private readonly List<Point2> _points = new();
    private bool _addedByLastClick;
    private List<Point2>? _preview;
    private StairGeometry? _previewGeometry;
    private SnapResult? _hover;
    private Point2? _corner;

    public string Hint => _points.Count == 0
        ? $"Treppe: unteren Antritt klicken · Breite {Format.Metres(context.StairWidth)} · führt ins Geschoss darüber"
        : _points.Count < 3
            ? "Treppe: Richtung mit der Maus · Klick am Treppenende setzt sie gerade · Klick davor setzt dort ein Podest (L/U) · Enter fertig · Rücktaste zurück · Esc bricht ab"
            : "Treppe: Doppelklick, Klick oder Enter fertig · Rücktaste zurück · Esc bricht ab";

    private int Width => context.StairWidth;

    public bool HandleInput(InputEvent @event)
    {
        switch (@event)
        {
            case InputEventMouseMotion motion:
                Update(motion.Position);
                return true;

            case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } press:
                Update(press.Position);
                if (_points.Count == 0)
                {
                    _points.Add(view.Snap(press.Position, null).Point);
                    _addedByLastClick = false;
                }
                else if (press.DoubleClick)
                {
                    if (_addedByLastClick) _points.RemoveAt(_points.Count - 1);
                    Update(press.Position);
                    Finish();
                }
                else if (_points.Count >= 3)
                {
                    Finish();
                }
                else if (_corner is { } corner)
                {
                    _points.Add(corner);
                    _addedByLastClick = true;
                }
                else
                {
                    Finish();
                }
                Update(press.Position);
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
                Finish();
                return true;
            case Key.Backspace:
                _points.RemoveAt(_points.Count - 1);
                _preview = null;
                return true;
            default:
                return false;
        }
    }

    /// <summary>Direction of the next flight: an axis direction for the first, a right angle to the previous one after that.</summary>
    private Point2 Direction(PointD cursor)
    {
        var last = _points[^1].ToPointD();
        var d = cursor - last;
        if (_points.Count == 1)
            return Math.Abs(d.X) >= Math.Abs(d.Y) ? new Point2(Math.Sign(d.X) is 0 ? 1 : Math.Sign(d.X), 0) : new Point2(0, Math.Sign(d.Y));
        var prev = _points[^1] - _points[^2];
        var left = new Point2(-Math.Sign(prev.Y), Math.Sign(prev.X));
        return PointD.Dot(d, left.ToPointD()) >= 0 ? left : new Point2(-left.X, -left.Y);
    }

    /// <summary>Corner at the cursor's distance, snapped so the flight before it holds whole treads.</summary>
    private Point2? Corner(PointD cursor)
    {
        var dir = Direction(cursor);
        var last = _points[^1];
        var tread = context.Project.Settings.Tread;
        var fixedPart = (_points.Count == 1 ? 0 : Width / 2) + Width / 2;
        var along = PointD.Dot(cursor - last.ToPointD(), dir.ToPointD());
        var treads = Math.Max(_points.Count == 1 ? 1 : 0, (int)Math.Round((along - fixedPart) / tread));
        var length = fixedPart + treads * tread;
        var corner = last + new Point2(dir.X * length, dir.Y * length);
        return StairLayout.Validate([.. _points, corner, corner + Perpendicular(dir)], Width) is null ? corner : null;
    }

    private Point2 Perpendicular(Point2 dir) => new(-dir.Y * Width, dir.X * Width);

    private void Update(Vector2 screen)
    {
        _hover = view.Snap(screen, null);
        if (_points.Count == 0)
        {
            _preview = null;
            _previewGeometry = null;
            _corner = null;
            return;
        }
        var cursor = view.ToWorld(screen);
        var dir = Direction(cursor);
        var climb = StairLayout.ClimbHeight(context.Level);
        var length = StairLayout.SuggestLastLength(_points, Width, climb, context.Project.Settings);
        var path = _points.Append(_points[^1] + new Point2(dir.X * length, dir.Y * length)).ToList();
        // Cursor clearly before the end of the flight: a click there sets a corner (landing) instead of finishing.
        var along = PointD.Dot(cursor - _points[^1].ToPointD(), dir.ToPointD());
        _corner = _points.Count < 3 && along < length - context.Project.Settings.Tread / 2.0 ? Corner(cursor) : null;
        _preview = StairLayout.Validate(path, Width) is null ? path : null;
        _previewGeometry = _preview is null ? null
            : StairLayout.Compute(new Core.Model.Stair("", _preview, Width), context.Level, context.Project.Settings);
    }

    private void Finish()
    {
        if (_preview is { } path)
        {
            var command = new AddStairCommand(context.Project, context.LevelId, path, Width, context.NewStairFloating);
            if (context.Stack.Execute(command)) context.Select(null, null, null, null, null, command.StairId);
        }
        _points.Clear();
        _preview = null;
        _previewGeometry = null;
        _corner = null;
    }

    public void Draw()
    {
        if (_previewGeometry is { } g)
        {
            foreach (var path in g.Footprint) view.FillPolygon(path, FloorPlanView.Accent with { A = 0.15f });
            foreach (var step in g.Steps) view.OutlinePolygon(step.Polygon, FloorPlanView.Accent, step.IsLanding ? 1.5f : 1);
            var line = g.Stair.Path.Select(p => view.ToScreen(p)).ToArray();
            view.DrawPolyline(line, FloorPlanView.Accent, 2, true);
            var color = g.Warning is null ? FloorPlanView.Accent : FloorPlanView.Warning;
            view.DrawLabel(line[^1] + new Vector2(0, -20), $"{g.Risers} × {g.RiserHeight:0} mm", color);
        }
        if (_points.Count == 0 && _hover is { } hover) view.DrawSnapMarker(hover);
        if (_corner is { } corner && _preview is not null)
        {
            var p = view.ToScreen(corner);
            view.DrawArc(p, 6, 0, Mathf.Tau, 20, FloorPlanView.Accent, 2, true);
            view.DrawLabel(p + new Vector2(0, -20), "Podest hier", FloorPlanView.Accent);
        }
    }

    public bool Cancel()
    {
        if (_points.Count == 0) return false;
        _points.Clear();
        _preview = null;
        _previewGeometry = null;
        _corner = null;
        return true;
    }

    public void Deactivate()
    {
        Cancel();
        _hover = null;
    }
}
