using Godot;
using Hausplaner.App.Editor2D;
using Hausplaner.Core.Model;
using Hausplaner.Core.Serialization;

namespace Hausplaner.App.Persistence;

/// <summary>
/// New/open/save with native file dialogs, confirmation before discarding changes,
/// and autosave every 2 minutes to %APPDATA%/Hausplaner/autosave/ (docs/04-bedienkonzept.md).
/// </summary>
public partial class ProjectFiles : Node
{
    private const double AutosaveSeconds = 120;
    private const string Filter = "*.hausplan ; Hausplaner-Projekt";

    private EditorContext _context = null!;
    private AppSettings _settings = null!;
    private FileDialog _openDialog = null!;
    private FileDialog _saveDialog = null!;
    private ConfirmationDialog _confirm = null!;
    private AcceptDialog _error = null!;
    private Action? _afterConfirm;
    private bool _changedSinceAutosave;

    public static string AutosaveDirectory =>
        Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.ApplicationData), "Hausplaner", "autosave");

    public void Init(EditorContext context, AppSettings settings)
    {
        _context = context;
        _settings = settings;
        context.ModelChanged += () => _changedSinceAutosave = true;
    }

    public override void _Ready()
    {
        _openDialog = MakeDialog(FileDialog.FileModeEnum.OpenFile, "Projekt öffnen");
        _openDialog.FileSelected += Load;
        _saveDialog = MakeDialog(FileDialog.FileModeEnum.SaveFile, "Projekt speichern");
        _saveDialog.FileSelected += path => Save(EnsureExtension(path));

        _confirm = new ConfirmationDialog
        {
            Title = "Ungespeicherte Änderungen",
            DialogText = "Es gibt ungespeicherte Änderungen. Trotzdem fortfahren und sie verwerfen?",
        };
        _confirm.GetOkButton().Text = "Verwerfen";
        _confirm.GetCancelButton().Text = "Abbrechen";
        _confirm.Confirmed += () => _afterConfirm?.Invoke();
        AddChild(_confirm);

        _error = new AcceptDialog { Title = "Hausplaner" };
        AddChild(_error);

        var timer = new Godot.Timer { WaitTime = AutosaveSeconds, Autostart = true };
        timer.Timeout += Autosave;
        AddChild(timer);

        GetTree().AutoAcceptQuit = false;
    }

    public override void _Notification(int what)
    {
        if (what == NotificationWMCloseRequest) ConfirmDiscard(() => GetTree().Quit());
    }

    public void New() => ConfirmDiscard(() => _context.LoadProject(Project.CreateNew(), null));

    public void Open() => ConfirmDiscard(() => _openDialog.PopupCentered(new Vector2I(900, 600)));

    public void Save()
    {
        if (_context.FilePath is { } path) Save(path);
        else SaveAs();
    }

    public void SaveAs()
    {
        _saveDialog.CurrentFile = _context.FilePath is { } p ? Path.GetFileName(p) : "Mein Haus.hausplan";
        _saveDialog.PopupCentered(new Vector2I(900, 600));
    }

    /// <summary>Opens a recently used file (after asking about unsaved changes); a missing one leaves the list.</summary>
    public void OpenRecent(string path)
    {
        if (!File.Exists(path))
        {
            _settings.RemoveRecent(path);
            ShowError($"„{Path.GetFileName(path)}“ gibt es nicht mehr:\n{path}");
            return;
        }
        ConfirmDiscard(() => Load(path));
    }

    /// <summary>Opens a file without asking (used for a path given on the command line).</summary>
    public void Load(string path)
    {
        try
        {
            _context.LoadProject(ProjectSerializer.LoadFromFile(path), path);
            _changedSinceAutosave = false;
            _settings.AddRecent(path);
        }
        catch (Exception e) when (e is ProjectFormatException or IOException or UnauthorizedAccessException)
        {
            ShowError($"„{Path.GetFileName(path)}“ konnte nicht geöffnet werden:\n{e.Message}");
        }
    }

    private void Save(string path)
    {
        try
        {
            ProjectSerializer.SaveToFile(_context.Project, path);
            _context.MarkSaved(path);
            _settings.AddRecent(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            ShowError($"Speichern nach „{path}“ ist fehlgeschlagen:\n{e.Message}");
        }
    }

    private void Autosave()
    {
        if (!_changedSinceAutosave) return;
        try
        {
            Directory.CreateDirectory(AutosaveDirectory);
            var name = _context.FilePath is { } p ? Path.GetFileNameWithoutExtension(p) : "Unbenannt";
            ProjectSerializer.SaveToFile(_context.Project, Path.Combine(AutosaveDirectory, name + ProjectSerializer.FileExtension));
            _changedSinceAutosave = false;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            GD.PushWarning($"Autosave fehlgeschlagen: {e.Message}");
        }
    }

    /// <summary>Runs the action, after asking to save or discard unsaved changes if there are any.</summary>
    public void ConfirmDiscard(Action action)
    {
        if (!_context.IsDirty)
        {
            action();
            return;
        }
        _afterConfirm = action;
        _confirm.PopupCentered();
    }

    private void ShowError(string message)
    {
        _error.DialogText = message;
        _error.PopupCentered();
    }

    private FileDialog MakeDialog(FileDialog.FileModeEnum mode, string title)
    {
        var dialog = new FileDialog
        {
            FileMode = mode,
            Access = FileDialog.AccessEnum.Filesystem,
            Title = title,
            Filters = [Filter],
            UseNativeDialog = true,
            CurrentDir = System.Environment.GetFolderPath(System.Environment.SpecialFolder.MyDocuments),
        };
        AddChild(dialog);
        return dialog;
    }

    private static string EnsureExtension(string path) =>
        path.EndsWith(ProjectSerializer.FileExtension, StringComparison.OrdinalIgnoreCase) ? path : path + ProjectSerializer.FileExtension;
}
