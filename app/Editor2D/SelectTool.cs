using Godot;
using Hausplaner.Core.Commands;
using Hausplaner.Core.Geometry;

namespace Hausplaner.App.Editor2D;

/// <summary>
/// Select tool (V): click selects a node or wall, dragging moves it (one undo step per drag), Entf deletes.
/// Dragged nodes snap to other nodes, walls and the grid; dragged walls move on the grid.
/// </summary>
public sealed class SelectTool(FloorPlanView view, EditorContext context) : ITool
{
    private const float DragThresholdPx = 4;

    private string? _hoverNodeId;
    private string? _hoverWallId;

    private Drag? _drag;
    private ICommand? _dragCommand;
    private SnapResult? _dragSnap;

    public string Hint =>
        "Auswählen: Klick wählt Knoten, Wand oder Raum · Ziehen verschiebt · Doppelklick auf Raum benennt · Entf löscht · Alt = feiner Fang";

    /// <summary>Raised on double click into a room: the UI focuses the room name field.</summary>
    public event Action? RoomNameEditRequested;

    public bool HandleInput(InputEvent @event)
    {
        switch (@event)
        {
            case InputEventMouseMotion motion:
                if (_drag is not null) DragTo(motion.Position);
                else UpdateHover(motion.Position);
                return true;

            case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } press:
                UpdateHover(press.Position);
                var world = view.ToWorld(press.Position);
                var roomPoint = _hoverNodeId is null && _hoverWallId is null && RoomDetection.RoomAt(context.Rooms, world) is not null
                    ? world
                    : (PointD?)null;
                context.Select(_hoverNodeId, _hoverNodeId is null ? _hoverWallId : null, roomPoint);
                if (press.DoubleClick && roomPoint is not null) RoomNameEditRequested?.Invoke();
                if (context.SelectedNodeId is { } nodeId)
                    _drag = new Drag(press.Position, [nodeId], IsWall: false, context.Level.GetNode(nodeId).Position);
                else if (context.SelectedWallId is { } wallId && context.Level.FindWall(wallId) is { } wall)
                    _drag = new Drag(press.Position, [wall.A, wall.B], IsWall: true, default);
                return true;

            case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: false }:
                EndDrag();
                return true;

            default:
                return false;
        }
    }

    private void UpdateHover(Vector2 screen)
    {
        var p = view.ToWorld(screen);
        _hoverNodeId = HitTest.NodeAt(context.Level, p, view.PickToleranceMm)?.Id;
        _hoverWallId = _hoverNodeId is null ? HitTest.WallAt(context.Level, p, view.PickToleranceMm)?.Id : null;
    }

    private void DragTo(Vector2 screen)
    {
        var drag = _drag!;
        if (!drag.Started && screen.DistanceTo(drag.PressScreen) < DragThresholdPx) return;
        drag.Started = true;

        Point2 delta;
        if (drag.IsWall)
        {
            var grid = FloorPlanView.FineMode ? 10 : 100;
            var d = view.ToWorld(screen) - view.ToWorld(drag.PressScreen);
            delta = new Point2((int)(Math.Round(d.X / grid) * grid), (int)(Math.Round(d.Y / grid) * grid));
            _dragSnap = null;
        }
        else
        {
            var snap = view.Snap(screen, null, drag.NodeIds.ToHashSet());
            delta = snap.Point - drag.NodeStart;
            _dragSnap = snap;
        }

        var command = new MoveNodesCommand(context.Project, context.LevelId, drag.NodeIds, delta);
        _dragCommand = context.Stack.Amend(_dragCommand, command) ? command : null;
    }

    private void EndDrag()
    {
        _drag = null;
        _dragCommand = null;
        _dragSnap = null;
    }

    public void Draw()
    {
        var outlines = context.Outlines.Walls;
        if (_drag is null && _hoverWallId is { } hw && hw != context.SelectedWallId && outlines.TryGetValue(hw, out var hoverPoly))
            view.OutlinePolygon(hoverPoly, FloorPlanView.Hover, 2);
        if (context.SelectedWallId is { } sw && outlines.TryGetValue(sw, out var selPoly))
        {
            view.FillPolygon(selPoly, FloorPlanView.Accent);
            var wall = context.Level.FindWall(sw)!;
            var a = context.Level.GetNode(wall.A).Position.ToPointD();
            var b = context.Level.GetNode(wall.B).Position.ToPointD();
            view.DrawLabel(view.ToScreen((a + b) * 0.5) + new Vector2(0, -22), Format.Metres(PointD.Distance(a, b)), FloorPlanView.Accent);
        }

        foreach (var node in context.Level.Nodes)
        {
            var p = view.ToScreen(node.Position);
            var selected = node.Id == context.SelectedNodeId;
            var hovered = node.Id == _hoverNodeId;
            var radius = selected || hovered ? 5f : 3.5f;
            view.DrawCircle(p, radius, Colors.White);
            view.DrawArc(p, radius, 0, Mathf.Tau, 16,
                selected ? FloorPlanView.Accent : hovered ? FloorPlanView.Hover : FloorPlanView.WallFill, 1.5f, true);
        }

        if (_dragSnap is { Kind: not SnapKind.Grid } snap) view.DrawSnapMarker(snap);
        if (_drag is { Started: true, IsWall: false } drag) DrawConnectedLengths(drag.NodeIds[0]);
    }

    /// <summary>Live dimensions of the walls at a dragged node.</summary>
    private void DrawConnectedLengths(string nodeId)
    {
        var level = context.Level;
        if (level.FindNode(nodeId) is not { } node) return;
        foreach (var wall in level.WallsAt(nodeId))
        {
            var a = node.Position.ToPointD();
            var b = level.GetNode(wall.Other(nodeId)).Position.ToPointD();
            view.DrawLabel(view.ToScreen((a + b) * 0.5), Format.Metres(PointD.Distance(a, b)), FloorPlanView.Accent);
        }
    }

    public bool Cancel()
    {
        if (_drag is { Started: true })
        {
            if (_dragCommand is not null) context.Stack.Undo();
            EndDrag();
            return true;
        }
        if (context.SelectedNodeId is not null || context.SelectedWallId is not null)
        {
            context.ClearSelection();
            return true;
        }
        return false;
    }

    public void Deactivate()
    {
        EndDrag();
        _hoverNodeId = _hoverWallId = null;
    }

    private sealed record Drag(Vector2 PressScreen, string[] NodeIds, bool IsWall, Point2 NodeStart)
    {
        public bool Started { get; set; }
    }
}
