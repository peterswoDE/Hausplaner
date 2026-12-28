using Godot;
using Hausplaner.App.Editor2D;
using Hausplaner.App.Export;
using Hausplaner.App.Persistence;
using Hausplaner.App.Ui;
using Hausplaner.App.View3D;
using Hausplaner.Core.Model;
using Hausplaner.Core.Serialization;

namespace Hausplaner.App;

/// <summary>Main window: tool bar left, floor plan centre, properties right, status bar below.</summary>
public partial class Main : Control
{
    private EditorContext _context = null!;
    private FloorPlanView _view = null!;
    private HouseView3D _view3D = null!;
    private Toolbar _toolbar = null!;
    private LevelBar _levelBar = null!;
    private PropertiesPanel _panel = null!;
    private ProjectFiles _files = null!;
    private Exporter _exporter = null!;
    private Label _status = null!;
    private readonly Dictionary<ToolKind, ITool> _tools = new();
    private ToolKind _activeTool;
    private Action _showHelp = () => { };

    public override void _Ready()
    {
        SetAnchorsPreset(LayoutPreset.FullRect);
        _context = new EditorContext(Project.CreateNew());
        var library = new FurnitureLibrary();
        TreeExiting += library.Release;

        var root = new VBoxContainer();
        root.SetAnchorsPreset(LayoutPreset.FullRect);
        root.AddThemeConstantOverride("separation", 0);
        AddChild(root);

        var settings = AppSettings.Load();
        _context.ShowDimensions = settings.ShowDimensions;
        _levelBar = new LevelBar();
        _levelBar.Init(_context);
        root.AddChild(_levelBar);

        var columns = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        columns.AddThemeConstantOverride("separation", 0);
        root.AddChild(columns);

        _toolbar = new Toolbar();
        columns.AddChild(_toolbar);

        _view = new FloorPlanView { Context = _context, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        columns.AddChild(_view);

        _view3D = new HouseView3D { SizeFlagsHorizontal = SizeFlags.ExpandFill, Visible = false };
        _view3D.Init(_context, library);
        columns.AddChild(_view3D);

        var furnitureTool = new FurnitureTool(_view, _context, library);
        _panel = new PropertiesPanel();
        _panel.Init(_context, library, furnitureTool, settings);
        columns.AddChild(_panel);

        var statusBar = new PanelContainer();
        _status = new Label();
        statusBar.AddChild(_status);
        root.AddChild(statusBar);

        _files = new ProjectFiles();
        _files.Init(_context, settings);
        AddChild(_files);

        var updater = new Update.Updater { Name = "Updater" };
        updater.Init(settings, _files);
        updater.StatusChanged += text => _status.Text = text.Length > 0 ? $"  {text}" : _status.Text;
        AddChild(updater);
        _toolbar.UpdateCheckRequested += updater.CheckNow;
        _toolbar.RecentFiles = () => settings.RecentFiles;
        _toolbar.RecentRequested += _files.OpenRecent;
        var help = new HelpDialog();
        AddChild(help);
        _toolbar.HelpRequested += () => help.PopupCentered();
        _showHelp = () => help.PopupCentered();

        _exporter = new Exporter();
        _exporter.Init(_context, _view3D);
        AddChild(_exporter);

        var select = new SelectTool(_view, _context);
        select.RoomNameEditRequested += _panel.FocusRoomName;
        _tools[ToolKind.Select] = select;
        _tools[ToolKind.Wall] = new WallTool(_view, _context);
        _tools[ToolKind.Room] = new RoomTool(_view, _context);
        _tools[ToolKind.Zone] = new ZoneTool(_view, _context);
        _tools[ToolKind.Door] = new OpeningTool(_view, _context, OpeningKind.Door);
        _tools[ToolKind.Window] = new OpeningTool(_view, _context, OpeningKind.Window);
        _tools[ToolKind.Stair] = new StairTool(_view, _context);
        _tools[ToolKind.Roof] = new RoofTool(_view, _context);
        _tools[ToolKind.Furniture] = furnitureTool;
        _tools[ToolKind.Pipe] = new PipeTool(_view, _context);
        _tools[ToolKind.Measure] = new MeasureTool(_view, _context);
        _tools[ToolKind.Align] = new AlignTool(_view, _context);
        _view.DropHover = (at, type) =>
        {
            if (!type.StartsWith(Furniture.ImportedPrefix, StringComparison.Ordinal) && FurnitureCatalog.Find(type) is null) return false;
            if (_activeTool != ToolKind.Furniture) SetTool(ToolKind.Furniture);
            furnitureTool.DragOver(type, at);
            return true;
        };
        _view.Dropped = (at, _) => furnitureTool.Place(at);

        _toolbar.ToolRequested += SetTool;
        _toolbar.UndoRequested += () => _context.Stack.Undo();
        _toolbar.RedoRequested += () => _context.Stack.Redo();
        _toolbar.NewRequested += _files.New;
        _toolbar.OpenRequested += _files.Open;
        _toolbar.SaveRequested += _files.Save;
        _toolbar.ViewToggleRequested += ToggleView;
        _toolbar.ExportRequested += _exporter.Start;
        _context.ModelChanged += OnModelChanged;
        _context.SelectionChanged += _view.QueueRedraw;
        _context.SelectionChanged += UpdateStatus;
        _context.FileStateChanged += UpdateTitle;
        _context.ProjectReplaced += _view.FitToContent;
        _context.LevelChanged += () =>
        {
            _tools[_activeTool].Cancel();
            _view.QueueRedraw();
            UpdateStatus();
        };
        _levelBar.CutAwayToggled += on => _view3D.CutAway = on;
        _levelBar.WalkRequested += StartWalk;
        _levelBar.DimensionsToggled += on =>
        {
            _context.ShowDimensions = settings.ShowDimensions = on;
            settings.Save();
            _view.QueueRedraw();
        };
        _levelBar.DaylightChanged += _view3D.SetDaylight;
        _view3D.WalkingChanged += _ => UpdateStatus();
        _view.CursorMoved += UpdateStatus;

        SetTool(ToolKind.Wall);
        OnModelChanged();
        _view.GrabFocus();

        // A .hausplan path on the command line is opened directly.
        var file = OS.GetCmdlineUserArgs().Concat(OS.GetCmdlineArgs())
            .FirstOrDefault(a => a.EndsWith(ProjectSerializer.FileExtension, StringComparison.OrdinalIgnoreCase));
        if (file is not null) _files.Load(file);
    }

    private bool Is3D => _view3D.Visible;

    /// <summary>Bild↑ / Bild↓: the level above / below becomes active.</summary>
    private void SwitchLevel(int step)
    {
        var levels = _context.Project.Levels;
        var i = levels.ToList().FindIndex(l => l.Id == _context.LevelId) + step;
        if (i >= 0 && i < levels.Count) _context.SetLevel(levels[i].Id);
    }

    /// <summary>Tab: floor plan ↔ 3D. The 3D view rebuilds changed levels when it becomes visible.</summary>
    private void ToggleView()
    {
        var to3D = !Is3D;
        _tools[_activeTool].Deactivate();
        _view.Visible = !to3D;
        _view3D.Visible = to3D;
        (to3D ? (Control)_view3D : _view).GrabFocus();
        _toolbar.SetViewMode(to3D);
        _levelBar.SetViewMode(to3D);
        UpdateStatus();
    }

    /// <summary>„Begehen“: switches to 3D if needed and starts the first-person view.</summary>
    private void StartWalk()
    {
        if (!Is3D) ToggleView();
        _view3D.StartWalk();
    }

    private void SetTool(ToolKind tool)
    {
        if (Is3D) return;
        if (_tools.TryGetValue(_activeTool, out var old)) old.Deactivate();
        _activeTool = tool;
        _view.Tool = _tools[tool];
        _toolbar.SetActiveTool(tool);
        // A new tool starts without selection, so the panel shows its settings for new elements.
        if (tool != ToolKind.Select) _context.ClearSelection();
        _panel.ActiveTool = tool;
        _view.QueueRedraw();
        UpdateStatus();
    }

    private void OnModelChanged()
    {
        _toolbar.SetUndoState(_context.Stack.UndoDescription, _context.Stack.RedoDescription);
        _view.QueueRedraw();
        UpdateStatus();
        UpdateTitle();
    }

    private void UpdateTitle()
    {
        var name = _context.FilePath is { } p ? Path.GetFileName(p) : "Unbenannt";
        GetWindow().Title = $"{name}{(_context.IsDirty ? " *" : "")} – Hausplaner";
    }

    private void UpdateStatus()
    {
        if (Is3D && _view3D.Walking)
        {
            _status.Text = "  Begehen: Maus schaut · W/A/S/D oder Pfeiltasten gehen · Shift schneller · Esc oder G beendet";
            return;
        }
        if (Is3D)
        {
            _status.Text = "  3D: rechte Maustaste dreht · mittlere verschiebt · Mausrad zoomt · Pos1 zeigt alles · G begehen · Tab zurück zum Grundriss";
            return;
        }
        var cursor = _view.CursorWorld is { } c ? $"X {Format.Metres(c.X)}   Y {Format.Metres(c.Y)}   ·   " : "";
        _status.Text = $"  {cursor}{_tools[_activeTool].Hint}";
    }

    public override void _Input(InputEvent @event)
    {
        // Tab is caught before the GUI uses it for focus navigation, except while typing in a text field.
        if (@event is InputEventKey { Pressed: true, Echo: false, Keycode: Key.Tab } key && !key.CtrlPressed
            && GetViewport().GuiGetFocusOwner() is not LineEdit)
        {
            ToggleView();
            GetViewport().SetInputAsHandled();
        }
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is not InputEventKey { Pressed: true } key) return;
        if (!Is3D && _tools[_activeTool].HandleKey(key))
        {
            GetViewport().SetInputAsHandled();
            _view.QueueRedraw();
            UpdateStatus();
            return;
        }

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
            case Key.S when key.CtrlPressed && key.ShiftPressed:
                _files.SaveAs();
                break;
            case Key.C when key.CtrlPressed && !Is3D:
                if (_context.CopySelection()) _status.Text = $"  Kopiert: {_context.Clipboard!.Count} Elemente · Strg+V fügt am Mauszeiger ein";
                break;
            case Key.X when key.CtrlPressed && !Is3D:
                if (_context.CopySelection()) _context.DeleteSelection();
                break;
            case Key.V when key.CtrlPressed && !Is3D:
                if (_activeTool != ToolKind.Select) SetTool(ToolKind.Select);
                _context.Paste(_view.CursorWorld);
                break;
            case Key.D when key.CtrlPressed && !Is3D:
                _context.DuplicateSelection();
                break;
            case Key.A when key.CtrlPressed && !Is3D:
                if (_activeTool != ToolKind.Select) SetTool(ToolKind.Select);
                _context.SelectAll();
                break;
            case Key.S when key.CtrlPressed:
                _files.Save();
                break;
            case Key.O when key.CtrlPressed:
                _files.Open();
                break;
            case Key.N when key.CtrlPressed:
                _files.New();
                break;
            case Key.G when !key.CtrlPressed && !key.Echo:
                StartWalk();
                break;
            case Key.F1 when !key.Echo:
                _showHelp();
                break;
            case Key.Home:
                if (Is3D) _view3D.FrameAll();
                else _view.FitToContent();
                break;
            case Key.V when !key.CtrlPressed && !key.Echo:
                SetTool(ToolKind.Select);
                break;
            case Key.W when !key.CtrlPressed && !key.Echo:
                SetTool(ToolKind.Wall);
                break;
            case Key.R when !key.CtrlPressed && !key.Echo:
                SetTool(ToolKind.Room);
                break;
            case Key.P when !key.CtrlPressed && !key.Echo:
                SetTool(ToolKind.Zone);
                break;
            case Key.T when !key.CtrlPressed && !key.Echo:
                SetTool(ToolKind.Stair);
                break;
            case Key.A when !key.CtrlPressed && !key.Echo:
                SetTool(ToolKind.Roof);
                break;
            case Key.M when !key.CtrlPressed && !key.Echo:
                SetTool(ToolKind.Furniture);
                break;
            case Key.I when !key.CtrlPressed && !key.Echo && !Is3D:
                SetTool(ToolKind.Pipe);
                break;
            case Key.L when !key.CtrlPressed && !key.Echo && !Is3D:
                SetTool(ToolKind.Measure);
                break;
            case Key.K when !key.CtrlPressed && !key.Echo && !Is3D:
                SetTool(ToolKind.Align);
                break;
            case Key.Pageup or Key.Pagedown when !key.Echo:
                SwitchLevel(key.Keycode == Key.Pageup ? 1 : -1);
                break;
            case Key.D when !key.CtrlPressed && !key.Echo:
                SetTool(ToolKind.Door);
                break;
            case Key.F when !key.CtrlPressed && !key.Echo && !Is3D:
                SetTool(ToolKind.Window);
                break;
            case Key.Escape when !key.Echo:
                if (!_tools[_activeTool].Cancel()) SetTool(ToolKind.Select);
                _view.QueueRedraw();
                UpdateStatus();
                break;
            case Key.Delete or Key.Backspace when _activeTool is not (ToolKind.Wall or ToolKind.Room) && !key.Echo:
                _context.DeleteSelection();
                break;
            default:
                handled = false;
                break;
        }
        if (handled) GetViewport().SetInputAsHandled();
    }
}
