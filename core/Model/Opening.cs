namespace Hausplaner.Core.Model;

/// <summary>Kind of opening; <see cref="Gate"/> is a garage door (sectional door, opens upwards).</summary>
public enum OpeningKind { Door, Window, Passage, Gate }

/// <summary>
/// How a door opens: one hinged leaf, two leaves meeting in the middle, a leaf sliding along the wall face
/// (<see cref="Sliding"/>) or into a pocket inside the wall (<see cref="Pocket"/>), or a leaf swinging to both sides.
/// For sliding doors <see cref="Opening.Flip"/> is the side the leaf runs on and <see cref="Opening.HingeAtB"/> the side it
/// parks at.
/// </summary>
public enum DoorStyle { Single, Double, Sliding, Pocket, Swing }

/// <summary>Door, window or passage in a wall (docs/03-datenmodell.md → Opening).</summary>
/// <param name="Offset">Distance of the opening's centre from node A along the wall axis (mm).</param>
/// <param name="SillHeight">Height of the bottom edge above the level's floor (mm); 0 for doors.</param>
/// <param name="Flip">Door swings to the right of the wall direction A→B (default: left).</param>
/// <param name="HingeAtB">Door hinge on the jamb towards node B (default: towards node A).</param>
/// <param name="Style">How a door opens (only for <see cref="OpeningKind.Door"/>).</param>
/// <param name="Glazed">Door leaf with a glass pane.</param>
public sealed record Opening(
    string Id, string WallId, OpeningKind Kind, int Offset, int Width, int Height, int SillHeight = 0, bool Flip = false,
    bool HingeAtB = false, DoorStyle Style = DoorStyle.Single, bool Glazed = false)
{
    public const int DefaultDoorWidth = 885;
    public const int DefaultDoorHeight = 2010;
    public const int DefaultDoubleDoorWidth = 1510;
    public const int DefaultWindowWidth = 1010;
    public const int DefaultWindowHeight = 1260;
    public const int DefaultWindowSill = 900;
    public const int DefaultGateWidth = 2500;
    public const int DefaultGateHeight = 2125;

    public int Top => SillHeight + Height;
}
