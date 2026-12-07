using Hausplaner.Core.Commands;
using Hausplaner.Core.Geometry;
using Hausplaner.Core.Model;
using Hausplaner.Core.Serialization;

namespace Hausplaner.Core.Tests.Geometry;

public class PipeTests
{
    private static string Add(Plan plan, PipeKind kind, params Point2[] path)
    {
        var command = new AddPipeCommand(plan.Project, plan.Level.Id, kind, path);
        Assert.True(plan.Stack.Execute(command));
        return command.PipeId!;
    }

    [Fact]
    public void AddRunAndDownpipe_WithUndo()
    {
        var plan = new Plan();
        var run = Add(plan, PipeKind.Wastewater, new Point2(0, 0), new Point2(2000, 0), new Point2(2000, 1500));
        var riser = Add(plan, PipeKind.Wastewater, new Point2(2000, 1500));

        Assert.False(plan.Level.FindPipe(run)!.IsRiser);
        Assert.True(plan.Level.FindPipe(riser)!.IsRiser);
        plan.Stack.Undo();
        Assert.Single(plan.Level.Pipes);
        plan.Stack.Redo();
        Assert.Equal(2, plan.Level.Pipes.Count);
    }

    [Fact]
    public void Add_RejectsEmptyPathAndRepeatedPoints()
    {
        var plan = new Plan();
        Assert.False(plan.Stack.Execute(new AddPipeCommand(plan.Project, plan.Level.Id, PipeKind.Water, [])));
        Assert.False(plan.Stack.Execute(new AddPipeCommand(plan.Project, plan.Level.Id, PipeKind.Water,
            [new Point2(0, 0), new Point2(0, 0)])));
        Assert.Empty(plan.Level.Pipes);
    }

    [Fact]
    public void KindMoveAndDelete_AreUndoable()
    {
        var plan = new Plan();
        var id = Add(plan, PipeKind.Water, new Point2(0, 0), new Point2(1000, 0));

        Assert.True(plan.Stack.Execute(new SetPipeKindCommand(plan.Project, plan.Level.Id, id, PipeKind.Heating)));
        Assert.False(plan.Stack.Execute(new SetPipeKindCommand(plan.Project, plan.Level.Id, id, PipeKind.Heating)));
        Assert.True(plan.Stack.Execute(new MovePipeCommand(plan.Project, plan.Level.Id, id, new Point2(0, 500))));
        var pipe = plan.Level.FindPipe(id)!;
        Assert.Equal(PipeKind.Heating, pipe.Kind);
        Assert.Equal([new Point2(0, 500), new Point2(1000, 500)], pipe.Path);

        Assert.True(plan.Stack.Execute(new DeleteElementsCommand(plan.Project, plan.Level.Id, [], [], pipeIds: [id])));
        Assert.Empty(plan.Level.Pipes);
        plan.Stack.Undo();
        plan.Stack.Undo();
        Assert.Equal([new Point2(0, 0), new Point2(1000, 0)], plan.Level.FindPipe(id)!.Path);
    }

    [Fact]
    public void HitTest_FindsRunsAndDownpipes()
    {
        var plan = new Plan();
        var run = Add(plan, PipeKind.Electric, new Point2(0, 0), new Point2(2000, 0), new Point2(2000, 2000));
        var riser = Add(plan, PipeKind.Wastewater, new Point2(4000, 0));

        Assert.Equal(run, HitTest.PipeAt(plan.Level, new PointD(2030, 1000), 50)?.Id);
        Assert.Equal(riser, HitTest.PipeAt(plan.Level, new PointD(4020, 20), 50)?.Id);
        Assert.Null(HitTest.PipeAt(plan.Level, new PointD(1000, 1000), 50));
    }

    [Fact]
    public void Pipes_AreSavedAndLoaded_AndOmittedWhenThereAreNone()
    {
        var plan = new Plan();
        Assert.DoesNotContain("pipes", ProjectSerializer.Serialize(plan.Project));
        Add(plan, PipeKind.Wastewater, new Point2(0, 0), new Point2(1000, 0));
        Add(plan, PipeKind.Heating, new Point2(500, 500));

        var json = ProjectSerializer.Serialize(plan.Project);
        Assert.Contains("\"wastewater\"", json);
        var pipes = ProjectSerializer.Deserialize(json).Levels[0].Pipes;
        Assert.Equal(2, pipes.Count);
        Assert.True(pipes[0].SameAs(plan.Level.Pipes[0]));
        Assert.True(pipes[1].SameAs(plan.Level.Pipes[1]));
    }
}
