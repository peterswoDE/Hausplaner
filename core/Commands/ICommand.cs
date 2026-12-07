namespace Hausplaner.Core.Commands;

/// <summary>A reversible change to the model. The UI never mutates the model directly.</summary>
public interface ICommand
{
    /// <summary>Short German description for the UI (e.g. "Wand zeichnen").</summary>
    string Description { get; }

    /// <summary>Level affected by this command, or null if it affects the whole project.</summary>
    string? LevelId { get; }

    /// <summary>Applies the command. Returns false if nothing changed; the command is then discarded.</summary>
    bool Do();

    void Undo();
}
