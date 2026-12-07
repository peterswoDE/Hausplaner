using Hausplaner.Core.Commands;
using Hausplaner.Core.Geometry;
using Hausplaner.Core.Meshing;
using Hausplaner.Core.Model;
using Hausplaner.Core.Serialization;

namespace Hausplaner.Core.Tests.Geometry;

public class RoofTests
{
    private static Plan House(int width = 10000, int depth = 8000)
    {
        var plan = new Plan();
        plan.Stack.Execute(new AddRectangleCommand(plan.Project, plan.Level.Id, new Point2(0, 0), new Point2(width, depth), 240, true));
        return plan;
    }

    private static string AddRoof(Plan plan, RoofKind kind, int pitch = 45, int overhang = 500, int width = 10000, int depth = 8000)
    {
        var command = new AddRoofCommand(plan.Project, plan.Level.Id, new Point2(0, 0), new Point2(width, depth), kind, pitch, overhang);
        Assert.True(plan.Stack.Execute(command));
        return command.RoofId!;
    }

    private static RoofGeometry Geometry(Plan plan) => RoofLayout.Compute(plan.Level.Roofs.Single(), plan.Level);

    [Fact]
    public void Gable_RidgeAlongLongerSide_HeightsFromEaves()
    {
        var plan = House();
        AddRoof(plan, RoofKind.Gable);
        var g = Geometry(plan);
        Assert.False(g.Roof.RidgeAlongY);
        Assert.Equal(2, g.Planes.Count);
        Assert.Single(g.Lines);
        Assert.Equal(2500, g.EaveMm);
        Assert.Equal(2500, g.UndersideAt(new PointD(5000, 0)), 6);
        Assert.Equal(6500, g.UndersideAt(new PointD(3000, 4000)), 6);  // 45°: rises 4 m over 4 m
        Assert.Equal(2000, g.UndersideAt(new PointD(3000, -500)), 6); // overhang
        Assert.Equal(6500, g.RidgeMm, 6);
        Assert.Equal(6500 + 250 * Math.Sqrt(2), g.TopMm, 3);
        Assert.Equal(new PointD(-500, -500), g.Outline[0]);
        Assert.Equal(new PointD(10500, 8500), g.Outline[2]);
    }

    [Fact]
    public void Gable_Breaks_AtRidgeAndEdges()
    {
        var plan = House();
        AddRoof(plan, RoofKind.Gable);
        var breaks = Geometry(plan).Breaks(new PointD(0, -1000), new PointD(0, 9000));
        Assert.Equal([0.05, 0.5, 0.95], breaks.Select(t => Math.Round(t, 6)));
    }

    [Fact]
    public void Hip_OnSquare_IsAPyramid()
    {
        var plan = House(8000, 8000);
        AddRoof(plan, RoofKind.Hip, overhang: 0, width: 8000, depth: 8000);
        var g = Geometry(plan);
        Assert.Equal(4, g.Planes.Count);
        Assert.Equal(4, g.Lines.Count); // no ridge, four hips
        Assert.Equal(6500, g.UndersideAt(new PointD(4000, 4000)), 6);
        Assert.Equal(2500, g.UndersideAt(new PointD(0, 4000)), 6);
        Assert.Equal(64_000_000, g.Planes.Sum(p => Math.Abs(Polygons.SignedArea(p.Region))), 0);
    }

    [Fact]
    public void Hip_OnRectangle_HasRidgeAndCoversOutline()
    {
        var plan = House();
        AddRoof(plan, RoofKind.Hip);
        var g = Geometry(plan);
        Assert.Equal(5, g.Lines.Count);
        Assert.Equal(11000.0 * 9000, g.Planes.Sum(p => Math.Abs(Polygons.SignedArea(p.Region))), 0);
        Assert.Equal(6500, g.RidgeMm, 6);
        Assert.Equal(2500, g.UndersideAt(new PointD(0, 4000)), 6); // the gable end is an eave too
    }

    [Fact]
    public void Shed_RisesAwayFromLowSide_AndFlips()
    {
        var plan = House();
        var id = AddRoof(plan, RoofKind.Shed, pitch: 10);
        var g = Geometry(plan);
        Assert.Single(g.Planes);
        Assert.Equal(2500, g.UndersideAt(new PointD(0, 0)), 6);
        Assert.Equal(2500 + 8000 * Math.Tan(10 * Math.PI / 180), g.UndersideAt(new PointD(0, 8000)), 6);

        var roof = plan.Level.FindRoof(id)!;
        Assert.True(plan.Stack.Execute(new SetRoofCommand(plan.Project, plan.Level.Id, roof with { Flip = true }, "x")));
        Assert.Equal(2500, Geometry(plan).UndersideAt(new PointD(0, 8000)), 6);
    }

    [Fact]
    public void Flat_IsLevelWithKneeWall()
    {
        var plan = House();
        var id = AddRoof(plan, RoofKind.Flat);
        Assert.Equal(2500, Geometry(plan).UndersideAt(new PointD(5000, 4000)), 6);
        Assert.Equal(300, Geometry(plan).ThicknessMm, 6);
        var roof = plan.Level.FindRoof(id)!;
        plan.Stack.Execute(new SetRoofCommand(plan.Project, plan.Level.Id, roof with { KneeWall = 800 }, "x"));
        Assert.Equal(3300, Geometry(plan).UndersideAt(new PointD(5000, 4000)), 6);
    }

    [Fact]
    public void AddRoof_MarksOnlyEaveWalls_UndoRestores()
    {
        var plan = House();
        plan.Wall(6000, 0, 6000, 8000, 115); // interior wall touching two eaves
        AddRoof(plan, RoofKind.Gable);
        Assert.Equal(6, plan.Level.Walls.Count(w => w.ToRoof)); // the outer walls, split at the interior wall
        Assert.False(plan.Level.Walls.Single(w => w.Thickness == 115).ToRoof);

        plan.Stack.Undo();
        Assert.Empty(plan.Level.Roofs);
        Assert.DoesNotContain(plan.Level.Walls, w => w.ToRoof);
        plan.Stack.Redo();
        Assert.Single(plan.Level.Roofs);
    }

    [Fact]
    public void Validation_RejectsTinyRoofAndBadPitch()
    {
        var plan = House();
        Assert.False(plan.Stack.Execute(new AddRoofCommand(plan.Project, plan.Level.Id, new Point2(0, 0), new Point2(500, 8000), RoofKind.Gable)));
        Assert.False(plan.Stack.Execute(new AddRoofCommand(plan.Project, plan.Level.Id, new Point2(0, 0), new Point2(5000, 8000), RoofKind.Gable, pitch: 80)));
        Assert.True(plan.Stack.Execute(new AddRoofCommand(plan.Project, plan.Level.Id, new Point2(0, 0), new Point2(5000, 8000), RoofKind.Flat, pitch: 0)));
        var roof = plan.Level.Roofs.Single();
        Assert.False(plan.Stack.Execute(new SetRoofCommand(plan.Project, plan.Level.Id, roof with { Kind = RoofKind.Gable }, "x")));
    }

    [Fact]
    public void DeleteElements_RemovesRoof()
    {
        var plan = House();
        var id = AddRoof(plan, RoofKind.Gable);
        Assert.True(plan.Stack.Execute(new DeleteElementsCommand(plan.Project, plan.Level.Id, [], [], roofIds: [id])));
        Assert.Empty(plan.Level.Roofs);
    }

    [Fact]
    public void SetWallToRoof_TogglesFlag()
    {
        var plan = House();
        var wall = plan.Level.Walls[0];
        Assert.True(plan.Stack.Execute(new SetWallToRoofCommand(plan.Project, plan.Level.Id, [wall.Id], true)));
        Assert.True(plan.Level.GetWall(wall.Id).ToRoof);
        plan.Stack.Undo();
        Assert.False(plan.Level.GetWall(wall.Id).ToRoof);
    }

    [Fact]
    public void Split_PartsUnderPlanesAndRest()
    {
        var plan = House();
        AddRoof(plan, RoofKind.Gable, overhang: 0);
        var g = Geometry(plan);
        PointD[] square = [new(-1000, 3000), new(1000, 3000), new(1000, 5000), new(-1000, 5000)];
        var (covered, uncovered) = RoofLayout.Split(square, [g]);
        Assert.Equal(2, covered.Count); // both sides of the ridge
        Assert.Equal(2_000_000, covered.Sum(c => TriangleArea(c.Triangles)), 0);
        Assert.Equal(2_000_000, TriangleArea(uncovered), 0);
    }

    private static double TriangleArea(PointD[] t)
    {
        double sum = 0;
        for (var i = 0; i + 2 < t.Length; i += 3) sum += Math.Abs(PointD.Cross(t[i + 1] - t[i], t[i + 2] - t[i])) / 2;
        return sum;
    }

    [Fact]
    public void Mesh_GableWallReachesRidge_EaveWallFollowsUnderside_RoofOnTop()
    {
        var plan = House();
        plan.Wall(6000, 0, 6000, 8000, 115);
        AddRoof(plan, RoofKind.Gable);
        var meshes = LevelMesher.Build(plan.Level);
        float MaxY(MeshData m) => m.Positions.Max(p => p.Y);

        var gable = plan.Level.Walls.Single(w => plan.Level.GetNode(w.A).X == 0 && plan.Level.GetNode(w.B).X == 0);
        var gableMesh = meshes.Single(m => m.Name == $"EG_Wand_{gable.Id}");
        Assert.Equal(6.5f, MaxY(gableMesh), 3);
        AssertWellFormed(gableMesh);

        var interior = plan.Level.Walls.Single(w => w.Thickness == 115);
        Assert.Equal(2.5f, MaxY(meshes.Single(m => m.Name == $"EG_Wand_{interior.Id}")), 3);

        var eave = plan.Level.Walls.First(w => plan.Level.GetNode(w.A).Y == 0 && plan.Level.GetNode(w.B).Y == 0);
        Assert.Equal(2.62f, MaxY(meshes.Single(m => m.Name == $"EG_Wand_{eave.Id}")), 3); // inner face, 120 mm into the roof

        var roofMeshes = RoofMesher.Build(plan.Level, Geometry(plan));
        Assert.Equal(2, roofMeshes.Count);
        Assert.Equal((float)((6500 + 250 * Math.Sqrt(2)) / 1000), MaxY(roofMeshes[0]), 3);
        Assert.Equal(MaterialKeys.Roof, roofMeshes[0].MaterialKey);
        foreach (var m in roofMeshes) AssertWellFormed(m);
        Assert.All(roofMeshes[0].Normals, n => Assert.True(n.Y > 0));
    }

    [Fact]
    public void Mesh_WindowInGable_IsCutBelowTheRoof()
    {
        var plan = House();
        AddRoof(plan, RoofKind.Gable);
        var gable = plan.Level.Walls.Single(w => plan.Level.GetNode(w.A).X == 0 && plan.Level.GetNode(w.B).X == 0);
        Assert.True(plan.Stack.Execute(new AddOpeningCommand(plan.Project, plan.Level.Id, gable.Id, OpeningKind.Window, 4000, 1000, 1000, 3500)));
        var mesh = LevelMesher.Build(plan.Level).Single(m => m.Name == $"EG_Wand_{gable.Id}");
        AssertWellFormed(mesh);
        Assert.Equal(6.5f, mesh.Positions.Max(p => p.Y), 3);
    }

    [Fact]
    public void Serializer_RoundTripsRoofsAndToRoof()
    {
        var plan = House();
        var id = AddRoof(plan, RoofKind.Shed, pitch: 12);
        var roof = plan.Level.FindRoof(id)!;
        plan.Stack.Execute(new SetRoofCommand(plan.Project, plan.Level.Id, roof with { Flip = true, KneeWall = 400 }, "x"));
        var json = ProjectSerializer.Serialize(plan.Project);
        Assert.Contains("\"roofs\"", json);
        Assert.Contains("\"toRoof\": true", json);
        var loaded = ProjectSerializer.Deserialize(json);
        Assert.Equal(plan.Level.Roofs.Single(), loaded.Levels[0].Roofs.Single());
        Assert.Equal(plan.Level.Walls.Count(w => w.ToRoof), loaded.Levels[0].Walls.Count(w => w.ToRoof));
    }

    [Fact]
    public void Serializer_RejectsInvalidRoof()
    {
        var plan = House();
        AddRoof(plan, RoofKind.Gable);
        var json = ProjectSerializer.Serialize(plan.Project).Replace("\"pitch\": 45", "\"pitch\": 89");
        Assert.Throws<ProjectFormatException>(() => ProjectSerializer.Deserialize(json));
    }

    private static void AssertWellFormed(MeshData mesh)
    {
        Assert.Equal(0, mesh.Indices.Length % 3);
        Assert.All(mesh.Normals, n => Assert.Equal(1f, n.Length, 3));
        for (var i = 0; i < mesh.Indices.Length; i += 3)
        {
            var (a, b, c) = (mesh.Positions[mesh.Indices[i]], mesh.Positions[mesh.Indices[i + 1]], mesh.Positions[mesh.Indices[i + 2]]);
            Assert.True(Vec3.Dot(Vec3.Cross(b - a, c - a), mesh.Normals[mesh.Indices[i]]) > 0, $"{mesh.Name}: triangle {i / 3} wound against its normal");
        }
    }
}
