using Hausplaner.Core.Model;

namespace Hausplaner.Core.Geometry;

/// <summary>Side of the plan a dimension chain stands on (plan Y points up: south = bottom).</summary>
public enum DimensionSide { South, North, West, East }

/// <summary>
/// A dimension chain along one side of the house: a line parallel to the plan axis at <see cref="Line"/>
/// (Y for south/north, X for west/east) with tick marks at <see cref="Ticks"/> (X for south/north, Y for west/east,
/// ascending). Each gap between two ticks is one measured length.
/// </summary>
public sealed record DimensionChain(DimensionSide Side, double Line, IReadOnlyList<double> Ticks)
{
    public bool Horizontal => Side is DimensionSide.South or DimensionSide.North;

    /// <summary>Plan point of a position along the chain.</summary>
    public PointD At(double t) => Horizontal ? new PointD(t, Line) : new PointD(Line, t);

    /// <summary>Unit vector pointing away from the house.</summary>
    public PointD Outward => Side switch
    {
        DimensionSide.South => new PointD(0, -1),
        DimensionSide.North => new PointD(0, 1),
        DimensionSide.West => new PointD(-1, 0),
        _ => new PointD(1, 0),
    };

    /// <summary>Measured lengths (mm) between neighbouring ticks.</summary>
    public IEnumerable<double> Lengths => Ticks.Zip(Ticks.Skip(1), (a, b) => b - a);
}

/// <summary>
/// Automatic exterior dimensions of a level (docs/04-bedienkonzept.md → Maße): on each side of the house, from the
/// building outward, a chain over the window and door openings in the walls facing that side, a chain over the
/// offsets of the facade, and the overall length. Chains that would only repeat the overall length are left out.
/// Also the clear width and depth of rectangular rooms.
/// </summary>
public static class PlanDimensions
{
    /// <summary>Distance of the first chain from the outline, and between chains (mm).</summary>
    public const double FirstOffset = 800, Spacing = 550;

    /// <summary>Ticks closer than this (mm) are merged.</summary>
    private const double MergeTolerance = 1;

    public static IReadOnlyList<DimensionChain> Compute(Level level, WallFootprint? footprint = null, IReadOnlyList<Room>? rooms = null)
    {
        footprint ??= WallOutlines.Compute(level);
        var outline = HouseOutline.Compute(level, footprint, rooms);
        var outers = outline.Where(p => Polygons.SignedArea(p) > 0).Select(DropCollinear).ToList();
        if (outers.Count == 0) return [];
        var points = outers.SelectMany(p => p).ToList();
        var minX = points.Min(p => p.X);
        var maxX = points.Max(p => p.X);
        var minY = points.Min(p => p.Y);
        var maxY = points.Max(p => p.Y);

        var result = new List<DimensionChain>();
        foreach (var side in Enum.GetValues<DimensionSide>())
        {
            var horizontal = side is DimensionSide.South or DimensionSide.North;
            var (lo, hi) = horizontal ? (minX, maxX) : (minY, maxY);
            var edge = side switch
            {
                DimensionSide.South => minY,
                DimensionSide.North => maxY,
                DimensionSide.West => minX,
                _ => maxX,
            };
            var sign = side is DimensionSide.South or DimensionSide.West ? -1 : 1;
            var normal = horizontal ? new PointD(0, sign) : new PointD(sign, 0);
            double Along(PointD p) => horizontal ? p.X : p.Y;

            var facade = new List<double> { lo, hi };
            foreach (var polygon in outers)
                for (var i = 0; i < polygon.Length; i++)
                {
                    var p = polygon[i];
                    var q = polygon[(i + 1) % polygon.Length];
                    var d = q - p;
                    var length = d.Length;
                    if (length < 1) continue;
                    // Counter-clockwise: the outside is on the right of the edge.
                    var outward = new PointD(d.Y / length, -d.X / length);
                    if (PointD.Dot(outward, normal) < 0.7) continue;
                    facade.Add(Along(p));
                    facade.Add(Along(q));
                }
            var facadeTicks = Merge(facade);

            var openingTicks = new List<double>(facadeTicks);
            var hasOpenings = false;
            foreach (var opening in level.Openings)
            {
                var frame = OpeningPlacement.Frame(level, opening);
                if (Math.Abs(PointD.Dot(frame.Direction, normal)) > 0.02) continue; // wall not parallel to this side
                var outside = frame.Center + normal * (frame.Thickness / 2 + 30);
                var inside = frame.Center - normal * (frame.Thickness / 2 + 30);
                if (Polygons.Contains(outline, outside) || !Polygons.Contains(outline, inside)) continue;
                openingTicks.Add(Along(frame.At(-frame.HalfWidth, 0)));
                openingTicks.Add(Along(frame.At(frame.HalfWidth, 0)));
                hasOpenings = true;
            }

            var line = edge + sign * FirstOffset;
            void Add(IReadOnlyList<double> ticks)
            {
                result.Add(new DimensionChain(side, line, ticks));
                line += sign * Spacing;
            }
            if (hasOpenings) Add(Merge(openingTicks));
            if (facadeTicks.Count > 2) Add(facadeTicks);
            Add([lo, hi]);
        }
        return result;
    }

    /// <summary>Clear width (X) and depth (Y) of a room whose floor is an axis-parallel rectangle, else null.</summary>
    public static (double Width, double Depth)? RoomSize(Room room)
    {
        if (room.Floor.Count != 1) return null;
        var floor = room.Floor[0];
        var width = floor.Max(p => p.X) - floor.Min(p => p.X);
        var depth = floor.Max(p => p.Y) - floor.Min(p => p.Y);
        var box = width * depth;
        return box > 0 && Math.Abs(box - Math.Abs(Polygons.SignedArea(floor))) <= box * 0.002 ? (width, depth) : null;
    }

    /// <summary>Living area summary: net floor area of all rooms per level (mm²), bottom level first.</summary>
    public static IReadOnlyList<(Level Level, double Area, int Rooms)> AreaSummary(Project project) =>
        project.Levels.Select(level =>
        {
            var rooms = RoomDetection.Detect(level);
            return (level, rooms.Sum(r => r.Area), rooms.Count);
        }).ToList();

    /// <summary>Removes vertices on a straight run (e.g. where an inner wall meets the facade).</summary>
    private static PointD[] DropCollinear(PointD[] polygon)
    {
        var kept = new List<PointD>();
        for (var i = 0; i < polygon.Length; i++)
        {
            var prev = polygon[(i + polygon.Length - 1) % polygon.Length];
            var next = polygon[(i + 1) % polygon.Length];
            var a = (polygon[i] - prev).Normalized();
            var b = (next - polygon[i]).Normalized();
            if (Math.Abs(PointD.Cross(a, b)) > 1e-4 || PointD.Dot(a, b) < 0) kept.Add(polygon[i]);
        }
        return kept.Count >= 3 ? [.. kept] : polygon;
    }

    private static List<double> Merge(IEnumerable<double> values)
    {
        var sorted = values.OrderBy(v => v).ToList();
        var merged = new List<double>();
        foreach (var v in sorted)
            if (merged.Count == 0 || v - merged[^1] > MergeTolerance) merged.Add(v);
        return merged;
    }
}
