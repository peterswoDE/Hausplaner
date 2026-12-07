using Godot;
using Hausplaner.App.Editor2D;
using Hausplaner.Core.Commands;
using Hausplaner.Core.Model;

namespace Hausplaner.App.Ui;

/// <summary>Right panel: properties of the selection, or defaults for new walls.</summary>
public partial class PropertiesPanel : PanelContainer
{
    private EditorContext _context = null!;
    private Label _title = null!;
    private Label _info = null!;
    private Label _thicknessLabel = null!;
    private SpinBox _thickness = null!;
    private bool _updating;

    public void Init(EditorContext context)
    {
        _context = context;
        context.SelectionChanged += Refresh;
        context.ModelChanged += Refresh;
    }

    public override void _Ready()
    {
        CustomMinimumSize = new Vector2(240, 0);
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 8);
        AddChild(box);

        _title = new Label();
        _title.AddThemeFontSizeOverride("font_size", 18);
        box.AddChild(_title);
        _info = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        box.AddChild(_info);

        _thicknessLabel = new Label();
        box.AddChild(_thicknessLabel);
        _thickness = new SpinBox { MinValue = 50, MaxValue = 600, Step = 5, Suffix = "mm" };
        _thickness.ValueChanged += OnThicknessChanged;
        box.AddChild(_thickness);

        var presets = new HBoxContainer();
        box.AddChild(presets);
        presets.AddChild(Preset("24 cm außen", Wall.DefaultExteriorThickness));
        presets.AddChild(Preset("11,5 cm innen", Wall.DefaultInteriorThickness));

        Refresh();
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
            _thicknessLabel.Text = "Wanddicke für neue Wände";
            _thickness.Value = _context.WallThickness;
        }
        else
        {
            _title.Text = "Grundriss";
            _info.Text = $"{level.Name}: {level.Walls.Count} Wände";
            _thicknessLabel.Text = "Wanddicke für neue Wände";
            _thickness.Value = _context.WallThickness;
        }
        _updating = false;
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
