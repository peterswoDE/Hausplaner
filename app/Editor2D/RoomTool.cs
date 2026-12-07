using Godot;
using Hausplaner.Core.Commands;
using Hausplaner.Core.Geometry;

namespace Hausplaner.App.Editor2D;

/// <summary>
/// Room tool (R): drag a rectangle (or click two corners) → four walls. Joins existing walls like the wall tool.
/// </summary>
public sealed class RoomTool(FloorPlanView view, EditorContext context) : ITool
{
    private const float DragThresholdPx = 4;

    private Point2? _corner;
    private Vector2 _pressScreen;
    private bool _dragging;
    private SnapResult? _hover;

    public string Hint => _corner is null
        ? "Raum: Rechteck aufziehen oder erste Ecke klicken · Alt = feiner Fang"
        : "Raum: gegenüberliegende Ecke klicken bzw. loslassen · Esc bricht ab";

    public bool HandleInput(InputEvent @event)
    {
        switch (@event)
        {
            case InputEventMouseMotion motion:
                _hover = view.Snap(motion.Position, null);
                if (_corner is not null && motion.Position.DistanceTo(_pressScreen) >= DragThresholdPx) _dragging = true;
                return true;

            case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } press:
                var p = view.Snap(press.Position, null).Point;
                if (_corner is null)
                {
                    _corner = p;
                    _pressScreen = press.Position;
                    _dragging = false;
                }
                else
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

    private void Finish(Point2 p)
    {
        if (_corner is { } c && c.X != p.X && c.Y != p.Y)
            context.Execute(new AddRectangleCommand(context.Project, context.LevelId, c, p, context.WallThickness, context.NewWallLoadBearing,
                context.NewRectangleAlign));
        _corner = null;
        _dragging = false;
    }

    public void Draw()
    {
        if (_hover is not { } hover) return;
        if (_corner is { } c && c.X != hover.Point.X && c.Y != hover.Point.Y)
        {
            var a = c.ToPointD();
            var b = new PointD(hover.Point.X, c.Y);
            var d = hover.Point.ToPointD();
            var e = new PointD(c.X, hover.Point.Y);
            // a → b → d → e is counter-clockwise when the signed area is positive: the inside is then to the left.
            var ccw = (b.X - a.X) * (d.Y - a.Y) - (b.Y - a.Y) * (d.X - a.X) > 0;
            var align = context.NewRectangleAlign switch
            {
                RectangleAlign.Inside => ccw ? Core.Model.WallAlign.Left : Core.Model.WallAlign.Right,
                RectangleAlign.Outside => ccw ? Core.Model.WallAlign.Right : Core.Model.WallAlign.Left,
                _ => Core.Model.WallAlign.Center,
            };
            foreach (var (from, to) in new[] { (a, b), (b, d), (d, e), (e, a) })
            {
                var rect = FloorPlanView.WallRectangle(from, to, context.WallThickness, align);
                view.FillPolygon(rect, FloorPlanView.Accent with { A = 0.35f });
            }
            var width = Math.Abs(hover.Point.X - c.X);
            var height = Math.Abs(hover.Point.Y - c.Y);
            view.DrawLabel(view.ToScreen((a + b) * 0.5) + new Vector2(0, -22), Format.Metres(width), FloorPlanView.WallFill);
            view.DrawLabel(view.ToScreen((b + d) * 0.5) + new Vector2(hover.Point.X > c.X ? 44 : -44, 0), Format.Metres(height), FloorPlanView.WallFill);
            view.DrawLabel(view.ToScreen((a + d) * 0.5), $"≈ {Format.SquareMetres((double)width * height)}", FloorPlanView.Accent);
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
