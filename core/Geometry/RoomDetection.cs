using Clipper2Lib;
using Hausplaner.Core.Model;
using CPathD = Clipper2Lib.PathD;
using CPathsD = Clipper2Lib.PathsD;
using CPointD = Clipper2Lib.PointD;

namespace Hausplaner.Core.Geometry;

/// <summary>A room derived from a closed wall cycle. Not persisted; its settings live in <see cref="RoomInfo"/>.</summary>
/// <param name="WallIds">Walls bounding the room (including walls sticking into it).</param>
/// <param name="Axis">Area enclosed by the wall axes: outer path counter-clockwise, holes (islands) clockwise.</param>
/// <param name="Floor">Net floor area up to the inner wall faces, same orientation rules.</param>
/// <param name="FloorTriangles">Triangulation of <see cref="Floor"/>, three points per triangle.</param>
/// <param name="Area">Net floor area in mm².</param>
/// <param name="LabelPoint">A point well inside the floor for labels and new anchors.</param>
public sealed record Room(
    IReadOnlyList<string> WallIds,
    IReadOnlyList<PointD[]> Axis,
    IReadOnlyList<PointD[]> Floor,
    PointD[] FloorTriangles,
    double Area,
    PointD LabelPoint,
    RoomInfo? Info)
{
    public const string DefaultName = "Raum";

    public double AreaSquareMetres => Area / 1_000_000.0;
    public string DisplayName => string.IsNullOrWhiteSpace(Info?.Name) ? DefaultName : Info.Name;

    /// <summary>True if the point lies in the room's axis area (walls included, islands excluded).</summary>
    public bool Contains(PointD p) => Polygons.Contains(Axis, p);
}

/// <summary>
/// Derives rooms from the wall graph (docs/02-architektur.md → Räume erkennen): faces of the planar graph are traced
/// with "turn left as sharply as possible"; counter-clockwise faces are rooms, clockwise faces are the outer boundaries
/// of connected wall groups (an island inside a room becomes a hole of that room).
/// </summary>
public static class RoomDetection
{
    public static IReadOnlyList<Room> Detect(Level level, WallFootprint? footprint = null)
    {
        footprint ??= WallOutlines.Compute(level);
        var faces = TraceFaces(level);
        var rooms = faces.Where(f => f.Area2 > 0).ToList();
        foreach (var outer in faces.Where(f => f.Area2 < 0))
        {
            var probe = level.GetNode(outer.NodeIds[0]).Position.ToPointD();
            var container = rooms
                .Where(r => !r.NodeIds.Contains(outer.NodeIds[0]) && Polygons.Contains(r.Polygon, probe))
                .MinBy(r => r.Area2);
            container?.Holes.Add(outer.Polygon);
        }

        var walls = new CPathsD(footprint.Walls.Values.Select(ToPath).Concat(footprint.Hubs.Select(ToPath)));
        var result = new List<Room>();
        var unusedInfos = level.RoomInfos.ToList();
        foreach (var face in rooms)
        {
            var subject = new CPathsD { ToPath(face.Polygon) };
            subject.AddRange(face.Holes.Select(ToPath));
            var axis = Clipper.Union(subject, FillRule.NonZero);
            var floor = Clipper.Difference(subject, walls, FillRule.NonZero, 2);
            var area = Clipper.Area(floor);
            if (floor.Count == 0 || area <= 0) continue;

            var axisPaths = axis.Select(FromPath).ToList();
            var floorPaths = floor.Select(FromPath).ToList();
            var label = Polygons.InteriorPoint(floorPaths);
            var info = unusedInfos.FirstOrDefault(i => Polygons.Contains(axisPaths, new PointD(i.AnchorX, i.AnchorY)));
            if (info is not null) unusedInfos.Remove(info);

            result.Add(new Room(face.WallIds.Distinct().ToList(), axisPaths, floorPaths, Triangulate(floor), area, label, info));
        }
        return result;
    }

    /// <summary>The room containing the point, preferring the smallest (an island room inside a bigger one).</summary>
    public static Room? RoomAt(IEnumerable<Room> rooms, PointD p) =>
        rooms.Where(r => r.Contains(p)).MinBy(r => r.Area);

    private sealed record Face(List<string> NodeIds, List<string> WallIds, PointD[] Polygon, long Area2)
    {
        public List<PointD[]> Holes { get; } = new();
    }

    private static List<Face> TraceFaces(Level level)
    {
        var pos = level.Nodes.ToDictionary(n => n.Id, n => n.Position);
        var outgoing = new Dictionary<string, List<(string To, string WallId, double Angle)>>();
        foreach (var w in level.Walls)
        {
            Add(w.A, w.B, w.Id);
            Add(w.B, w.A, w.Id);
        }
        foreach (var list in outgoing.Values) list.Sort((x, y) => x.Angle.CompareTo(y.Angle));

        var faces = new List<Face>();
        var visited = new HashSet<(string, string)>();
        foreach (var w in level.Walls)
        {
            foreach (var (from, to) in new[] { (w.A, w.B), (w.B, w.A) })
            {
                if (visited.Contains((from, to))) continue;
                var nodeIds = new List<string>();
                var wallIds = new List<string>();
                var cur = (From: from, To: to);
                do
                {
                    visited.Add(cur);
                    nodeIds.Add(cur.From);
                    var list = outgoing[cur.To];
                    var back = list.FindIndex(e => e.To == cur.From);
                    wallIds.Add(list[back].WallId);
                    var next = list[(back - 1 + list.Count) % list.Count];
                    cur = (cur.To, next.To);
                } while (cur != (from, to));

                var points = nodeIds.Select(id => pos[id]).ToList();
                faces.Add(new Face(nodeIds, wallIds, points.Select(p => p.ToPointD()).ToArray(), Polygons.SignedArea2(points)));
            }
        }
        return faces;

        void Add(string from, string to, string wallId)
        {
            if (!outgoing.TryGetValue(from, out var list)) outgoing[from] = list = new();
            var d = pos[to] - pos[from];
            list.Add((to, wallId, Math.Atan2(d.Y, d.X)));
        }
    }

    private static PointD[] Triangulate(CPathsD floor)
    {
        if (Clipper.Triangulate(floor, 2, out var triangles, true) != TriangulateResult.success) return [];
        return triangles.SelectMany(t => t.Select(p => new PointD(p.x, p.y))).ToArray();
    }

    private static CPathD ToPath(PointD[] polygon) => new(polygon.Select(p => new CPointD(p.X, p.Y)));
    private static PointD[] FromPath(CPathD path) => path.Select(p => new PointD(p.x, p.y)).ToArray();
}
