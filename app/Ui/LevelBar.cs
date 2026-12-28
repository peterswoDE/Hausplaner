using Godot;
using Hausplaner.App.Editor2D;
using Hausplaner.Core.Commands;

namespace Hausplaner.App.Ui;

/// <summary>
/// Storey switcher above the plan (docs/04-bedienkonzept.md): one button per level from the bottom up, "+" adds a storey
/// on top, and the "Dach ab" toggle hides everything above the active level in 3D.
/// </summary>
public partial class LevelBar : PanelContainer
{
    private EditorContext _context = null!;
    private HBoxContainer _levels = null!;
    private Button _cutAway = null!;
    private HBoxContainer _sunControls = null!;
    private OptionButton _month = null!;
    private HSlider _hour = null!;
    private Label _hourLabel = null!;

    /// <summary>Month (1–12) and solar time (hours) changed for the 3D sun.</summary>
    public event Action<int, double>? DaylightChanged;

    /// <summary>Raised when "Dach ab" is toggled.</summary>
    public event Action<bool>? CutAwayToggled;

    /// <summary>„Maße“ toggled (dimension chains in the floor plan).</summary>
    public event Action<bool>? DimensionsToggled;

    private Button _dimensions = null!;

    /// <summary>„Begehen“ pressed (first-person view).</summary>
    public event Action? WalkRequested;

    public void Init(EditorContext context)
    {
        _context = context;
        context.ModelChanged += Rebuild;
        context.LevelChanged += Rebuild;
    }

    public override void _Ready()
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 6);
        AddChild(row);
        row.AddChild(new Label { Text = "  Geschoss:" });
        _levels = new HBoxContainer();
        row.AddChild(_levels);
        var add = new Button { Text = "+ oben", TooltipText = "Neues Geschoss oben anlegen (übernimmt Außenwände und tragende Wände)", FocusMode = FocusModeEnum.None };
        add.Pressed += AddLevel;
        row.AddChild(add);
        var basement = new Button { Text = "+ Keller", TooltipText = "Kellergeschoss unter dem untersten Geschoss anlegen (übernimmt dessen Außenwände und tragende Wände)", FocusMode = FocusModeEnum.None };
        basement.Pressed += () =>
        {
            var command = new AddBasementCommand(_context.Project);
            if (_context.Stack.Execute(command)) _context.SetLevel(command.NewLevelId!);
        };
        row.AddChild(basement);
        row.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        _sunControls = new HBoxContainer { Visible = false };
        _sunControls.AddThemeConstantOverride("separation", 6);
        _sunControls.AddChild(new Label { Text = "Sonne:" });
        _month = new OptionButton { FocusMode = FocusModeEnum.None, TooltipText = "Monat (Sonnenstand am 21.)" };
        string[] months = ["Jan", "Feb", "Mär", "Apr", "Mai", "Jun", "Jul", "Aug", "Sep", "Okt", "Nov", "Dez"];
        for (var i = 0; i < 12; i++) _month.AddItem(months[i], i + 1);
        _month.Select(DateTime.Now.Month - 1);
        _month.ItemSelected += _ => EmitDaylight();
        _sunControls.AddChild(_month);
        _hour = new HSlider
        {
            MinValue = 4, MaxValue = 22, Step = 0.25, Value = 15, CustomMinimumSize = new Vector2(160, 0),
            SizeFlagsVertical = SizeFlags.ShrinkCenter, FocusMode = FocusModeEnum.None, TooltipText = "Uhrzeit (Sommerzeit April–Oktober)",
        };
        _hour.ValueChanged += _ => EmitDaylight();
        _sunControls.AddChild(_hour);
        _hourLabel = new Label { CustomMinimumSize = new Vector2(48, 0) };
        _sunControls.AddChild(_hourLabel);
        row.AddChild(_sunControls);
        _dimensions = new Button
        {
            Text = "Maße", ToggleMode = true, FocusMode = FocusModeEnum.None, ButtonPressed = _context.ShowDimensions,
            TooltipText = "Grundriss: Maßketten außen (Öffnungen, Versprünge, Gesamtlänge) und Raummaße anzeigen, auch im Export",
        };
        _dimensions.Toggled += on => DimensionsToggled?.Invoke(on);
        row.AddChild(_dimensions);
        _cutAway = new Button
        {
            Text = "Dach ab", ToggleMode = true, FocusMode = FocusModeEnum.None,
            TooltipText = "3D: Geschosse über dem aktiven und seine Decke ausblenden",
        };
        _cutAway.Toggled += on => CutAwayToggled?.Invoke(on);
        row.AddChild(_cutAway);
        var walk = new Button
        {
            Text = "Begehen (G)", FocusMode = FocusModeEnum.None,
            TooltipText = "3D in Ich-Perspektive: Maus schaut, W/A/S/D gehen, Shift schneller, Esc beendet",
        };
        walk.Pressed += () => WalkRequested?.Invoke();
        row.AddChild(walk);
        Rebuild();
    }

    /// <summary>Sun controls are only shown with the 3D view.</summary>
    public void SetViewMode(bool is3D)
    {
        _sunControls.Visible = is3D;
        _dimensions.Visible = !is3D;
        if (is3D) EmitDaylight();
    }

    private void EmitDaylight()
    {
        var hour = _hour.Value;
        _hourLabel.Text = $"{(int)hour}:{(int)Math.Round((hour - (int)hour) * 60):00} Uhr";
        DaylightChanged?.Invoke(_month.GetSelectedId(), hour);
    }

    private void AddLevel()
    {
        var command = new AddLevelCommand(_context.Project);
        if (_context.Stack.Execute(command)) _context.SetLevel(command.NewLevelId!);
    }

    private void Rebuild()
    {
        if (_levels is null) return;
        foreach (var child in _levels.GetChildren()) child.QueueFree();
        var group = new ButtonGroup();
        foreach (var level in _context.Project.Levels)
        {
            var id = level.Id;
            var button = new Button
            {
                Text = level.Name, ToggleMode = true, ButtonGroup = group, FocusMode = FocusModeEnum.None,
                TooltipText = "Geschoss wechseln (Bild↑ / Bild↓)",
            };
            button.SetPressedNoSignal(id == _context.LevelId);
            button.Pressed += () => _context.SetLevel(id);
            _levels.AddChild(button);
        }
    }
}
