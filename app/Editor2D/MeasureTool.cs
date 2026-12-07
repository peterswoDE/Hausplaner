using Godot;
using Hausplaner.Core.Geometry;

namespace Hausplaner.App.Editor2D;

/// <summary>
/// Measure tool (L): click two points (with the usual snapping: nodes, wall faces, grid, 0/45/90°); the distance,
/// Δx/Δy and the angle stay visible until the next measurement. Changes nothing in the model.
/// </summary>
public sealed class MeasureTool(FloorPlanView view, EditorContext context) : ITool
{
    private Point2? _start;
    private Point2? _end;
    private SnapResult? _hover;

    public string Hint => _start is null || _end is not null
        ? "Messen: ersten Punkt klicken (fängt Knoten, Wandkanten, Raster) · Alt = feiner Fang"
        : "Messen: zweiten Punkt klicken · Esc bricht ab";

    public bool HandleInput(InputEvent @event)
    {
        switch (@event)
        {
            case InputEventMouseMotion motion:
                _hover = Snap(motion.Position);
                return true;
            case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } click:
                var p = Snap(click.Position).Point;
                if (_start is null || _end is not null)
                {
                    _start = p;
                    _end = null;
                }
                else if (p != _start)
                {
                    _end = p;
                }
                _hover = Snap(click.Position);
                return true;
            case InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true }:
                return Cancel();
            default:
                return false;
        }
    }

    /// <summary>The editor's snapping; where it only finds the grid, a wall face nearby wins (clear widths).</summary>
    private SnapResult Snap(Vector2 screen)
    {
        var snap = view.Snap(screen, _end is null ? _start : null);
        if (FloorPlanView.FineMode || snap.Kind is not (SnapKind.Grid or SnapKind.None)) return snap;
        var p = view.ToWorld(screen);
        PointD? best = null;
        var bestDistance = view.SnapToleranceMm;
        foreach (var polygon in context.Outlines.Walls.Values)
            for (var i = 0; i < polygon.Length; i++)
            {
                var q = SegmentMath.ClosestPoint(p, polygon[i], polygon[(i + 1) % polygon.Length]);
                var d = PointD.Distance(p, q);
                if (d < bestDistance) (best, bestDistance) = (q, d);
            }
        return best is { } face ? new SnapResult(new Point2((int)Math.Round(face.X), (int)Math.Round(face.Y)), SnapKind.Wall) : snap;
    }

    public void Draw()
    {
        if (_start is { } start && (_end ?? _hover?.Point) is { } end && end != start)
        {
            var a = start.ToPointD();
            var b = end.ToPointD();
            var (sa, sb) = (view.ToScreen(a), view.ToScreen(b));
            var color = FloorPlanView.Accent;
            // Δx/Δy as thin helper lines, the measured distance bold with end ticks.
            var corner = view.ToScreen(new PointD(b.X, a.Y));
            if (a.X != b.X && a.Y != b.Y)
            {
                view.DrawDashedLine(sa, corner, color with { A = 0.5f }, 1, 5);
                view.DrawDashedLine(corner, sb, color with { A = 0.5f }, 1, 5);
                view.DrawLabel((sa + corner) / 2 + new Vector2(0, 14), $"Δx {Format.Metres(Math.Abs(b.X - a.X))}", color with { A = 0.8f });
                view.DrawLabel((corner + sb) / 2 + new Vector2(sb.X >= sa.X ? 52 : -52, 0), $"Δy {Format.Metres(Math.Abs(b.Y - a.Y))}", color with { A = 0.8f });
            }
            view.DrawLine(sa, sb, color, 2, true);
            var dir = (sb - sa).Normalized();
            var tick = new Vector2(-dir.Y, dir.X) * 7;
            view.DrawLine(sa - tick, sa + tick, color, 2, true);
            view.DrawLine(sb - tick, sb + tick, color, 2, true);
            var angle = Math.Atan2(b.Y - a.Y, b.X - a.X) * 180 / Math.PI;
            if (angle < 0) angle += 360;
            view.DrawLabel((sa + sb) / 2 + new Vector2(0, -22), $"{Format.Metres(PointD.Distance(a, b))}  ·  {angle:0.#}°", color);
        }
        if (_start is { } s && _end is null) view.DrawArc(view.ToScreen(s), 4, 0, Mathf.Tau, 16, FloorPlanView.Accent, 2, true);
        if (_hover is { } hover) view.DrawSnapMarker(hover);
    }

    public bool Cancel()
    {
        if (_start is null) return false;
        _start = _end = null;
        return true;
    }

    public void Deactivate()
    {
        _start = _end = null;
        _hover = null;
    }
}
