using Hausplaner.Core.Commands;
using Hausplaner.Core.Geometry;
using Hausplaner.Core.Model;
using Hausplaner.Core.Serialization;

namespace Hausplaner.Core.Tests.Serialization;

public class ProjectSerializerTests
{
    private static string TestData(string file) => Path.Combine(AppContext.BaseDirectory, "TestData", file);

    [Fact]
    public void V1Example_FromDocs_Loads()
    {
        var project = ProjectSerializer.LoadFromFile(TestData("v1-example.hausplan"));

        Assert.Equal("Mein Haus", project.Name);
        Assert.Equal(new ProjectSettings(180, 280, 100), project.Settings);
        var level = Assert.Single(project.Levels);
        Assert.Equal(4, level.Walls.Count);
        Assert.Equal(2700, level.FindWall("w4")!.Height);
        Assert.Equal(new Opening("o1", "w1", OpeningKind.Door, 2000, 885, 2010), level.Openings.Single());
        var zone = level.FloorZones.Single();
        Assert.Equal(170, zone.HeightOffset);
        Assert.Equal(EdgeStyle.Steps, zone.EdgeStyle);
        Assert.Equal(new Point2(8000, 5000), zone.Polygon[2]);
        var room = Assert.Single(RoomDetection.Detect(level));
        Assert.Equal("Wohnzimmer", room.DisplayName);
        Assert.Equal("oak", room.Info!.FloorMaterial);
    }

    [Fact]
    public void RoundTrip_PreservesEverything_AndIsStable()
    {
        var plan = new Plan();
        plan.Rect(0, 0, 8000, 5000);
        plan.Wall(3000, 0, 3000, 5000, 115);
        plan.Stack.Execute(new SetRoomNameCommand(plan.Project, plan.Level.Id, new PointD(1000, 1000), "Küche"));

        var json = ProjectSerializer.Serialize(plan.Project);
        var loaded = ProjectSerializer.Deserialize(json);

        var level = loaded.Levels.Single();
        Assert.Equal(plan.Level.Nodes, level.Nodes);
        Assert.Equal(plan.Level.Walls, level.Walls);
        Assert.Equal(plan.Level.RoomInfos, level.RoomInfos);
        Assert.Equal(json, ProjectSerializer.Serialize(loaded));
        Assert.Contains("\"name\": \"Küche\"", json); // readable umlauts, camelCase
        Assert.Contains("\"formatVersion\": 1", json);
    }

    [Fact]
    public void OrphanedRoomInfos_AreDroppedOnSave()
    {
        var plan = new Plan();
        plan.Rect(0, 0, 5000, 4000);
        plan.Stack.Execute(new SetRoomNameCommand(plan.Project, plan.Level.Id, new PointD(1000, 1000), "Bad"));
        var wall = plan.Level.Walls[0];
        plan.Stack.Execute(new DeleteElementsCommand(plan.Project, plan.Level.Id, [wall.Id], []));

        var loaded = ProjectSerializer.Deserialize(ProjectSerializer.Serialize(plan.Project));

        Assert.Empty(loaded.Levels[0].RoomInfos);
        Assert.Single(plan.Level.RoomInfos); // the model itself is untouched (undo brings the room back)
    }

    [Fact]
    public void LoadedProject_IsEditable_WithFreshIds()
    {
        var project = ProjectSerializer.LoadFromFile(TestData("v1-example.hausplan"));
        var stack = new CommandStack();

        stack.Execute(new AddWallCommand(project, "l_eg", new Point2(4000, 0), new Point2(4000, 5000), 115));

        var level = project.Levels[0];
        Assert.Equal(level.Walls.Count, level.Walls.Select(w => w.Id).Distinct().Count());
        Assert.Equal(2, RoomDetection.Detect(level).Count);
    }

    [Fact]
    public void NewerFormatVersion_IsRejected()
    {
        var e = Assert.Throws<ProjectFormatException>(() =>
            ProjectSerializer.Deserialize("""{ "formatVersion": 99, "name": "x", "levels": [] }"""));
        Assert.Contains("neueren", e.Message);
    }

    [Theory]
    [InlineData("kein json")]
    [InlineData("""{ "name": "ohne Version" }""")]
    [InlineData("""{ "formatVersion": 1, "name": "x", "levels": [] }""")]
    [InlineData("""{ "formatVersion": 1, "levels": [ { "id": "l", "nodes": [ {"id":"n1","x":0,"y":0} ], "walls": [ {"id":"w1","a":"n1","b":"n9","thickness":240} ] } ] }""")]
    [InlineData("""{ "formatVersion": 1, "levels": [ { "id": "l", "nodes": [ {"id":"n1","x":0,"y":0}, {"id":"n1","x":5,"y":0} ] } ] }""")]
    [InlineData("""{ "formatVersion": 1, "levels": [ { "id": "l", "nodes": [ {"id":"n1","x":"abc","y":0} ] } ] }""")]
    public void InvalidFiles_ThrowFormatException(string json)
    {
        Assert.Throws<ProjectFormatException>(() => ProjectSerializer.Deserialize(json));
    }

    [Fact]
    public void SaveToFile_WritesUtf8WithoutBomAndLoadsBack()
    {
        var dir = Directory.CreateTempSubdirectory("hausplaner-test");
        try
        {
            var plan = new Plan();
            plan.Rect(0, 0, 4000, 3000);
            var path = Path.Combine(dir.FullName, "haus" + ProjectSerializer.FileExtension);

            ProjectSerializer.SaveToFile(plan.Project, path);

            Assert.Equal((byte)'{', File.ReadAllBytes(path)[0]);
            Assert.Equal(4, ProjectSerializer.LoadFromFile(path).Levels[0].Walls.Count);
            Assert.False(File.Exists(path + ".tmp"));
        }
        finally
        {
            dir.Delete(recursive: true);
        }
    }

    [Fact]
    public void Openings_RoundTrip_WithHingeSide()
    {
        var plan = new Plan();
        plan.Wall(0, 0, 6000, 0);
        var id = plan.Door(plan.Level.Walls[0], 2000)!;
        plan.Stack.Execute(new SetOpeningCommand(plan.Project, plan.Level.Id, id, flip: true, hingeAtB: true));

        var loaded = ProjectSerializer.Deserialize(ProjectSerializer.Serialize(plan.Project));

        Assert.Equal(plan.Level.Openings.Single(), loaded.Levels[0].Openings.Single());
    }

    [Fact]
    public void DoorStyle_RoundTrips_AndIsOnlyWrittenWhenSet()
    {
        var plan = new Plan();
        plan.Wall(0, 0, 6000, 0);
        var single = plan.Door(plan.Level.Walls[0], 1000)!;
        var id = plan.Door(plan.Level.Walls[0], 4000)!;
        Assert.True(plan.Stack.Execute(new SetOpeningCommand(plan.Project, plan.Level.Id, id, width: 1510, style: DoorStyle.Double, glazed: true)));

        var json = ProjectSerializer.Serialize(plan.Project);
        var loaded = ProjectSerializer.Deserialize(json);

        Assert.Equal(plan.Level.Openings, loaded.Levels[0].Openings);
        Assert.Equal(DoorStyle.Double, loaded.Levels[0].FindOpening(id)!.Style);
        Assert.Equal(DoorStyle.Single, loaded.Levels[0].FindOpening(single)!.Style);
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(json, "\"style\""));
        Assert.Contains("\"double\"", json);
    }

    [Fact]
    public void OpeningOnUnknownWall_IsAFormatError()
    {
        var json = ProjectSerializer.Serialize(Project.CreateNew()).Replace("\"openings\": []",
            "\"openings\": [ { \"id\": \"o1\", \"wallId\": \"w9\", \"kind\": \"door\", \"offset\": 500, \"width\": 885, \"height\": 2010 } ]");

        var ex = Assert.Throws<ProjectFormatException>(() => ProjectSerializer.Deserialize(json));
        Assert.Contains("unbekannte Wand", ex.Message);
    }

    [Fact]
    public void LevelsStairsAndLoadBearing_RoundTrip()
    {
        var plan = new Plan();
        plan.Stack.Execute(new AddRectangleCommand(plan.Project, plan.Level.Id, new(0, 0), new(6000, 5000), 240, loadBearing: true));
        plan.Stack.Execute(new AddStairCommand(plan.Project, plan.Level.Id, [new(1000, 1000), new(3000, 1000), new(3000, 3240)], 1000));
        plan.Stack.Execute(new AddLevelCommand(plan.Project));

        var loaded = ProjectSerializer.Deserialize(ProjectSerializer.Serialize(plan.Project));

        Assert.Equal(new[] { 0, 2700 }, loaded.Levels.Select(l => l.Elevation));
        Assert.All(loaded.Levels[0].Walls, w => Assert.True(w.LoadBearing));
        var stair = Assert.Single(loaded.Levels[0].Stairs);
        Assert.Equal(plan.Level.Stairs[0].Path, stair.Path);
        Assert.Equal(1000, stair.Width);
        Assert.Equal(4, loaded.Levels[1].Walls.Count);
    }

    [Fact]
    public void InvalidStair_IsAFormatError()
    {
        var json = ProjectSerializer.Serialize(Project.CreateNew()).Replace("\"stairs\": []",
            "\"stairs\": [ { \"id\": \"s1\", \"path\": [ { \"x\": 0, \"y\": 0 } ], \"width\": 1000 } ]");

        var ex = Assert.Throws<ProjectFormatException>(() => ProjectSerializer.Deserialize(json));
        Assert.Contains("Treppe", ex.Message);
    }
}
