using Godot;
using Hausplaner.Core.Geometry;

namespace Hausplaner.App.View3D;

/// <summary>
/// Time-of-day light (docs/06-rendering.md → Licht): the sun's direction from month, solar time, latitude 51° and
/// the project's north angle (<see cref="SunPosition"/>); sun colour, sky and ambient light follow its elevation —
/// warm and low in the morning and evening, dark blue at night.
/// </summary>
public partial class HouseView3D
{
    private static readonly Color DayTop = new(0.385f, 0.454f, 0.55f);
    private static readonly Color DayHorizon = new(0.646f, 0.656f, 0.67f);
    private static readonly Color DuskHorizon = new(0.93f, 0.6f, 0.4f);
    private static readonly Color NightTop = new(0.015f, 0.02f, 0.05f);
    private static readonly Color NightHorizon = new(0.05f, 0.06f, 0.1f);
    private static readonly Color WarmSun = new(1f, 0.68f, 0.42f);
    private static readonly Color NoonSun = new(1f, 0.98f, 0.94f);

    private DirectionalLight3D _sun = null!;
    private Godot.Environment _environment = null!;
    private ProceduralSkyMaterial _sky = null!;
    private int _month = DateTime.Now.Month;
    private double _solarHour = 15;

    /// <summary>
    /// Sets month and clock time (Central European Time, summer time April–October). Solar noon in central Germany
    /// (about 10° east) is at 12:20 CET, 13:20 CEST.
    /// </summary>
    public void SetDaylight(int month, double clockHour)
    {
        _month = Math.Clamp(month, 1, 12);
        var summerTime = _month is >= 4 and <= 10 ? 1 : 0;
        _solarHour = clockHour - summerTime - (15 - 10) / 15.0;
        ApplyDaylight();
    }

    private void ApplyDaylight()
    {
        if (_sun is null || _context is null) return;
        var sun = SunPosition.Compute(SunPosition.DayOfYear(_month), _solarHour);
        var (x, y, z) = SunPosition.Direction(sun, _context.Project.Settings.NorthAngle);
        var toSun = new Vector3((float)x, (float)z, (float)-y).Normalized();
        // Up: full day from 10° above the horizon; twilight down to 6° below.
        var day = Smooth((float)sun.Elevation, -6, 10);
        var height = Smooth((float)sun.Elevation, 0, 30);
        _sun.Visible = sun.Elevation > -1;
        if (_sun.Visible) _sun.Basis = Basis.LookingAt(-toSun, Vector3.Up);
        _sun.LightEnergy = 1.15f * Smooth((float)sun.Elevation, -1, 12);
        _sun.LightColor = WarmSun.Lerp(NoonSun, height);
        _sky.SkyTopColor = NightTop.Lerp(DayTop, day);
        _sky.SkyHorizonColor = NightHorizon.Lerp(DuskHorizon.Lerp(DayHorizon, height), day);
        _sky.GroundHorizonColor = _sky.SkyHorizonColor;
        _sky.GroundBottomColor = NightTop.Lerp(new Color(0.2f, 0.17f, 0.13f), day);
        _environment.AmbientLightEnergy = 0.2f + 0.6f * day;
    }

    private static float Smooth(float value, float from, float to) => Mathf.SmoothStep(from, to, value);
}
