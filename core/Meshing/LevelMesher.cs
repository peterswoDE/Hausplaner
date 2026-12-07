using Hausplaner.Core.Geometry;
using Hausplaner.Core.Model;

namespace Hausplaner.Core.Meshing;

/// <summary>
/// Builds the 3D meshes of one level (docs/02-architektur.md → 3D aktualisieren): one mesh per wall (sides),
/// the wall joints, the dark wall cut on top, and one floor per room on the room's net floor area
/// (no floor under walls). Heights are relative to the level's elevation.
/// </summary>
public static class LevelMesher
{
    public static IReadOnlyList<MeshData> Build(Level level, WallFootprint? footprint = null, IReadOnlyList<Room>? rooms = null)
    {
        footprint ??= WallOutlines.Compute(level);
        rooms ??= RoomDetection.Detect(level, footprint);
        var baseMm = (double)level.Elevation;
        var result = new List<MeshData>();
        var cut = new MeshBuilder($"{level.Name}_Wandoberkante", MaterialKeys.WallCut);

        foreach (var wall in level.Walls)
        {
            if (!footprint.Walls.TryGetValue(wall.Id, out var polygon)) continue;
            var mesh = new MeshBuilder($"{level.Name}_Wand_{wall.Id}", MaterialKeys.Wall);
            mesh.Prism(polygon, baseMm, baseMm + (wall.Height ?? level.WallHeight), cut);
            result.Add(mesh.Build());
        }

        var joints = new MeshBuilder($"{level.Name}_Wandstoesse", MaterialKeys.Wall);
        foreach (var (nodeId, hub) in footprint.Hubs)
        {
            // A joint is as high as its highest wall.
            var height = level.WallsAt(nodeId).Max(w => w.Height ?? level.WallHeight);
            joints.Prism(hub, baseMm, baseMm + height, cut);
        }
        if (!joints.IsEmpty) result.Add(joints.Build());
        if (!cut.IsEmpty) result.Add(cut.Build());

        var unnamed = 0;
        foreach (var room in rooms)
        {
            var name = room.Info is { Name.Length: > 0 } info ? info.Name : $"Raum{++unnamed}";
            var floor = new MeshBuilder($"{level.Name}_{name}_Boden", room.Info?.FloorMaterial ?? MaterialKeys.Floor);
            floor.HorizontalTriangles(room.FloorTriangles, baseMm);
            if (!floor.IsEmpty) result.Add(floor.Build());
        }
        return result;
    }
}
