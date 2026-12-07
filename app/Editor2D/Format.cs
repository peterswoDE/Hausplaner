using System.Globalization;

namespace Hausplaner.App.Editor2D;

/// <summary>German number formatting for lengths in the UI.</summary>
public static class Format
{
    public static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");

    public static string Metres(double mm) => (mm / 1000.0).ToString("0.00", German) + " m";

    public static string SquareMetres(double mm2) => (mm2 / 1_000_000.0).ToString("0.00", German) + " m²";
}
