using Godot;

namespace Hausplaner.App.View3D;

/// <summary>
/// Procedural, seamlessly tiling textures for the material presets (docs/06-rendering.md → Materialien): wood planks,
/// tiles, slate, terrazzo, concrete, carpet, brick, plaster, grass. Generated once in code, so the app needs no image
/// assets. The meshes' UVs are in metres; <see cref="Pattern.Size"/> says how many metres one texture covers.
/// </summary>
public static class Textures
{
    public sealed record Pattern(Image Image, Vector2 Size);

    private const int Res = 512;

    public static Pattern? Create(string key) => key switch
    {
        "floor" => Planks(new Color("d9c29b"), 0.06f, 1),
        "oak" => Planks(new Color("c49a63"), 0.08f, 2),
        "walnut" => Planks(new Color("6f4a32"), 0.07f, 3),
        "stair" => Planks(new Color("c49a63"), 0.08f, 4, plankWidth: 0.28f),
        "wood_wall" => Planks(new Color("b48a5a"), 0.09f, 5, plankWidth: 0.14f),
        "roof_under" => Planks(new Color("dcc7a1"), 0.06f, 6, plankWidth: 0.12f),
        "tile" => Tiles(new Color("e6e5df"), new Color("c9c7c0"), 0.6f, 0.6f, 0.004f, 0.03f, 7),
        "slate" => Tiles(new Color("55585c"), new Color("3a3c3f"), 0.8f, 0.4f, 0.003f, 0.10f, 8, stoneNoise: 0.12f),
        "terrazzo" => Terrazzo(9),
        "concrete" => Noisy(new Color("b4b2ad"), 0.08f, 2.0f, 10),
        "concrete_wall" => Noisy(new Color("a9a8a4"), 0.09f, 2.0f, 11),
        "carpet" => Noisy(new Color("8d9aa5"), 0.10f, 0.5f, 12, fine: true),
        "brick" => Bricks(13),
        "wall" => Noisy(new Color("f2f0eb"), 0.025f, 1.5f, 14),
        "plaster_sand" => Noisy(new Color("e8dcc2"), 0.03f, 1.5f, 15),
        "plaster_grey" => Noisy(new Color("b9bbbb"), 0.03f, 1.5f, 16),
        "ground" => Noisy(new Color("a9b98f"), 0.16f, 4.0f, 17, fine: true),
        "roof" => RoofTiles(18),
        _ => null,
    };

    // ---- patterns ----

    /// <summary>Planks along U, staggered, with grain streaks and a dark joint.</summary>
    private static Pattern Planks(Color baseColor, float variation, int seed, float plankWidth = 0.18f)
    {
        const float length = 1.44f;
        var rows = Math.Max(2, (int)Math.Round(length / plankWidth));
        var size = new Vector2(length, rows * plankWidth);
        var noise = new TileNoise(seed, Res);
        var rng = new Random(seed);
        var rowShift = Enumerable.Range(0, rows).Select(_ => (float)rng.NextDouble()).ToArray();
        var plankTone = Enumerable.Range(0, rows * 4).Select(_ => (float)(rng.NextDouble() * 2 - 1)).ToArray();
        return Paint(size, (u, v) =>
        {
            var row = Math.Min(rows - 1, (int)(v / size.Y * rows));
            var inRow = v / size.Y * rows - row;
            var along = Frac(u / length + rowShift[row]) * 2; // two planks per row
            var plank = (int)along;
            var inPlank = along - plank;
            var tone = plankTone[row * 4 + plank] * variation;
            var grain = noise.Sample(u / size.X * 2, v / size.Y * rows * 6, 4) - 0.5f;
            var c = Shade(baseColor, tone + grain * variation * 1.6f);
            var joint = inRow < 0.012f || inRow > 0.988f || inPlank < 0.004f || inPlank > 0.996f;
            return joint ? Shade(baseColor, -0.35f) : c;
        });
    }

    /// <summary>Rectangular tiles in a stack bond with grout lines.</summary>
    private static Pattern Tiles(Color tile, Color grout, float w, float h, float groutWidth, float variation, int seed, float stoneNoise = 0)
    {
        var cols = Math.Max(2, (int)Math.Round(1.2f / w));
        var rows = Math.Max(2, (int)Math.Round(1.2f / h));
        var size = new Vector2(cols * w, rows * h);
        var noise = new TileNoise(seed, Res);
        var rng = new Random(seed);
        var tones = Enumerable.Range(0, cols * rows).Select(_ => (float)(rng.NextDouble() * 2 - 1) * variation).ToArray();
        return Paint(size, (u, v) =>
        {
            var cx = u / w;
            var cy = v / h;
            var (ix, iy) = ((int)cx % cols, (int)cy % rows);
            var fx = (cx - (int)cx) * w;
            var fy = (cy - (int)cy) * h;
            if (fx < groutWidth / 2 || fx > w - groutWidth / 2 || fy < groutWidth / 2 || fy > h - groutWidth / 2) return grout;
            var n = stoneNoise > 0 ? (noise.Sample(u / size.X, v / size.Y, 6) - 0.5f) * stoneNoise * 2 : 0;
            return Shade(tile, tones[iy * cols + ix] + n);
        });
    }

    private static Pattern Terrazzo(int seed)
    {
        var rng = new Random(seed);
        var pixels = new Color[Res * Res];
        Array.Fill(pixels, new Color("e9e5dc"));
        Color[] chips = [new("8b8378"), new("c7b8a3"), new("5d5a55"), new("d6cbbb"), new("a36b4f")];
        for (var i = 0; i < 2200; i++)
        {
            var color = chips[rng.Next(chips.Length)];
            var r = 1 + rng.Next(5);
            var (x, y) = (rng.Next(Res), rng.Next(Res));
            for (var dy = -r; dy <= r; dy++)
                for (var dx = -r; dx <= r; dx++)
                    if (dx * dx + dy * dy <= r * r)
                        pixels[(y + dy + Res) % Res * Res + (x + dx + Res) % Res] = color;
        }
        return new Pattern(ToImage(pixels), new Vector2(1, 1));
    }

    private static Pattern Noisy(Color baseColor, float amount, float metres, int seed, bool fine = false)
    {
        var noise = new TileNoise(seed, Res);
        return Paint(new Vector2(metres, metres), (u, v) =>
        {
            var n = noise.Sample(u / metres, v / metres, fine ? 6 : 4, fine ? 16 : 4) - 0.5f;
            return Shade(baseColor, n * amount * 2);
        });
    }

    /// <summary>Clinker bricks 240 × 71 mm with 10 mm joints in a running bond.</summary>
    private static Pattern Bricks(int seed)
    {
        const float brick = 0.25f, course = 0.0833f, joint = 0.01f;
        var size = new Vector2(brick * 4, course * 12);
        var rng = new Random(seed);
        var tones = Enumerable.Range(0, 4 * 12 * 2).Select(_ => (float)(rng.NextDouble() * 2 - 1) * 0.12f).ToArray();
        var noise = new TileNoise(seed, Res);
        var mortar = new Color("c9c3b8");
        var clay = new Color("9a4b33");
        return Paint(size, (u, v) =>
        {
            var row = (int)(v / course) % 12;
            var shifted = u + (row % 2 == 1 ? brick / 2 : 0);
            var col = (int)(shifted / brick) % 4;
            var fx = shifted % brick;
            var fy = v % course;
            if (fx < joint || fy < joint) return mortar;
            var n = (noise.Sample(u / size.X, v / size.Y, 5) - 0.5f) * 0.15f;
            return Shade(clay, tones[row * 4 + col] + n);
        });
    }

    private static Pattern RoofTiles(int seed)
    {
        const float w = 0.3f, h = 0.33f;
        var size = new Vector2(w * 4, h * 4);
        var rng = new Random(seed);
        var tones = Enumerable.Range(0, 16).Select(_ => (float)(rng.NextDouble() * 2 - 1) * 0.08f).ToArray();
        var clay = new Color("a4533c");
        return Paint(size, (u, v) =>
        {
            var row = (int)(v / h) % 4;
            var col = (int)(u / w) % 4;
            var fy = v % h / h;
            var fx = u % w / w;
            // A darker band at the lower edge of each row and a rounded hump across each tile.
            var hump = (float)Math.Cos((fx - 0.5f) * Math.PI) * 0.12f - 0.06f;
            var edge = fy < 0.08f ? -0.3f : 0;
            return Shade(clay, tones[row * 4 + col] + hump + edge);
        });
    }

    // ---- helpers ----

    private static Pattern Paint(Vector2 size, Func<float, float, Color> color)
    {
        var pixels = new Color[Res * Res];
        for (var y = 0; y < Res; y++)
            for (var x = 0; x < Res; x++)
                pixels[y * Res + x] = color((x + 0.5f) / Res * size.X, (y + 0.5f) / Res * size.Y);
        return new Pattern(ToImage(pixels), size);
    }

    private static Image ToImage(Color[] pixels)
    {
        var data = new byte[pixels.Length * 3];
        for (var i = 0; i < pixels.Length; i++)
        {
            data[i * 3] = (byte)Math.Clamp(pixels[i].R8, 0, 255);
            data[i * 3 + 1] = (byte)Math.Clamp(pixels[i].G8, 0, 255);
            data[i * 3 + 2] = (byte)Math.Clamp(pixels[i].B8, 0, 255);
        }
        var image = Image.CreateFromData(Res, Res, false, Image.Format.Rgb8, data);
        image.GenerateMipmaps();
        return image;
    }

    private static float Frac(float x) => x - MathF.Floor(x);

    /// <summary>Lighter (positive) or darker (negative) version of a colour.</summary>
    private static Color Shade(Color c, float amount) =>
        amount >= 0 ? c.Lerp(Colors.White, Math.Min(1, amount)) : c.Lerp(Colors.Black, Math.Min(1, -amount));

    /// <summary>Periodic value noise on the unit square (wraps at 0/1 in both directions), summed over octaves.</summary>
    private sealed class TileNoise
    {
        private readonly float[] _lattice;
        private readonly int _n;

        public TileNoise(int seed, int resolution)
        {
            _n = 256;
            var rng = new Random(seed * 7919);
            _lattice = Enumerable.Range(0, _n * _n).Select(_ => (float)rng.NextDouble()).ToArray();
        }

        /// <param name="u">0..1 across the texture (stretched values repeat).</param>
        /// <param name="octaves">Number of octaves, each with twice the frequency.</param>
        /// <param name="baseFreq">Cells across the texture at the first octave (power of two keeps it seamless).</param>
        public float Sample(float u, float v, int octaves, int baseFreq = 4)
        {
            float sum = 0, amp = 0.5f, norm = 0;
            var freq = baseFreq;
            for (var o = 0; o < octaves && freq <= _n; o++, freq *= 2, amp *= 0.5f)
            {
                sum += amp * Value(u * freq, v * freq, freq);
                norm += amp;
            }
            return sum / norm;
        }

        private float Value(float x, float y, int period)
        {
            var x0 = (int)MathF.Floor(x);
            var y0 = (int)MathF.Floor(y);
            var fx = Smooth(x - x0);
            var fy = Smooth(y - y0);
            float L(int ix, int iy) => _lattice[Mod(iy, period) * _n + Mod(ix, period)];
            var a = L(x0, y0) + (L(x0 + 1, y0) - L(x0, y0)) * fx;
            var b = L(x0, y0 + 1) + (L(x0 + 1, y0 + 1) - L(x0, y0 + 1)) * fx;
            return a + (b - a) * fy;
        }

        private static int Mod(int a, int m) => ((a % m) + m) % m;

        private static float Smooth(float t) => t * t * (3 - 2 * t);
    }
}
