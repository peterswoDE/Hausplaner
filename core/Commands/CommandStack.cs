namespace Hausplaner.Core.Commands;

/// <summary>Raised after the model changed through a command, undo or redo.</summary>
public readonly record struct ModelChange(string? LevelId);

/// <summary>Executes commands and keeps unlimited undo/redo history for the session.</summary>
public sealed class CommandStack
{
    private readonly Stack<ICommand> _undo = new();
    private readonly Stack<ICommand> _redo = new();

    public event Action<ModelChange>? Changed;

    public bool CanUndo => _undo.Count > 0;
    public bool CanRedo => _redo.Count > 0;
    public string? UndoDescription => _undo.TryPeek(out var c) ? c.Description : null;
    public string? RedoDescription => _redo.TryPeek(out var c) ? c.Description : null;

    /// <summary>Executes and records the command. Returns false if it changed nothing.</summary>
    public bool Execute(ICommand command)
    {
        if (!command.Do()) return false;
        _undo.Push(command);
        _redo.Clear();
        Changed?.Invoke(new ModelChange(command.LevelId));
        return true;
    }

    /// <summary>
    /// Replaces <paramref name="previous"/> (which must be the last executed command) by <paramref name="replacement"/>,
    /// so continuous interactions like dragging produce a single undo step.
    /// If <paramref name="previous"/> is null or not on top, this behaves like <see cref="Execute"/>.
    /// Returns false if the replacement changed nothing (the model is then back at the state before <paramref name="previous"/>).
    /// </summary>
    public bool Amend(ICommand? previous, ICommand replacement)
    {
        if (previous is not null && _undo.TryPeek(out var top) && ReferenceEquals(top, previous))
        {
            _undo.Pop();
            previous.Undo();
            if (!replacement.Do())
            {
                Changed?.Invoke(new ModelChange(previous.LevelId));
                return false;
            }
            _undo.Push(replacement);
            _redo.Clear();
            Changed?.Invoke(new ModelChange(replacement.LevelId));
            return true;
        }
        return Execute(replacement);
    }

    /// <summary>Forgets all history (e.g. after loading another project).</summary>
    public void Clear()
    {
        _undo.Clear();
        _redo.Clear();
        Changed?.Invoke(new ModelChange(null));
    }

    public bool Undo()
    {
        if (!_undo.TryPop(out var command)) return false;
        command.Undo();
        _redo.Push(command);
        Changed?.Invoke(new ModelChange(command.LevelId));
        return true;
    }

    public bool Redo()
    {
        if (!_redo.TryPop(out var command)) return false;
        command.Do();
        _undo.Push(command);
        Changed?.Invoke(new ModelChange(command.LevelId));
        return true;
    }
}
