using Godot;
using Hausplaner.Core.Model;

namespace Hausplaner.App;

public partial class Main : Node
{
    private Project _project = new();

    public override void _Ready()
    {
        _project.Levels.Add(new Level { Id = "l_eg", Name = "EG" });
        GD.Print($"Hausplaner gestartet – Projekt \"{_project.Name}\" mit {_project.Levels.Count} Geschoss(en).");
    }
}
