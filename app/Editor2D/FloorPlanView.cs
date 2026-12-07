using Godot;
using Hausplaner.Core.Geometry;

namespace Hausplaner.App.Editor2D;

/// <summary>
/// The 2D floor plan: grid, walls, selection, plus the overlay of the active tool.
/// Model coordinates are mm with Y up; screen Y points down.
/// </summary>
public partial class FloorPlanView : Control
{
    public static readonly Color Background = new("f4f2ee");
    public static readonly Color GridMinor = new("e6e2db");
    public static readonly Color GridMajor = new("d2ccc2");
    public static readonly Color Axis = new("bfb6a8");
    public static readonly Color WallFill = new("3b4048");
    public static readonly Color Accent = new("2f7de1");
    public static readonly Color Hover = new("e08a2f");
    public static readonly Color LabelText = new("2b2f36");

    /// <summary>Pastel room colours (docs/04-bedienkonzept.md → Optik).</summary>
    private static readonly Color[] RoomColors =
    [
        new("f6e3c9"), new("dcebd6"), new("d9e6f2"), new("efdbe6"), new("e9e4cf"), new("dde3ef"), new("f2ddd3"), new("dcece9"),
    ];

    private const float SnapRadiusPx = 12;
    private const float PickRadiusPx = 8;
    private const double MinScale = 0.004; // px per mm
    private const double MaxScale = 2.0;

    private double _scale = 0.08;
    private Vector2 _origin;
    private bool _originInitialised;
    private bool _panning;
    private bool _fitPending;
    private Vector2 _lastSize;

    public EditorContext Context { get; set; } = null!;
    public ITool? Tool { get; set; }

    /// <summary>Last cursor position in model coordinates, or null if the cursor is outside.</summary>
    public PointD? CursorWorld { get; private set; }

    public event Action? CursorMoved;

    public Font Font => ThemeDB.FallbackFont;
    public double SnapToleranceMm => SnapRadiusPx / _scale;
    public double PickToleranceMm => PickRadiusPx / _scale;

    /// <summary>Alt held: fine grid (10 mm), no angle snap.</summary>
    public static bool FineMode => Input.IsKeyPressed(Key.Alt);

    public override void _Ready()
    {
        FocusMode = FocusModeEnum.All;
        ClipContents = true;
        MouseDefaultCursorShape = CursorShape.Cross;
    }

    public override void _Notification(int what)
    {
        if (what == NotificationResized && Size.X > 0)
        {
            if (!_originInitialised || _fitPending)
            {
                _originInitialised = true;
                FitToContent();
            }
            else
            {
                _origin += (Size - _lastSize) / 2; // keep the centre of the view in place
            }
            _lastSize = Size;
        }
        else if (what == NotificationMouseExit)
        {
            CursorWorld = null;
            CursorMoved?.Invoke();
            QueueRedraw();
        }
    }

    /// <summary>Zooms and pans so the whole floor plan is visible (Pos1); an empty plan shows about 12 × 8 m.</summary>
    public void FitToContent()
    {
        if (Size.X <= 0 || Size.Y <= 0)
        {
            _fitPending = true;
            return;
        }
        _fitPending = false;
        _lastSize = Size;
        var nodes = Context.Level.Nodes;
        double minX = 0, minY = 0, maxX = 12000, maxY = 8000;
        if (nodes.Count > 0)
        {
            minX = nodes.Min(n => n.X) - 1000;
            maxX = nodes.Max(n => n.X) + 1000;
            minY = nodes.Min(n => n.Y) - 1000;
            maxY = nodes.Max(n => n.Y) + 1000;
        }
        _scale = Math.Clamp(Math.Min(Size.X / (maxX - minX), Size.Y / (maxY - minY)), MinScale, MaxScale);
        var centre = new PointD((minX + maxX) / 2, (minY + maxY) / 2);
        _origin = Size / 2 - new Vector2((float)(centre.X * _scale), (float)(-centre.Y * _scale));
        QueueRedraw();
    }

    public Vector2 ToScreen(PointD p) => new((float)(_origin.X + p.X * _scale), (float)(_origin.Y - p.Y * _scale));
    public Vector2 ToScreen(Point2 p) => ToScreen(p.ToPointD());
    public PointD ToWorld(Vector2 s) => new((s.X - _origin.X) / _scale, -(s.Y - _origin.Y) / _scale);

    public SnapResult Snap(Vector2 screen, Point2? from, IReadOnlySet<string>? excludeNodes = null)
    {
        var fine = FineMode;
        var options = new SnapOptions(GridSize: fine ? 10 : 100, Tolerance: SnapToleranceMm, AngleSnap: !fine);
        return Snapper.Snap(Context.Level, ToWorld(screen), from, options, excludeNodes);
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton { Pressed: true } && !HasFocus()) GrabFocus();

        if (@event is InputEventMouse mouse)
        {
            CursorWorld = ToWorld(mouse.Position);
            CursorMoved?.Invoke();
        }

        if (HandleNavigation(@event))
        {
            AcceptEvent();
            QueueRedraw();
            return;
        }
        if (Tool?.HandleInput(@event) == true) AcceptEvent();
        if (@event is InputEventMouse) QueueRedraw();
    }

    private bool HandleNavigation(InputEvent @event)
    {
        switch (@event)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown, Pressed: true } wheel:
                var factor = Math.Pow(1.15, wheel.Factor > 0 ? wheel.Factor : 1);
                ZoomAt(wheel.Position, wheel.ButtonIndex == MouseButton.WheelUp ? factor : 1 / factor);
                return true;
            case InputEventMouseButton { ButtonIndex: MouseButton.Middle } middle:
                _panning = middle.Pressed;
                return true;
            case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } when Input.IsKeyPressed(Key.Space):
                _panning = true;
                return true;
            case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: false } when _panning:
                _panning = false;
                return true;
            case InputEventMouseMotion motion when _panning:
                _origin += motion.Relative;
                return true;
            default:
                return false;
        }
    }

    private void ZoomAt(Vector2 screen, double factor)
    {
        var world = ToWorld(screen);
        _scale = Math.Clamp(_scale * factor, MinScale, MaxScale);
        _origin = new Vector2((float)(screen.X - world.X * _scale), (float)(screen.Y + world.Y * _scale));
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), Background);
        DrawGrid();
        DrawRooms();
        DrawWalls();
        DrawRoomLabels();
        Tool?.Draw();
    }

    private void DrawGrid()
    {
        var topLeft = ToWorld(Vector2.Zero);
        var bottomRight = ToWorld(Size);
        double minor = 100;
        while (minor * _scale < 8) minor *= 10;
        var major = minor * 10;

        void Lines(double step, Color color)
        {
            for (var x = Math.Floor(topLeft.X / step) * step; x <= bottomRight.X; x += step)
            {
                var sx = ToScreen(new PointD(x, 0)).X;
                DrawLine(new Vector2(sx, 0), new Vector2(sx, Size.Y), color);
            }
            for (var y = Math.Floor(bottomRight.Y / step) * step; y <= topLeft.Y; y += step)
            {
                var sy = ToScreen(new PointD(0, y)).Y;
                DrawLine(new Vector2(0, sy), new Vector2(Size.X, sy), color);
            }
        }

        Lines(minor, GridMinor);
        Lines(major, GridMajor);
        var o = ToScreen(new PointD(0, 0));
        DrawLine(new Vector2(o.X, 0), new Vector2(o.X, Size.Y), Axis);
        DrawLine(new Vector2(0, o.Y), new Vector2(Size.X, o.Y), Axis);
    }

    private void DrawRooms()
    {
        var selected = Context.SelectedRoom;
        foreach (var room in Context.Rooms)
        {
            var color = RoomColor(room);
            FillTriangles(room.FloorTriangles, room == selected ? color.Lerp(Accent, 0.25f) : color);
            if (room == selected)
                foreach (var path in room.Floor) OutlinePolygon(path, Accent, 2.5f);
        }
    }

    private static Color RoomColor(Room room)
    {
        // Stable across most edits: keyed by the room's settings or its lowest wall id.
        var key = room.Info?.Id ?? room.WallIds.Min(StringComparer.Ordinal) ?? "";
        var hash = 0;
        foreach (var c in key) hash = hash * 31 + c;
        return RoomColors[(hash & 0x7fffffff) % RoomColors.Length];
    }

    private void DrawRoomLabels()
    {
        foreach (var room in Context.Rooms)
        {
            var p = ToScreen(room.LabelPoint);
            var area = Format.SquareMetres(room.Area);
            const int nameSize = 15, areaSize = 13;
            var nameWidth = Font.GetStringSize(room.DisplayName, HorizontalAlignment.Left, -1, nameSize).X;
            var areaWidth = Font.GetStringSize(area, HorizontalAlignment.Left, -1, areaSize).X;
            DrawString(Font, p + new Vector2(-nameWidth / 2, -2), room.DisplayName, HorizontalAlignment.Left, -1, nameSize, LabelText);
            DrawString(Font, p + new Vector2(-areaWidth / 2, Font.GetHeight(areaSize)), area, HorizontalAlignment.Left, -1, areaSize, LabelText with { A = 0.7f });
        }
    }

    public void FillTriangles(PointD[] triangles, Color color)
    {
        if (triangles.Length < 3) return;
        var points = triangles.Select(ToScreen).ToArray();
        var colors = Enumerable.Repeat(color, points.Length).ToArray();
        var indices = Enumerable.Range(0, points.Length).ToArray();
        RenderingServer.CanvasItemAddTriangleArray(GetCanvasItem(), indices, points, colors);
    }

    private void DrawWalls()
    {
        foreach (var polygon in Context.Outlines.Walls.Values) FillPolygon(polygon, WallFill);
        foreach (var hub in Context.Outlines.Hubs.Values) FillPolygon(hub, WallFill);
    }

    public void FillPolygon(IReadOnlyList<PointD> polygon, Color color)
    {
        var points = polygon.Select(ToScreen).ToArray();
        if (Geometry2D.TriangulatePolygon(points).Length == 0) return; // degenerate, e.g. extreme miter
        DrawColoredPolygon(points, color);
    }

    public void OutlinePolygon(IReadOnlyList<PointD> polygon, Color color, float width = 2)
    {
        var points = polygon.Select(ToScreen).Append(ToScreen(polygon[0])).ToArray();
        DrawPolyline(points, color, width, true);
    }

    public void DrawLabel(Vector2 center, string text, Color color)
    {
        const int size = 14;
        var textSize = Font.GetStringSize(text, HorizontalAlignment.Left, -1, size);
        var rect = new Rect2(center - textSize / 2 - new Vector2(4, 2), textSize + new Vector2(8, 4));
        DrawRect(rect, new Color(1, 1, 1, 0.9f));
        DrawString(Font, new Vector2(rect.Position.X + 4, rect.Position.Y + 2 + Font.GetAscent(size)), text,
            HorizontalAlignment.Left, -1, size, color);
    }

    /// <summary>Marker for the current snap target; its shape shows what was snapped to.</summary>
    public void DrawSnapMarker(SnapResult snap)
    {
        var p = ToScreen(snap.Point);
        if (snap.GuideFrom is { } from)
            DrawDashedLine(ToScreen(from), p, Accent with { A = 0.6f }, 1, 6);

        switch (snap.Kind)
        {
            case SnapKind.Node:
                DrawArc(p, 7, 0, Mathf.Tau, 24, Accent, 2, true);
                break;
            case SnapKind.WallMidpoint:
                DrawPolyline([p + new Vector2(0, -8), p + new Vector2(7, 5), p + new Vector2(-7, 5), p + new Vector2(0, -8)], Accent, 2, true);
                break;
            case SnapKind.Wall:
            case SnapKind.AngleOnWall:
                DrawLine(p + new Vector2(-6, -6), p + new Vector2(6, 6), Accent, 2, true);
                DrawLine(p + new Vector2(-6, 6), p + new Vector2(6, -6), Accent, 2, true);
                break;
            case SnapKind.Angle:
                DrawRect(new Rect2(p - new Vector2(5, 5), new Vector2(10, 10)), Accent, false, 2);
                break;
            default:
                DrawLine(p + new Vector2(-5, 0), p + new Vector2(5, 0), Accent, 1.5f);
                DrawLine(p + new Vector2(0, -5), p + new Vector2(0, 5), Accent, 1.5f);
                break;
        }
    }

    /// <summary>Simple rectangular footprint of a wall from a to b (used for previews).</summary>
    public static PointD[] WallRectangle(PointD a, PointD b, double thickness)
    {
        var n = (b - a).Normalized().Left * (thickness / 2);
        return [a - n, b - n, b + n, a + n];
    }
}
