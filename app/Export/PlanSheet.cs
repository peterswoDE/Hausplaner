using Godot;
using Hausplaner.Core.Export;

namespace Hausplaner.App.Export;

/// <summary>Footer of an exported plan sheet: title and date left, scale and scale bar right.</summary>
public partial class PlanSheet : Control
{
    public PlanPage Page { get; set; } = null!;
    public string Title { get; set; } = "";
    public float Px { get; set; } = 1;

    public override void _Draw()
    {
        var font = ThemeDB.FallbackFont;
        var mm = (float)Page.PixelsPerPaperMm;
        var text = new Color("2b2f36");
        var left = (float)PlanPage.MarginMm * mm;
        var right = (float)(Page.PaperWidthMm - PlanPage.MarginMm) * mm;
        var top = (float)(Page.PaperHeightMm - PlanPage.MarginMm - PlanPage.FooterMm) * mm;
        var bottom = (float)(Page.PaperHeightMm - PlanPage.MarginMm) * mm;
        DrawLine(new Vector2(left, top), new Vector2(right, top), text, Px);

        var titleSize = (int)Math.Round(16 * Px);
        var smallSize = (int)Math.Round(11 * Px);
        DrawString(font, new Vector2(left, top + 3 * mm + font.GetAscent(titleSize)), Title, HorizontalAlignment.Left, -1, titleSize, text);
        DrawString(font, new Vector2(left, bottom - font.GetDescent(smallSize)), $"Hausplaner · {DateTime.Now:dd.MM.yyyy}",
            HorizontalAlignment.Left, -1, smallSize, text with { A = 0.7f });

        // Scale bar: alternating 1/5 segments, label at both ends, the scale above it.
        var lengthMm = Page.ScaleBarModelMm();
        var barWidth = (float)(lengthMm / (double)Page.ScaleDenominator) * mm;
        var barHeight = 1.6f * mm;
        var barRight = right - 4 * mm;
        var barLeft = barRight - barWidth;
        var barY = bottom - 4 * mm;
        for (var i = 0; i < 5; i++)
        {
            var rect = new Rect2(barLeft + barWidth * i / 5, barY, barWidth / 5, barHeight);
            DrawRect(rect, i % 2 == 0 ? text : Colors.White);
        }
        DrawRect(new Rect2(barLeft, barY, barWidth, barHeight), text, false, Px);
        var labelY = barY - 1.2f * mm;
        DrawString(font, new Vector2(barLeft - font.GetStringSize("0", HorizontalAlignment.Left, -1, smallSize).X / 2, labelY), "0",
            HorizontalAlignment.Left, -1, smallSize, text);
        var end = $"{lengthMm / 1000} m";
        DrawString(font, new Vector2(barRight - font.GetStringSize(end, HorizontalAlignment.Left, -1, smallSize).X / 2, labelY), end,
            HorizontalAlignment.Left, -1, smallSize, text);
        var scale = Page.ScaleText;
        var scaleWidth = font.GetStringSize(scale, HorizontalAlignment.Left, -1, titleSize).X;
        DrawString(font, new Vector2(barLeft - 6 * mm - scaleWidth, barY + barHeight), scale, HorizontalAlignment.Left, -1, titleSize, text);
    }
}
