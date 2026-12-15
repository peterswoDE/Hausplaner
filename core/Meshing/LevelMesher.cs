using Hausplaner.Core.Geometry;
using Hausplaner.Core.Model;

namespace Hausplaner.Core.Meshing;

/// <summary>
/// Builds the 3D meshes of one level (docs/02-architektur.md → 3D aktualisieren): one mesh per wall (sides),
/// the wall joints, the dark wall cut on top, cut-outs with reveals and simple frames for openings, and per room its floor regions at their heights (floor zones and steps,
/// docs/03-datenmodell.md → Bodenzonen) with the risers between them; no floor under walls.
/// Zones with their own material get a separate mesh. Heights are relative to the level's elevation.
/// </summary>
public static class LevelMesher
{
    /// <param name="floorHoles">Openings in this level's floor (stairs coming up from below).</param>
    public static IReadOnlyList<MeshData> Build(Level level, ProjectSettings? settings = null, WallFootprint? footprint = null,
        IReadOnlyList<Room>? rooms = null, IReadOnlyList<RoomFloor>? floors = null, IReadOnlyList<PointD[]>? floorHoles = null)
    {
        settings ??= new ProjectSettings();
        footprint ??= WallOutlines.Compute(level);
        rooms ??= RoomDetection.Detect(level, footprint);
        floors ??= FloorLayout.ComputeAll(rooms, level, settings, floorHoles);
        var baseMm = (double)level.Elevation;
        var result = new List<MeshData>();
        var cut = new MeshBuilder($"{level.Name}_Wandoberkante", MaterialKeys.WallCut);
        var roofs = RoofLayout.ComputeAll(level);

        foreach (var wall in level.Walls)
        {
            if (!footprint.Walls.TryGetValue(wall.Id, out var polygon)) continue;
            var mesh = new MeshBuilder($"{level.Name}_Wand_{wall.Id}", wall.Material ?? MaterialKeys.Wall);
            var topMm = baseMm + (wall.Height ?? level.WallHeight);
            var openings = level.Openings.Where(o => o.WallId == wall.Id).ToList();
            var toRoof = wall.ToRoof && roofs.Count > 0;
            if (openings.Count == 0 && !toRoof)
            {
                mesh.Prism(polygon, baseMm, topMm, cut);
            }
            else
            {
                var wallTop = toRoof ? new WallTop(roofs, baseMm, topMm) : WallTop.Flat(topMm);
                var a = level.GetNode(wall.A).Position.ToPointD();
                var dir = (level.GetNode(wall.B).Position.ToPointD() - a).Normalized();
                double TopAt(Opening o) => wallTop.At(a + dir * o.Offset);
                var holes = openings.Select(o => (
                    U0: o.Offset - o.Width / 2.0, U1: o.Offset + o.Width / 2.0,
                    V0: baseMm + o.SillHeight, V1: Math.Min(baseMm + o.Top, TopAt(o)))).ToList();
                mesh.WallWithHoles(polygon, baseMm, wallTop, cut, a + dir.Left * wall.CenterOffset, dir, wall.Thickness, holes);
                foreach (var o in openings) result.AddRange(OpeningMesher.Build(level, o, baseMm, TopAt(o)));
            }
            result.Add(mesh.Build());
        }

        var joints = new MeshBuilder($"{level.Name}_Wandstoesse", MaterialKeys.Wall);
        foreach (var (nodeId, hub) in footprint.Hubs)
        {
            // A joint is as high as its highest wall.
            var height = level.WallsAt(nodeId).Max(w => w.Height ?? level.WallHeight);
            if (roofs.Count > 0 && level.WallsAt(nodeId).Any(w => w.ToRoof))
                joints.WallWithHoles(hub, baseMm, new WallTop(roofs, baseMm, baseMm + height), cut, hub[0], new PointD(1, 0), 0, []);
            else
                joints.Prism(hub, baseMm, baseMm + height, cut);
        }
        if (!joints.IsEmpty) result.Add(joints.Build());
        if (!cut.IsEmpty) result.Add(cut.Build());

        foreach (var stair in level.Stairs) result.Add(StairMesher.Build(level, StairLayout.Compute(stair, level, settings)));

        var unnamed = 0;
        foreach (var floor in floors)
        {
            var room = floor.Room;
            var name = room.Info is { Name.Length: > 0 } info ? info.Name : $"Raum{++unnamed}";
            var roomMaterial = room.Info?.FloorMaterial ?? MaterialKeys.Floor;
            var main = new MeshBuilder($"{level.Name}_{name}_Boden", roomMaterial);
            var own = new Dictionary<string, MeshBuilder>(); // zone id → mesh for zones with their own material
            foreach (var region in floor.Regions)
            {
                var mesh = main;
                if (region.Material is { Length: > 0 } material && material != roomMaterial && region.ZoneId is { } zoneId
                    && !own.TryGetValue(zoneId, out mesh!))
                    own[zoneId] = mesh = new MeshBuilder($"{level.Name}_{name}_Boden_{zoneId}", material);
                mesh.HorizontalTriangles(region.Triangles, baseMm + region.Height);
            }
            foreach (var riser in floor.Risers) main.Riser(riser, baseMm);
            if (!main.IsEmpty) result.Add(main.Build());
            result.AddRange(own.Values.Where(m => !m.IsEmpty).Select(m => m.Build()));
        }
        return result;
    }
}
