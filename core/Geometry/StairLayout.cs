using Hausplaner.Core.Model;
using Clipper = Clipper2Lib.Clipper;
using CPathD = Clipper2Lib.PathD;
using CPathsD = Clipper2Lib.PathsD;
using CPointD = Clipper2Lib.PointD;
using FillRule = Clipper2Lib.FillRule;

namespace Hausplaner.Core.Geometry;

/// <summary>One tread or landing of a stair, at <see cref="Height"/> mm above the level's floor.</summary>
public sealed record StairStep(PointD[] Polygon, int Height, bool IsLanding);

/// <summary>Computed stair: steps bottom to top, footprint (also the slab opening above), riser count and height.</summary>
public sealed record StairGeometry(
    Stair Stair, IReadOnlyList<StairStep> Steps, IReadOnlyList<PointD[]> Footprint, int Risers, double RiserHeight,
    int ClimbHeight, string? Warning);

/// <summary>
/// Stair geometry (docs/03-datenmodell.md → Stairs). Each path segment is a flight; every corner is a square landing of
/// the stair width. A flight of length r gets round(r / tread) equal treads (at least one), each landing counts as one
/// step, so the stair has n = treads + landings + 1 equal risers up to the floor above. If a riser comes out higher than
/// <see cref="ProjectSettings.MaxRiser"/>, the stair is too short and a warning is reported.
/// </summary>
public static class StairLayout
{
    public const int MinWidth = 500;

    /// <summary>Height a stair on this level has to climb: wall height plus slab up to the floor above.</summary>
    public static int ClimbHeight(Level level) => level.WallHeight + level.SlabThickness;

    /// <summary>Openings in a level's floor: the footprints of the stairs coming up from the level below.</summary>
    public static IReadOnlyList<PointD[]> FloorHoles(Project project, Level level) =>
        project.LevelBelow(level) is { } below
            ? below.Stairs.SelectMany(s => Compute(s, below, project.Settings).Footprint).ToList()
            : [];

    /// <summary>Null if the path is a valid stair, otherwise a German reason.</summary>
    public static string? Validate(IReadOnlyList<Point2> path, int width)
    {
        if (width < MinWidth) return $"Treppe schmaler als {MinWidth} mm.";
        if (path.Count is < 2 or > 4) return "Eine Treppe hat zwei bis vier Punkte (gerade, L oder U).";
        for (var i = 0; i + 1 < path.Count; i++)
            if (path[i] == path[i + 1]) return "Treppenlauf ohne Länge.";
        for (var i = 1; i + 1 < path.Count; i++)
            if (Point2.Dot(path[i] - path[i - 1], path[i + 1] - path[i]) != 0) return "Treppen knicken nur rechtwinklig ab.";
        foreach (var run in Runs(path, width))
            if (run.Length < -0.5) return "Lauf zu kurz für das Podest.";
        return null;
    }

    public static StairGeometry Compute(Stair stair, Level level, ProjectSettings settings)
    {
        var climb = ClimbHeight(level);
        var path = stair.Path;
        var runs = Runs(path, stair.Width).ToList();
        var treads = runs.Select(r => TreadCount(r.Length, settings)).ToList();
        var risers = treads.Sum() + (path.Count - 2) + 1;
        var riser = (double)climb / risers;
        var half = stair.Width / 2.0;

        var steps = new List<StairStep>();
        var k = 1;
        int HeightOf(int step) => (int)Math.Round(step * riser);
        for (var i = 0; i < runs.Count; i++)
        {
            var run = runs[i];
            for (var j = 0; j < treads[i]; j++)
            {
                var depth = run.Length / treads[i];
                var a = run.Start + run.Dir * (j * depth);
                var b = run.Start + run.Dir * ((j + 1) * depth);
                var n = run.Dir.Left * half;
                steps.Add(new StairStep([a - n, b - n, b + n, a + n], HeightOf(k++), false));
            }
            if (i + 1 < runs.Count)
            {
                var c = path[i + 1].ToPointD();
                var (d1, d2) = (run.Dir * half, runs[i + 1].Dir * half);
                PointD[] square = [c - d1 - d2, c + d1 - d2, c + d1 + d2, c - d1 + d2];
                if (Polygons.SignedArea(square) < 0) Array.Reverse(square);
                steps.Add(new StairStep(square, HeightOf(k++), true));
            }
        }

        var union = Clipper.Union(new CPathsD(steps.Select(s => new CPathD(s.Polygon.Select(p => new CPointD(p.X, p.Y))))),
            FillRule.NonZero);
        var footprint = union.Select(p => p.Select(q => new PointD(q.x, q.y)).ToArray()).ToList();
        var warning = riser > settings.MaxRiser + 0.5
            ? $"Treppe zu kurz: {risers} Steigungen à {riser:0} mm (max. {settings.MaxRiser} mm) – Lauf verlängern."
            : null;
        return new StairGeometry(stair, steps, footprint, risers, riser, climb, warning);
    }

    /// <summary>
    /// Length of the last flight from <paramref name="fixedPath"/>'s last point (a corner if there are earlier points)
    /// so that the stair needs no riser above <see cref="ProjectSettings.MaxRiser"/>.
    /// </summary>
    public static int SuggestLastLength(IReadOnlyList<Point2> fixedPath, int width, int climb, ProjectSettings settings)
    {
        var corners = fixedPath.Count - 1;
        var used = corners;
        if (corners > 0)
        {
            // Earlier flights as they will be once the last point exists (the last fixed point becomes a corner).
            var withDummy = fixedPath.Append(fixedPath[^1] + Perpendicular(fixedPath[^1] - fixedPath[^2], width)).ToList();
            used += Runs(withDummy, width).Take(corners).Sum(r => TreadCount(r.Length, settings));
        }
        var needed = (int)Math.Ceiling((double)climb / settings.MaxRiser) - 1;
        var last = Math.Max(1, needed - used);
        return last * settings.Tread + (corners > 0 ? (width + 1) / 2 : 0);
    }

    private static Point2 Perpendicular(Point2 d, int length)
    {
        var l = d.Length;
        return new Point2((int)Math.Round(-d.Y / l * length), (int)Math.Round(d.X / l * length));
    }

    private static int TreadCount(double length, ProjectSettings settings) =>
        length < 1 ? 0 : Math.Max(1, (int)Math.Round(length / settings.Tread));

    private readonly record struct Run(PointD Start, PointD Dir, double Length);

    /// <summary>The flights between landings: segment i shortened by half the width at every corner.</summary>
    private static IEnumerable<Run> Runs(IReadOnlyList<Point2> path, int width)
    {
        var half = width / 2.0;
        for (var i = 0; i + 1 < path.Count; i++)
        {
            var a = path[i].ToPointD();
            var b = path[i + 1].ToPointD();
            var dir = (b - a).Normalized();
            var start = i == 0 ? a : a + dir * half;
            var end = i + 2 == path.Count ? b : b - dir * half;
            yield return new Run(start, dir, PointD.Dot(end - start, dir));
        }
    }
}
