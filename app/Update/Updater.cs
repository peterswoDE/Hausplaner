using System.Net.Http;
using Godot;
using Hausplaner.App.Persistence;
using Hausplaner.Core.Updates;

namespace Hausplaner.App.Update;

/// <summary>
/// Auto-update (docs/07-release.md): at most once a day after the start, and on „Nach Updates suchen“, the manifest
/// <c>latest.json</c> is loaded from the configured address. If it names a newer version, a dialog offers to install it:
/// the installer is downloaded to %TEMP%, checked against the manifest's SHA-256, then run silently (after the usual
/// „Änderungen speichern?“), and the app closes; the installer restarts it.
/// </summary>
public partial class Updater : Node
{
    /// <summary>Project setting with the manifest address; empty = no update server (checks are skipped).</summary>
    public const string ManifestSetting = "hausplaner/update/manifest_url";

    private static readonly System.Net.Http.HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(30) };

    private AppSettings _settings = null!;
    private ProjectFiles _files = null!;
    private ConfirmationDialog _offer = null!;
    private AcceptDialog _message = null!;
    private UpdateManifest? _available;
    private bool _busy;

    /// <summary>Short status for the status bar (download progress, errors); null = nothing to say.</summary>
    public event Action<string>? StatusChanged;

    public static Version InstalledVersion =>
        UpdateManifest.ParseVersion(ProjectSettings.GetSetting("application/config/version", "0.0.0").AsString()) ?? new Version(0, 0, 0, 0);

    private string ManifestUrl => _settings.UpdateUrl is { Length: > 0 } custom
        ? custom
        : ProjectSettings.GetSetting(ManifestSetting, "").AsString();

    public void Init(AppSettings settings, ProjectFiles files)
    {
        _settings = settings;
        _files = files;
    }

    public override void _Ready()
    {
        _offer = new ConfirmationDialog { Title = "Update verfügbar", OkButtonText = "Installieren", CancelButtonText = "Später" };
        _offer.AddButton("Diese Version überspringen", right: false, action: "skip");
        _offer.Confirmed += Install;
        _offer.CustomAction += action =>
        {
            if (action != "skip" || _available is null) return;
            _settings.SkippedVersion = _available.Version.ToString();
            _settings.Save();
            _offer.Hide();
        };
        AddChild(_offer);
        _message = new AcceptDialog { Title = "Updates" };
        AddChild(_message);

        var last = _settings.LastUpdateCheck;
        if (_settings.CheckForUpdates && (last is null || DateTime.UtcNow - last.Value > TimeSpan.FromDays(1)))
            _ = Check(manual: false);
    }

    /// <summary>„Nach Updates suchen“: like the automatic check, but reports „aktuell“ and errors.</summary>
    public void CheckNow() => _ = Check(manual: true);

    private async Task Check(bool manual)
    {
        if (_busy) return;
        var url = ManifestUrl;
        if (url.Length == 0)
        {
            if (manual) Show("Für diese Version ist kein Update-Server eingerichtet.");
            return;
        }
        _busy = true;
        try
        {
            var manifest = UpdateManifest.Parse(await Http.GetStringAsync(url));
            _settings.LastUpdateCheck = DateTime.UtcNow;
            _settings.Save();
            if (manifest is null)
            {
                if (manual) Show("Die Update-Information ist ungültig.");
                return;
            }
            if (!manifest.IsNewerThan(InstalledVersion)
                || (!manual && _settings.SkippedVersion == manifest.Version.ToString()))
            {
                if (manual) Show($"Hausplaner {Format(InstalledVersion)} ist aktuell.");
                return;
            }
            _available = manifest;
            _offer.DialogText = $"Hausplaner {Format(manifest.Version)} ist verfügbar (installiert: {Format(InstalledVersion)})."
                + (manifest.Notes.Length > 0 ? $"\n\n{manifest.Notes}" : "")
                + "\n\nJetzt herunterladen und installieren? Der Hausplaner wird dafür geschlossen und danach neu gestartet.";
            _offer.PopupCentered();
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or IOException)
        {
            if (manual) Show($"Keine Verbindung zum Update-Server:\n{e.Message}");
        }
        finally
        {
            _busy = false;
        }
    }

    private async void Install()
    {
        if (_available is not { } manifest || _busy) return;
        _busy = true;
        try
        {
            StatusChanged?.Invoke($"Update {Format(manifest.Version)} wird heruntergeladen …");
            var bytes = await Http.GetByteArrayAsync(manifest.InstallerUrl);
            if (!manifest.Matches(bytes))
            {
                StatusChanged?.Invoke("");
                Show("Das heruntergeladene Update ist beschädigt oder stimmt nicht mit der Prüfsumme überein. Es wurde nicht installiert.");
                return;
            }
            var dir = Path.Combine(Path.GetTempPath(), "Hausplaner-Update");
            Directory.CreateDirectory(dir);
            var path = Path.Combine(dir, $"Hausplaner-Setup-{Format(manifest.Version)}.exe");
            await File.WriteAllBytesAsync(path, bytes);
            StatusChanged?.Invoke("");
            _files.ConfirmDiscard(() =>
            {
                // Silent install; the installer restarts the app when it is done (Inno Setup [Run] entry).
                var pid = OS.CreateProcess(path, ["/SILENT", "/SUPPRESSMSGBOXES", "/NORESTART"]);
                if (pid < 0)
                {
                    Show($"Das Update konnte nicht gestartet werden:\n{path}");
                    return;
                }
                GetTree().Quit();
            });
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or IOException or UnauthorizedAccessException)
        {
            StatusChanged?.Invoke("");
            Show($"Das Update konnte nicht heruntergeladen werden:\n{e.Message}");
        }
        finally
        {
            _busy = false;
        }
    }

    private void Show(string text)
    {
        _message.DialogText = text;
        _message.PopupCentered();
    }

    private static string Format(Version v) => v.Revision > 0 ? v.ToString(4) : v.ToString(3);
}
