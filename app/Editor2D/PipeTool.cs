using Godot;
using Hausplaner.Core.Commands;
using Hausplaner.Core.Geometry;

namespace Hausplaner.App.Editor2D;

/// <summary>
/// Pipe tool (I): click points of a pipe run; a click on the last point again (or Enter, or a right click) finishes it.
/// A point clicked twice on its own becomes a downpipe (Fall-/Steigleitung). Points snap like walls and also to the
/// pipe points of this level and the levels above and below, so a route continues through the ceiling.
/// Backspace removes the last point. The kind comes from the panel.
/// </summary>
public sealed class PipeTool(FloorPlanView view, EditorContext context) : ITool
{
    private readonly List<Point2> _points = new();
    private SnapResult? _hover;

    public string Hint => _points.Count == 0
        ? $"Leitung ({Core.Model.Pipe.Name(context.NewPipeKind)}): Startpunkt klicken · gleichen Punkt nochmal = Fallleitung"
        : "Leitung: weitere Punkte klicken · letzten Punkt nochmal klicken oder Enter = fertig · Rücktaste = Punkt zurück";

    public bool HandleInput(InputEvent @event)
    {
        switch (@event)
        {
            case InputEventMouseMotion motion:
                _hover = Snap(motion.Position);
                return true;
            case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } click:
                var p = Snap(click.Position).Point;
                if (_points.Count > 0 && p == _points[^1]) Finish();
                else _points.Add(p);
                _hover = Snap(click.Position);
                return true;
            case InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true }:
                if (_points.Count == 0) return false;
                if (_points.Count == 1) return Cancel();
                Finish();
                return true;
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
                return true;
            default:
                return false;
        }
    }

    private void Finish()
    {
        if (_points.Count == 0) return;
        var command = new AddPipeCommand(context.Project, context.LevelId, context.NewPipeKind, _points.ToArray());
        _points.Clear();
        if (context.Stack.Execute(command)) context.Select(null, null, pipeId: command.PipeId);
    }

    /// <summary>The editor's snapping, but a pipe point here or one level up or down nearby wins.</summary>
    private SnapResult Snap(Vector2 screen)
    {
        var snap = view.Snap(screen, _points.Count > 0 ? _points[^1] : null);
        if (FloorPlanView.FineMode) return snap;
        var p = view.ToWorld(screen);
        Point2? best = null;
        var bestDistance = view.SnapToleranceMm;
        var levels = new[] { context.Level, context.LevelBelow, context.Project.LevelAbove(context.Level) };
        foreach (var pipe in levels.SelectMany(l => l?.Pipes ?? []))
            foreach (var q in pipe.Path)
            {
                var d = PointD.Distance(p, q.ToPointD());
                if (d < bestDistance) (best, bestDistance) = (q, d);
            }
        return best is { } hit ? new SnapResult(hit, SnapKind.Node) : snap;
    }

    public void Draw()
    {
        var color = FloorPlanView.PipeColor(context.NewPipeKind);
        if (_points.Count > 0)
        {
            var path = _hover is { } h && h.Point != _points[^1] ? [.. _points, h.Point] : _points.ToArray();
            if (path.Length > 1) view.DrawPipe(context.NewPipeKind, path, color with { A = 0.8f });
            view.DrawArc(view.ToScreen(_points[^1]), 6, 0, Mathf.Tau, 20, color, 2, true);
            if (_points.Count == 1)
                view.DrawLabel(view.ToScreen(_points[0]) + new Vector2(0, -22), "nochmal klicken = Fallleitung", color);
        }
        if (_hover is { } hover) view.DrawSnapMarker(hover);
    }

    public bool Cancel()
    {
        if (_points.Count == 0) return false;
        _points.Clear();
        return true;
    }

    public void Deactivate()
    {
        _points.Clear();
        _hover = null;
    }
}
