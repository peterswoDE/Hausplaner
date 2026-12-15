using Hausplaner.Core.Commands;
using Hausplaner.Core.Geometry;
using Hausplaner.Core.Meshing;
using Hausplaner.Core.Model;
using Hausplaner.Core.Serialization;

namespace Hausplaner.Core.Tests.Commands;

public class MaterialCommandTests
{
    [Fact]
    public void RoomFloorMaterial_IsSetOnAnUnnamedRoom_UsedByTheMesh_AndSaved()
    {
        var plan = new Plan();
        plan.Rect(0, 0, 4000, 3000);
        Assert.True(plan.Stack.Execute(new SetRoomFloorMaterialCommand(plan.Project, plan.Level.Id, new PointD(2000, 1500), "tile")));

        var room = RoomDetection.Detect(plan.Level).Single();
        Assert.Equal("tile", room.Info!.FloorMaterial);
        Assert.Equal("Raum", room.DisplayName);
        Assert.Contains(LevelMesher.Build(plan.Level, plan.Project.Settings), m => m.MaterialKey == "tile");

        var loaded = ProjectSerializer.Deserialize(ProjectSerializer.Serialize(plan.Project));
        Assert.Equal("tile", loaded.Levels[0].RoomInfos.Single().FloorMaterial);

        // Back to the default: stored as null.
        Assert.True(plan.Stack.Execute(new SetRoomFloorMaterialCommand(plan.Project, plan.Level.Id, new PointD(2000, 1500), MaterialCatalog.DefaultFloor)));
        Assert.Null(plan.Level.RoomInfos.Single().FloorMaterial);
        plan.Stack.Undo();
        Assert.Equal("tile", plan.Level.RoomInfos.Single().FloorMaterial);
    }

    [Fact]
    public void WallMaterial_SurvivesSplitsAndSaving_AndBlocksJoiningDifferentWalls()
    {
        var plan = new Plan();
        plan.Wall(0, 0, 6000, 0);
        var id = plan.Level.Walls.Single().Id;
        Assert.True(plan.Stack.Execute(new SetWallMaterialCommand(plan.Project, plan.Level.Id, [id], "brick")));
        Assert.False(plan.Stack.Execute(new SetWallMaterialCommand(plan.Project, plan.Level.Id, [id], "brick")));
        Assert.Contains(LevelMesher.Build(plan.Level, plan.Project.Settings), m => m.MaterialKey == "brick");

        // A T-wall splits it; both pieces keep the material, and deleting the T-wall joins them again.
        plan.Wall(3000, 0, 3000, 3000);
        Assert.Equal(2, plan.Level.Walls.Count(w => w.Material == "brick"));
        var t = plan.Level.Walls.Single(w => w.Material is null).Id;
        Assert.True(plan.Stack.Execute(new DeleteElementsCommand(plan.Project, plan.Level.Id, [t], [])));
        Assert.Equal("brick", plan.Level.Walls.Single().Material);

        var loaded = ProjectSerializer.Deserialize(ProjectSerializer.Serialize(plan.Project));
        Assert.Equal("brick", loaded.Levels[0].Walls.Single().Material);
    }

    [Fact]
    public void Catalog_KeysAreUnique_AndContainTheDefaults()
    {
        Assert.Equal(MaterialCatalog.Floors.Count, MaterialCatalog.Floors.Select(m => m.Key).Distinct().Count());
        Assert.Equal(MaterialCatalog.Walls.Count, MaterialCatalog.Walls.Select(m => m.Key).Distinct().Count());
        Assert.True(MaterialCatalog.IsFloor(MaterialCatalog.DefaultFloor));
        Assert.True(MaterialCatalog.IsWall(MaterialCatalog.DefaultWall));
        Assert.Empty(MaterialCatalog.Floors.Select(m => m.Key).Intersect(MaterialCatalog.Walls.Select(m => m.Key)));
    }
}
