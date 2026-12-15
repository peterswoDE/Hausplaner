namespace Hausplaner.Core.Geometry;

/// <summary>
/// Simple sun position for the time-of-day light in 3D (docs/06-rendering.md → Licht): declination from the day of
/// the year, hour angle from local solar time (12:00 = sun in the south). Accurate to a degree or two, which is plenty
/// for shadows in a house model.
/// </summary>
public static class SunPosition
{
    public const double DefaultLatitude = 51; // central Germany

    /// <summary>Elevation above the horizon and azimuth clockwise from north, both in degrees.</summary>
    public readonly record struct Sun(double Elevation, double Azimuth)
    {
        public bool IsUp => Elevation > 0;
    }

    public static Sun Compute(int dayOfYear, double solarHour, double latitude = DefaultLatitude)
    {
        var rad = Math.PI / 180;
        var declination = 23.44 * Math.Sin(2 * Math.PI * (284 + dayOfYear) / 365.0) * rad;
        var hourAngle = 15 * (solarHour - 12) * rad;
        var phi = latitude * rad;
        var sinEl = Math.Sin(phi) * Math.Sin(declination) + Math.Cos(phi) * Math.Cos(declination) * Math.Cos(hourAngle);
        var elevation = Math.Asin(Math.Clamp(sinEl, -1, 1));
        // Azimuth from south, positive towards west; then turned to "from north, clockwise".
        var fromSouth = Math.Atan2(Math.Sin(hourAngle), Math.Cos(hourAngle) * Math.Sin(phi) - Math.Tan(declination) * Math.Cos(phi));
        var azimuth = (fromSouth / rad + 180 + 360) % 360;
        return new Sun(elevation / rad, azimuth);
    }

    /// <summary>
    /// Unit vector from the house towards the sun in plan coordinates (x, y) plus height (z), for a plan whose north
    /// lies <paramref name="northAngle"/> degrees counter-clockwise from +Y.
    /// </summary>
    public static (double X, double Y, double Z) Direction(Sun sun, int northAngle)
    {
        var rad = Math.PI / 180;
        var el = sun.Elevation * rad;
        // Compass bearing (clockwise from north) → plan angle (counter-clockwise from +X): north is at 90° + northAngle.
        var planAngle = (90 + northAngle - sun.Azimuth) * rad;
        return (Math.Cos(el) * Math.Cos(planAngle), Math.Cos(el) * Math.Sin(planAngle), Math.Sin(el));
    }

    public static int DayOfYear(int month, int day = 21) => new DateTime(2025, month, day).DayOfYear;
}
