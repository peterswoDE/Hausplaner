namespace Hausplaner.Core.Model;

/// <summary>
/// Where a wall's body lies relative to its axis (the line between its nodes), seen from A towards B:
/// centred on the axis, or completely to the left / right of it (the axis is then one face of the wall).
/// </summary>
public enum WallAlign { Center, Left, Right }

/// <summary>Straight wall between nodes <see cref="A"/> and <see cref="B"/>.</summary>
/// <param name="LoadBearing">Load-bearing wall: drawn darker, copied into a new storey above.</param>
/// <param name="ToRoof">„Bis unters Dach“: under a roof of its level the wall's top follows the roof's underside
/// (gable triangles, the high side of a shed roof, knee walls).</param>
/// <param name="Align">Side of the axis the body lies on; with Left/Right a thicker wall grows to that side only,
/// so the other face stays flush.</param>
/// <param name="Locked">„Fixiert“: the wall and its nodes cannot be moved (protection against accidental dragging).</param>
/// <param name="Material">Surface of the whole wall (key from <see cref="MaterialCatalog.Walls"/>); null = white plaster.</param>
/// <param name="Bias">Shift of the body to the left of A→B beyond <see cref="Align"/>, in half millimetres (so a wall
/// thickened to one side by an odd amount stays exact); set by thickening a wall to one side.</param>
public sealed record Wall(string Id, string A, string B, int Thickness, int? Height = null, bool LoadBearing = false, bool ToRoof = false,
    WallAlign Align = WallAlign.Center, bool Locked = false, string? Material = null, int Bias = 0)
{
    public const int DefaultExteriorThickness = 240;
    public const int DefaultInteriorThickness = 115;

    public bool Touches(string nodeId) => A == nodeId || B == nodeId;

    public string Other(string nodeId) => nodeId == A ? B : A;

    /// <summary>Extent of the body to the left of A→B (mm).</summary>
    public double LeftExtent => AlignedLeft(Align, Thickness) + Bias / 2.0;

    private static double AlignedLeft(WallAlign align, int thickness) =>
        align switch { WallAlign.Left => thickness, WallAlign.Right => 0, _ => thickness / 2.0 };

    /// <summary>
    /// The wall made <paramref name="delta"/> mm thicker (negative: thinner) on its left (or right) side of A→B only; the
    /// other face stays where it is. Null if it would get thinner than <paramref name="minThickness"/> or than the part
    /// on the changed side.
    /// </summary>
    public Wall? Thickened(int delta, bool left, int minThickness = 10)
    {
        var thickness = Thickness + delta;
        var leftExtent = LeftExtent + (left ? delta : 0);
        if (thickness < minThickness || leftExtent < 0 || leftExtent > thickness) return null;
        return this with { Thickness = thickness, Bias = (int)Math.Round(2 * (leftExtent - AlignedLeft(Align, thickness))) };
    }

    /// <summary>Extent of the body to the right of A→B (mm).</summary>
    public double RightExtent => Thickness - LeftExtent;

    /// <summary>Offset of the body's centre line from the axis, to the left of A→B (mm).</summary>
    public double CenterOffset => (LeftExtent - RightExtent) / 2;

    /// <summary>The same alignment seen from B towards A.</summary>
    public static WallAlign Reverse(WallAlign align) => align switch
    {
        WallAlign.Left => WallAlign.Right,
        WallAlign.Right => WallAlign.Left,
        _ => WallAlign.Center,
    };
}
