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
    private bool _updating;

    public void Init(EditorContext context)
    {
        _context = context;
        context.SelectionChanged += Refresh;
        context.ModelChanged += Refresh;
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
        presets.AddChild(Preset("24 cm außen", Wall.DefaultExteriorThickness));
        presets.AddChild(Preset("11,5 cm innen", Wall.DefaultInteriorThickness));

        Refresh();
    }

    /// <summary>Puts the keyboard focus into the room name field (double click on a room).</summary>
    public void FocusRoomName()
    {
        if (_roomBox.Visible) _roomName.GrabFocus();
    }

    private Button Preset(string text, int value)
    {
        var b = new Button { Text = text, FocusMode = FocusModeEnum.None, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        b.Pressed += () => _thickness.Value = value;
        return b;
    }

    private void Refresh()
    {
        if (_title is null) return;
        _updating = true;
        var level = _context.Level;
        _roomBox.Visible = false;
        _thicknessBox.Visible = true;
        _thicknessLabel.Text = "Wanddicke für neue Wände";
        _thickness.Value = _context.WallThickness;

        if (_context.SelectedWallId is { } wallId && level.FindWall(wallId) is { } wall)
        {
            var a = level.GetNode(wall.A).Position;
            var b = level.GetNode(wall.B).Position;
            _title.Text = "Wand";
            _info.Text = $"Länge: {Format.Metres((a - b).Length)}";
            _thicknessLabel.Text = "Dicke";
            _thickness.Value = wall.Thickness;
        }
        else if (_context.SelectedNodeId is { } nodeId && level.FindNode(nodeId) is { } node)
        {
            _title.Text = "Knoten";
            _info.Text = $"X: {Format.Metres(node.X)}\nY: {Format.Metres(node.Y)}\nWände: {level.WallsAt(nodeId).Count()}";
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
                + $"Wohnfläche: {Format.SquareMetres(rooms.Sum(r => r.Area))}";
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
