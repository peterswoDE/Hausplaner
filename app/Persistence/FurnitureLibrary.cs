using Godot;
using Hausplaner.Core.Model;

namespace Hausplaner.App.Persistence;

/// <summary>
/// Imported furniture models (.glb) in %APPDATA%/Hausplaner/moebel/, shared by all projects. Projects store only the
/// file name (<c>glb:Datei.glb</c>); a missing file shows as a placeholder box. Models are loaded once and copied
/// for every placement. Convention (glTF): Y up, front towards +Z.
/// </summary>
public sealed class FurnitureLibrary
{
    private readonly Dictionary<string, (Node3D Scene, Aabb Box)?> _cache = new(StringComparer.OrdinalIgnoreCase);

    public static string Directory =>
        Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.ApplicationData), "Hausplaner", "moebel");

    public event Action? Changed;

    /// <summary>File names of the imported models, sorted.</summary>
    public IReadOnlyList<string> Models =>
        System.IO.Directory.Exists(Directory)
            ? System.IO.Directory.GetFiles(Directory, "*.glb").Select(Path.GetFileName).OfType<string>().Order(StringComparer.CurrentCultureIgnoreCase).ToList()
            : [];

    /// <summary>Copies a .glb into the library (a free name if it exists) and returns its file name.</summary>
    public string Import(string sourcePath)
    {
        System.IO.Directory.CreateDirectory(Directory);
        var stem = Path.GetFileNameWithoutExtension(sourcePath);
        var name = stem + ".glb";
        for (var i = 2; File.Exists(Path.Combine(Directory, name)); i++) name = $"{stem} {i}.glb";
        var target = Path.Combine(Directory, name);
        File.Copy(sourcePath, target);
        _cache.Remove(name);
        if (Load(name) is null)
        {
            File.Delete(target);
            _cache.Remove(name);
            throw new IOException("Die Datei enthält kein lesbares 3D-Modell.");
        }
        Changed?.Invoke();
        return name;
    }

    /// <summary>Natural size of a model in mm (width X, depth Z, height Y), or null if it cannot be loaded.</summary>
    public (int Width, int Depth, int Height)? Size(string file)
    {
        if (Load(file) is not { } model) return null;
        static int Mm(float m) => Math.Clamp((int)Math.Round(m * 1000), Furniture.MinSize, Furniture.MaxSize);
        return (Mm(model.Box.Size.X), Mm(model.Box.Size.Z), Mm(model.Box.Size.Y));
    }

    /// <summary>
    /// The model scaled to the furniture's size, standing on its origin (bottom centre); null if the file is missing
    /// or unreadable.
    /// </summary>
    public Node3D? Instantiate(Furniture f)
    {
        if (f.ModelFile is not { } file || Load(file) is not { } model) return null;
        var box = model.Box;
        var size = new Vector3(Math.Max(box.Size.X, 1e-4f), Math.Max(box.Size.Y, 1e-4f), Math.Max(box.Size.Z, 1e-4f));
        var scale = new Vector3(f.Width / 1000f / size.X, f.Height / 1000f / size.Y, f.Depth / 1000f / size.Z);
        var bottomCentre = new Vector3(box.Position.X + box.Size.X / 2, box.Position.Y, box.Position.Z + box.Size.Z / 2);
        var fit = new Node3D { Transform = new Transform3D(Basis.FromScale(scale), -bottomCentre * scale) };
        fit.AddChild((Node3D)model.Scene.Duplicate());
        return fit;
    }

    /// <summary>Frees the cached model templates (they are never part of the scene tree).</summary>
    public void Release()
    {
        foreach (var model in _cache.Values)
            if (model is { } m && GodotObject.IsInstanceValid(m.Scene)) m.Scene.Free();
        _cache.Clear();
    }

    private (Node3D Scene, Aabb Box)? Load(string file)
    {
        if (_cache.TryGetValue(file, out var cached)) return cached;
        (Node3D, Aabb)? result = null;
        var path = Path.Combine(Directory, file);
        if (File.Exists(path))
        {
            var document = new GltfDocument();
            var state = new GltfState();
            if (document.AppendFromFile(path, state) == Error.Ok && document.GenerateScene(state) is Node3D scene
                && Bounds(scene, Transform3D.Identity) is { } box)
                result = (scene, box);
        }
        _cache[file] = result;
        return result;
    }

    private static Aabb? Bounds(Node node, Transform3D parent)
    {
        var xform = node is Node3D n3 ? parent * n3.Transform : parent;
        Aabb? box = node is VisualInstance3D visual ? xform * visual.GetAabb() : null;
        foreach (var child in node.GetChildren())
            if (Bounds(child, xform) is { } inner)
                box = box is { } b ? b.Merge(inner) : inner;
        return box;
    }
}
