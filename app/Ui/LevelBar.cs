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

    /// <summary>Raised when "Dach ab" is toggled.</summary>
    public event Action<bool>? CutAwayToggled;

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
