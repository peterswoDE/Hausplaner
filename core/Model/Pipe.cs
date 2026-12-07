using Hausplaner.Core.Geometry;

namespace Hausplaner.Core.Model;

/// <summary>What a pipe carries (docs/03-datenmodell.md → Leitungen).</summary>
public enum PipeKind
{
    Wastewater,
    Water,
    Heating,
    Electric,
}

/// <summary>
/// A pipe or cable run drawn in the plan to plan routes (docs/03-datenmodell.md → Leitungen). It is only a marking: it
/// has no 3D body and does not cut walls. <see cref="Path"/> is a polyline with at least two points; a single point is
/// a vertical downpipe or riser (Fall-/Steigleitung) that passes through the storey. The levels above and below show
/// pipes pale, so a route can be continued there.
/// </summary>
public sealed record Pipe(string Id, PipeKind Kind, IReadOnlyList<Point2> Path)
{
    public const int MaxPoints = 200;

    /// <summary>Vertical downpipe or riser instead of a run.</summary>
    public bool IsRiser => Path.Count == 1;

    public static string Name(PipeKind kind) => kind switch
    {
        PipeKind.Wastewater => "Abwasser",
        PipeKind.Water => "Trinkwasser",
        PipeKind.Heating => "Heizung",
        PipeKind.Electric => "Strom",
        _ => kind.ToString(),
    };

    /// <summary>Null if the pipe is valid, otherwise a German reason.</summary>
    public static string? Validate(PipeKind kind, IReadOnlyList<Point2> path)
    {
        if (!Enum.IsDefined(kind)) return "unbekannte Leitungsart";
        if (path.Count == 0) return "keine Punkte";
        if (path.Count > MaxPoints) return "zu viele Punkte";
        for (var i = 1; i < path.Count; i++)
            if (path[i] == path[i - 1]) return "zwei gleiche Punkte hintereinander";
        return null;
    }

    public bool SameAs(Pipe other) => Id == other.Id && Kind == other.Kind && Path.SequenceEqual(other.Path);
}
