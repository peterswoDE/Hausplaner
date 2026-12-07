using Clipper2Lib;
using Hausplaner.Core.Model;
using CPathD = Clipper2Lib.PathD;
using CPathsD = Clipper2Lib.PathsD;
using CPointD = Clipper2Lib.PointD;

namespace Hausplaner.Core.Geometry;

/// <summary>Part of a room's floor at one height.</summary>
/// <param name="Paths">Outer paths counter-clockwise, holes clockwise (plan mm).</param>
/// <param name="Triangles">Counter-clockwise triangles, three points each.</param>
/// <param name="ZoneId">Zone that owns this region (also for generated steps); null for the plain floor.</param>
/// <param name="IsStep">True for a generated stair tread.</param>
public sealed record FloorRegion(int Height, IReadOnlyList<PointD[]> Paths, PointD[] Triangles, string? ZoneId, string? Material, bool IsStep)
{
    public double Area => Paths.Sum(p => Polygons.SignedArea(p));
}

/// <summary>Vertical face along A→B between <see cref="Low"/> and <see cref="High"/> (mm), facing the lower side.</summary>
public sealed record Riser(PointD A, PointD B, int Low, int High, PointD TowardLow)
{
    public double Length => PointD.Distance(A, B);
}

/// <summary>A problem with the floor (e.g. no room for steps), shown in the editor.</summary>
public sealed record FloorWarning(string Message, PointD Location, string? ZoneId);

/// <summary>Height layout of one room: floor regions, risers and warnings.</summary>
public sealed record RoomFloor(Room Room, IReadOnlyList<FloorRegion> Regions, IReadOnlyList<Riser> Risers, IReadOnlyList<FloorWarning> Warnings);

/// <summary>
/// Effective floor heights and step edges (docs/03-datenmodell.md → Bodenzonen):
/// zones stack in list order (later wins), are clipped to each room's floor, and every edge where the height changes
/// becomes a riser. Differences above <see cref="ProjectSettings.MaxRiser"/> with <see cref="EdgeStyle.Steps"/> are
/// split into equal steps of depth <see cref="ProjectSettings.Tread"/>, always built into the lower area;
/// if they do not fit there, a warning is reported and a single vertical edge is used.
/// Floors below the level's floor get a skirt face up to 0 along the room's walls.
/// </summary>
public static class FloorLayout
{
    private const int Precision = 2;
    private const double Eps = 0.5; // mm, tolerance for shared edges

    /// <summary>Effective height at a point: the top-most zone containing it, otherwise 0.</summary>
    public static int HeightAt(IReadOnlyList<FloorZone> zones, PointD p)
    {
        for (var i = zones.Count - 1; i >= 0; i--)
            if (Polygons.Contains(zones[i].Polygon.Select(q => q.ToPointD()).ToArray(), p)) return zones[i].HeightOffset;
        return 0;
    }

    /// <summary>Top-most zone whose polygon contains the point.</summary>
    public static FloorZone? ZoneAt(IReadOnlyList<FloorZone> zones, PointD p)
    {
        for (var i = zones.Count - 1; i >= 0; i--)
            if (Polygons.Contains(zones[i].Polygon.Select(q => q.ToPointD()).ToArray(), p)) return zones[i];
        return null;
    }

    /// <param name="holes">Openings in the floor (stairs from the level below), cut out of every room.</param>
    public static IReadOnlyList<RoomFloor> ComputeAll(IReadOnlyList<Room> rooms, Level level, ProjectSettings settings,
        IReadOnlyList<PointD[]>? holes = null) =>
        rooms.Select(r => Compute(r, level.FloorZones, settings, holes)).ToList();

    public static RoomFloor Compute(Room room, IReadOnlyList<FloorZone> zones, ProjectSettings settings, IReadOnlyList<PointD[]>? holes = null)
    {
        var floor = ToPaths(room.Floor);
        if (holes is { Count: > 0 })
            floor = Clipper.Difference(floor, Clipper.Union(ToPaths(holes), FillRule.NonZero), FillRule.NonZero, Precision);
        var regions = new List<Work>();
        var covered = new CPathsD();
        for (var i = zones.Count - 1; i >= 0; i--)
        {
            var zone = zones[i];
            var shape = Clipper.Union(new CPathsD { ToPath(zone.Polygon.Select(p => p.ToPointD())) }, FillRule.NonZero);
            var visible = Clipper.Difference(Clipper.Intersect(floor, shape, FillRule.NonZero, Precision), covered, FillRule.NonZero, Precision);
            covered = Clipper.Union(covered, shape, FillRule.NonZero, Precision);
            if (Clipper.Area(visible) > 1) regions.Add(new Work(visible, zone.HeightOffset, i, zone.Id, zone.Material, zone.EdgeStyle, false));
        }
        var plain = Clipper.Difference(floor, covered, FillRule.NonZero, Precision);
        if (Clipper.Area(plain) > 1) regions.Add(new Work(plain, 0, -1, null, null, EdgeStyle.Steps, false));

        var warnings = new List<FloorWarning>();
        AddSteps(regions, settings, warnings);

        var final = regions.Where(r => Clipper.Area(r.Paths) > 1).ToList();
        var risers = new List<Riser>();
        var (shared, boundary) = Edges(final);
        foreach (var s in shared)
        {
            var (a, b) = (final[s.A], final[s.B]);
            if (a.Height == b.Height) continue;
            var left = (s.Q - s.P).Normalized().Left; // points into region A
            risers.Add(new Riser(s.P, s.Q, Math.Min(a.Height, b.Height), Math.Max(a.Height, b.Height),
                a.Height < b.Height ? left : left * -1));
        }
        foreach (var e in boundary)
        {
            var r = final[e.A];
            if (r.Height < 0) risers.Add(new Riser(e.P, e.Q, r.Height, 0, (e.Q - e.P).Normalized().Left));
        }

        var result = final.Select(r =>
        {
            var paths = r.Paths.Select(FromPath).ToList();
            return new FloorRegion(r.Height, paths, Triangulation.Triangulate(paths), r.ZoneId, r.Material, r.IsStep);
        }).ToList();
        return new RoomFloor(room, result, risers, warnings);
    }

    /// <summary>Replaces high differences by steps built into the lower region.</summary>
    private static void AddSteps(List<Work> regions, ProjectSettings settings, List<FloorWarning> warnings)
    {
        var (shared, _) = Edges(regions);
        var pairs = shared
            .Select(s => (Low: regions[s.A].Height < regions[s.B].Height ? s.A : s.B, High: regions[s.A].Height < regions[s.B].Height ? s.B : s.A, s.P, s.Q))
            .Where(p => regions[p.Low].Height != regions[p.High].Height)
            .GroupBy(p => (p.Low, p.High));

        foreach (var group in pairs)
        {
            var low = regions[group.Key.Low];
            var high = regions[group.Key.High];
            var owner = low.Index > high.Index ? low : high; // the later zone defines the edge
            var delta = high.Height - low.Height;
            if (owner.Style != EdgeStyle.Steps || delta <= settings.MaxRiser) continue;

            var n = (int)Math.Ceiling(delta / (double)settings.MaxRiser);
            var depth = (n - 1) * (double)settings.Tread;
            var stepsArea = Clipper.Intersect(Inflate(high.Paths, depth), low.Paths, FillRule.NonZero, Precision);
            var fits = Clipper.Area(Clipper.Difference(low.Paths, stepsArea, FillRule.NonZero, Precision)) > 1
                && group.All(seg => SegmentFits(seg.P, seg.Q, low.Paths, depth));
            if (!fits)
            {
                var first = group.First();
                warnings.Add(new FloorWarning(
                    $"Kein Platz für {n} Stufen ({delta} mm Höhenunterschied, je {settings.Tread} mm Auftritt) – senkrechte Kante.",
                    (first.P + first.Q) * 0.5, owner.ZoneId));
                continue;
            }

            var inner = high.Paths;
            for (var k = 1; k < n; k++)
            {
                var outer = Inflate(high.Paths, k * (double)settings.Tread);
                var band = Clipper.Intersect(Clipper.Difference(outer, inner, FillRule.NonZero, Precision), low.Paths, FillRule.NonZero, Precision);
                var height = high.Height - (int)Math.Round(k * delta / (double)n, MidpointRounding.AwayFromZero);
                regions.Add(new Work(band, height, owner.Index, owner.ZoneId, owner.Material, owner.Style, true));
                inner = outer;
            }
            low.Paths = Clipper.Difference(low.Paths, stepsArea, FillRule.NonZero, Precision);
        }
    }

    /// <summary>True if a band of the given depth along the shared edge lies completely in the lower region.</summary>
    private static bool SegmentFits(PointD p, PointD q, CPathsD low, double depth)
    {
        // Orientation: the edge was recorded along one of the two regions; pick the side inside the low region.
        var dir = (q - p).Normalized();
        var mid = (p + q) * 0.5;
        var normal = dir.Left;
        if (!Polygons.Contains(FromPaths(low), mid + normal * 1.0)) normal = normal * -1;
        var shrink = Math.Min(1.0, PointD.Distance(p, q) / 4);
        var a = p + dir * shrink;
        var b = q - dir * shrink;
        var rect = new CPathsD { ToPath([a, b, b + normal * depth, a + normal * depth]) };
        var outside = Clipper.Area(Clipper.Difference(Clipper.Union(rect, FillRule.NonZero), low, FillRule.NonZero, Precision));
        return outside <= Math.Max(1, PointD.Distance(a, b) * depth * 0.001);
    }

    private sealed class Work(CPathsD paths, int height, int index, string? zoneId, string? material, EdgeStyle style, bool isStep)
    {
        public CPathsD Paths { get; set; } = paths;
        public int Height { get; } = height;
        public int Index { get; } = index;
        public string? ZoneId { get; } = zoneId;
        public string? Material { get; } = material;
        public EdgeStyle Style { get; } = style;
        public bool IsStep { get; } = isStep;
    }

    private readonly record struct Segment(int A, int B, PointD P, PointD Q);

    /// <summary>
    /// Shared boundary pieces between regions (each once, oriented along region A's boundary so A is on the left)
    /// and boundary pieces of a region not shared with any other (room walls).
    /// </summary>
    private static (List<Segment> Shared, List<Segment> Boundary) Edges(List<Work> regions)
    {
        var edges = regions.Select(r => r.Paths.SelectMany(path => path.Select((p, i) =>
            (P: new PointD(p.x, p.y), Q: new PointD(path[(i + 1) % path.Count].x, path[(i + 1) % path.Count].y)))).ToList()).ToList();
        var shared = new List<Segment>();
        var boundary = new List<Segment>();
        for (var a = 0; a < regions.Count; a++)
        {
            foreach (var (p, q) in edges[a])
            {
                var len = PointD.Distance(p, q);
                if (len < Eps) continue;
                var dir = (q - p) * (1 / len);
                var covered = new List<(double, double)>();
                for (var b = 0; b < regions.Count; b++)
                {
                    if (b == a) continue;
                    foreach (var (r, s) in edges[b])
                    {
                        if (Math.Abs(PointD.Cross(dir, r - p)) > Eps || Math.Abs(PointD.Cross(dir, s - p)) > Eps) continue;
                        if (PointD.Dot(dir, s - r) >= 0) continue; // must run the other way
                        var tr = PointD.Dot(r - p, dir);
                        var ts = PointD.Dot(s - p, dir);
                        var lo = Math.Max(0, Math.Min(tr, ts));
                        var hi = Math.Min(len, Math.Max(tr, ts));
                        if (hi - lo <= Eps) continue;
                        covered.Add((lo, hi));
                        if (a < b) shared.Add(new Segment(a, b, p + dir * lo, p + dir * hi));
                    }
                }
                covered.Sort();
                var t = 0.0;
                foreach (var (lo, hi) in covered)
                {
                    if (lo - t > Eps) boundary.Add(new Segment(a, -1, p + dir * t, p + dir * lo));
                    t = Math.Max(t, hi);
                }
                if (len - t > Eps) boundary.Add(new Segment(a, -1, p + dir * t, q));
            }
        }
        return (shared, boundary);
    }

    private static CPathsD Inflate(CPathsD paths, double delta) =>
        delta <= 0 ? paths : Clipper.InflatePaths(paths, delta, JoinType.Miter, EndType.Polygon, 4, Precision);

    private static CPathsD ToPaths(IEnumerable<PointD[]> paths) => new(paths.Select(p => ToPath(p)));
    private static CPathD ToPath(IEnumerable<PointD> polygon) => new(polygon.Select(p => new CPointD(p.X, p.Y)));
    private static PointD[] FromPath(CPathD path) => path.Select(p => new PointD(p.x, p.y)).ToArray();
    private static List<PointD[]> FromPaths(CPathsD paths) => paths.Select(FromPath).ToList();
}
