using Hausplaner.Core.Geometry;

namespace Hausplaner.Core.Export;

/// <summary>
/// Paper layout of a printed floor plan: DIN A4, portrait or landscape, at the largest standard scale
/// (1:50, 1:100, 1:200, 1:500, …) at which the plan fits. The bitmap covers the whole sheet, so a PDF printed at
/// 100 % keeps the scale. Model Y points up, pixel Y down.
/// </summary>
public sealed record PlanPage(double PaperWidthMm, double PaperHeightMm, int ScaleDenominator, int Dpi, PointD ModelCenter)
{
    public const double A4Short = 210, A4Long = 297;
    public const double MarginMm = 10;
    /// <summary>Strip at the bottom for title and scale.</summary>
    public const double FooterMm = 14;
    public static readonly int[] Scales = [50, 100, 200, 500, 1000, 2000];

    public int PixelWidth => (int)Math.Round(PaperWidthMm / 25.4 * Dpi);
    public int PixelHeight => (int)Math.Round(PaperHeightMm / 25.4 * Dpi);
    /// <summary>Paper size in PDF points (1/72 inch).</summary>
    public double WidthPt => PaperWidthMm / 25.4 * 72;
    public double HeightPt => PaperHeightMm / 25.4 * 72;
    public double PixelsPerPaperMm => Dpi / 25.4;
    public double PixelsPerModelMm => PixelsPerPaperMm / ScaleDenominator;
    public bool Landscape => PaperWidthMm > PaperHeightMm;
    public string ScaleText => $"M 1:{ScaleDenominator}";

    /// <summary>Drawing area on the sheet in paper mm: (left, top, width, height), top-left origin.</summary>
    public (double X, double Y, double Width, double Height) DrawingArea =>
        (MarginMm, MarginMm, PaperWidthMm - 2 * MarginMm, PaperHeightMm - 2 * MarginMm - FooterMm);

    /// <summary>Pixel position of a model point; the model centre sits in the middle of the drawing area.</summary>
    public PointD ToPixel(PointD model)
    {
        var area = DrawingArea;
        var cx = (area.X + area.Width / 2) * PixelsPerPaperMm;
        var cy = (area.Y + area.Height / 2) * PixelsPerPaperMm;
        return new PointD(cx + (model.X - ModelCenter.X) * PixelsPerModelMm, cy - (model.Y - ModelCenter.Y) * PixelsPerModelMm);
    }

    /// <summary>
    /// Picks orientation and scale for content within the given model bounds (mm). The larger scale wins;
    /// on a tie the orientation that matches the content's aspect.
    /// </summary>
    public static PlanPage Fit(PointD min, PointD max, int dpi = 300)
    {
        var width = Math.Max(max.X - min.X, 1);
        var height = Math.Max(max.Y - min.Y, 1);
        var center = new PointD((min.X + max.X) / 2, (min.Y + max.Y) / 2);
        var preferLandscape = width >= height;
        (double W, double H)[] sheets = preferLandscape ? [(A4Long, A4Short), (A4Short, A4Long)] : [(A4Short, A4Long), (A4Long, A4Short)];
        foreach (var scale in Scales)
            foreach (var (w, h) in sheets)
            {
                var page = new PlanPage(w, h, scale, dpi, center);
                var area = page.DrawingArea;
                if (width / scale <= area.Width && height / scale <= area.Height) return page;
            }
        // Larger than 1:2000 on A4: use the smallest scale anyway, the plan is clipped.
        return new PlanPage(sheets[0].W, sheets[0].H, Scales[^1], dpi, center);
    }

    /// <summary>
    /// A round length for the scale bar that is at most <paramref name="maxPaperMm"/> long on paper
    /// (1, 2 or 5 × 10ⁿ metres).
    /// </summary>
    public int ScaleBarModelMm(double maxPaperMm = 60)
    {
        var maxModel = maxPaperMm * ScaleDenominator;
        var best = 1000;
        for (var magnitude = 1000; magnitude <= 1_000_000; magnitude *= 10)
            foreach (var f in new[] { 1, 2, 5 })
                if (f * magnitude <= maxModel) best = f * magnitude;
        return best;
    }
}
