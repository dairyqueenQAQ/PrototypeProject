using UnityEngine;

namespace Prototype.SandIce
{
    /// <summary>Paper-and-pencil palette, close to the reference: graphite ink, pale washes, a few warm accents.</summary>
    public static class Pal
    {
        public static Color Hex(string h, float a = 1f)
        {
            ColorUtility.TryParseHtmlString("#" + h, out var c);
            c.a = a;
            return c;
        }

        public static Color A(Color c, float a)
        {
            c.a = a;
            return c;
        }

        public static readonly Color Paper = Hex("EEEAE1");
        public static readonly Color Ink = Hex("383634", 0.9f);
        public static readonly Color InkSoft = Hex("383634", 0.38f);
        public static readonly Color InkFaint = Hex("383634", 0.15f);

        public static readonly Color Sand = Hex("D8C49D");
        public static readonly Color SandDark = Hex("A68C64");
        public static readonly Color SandLight = Hex("F0E4C9");
        public static readonly Color SandGround = Hex("E7D8B7");
        public static readonly Color OldSand = Hex("BCA47E");

        public static readonly Color Snow = Hex("F8F9F9");
        public static readonly Color SnowShade = Hex("D2DEE3");
        public static readonly Color Rock = Hex("DEDBD4");
        public static readonly Color Ice = Hex("C3E1E8");
        public static readonly Color IceDeep = Hex("8DBDC9");
        public static readonly Color ColdWater = Hex("5C8C9B");
        public static readonly Color Sea = Hex("A4CECD");

        public static readonly Color Yellow = Hex("F2C94C");
        public static readonly Color Coral = Hex("E2796B");
        public static readonly Color Teal = Hex("8FC6C9");
        public static readonly Color Pink = Hex("F1C7C3");
        public static readonly Color Wood = Hex("C2A67F");
        public static readonly Color WoodDark = Hex("8C7152");
        public static readonly Color Leaf = Hex("9DBB8E");
    }

    /// <summary>Sorting orders. Props sit behind the ground so its pencil edge runs over their feet.</summary>
    public static class Z
    {
        public const int Paper = -1000, Sky = -900, Clouds = -880, Far = -850, Near = -800;
        public const int Pine = -14, Post = -12, Gate = -11, Prop = -10, Rope = -10, Beam = -9;
        public const int HoleSand = -5, HoleWater = -4;
        public const int Ground = 0, Shell = 2, Streak = 3, Pile = 4, Sea = 5, Pan = 6, Rim = 7;
        public const int Friend = 18, Hero = 20, Bird = 25, Grain = 30;
    }

    /// <summary>Hand-drawn helpers on top of Raster: overshooting pencil lines, wobbly outlines, hatching, stipple.</summary>
    public static class Sketch
    {
        static float Rnd(System.Random r) => (float)r.NextDouble();

        public static float SMin(float a, float b, float k)
        {
            float h = Mathf.Clamp01(0.5f + 0.5f * (b - a) / k);
            return Mathf.Lerp(b, a, h) - k * h * (1f - h);
        }

        public static float Ellipse(float x, float y, float cx, float cy, float rx, float ry)
        {
            float dx = (x - cx) / rx, dy = (y - cy) / ry;
            return (Mathf.Sqrt(dx * dx + dy * dy) - 1f) * Mathf.Min(rx, ry);
        }

        static float Noise(float x, float y, float seed) =>
            (Mathf.PerlinNoise(x * 5.3f + seed * 13.1f, y * 5.3f - seed * 7.7f) - 0.5f) * 2f;

        /// <summary>A pencil line that overshoots its ends a little and gets a second, fainter pass.</summary>
        public static void Line(Raster r, Vector2 a, Vector2 b, float w, Color c, int seed, float over = 0.06f)
        {
            var rng = new System.Random(seed);
            Vector2 d = (b - a).sqrMagnitude > 1e-8f ? (b - a).normalized : Vector2.right;
            float o1 = over * (0.3f + Rnd(rng)), o2 = over * (0.3f + Rnd(rng));
            Vector2 J() => new Vector2(Rnd(rng) - 0.5f, Rnd(rng) - 0.5f) * 0.018f;
            Vector2 a1 = a - d * o1 + J(), b1 = b + d * o2 + J();
            r.Line(a1.x, a1.y, b1.x, b1.y, w, c);
            Vector2 a2 = a - d * o1 * 0.3f + J(), b2 = b + d * o2 * 0.4f + J();
            r.Line(a2.x, a2.y, b2.x, b2.y, w * 0.55f, Pal.A(c, c.a * 0.4f));
        }

        public static void Poly(Raster r, Vector2[] p, bool closed, float w, Color c, int seed, float over = 0.06f)
        {
            int n = closed ? p.Length : p.Length - 1;
            for (int i = 0; i < n; i++) Line(r, p[i], p[(i + 1) % p.Length], w, c, seed + i * 31, over);
        }

        /// <summary>Plain connected polyline (no overshoot) for long curves such as the ground edge.</summary>
        public static void Curve(Raster r, System.Collections.Generic.IList<Vector2> p, float w, Color c)
        {
            for (int i = 0; i + 1 < p.Count; i++) r.Line(p[i].x, p[i].y, p[i + 1].x, p[i + 1].y, w, c);
        }

        /// <summary>Wobbly outline drawn twice, like a quick pencil contour.</summary>
        public static void Outline(Raster r, Sdf sdf, float w, Color c, float seed = 0f, float wobble = 0.014f)
        {
            r.Fill((x, y) => Mathf.Abs(sdf(x, y) + wobble * Noise(x, y, seed)) - w * 0.5f,
                r.MinX, r.MinY, r.MaxX, r.MaxY, c);
            r.Fill((x, y) => Mathf.Abs(sdf(x, y) + wobble * 1.6f * Noise(x, y, seed + 3.3f) + 0.006f) - w * 0.22f,
                r.MinX, r.MinY, r.MaxX, r.MaxY, Pal.A(c, c.a * 0.45f));
        }

        /// <summary>Flat watercolour wash with a slightly darker pooled edge.</summary>
        public static void Wash(Raster r, Sdf sdf, Color c, float edge = 0.07f, float edgeAlpha = 0.3f)
        {
            r.Fill(sdf, r.MinX, r.MinY, r.MaxX, r.MaxY, c);
            var dark = new Color(c.r * 0.82f, c.g * 0.8f, c.b * 0.78f, edgeAlpha);
            float ppu = r.Ppu;
            r.Shade((x, y) =>
            {
                float d = sdf(x, y);
                float cov = Mathf.Clamp01(0.5f - d * ppu);
                if (cov <= 0f) return 0f;
                return cov * (1f - Mathf.Clamp01(-d / edge));
            }, r.MinX, r.MinY, r.MaxX, r.MaxY, dark);
        }

        /// <summary>Parallel pencil strokes clipped to a region.</summary>
        public static void Hatch(Raster r, Sdf region, float spacing, float angleDeg, float w, Color c)
        {
            float a = angleDeg * Mathf.Deg2Rad, nx = -Mathf.Sin(a), ny = Mathf.Cos(a);
            r.Fill((x, y) =>
            {
                float t = (x * nx + y * ny) / spacing;
                float f = Mathf.Abs(t - Mathf.Round(t)) * spacing - w * 0.5f;
                return Mathf.Max(f, region(x, y));
            }, r.MinX, r.MinY, r.MaxX, r.MaxY, c);
        }

        /// <summary>Random dots inside a region (sand grain, speckle).</summary>
        public static void Stipple(Raster r, Sdf region, int count, float rMin, float rMax, Color c, int seed)
        {
            var rng = new System.Random(seed);
            for (int i = 0; i < count; i++)
            {
                float x = Mathf.Lerp(r.MinX, r.MaxX, Rnd(rng)), y = Mathf.Lerp(r.MinY, r.MaxY, Rnd(rng));
                float rad = Mathf.Lerp(rMin, rMax, Rnd(rng));
                if (region(x, y) > -rad) continue;
                var col = c;
                col.a *= 0.55f + 0.45f * Rnd(rng);
                r.Circle(x, y, rad, col);
            }
        }

        /// <summary>A short squiggle (steam, vapour), like the smoke lines in the reference.</summary>
        public static void Squiggle(Raster r, float x, float y0, float y1, float amp, float waves, float w, Color c)
        {
            int n = 24;
            Vector2 prev = new Vector2(x, y0);
            for (int i = 1; i <= n; i++)
            {
                float t = i / (float)n;
                var p = new Vector2(x + Mathf.Sin(t * waves * Mathf.PI * 2f) * amp * (0.4f + t * 0.6f), Mathf.Lerp(y0, y1, t));
                r.Line(prev.x, prev.y, p.x, p.y, w, Pal.A(c, c.a * (1f - t * 0.6f)));
                prev = p;
            }
        }
    }
}
