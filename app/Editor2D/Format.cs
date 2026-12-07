using System.Globalization;

namespace Hausplaner.App.Editor2D;

/// <summary>German number formatting for lengths in the UI.</summary>
public static class Format
{
    public static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");

    public static string Metres(double mm) => (mm / 1000.0).ToString("0.00", German) + " m";

    public static string SquareMetres(double mm2) => (mm2 / 1_000_000.0).ToString("0.00", German) + " m²";

    /// <summary>Signed floor height in cm, e.g. "+17 cm", "−45 cm", "±0".</summary>
    public static string Height(int mm) => mm == 0
        ? "±0 cm"
        : (mm > 0 ? "+" : "−") + (Math.Abs(mm) / 10.0).ToString("0.#", German) + " cm";
}
