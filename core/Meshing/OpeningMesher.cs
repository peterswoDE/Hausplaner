using Hausplaner.Core.Geometry;
using Hausplaner.Core.Model;

namespace Hausplaner.Core.Meshing;

/// <summary>
/// Simple frames for openings (docs/06-rendering.md): windows get a frame and a glass pane in the middle of the wall,
/// doors a frame around the full wall thickness and closed leaves by <see cref="DoorStyle"/> (glazed leaves get a glass
/// pane), garage doors (gates) closed horizontal panels behind
/// the opening; passages stay empty.
/// </summary>
public static class OpeningMesher
{
    public const double FrameWidth = 60;   // mm, visible frame face
    public const double WindowDepth = 70;  // mm
    public const double LeafThickness = 40;
    public const double FloorGap = 10;     // mm under the door leaf
    public const double GatePanelHeight = 500; // mm, sections of a garage door
    public const double GateGroove = 12;   // mm between sections
    public const double LeafStile = 110;   // mm, wooden border around the glass of a glazed leaf
    public const double SlidingGap = 15;   // mm between wall face and a sliding leaf
    public const double SlidingOverlap = 40; // mm a sliding leaf covers the wall beside the opening

    public static IReadOnlyList<MeshData> Build(Level level, Opening opening, double baseMm, double wallTopMm)
    {
        var f = OpeningPlacement.Frame(level, opening);
        var origin = f.Center;
        var (u0, u1) = (-f.HalfWidth, f.HalfWidth);
        var v0 = baseMm + opening.SillHeight;
        var v1 = Math.Min(baseMm + opening.Top, wallTopMm);
        var w = Math.Min(FrameWidth, Math.Min(f.HalfWidth, (v1 - v0) / 2) / 2);
        var result = new List<MeshData>();

        switch (opening.Kind)
        {
            case OpeningKind.Window:
            {
                var frame = new MeshBuilder($"{level.Name}_Fenster_{opening.Id}_Rahmen", MaterialKeys.Frame);
                var n = Math.Min(WindowDepth, f.Thickness) / 2;
                frame.Box(origin, f.Direction, f.Normal, u0, u0 + w, -n, n, v0, v1);
                frame.Box(origin, f.Direction, f.Normal, u1 - w, u1, -n, n, v0, v1);
                frame.Box(origin, f.Direction, f.Normal, u0 + w, u1 - w, -n, n, v0, v0 + w);
                frame.Box(origin, f.Direction, f.Normal, u0 + w, u1 - w, -n, n, v1 - w, v1);
                result.Add(frame.Build());
                var glass = new MeshBuilder($"{level.Name}_Fenster_{opening.Id}_Glas", MaterialKeys.Glass);
                glass.Box(origin, f.Direction, f.Normal, u0 + w, u1 - w, -4, 4, v0 + w, v1 - w);
                result.Add(glass.Build());
                break;
            }
            case OpeningKind.Door:
            {
                var frame = new MeshBuilder($"{level.Name}_Tuer_{opening.Id}_Zarge", MaterialKeys.Frame);
                var n = f.Thickness / 2 + 10; // the frame covers the reveal edges
                frame.Box(origin, f.Direction, f.Normal, u0, u0 + w, -n, n, v0, v1);
                frame.Box(origin, f.Direction, f.Normal, u1 - w, u1, -n, n, v0, v1);
                frame.Box(origin, f.Direction, f.Normal, u0 + w, u1 - w, -n, n, v1 - w, v1);
                result.Add(frame.Build());
                // Closed leaves: hinged ones flush with the face of the wall the door swings to, a swing door's in the
                // middle of the wall, a sliding leaf in front of the wall face, a pocket door's in the wall's middle.
                var side = opening.Flip ? -1 : 1;
                var leaf = new MeshBuilder($"{level.Name}_Tuer_{opening.Id}_Blatt", MaterialKeys.DoorLeaf);
                var glass = new MeshBuilder($"{level.Name}_Tuer_{opening.Id}_Glas", MaterialKeys.Glass);
                var (b0, b1) = (v0 + FloorGap, v1 - w);
                (double, double) Layer(double centre) => (centre - LeafThickness / 2, centre + LeafThickness / 2);
                var hinged = Layer(side * (f.Thickness / 2 - 5 - LeafThickness / 2));
                switch (opening.Style)
                {
                    case DoorStyle.Double:
                        Leaf(leaf, glass, opening.Glazed, f, u0 + w, -1, hinged, b0, b1);
                        Leaf(leaf, glass, opening.Glazed, f, 1, u1 - w, hinged, b0, b1);
                        break;
                    case DoorStyle.Swing:
                    case DoorStyle.Pocket:
                        Leaf(leaf, glass, opening.Glazed, f, u0 + w, u1 - w, Layer(0), b0, b1);
                        break;
                    case DoorStyle.Sliding:
                        Leaf(leaf, glass, opening.Glazed, f, u0 - SlidingOverlap, u1 + SlidingOverlap,
                            Layer(side * (f.Thickness / 2 + SlidingGap + LeafThickness / 2)), v0 + FloorGap, v1 + SlidingOverlap);
                        break;
                    default:
                        Leaf(leaf, glass, opening.Glazed, f, u0 + w, u1 - w, hinged, b0, b1);
                        break;
                }
                result.Add(leaf.Build());
                if (opening.Glazed) result.Add(glass.Build());
                break;
            }
            case OpeningKind.Gate:
            {
                // Sectional door: closed panels flush with the inner face (the side the gate "opens" to, like a door's
                // swing side), slightly wider and higher than the opening, with grooves between the sections.
                var side = opening.Flip ? -1 : 1;
                var face = side * (f.Thickness / 2);
                var (l0, l1) = side > 0 ? (face, face + LeafThickness) : (face - LeafThickness, face);
                var panels = new MeshBuilder($"{level.Name}_Tor_{opening.Id}_Paneele", MaterialKeys.Gate);
                var top = v1 + 50;
                var sections = Math.Max(1, (int)Math.Round((top - v0) / GatePanelHeight));
                var height = (top - v0) / sections;
                for (var i = 0; i < sections; i++)
                {
                    var b0 = v0 + i * height + (i == 0 ? 0 : GateGroove / 2);
                    var b1 = v0 + (i + 1) * height - (i == sections - 1 ? 0 : GateGroove / 2);
                    panels.Box(origin, f.Direction, f.Normal, u0 - 50, u1 + 50, l0, l1, b0, b1);
                }
                result.Add(panels.Build());
                break;
            }
        }
        return result;
    }

    /// <summary>A closed door leaf between u0..u1 (along the wall), l0..l1 (across) and v0..v1 (height); glazed: a wooden
    /// border with a glass pane in it.</summary>
    private static void Leaf(MeshBuilder leaf, MeshBuilder glass, bool glazed, OpeningFrame f, double u0, double u1,
        (double L0, double L1) layer, double v0, double v1)
    {
        var (o, d, n) = (f.Center, f.Direction, f.Normal);
        var (l0, l1) = layer;
        var s = Math.Min(LeafStile, (u1 - u0) / 4);
        if (!glazed || u1 - u0 < 4 * s)
        {
            leaf.Box(o, d, n, u0, u1, l0, l1, v0, v1);
            return;
        }
        leaf.Box(o, d, n, u0, u0 + s, l0, l1, v0, v1);
        leaf.Box(o, d, n, u1 - s, u1, l0, l1, v0, v1);
        leaf.Box(o, d, n, u0 + s, u1 - s, l0, l1, v0, v0 + 2 * s); // higher bottom rail
        leaf.Box(o, d, n, u0 + s, u1 - s, l0, l1, v1 - s, v1);
        var m = (l0 + l1) / 2;
        glass.Box(o, d, n, u0 + s, u1 - s, m - 4, m + 4, v0 + 2 * s, v1 - s);
    }
}
