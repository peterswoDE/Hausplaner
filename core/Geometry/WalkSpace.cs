using Hausplaner.Core.Model;

namespace Hausplaner.Core.Geometry;

/// <summary>
/// The walkable space of a project for the first-person view (docs/04-bedienkonzept.md → Begehen): floors of all rooms
/// (with zones and their steps), stair steps and the terrain around the house are surfaces; walls are obstacles,
/// except where a door, passage or gate leaves a gap. All values in millimetres; heights are absolute (level elevation
/// plus floor height). The walker is a vertical cylinder with <see cref="Radius"/>; it climbs onto surfaces at most
/// <see cref="MaxStepUp"/> higher and falls onto lower ones.
/// </summary>
public sealed class WalkSpace
{
    public const int EyeHeight = 1650;
    public const int Radius = 220;
    public const int MaxStepUp = 400;
    public const int GroundOffset = -10; // terrain lies just below the ground floor (GroundMesher)

    /// <summary>Walls only block the body above this height over the feet (so low steps never count as walls).</summary>
    private const int BodyBottom = MaxStepUp;
    private const int BodyTop = 1800;
    private const double SubStep = 80;

    private readonly List<LevelSpace> _levels = new();
    private readonly int _groundHeight;
    private readonly IReadOnlyList<Room> _groundRooms;

    private sealed record Obstacle(PointD[] Polygon, IReadOnlyList<Gap> Gaps);

    /// <summary>A door-like opening: along the wall from <see cref="From"/> to <see cref="To"/>, up to <see cref="Top"/>.</summary>
    private sealed record Gap(PointD Origin, PointD Direction, double From, double To, int Top);

    private sealed record LevelSpace(
        Level Level, int Bottom, int Top, IReadOnlyList<Obstacle> Obstacles, IReadOnlyList<RoomFloor> Floors,
        IReadOnlyList<StairGeometry> Stairs);

    private WalkSpace(Project project)
    {
        var ground = project.GroundLevel;
        _groundHeight = ground.Elevation + GroundOffset;
        _groundRooms = [];
        foreach (var level in project.Levels)
        {
            var outlines = WallOutlines.Compute(level);
            var rooms = RoomDetection.Detect(level, outlines);
            var floors = FloorLayout.ComputeAll(rooms, level, project.Settings, StairLayout.FloorHoles(project, level));
            var stairs = level.Stairs.Select(s => StairLayout.Compute(s, level, project.Settings)).ToList();
            var obstacles = new List<Obstacle>();
            foreach (var (wallId, polygon) in outlines.Walls)
            {
                var gaps = level.Openings.Where(o => o.WallId == wallId && o.Kind != OpeningKind.Window && o.SillHeight == 0)
                    .Select(o =>
                    {
                        var f = OpeningPlacement.Frame(level, o);
                        return new Gap(f.Center, f.Direction, -f.HalfWidth, f.HalfWidth, level.Elevation + o.Height);
                    })
                    .ToList();
                obstacles.Add(new Obstacle(polygon, gaps));
            }
            foreach (var hub in outlines.Hubs.Values) obstacles.Add(new Obstacle(hub, []));
            _levels.Add(new LevelSpace(level, level.Elevation, level.Elevation + level.WallHeight, obstacles, floors, stairs));
            if (level == ground) _groundRooms = rooms;
        }
    }

    public static WalkSpace Build(Project project) => new(project);

    /// <summary>
    /// The surface under the walker at <paramref name="p"/>: the highest one at most <see cref="MaxStepUp"/> above
    /// <paramref name="currentHeight"/>, or null if there is none (e.g. inside a wall).
    /// </summary>
    public int? SurfaceAt(PointD p, double currentHeight)
    {
        int? best = null;
        void Offer(int height)
        {
            if (height <= currentHeight + MaxStepUp && (best is null || height > best)) best = height;
        }

        foreach (var space in _levels)
        {
            var elevation = space.Level.Elevation;
            foreach (var floor in space.Floors)
            {
                if (!Polygons.Contains(floor.Room.Floor, p)) continue;
                // Regions exclude stair holes; standing over a hole means no floor of this level here.
                if (floor.Regions.FirstOrDefault(r => Polygons.Contains(r.Paths, p)) is { } region) Offer(elevation + region.Height);
            }
            // Door thresholds: the wall footprint belongs to no room, the gap is walkable at floor level.
            foreach (var obstacle in space.Obstacles)
                if (obstacle.Gaps.Any(g => Within(g, p)) && Polygons.Contains(obstacle.Polygon, p)) Offer(elevation);
            foreach (var stair in space.Stairs)
                foreach (var step in stair.Steps)
                    if (Polygons.Contains(step.Polygon, p)) Offer(elevation + step.Height);
        }
        if (RoomDetection.RoomAt(_groundRooms, p) is null) Offer(_groundHeight);
        return best;
    }

    /// <summary>True if a walker standing at <paramref name="p"/> on <paramref name="height"/> touches a wall.</summary>
    public bool Collides(PointD p, double height)
    {
        var bottom = height + BodyBottom;
        var top = height + BodyTop;
        foreach (var space in _levels)
        {
            if (space.Top <= bottom || space.Bottom >= top) continue;
            foreach (var obstacle in space.Obstacles)
            {
                if (!Touches(obstacle.Polygon, p)) continue;
                if (obstacle.Gaps.Any(g => Fits(g, p, top))) continue;
                return true;
            }
        }
        return false;
    }

    private static bool Touches(PointD[] polygon, PointD p)
    {
        if (Polygons.Contains(polygon, p)) return true;
        for (var i = 0; i < polygon.Length; i++)
            if (SegmentMath.DistanceToSegment(p, polygon[i], polygon[(i + 1) % polygon.Length]) < Radius) return true;
        return false;
    }

    private static bool Within(Gap gap, PointD p)
    {
        var along = PointD.Dot(p - gap.Origin, gap.Direction);
        return along >= gap.From && along <= gap.To;
    }

    /// <summary>The walker passes through the gap: fully within its width and below its top.</summary>
    private static bool Fits(Gap gap, PointD p, double headTop)
    {
        var along = PointD.Dot(p - gap.Origin, gap.Direction);
        return along - Radius >= gap.From && along + Radius <= gap.To && headTop <= gap.Top + 200;
    }

    /// <summary>
    /// Moves the walker by <paramref name="delta"/> in small steps. A blocked step slides along the wall (tries the
    /// X and Y parts alone); it stops where neither works. Returns the new position and floor height.
    /// </summary>
    public (PointD Position, double Height) Move(PointD from, double height, PointD delta)
    {
        var steps = Math.Max(1, (int)Math.Ceiling(delta.Length / SubStep));
        var step = delta * (1.0 / steps);
        var p = from;
        var h = height;
        for (var i = 0; i < steps; i++)
        {
            if (TryStep(p, h, step, out var next, out var nextHeight)
                || TryStep(p, h, new PointD(step.X, 0), out next, out nextHeight)
                || TryStep(p, h, new PointD(0, step.Y), out next, out nextHeight))
                (p, h) = (next, nextHeight);
            else
                break;
        }
        return (p, h);
    }

    private bool TryStep(PointD p, double h, PointD step, out PointD next, out double nextHeight)
    {
        next = p + step;
        nextHeight = h;
        if (step.Length < 1e-6) return false;
        if (SurfaceAt(next, h) is not { } surface) return false;
        if (Collides(next, surface)) return false;
        nextHeight = surface;
        return true;
    }

    /// <summary>
    /// A start position on <paramref name="level"/>: <paramref name="preferred"/> if it is free, otherwise the
    /// middle of the largest room of that level, otherwise in front of the house.
    /// </summary>
    public (PointD Position, double Height) Start(Level level, PointD? preferred = null)
    {
        var floorHeight = level.Elevation + 1.0;
        if (preferred is { } want && SurfaceAt(want, floorHeight) is { } h && !Collides(want, h)) return (want, h);
        var space = _levels.First(s => s.Level == level);
        foreach (var floor in space.Floors.OrderByDescending(f => f.Room.Area))
        {
            var p = Polygons.InteriorPoint(floor.Room.Floor);
            if (SurfaceAt(p, floorHeight) is { } height && !Collides(p, height)) return (p, height);
        }
        var nodes = _levels.SelectMany(s => s.Level.Nodes).ToList();
        var front = nodes.Count == 0 ? new PointD(0, 0) : new PointD(nodes.Average(n => n.X), nodes.Min(n => n.Y) - 3000);
        return (front, _groundHeight);
    }
}
