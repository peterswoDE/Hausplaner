using Godot;

namespace Hausplaner.App.Editor2D;

/// <summary>An interactive tool of the 2D editor. Tools turn input into commands; they never mutate the model.</summary>
public interface ITool
{
    /// <summary>Hint shown in the status bar.</summary>
    string Hint { get; }

    /// <summary>Handles mouse input inside the floor plan. Returns true if consumed.</summary>
    bool HandleInput(InputEvent @event);

    /// <summary>Handles a key press before the global shortcuts. Returns true if consumed.</summary>
    bool HandleKey(InputEventKey key) => false;

    /// <summary>Draws the tool overlay (previews, snap markers) on the view.</summary>
    void Draw();

    /// <summary>Aborts the running operation. Returns false if there was nothing to abort.</summary>
    bool Cancel();

    void Deactivate();
}
