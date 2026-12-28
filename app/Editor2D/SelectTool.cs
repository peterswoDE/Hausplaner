using Godot;
using Hausplaner.Core.Commands;
using Hausplaner.Core.Geometry;
using Hausplaner.Core.Model;

namespace Hausplaner.App.Editor2D;

/// <summary>
/// Select tool (V): click selects a node, wall, floor zone or room (in that priority), dragging moves it
/// (one undo step per drag), Entf deletes. Dragged nodes snap to other nodes, walls and the grid;
/// dragged walls and zones move on the grid.
/// </summary>
public sealed class SelectTool(FloorPlanView view, EditorContext context) : ITool
{
    private const float DragThresholdPx = 4;

    private string? _hoverNodeId;
    private string? _hoverWallId;
    private string? _hoverZoneId;
    private string? _hoverOpeningId;
    private string? _hoverStairId;
    private string? _hoverRoofId;
    private string? _hoverFurnitureId;
    private string? _hoverPipeId;
    /// <summary>Roof edge under the cursor (0 south, 1 east, 2 north, 3 west), −1 for ridge/hip lines (move).</summary>
    private int _hoverRoofEdge = -1;

    private Drag? _drag;
    private Frame? _frame;
    private ICommand? _dragCommand;
    private SnapResult? _dragSnap;

    public string Hint =>
        _frame is { Started: true }
            ? "Rahmen: alles, was ganz darin liegt, wird ausgewählt · Shift = zur Auswahl hinzufügen"
            : !context.Group.IsEmpty
            ? $"{context.Group.Count} Elemente: Ziehen verschiebt alle · Shift+Klick nimmt dazu/heraus · Strg+C kopiert, Strg+V fügt am Mauszeiger ein · Entf löscht"
            : context.SelectedZoneId is not null
            ? "Bodenzone: Mausrad ändert die Höhe (±1 cm, Shift ±10 cm) · Ziehen verschiebt · Entf löscht"
            : context.SelectedWallId is { } lockedId && context.Level.FindWall(lockedId) is { Locked: true }
            ? "Wand ist fixiert: sie und ihre Endpunkte lassen sich nicht verschieben · „Fixiert“ im Panel lösen"
            : context.SelectedWallId is not null
            ? "Wand: Ziehen verschiebt sie parallel (quer zur Wand) · Shift = frei verschieben · Lage zur Achse, Dicke usw. im Panel · Entf löscht"
            : context.SelectedFurnitureId is not null
            ? "Möbel: Ziehen verschiebt (an Wänden mit dem Rücken zur Wand, Alt = frei) · Q dreht um 90° · Mausrad dreht in 15°-Schritten · Strg+D dupliziert · Entf löscht"
            : context.SelectedPipeId is not null
            ? "Leitung: Ziehen verschiebt sie · Art im Panel · Entf löscht"
            : context.SelectedRoofId is not null
            ? "Dach: an First/Grat ziehen verschiebt · an der Dachkante ziehen ändert die Größe · Entf löscht"
            : "Auswählen: Klick wählt Knoten, Wand, Bodenzone oder Raum · Ziehen verschiebt · Rahmen aufziehen oder Shift+Klick wählt mehrere · Doppelklick auf Raum benennt · Entf löscht";

    /// <summary>Raised on double click into a room: the UI focuses the room name field.</summary>
    public event Action? RoomNameEditRequested;

    public bool HandleInput(InputEvent @event)
    {
        switch (@event)
        {
            case InputEventMouseMotion motion:
                if (_frame is not null)
                {
                    _frame.Current = motion.Position;
                    _frame.Started |= motion.Position.DistanceTo(_frame.Start) >= DragThresholdPx;
                }
                else if (_drag is not null) DragTo(motion.Position);
                else UpdateHover(motion.Position);
                return true;

            case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } press:
                UpdateHover(press.Position);
                var world = view.ToWorld(press.Position);
                var hoverId = HoveredElementId;
                if (press.ShiftPressed && !press.DoubleClick)
                {
                    // Shift+click: element in or out of the group; on empty space: a frame that adds.
                    if (hoverId is not null) context.SelectGroup(context.SelectionAsSet().Toggle(context.Level, hoverId));
                    else _frame = new Frame(press.Position, context.SelectionAsSet());
                    return true;
                }
                if (!context.Group.IsEmpty && hoverId is not null && InGroup(hoverId))
                {
                    _drag = new Drag(press.Position, [], IsWall: true, default) { Group = context.Group };
                    return true;
                }
                var roomPoint = _hoverNodeId is null && _hoverWallId is null && _hoverZoneId is null && _hoverOpeningId is null
                    && _hoverStairId is null && _hoverRoofId is null && _hoverFurnitureId is null && _hoverPipeId is null
                    && RoomDetection.RoomAt(context.Rooms, world) is not null
                    ? world
                    : (PointD?)null;
                context.Select(_hoverNodeId, _hoverNodeId is null ? _hoverWallId : null, roomPoint, _hoverZoneId, _hoverOpeningId, _hoverStairId, _hoverRoofId, _hoverFurnitureId, _hoverPipeId);
                if (press.DoubleClick && (roomPoint is not null || _hoverZoneId is not null))
                {
                    if (roomPoint is null) context.Select(null, null, world); // double click in a zone edits its room
                    if (context.SelectedRoom is not null) RoomNameEditRequested?.Invoke();
                    return true;
                }
                if (context.SelectedNodeId is { } nodeId)
                    _drag = new Drag(press.Position, [nodeId], IsWall: false, context.Level.GetNode(nodeId).Position);
                else if (context.SelectedWallId is { } wallId && context.Level.FindWall(wallId) is { } wall)
                    _drag = new Drag(press.Position, [wall.A, wall.B], IsWall: true, default);
                else if (context.SelectedOpening is { } opening)
                    _drag = new Drag(press.Position, [], IsWall: true, default) { OpeningId = opening.Id, OpeningStart = opening.Offset };
                else if (context.SelectedPipe is { } pipe)
                    _drag = new Drag(press.Position, [], IsWall: true, default) { PipeId = pipe.Id };
                else if (context.SelectedFurniture is { } furniture)
                    _drag = new Drag(press.Position, [], IsWall: true, default) { Furniture = furniture };
                else if (context.SelectedStairId is { } stairId)
                    _drag = new Drag(press.Position, [], IsWall: true, default) { StairId = stairId };
                else if (context.SelectedRoofId is { } roofId && context.Level.FindRoof(roofId) is { } roof)
                    _drag = new Drag(press.Position, [], IsWall: true, default) { Roof = roof, RoofEdge = _hoverRoofEdge };
                else if (context.SelectedZoneId is { } zoneId)
                    _drag = new Drag(press.Position, [], IsWall: true, default) { ZoneId = zoneId };
                else if (hoverId is null && _hoverNodeId is null)
                    _frame = new Frame(press.Position, ElementSet.Empty); // empty space or a room: dragging draws a frame
                return true;

            case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: false } release:
                if (_frame is { } frame)
                {
                    _frame = null;
                    if (frame.Started)
                        context.SelectGroup(frame.Previous.Union(ElementSet.InRectangle(context.Project, context.Level,
                            view.ToWorld(frame.Start), view.ToWorld(release.Position))));
                    view.QueueRedraw();
                }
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
        _hoverOpeningId = _hoverNodeId is null ? OpeningPlacement.OpeningAt(context.Level, p, view.PickToleranceMm / 2)?.Id : null;
        _hoverWallId = _hoverNodeId is null && _hoverOpeningId is null ? HitTest.WallAt(context.Level, p, view.PickToleranceMm)?.Id : null;
        _hoverFurnitureId = _hoverNodeId is null && _hoverWallId is null && _hoverOpeningId is null
            ? FurniturePlacement.At(context.Level, p)?.Id
            : null;
        _hoverStairId = _hoverNodeId is null && _hoverWallId is null && _hoverOpeningId is null && _hoverFurnitureId is null
            ? context.Stairs.FirstOrDefault(s => Polygons.Contains(s.Footprint, p))?.Stair.Id
            : null;
        (_hoverRoofId, _hoverRoofEdge) = _hoverNodeId is null && _hoverWallId is null && _hoverOpeningId is null && _hoverStairId is null
                                         && _hoverFurnitureId is null
            ? RoofAt(p)
            : (null, -1);
        _hoverZoneId = _hoverNodeId is null && _hoverWallId is null && _hoverOpeningId is null && _hoverStairId is null && _hoverRoofId is null
                       && _hoverFurnitureId is null
            ? FloorLayout.ZoneAt(context.Level.FloorZones, p)?.Id
            : null;
        // Pipes are thin lines drawn on top: they win over everything but nodes.
        _hoverPipeId = _hoverNodeId is null ? HitTest.PipeAt(context.Level, p, view.PickToleranceMm / 2)?.Id : null;
        if (_hoverPipeId is not null)
        {
            _hoverOpeningId = _hoverWallId = _hoverFurnitureId = _hoverStairId = _hoverRoofId = _hoverZoneId = null;
            _hoverRoofEdge = -1;
        }
    }

    /// <summary>The element under the cursor that can join a group (not nodes or rooms).</summary>
    private string? HoveredElementId =>
        _hoverPipeId ?? _hoverOpeningId ?? (_hoverNodeId is null ? _hoverWallId : null) ?? _hoverFurnitureId ?? _hoverStairId ?? _hoverRoofId ?? _hoverZoneId;

    /// <summary>In the group, or an opening on one of its walls.</summary>
    private bool InGroup(string id) =>
        context.Group.Contains(id) || (context.Level.FindOpening(id) is { } o && context.Group.Walls.Contains(o.WallId));

    /// <summary>A roof whose edge (resize) or ridge/hip line (move) is near the point.</summary>
    private (string?, int) RoofAt(PointD p)
    {
        var tolerance = view.PickToleranceMm;
        foreach (var roof in context.Roofs.Reverse())
        {
            var o = roof.Outline;
            for (var i = 0; i < 4; i++)
                if (SegmentMath.DistanceToSegment(p, o[i], o[(i + 1) % 4]) <= tolerance) return (roof.Roof.Id, i);
            if (roof.Lines.Any(l => SegmentMath.DistanceToSegment(p, l.A, l.B) <= tolerance)) return (roof.Roof.Id, -1);
            // Flat and shed roofs have no lines: the label area above the roof moves them.
            var centre = (o[0] + o[2]) * 0.5;
            if (roof.Lines.Count == 0 && PointD.Distance(p, centre) <= 3 * tolerance) return (roof.Roof.Id, -1);
        }
        return (null, -1);
    }

    private void DragTo(Vector2 screen)
    {
        var drag = _drag!;
        if (!drag.Started && screen.DistanceTo(drag.PressScreen) < DragThresholdPx) return;
        drag.Started = true;

        if (drag.Group is { } group)
        {
            var grid = FloorPlanView.FineMode ? 10 : 100;
            var d = view.ToWorld(screen) - view.ToWorld(drag.PressScreen);
            var offset = new Point2((int)(Math.Round(d.X / grid) * grid), (int)(Math.Round(d.Y / grid) * grid));
            var moveGroup = new MoveElementsCommand(context.Project, context.LevelId, group, offset);
            _dragCommand = context.Stack.Amend(_dragCommand, moveGroup) ? moveGroup : null;
            return;
        }

        if (drag.OpeningId is { } openingId)
        {
            DragOpening(drag, openingId, screen);
            return;
        }

        if (drag.Roof is { } roof)
        {
            DragRoof(drag, roof, screen);
            return;
        }

        if (drag.Furniture is { } furniture)
        {
            DragFurniture(drag, furniture, screen);
            return;
        }

        if (drag.PipeId is { } pipeId)
        {
            var grid = FloorPlanView.FineMode ? 10 : 50;
            var d = view.ToWorld(screen) - view.ToWorld(drag.PressScreen);
            var offset = new Point2((int)(Math.Round(d.X / grid) * grid), (int)(Math.Round(d.Y / grid) * grid));
            var move = new MovePipeCommand(context.Project, context.LevelId, pipeId, offset);
            _dragCommand = context.Stack.Amend(_dragCommand, move) ? move : null;
            return;
        }

        Point2 delta;
        if (drag.IsWall && drag.NodeIds.Length == 2 && !Input.IsKeyPressed(Key.Shift))
        {
            // A wall moves across itself only (parallel shift), in grid steps; Shift moves it freely.
            var grid = FloorPlanView.FineMode ? 10 : 100;
            var d = view.ToWorld(screen) - view.ToWorld(drag.PressScreen);
            var a = context.Level.GetNode(drag.NodeIds[0]).Position.ToPointD();
            var b = context.Level.GetNode(drag.NodeIds[1]).Position.ToPointD();
            var normal = (b - a).Normalized().Left;
            var across = Math.Round(PointD.Dot(d, normal) / grid) * grid;
            delta = new Point2((int)Math.Round(normal.X * across), (int)Math.Round(normal.Y * across));
            _dragSnap = null;
        }
        else if (drag.IsWall)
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

        ICommand command = drag.ZoneId is { } zone
            ? new MoveFloorZoneCommand(context.Project, context.LevelId, zone, delta)
            : drag.StairId is { } stair
                ? new EditStairCommand(context.Project, context.LevelId, stair, delta)
                : new MoveNodesCommand(context.Project, context.LevelId, drag.NodeIds, delta);
        _dragCommand = context.Stack.Amend(_dragCommand, command) ? command : null;
    }

    /// <summary>Moves the roof, or one of its edges (the eaves line moves with the roof edge).</summary>
    private void DragRoof(Drag drag, Roof start, Vector2 screen)
    {
        var grid = FloorPlanView.FineMode ? 10 : 100;
        var d = view.ToWorld(screen) - view.ToWorld(drag.PressScreen);
        var (dx, dy) = ((int)(Math.Round(d.X / grid) * grid), (int)(Math.Round(d.Y / grid) * grid));
        var (min, max) = (start.Min, start.Max);
        switch (drag.RoofEdge)
        {
            case 0: min = min with { Y = Math.Min(min.Y + dy, max.Y - Roof.MinSize) }; break;
            case 1: max = max with { X = Math.Max(max.X + dx, min.X + Roof.MinSize) }; break;
            case 2: max = max with { Y = Math.Max(max.Y + dy, min.Y + Roof.MinSize) }; break;
            case 3: min = min with { X = Math.Min(min.X + dx, max.X - Roof.MinSize) }; break;
            default:
                min += new Point2(dx, dy);
                max += new Point2(dx, dy);
                break;
        }
        var command = new SetRoofCommand(context.Project, context.LevelId, start with { Min = min, Max = max },
            drag.RoofEdge < 0 ? "Dach verschieben" : "Dachgröße ändern");
        _dragCommand = context.Stack.Amend(_dragCommand, command) ? command : null;
    }

    /// <summary>Moves furniture on the grid; near a wall it turns its back to the wall (not with Alt).</summary>
    private void DragFurniture(Drag drag, Furniture start, Vector2 screen)
    {
        var grid = FloorPlanView.FineMode ? 10 : 50;
        var d = view.ToWorld(screen) - view.ToWorld(drag.PressScreen);
        var position = start.Position + new Point2((int)(Math.Round(d.X / grid) * grid), (int)(Math.Round(d.Y / grid) * grid));
        var rotation = start.Rotation;
        var exact = start.Position.ToPointD() + d;
        if (!FloorPlanView.FineMode && FurniturePlacement.SnapToWall(context.Outlines, exact, start.Depth) is { } snap)
            (position, rotation) = (snap.Centre, snap.Rotation);
        var command = new SetFurnitureCommand(context.Project, context.LevelId, start with { Position = position, Rotation = rotation }, "Möbel verschieben");
        _dragCommand = context.Stack.Amend(_dragCommand, command) ? command : null;
    }

    public bool HandleKey(InputEventKey key)
    {
        if (context.SelectedFurniture is not { } f || _drag is { Started: true }) return false;
        if (key.Keycode == Key.Q && !key.CtrlPressed)
        {
            context.RotateSelectedFurniture(key.ShiftPressed ? -90 : 90);
            return true;
        }
        if (key.Keycode == Key.D && key.CtrlPressed && !key.Echo)
        {
            var command = new AddFurnitureCommand(context.Project, context.LevelId, f.Type, f.Position + new Point2(200, -200), f.Rotation,
                f.Width, f.Depth, f.Height);
            if (context.Stack.Execute(command)) context.Select(null, null, furnitureId: command.FurnitureId);
            return true;
        }
        return false;
    }

    /// <summary>Slides an opening along its wall; positions where it would not fit are skipped.</summary>
    private void DragOpening(Drag drag, string openingId, Vector2 screen)
    {
        var level = context.Level;
        if (level.FindOpening(openingId) is not { } opening) return;
        var wall = level.GetWall(opening.WallId);
        var shift = OpeningPlacement.OffsetAlong(level, wall, view.ToWorld(screen)) - OpeningPlacement.OffsetAlong(level, wall, view.ToWorld(drag.PressScreen));
        var step = FloorPlanView.FineMode ? 1 : 10;
        var desired = (int)(Math.Round((drag.OpeningStart + shift) / step) * step);
        if (OpeningPlacement.Place(level, opening.WallId, desired, opening.Width, opening.Id) is not { } offset || offset == opening.Offset) return;
        var command = new MoveOpeningCommand(context.Project, context.LevelId, openingId, offset);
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
        DrawGroup();
        if (_frame is { Started: true } frame)
        {
            var rect = new Rect2(frame.Start, frame.Current - frame.Start).Abs();
            view.DrawRect(rect, FloorPlanView.Accent with { A = 0.08f });
            view.DrawRect(rect, FloorPlanView.Accent, false, 1.5f);
        }

        foreach (var zone in context.Level.FloorZones)
        {
            var selected = zone.Id == context.SelectedZoneId;
            if (!selected && (zone.Id != _hoverZoneId || _drag is not null)) continue;
            var polygon = zone.Polygon.Select(q => q.ToPointD()).ToArray();
            view.OutlinePolygon(polygon, selected ? FloorPlanView.Accent : FloorPlanView.Hover, selected ? 2.5f : 2);
            if (selected)
                foreach (var corner in polygon) view.DrawRect(new Rect2(view.ToScreen(corner) - new Vector2(3, 3), new Vector2(6, 6)), FloorPlanView.Accent);
        }

        if (context.Level.Openings.FirstOrDefault(o => o.Id == context.SelectedOpeningId) is { } selectedOpening)
        {
            view.DrawOpening(OpeningPlacement.Frame(context.Level, selectedOpening), selectedOpening, FloorPlanView.Accent, FloorPlanView.Accent with { A = 0.15f });
            DrawOpeningClearances(selectedOpening);
        }
        else if (_drag is null && context.Level.Openings.FirstOrDefault(o => o.Id == _hoverOpeningId) is { } hovered)
            view.DrawOpening(OpeningPlacement.Frame(context.Level, hovered), hovered, FloorPlanView.Hover);

        foreach (var stair in context.Stairs)
        {
            var selected = stair.Stair.Id == context.SelectedStairId;
            if (!selected && (stair.Stair.Id != _hoverStairId || _drag is not null)) continue;
            foreach (var path in stair.Footprint)
                view.OutlinePolygon(path, selected ? FloorPlanView.Accent : FloorPlanView.Hover, selected ? 2.5f : 2);
        }

        if (_hoverPipeId is not null && _hoverPipeId != context.SelectedPipeId && _drag is null
            && context.Level.FindPipe(_hoverPipeId) is { } hoverPipe)
            view.DrawPipe(hoverPipe.Kind, hoverPipe.Path, FloorPlanView.Hover with { A = 0.5f }, widthFactor: 3);

        foreach (var furniture in context.Level.Furniture)
        {
            var selected = furniture.Id == context.SelectedFurnitureId;
            if (!selected && (furniture.Id != _hoverFurnitureId || _drag is not null)) continue;
            var color = selected ? FloorPlanView.Accent : FloorPlanView.Hover;
            view.OutlinePolygon(FurniturePlacement.Footprint(furniture), color, selected ? 2.5f : 2);
            if (!selected) continue;
            // Front marker: a short line in the middle of the front edge.
            var front = FurniturePlacement.ToPlan(furniture.Position.ToPointD(), furniture.Rotation, 0, -furniture.Depth / 2.0);
            var inside = FurniturePlacement.ToPlan(furniture.Position.ToPointD(), furniture.Rotation, 0, -furniture.Depth / 2.0 + Math.Min(150, furniture.Depth / 3.0));
            view.DrawLine(view.ToScreen(front), view.ToScreen(inside), color, 2.5f, true);
            view.DrawLabel(view.ToScreen(furniture.Position) + new Vector2(0, (float)(-Math.Max(furniture.Width, furniture.Depth) * view.PixelsPerMm / 2) - 14),
                $"{furniture.Width / 10} × {furniture.Depth / 10} cm · {furniture.Rotation}°", color);
        }

        foreach (var roof in context.Roofs)
        {
            var selected = roof.Roof.Id == context.SelectedRoofId;
            var hovered = roof.Roof.Id == _hoverRoofId && _drag is null;
            if (!selected && !hovered) continue;
            var color = selected ? FloorPlanView.Accent : FloorPlanView.Hover;
            view.OutlinePolygon(roof.Outline, color with { A = 0.6f }, 1.5f);
            if (hovered && _hoverRoofEdge >= 0)
                view.DrawLine(view.ToScreen(roof.Outline[_hoverRoofEdge]), view.ToScreen(roof.Outline[(_hoverRoofEdge + 1) % 4]), color, 4, true);
            if (selected)
            {
                var r = roof.Roof;
                view.DrawLabel(view.ToScreen((roof.Outline[0] + roof.Outline[1]) * 0.5) + new Vector2(0, 16), Format.Metres(r.Width), color);
                view.DrawLabel(view.ToScreen((roof.Outline[1] + roof.Outline[2]) * 0.5) + new Vector2(36, 0), Format.Metres(r.Depth), color);
            }
        }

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
            // Axis (the line between the nodes) with its direction, so „links/rechts der Achse“ in the panel is visible.
            view.DrawDashedLine(view.ToScreen(a), view.ToScreen(b), Colors.White, 1.5f, 6);
            var (sa, sb) = (view.ToScreen(a), view.ToScreen(b));
            if (sa.DistanceTo(sb) > 40)
            {
                var mid = (sa + sb) / 2;
                var dir = (sb - sa).Normalized();
                var side = new Vector2(-dir.Y, dir.X);
                view.DrawColoredPolygon([mid + dir * 9, mid - dir * 5 + side * 6, mid - dir * 5 - side * 6], Colors.White);
            }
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

    /// <summary>Highlights all elements of the multiple selection.</summary>
    private void DrawGroup()
    {
        var group = context.Group;
        if (group.IsEmpty) return;
        var level = context.Level;
        var accent = FloorPlanView.Accent;
        foreach (var id in group.Walls)
            if (context.Outlines.Walls.TryGetValue(id, out var poly)) view.FillPolygon(poly, accent with { A = 0.75f });
        foreach (var o in level.Openings.Where(o => InGroup(o.Id)))
            view.DrawOpening(OpeningPlacement.Frame(level, o), o, accent, accent with { A = 0.15f });
        foreach (var z in level.FloorZones.Where(z => group.Zones.Contains(z.Id)))
            view.OutlinePolygon(z.Polygon.Select(q => q.ToPointD()).ToArray(), accent, 2.5f);
        foreach (var s in context.Stairs.Where(s => group.Stairs.Contains(s.Stair.Id)))
            foreach (var path in s.Footprint) view.OutlinePolygon(path, accent, 2.5f);
        foreach (var r in context.Roofs.Where(r => group.Roofs.Contains(r.Roof.Id))) view.OutlinePolygon(r.Outline, accent, 2.5f);
        foreach (var f in level.Furniture.Where(f => group.Furniture.Contains(f.Id)))
            view.OutlinePolygon(FurniturePlacement.Footprint(f), accent, 2.5f);
        foreach (var p in level.Pipes.Where(p => group.Pipes.Contains(p.Id)))
            view.DrawPipe(p.Kind, p.Path, accent with { A = 0.45f }, widthFactor: 3);
    }

    private void DrawOpeningClearances(Opening opening)
    {
        var level = context.Level;
        var wall = level.GetWall(opening.WallId);
        if (OpeningPlacement.Range(level, wall, opening.Width) is not { } range) return;
        OpeningLabels.Draw(view, OpeningPlacement.Frame(level, opening), opening.Offset - range.Min, range.Max - opening.Offset, FloorPlanView.Accent);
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
        if (_frame is not null)
        {
            _frame = null;
            return true;
        }
        if (_drag is { Started: true })
        {
            if (_dragCommand is not null) context.Stack.Undo();
            EndDrag();
            return true;
        }
        if (!context.Group.IsEmpty)
        {
            context.ClearSelection();
            return true;
        }
        if (context.SelectedNodeId is not null || context.SelectedWallId is not null || context.SelectedZoneId is not null
            || context.SelectedOpeningId is not null || context.SelectedStairId is not null || context.SelectedRoofId is not null
            || context.SelectedFurnitureId is not null || context.SelectedPipeId is not null)
        {
            context.ClearSelection();
            return true;
        }
        return false;
    }

    public void Deactivate()
    {
        EndDrag();
        _frame = null;
        _hoverNodeId = _hoverWallId = _hoverZoneId = _hoverOpeningId = _hoverStairId = _hoverRoofId = _hoverFurnitureId = _hoverPipeId = null;
    }

    private sealed record Drag(Vector2 PressScreen, string[] NodeIds, bool IsWall, Point2 NodeStart)
    {
        public bool Started { get; set; }

        /// <summary>Set when a floor zone is dragged instead of nodes.</summary>
        public string? ZoneId { get; init; }

        /// <summary>Set when an opening is dragged along its wall.</summary>
        public string? OpeningId { get; init; }

        public int OpeningStart { get; init; }

        /// <summary>Set when a stair is dragged.</summary>
        public string? StairId { get; init; }

        /// <summary>Set when a roof (or one of its edges, <see cref="RoofEdge"/> ≥ 0) is dragged; the roof at the start.</summary>
        public Roof? Roof { get; init; }

        public int RoofEdge { get; init; } = -1;

        /// <summary>Set when furniture is dragged; the piece at the start.</summary>
        public Furniture? Furniture { get; init; }

        /// <summary>Set when a pipe is dragged.</summary>
        public string? PipeId { get; init; }

        /// <summary>Set when the multiple selection is dragged.</summary>
        public ElementSet? Group { get; init; }
    }

    /// <summary>Frame selection in screen coordinates; <see cref="Previous"/> is kept when Shift was held.</summary>
    private sealed record Frame(Vector2 Start, ElementSet Previous)
    {
        public Vector2 Current { get; set; } = Start;
        public bool Started { get; set; }
    }
}
