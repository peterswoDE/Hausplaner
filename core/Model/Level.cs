namespace Hausplaner.Core.Model;

/// <summary>A storey with its wall graph. Mutated only through commands (see Hausplaner.Core.Commands).</summary>
public sealed class Level
{
    private List<WallNode> _nodes = new();
    private List<Wall> _walls = new();
    private int _idCounter;

    public Level(string id) => Id = id;

    public string Id { get; }
    public string Name { get; internal set; } = "EG";
    public int Elevation { get; internal set; }
    public int WallHeight { get; internal set; } = 2500;
    public int SlabThickness { get; internal set; } = 200;

    public IReadOnlyList<WallNode> Nodes => _nodes;
    public IReadOnlyList<Wall> Walls => _walls;

    public WallNode? FindNode(string nodeId) => _nodes.Find(n => n.Id == nodeId);

    public WallNode GetNode(string nodeId) =>
        FindNode(nodeId) ?? throw new KeyNotFoundException($"Node '{nodeId}' not found.");

    public Wall? FindWall(string wallId) => _walls.Find(w => w.Id == wallId);

    public IEnumerable<Wall> WallsAt(string nodeId) => _walls.Where(w => w.A == nodeId || w.B == nodeId);

    internal List<WallNode> NodeList => _nodes;
    internal List<Wall> WallList => _walls;

    /// <summary>Returns an id with the given prefix that is not used by any node or wall of this level.</summary>
    internal string NewId(string prefix)
    {
        while (true)
        {
            var id = $"{prefix}{++_idCounter}";
            if (!_nodes.Exists(n => n.Id == id) && !_walls.Exists(w => w.Id == id))
                return id;
        }
    }

    internal LevelGeometry Capture() => new(_nodes.ToArray(), _walls.ToArray());

    internal void Restore(LevelGeometry geometry)
    {
        _nodes = geometry.Nodes.ToList();
        _walls = geometry.Walls.ToList();
    }
}

/// <summary>Immutable snapshot of a level's wall graph, used for undo/redo.</summary>
internal sealed record LevelGeometry(WallNode[] Nodes, Wall[] Walls)
{
    public bool SameAs(LevelGeometry other) =>
        Nodes.SequenceEqual(other.Nodes) && Walls.SequenceEqual(other.Walls);
}
