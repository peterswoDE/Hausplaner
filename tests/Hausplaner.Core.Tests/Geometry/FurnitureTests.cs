using Hausplaner.Core.Commands;
using Hausplaner.Core.Geometry;
using Hausplaner.Core.Meshing;
using Hausplaner.Core.Model;
using Hausplaner.Core.Serialization;

namespace Hausplaner.Core.Tests.Geometry;

public class FurnitureTests
{
    private static Plan Room()
    {
        var plan = new Plan();
        plan.Stack.Execute(new AddRectangleCommand(plan.Project, plan.Level.Id, new Point2(0, 0), new Point2(6000, 4000), 240));
        return plan;
    }

    private static string Add(Plan plan, string type, int x, int y, int rotation = 0, int w = 2200, int d = 950, int h = 850)
    {
        var command = new AddFurnitureCommand(plan.Project, plan.Level.Id, type, new Point2(x, y), rotation, w, d, h);
        Assert.True(plan.Stack.Execute(command));
        return command.FurnitureId!;
    }

    [Fact]
    public void Footprint_RotatesAroundCentre()
    {
        var f = new Furniture("m1", "sofa", new Point2(1000, 1000), 90, 2000, 1000, 800);
        var fp = FurniturePlacement.Footprint(f);
        // 90°: width now along Y, back (+y local) points to −X.
        Assert.Equal(1500, fp.Max(p => p.X), 6);
        Assert.Equal(500, fp.Min(p => p.X), 6);
        Assert.Equal(2000, fp.Max(p => p.Y), 6);
        Assert.Equal(0, fp.Min(p => p.Y), 6);
        Assert.Equal(2_000_000, Polygons.SignedArea(fp), 0); // counter-clockwise, 2 m²
        Assert.True(FurniturePlacement.Contains(f, new PointD(1000, 1800)));
        Assert.False(FurniturePlacement.Contains(f, new PointD(1800, 1000)));
    }

    [Theory]
    [InlineData(3000, 400, 3000, 120 + 475)]   // south wall
    [InlineData(5500, 2000, 6000 - 120 - 475, 2000)] // east wall
    public void SnapToWall_PutsBackAgainstWallFace(int px, int py, int cx, int cy)
    {
        var plan = Room();
        var snap = FurniturePlacement.SnapToWall(WallOutlines.Compute(plan.Level), new PointD(px, py), 950);
        Assert.NotNull(snap);
        Assert.Equal(new Point2(cx, cy), snap.Value.Centre);
        var f = new Furniture("m", "sofa", snap.Value.Centre, snap.Value.Rotation, 2200, 950, 850);
        var back = FurniturePlacement.ToPlan(f.Position.ToPointD(), f.Rotation, 0, 475);
        // The back edge lies on the wall's inner face.
        var touches = Math.Abs(back.Y - 120) < 1 || Math.Abs(back.X - 5880) < 1;
        Assert.True(touches, $"back at {back}");
    }

    [Fact]
    public void SnapToWall_FarFromWalls_IsNull()
    {
        var plan = Room();
        Assert.Null(FurniturePlacement.SnapToWall(WallOutlines.Compute(plan.Level), new PointD(3000, 2000), 950));
    }

    [Fact]
    public void Commands_AddMoveRotateDelete_WithUndo()
    {
        var plan = Room();
        var id = Add(plan, "sofa", 3000, 2000);
        var f = plan.Level.FindFurniture(id)!;
        Assert.True(plan.Stack.Execute(new SetFurnitureCommand(plan.Project, plan.Level.Id, f with { Rotation = -90, Position = new Point2(2000, 2000) }, "x")));
        Assert.Equal(270, plan.Level.FindFurniture(id)!.Rotation);
        plan.Stack.Undo();
        Assert.Equal(f, plan.Level.FindFurniture(id));
        Assert.True(plan.Stack.Execute(new DeleteElementsCommand(plan.Project, plan.Level.Id, [], [], furnitureIds: [id])));
        Assert.Empty(plan.Level.Furniture);
        plan.Stack.Undo();
        Assert.Single(plan.Level.Furniture);
    }

    [Fact]
    public void Validation_RejectsUnknownTypeAndBadSizes()
    {
        var plan = Room();
        Assert.False(plan.Stack.Execute(new AddFurnitureCommand(plan.Project, plan.Level.Id, "spaceship", new Point2(0, 0), 0, 100, 100, 100)));
        Assert.False(plan.Stack.Execute(new AddFurnitureCommand(plan.Project, plan.Level.Id, "sofa", new Point2(0, 0), 0, 0, 100, 100)));
        Assert.False(plan.Stack.Execute(new AddFurnitureCommand(plan.Project, plan.Level.Id, "glb:../evil.glb", new Point2(0, 0), 0, 100, 100, 100)));
        Assert.True(plan.Stack.Execute(new AddFurnitureCommand(plan.Project, plan.Level.Id, "glb:Lampe.glb", new Point2(0, 0), 0, 300, 300, 1600)));
        Assert.Equal("Lampe", plan.Level.Furniture.Single().DisplayName);
    }

    [Fact]
    public void Catalog_AllTypesBuildWellFormedMeshesWithinTheirBox()
    {
        var plan = Room();
        foreach (var type in FurnitureCatalog.All)
        {
            var f = new Furniture("m", type.Key, new Point2(3000, 2000), 30, type.Width, type.Depth, type.Height);
            Assert.Null(FurnitureLayout.Validate(f));
            var meshes = FurnitureMesher.Build(plan.Level, f);
            Assert.NotEmpty(meshes);
            foreach (var mesh in meshes)
            {
                Assert.All(mesh.Positions, p => Assert.InRange(p.Y, -0.001f, type.Height / 1000f + 0.01f));
                for (var i = 0; i < mesh.Indices.Length; i += 3)
                {
                    var (a, b, c) = (mesh.Positions[mesh.Indices[i]], mesh.Positions[mesh.Indices[i + 1]], mesh.Positions[mesh.Indices[i + 2]]);
                    Assert.True(Vec3.Dot(Vec3.Cross(b - a, c - a), mesh.Normals[mesh.Indices[i]]) > 0, $"{mesh.Name} triangle {i / 3}");
                }
            }
            // Every box lies inside the footprint.
            var fp = FurniturePlacement.Footprint(f);
            foreach (var outline in FurnitureMesher.PlanOutlines(f))
                Assert.All(outline, p => Assert.True(Polygons.Contains(fp, p) || fp.Any(q => PointD.Distance(p, q) < 1)
                    || Enumerable.Range(0, 4).Any(k => SegmentMath.DistanceToSegment(p, fp[k], fp[(k + 1) % 4]) < 1), $"{type.Key} outside"));
            // Small sizes stay valid too.
            Assert.NotEmpty(FurnitureMesher.Build(plan.Level, f with { Width = 300, Depth = 300, Height = 300 }));
        }
    }

    [Fact]
    public void Mesh_StandsOnPodest()
    {
        var plan = Room();
        var f = new Furniture("m", "coffee_table", new Point2(3000, 2000), 0, 1100, 600, 420);
        var meshes = FurnitureMesher.Build(plan.Level, f, floorMm: 170);
        Assert.Equal(0.17f, meshes.Min(m => m.Positions.Min(p => p.Y)), 4);
        Assert.Equal(0.59f, meshes.Max(m => m.Positions.Max(p => p.Y)), 4);
    }

    [Fact]
    public void FloorHeightAt_ReadsZone()
    {
        var plan = Room();
        plan.Stack.Execute(new AddFloorZoneCommand(plan.Project, plan.Level.Id, [new(1000, 1000), new(3000, 1000), new(3000, 3000), new(1000, 3000)], 170));
        var floors = FloorLayout.ComputeAll(RoomDetection.Detect(plan.Level), plan.Level, plan.Project.Settings);
        Assert.Equal(170, FurnitureLayout.FloorHeightAt(floors, new PointD(2000, 2000)));
        Assert.Equal(0, FurnitureLayout.FloorHeightAt(floors, new PointD(5000, 2000)));
    }

    [Fact]
    public void Serializer_RoundTripsFurniture_AndRejectsInvalid()
    {
        var plan = Room();
        Add(plan, "double_bed", 3000, 2000, 180, 1800, 2100, 900);
        Add(plan, "glb:Mein Sessel.glb", 1000, 1000);
        var json = ProjectSerializer.Serialize(plan.Project);
        Assert.Contains("\"furniture\"", json);
        var loaded = ProjectSerializer.Deserialize(json);
        Assert.Equal(plan.Level.Furniture, loaded.Levels[0].Furniture);
        Assert.Throws<ProjectFormatException>(() => ProjectSerializer.Deserialize(json.Replace("\"double_bed\"", "\"unicorn\"")));
    }
}
