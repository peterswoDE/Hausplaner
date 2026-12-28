using Godot;
using Hausplaner.App.Export;

namespace Hausplaner.App.Ui;

public enum ToolKind { Select, Wall, Room, Zone, Door, Window, Stair, Roof, Furniture, Pipe, Measure, Align }

/// <summary>Left tool bar: file actions, tools, undo/redo.</summary>
public partial class Toolbar : PanelContainer
{
    private readonly Dictionary<ToolKind, Button> _toolButtons = new();
    private Button _undo = null!;
    private Button _redo = null!;
    private Button _view3D = null!;

    public event Action<ToolKind>? ToolRequested;
    public event Action? UndoRequested;
    public event Action? RedoRequested;
    public event Action? NewRequested;
    public event Action? OpenRequested;
    public event Action? SaveRequested;
    public event Action? UpdateCheckRequested;
    public event Action? HelpRequested;
    public event Action<string>? RecentRequested;

    /// <summary>Recently used files, newest first (asked each time the menu opens).</summary>
    public Func<IReadOnlyList<string>> RecentFiles { get; set; } = () => [];
    public event Action? ViewToggleRequested;
    public event Action<ExportKind>? ExportRequested;

    public override void _Ready()
    {
        CustomMinimumSize = new Vector2(150, 0);
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 6);
        AddChild(box);

        box.AddChild(new Label { Text = "Datei" });
        box.AddChild(Action("Neu", "Strg+N", () => NewRequested?.Invoke()));
        box.AddChild(Action("Öffnen …", "Strg+O", () => OpenRequested?.Invoke()));
        box.AddChild(RecentMenu());
        box.AddChild(Action("Speichern", "Strg+S (Strg+Umschalt+S: unter neuem Namen)", () => SaveRequested?.Invoke()));
        box.AddChild(ExportMenu());
        box.AddChild(Action("Tastenkürzel (F1)", "Übersicht aller Tasten und Mausbefehle", () => HelpRequested?.Invoke()));
        box.AddChild(Action("Updates …", $"Nach einer neuen Version suchen (installiert: {Update.Updater.InstalledVersion.ToString(3)})", () => UpdateCheckRequested?.Invoke()));

        box.AddChild(new HSeparator());
        box.AddChild(new Label { Text = "Werkzeuge" });
        var group = new ButtonGroup();
        AddTool(box, group, ToolKind.Select, "Auswählen (V)");
        AddTool(box, group, ToolKind.Wall, "Wand (W)");
        AddTool(box, group, ToolKind.Room, "Raum (R)");
        AddTool(box, group, ToolKind.Zone, "Podest (P)");
        AddTool(box, group, ToolKind.Door, "Tür (D)");
        AddTool(box, group, ToolKind.Window, "Fenster (F)");
        AddTool(box, group, ToolKind.Stair, "Treppe (T)");
        AddTool(box, group, ToolKind.Roof, "Dach (A)");
        AddTool(box, group, ToolKind.Furniture, "Möbel (M)");
        AddTool(box, group, ToolKind.Pipe, "Leitung (I)");
        AddTool(box, group, ToolKind.Measure, "Messen (L)");
        AddTool(box, group, ToolKind.Align, "Fluchten (K)");

        box.AddChild(new HSeparator());
        _view3D = Action("3D-Ansicht (Tab)", "Zwischen Grundriss und 3D umschalten", () => ViewToggleRequested?.Invoke());
        _view3D.ToggleMode = true;
        box.AddChild(_view3D);

        box.AddChild(new HSeparator());
        _undo = Action("Rückgängig", "Strg+Z", () => UndoRequested?.Invoke());
        box.AddChild(_undo);
        _redo = Action("Wiederholen", "Strg+Y", () => RedoRequested?.Invoke());
        box.AddChild(_redo);
    }

    private MenuButton RecentMenu()
    {
        var menu = new MenuButton
        {
            Text = "Zuletzt geöffnet", TooltipText = "Eines der zuletzt geöffneten oder gespeicherten Projekte öffnen",
            FocusMode = FocusModeEnum.None, Alignment = HorizontalAlignment.Left, Flat = false,
        };
        var popup = menu.GetPopup();
        var paths = new List<string>();
        popup.AboutToPopup += () =>
        {
            popup.Clear();
            paths = [.. RecentFiles()];
            if (paths.Count == 0)
            {
                popup.AddItem("(noch keine)");
                popup.SetItemDisabled(0, true);
            }
            for (var i = 0; i < paths.Count; i++)
            {
                popup.AddItem($"{Path.GetFileNameWithoutExtension(paths[i])}   –   {Path.GetDirectoryName(paths[i])}", i);
                popup.SetItemTooltip(i, paths[i]);
            }
        };
        popup.IdPressed += id =>
        {
            if (id >= 0 && id < paths.Count) RecentRequested?.Invoke(paths[(int)id]);
        };
        return menu;
    }

    private MenuButton ExportMenu()
    {
        var menu = new MenuButton
        {
            Text = "Exportieren …",
            TooltipText = "Grundriss, 3D-Modell oder Bilder exportieren",
            FocusMode = FocusModeEnum.None,
            Alignment = HorizontalAlignment.Left,
            Flat = false,
        };
        var popup = menu.GetPopup();
        popup.AddItem("Grundriss als PDF …", (int)ExportKind.PlanPdf);
        popup.AddItem("Grundriss als PNG …", (int)ExportKind.PlanPng);
        popup.AddSeparator();
        popup.AddItem("3D-Modell für Blender (.glb) …", (int)ExportKind.Gltf);
        popup.AddItem("3D-Ansicht als Bild (4K) …", (int)ExportKind.Screenshot);
        popup.AddItem("Bild + Tiefenbild für KI-Renderings …", (int)ExportKind.AiPackage);
        popup.IdPressed += id => ExportRequested?.Invoke((ExportKind)id);
        return menu;
    }

    public void SetActiveTool(ToolKind tool)
    {
        // SetPressedNoSignal bypasses the ButtonGroup, so release the other buttons explicitly.
        foreach (var (kind, button) in _toolButtons) button.SetPressedNoSignal(kind == tool);
    }

    public void SetViewMode(bool is3D)
    {
        _view3D.SetPressedNoSignal(is3D);
        foreach (var b in _toolButtons.Values) b.Disabled = is3D;
    }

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

    private static Button Action(string text, string tooltip, Action onPressed)
    {
        var b = MakeButton(text, tooltip);
        b.Pressed += onPressed;
        return b;
    }

    private static Button MakeButton(string text, string? tooltip) => new()
    {
        Text = text,
        TooltipText = tooltip ?? "",
        FocusMode = FocusModeEnum.None, // keyboard (Space, shortcuts) stays with the floor plan
        Alignment = HorizontalAlignment.Left,
    };
}
