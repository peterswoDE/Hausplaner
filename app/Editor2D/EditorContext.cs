using Hausplaner.Core.Commands;
using Hausplaner.Core.Geometry;
using Hausplaner.Core.Model;

namespace Hausplaner.App.Editor2D;

/// <summary>Shared editor state: project, command stack, active level, selection, file state and tool defaults.</summary>
public sealed class EditorContext
{
    private WallFootprint? _outlines;
    private IReadOnlyList<Room>? _rooms;

    public EditorContext(Project project)
    {
        Project = project;
        LevelId = project.Levels[0].Id;
        Stack.Changed += _ =>
        {
            _outlines = null;
            _rooms = null;
            IsDirty = true;
            ValidateSelection();
            ModelChanged?.Invoke();
        };
    }

    public Project Project { get; private set; }
    public CommandStack Stack { get; } = new();
    public string LevelId { get; private set; }
    public Level Level => Project.GetLevel(LevelId);

    /// <summary>Path of the open file, or null for a new, never saved project.</summary>
    public string? FilePath { get; private set; }

    /// <summary>Changed since the last save/load.</summary>
    public bool IsDirty { get; private set; }

    public string? SelectedNodeId { get; private set; }
    public string? SelectedWallId { get; private set; }

    /// <summary>A point inside the selected room; rooms are derived, so the selection follows this point.</summary>
    public PointD? SelectedRoomPoint { get; private set; }

    public Room? SelectedRoom => SelectedRoomPoint is { } p ? RoomDetection.RoomAt(Rooms, p) : null;

    /// <summary>Thickness for new walls (mm).</summary>
    public int WallThickness { get; set; } = Wall.DefaultExteriorThickness;

    /// <summary>Cached wall footprints, recomputed after each model change.</summary>
    public WallFootprint Outlines => _outlines ??= WallOutlines.Compute(Level);

    /// <summary>Cached rooms, recomputed after each model change.</summary>
    public IReadOnlyList<Room> Rooms => _rooms ??= RoomDetection.Detect(Level, Outlines);

    public event Action? ModelChanged;
    public event Action? SelectionChanged;
    public event Action? FileStateChanged;

    /// <summary>Raised after a new or loaded project replaced the previous one.</summary>
    public event Action? ProjectReplaced;

    public void Execute(ICommand command) => Stack.Execute(command);

    /// <summary>Replaces the project (new or loaded); history and selection are cleared.</summary>
    public void LoadProject(Project project, string? filePath)
    {
        Project = project;
        LevelId = project.Levels[0].Id;
        FilePath = filePath;
        Select(null, null);
        Stack.Clear(); // raises ModelChanged
        MarkSaved(filePath);
        ProjectReplaced?.Invoke();
    }

    public void MarkSaved(string? filePath)
    {
        FilePath = filePath;
        IsDirty = false;
        FileStateChanged?.Invoke();
    }

    public void Select(string? nodeId, string? wallId, PointD? roomPoint = null)
    {
        if (SelectedNodeId == nodeId && SelectedWallId == wallId && SelectedRoomPoint == roomPoint) return;
        SelectedNodeId = nodeId;
        SelectedWallId = wallId;
        SelectedRoomPoint = roomPoint;
        SelectionChanged?.Invoke();
    }

    public void ClearSelection() => Select(null, null);

    public void DeleteSelection()
    {
        if (SelectedWallId is null && SelectedNodeId is null) return;
        Execute(new DeleteElementsCommand(Project, LevelId,
            SelectedWallId is null ? [] : [SelectedWallId],
            SelectedNodeId is null ? [] : [SelectedNodeId]));
    }

    private void ValidateSelection()
    {
        var node = SelectedNodeId is not null && Level.FindNode(SelectedNodeId) is not null ? SelectedNodeId : null;
        var wall = SelectedWallId is not null && Level.FindWall(SelectedWallId) is not null ? SelectedWallId : null;
        var room = SelectedRoom is not null ? SelectedRoomPoint : null;
        Select(node, wall, room);
    }
}
