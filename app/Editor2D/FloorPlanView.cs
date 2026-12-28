using Godot;
using Hausplaner.Core.Geometry;
using Hausplaner.Core.Model;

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
    public static readonly Color StepLine = new("6b6258");
    public static readonly Color Warning = new("d23c2c");
    public static readonly Color PartitionFill = new("7d838c"); // walls that are not load-bearing
    public static readonly Color StairFill = new("fbfaf7");
    public static readonly Color RoofLine = new("9a5b43");
    public static readonly Color FurnitureFill = new("fdfcf9");
    public static readonly Color FurnitureLine = new("5c5751");

    /// <summary>Pipe colours by kind: waste water brown, drinking water blue, heating red, power yellow.</summary>
    public static Color PipeColor(PipeKind kind) => kind switch
    {
        PipeKind.Wastewater => new Color("8a5a35"),
        PipeKind.Water => new Color("2b7bd6"),
        PipeKind.Heating => new Color("d14a3c"),
        _ => new Color("d99a00"),
    };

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

    /// <summary>Drag &amp; drop from the furniture library: (screen position, dragged type) → accept?</summary>
    public Func<Vector2, string, bool>? DropHover { get; set; }

    /// <summary>Drop of a furniture library entry at a screen position.</summary>
    public Action<Vector2, string>? Dropped { get; set; }

    /// <summary>
    /// Print rendering for the plan export: white paper, no grid, selection, warnings or tool overlay.
    /// </summary>
    public bool PrintMode { get; set; }

    /// <summary>Factor for line widths, font sizes and symbol sizes (1 on screen, about 3 at 300 dpi).</summary>
    public float Px { get; set; } = 1;

    private Color Paper => PrintMode ? Colors.White : Background;
    public ITool? Tool { get; set; }

    /// <summary>Last cursor position in model coordinates, or null if the cursor is outside.</summary>
    public PointD? CursorWorld { get; private set; }

    public event Action? CursorMoved;

    public Font Font => ThemeDB.FallbackFont;
    public double SnapToleranceMm => SnapRadiusPx / _scale;
    public double PickToleranceMm => PickRadiusPx / _scale;

    /// <summary>Screen pixels per millimetre.</summary>
    public double PixelsPerMm => _scale;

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
        if (PrintMode) return; // the export sets scale and origin itself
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
            if (Context.ShowDimensions)
                foreach (var chain in Context.Dimensions)
                {
                    // The outermost chain plus room for its labels.
                    var p = chain.At(chain.Ticks[0]) + chain.Outward * 400;
                    minX = Math.Min(minX, p.X);
                    maxX = Math.Max(maxX, p.X);
                    minY = Math.Min(minY, p.Y);
                    maxY = Math.Max(maxY, p.Y);
                }
        }
        _scale = Math.Clamp(Math.Min(Size.X / (maxX - minX), Size.Y / (maxY - minY)), MinScale, MaxScale);
        var centre = new PointD((minX + maxX) / 2, (minY + maxY) / 2);
        _origin = Size / 2 - new Vector2((float)(centre.X * _scale), (float)(-centre.Y * _scale));
        QueueRedraw();
    }

    /// <summary>Sets zoom (px per mm) and the screen position of the model origin directly (plan export).</summary>
    public void SetView(double scale, Vector2 origin)
    {
        _scale = scale;
        _origin = origin;
        _originInitialised = true;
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
            case InputEventMouseButton { ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown, Pressed: true } wheel
                when !wheel.CtrlPressed && Context.SelectedZone is { } zone
                     && Polygons.Contains(zone.Polygon.Select(q => q.ToPointD()).ToArray(), ToWorld(wheel.Position)):
                // Mouse wheel over the selected zone changes its height (docs/04-bedienkonzept.md → Werkzeug P).
                var step = wheel.ShiftPressed ? 100 : 10;
                Context.ChangeSelectedZoneHeight(wheel.ButtonIndex == MouseButton.WheelUp ? step : -step);
                return true;
            case InputEventMouseButton { ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown, Pressed: true } wheel
                when !wheel.CtrlPressed && Context.SelectedFurniture is { } furniture
                     && FurniturePlacement.Contains(furniture, ToWorld(wheel.Position)):
                // Mouse wheel over the selected furniture turns it in 15° steps (Shift: 1°), one undo step per wheel turn.
                var angle = wheel.ShiftPressed ? 1 : 15;
                Context.RotateSelectedFurniture(wheel.ButtonIndex == MouseButton.WheelUp ? angle : -angle, merge: true);
                return true;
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
        DrawRect(new Rect2(Vector2.Zero, Size), Paper);
        if (!PrintMode) DrawGrid();
        DrawRooms();
        DrawSteps();
        DrawLevelBelow();
        DrawStairs();
        DrawWalls();
        foreach (var opening in Context.Level.Openings) DrawOpening(OpeningPlacement.Frame(Context.Level, opening), opening, WallFill);
        foreach (var furniture in Context.Level.Furniture) DrawFurniture(furniture, FurnitureLine);
        if (!PrintMode) DrawAdjacentPipes();
        foreach (var pipe in Context.Level.Pipes)
        {
            // Selected: a halo behind the pipe, so its colour (= kind) stays readable.
            if (!PrintMode && pipe.Id == Context.SelectedPipeId) DrawPipe(pipe.Kind, pipe.Path, Accent with { A = 0.45f }, widthFactor: 3);
            DrawPipe(pipe.Kind, pipe.Path, PipeColor(pipe.Kind));
        }
        DrawRoofs();
        DrawZoneLabels();
        DrawRoomLabels();
        if (!PrintMode) DrawWarnings();
        DrawStairLabels();
        DrawDimensions();
        DrawNorthArrow();
        if (!PrintMode) Tool?.Draw();
    }

    /// <summary>North arrow in the top right corner, turned by the project's north angle.</summary>
    private void DrawNorthArrow()
    {
        var angle = Mathf.DegToRad(Context.Project.Settings.NorthAngle);
        var centre = new Vector2(Size.X - 36 * Px, 44 * Px);
        var up = new Vector2(-Mathf.Sin(angle), -Mathf.Cos(angle)); // plan +Y is screen up
        var side = new Vector2(-up.Y, up.X);
        var r = 16 * Px;
        DrawArc(centre, r, 0, Mathf.Tau, 32, LabelText with { A = 0.6f }, Px, true);
        DrawColoredPolygon([centre + up * r, centre + side * r * 0.4f, centre - up * r * 0.5f], LabelText);
        DrawColoredPolygon([centre + up * r, centre - up * r * 0.5f, centre - side * r * 0.4f], LabelText with { A = 0.35f });
        var size = (int)Math.Round(12 * Px);
        var w = Font.GetStringSize("N", HorizontalAlignment.Left, -1, size).X;
        var label = centre + up * (r + 10 * Px);
        DrawString(Font, label + new Vector2(-w / 2, Font.GetAscent(size) / 2 - 1), "N", HorizontalAlignment.Left, -1, size, LabelText);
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
        var selected = PrintMode ? null : Context.SelectedRoom;
        foreach (var floor in Context.Floors)
        {
            var room = floor.Room;
            var color = RoomColor(room);
            if (room == selected) color = color.Lerp(Accent, 0.25f);
            foreach (var region in floor.Regions) FillTriangles(region.Triangles, ShadeForHeight(color, region.Height));
            if (room == selected)
                foreach (var path in room.Floor) OutlinePolygon(path, Accent, 2.5f);
        }
    }

    /// <summary>Higher floors lighter, lower floors darker (docs/04-bedienkonzept.md → Rückmeldung).</summary>
    private static Color ShadeForHeight(Color color, int heightMm)
    {
        if (heightMm == 0) return color;
        var t = Math.Clamp(Math.Abs(heightMm) / 600f, 0.15f, 1f);
        return heightMm > 0 ? color.Lerp(Colors.White, 0.75f * t) : color.Lerp(new Color("6d6252"), 0.55f * t);
    }

    /// <summary>Riser and step edges as lines; edges along walls (skirts) are hidden under the walls anyway.</summary>
    private void DrawSteps()
    {
        foreach (var riser in Context.Floors.SelectMany(f => f.Risers))
            DrawLine(ToScreen(riser.A), ToScreen(riser.B), StepLine, (riser.High - riser.Low >= 100 ? 1.5f : 1f) * Px, true);
    }

    /// <summary>Height of each zone at its largest own region (not on a generated step).</summary>
    private void DrawZoneLabels()
    {
        var regions = Context.Floors.SelectMany(f => f.Regions).Where(r => r.ZoneId is not null && !r.IsStep);
        foreach (var group in regions.GroupBy(r => r.ZoneId))
        {
            var region = group.MaxBy(r => r.Area)!;
            if (region.Area < 1) continue;
            var p = ToScreen(Polygons.InteriorPoint(region.Paths));
            var text = Format.Height(region.Height);
            var selected = !PrintMode && group.Key == Context.SelectedZoneId;
            DrawLabel(p + new Vector2(0, -28 * Px), text, selected ? Accent : StepLine);
        }
    }

    private void DrawWarnings()
    {
        foreach (var warning in Context.Floors.SelectMany(f => f.Warnings))
        {
            var p = ToScreen(warning.Location);
            DrawCircle(p, 9, Warning);
            const int size = 14;
            var w = Font.GetStringSize("!", HorizontalAlignment.Left, -1, size).X;
            DrawString(Font, p + new Vector2(-w / 2, Font.GetAscent(size) / 2 - 1), "!", HorizontalAlignment.Left, -1, size, Colors.White);
            if (warning.ZoneId == Context.SelectedZoneId) DrawLabel(p + new Vector2(0, 24), warning.Message, Warning);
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
        foreach (var floor in Context.Floors)
        {
            var room = floor.Room;
            // Prefer the plain floor (height 0, no zone) so the label does not sit on a podest or pit.
            var plain = floor.Regions.Where(r => r.ZoneId is null).MaxBy(r => r.Area);
            var p = ToScreen(plain is not null && plain.Area > 0.25 * room.Area ? Polygons.InteriorPoint(plain.Paths) : room.LabelPoint);
            var area = Format.SquareMetres(room.Area);
            int nameSize = (int)Math.Round(15 * Px), areaSize = (int)Math.Round(13 * Px);
            var nameWidth = Font.GetStringSize(room.DisplayName, HorizontalAlignment.Left, -1, nameSize).X;
            var areaWidth = Font.GetStringSize(area, HorizontalAlignment.Left, -1, areaSize).X;
            DrawString(Font, p + new Vector2(-nameWidth / 2, -2 * Px), room.DisplayName, HorizontalAlignment.Left, -1, nameSize, LabelText);
            DrawString(Font, p + new Vector2(-areaWidth / 2, Font.GetHeight(areaSize)), area, HorizontalAlignment.Left, -1, areaSize, LabelText with { A = 0.7f });
            if (Context.ShowDimensions && PlanDimensions.RoomSize(room) is { } size)
            {
                var sizeText = $"{DimensionText(size.Width)} × {DimensionText(size.Depth)}";
                var sizeFont = (int)Math.Round(11 * Px);
                var sizeWidth = Font.GetStringSize(sizeText, HorizontalAlignment.Left, -1, sizeFont).X;
                DrawString(Font, p + new Vector2(-sizeWidth / 2, Font.GetHeight(areaSize) + Font.GetHeight(sizeFont)), sizeText,
                    HorizontalAlignment.Left, -1, sizeFont, LabelText with { A = 0.55f });
            }
        }
    }

    /// <summary>Length for dimension chains and room sizes: metres with two decimals, a third for odd millimetres.</summary>
    public static string DimensionText(double mm)
    {
        var rounded = Math.Round(mm);
        return (rounded / 1000.0).ToString(rounded % 10 == 0 ? "0.00" : "0.000", Format.German);
    }

    /// <summary>
    /// Exterior dimension chains (core: <see cref="PlanDimensions"/>): line, 45° ticks, the length above the line
    /// (vertical chains read from below). Labels that do not fit their segment are left out.
    /// </summary>
    private void DrawDimensions()
    {
        if (!Context.ShowDimensions) return;
        var color = LabelText with { A = 0.8f };
        var spacingPx = (float)(PlanDimensions.Spacing * _scale);
        var fontSize = (int)Math.Round(Math.Min(12 * Px, spacingPx * 0.6f));
        var labels = fontSize >= 7 * Px;
        foreach (var chain in Context.Dimensions)
        {
            var a = ToScreen(chain.At(chain.Ticks[0]));
            var b = ToScreen(chain.At(chain.Ticks[^1]));
            var along = (b - a).Normalized();
            var outward = new Vector2((float)chain.Outward.X, -(float)chain.Outward.Y);
            DrawLine(a - along * 6 * Px, b + along * 6 * Px, color, Px);
            var slash = (along - outward).Normalized() * 4.5f * Px;
            foreach (var t in chain.Ticks)
            {
                var p = ToScreen(chain.At(t));
                DrawLine(p - outward * 6 * Px, p + outward * 3 * Px, color, Px);
                DrawLine(p - slash, p + slash, color, 1.8f * Px);
            }
            if (!labels) continue;
            for (var i = 0; i + 1 < chain.Ticks.Count; i++)
            {
                var text = DimensionText(chain.Ticks[i + 1] - chain.Ticks[i]);
                var width = Font.GetStringSize(text, HorizontalAlignment.Left, -1, fontSize).X;
                var p0 = ToScreen(chain.At(chain.Ticks[i]));
                var p1 = ToScreen(chain.At(chain.Ticks[i + 1]));
                if (width + 8 * Px > p0.DistanceTo(p1)) continue;
                var mid = (p0 + p1) / 2;
                DrawSetTransform(mid, chain.Horizontal ? 0 : -Mathf.Pi / 2);
                DrawString(Font, new Vector2(-width / 2, -3 * Px), text, HorizontalAlignment.Left, -1, fontSize, color);
                DrawSetTransform(Vector2.Zero);
            }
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

    /// <summary>The level below, pale: its walls as outlines, and the stairs coming up as an opening in this floor.</summary>
    private void DrawLevelBelow()
    {
        if (Context.LevelBelowOutlines is not { } below) return;
        var ghost = WallFill with { A = 0.28f };
        if (!PrintMode)
            foreach (var polygon in below.Walls.Values.Concat(below.Hubs.Values)) OutlinePolygon(polygon, ghost, 1);
        foreach (var hole in Context.FloorHoles)
        {
            FillPolygon(hole, Paper);
            var points = hole.Select(ToScreen).Append(ToScreen(hole[0])).ToArray();
            for (var i = 0; i + 1 < points.Length; i++) DrawDashedLine(points[i], points[i + 1], StepLine, 1.5f * Px, 6 * Px);
        }
        foreach (var hole in Context.FloorHoles)
            DrawLabel(ToScreen(Polygons.InteriorPoint([hole])), $"Treppe von {Context.LevelBelow!.Name}", StepLine);
    }

    private void DrawStairs()
    {
        foreach (var stair in Context.Stairs)
        {
            // Floating stairs stay unfilled: only the treads exist, the space below is open.
            if (!stair.Stair.Floating) foreach (var path in stair.Footprint) FillPolygon(path, StairFill);
            foreach (var step in stair.Steps) OutlinePolygon(step.Polygon, StepLine, step.IsLanding ? 1.5f : 1);
            // Walking line with an arrow pointing up the stair.
            var line = stair.Stair.Path.Select(p => ToScreen(p)).ToArray();
            DrawPolyline(line, LabelText, 1.5f * Px, true);
            DrawCircle(line[0], 3 * Px, LabelText);
            var tip = line[^1];
            var dir = (tip - line[^2]).Normalized() * Px;
            DrawColoredPolygon([tip, tip - dir * 12 + dir.Orthogonal() * 6, tip - dir * 12 - dir.Orthogonal() * 6], LabelText);
        }
    }

    /// <summary>
    /// A pipe: runs as a bold line, a downpipe as a ring with a cross (seen from above, the pipe goes through).
    /// </summary>
    public void DrawPipe(PipeKind kind, IReadOnlyList<Point2> path, Color color, bool dashed = false, float widthFactor = 1)
    {
        var points = path.Select(p => ToScreen(p)).ToArray();
        var width = 3 * Px * widthFactor;
        if (points.Length == 1)
        {
            var r = Math.Max(5 * Px, (float)(55 * _scale));
            if (widthFactor > 1)
            {
                DrawCircle(points[0], r + 4 * Px, color);
                return;
            }
            var c = points[0];
            DrawCircle(c, r, Paper with { A = dashed ? 0 : 1 });
            DrawArc(c, r, 0, Mathf.Tau, 24, color, 2 * Px, true);
            var d = r * 0.7f;
            DrawLine(c + new Vector2(-d, -d), c + new Vector2(d, d), color, 1.5f * Px, true);
            DrawLine(c + new Vector2(-d, d), c + new Vector2(d, -d), color, 1.5f * Px, true);
            return;
        }
        for (var i = 0; i + 1 < points.Length; i++)
        {
            if (dashed) DrawDashedLine(points[i], points[i + 1], color, 2 * Px, 8 * Px);
            else DrawLine(points[i], points[i + 1], color, width, true);
        }
        if (!dashed) foreach (var p in points[1..^1]) DrawCircle(p, width / 2, color);
    }

    /// <summary>Pipes of the levels above and below, pale and dashed, so a route can be continued here.</summary>
    private void DrawAdjacentPipes()
    {
        foreach (var level in new[] { Context.LevelBelow, Context.Project.LevelAbove(Context.Level) })
            foreach (var pipe in level?.Pipes ?? [])
                DrawPipe(pipe.Kind, pipe.Path, PipeColor(pipe.Kind) with { A = 0.35f }, dashed: true);
    }

    /// <summary>
    /// Furniture symbol: the footprint filled, the top view of its boxes as lines; imported models as a box with a
    /// cross and their name.
    /// </summary>
    public void DrawFurniture(Furniture f, Color line, float alpha = 1)
    {
        var footprint = FurniturePlacement.Footprint(f);
        if (FurnitureCatalog.IsLining(f))
        {
            // Installation lining: built like a wall, so drawn like one (lighter, as it does not reach the ceiling).
            FillPolygon(footprint, WallFill with { A = 0.55f * alpha });
            OutlinePolygon(footprint, WallFill with { A = alpha }, 1.5f);
            if (line != FurnitureLine) OutlinePolygon(footprint, line with { A = line.A * alpha }, 2);
            return;
        }
        FillPolygon(footprint, FurnitureFill with { A = 0.92f * alpha });
        var color = line with { A = line.A * alpha };
        foreach (var outline in Hausplaner.Core.Meshing.FurnitureMesher.PlanOutlines(f)) OutlinePolygon(outline, color, 1);
        OutlinePolygon(footprint, color, 1.5f);
        if (!f.IsImported) return;
        DrawLine(ToScreen(footprint[0]), ToScreen(footprint[2]), color with { A = color.A * 0.4f }, Px, true);
        DrawLine(ToScreen(footprint[1]), ToScreen(footprint[3]), color with { A = color.A * 0.4f }, Px, true);
        var size = (int)Math.Round(12 * Px);
        var text = f.DisplayName;
        var width = Font.GetStringSize(text, HorizontalAlignment.Left, -1, size).X;
        var centre = ToScreen(f.Position);
        if (width < (float)(Math.Min(f.Width, f.Depth) * _scale) * 1.6f)
            DrawString(Font, centre + new Vector2(-width / 2, Font.GetAscent(size) / 2), text, HorizontalAlignment.Left, -1, size, color);
    }

    public override bool _CanDropData(Vector2 atPosition, Variant data)
    {
        if (data.VariantType != Variant.Type.String || DropHover is null) return false;
        var accepted = DropHover(atPosition, data.AsString());
        QueueRedraw();
        return accepted;
    }

    public override void _DropData(Vector2 atPosition, Variant data)
    {
        if (data.VariantType == Variant.Type.String) Dropped?.Invoke(atPosition, data.AsString());
        GrabFocus();
    }

    /// <summary>
    /// Roofs as in a building plan: the roof edge (with overhang) dashed, ridge and hip lines solid, form and pitch
    /// above the roof; shed roofs get an arrow pointing down the slope.
    /// </summary>
    private void DrawRoofs()
    {
        foreach (var roof in Context.Roofs)
        {
            var selected = !PrintMode && roof.Roof.Id == Context.SelectedRoofId;
            var color = selected ? Accent : RoofLine;
            var outline = roof.Outline.Select(ToScreen).Append(ToScreen(roof.Outline[0])).ToArray();
            for (var i = 0; i + 1 < outline.Length; i++) DrawDashedLine(outline[i], outline[i + 1], color, 1.5f * Px, 8 * Px);
            foreach (var (a, b) in roof.Lines) DrawLine(ToScreen(a), ToScreen(b), color, 1.2f * Px, true);
            if (roof.Roof.Kind == RoofKind.Shed)
            {
                var plane = roof.Planes[0];
                var centre = ToScreen((roof.Outline[0] + roof.Outline[2]) * 0.5);
                var down = new Vector2((float)-plane.Inward.X, (float)plane.Inward.Y) * Px; // screen Y points down
                var tip = centre + down * 30;
                DrawLine(centre - down * 30, tip, color, 1.5f * Px, true);
                DrawColoredPolygon([tip, tip - down * 10 + down.Orthogonal() * 5, tip - down * 10 - down.Orthogonal() * 5], color);
            }
            var top = ToScreen((roof.Outline[2] + roof.Outline[3]) * 0.5);
            var text = roof.Roof.Kind == RoofKind.Flat ? Roof.KindName(roof.Roof.Kind) : $"{Roof.KindName(roof.Roof.Kind)} {roof.Roof.Pitch}°";
            DrawLabel(top + new Vector2(0, -14 * Px), text, color);
        }
    }

    private void DrawStairLabels()
    {
        foreach (var stair in Context.Stairs)
        {
            var mid = stair.Stair.Path[0].ToPointD() + (stair.Stair.Path[1] - stair.Stair.Path[0]).ToPointD() * 0.5;
            var text = $"{stair.Risers} × {stair.RiserHeight:0} mm";
            var selected = !PrintMode && stair.Stair.Id == Context.SelectedStairId;
            DrawLabel(ToScreen(mid) + new Vector2(0, -16 * Px), text, stair.Warning is not null && !PrintMode ? Warning : selected ? Accent : StepLine);
            if (stair.Warning is not null && selected) DrawLabel(ToScreen(mid) + new Vector2(0, 12), stair.Warning, Warning);
        }
    }

    private void DrawWalls()
    {
        foreach (var wall in Context.Level.Walls)
            if (Context.Outlines.Walls.TryGetValue(wall.Id, out var polygon)) FillPolygon(polygon, wall.LoadBearing ? WallFill : PartitionFill);
        foreach (var (nodeId, hub) in Context.Outlines.Hubs)
            FillPolygon(hub, Context.Level.WallsAt(nodeId).Any(w => w.LoadBearing) ? WallFill : PartitionFill);
        if (PrintMode) return;
        foreach (var wall in Context.Level.Walls.Where(w => w.Locked))
            if (Context.Outlines.Walls.TryGetValue(wall.Id, out var polygon)) DrawLock(polygon);
    }

    /// <summary>Small padlock in the middle of a fixed wall.</summary>
    private void DrawLock(PointD[] polygon)
    {
        var centre = ToScreen(new PointD(polygon.Average(p => p.X), polygon.Average(p => p.Y)));
        DrawRect(new Rect2(centre + new Vector2(-5, -1), new Vector2(10, 8)), Colors.White);
        DrawArc(centre + new Vector2(0, -1), 3.5f, Mathf.Pi, Mathf.Tau, 10, Colors.White, 1.8f, true);
    }

    /// <summary>
    /// Plan symbol of an opening (docs/04-bedienkonzept.md): the gap in the wall with jamb lines; windows with glass
    /// lines, doors with leaf and swing arc (hinge at <see cref="Opening.HingeAtB"/>, swing side <see cref="Opening.Flip"/>).
    /// </summary>
    public void DrawOpening(OpeningFrame f, Opening o, Color line, Color? gap = null)
    {
        var (h, t) = (f.HalfWidth, f.Thickness / 2);
        FillPolygon([f.At(-h, -t), f.At(h, -t), f.At(h, t), f.At(-h, t)], gap ?? Paper);
        var width = 1.5f * Px;
        DrawLine(ToScreen(f.At(-h, -t)), ToScreen(f.At(-h, t)), line, width, true);
        DrawLine(ToScreen(f.At(h, -t)), ToScreen(f.At(h, t)), line, width, true);
        switch (o.Kind)
        {
            case OpeningKind.Window:
                DrawLine(ToScreen(f.At(-h, -t)), ToScreen(f.At(h, -t)), line, Px, true);
                DrawLine(ToScreen(f.At(-h, t)), ToScreen(f.At(h, t)), line, Px, true);
                DrawLine(ToScreen(f.At(-h, 0)), ToScreen(f.At(h, 0)), line, Px, true);
                break;
            case OpeningKind.Door:
                DrawDoor(f, o, line);
                break;
            case OpeningKind.Gate:
            {
                // Garage door: closed panel line on its side, dashed overhead track into the room.
                var side = o.Flip ? -1 : 1;
                DrawLine(ToScreen(f.At(-h, side * (t + 20))), ToScreen(f.At(h, side * (t + 20))), line, 2.5f * Px, true);
                var depth = side * (t + Math.Min(o.Height, 2500));
                DrawDashedLine(ToScreen(f.At(-h, side * t)), ToScreen(f.At(-h, depth)), line with { A = 0.5f }, Px, 6 * Px);
                DrawDashedLine(ToScreen(f.At(h, side * t)), ToScreen(f.At(h, depth)), line with { A = 0.5f }, Px, 6 * Px);
                break;
            }
            default:
                DrawDashedLine(ToScreen(f.At(-h, 0)), ToScreen(f.At(h, 0)), line with { A = 0.6f }, Px, 5 * Px);
                break;
        }
    }

    /// <summary>Door leaves by <see cref="DoorStyle"/>: hinged leaves with swing arcs, sliding leaves with their parking place.</summary>
    private void DrawDoor(OpeningFrame f, Opening o, Color line)
    {
        var (h, t) = (f.HalfWidth, f.Thickness / 2);
        var side = o.Flip ? -1 : 1;
        var hu = o.HingeAtB ? h : -h;
        var pale = line with { A = 0.6f };
        switch (o.Style)
        {
            case DoorStyle.Double:
                SwingLeaf(f, -h, 0, side, line);
                SwingLeaf(f, h, 0, side, line);
                break;
            case DoorStyle.Swing:
                SwingLeaf(f, hu, -hu, side, line);
                SwingLeaf(f, hu, -hu, -side, pale, leaf: false);
                break;
            case DoorStyle.Sliding:
            {
                // Leaf on the wall face, its open position beside the opening dashed, arrow in the sliding direction.
                var v = side * (t + 30);
                var park = Math.Sign(hu);
                DrawLine(ToScreen(f.At(-h - 40, v)), ToScreen(f.At(h + 40, v)), line, 2.5f * Px, true);
                DrawDashedLine(ToScreen(f.At(park * (h + 40), v)), ToScreen(f.At(park * (3 * h + 40), v)), pale, Px, 5 * Px);
                SlideArrow(f, side * (t + 140), park, h, line);
                break;
            }
            case DoorStyle.Pocket:
            {
                // Leaf in the middle of the wall, running into a pocket in the wall beside the opening.
                var park = Math.Sign(hu);
                DrawLine(ToScreen(f.At(-h, 0)), ToScreen(f.At(h, 0)), line, 2.5f * Px, true);
                DrawDashedLine(ToScreen(f.At(park * h, 0)), ToScreen(f.At(park * 3 * h, 0)), pale, Px, 5 * Px);
                SlideArrow(f, side * (t + 140), park, h, line);
                break;
            }
            default:
                SwingLeaf(f, hu, -hu, side, line);
                break;
        }
        if (o.Glazed && o.Style is DoorStyle.Single or DoorStyle.Double or DoorStyle.Swing)
        {
            // Glass: a thin double line along the closed leaf position.
            DrawLine(ToScreen(f.At(-h, -8)), ToScreen(f.At(h, -8)), pale, Px, true);
            DrawLine(ToScreen(f.At(-h, 8)), ToScreen(f.At(h, 8)), pale, Px, true);
        }
    }

    /// <summary>A hinged leaf at <paramref name="hingeU"/> reaching to <paramref name="closedU"/> when shut, drawn open by 90°.</summary>
    private void SwingLeaf(OpeningFrame f, double hingeU, double closedU, int side, Color line, bool leaf = true)
    {
        var t = f.Thickness / 2;
        var length = Math.Abs(closedU - hingeU);
        var hinge = ToScreen(f.At(hingeU, side * t));
        var tip = ToScreen(f.At(hingeU, side * (t + length)));
        var closed = ToScreen(f.At(closedU, side * t));
        if (leaf) DrawLine(hinge, tip, line, 2 * Px, true);
        var a0 = (tip - hinge).Angle();
        var delta = Mathf.Wrap((closed - hinge).Angle() - a0, -Mathf.Pi, Mathf.Pi);
        DrawArc(hinge, hinge.DistanceTo(tip), a0, a0 + delta, 24, line with { A = 0.7f }, Px, true);
    }

    private void SlideArrow(OpeningFrame f, double v, int direction, double h, Color line)
    {
        var from = ToScreen(f.At(-direction * h * 0.4, v));
        var to = ToScreen(f.At(direction * h * 0.4, v));
        DrawLine(from, to, line, Px, true);
        var back = (from - to).Normalized() * 7 * Px;
        DrawLine(to, to + back.Rotated(0.5f), line, Px, true);
        DrawLine(to, to + back.Rotated(-0.5f), line, Px, true);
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
        DrawPolyline(points, color, width * Px, true);
    }

    public void DrawLabel(Vector2 center, string text, Color color)
    {
        var size = (int)Math.Round(14 * Px);
        var textSize = Font.GetStringSize(text, HorizontalAlignment.Left, -1, size);
        var pad = new Vector2(4, 2) * Px;
        var rect = new Rect2(center - textSize / 2 - pad, textSize + 2 * pad);
        DrawRect(rect, new Color(1, 1, 1, 0.9f));
        DrawString(Font, new Vector2(rect.Position.X + pad.X, rect.Position.Y + pad.Y + Font.GetAscent(size)), text,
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
    public static PointD[] WallRectangle(PointD a, PointD b, double thickness, WallAlign align = WallAlign.Center)
    {
        var wall = new Wall("", "", "", (int)thickness, Align: align);
        var left = (b - a).Normalized().Left;
        var (l, r) = (left * wall.LeftExtent, left * -wall.RightExtent);
        return [a + r, b + r, b + l, a + l];
    }
}
