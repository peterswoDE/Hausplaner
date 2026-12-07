using Godot;
using Hausplaner.App.Persistence;
using Hausplaner.Core.Commands;
using Hausplaner.Core.Geometry;
using Hausplaner.Core.Model;

namespace Hausplaner.App.Editor2D;

/// <summary>
/// Furniture tool (M): the piece chosen in the library follows the mouse; near a wall it turns its back to the wall.
/// Click places it (more of the same with further clicks), Q turns by 90°, Alt places freely. Also the target of
/// drag &amp; drop from the library.
/// </summary>
public sealed class FurnitureTool(FloorPlanView view, EditorContext context, FurnitureLibrary library) : ITool
{
    private string? _type;
    private int _rotation;
    private Vector2? _cursor;

    /// <summary>The library entry to place (catalog key or <c>glb:Datei.glb</c>), or null.</summary>
    public string? Type
    {
        get => _type;
        set
        {
            _type = value;
            view.QueueRedraw();
        }
    }

    public string Hint => _type is null
        ? "Möbel: rechts ein Möbel auswählen oder in den Grundriss ziehen"
        : $"{Name(_type)}: Klick platziert · an Wänden dreht es sich mit dem Rücken zur Wand · Q dreht um 90° · Alt = frei · Esc beendet";

    public static string Name(string type) => type.StartsWith(Furniture.ImportedPrefix, StringComparison.Ordinal)
        ? Path.GetFileNameWithoutExtension(type[Furniture.ImportedPrefix.Length..])
        : FurnitureCatalog.Find(type)?.Name ?? type;

    /// <summary>Default size of a library entry (catalog or the model's natural size).</summary>
    public (int Width, int Depth, int Height) DefaultSize(string type)
    {
        if (FurnitureCatalog.Find(type) is { } t) return (t.Width, t.Depth, t.Height);
        if (type.StartsWith(Furniture.ImportedPrefix, StringComparison.Ordinal) && library.Size(type[Furniture.ImportedPrefix.Length..]) is { } size)
            return size;
        return (1000, 1000, 1000);
    }

    public bool HandleInput(InputEvent @event)
    {
        switch (@event)
        {
            case InputEventMouseMotion motion:
                _cursor = motion.Position;
                return true;
            case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } press when _type is not null:
                _cursor = press.Position;
                Place(press.Position);
                return true;
            case InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true }:
                return Cancel();
            default:
                return false;
        }
    }

    public bool HandleKey(InputEventKey key)
    {
        if (key.Keycode != Key.Q || key.CtrlPressed || _type is null) return false;
        _rotation = Furniture.NormalizeRotation(_rotation + (key.ShiftPressed ? -90 : 90));
        return true;
    }

    /// <summary>Drag &amp; drop from the library: shows the piece under the mouse.</summary>
    public void DragOver(string type, Vector2 screen)
    {
        _type = type;
        _cursor = screen;
        view.QueueRedraw();
    }

    public void Place(Vector2 screen)
    {
        if (_type is null) return;
        var (centre, rotation, size) = Ghost(screen);
        var command = new AddFurnitureCommand(context.Project, context.LevelId, _type, centre, rotation, size.Width, size.Depth, size.Height);
        if (context.Stack.Execute(command)) context.Select(null, null, furnitureId: command.FurnitureId);
    }

    private (Point2 Centre, int Rotation, (int Width, int Depth, int Height) Size) Ghost(Vector2 screen)
    {
        var size = DefaultSize(_type!);
        if (!FloorPlanView.FineMode && FurniturePlacement.SnapToWall(context.Outlines, view.ToWorld(screen), size.Depth) is { } snap)
            return (snap.Centre, snap.Rotation, size);
        return (view.Snap(screen, null).Point, _rotation, size);
    }

    public void Draw()
    {
        if (_type is null || _cursor is not { } cursor) return;
        var (centre, rotation, size) = Ghost(cursor);
        var ghost = new Furniture("ghost", _type, centre, rotation, size.Width, size.Depth, size.Height);
        view.DrawFurniture(ghost, FloorPlanView.Accent, 0.5f);
        view.DrawLabel(view.ToScreen(centre) + new Vector2(0, -(float)(Math.Max(size.Width, size.Depth) / 2.0 * view.PixelsPerMm) - 16),
            $"{Name(_type)} {size.Width / 10} × {size.Depth / 10} cm", FloorPlanView.Accent);
    }

    public bool Cancel()
    {
        if (_type is null) return false;
        _type = null;
        return true;
    }

    public void Deactivate() => _cursor = null;
}
