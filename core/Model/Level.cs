namespace Hausplaner.Core.Model;

/// <summary>A storey with its wall graph. Mutated only through commands (see Hausplaner.Core.Commands).</summary>
public sealed class Level
{
    private List<WallNode> _nodes = new();
    private List<Wall> _walls = new();
    private List<RoomInfo> _roomInfos = new();
    private List<Opening> _openings = new();
    private List<FloorZone> _floorZones = new();
    private int _idCounter;

    public Level(string id) => Id = id;

    public string Id { get; }
    public string Name { get; internal set; } = "EG";
    public int Elevation { get; internal set; }
    public int WallHeight { get; internal set; } = 2500;
    public int SlabThickness { get; internal set; } = 200;

    public IReadOnlyList<WallNode> Nodes => _nodes;
    public IReadOnlyList<Wall> Walls => _walls;
    public IReadOnlyList<RoomInfo> RoomInfos => _roomInfos;
    public IReadOnlyList<Opening> Openings => _openings;
    public IReadOnlyList<FloorZone> FloorZones => _floorZones;

    public WallNode? FindNode(string nodeId) => _nodes.Find(n => n.Id == nodeId);

    public WallNode GetNode(string nodeId) =>
        FindNode(nodeId) ?? throw new KeyNotFoundException($"Node '{nodeId}' not found.");

    public Wall? FindWall(string wallId) => _walls.Find(w => w.Id == wallId);

    public Wall GetWall(string wallId) => FindWall(wallId) ?? throw new KeyNotFoundException($"Wall '{wallId}' not found.");

    public Opening? FindOpening(string openingId) => _openings.Find(o => o.Id == openingId);

    public IEnumerable<Wall> WallsAt(string nodeId) => _walls.Where(w => w.A == nodeId || w.B == nodeId);

    internal List<WallNode> NodeList => _nodes;
    internal List<Wall> WallList => _walls;
    internal List<RoomInfo> RoomInfoList => _roomInfos;
    internal List<Opening> OpeningList => _openings;
    internal List<FloorZone> FloorZoneList => _floorZones;

    /// <summary>Returns an id with the given prefix that is not used by any node or wall of this level.</summary>
    internal string NewId(string prefix)
    {
        while (true)
        {
            var id = $"{prefix}{++_idCounter}";
            if (!_nodes.Exists(n => n.Id == id) && !_walls.Exists(w => w.Id == id) && !_roomInfos.Exists(r => r.Id == id)
                && !_openings.Exists(o => o.Id == id) && !_floorZones.Exists(z => z.Id == id))
                return id;
        }
    }

    internal LevelGeometry Capture() =>
        new(_nodes.ToArray(), _walls.ToArray(), _roomInfos.ToArray(), _openings.ToArray(), _floorZones.ToArray());

    internal void Restore(LevelGeometry geometry)
    {
        _nodes = geometry.Nodes.ToList();
        _walls = geometry.Walls.ToList();
        _roomInfos = geometry.RoomInfos.ToList();
        _openings = geometry.Openings.ToList();
        _floorZones = geometry.FloorZones.ToList();
    }
}

/// <summary>Immutable snapshot of a level's content, used for undo/redo.</summary>
internal sealed record LevelGeometry(WallNode[] Nodes, Wall[] Walls, RoomInfo[] RoomInfos, Opening[] Openings, FloorZone[] FloorZones)
{
    public bool SameAs(LevelGeometry other) =>
        Nodes.SequenceEqual(other.Nodes) && Walls.SequenceEqual(other.Walls) && RoomInfos.SequenceEqual(other.RoomInfos)
        && Openings.SequenceEqual(other.Openings) && FloorZones.SequenceEqual(other.FloorZones);
}
