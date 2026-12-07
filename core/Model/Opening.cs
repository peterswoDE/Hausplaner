namespace Hausplaner.Core.Model;

public enum OpeningKind { Door, Window, Passage }

/// <summary>Door, window or passage in a wall (docs/03-datenmodell.md → Opening).</summary>
/// <param name="Offset">Distance of the opening's centre from node A along the wall axis (mm).</param>
/// <param name="SillHeight">Height of the bottom edge above the level's floor (mm); 0 for doors.</param>
/// <param name="Flip">Door swings to the right of the wall direction A→B (default: left).</param>
/// <param name="HingeAtB">Door hinge on the jamb towards node B (default: towards node A).</param>
public sealed record Opening(
    string Id, string WallId, OpeningKind Kind, int Offset, int Width, int Height, int SillHeight = 0, bool Flip = false,
    bool HingeAtB = false)
{
    public const int DefaultDoorWidth = 885;
    public const int DefaultDoorHeight = 2010;
    public const int DefaultWindowWidth = 1010;
    public const int DefaultWindowHeight = 1260;
    public const int DefaultWindowSill = 900;

    public int Top => SillHeight + Height;
}
