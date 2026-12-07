using System.Globalization;

namespace Hausplaner.App.Editor2D;

/// <summary>German number formatting for lengths in the UI.</summary>
public static class Format
{
    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");

    public static string Metres(double mm) => (mm / 1000.0).ToString("0.00", German) + " m";
}
