namespace Hausplaner.Core.Model;

/// <summary>
/// Box of a built-in furniture shape in local millimetres: x across the width (−w/2…w/2), y across the depth
/// (front −d/2, back +d/2), z up from the floor.
/// </summary>
public readonly record struct FurnitureBox(double X0, double X1, double Y0, double Y1, double Z0, double Z1, string Material);

/// <summary>An entry of the built-in furniture library.</summary>
public sealed record FurnitureType(string Key, string Name, string Category, int Width, int Depth, int Height,
    Func<double, double, double, IEnumerable<FurnitureBox>> Shape)
{
    public IReadOnlyList<FurnitureBox> Boxes(double width, double depth, double height) => Shape(width, depth, height).ToList();
}

/// <summary>
/// Built-in furniture made of simple boxes (docs/06-rendering.md → Möbel). Shapes scale with the chosen size;
/// fixed details (legs, frames) keep their thickness.
/// </summary>
public static class FurnitureCatalog
{
    public const string Fabric = "furniture_fabric";
    public const string Wood = "furniture_wood";
    public const string White = "furniture_white";
    public const string Dark = "furniture_dark";
    public const string Ceramic = "furniture_ceramic";

    /// <summary>Key of the installation lining (Vorwand): a plastered block in front of a wall that hides pipes.</summary>
    public const string Lining = "lining";

    /// <summary>The lining is plastered like a wall (same material key as walls in the 3D view).</summary>
    public const string LiningMaterial = "wall";

    public static IReadOnlyList<FurnitureType> All { get; } =
    [
        new("sofa", "Sofa", "Wohnen", 2200, 950, 850, (w, d, h) => Seating(w, d, h)),
        new("armchair", "Sessel", "Wohnen", 900, 900, 850, (w, d, h) => Seating(w, d, h)),
        new("coffee_table", "Couchtisch", "Wohnen", 1100, 600, 420, (w, d, h) => Table(w, d, h, 40)),
        new("sideboard", "Sideboard", "Wohnen", 1800, 450, 800, (w, d, h) => Cabinet(w, d, h, White)),
        new("shelf", "Regal", "Wohnen", 1000, 350, 2000, (w, d, h) => Shelf(w, d, h)),
        new("dining_table", "Esstisch", "Essen", 1800, 900, 750, (w, d, h) => Table(w, d, h, 40)),
        new("chair", "Stuhl", "Essen", 450, 500, 900, (w, d, h) => Chair(w, d, h)),
        new("double_bed", "Doppelbett", "Schlafen", 1800, 2100, 900, (w, d, h) => Bed(w, d, h, 2)),
        new("single_bed", "Einzelbett", "Schlafen", 900, 2000, 900, (w, d, h) => Bed(w, d, h, 1)),
        new("bedside_table", "Nachttisch", "Schlafen", 500, 400, 500, (w, d, h) => Cabinet(w, d, h, White)),
        new("wardrobe", "Kleiderschrank", "Schlafen", 2000, 600, 2200, (w, d, h) => Wardrobe(w, d, h)),
        new("desk", "Schreibtisch", "Arbeiten", 1600, 800, 750, (w, d, h) => Desk(w, d, h)),
        new("kitchen", "Küchenzeile", "Küche", 2400, 600, 900, (w, d, h) => Kitchen(w, d, h)),
        new("fridge", "Kühlschrank", "Küche", 600, 650, 1850, (w, d, h) => [new(-w / 2, w / 2, -d / 2, d / 2, 0, h, White)]),
        new("bathtub", "Badewanne", "Bad", 1700, 750, 600, (w, d, h) => Tub(w, d, h)),
        new("shower", "Duschwanne", "Bad", 900, 900, 100, (w, d, h) => Tub(w, d, h)),
        new("washbasin", "Waschtisch", "Bad", 600, 450, 850, (w, d, h) => Washbasin(w, d, h)),
        new("toilet", "WC", "Bad", 380, 650, 800, (w, d, h) => Toilet(w, d, h)),
        new(Lining, "Vorwand (Leitungen)", "Ausbau", 1200, 200, 1200, (w, d, h) => [new(-w / 2, w / 2, -d / 2, d / 2, 0, h, LiningMaterial)]),
    ];

    public static bool IsLining(Furniture f) => f.Type == Lining;

    public static FurnitureType? Find(string key) => All.FirstOrDefault(t => t.Key == key);

    private static IEnumerable<FurnitureBox> Seating(double w, double d, double h)
    {
        var arm = Math.Min(200, w / 5);
        var back = Math.Min(220, d / 4);
        var seat = Math.Min(420, h * 0.5);
        yield return new(-w / 2 + arm, w / 2 - arm, -d / 2, d / 2 - back, 0, seat, Fabric);
        yield return new(-w / 2, w / 2, d / 2 - back, d / 2, 0, h, Fabric);
        yield return new(-w / 2, -w / 2 + arm, -d / 2, d / 2 - back, 0, seat + (h - seat) * 0.5, Fabric);
        yield return new(w / 2 - arm, w / 2, -d / 2, d / 2 - back, 0, seat + (h - seat) * 0.5, Fabric);
    }

    private static IEnumerable<FurnitureBox> Legs(double w, double d, double top, double inset, double size, string material)
    {
        foreach (var sx in new[] { -1, 1 })
            foreach (var sy in new[] { -1, 1 })
            {
                var x = sx * (w / 2 - inset - size / 2);
                var y = sy * (d / 2 - inset - size / 2);
                yield return new(x - size / 2, x + size / 2, y - size / 2, y + size / 2, 0, top, material);
            }
    }

    private static IEnumerable<FurnitureBox> Table(double w, double d, double h, double top)
    {
        yield return new(-w / 2, w / 2, -d / 2, d / 2, h - top, h, Wood);
        foreach (var leg in Legs(w, d, h - top, 50, 60, Wood)) yield return leg;
    }

    private static IEnumerable<FurnitureBox> Cabinet(double w, double d, double h, string material)
    {
        yield return new(-w / 2, w / 2, -d / 2, d / 2, 0, h, material);
    }

    private static IEnumerable<FurnitureBox> Shelf(double w, double d, double h)
    {
        const double t = 25;
        yield return new(-w / 2, -w / 2 + t, -d / 2, d / 2, 0, h, Wood);
        yield return new(w / 2 - t, w / 2, -d / 2, d / 2, 0, h, Wood);
        var boards = Math.Max(2, (int)Math.Round(h / 380));
        for (var i = 0; i <= boards; i++)
        {
            var z = Math.Min(i * (h - t) / boards, h - t);
            yield return new(-w / 2 + t, w / 2 - t, -d / 2, d / 2, z, z + t, Wood);
        }
    }

    private static IEnumerable<FurnitureBox> Chair(double w, double d, double h)
    {
        var seat = Math.Min(470, h * 0.52);
        yield return new(-w / 2, w / 2, -d / 2, d / 2, seat - 40, seat, Wood);
        foreach (var leg in Legs(w, d, seat - 40, 20, 40, Wood)) yield return leg;
        yield return new(-w / 2, w / 2, d / 2 - 40, d / 2, seat, h, Wood);
    }

    private static IEnumerable<FurnitureBox> Bed(double w, double d, double h, int pillows)
    {
        const double head = 60;
        var frame = Math.Min(300, h / 3);
        var mattress = frame + Math.Min(200, h / 4);
        yield return new(-w / 2, w / 2, -d / 2, d / 2 - head, 0, frame, Wood);
        yield return new(-w / 2 + 20, w / 2 - 20, -d / 2 + 20, d / 2 - head, frame, mattress, White);
        yield return new(-w / 2, w / 2, d / 2 - head, d / 2, 0, h, Wood);
        var pw = (w - 40) / pillows;
        for (var i = 0; i < pillows; i++)
        {
            var x0 = -w / 2 + 20 + i * pw;
            yield return new(x0 + 60, x0 + pw - 60, d / 2 - head - 450, d / 2 - head - 50, mattress, mattress + 100, Fabric);
        }
        // Blanket over the lower two thirds.
        yield return new(-w / 2 + 10, w / 2 - 10, -d / 2 + 10, d / 2 - head - 600, mattress, mattress + 30, Fabric);
    }

    private static IEnumerable<FurnitureBox> Wardrobe(double w, double d, double h)
    {
        yield return new(-w / 2, w / 2, -d / 2 + 20, d / 2, 0, h, White);
        var doors = Math.Max(1, (int)Math.Round(w / 500));
        var dw = w / doors;
        for (var i = 0; i < doors; i++)
        {
            var x0 = -w / 2 + i * dw;
            yield return new(x0 + 5, x0 + dw - 5, -d / 2, -d / 2 + 20, 80, h - 20, White);
        }
    }

    private static IEnumerable<FurnitureBox> Desk(double w, double d, double h)
    {
        yield return new(-w / 2, w / 2, -d / 2, d / 2, h - 30, h, Wood);
        yield return new(-w / 2, -w / 2 + 30, -d / 2 + 30, d / 2 - 30, 0, h - 30, White);
        yield return new(w / 2 - 30, w / 2, -d / 2 + 30, d / 2 - 30, 0, h - 30, White);
    }

    private static IEnumerable<FurnitureBox> Kitchen(double w, double d, double h)
    {
        const double top = 40;
        yield return new(-w / 2, w / 2, -d / 2 + 50, d / 2, 100, h - top, White);
        yield return new(-w / 2, w / 2, -d / 2 + 100, d / 2, 0, 100, Dark); // plinth
        yield return new(-w / 2, w / 2, -d / 2, d / 2, h - top, h, Dark);   // worktop
        // Hob and sink as flat marks on the worktop.
        if (w >= 1200)
        {
            yield return new(-w / 2 + 300, -w / 2 + 900, -d / 2 + 60, d / 2 - 60, h, h + 5, Ceramic);
            yield return new(w / 2 - 900, w / 2 - 300, -d / 2 + 60, d / 2 - 60, h, h + 5, Dark);
        }
    }

    private static IEnumerable<FurnitureBox> Tub(double w, double d, double h)
    {
        var rim = Math.Min(70, Math.Min(w, d) / 6);
        var bottom = Math.Min(60, h / 2);
        yield return new(-w / 2, w / 2, -d / 2, d / 2, 0, bottom, Ceramic);
        yield return new(-w / 2, w / 2, -d / 2, -d / 2 + rim, bottom, h, Ceramic);
        yield return new(-w / 2, w / 2, d / 2 - rim, d / 2, bottom, h, Ceramic);
        yield return new(-w / 2, -w / 2 + rim, -d / 2 + rim, d / 2 - rim, bottom, h, Ceramic);
        yield return new(w / 2 - rim, w / 2, -d / 2 + rim, d / 2 - rim, bottom, h, Ceramic);
    }

    private static IEnumerable<FurnitureBox> Washbasin(double w, double d, double h)
    {
        yield return new(-w / 2, w / 2, -d / 2 + 20, d / 2, h - 550, h - 150, Wood);
        yield return new(-w / 2, w / 2, -d / 2, d / 2, h - 150, h, Ceramic);
    }

    private static IEnumerable<FurnitureBox> Toilet(double w, double d, double h)
    {
        var tank = Math.Min(180, d / 3);
        var seat = Math.Min(420, h * 0.55);
        yield return new(-w / 2 + 30, w / 2 - 30, -d / 2, d / 2 - tank, 0, seat, Ceramic);
        yield return new(-w / 2, w / 2, d / 2 - tank, d / 2, 0, h, Ceramic);
    }
}
