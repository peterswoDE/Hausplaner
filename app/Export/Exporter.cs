using Godot;
using Hausplaner.App.Editor2D;
using Hausplaner.App.View3D;
using Hausplaner.Core.Export;
using Hausplaner.Core.Geometry;

namespace Hausplaner.App.Export;

public enum ExportKind { PlanPng, PlanPdf, Gltf, Screenshot, AiPackage }

/// <summary>
/// Export menu actions (docs/06-rendering.md): floor plan as PNG/PDF at a fixed scale, 3D as glTF,
/// high-resolution screenshot, and picture + depth map + camera for AI renderings.
/// </summary>
public partial class Exporter : Node
{
    public const int PlanDpi = 300;
    public const int ScreenshotWidth = 3840;
    public const int AiWidth = 1920;

    private EditorContext _context = null!;
    private HouseView3D _view3D = null!;
    private FileDialog _dialog = null!;
    private AcceptDialog _result = null!;
    private Action<string>? _onFile;
    private string _lastDirectory = System.Environment.GetFolderPath(System.Environment.SpecialFolder.MyDocuments);
    private string? _lastResult;
    private bool _busy;

    public void Init(EditorContext context, HouseView3D view3D)
    {
        _context = context;
        _view3D = view3D;
    }

    public override void _Ready()
    {
        _dialog = new FileDialog
        {
            FileMode = FileDialog.FileModeEnum.SaveFile,
            Access = FileDialog.AccessEnum.Filesystem,
            UseNativeDialog = true,
        };
        _dialog.FileSelected += path =>
        {
            _lastDirectory = Path.GetDirectoryName(path) ?? _lastDirectory;
            _onFile?.Invoke(path);
        };
        AddChild(_dialog);

        _result = new AcceptDialog { Title = "Export" };
        _result.AddButton("Im Ordner zeigen", right: true, action: "show");
        _result.CustomAction += action =>
        {
            if (action == "show" && _lastResult is not null) OS.ShellShowInFileManager(_lastResult);
            _result.Hide();
        };
        AddChild(_result);
    }

    private string BaseName => _context.FilePath is { } p ? Path.GetFileNameWithoutExtension(p) : "Unbenannt";

    public void Start(ExportKind kind)
    {
        if (_busy) return;
        switch (kind)
        {
            case ExportKind.PlanPng:
                Ask("Grundriss als PNG exportieren", $"{BaseName} – {_context.Level.Name}.png", "*.png ; PNG-Bild", path => Run(() => ExportPlan(path, pdf: false)));
                break;
            case ExportKind.PlanPdf:
                Ask("Grundriss als PDF exportieren", $"{BaseName} – {_context.Level.Name}.pdf", "*.pdf ; PDF-Dokument", path => Run(() => ExportPlan(path, pdf: true)));
                break;
            case ExportKind.Gltf:
                Ask("3D-Modell exportieren (glTF)", $"{BaseName}.glb", "*.glb ; glTF-Binärdatei", path => Run(() => ExportGltf(path)));
                break;
            case ExportKind.Screenshot:
                Ask("3D-Ansicht als Bild speichern", $"{BaseName} – Ansicht.png", "*.png ; PNG-Bild", path => Run(() => ExportScreenshot(path)));
                break;
            case ExportKind.AiPackage:
                Ask("Bild, Tiefenbild und Kamera für KI-Renderings", $"{BaseName} – KI.png", "*.png ; PNG-Bild", path => Run(() => ExportAiPackage(path)));
                break;
        }
    }

    private void Ask(string title, string file, string filter, Action<string> onFile)
    {
        _dialog.Title = title;
        _dialog.Filters = [filter];
        _dialog.CurrentDir = _lastDirectory;
        _dialog.CurrentFile = file;
        var extension = filter[1..filter.IndexOf(' ')]; // "*.png ; …" → ".png"
        _onFile = path => onFile(path.EndsWith(extension, StringComparison.OrdinalIgnoreCase) ? path : path + extension);
        _dialog.PopupCentered(new Vector2I(900, 600));
    }

    private async void Run(Func<Task<string>> export)
    {
        _busy = true;
        try
        {
            var message = await export();
            Show(message, ok: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            Show($"Export fehlgeschlagen:\n{e.Message}", ok: false);
        }
        finally
        {
            _busy = false;
        }
    }

    private void Show(string message, bool ok)
    {
        _result.DialogText = message;
        _result.GetOkButton().Text = "OK";
        foreach (var child in _result.GetChildren().OfType<Button>().Where(b => b.Text == "Im Ordner zeigen")) child.Visible = ok;
        _result.PopupCentered();
    }

    // ---- Floor plan ----

    /// <summary>Exports the active level; also used by the smoke test.</summary>
    public async Task<string> ExportPlan(string path, bool pdf)
    {
        var (image, page) = await RenderPlan();
        if (pdf)
        {
            image.Convert(Image.Format.Rgb8);
            PdfWriter.WriteImagePage(path, page.WidthPt, page.HeightPt, image.GetWidth(), image.GetHeight(), image.GetData(), PlanTitle);
        }
        else
        {
            image.Convert(Image.Format.Rgb8);
            var error = image.SavePng(path);
            if (error != Error.Ok) throw new IOException($"PNG konnte nicht geschrieben werden ({error}).");
        }
        _lastResult = path;
        return $"Grundriss „{_context.Level.Name}“ im Maßstab 1:{page.ScaleDenominator} auf A4 {(page.Landscape ? "quer" : "hoch")} gespeichert:\n{path}";
    }

    private string PlanTitle => $"{BaseName} – {_context.Level.Name}";

    private async Task<(Image, PlanPage)> RenderPlan()
    {
        var points = _context.Outlines.Walls.Values.Concat(_context.Outlines.Hubs.Values).SelectMany(p => p)
            .Concat(_context.Stairs.SelectMany(s => s.Footprint).SelectMany(p => p))
            .Concat(_context.FloorHoles.SelectMany(p => p))
            .Concat(_context.Roofs.SelectMany(r => r.Outline))
            // Room for the roof label above the roof edge.
            .Concat(_context.Roofs.Select(r => r.Outline[2] + new PointD(0, 600)))
            .ToList();
        if (_context.ShowDimensions && points.Count > 0)
            foreach (var chain in _context.Dimensions)
            {
                // The ticks stick out a little, and the outermost chain needs no more room than that.
                points.Add(chain.At(chain.Ticks[0]) + chain.Outward * 150);
                points.Add(chain.At(chain.Ticks[^1]) + chain.Outward * 150);
            }
        if (points.Count == 0) throw new InvalidOperationException("Auf diesem Geschoss gibt es noch keine Wände.");
        const double pad = 100;
        var page = PlanPage.Fit(
            new PointD(points.Min(p => p.X) - pad, points.Min(p => p.Y) - pad),
            new PointD(points.Max(p => p.X) + pad, points.Max(p => p.Y) + pad), PlanDpi);

        var size = new Vector2I(page.PixelWidth, page.PixelHeight);
        var viewport = new SubViewport
        {
            Size = size,
            Disable3D = true,
            Msaa2D = Viewport.Msaa.Msaa4X,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
        };
        var px = PlanDpi / 96f;
        var view = new FloorPlanView { Context = _context, PrintMode = true, Px = px, Size = size };
        viewport.AddChild(view);
        viewport.AddChild(new PlanSheet { Page = page, Title = PlanTitle, Px = px, Size = size });
        AddChild(viewport);
        var origin = page.ToPixel(new PointD(0, 0));
        view.SetView(page.PixelsPerModelMm, new Vector2((float)origin.X, (float)origin.Y));
        try
        {
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            return (viewport.GetTexture().GetImage(), page);
        }
        finally
        {
            viewport.QueueFree();
        }
    }

    // ---- 3D ----

    public Task<string> ExportGltf(string path)
    {
        var error = _view3D.ExportGltf(path);
        if (error != Error.Ok) throw new IOException($"glTF konnte nicht geschrieben werden ({error}).");
        _lastResult = path;
        return Task.FromResult($"3D-Modell gespeichert (1 Einheit = 1 m, alle Geschosse):\n{path}");
    }

    public async Task<string> ExportScreenshot(string path)
    {
        var size = _view3D.ExportSize(ScreenshotWidth);
        var image = await _view3D.RenderImage(size);
        Save(image, path);
        _lastResult = path;
        return $"Ansicht mit {size.X} × {size.Y} Pixeln gespeichert:\n{path}";
    }

    /// <summary>Writes "name.png", "name_tiefe.png" (16 bit, near = white) and "name_kamera.json".</summary>
    public async Task<string> ExportAiPackage(string path)
    {
        var size = _view3D.ExportSize(AiWidth);
        var image = await _view3D.RenderImage(size);
        Save(image, path);
        var distances = await _view3D.RenderDistances(size);
        var depth = DepthMap.Encode(distances, size.X, size.Y, background: _view3D.FarPlane * 0.99, farLimit: _view3D.HouseFarDistance());
        var stem = Path.Combine(Path.GetDirectoryName(path) ?? "", Path.GetFileNameWithoutExtension(path));
        PngWriter.WriteGray16(stem + "_tiefe.png", size.X, size.Y, depth.Pixels);
        File.WriteAllText(stem + "_kamera.json", _view3D.CameraInfo(size, depth).ToJson());
        _lastResult = path;
        return $"Gespeichert ({size.X} × {size.Y}):\n{Path.GetFileName(path)}\n{Path.GetFileName(stem)}_tiefe.png (Tiefe {depth.Near:0.0}–{depth.Far:0.0} m)\n{Path.GetFileName(stem)}_kamera.json";
    }

    private static void Save(Image image, string path)
    {
        image.Convert(Image.Format.Rgb8);
        var error = image.SavePng(path);
        if (error != Error.Ok) throw new IOException($"PNG konnte nicht geschrieben werden ({error}).");
    }
}
