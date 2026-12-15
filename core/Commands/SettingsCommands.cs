using Hausplaner.Core.Model;

namespace Hausplaner.Core.Commands;

/// <summary>Sets where north lies in the plan (degrees counter-clockwise from „up“).</summary>
public sealed class SetNorthAngleCommand(Project project, int degrees) : ICommand
{
    private ProjectSettings? _before;

    public string Description => "Nordrichtung ändern";

    public string? LevelId => null;

    public bool Do()
    {
        var angle = ((degrees % 360) + 360) % 360;
        if (project.Settings.NorthAngle == angle) return false;
        _before = project.Settings;
        project.Settings = project.Settings with { NorthAngle = angle };
        return true;
    }

    public void Undo()
    {
        if (_before is null) throw new InvalidOperationException("Command was not executed.");
        project.Settings = _before;
    }
}
