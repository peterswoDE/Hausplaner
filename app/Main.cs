using Godot;
using Hausplaner.App.Editor2D;
using Hausplaner.App.Ui;
using Hausplaner.Core.Model;

namespace Hausplaner.App;

/// <summary>Main window: tool bar left, floor plan centre, properties right, status bar below.</summary>
public partial class Main : Control
{
    private EditorContext _context = null!;
    private FloorPlanView _view = null!;
    private Toolbar _toolbar = null!;
    private Label _status = null!;
    private readonly Dictionary<ToolKind, ITool> _tools = new();
    private ToolKind _activeTool;

    public override void _Ready()
    {
        SetAnchorsPreset(LayoutPreset.FullRect);
        _context = new EditorContext(Project.CreateNew());

        var root = new VBoxContainer();
        root.SetAnchorsPreset(LayoutPreset.FullRect);
        root.AddThemeConstantOverride("separation", 0);
        AddChild(root);

        var columns = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        columns.AddThemeConstantOverride("separation", 0);
        root.AddChild(columns);

        _toolbar = new Toolbar();
        columns.AddChild(_toolbar);

        _view = new FloorPlanView { Context = _context, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        columns.AddChild(_view);

        var panel = new PropertiesPanel();
        panel.Init(_context);
        columns.AddChild(panel);

        var statusBar = new PanelContainer();
        _status = new Label();
        statusBar.AddChild(_status);
        root.AddChild(statusBar);

        _tools[ToolKind.Select] = new SelectTool(_view, _context);
        _tools[ToolKind.Wall] = new WallTool(_view, _context);

        _toolbar.ToolRequested += SetTool;
        _toolbar.UndoRequested += () => _context.Stack.Undo();
        _toolbar.RedoRequested += () => _context.Stack.Redo();
        _context.ModelChanged += OnModelChanged;
        _context.SelectionChanged += _view.QueueRedraw;
        _view.CursorMoved += UpdateStatus;

        SetTool(ToolKind.Wall);
        OnModelChanged();
        _view.GrabFocus();
    }

    private void SetTool(ToolKind tool)
    {
        if (_tools.TryGetValue(_activeTool, out var old)) old.Deactivate();
        _activeTool = tool;
        _view.Tool = _tools[tool];
        _toolbar.SetActiveTool(tool);
        _view.QueueRedraw();
        UpdateStatus();
    }

    private void OnModelChanged()
    {
        _toolbar.SetUndoState(_context.Stack.UndoDescription, _context.Stack.RedoDescription);
        _view.QueueRedraw();
        UpdateStatus();
    }

    private void UpdateStatus()
    {
        var cursor = _view.CursorWorld is { } c ? $"X {Format.Metres(c.X)}   Y {Format.Metres(c.Y)}   ·   " : "";
        _status.Text = $"  {cursor}{_tools[_activeTool].Hint}";
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is not InputEventKey { Pressed: true } key) return;
        var handled = true;
        switch (key.Keycode)
        {
            case Key.Z when key.CtrlPressed && key.ShiftPressed:
            case Key.Y when key.CtrlPressed:
                _context.Stack.Redo();
                break;
            case Key.Z when key.CtrlPressed:
                _context.Stack.Undo();
                break;
            case Key.V when !key.CtrlPressed && !key.Echo:
                SetTool(ToolKind.Select);
                break;
            case Key.W when !key.CtrlPressed && !key.Echo:
                SetTool(ToolKind.Wall);
                break;
            case Key.Escape when !key.Echo:
                if (!_tools[_activeTool].Cancel()) SetTool(ToolKind.Select);
                _view.QueueRedraw();
                UpdateStatus();
                break;
            case Key.Delete or Key.Backspace when _activeTool == ToolKind.Select && !key.Echo:
                _context.DeleteSelection();
                break;
            default:
                handled = false;
                break;
        }
        if (handled) GetViewport().SetInputAsHandled();
    }
}
