namespace Hausplaner.Core.Model;

public enum OpeningKind { Door, Window, Passage }

/// <summary>Door/window in a wall. Persisted already; editing follows in milestone M5.</summary>
/// <param name="Offset">Distance of the opening's centre from node A along the wall axis (mm).</param>
public sealed record Opening(
    string Id, string WallId, OpeningKind Kind, int Offset, int Width, int Height, int SillHeight = 0, bool Flip = false);
