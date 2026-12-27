using Hausplaner.Core.Model;
using Clipper = Clipper2Lib.Clipper;
using CPathD = Clipper2Lib.PathD;
using CPathsD = Clipper2Lib.PathsD;
using CPointD = Clipper2Lib.PointD;
using FillRule = Clipper2Lib.FillRule;

namespace Hausplaner.Core.Geometry;

/// <summary>One tread or landing of a stair, at <see cref="Height"/> mm above the level's floor.</summary>
public sealed record StairStep(PointD[] Polygon, int Height, bool IsLanding);

/// <summary>
/// Computed stair: steps bottom to top, footprint (also the slab opening above), riser count and height, and the number
/// of treads of every flight (bottom to top).
/// </summary>
public sealed record StairGeometry(
    Stair Stair, IReadOnlyList<StairStep> Steps, IReadOnlyList<PointD[]> Footprint, int Risers, double RiserHeight,
    int ClimbHeight, string? Warning, IReadOnlyList<int> FlightTreads);

/// <summary>Shape of a stair by its turns: straight (possibly with landings), L, U (both turns the same way) or Z.</summary>
public enum StairShape { Straight, L, U, Z }

/// <summary>
/// Stair geometry (docs/03-datenmodell.md → Stairs). Each path segment is a flight; every inner point is a square landing
/// of the stair width – a 90° turn or, if the flights before and after run in the same direction, an intermediate
/// landing in a straight stair. A flight of length r gets round(r / tread) equal treads (at least one), each landing counts as one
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
        if (path.Count is < 2 or > 4) return "Eine Treppe hat zwei bis vier Punkte (Läufe mit bis zu zwei Podesten).";
        for (var i = 0; i + 1 < path.Count; i++)
            if (path[i] == path[i + 1]) return "Treppenlauf ohne Länge.";
        for (var i = 1; i + 1 < path.Count; i++)
            if (!IsTurn(path, i) && !IsStraight(path, i)) return "Treppen knicken nur rechtwinklig ab.";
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
                var d1 = run.Dir * half;
                var d2 = IsStraight(path, i + 1) ? run.Dir.Left * half : runs[i + 1].Dir * half;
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
        return new StairGeometry(stair, steps, footprint, risers, riser, climb, warning, treads);
    }

    /// <summary>Corner <paramref name="i"/> of the path turns by 90°.</summary>
    public static bool IsTurn(IReadOnlyList<Point2> path, int i) => Point2.Dot(path[i] - path[i - 1], path[i + 1] - path[i]) == 0;

    /// <summary>
    /// Corner <paramref name="i"/> is an intermediate landing of a straight run: both flights in the same direction (a
    /// tiny deviation from rounding of a slanted stair is accepted).
    /// </summary>
    public static bool IsStraight(IReadOnlyList<Point2> path, int i)
    {
        var (a, b) = (path[i] - path[i - 1], path[i + 1] - path[i]);
        return Point2.Dot(a, b) > 0 && Math.Abs((double)a.X * b.Y - (double)a.Y * b.X) <= 1e-3 * a.Length * b.Length;
    }

    public static StairShape Shape(IReadOnlyList<Point2> path)
    {
        var turns = Enumerable.Range(1, Math.Max(0, path.Count - 2)).Where(i => IsTurn(path, i))
            .Select(i => Math.Sign(Cross(path[i] - path[i - 1], path[i + 1] - path[i]))).ToList();
        return turns.Count switch
        {
            0 => StairShape.Straight,
            1 => StairShape.L,
            _ => turns[0] == turns[1] ? StairShape.U : StairShape.Z,
        };
    }

    /// <summary>Mirror image of the stair at the axis of its first flight: an L turning left turns right (and vice versa).</summary>
    public static Point2[] Mirror(IReadOnlyList<Point2> path)
    {
        // All flights are parallel or perpendicular to the first one, so mirroring flips exactly the perpendicular
        // ones – exact in integer millimetres.
        var result = new Point2[path.Count];
        result[0] = path[0];
        for (var i = 1; i < path.Count; i++)
        {
            var d = path[i] - path[i - 1];
            var parallel = i == 1 || Math.Abs(Cross(d, path[1] - path[0])) <= 1e-3 * d.Length * (path[1] - path[0]).Length;
            result[i] = result[i - 1] + (parallel ? d : new Point2(-d.X, -d.Y));
        }
        return result;
    }

    /// <summary>The same stair walked the other way round: bottom and top swap.</summary>
    public static Point2[] Reverse(IReadOnlyList<Point2> path) => path.Reverse().ToArray();

    /// <summary>The stair turned by 90° counter-clockwise (in plan coordinates) around the middle of its path's bounding box.</summary>
    public static Point2[] Rotate(IReadOnlyList<Point2> path)
    {
        var (cx, cy) = ((path.Min(p => p.X) + path.Max(p => p.X)) / 2, (path.Min(p => p.Y) + path.Max(p => p.Y)) / 2);
        return path.Select(p => new Point2(cx - (p.Y - cy), cy + (p.X - cx))).ToArray();
    }

    /// <summary>
    /// A straight stair (two points) with an intermediate landing in its middle; the top end moves on by the landing so
    /// that the number of treads stays the same. Null if the stair already has landings.
    /// </summary>
    public static Point2[]? AddLanding(IReadOnlyList<Point2> path, int width)
    {
        if (path.Count != 2) return null;
        var d = (path[1] - path[0]).ToPointD();
        var dir = d.Normalized();
        var length = d.Length;
        var mid = path[0].ToPointD() + dir * (length / 2 + width / 2.0);
        var end = path[1].ToPointD() + dir * width;
        return [path[0], Round(mid), Round(end)];
    }

    /// <summary>Removes the intermediate landing <paramref name="i"/> of a straight run; the top end moves back by the landing.</summary>
    public static Point2[]? RemoveLanding(IReadOnlyList<Point2> path, int i, int width)
    {
        if (i <= 0 || i >= path.Count - 1 || !IsStraight(path, i)) return null;
        var dir = (path[i + 1] - path[i]).ToPointD().Normalized();
        var shift = Round(dir * -width);
        return path.Take(i).Concat(path.Skip(i + 1).Select(p => p + shift)).ToArray();
    }

    /// <summary>
    /// Moves landing <paramref name="i"/> (an inner path point) by <paramref name="distance"/> mm up the stair (negative:
    /// down): the flight below gets longer, the flight above shorter by the same amount, so the stair keeps its steps. An
    /// intermediate landing moves alone; at a turn the upper part of the stair moves along.
    /// </summary>
    public static Point2[]? MoveLanding(IReadOnlyList<Point2> path, int i, int distance)
    {
        if (i <= 0 || i >= path.Count - 1) return null;
        var before = Round((path[i] - path[i - 1]).ToPointD().Normalized() * distance);
        var after = Round((path[i + 1] - path[i]).ToPointD().Normalized() * distance);
        var result = path.ToArray();
        result[i] += before;
        for (var j = i + 1; j < result.Length; j++) result[j] += before - after;
        return result;
    }

    private static double Cross(Point2 a, Point2 b) => (double)a.X * b.Y - (double)a.Y * b.X;

    private static Point2 Round(PointD p) => new((int)Math.Round(p.X), (int)Math.Round(p.Y));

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
