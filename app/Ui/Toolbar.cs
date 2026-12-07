using Godot;

namespace Hausplaner.App.Ui;

public enum ToolKind { Select, Wall }

/// <summary>Left tool bar: tools plus undo/redo.</summary>
public partial class Toolbar : PanelContainer
{
    private readonly Dictionary<ToolKind, Button> _toolButtons = new();
    private Button _undo = null!;
    private Button _redo = null!;

    public event Action<ToolKind>? ToolRequested;
    public event Action? UndoRequested;
    public event Action? RedoRequested;

    public override void _Ready()
    {
        CustomMinimumSize = new Vector2(150, 0);
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 6);
        AddChild(box);

        box.AddChild(new Label { Text = "Werkzeuge" });
        var group = new ButtonGroup();
        AddTool(box, group, ToolKind.Select, "Auswählen (V)");
        AddTool(box, group, ToolKind.Wall, "Wand (W)");

        box.AddChild(new HSeparator());
        _undo = MakeButton("Rückgängig", "Strg+Z");
        _undo.Pressed += () => UndoRequested?.Invoke();
        box.AddChild(_undo);
        _redo = MakeButton("Wiederholen", "Strg+Y");
        _redo.Pressed += () => RedoRequested?.Invoke();
        box.AddChild(_redo);
    }

    public void SetActiveTool(ToolKind tool) => _toolButtons[tool].SetPressedNoSignal(true);

    public void SetUndoState(string? undo, string? redo)
    {
        _undo.Disabled = undo is null;
        _undo.TooltipText = undo is null ? "Nichts rückgängig zu machen" : $"Rückgängig: {undo} (Strg+Z)";
        _redo.Disabled = redo is null;
        _redo.TooltipText = redo is null ? "Nichts zu wiederholen" : $"Wiederholen: {redo} (Strg+Y)";
    }

    private void AddTool(VBoxContainer box, ButtonGroup group, ToolKind tool, string text)
    {
        var button = MakeButton(text, null);
        button.ToggleMode = true;
        button.ButtonGroup = group;
        button.Pressed += () => ToolRequested?.Invoke(tool);
        _toolButtons[tool] = button;
        box.AddChild(button);
    }

    private static Button MakeButton(string text, string? tooltip) => new()
    {
        Text = text,
        TooltipText = tooltip ?? "",
        FocusMode = FocusModeEnum.None, // keyboard (Space, shortcuts) stays with the floor plan
        Alignment = HorizontalAlignment.Left,
    };
}
