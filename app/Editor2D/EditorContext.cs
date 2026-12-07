using Hausplaner.Core.Commands;
using Hausplaner.Core.Geometry;
using Hausplaner.Core.Model;

namespace Hausplaner.App.Editor2D;

/// <summary>Shared editor state: project, command stack, active level, selection and tool defaults.</summary>
public sealed class EditorContext
{
    private WallFootprint? _outlines;

    public EditorContext(Project project)
    {
        Project = project;
        LevelId = project.Levels[0].Id;
        Stack.Changed += _ =>
        {
            _outlines = null;
            ValidateSelection();
            ModelChanged?.Invoke();
        };
    }

    public Project Project { get; }
    public CommandStack Stack { get; } = new();
    public string LevelId { get; }
    public Level Level => Project.GetLevel(LevelId);

    public string? SelectedNodeId { get; private set; }
    public string? SelectedWallId { get; private set; }

    /// <summary>Thickness for new walls (mm).</summary>
    public int WallThickness { get; set; } = Wall.DefaultExteriorThickness;

    /// <summary>Cached wall footprints, recomputed after each model change.</summary>
    public WallFootprint Outlines => _outlines ??= WallOutlines.Compute(Level);

    public event Action? ModelChanged;
    public event Action? SelectionChanged;

    public void Execute(ICommand command) => Stack.Execute(command);

    public void Select(string? nodeId, string? wallId)
    {
        if (SelectedNodeId == nodeId && SelectedWallId == wallId) return;
        SelectedNodeId = nodeId;
        SelectedWallId = wallId;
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
        Select(node, wall);
    }
}
