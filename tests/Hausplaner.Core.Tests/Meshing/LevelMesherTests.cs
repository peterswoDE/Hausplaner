using Hausplaner.Core.Commands;
using Hausplaner.Core.Geometry;
using Hausplaner.Core.Meshing;
using Hausplaner.Core.Serialization;

namespace Hausplaner.Core.Tests.Meshing;

public class LevelMesherTests
{
    private static IReadOnlyList<MeshData> Build(Plan plan) => LevelMesher.Build(plan.Level);

    /// <summary>Every triangle must be counter-clockwise when seen from the side its normal points to.</summary>
    private static void AssertWellFormed(MeshData mesh)
    {
        Assert.Equal(0, mesh.Indices.Length % 3);
        Assert.Equal(mesh.Positions.Length, mesh.Normals.Length);
        Assert.Equal(mesh.Positions.Length, mesh.Uvs.Length);
        Assert.All(mesh.Normals, n => Assert.Equal(1f, n.Length, 4));
        for (var i = 0; i < mesh.Indices.Length; i += 3)
        {
            var (a, b, c) = (mesh.Positions[mesh.Indices[i]], mesh.Positions[mesh.Indices[i + 1]], mesh.Positions[mesh.Indices[i + 2]]);
            var faceNormal = Vec3.Cross(b - a, c - a);
            Assert.True(Vec3.Dot(faceNormal, mesh.Normals[mesh.Indices[i]]) > 0, $"{mesh.Name}: triangle {i / 3} is wound against its normal");
        }
    }

    private static double HorizontalArea(MeshData mesh)
    {
        double sum = 0;
        for (var i = 0; i < mesh.Indices.Length; i += 3)
        {
            var (a, b, c) = (mesh.Positions[mesh.Indices[i]], mesh.Positions[mesh.Indices[i + 1]], mesh.Positions[mesh.Indices[i + 2]]);
            sum += Vec3.Cross(b - a, c - a).Length / 2;
        }
        return sum;
    }

    [Fact]
    public void SingleWall_IsABoxInMetres_WithPlanYMappedToMinusZ()
    {
        var plan = new Plan();
        plan.Wall(0, 1000, 4000, 1000, 240);

        var meshes = Build(plan);

        var wall = meshes.Single(m => m.MaterialKey == MaterialKeys.Wall);
        AssertWellFormed(wall);
        Assert.Equal(0f, wall.Positions.Min(p => p.X), 4);
        Assert.Equal(4f, wall.Positions.Max(p => p.X), 4);
        Assert.Equal(0f, wall.Positions.Min(p => p.Y), 4);
        Assert.Equal(2.5f, wall.Positions.Max(p => p.Y), 4);
        Assert.Equal(-1.12f, wall.Positions.Min(p => p.Z), 4);
        Assert.Equal(-0.88f, wall.Positions.Max(p => p.Z), 4);
        Assert.Equal(8, wall.TriangleCount); // four sides

        var cut = meshes.Single(m => m.MaterialKey == MaterialKeys.WallCut);
        AssertWellFormed(cut);
        Assert.All(cut.Positions, p => Assert.Equal(2.5f, p.Y, 4));
        Assert.Equal(4 * 0.24, HorizontalArea(cut), 4);
        Assert.Equal($"{plan.Level.Name}_Wand_{plan.Level.Walls[0].Id}", wall.Name);
    }

    [Fact]
    public void WallHeightOverride_AndLevelElevation_AreApplied()
    {
        var plan = new Plan();
        plan.Wall(0, 0, 3000, 0);
        // Elevation/height are not editable yet; set them through a loaded file.
        var json = ProjectSerializer.Serialize(plan.Project)
            .Replace("\"elevation\": 0", "\"elevation\": 2700")
            .Replace("\"thickness\": 240", "\"thickness\": 240, \"height\": 1000");
        var level = ProjectSerializer.Deserialize(json).Levels[0];

        var wall = LevelMesher.Build(level).Single(m => m.MaterialKey == MaterialKeys.Wall);

        Assert.Equal(2.7f, wall.Positions.Min(p => p.Y), 4);
        Assert.Equal(3.7f, wall.Positions.Max(p => p.Y), 4);
    }

    [Fact]
    public void Room_GetsFloorOnNetArea_FacingUp()
    {
        var plan = new Plan();
        plan.Rect(0, 0, 5000, 4000);

        var floor = Build(plan).Single(m => m.MaterialKey == MaterialKeys.Floor);

        AssertWellFormed(floor);
        Assert.All(floor.Normals, n => Assert.Equal(new Vec3(0, 1, 0), n));
        Assert.All(floor.Positions, p => Assert.Equal(0f, p.Y));
        Assert.Equal(4.76 * 3.76, HorizontalArea(floor), 3);
        Assert.InRange(floor.Positions.Min(p => p.X), 0.119f, 0.121f);
        Assert.InRange(floor.Positions.Max(p => p.Z), -0.121f, -0.119f);
    }

    [Fact]
    public void NamedRoom_UsesNameAndFloorMaterial()
    {
        var plan = new Plan();
        plan.Rect(0, 0, 5000, 4000);
        plan.Stack.Execute(new SetRoomNameCommand(plan.Project, plan.Level.Id, new PointD(2000, 2000), "Bad"));

        var floor = Build(plan).Single(m => m.Name.EndsWith("_Boden"));

        Assert.Equal($"{plan.Level.Name}_Bad_Boden", floor.Name);
        Assert.Equal(MaterialKeys.Floor, floor.MaterialKey); // no floor material chosen yet
    }

    [Fact]
    public void TJunction_HasJointMesh_AndAllMeshesWellFormed()
    {
        var plan = new Plan();
        plan.Rect(0, 0, 8000, 5000);
        plan.Wall(3000, 0, 3000, 5000, 115);
        plan.Wall(3000, 2500, 8000, 2500, 115);

        var meshes = Build(plan);

        Assert.Contains(meshes, m => m.Name.EndsWith("_Wandstoesse"));
        Assert.Equal(3, meshes.Count(m => m.Name.EndsWith("_Boden")));
        Assert.All(meshes, AssertWellFormed);
    }

    [Fact]
    public void SlantedWalls_AreWellFormed()
    {
        var plan = new Plan();
        plan.Wall(0, 0, 5000, 0);
        plan.Wall(5000, 0, 2500, 4000);
        plan.Wall(2500, 4000, 0, 0);

        Assert.All(Build(plan), AssertWellFormed);
    }

    [Fact]
    public void EmptyLevel_HasNoMeshes()
    {
        Assert.Empty(Build(new Plan()));
    }

    [Fact]
    public void SittingPit_FloorAtStepHeights_RisersFaceIntoThePit()
    {
        var plan = new Plan();
        plan.Rect(0, 0, 8000, 5000, 200);
        plan.Zone(2500, 1000, 5500, 4000, -450);

        var floor = Build(plan).Single(m => m.MaterialKey == MaterialKeys.Floor);

        AssertWellFormed(floor);
        Assert.Equal(new[] { -0.45f, -0.3f, -0.15f, 0f }, floor.Positions.Select(p => MathF.Round(p.Y, 3)).Distinct().Order());
        var center = new Vec3(4, 0, -2.5f);
        for (var i = 0; i < floor.Positions.Length; i++)
        {
            var n = floor.Normals[i];
            if (n.Y != 0) continue; // horizontal
            var toCenter = center - floor.Positions[i];
            Assert.True(Vec3.Dot(n, new Vec3(toCenter.X, 0, toCenter.Z)) > 0, "riser must face the pit");
        }
        Assert.Equal(7.8 * 4.8, HorizontalArea(floor) - RiserArea(floor), 3);
    }

    [Fact]
    public void Podest_RisersFaceOutward_ZoneMaterialGetsOwnMesh()
    {
        var plan = new Plan();
        plan.Rect(0, 0, 8000, 5000, 200);
        var id = plan.Zone(3000, 2000, 5000, 3000, 170);
        plan.Stack.Execute(new SetFloorZoneCommand(plan.Project, plan.Level.Id, id, material: "carpet"));

        var meshes = Build(plan);

        var podest = meshes.Single(m => m.MaterialKey == "carpet");
        AssertWellFormed(podest);
        Assert.All(podest.Positions, p => Assert.Equal(0.17f, p.Y, 4));
        Assert.EndsWith($"_Boden_{id}", podest.Name);
        var floor = meshes.Single(m => m.MaterialKey == MaterialKeys.Floor);
        AssertWellFormed(floor);
        Assert.Equal(2 * (2 + 1) * 0.17, RiserArea(floor), 4);
        for (var i = 0; i < floor.Positions.Length; i++)
        {
            var n = floor.Normals[i];
            if (n.Y != 0) continue;
            var fromCenter = floor.Positions[i] - new Vec3(4, 0, -2.5f);
            Assert.True(Vec3.Dot(n, fromCenter) > 0, "riser must face away from the podest");
        }
    }

    [Fact]
    public void Ground_HasTheHouseCutOut()
    {
        var plan = new Plan();
        plan.Rect(0, 0, 8000, 5000, 200);

        var ground = GroundMesher.Build(plan.Level, halfSizeMm: 20_000);

        AssertWellFormed(ground);
        Assert.All(ground.Positions, p => Assert.Equal(-0.01f, p.Y, 4));
        Assert.Equal(40.0 * 40 - 8.2 * 5.2, HorizontalArea(ground), 2);
    }

    private static double RiserArea(MeshData mesh)
    {
        double sum = 0;
        for (var i = 0; i < mesh.Indices.Length; i += 3)
        {
            if (mesh.Normals[mesh.Indices[i]].Y != 0) continue;
            var (a, b, c) = (mesh.Positions[mesh.Indices[i]], mesh.Positions[mesh.Indices[i + 1]], mesh.Positions[mesh.Indices[i + 2]]);
            sum += Vec3.Cross(b - a, c - a).Length / 2;
        }
        return sum;
    }
}
