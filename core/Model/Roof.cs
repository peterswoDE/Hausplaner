using Hausplaner.Core.Geometry;

namespace Hausplaner.Core.Model;

public enum RoofKind { Gable, Hip, Shed, Flat }

/// <summary>
/// Roof over a rectangle of its level (docs/03-datenmodell.md → Dächer). <see cref="Min"/>/<see cref="Max"/> is the
/// eaves line, usually on the axes of the outer walls; the roof's underside lies there at the top of the level's walls
/// plus <see cref="KneeWall"/> and overhangs it by <see cref="Overhang"/> on every side.
/// </summary>
/// <param name="Pitch">Slope in degrees (ignored for flat roofs).</param>
/// <param name="RidgeAlongY">Gable: ridge parallel to the Y axis (otherwise X). Shed: the slope runs along X (otherwise Y).</param>
/// <param name="Flip">Shed: the low side is at the larger coordinate.</param>
public sealed record Roof(string Id, Point2 Min, Point2 Max, RoofKind Kind, int Pitch, bool RidgeAlongY, int Overhang,
    bool Flip = false, int KneeWall = 0)
{
    public const int DefaultPitch = 35;
    public const int DefaultOverhang = 500;
    public const int MinPitch = 5;
    public const int MaxPitch = 70;
    public const int MinSize = 1000;
    public const int MaxOverhang = 2000;
    public const int MaxKneeWall = 2000;
    /// <summary>Rafters and covering, perpendicular to the roof surface.</summary>
    public const int Thickness = 250;
    public const int FlatThickness = 300;

    public int Width => Max.X - Min.X;
    public int Depth => Max.Y - Min.Y;

    /// <summary>A roof over the rectangle spanned by two corners; the ridge runs along the longer side.</summary>
    public static Roof Create(string id, Point2 a, Point2 b, RoofKind kind, int pitch = DefaultPitch, int overhang = DefaultOverhang)
    {
        var min = new Point2(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y));
        var max = new Point2(Math.Max(a.X, b.X), Math.Max(a.Y, b.Y));
        return new Roof(id, min, max, kind, pitch, max.Y - min.Y > max.X - min.X, overhang);
    }

    public static string KindName(RoofKind kind) => kind switch
    {
        RoofKind.Gable => "Satteldach",
        RoofKind.Hip => "Walmdach",
        RoofKind.Shed => "Pultdach",
        _ => "Flachdach",
    };
}
