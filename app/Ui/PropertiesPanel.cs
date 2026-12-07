using Godot;
using Hausplaner.App.Editor2D;
using Hausplaner.Core.Commands;
using Hausplaner.Core.Geometry;
using Hausplaner.Core.Model;

namespace Hausplaner.App.Ui;

/// <summary>Right panel: properties of the selection (wall, node, room), or defaults for new walls.</summary>
public partial class PropertiesPanel : PanelContainer
{
    private EditorContext _context = null!;
    private Label _title = null!;
    private Label _info = null!;
    private VBoxContainer _thicknessBox = null!;
    private Label _thicknessLabel = null!;
    private SpinBox _thickness = null!;
    private VBoxContainer _roomBox = null!;
    private LineEdit _roomName = null!;
    private PointD? _editedRoomPoint;
    private VBoxContainer _zoneBox = null!;
    private SpinBox _zoneHeight = null!;
    private OptionButton _zoneEdge = null!;
    private VBoxContainer _openingBox = null!;
    private OptionButton _openingKind = null!;
    private SpinBox _openingWidth = null!;
    private SpinBox _openingHeight = null!;
    private Label _openingSillLabel = null!;
    private SpinBox _openingSill = null!;
    private HBoxContainer _doorButtons = null!;
    private CheckBox _loadBearing = null!;
    private VBoxContainer _stairBox = null!;
    private SpinBox _stairWidth = null!;
    private VBoxContainer _levelBox = null!;
    private LineEdit _levelName = null!;
    private SpinBox _levelWallHeight = null!;
    private SpinBox _levelSlab = null!;
    private Button _levelDelete = null!;
    private bool _updating;

    public void Init(EditorContext context)
    {
        _context = context;
        context.SelectionChanged += Refresh;
        context.ModelChanged += Refresh;
        context.LevelChanged += Refresh;
    }

    public override void _Ready()
    {
        CustomMinimumSize = new Vector2(250, 0);
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 8);
        AddChild(box);

        _title = new Label();
        _title.AddThemeFontSizeOverride("font_size", 18);
        box.AddChild(_title);

        _roomBox = new VBoxContainer();
        box.AddChild(_roomBox);
        _roomBox.AddChild(new Label { Text = "Name" });
        _roomName = new LineEdit { PlaceholderText = Room.DefaultName, SelectAllOnFocus = true };
        _roomName.TextSubmitted += _ => { CommitRoomName(); _roomName.ReleaseFocus(); };
        _roomName.FocusExited += CommitRoomName;
        _roomBox.AddChild(_roomName);

        _zoneBox = new VBoxContainer();
        box.AddChild(_zoneBox);
        _zoneBox.AddChild(new Label { Text = "Höhe über Fußboden" });
        _zoneHeight = new SpinBox
        {
            MinValue = -EditorContext.MaxZoneHeight, MaxValue = EditorContext.MaxZoneHeight, Step = 10, Suffix = "mm",
            TooltipText = "Auch per Mausrad über der Zone: ±10 mm, mit Shift ±100 mm",
        };
        _zoneHeight.ValueChanged += v => { if (!_updating) _context.SetSelectedZoneHeight((int)Math.Round(v)); };
        _zoneBox.AddChild(_zoneHeight);
        _zoneBox.AddChild(new Label { Text = "Kante" });
        _zoneEdge = new OptionButton();
        _zoneEdge.AddItem("Stufen", (int)EdgeStyle.Steps);
        _zoneEdge.AddItem("Senkrechte Kante", (int)EdgeStyle.Wall);
        _zoneEdge.ItemSelected += OnZoneEdgeSelected;
        _zoneBox.AddChild(_zoneEdge);

        _openingBox = new VBoxContainer();
        box.AddChild(_openingBox);
        _openingKind = new OptionButton();
        _openingKind.AddItem("Tür", (int)OpeningKind.Door);
        _openingKind.AddItem("Durchgang (ohne Tür)", (int)OpeningKind.Passage);
        _openingKind.ItemSelected += i => SetOpening(kind: (OpeningKind)_openingKind.GetItemId((int)i));
        _openingBox.AddChild(_openingKind);
        _openingWidth = OpeningSpin("Breite", 300, 6000, v => SetOpening(width: v));
        _openingHeight = OpeningSpin("Höhe", 200, 4000, v => SetOpening(height: v));
        _openingSillLabel = new Label { Text = "Brüstungshöhe" };
        _openingBox.AddChild(_openingSillLabel);
        _openingSill = new SpinBox { MinValue = 0, MaxValue = 3000, Step = 10, Suffix = "mm" };
        _openingSill.ValueChanged += v => { if (!_updating) SetOpening(sill: (int)Math.Round(v)); };
        _openingBox.AddChild(_openingSill);
        _doorButtons = new HBoxContainer();
        _openingBox.AddChild(_doorButtons);
        var swing = new Button { Text = "Aufschlag", TooltipText = "Tür zur anderen Wandseite öffnen", FocusMode = FocusModeEnum.None, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        swing.Pressed += () => { if (_context.SelectedOpening is { } o) SetOpening(flip: !o.Flip); };
        var hinge = new Button { Text = "Anschlag", TooltipText = "Band (Scharnier) auf die andere Seite", FocusMode = FocusModeEnum.None, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        hinge.Pressed += () => { if (_context.SelectedOpening is { } o) SetOpening(hingeAtB: !o.HingeAtB); };
        _doorButtons.AddChild(swing);
        _doorButtons.AddChild(hinge);

        _info = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        box.AddChild(_info);

        _thicknessBox = new VBoxContainer();
        box.AddChild(_thicknessBox);
        _thicknessLabel = new Label();
        _thicknessBox.AddChild(_thicknessLabel);
        _thickness = new SpinBox { MinValue = 50, MaxValue = 600, Step = 5, Suffix = "mm" };
        _thickness.ValueChanged += OnThicknessChanged;
        _thicknessBox.AddChild(_thickness);
        var presets = new HBoxContainer();
        _thicknessBox.AddChild(presets);
        presets.AddChild(Preset("24 cm außen", Wall.DefaultExteriorThickness, loadBearing: true));
        presets.AddChild(Preset("11,5 cm innen", Wall.DefaultInteriorThickness, loadBearing: false));
        _loadBearing = new CheckBox
        {
            Text = "Tragende Wand", FocusMode = FocusModeEnum.None,
            TooltipText = "Tragende Wände werden dunkel gezeichnet und beim Anlegen eines Geschosses darüber übernommen.",
        };
        _loadBearing.Toggled += OnLoadBearingToggled;
        _thicknessBox.AddChild(_loadBearing);

        _stairBox = new VBoxContainer();
        box.AddChild(_stairBox);
        _stairBox.AddChild(new Label { Text = "Breite" });
        _stairWidth = new SpinBox { MinValue = StairLayout.MinWidth, MaxValue = 3000, Step = 10, Suffix = "mm" };
        _stairWidth.ValueChanged += OnStairWidthChanged;
        _stairBox.AddChild(_stairWidth);

        _levelBox = new VBoxContainer();
        box.AddChild(_levelBox);
        _levelBox.AddChild(new Label { Text = "Geschossname" });
        _levelName = new LineEdit { SelectAllOnFocus = true };
        _levelName.TextSubmitted += _ => { CommitLevelName(); _levelName.ReleaseFocus(); };
        _levelName.FocusExited += CommitLevelName;
        _levelBox.AddChild(_levelName);
        _levelBox.AddChild(new Label { Text = "Raumhöhe (Wandhöhe)" });
        _levelWallHeight = new SpinBox { MinValue = 1800, MaxValue = 6000, Step = 10, Suffix = "mm" };
        _levelWallHeight.ValueChanged += v => SetLevel(wallHeight: (int)Math.Round(v));
        _levelBox.AddChild(_levelWallHeight);
        _levelBox.AddChild(new Label { Text = "Deckenstärke" });
        _levelSlab = new SpinBox { MinValue = 0, MaxValue = 600, Step = 10, Suffix = "mm" };
        _levelSlab.ValueChanged += v => SetLevel(slab: (int)Math.Round(v));
        _levelBox.AddChild(_levelSlab);
        _levelDelete = new Button { Text = "Geschoss löschen", FocusMode = FocusModeEnum.None };
        _levelDelete.Pressed += () => _context.Execute(new DeleteLevelCommand(_context.Project, _context.LevelId));
        _levelBox.AddChild(_levelDelete);

        Refresh();
    }

    /// <summary>Puts the keyboard focus into the room name field (double click on a room).</summary>
    public void FocusRoomName()
    {
        if (_roomBox.Visible) _roomName.GrabFocus();
    }

    private Button Preset(string text, int value, bool loadBearing)
    {
        var b = new Button { Text = text, FocusMode = FocusModeEnum.None, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        b.Pressed += () =>
        {
            _thickness.Value = value;
            if (_context.SelectedWallId is null) _loadBearing.ButtonPressed = loadBearing; // defaults for new walls
        };
        return b;
    }

    private void OnLoadBearingToggled(bool on)
    {
        if (_updating) return;
        if (_context.SelectedWallId is { } wallId)
            _context.Execute(new SetWallLoadBearingCommand(_context.Project, _context.LevelId, [wallId], on));
        else
            _context.NewWallLoadBearing = on;
    }

    private void OnStairWidthChanged(double value)
    {
        if (_updating) return;
        var width = (int)Math.Round(value);
        if (_context.SelectedStairId is { } id)
        {
            if (!_context.Stack.Execute(new EditStairCommand(_context.Project, _context.LevelId, id, width: width))) Refresh();
        }
        else
        {
            _context.StairWidth = width;
        }
    }

    private void SetLevel(int? wallHeight = null, int? slab = null)
    {
        if (_updating) return;
        _context.Execute(new SetLevelCommand(_context.Project, _context.LevelId, wallHeight: wallHeight, slabThickness: slab));
    }

    private void CommitLevelName()
    {
        if (_updating || _levelName.Text.Trim() == _context.Level.Name || _levelName.Text.Trim().Length == 0) return;
        _context.Execute(new SetLevelCommand(_context.Project, _context.LevelId, name: _levelName.Text));
    }

    private void Refresh()
    {
        if (_title is null) return;
        _updating = true;
        var level = _context.Level;
        _roomBox.Visible = false;
        _zoneBox.Visible = false;
        _openingBox.Visible = false;
        _stairBox.Visible = false;
        _levelBox.Visible = false;
        _thicknessBox.Visible = true;
        _thicknessLabel.Text = "Wanddicke für neue Wände";
        _thickness.Value = _context.WallThickness;
        _loadBearing.ButtonPressed = _context.NewWallLoadBearing;
        _stairWidth.Value = _context.StairWidth;

        if (_context.SelectedWallId is { } wallId && level.FindWall(wallId) is { } wall)
        {
            var a = level.GetNode(wall.A).Position;
            var b = level.GetNode(wall.B).Position;
            _title.Text = "Wand";
            _info.Text = $"Länge: {Format.Metres((a - b).Length)}";
            _thicknessLabel.Text = "Dicke";
            _thickness.Value = wall.Thickness;
            _loadBearing.ButtonPressed = wall.LoadBearing;
        }
        else if (_context.Stairs.FirstOrDefault(s => s.Stair.Id == _context.SelectedStairId) is { } stair)
        {
            _title.Text = stair.Stair.Path.Count switch { 2 => "Treppe (gerade)", 3 => "Treppe (L)", _ => "Treppe (U)" };
            _stairBox.Visible = true;
            _thicknessBox.Visible = false;
            _stairWidth.Value = stair.Stair.Width;
            var target = _context.Project.LevelAbove(level)?.Name ?? "(noch kein Geschoss darüber)";
            _info.Text = $"Nach: {target}\n{stair.Risers} Steigungen à {stair.RiserHeight:0} mm\nHöhe: {Format.Metres(stair.ClimbHeight)}"
                + (stair.Warning is { } warning ? $"\n⚠ {warning}" : "");
        }
        else if (_context.SelectedNodeId is { } nodeId && level.FindNode(nodeId) is { } node)
        {
            _title.Text = "Knoten";
            _info.Text = $"X: {Format.Metres(node.X)}\nY: {Format.Metres(node.Y)}\nWände: {level.WallsAt(nodeId).Count()}";
        }
        else if (_context.SelectedOpening is { } opening)
        {
            _title.Text = opening.Kind switch { OpeningKind.Door => "Tür", OpeningKind.Window => "Fenster", _ => "Durchgang" };
            _openingBox.Visible = true;
            _thicknessBox.Visible = false;
            var isWindow = opening.Kind == OpeningKind.Window;
            _openingKind.Visible = !isWindow;
            if (!isWindow) _openingKind.Select(_openingKind.GetItemIndex((int)opening.Kind));
            _openingWidth.Value = opening.Width;
            _openingHeight.Value = opening.Height;
            _openingSillLabel.Visible = _openingSill.Visible = isWindow;
            _openingSill.Value = opening.SillHeight;
            _doorButtons.Visible = opening.Kind == OpeningKind.Door;
            var hostWall = level.GetWall(opening.WallId);
            var range = OpeningPlacement.Range(level, hostWall, opening.Width);
            _info.Text = range is { } r
                ? $"Abstand zur Wand: {Format.Metres(opening.Offset - r.Min)} / {Format.Metres(r.Max - opening.Offset)}\nWanddicke: {hostWall.Thickness} mm"
                : $"Wanddicke: {hostWall.Thickness} mm";
        }
        else if (_context.SelectedZone is { } zone)
        {
            _title.Text = zone.HeightOffset >= 0 ? "Podest" : "Absenkung";
            _zoneBox.Visible = true;
            _thicknessBox.Visible = false;
            _zoneHeight.Value = zone.HeightOffset;
            _zoneEdge.Select(_zoneEdge.GetItemIndex((int)(zone.EdgeStyle == EdgeStyle.Wall ? EdgeStyle.Wall : EdgeStyle.Steps)));
            var area = Math.Abs(Polygons.SignedArea(zone.Polygon.Select(p => p.ToPointD()).ToArray()));
            var floors = _context.Floors;
            var steps = floors.SelectMany(f => f.Regions).Where(r => r.ZoneId == zone.Id && r.IsStep).Select(r => r.Height).Distinct().Count();
            var warnings = floors.SelectMany(f => f.Warnings).Where(w => w.ZoneId == zone.Id).Select(w => w.Message).Distinct();
            _info.Text = $"Fläche: {Format.SquareMetres(area)}"
                + (steps > 0 ? $"\n{steps + 1} Stufen" : "")
                + string.Concat(warnings.Select(w => $"\n⚠ {w}"));
        }
        else if (_context.SelectedRoom is { } room)
        {
            _title.Text = "Raum";
            _roomBox.Visible = true;
            _thicknessBox.Visible = false;
            _editedRoomPoint = _context.SelectedRoomPoint;
            if (!_roomName.HasFocus()) _roomName.Text = room.Info?.Name ?? "";
            _info.Text = $"Fläche: {Format.SquareMetres(room.Area)}\nWände: {room.WallIds.Count}";
        }
        else
        {
            var rooms = _context.Rooms;
            _title.Text = "Grundriss";
            _info.Text = $"{level.Name}: {level.Walls.Count} Wände, {rooms.Count} Räume\n"
                + $"Wohnfläche: {Format.SquareMetres(rooms.Sum(r => r.Area))}\n"
                + $"Fußboden auf {Format.Metres(level.Elevation)}";
            _levelBox.Visible = true;
            if (!_levelName.HasFocus()) _levelName.Text = level.Name;
            _levelWallHeight.Value = level.WallHeight;
            _levelSlab.Value = level.SlabThickness;
            _levelDelete.Disabled = _context.Project.Levels.Count <= 1;
        }
        _updating = false;
    }

    private void CommitRoomName()
    {
        if (_updating || _editedRoomPoint is not { } point) return;
        var room = RoomDetection.RoomAt(_context.Rooms, point);
        if (room is null || (room.Info?.Name ?? "") == _roomName.Text.Trim()) return;
        _context.Execute(new SetRoomNameCommand(_context.Project, _context.LevelId, point, _roomName.Text));
    }

    private SpinBox OpeningSpin(string label, int min, int max, Action<int> commit)
    {
        _openingBox.AddChild(new Label { Text = label });
        var spin = new SpinBox { MinValue = min, MaxValue = max, Step = 5, Suffix = "mm" };
        spin.ValueChanged += v => { if (!_updating) commit((int)Math.Round(v)); };
        _openingBox.AddChild(spin);
        return spin;
    }

    private void SetOpening(OpeningKind? kind = null, int? width = null, int? height = null, int? sill = null, bool? flip = null, bool? hingeAtB = null)
    {
        if (_updating || _context.SelectedOpeningId is not { } id) return;
        var ok = _context.Stack.Execute(new SetOpeningCommand(_context.Project, _context.LevelId, id, kind, width, height, sill, flip, hingeAtB));
        if (!ok) Refresh(); // e.g. too wide for the wall: show the old values again
    }

    private void OnZoneEdgeSelected(long index)
    {
        if (_updating || _context.SelectedZoneId is not { } id) return;
        var style = (EdgeStyle)_zoneEdge.GetItemId((int)index);
        _context.Execute(new SetFloorZoneCommand(_context.Project, _context.LevelId, id, edgeStyle: style));
    }

    private void OnThicknessChanged(double value)
    {
        if (_updating) return;
        var thickness = (int)Math.Round(value);
        if (_context.SelectedWallId is { } wallId)
            _context.Execute(new SetWallThicknessCommand(_context.Project, _context.LevelId, [wallId], thickness));
        else
            _context.WallThickness = thickness;
    }
}
