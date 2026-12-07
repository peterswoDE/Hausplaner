namespace Hausplaner.Core.Model;

/// <summary>A storey with its wall graph. Mutated only through commands (see Hausplaner.Core.Commands).</summary>
public sealed class Level
{
    private List<WallNode> _nodes = new();
    private List<Wall> _walls = new();
    private List<RoomInfo> _roomInfos = new();
    private List<Opening> _openings = new();
    private List<FloorZone> _floorZones = new();
    private List<Stair> _stairs = new();
    private List<Roof> _roofs = new();
    private List<Furniture> _furniture = new();
    private List<Pipe> _pipes = new();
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
    public IReadOnlyList<Stair> Stairs => _stairs;
    public IReadOnlyList<Roof> Roofs => _roofs;
    public IReadOnlyList<Furniture> Furniture => _furniture;
    public IReadOnlyList<Pipe> Pipes => _pipes;

    public WallNode? FindNode(string nodeId) => _nodes.Find(n => n.Id == nodeId);

    public WallNode GetNode(string nodeId) =>
        FindNode(nodeId) ?? throw new KeyNotFoundException($"Node '{nodeId}' not found.");

    public Wall? FindWall(string wallId) => _walls.Find(w => w.Id == wallId);

    public Wall GetWall(string wallId) => FindWall(wallId) ?? throw new KeyNotFoundException($"Wall '{wallId}' not found.");

    public Opening? FindOpening(string openingId) => _openings.Find(o => o.Id == openingId);

    public Stair? FindStair(string stairId) => _stairs.Find(s => s.Id == stairId);

    public Roof? FindRoof(string roofId) => _roofs.Find(r => r.Id == roofId);

    public Furniture? FindFurniture(string furnitureId) => _furniture.Find(f => f.Id == furnitureId);

    public Pipe? FindPipe(string pipeId) => _pipes.Find(p => p.Id == pipeId);

    public IEnumerable<Wall> WallsAt(string nodeId) => _walls.Where(w => w.A == nodeId || w.B == nodeId);

    internal List<WallNode> NodeList => _nodes;
    internal List<Wall> WallList => _walls;
    internal List<RoomInfo> RoomInfoList => _roomInfos;
    internal List<Opening> OpeningList => _openings;
    internal List<FloorZone> FloorZoneList => _floorZones;
    internal List<Stair> StairList => _stairs;
    internal List<Roof> RoofList => _roofs;
    internal List<Furniture> FurnitureList => _furniture;
    internal List<Pipe> PipeList => _pipes;

    /// <summary>Returns an id with the given prefix that is not used by any node or wall of this level.</summary>
    internal string NewId(string prefix)
    {
        while (true)
        {
            var id = $"{prefix}{++_idCounter}";
            if (!_nodes.Exists(n => n.Id == id) && !_walls.Exists(w => w.Id == id) && !_roomInfos.Exists(r => r.Id == id)
                && !_openings.Exists(o => o.Id == id) && !_floorZones.Exists(z => z.Id == id) && !_stairs.Exists(s => s.Id == id)
                && !_roofs.Exists(r => r.Id == id) && !_furniture.Exists(f => f.Id == id) && !_pipes.Exists(p => p.Id == id))
                return id;
        }
    }

    internal LevelGeometry Capture() =>
        new(_nodes.ToArray(), _walls.ToArray(), _roomInfos.ToArray(), _openings.ToArray(), _floorZones.ToArray(), _stairs.ToArray(), _roofs.ToArray(), _furniture.ToArray(), _pipes.ToArray());

    internal void Restore(LevelGeometry geometry)
    {
        _nodes = geometry.Nodes.ToList();
        _walls = geometry.Walls.ToList();
        _roomInfos = geometry.RoomInfos.ToList();
        _openings = geometry.Openings.ToList();
        _floorZones = geometry.FloorZones.ToList();
        _stairs = geometry.Stairs.ToList();
        _roofs = geometry.Roofs.ToList();
        _furniture = geometry.Furniture.ToList();
        _pipes = geometry.Pipes.ToList();
    }
}

/// <summary>Immutable snapshot of a level's content, used for undo/redo.</summary>
internal sealed record LevelGeometry(
    WallNode[] Nodes, Wall[] Walls, RoomInfo[] RoomInfos, Opening[] Openings, FloorZone[] FloorZones, Stair[] Stairs, Roof[] Roofs, Furniture[] Furniture, Pipe[] Pipes)
{
    public bool SameAs(LevelGeometry other) =>
        Nodes.SequenceEqual(other.Nodes) && Walls.SequenceEqual(other.Walls) && RoomInfos.SequenceEqual(other.RoomInfos)
        && Openings.SequenceEqual(other.Openings) && FloorZones.SequenceEqual(other.FloorZones) && Roofs.SequenceEqual(other.Roofs)
        && Furniture.SequenceEqual(other.Furniture)
        && Pipes.Length == other.Pipes.Length && Pipes.Zip(other.Pipes).All(p => p.First.SameAs(p.Second))
        && Stairs.Count() == other.Stairs.Length && Stairs.Zip(other.Stairs).All(p => p.First.Id == p.Second.Id
            && p.First.Width == p.Second.Width && p.First.Floating == p.Second.Floating && p.First.Path.SequenceEqual(p.Second.Path));
}
