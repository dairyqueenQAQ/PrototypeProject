using System.Collections.Generic;
using UnityEngine;

namespace Prototype.SandIce
{
    /// <summary>
    /// The little things the two friends wear and send each other: the sand person's button eyes and pine cone hat,
    /// the ice person's kelp fringe and pebble eyes, and everything on the photo collage at the end
    /// (drift bottles, letters, the self-portraits). Same pencil-on-paper style as the rest of Paint.
    /// </summary>
    public static partial class Paint
    {
        static readonly Color ButtonFill = Pal.Hex("4A3C34");
        static readonly Color ButtonRim = Pal.Hex("6E5A4C");
        static readonly Color Thread = Pal.Hex("F3E7CF");
        static readonly Color ConeLight = Pal.Hex("B48A5E");
        static readonly Color ConeDark = Pal.Hex("7A5638");
        static readonly Color Kelp = Pal.Hex("7F9A62");
        static readonly Color KelpDark = Pal.Hex("57703F");
        static readonly Color Pebble = Pal.Hex("8F8B86");
        static readonly Color PebbleLight = Pal.Hex("BDB8B1");
        static readonly Color IceInk = Pal.Hex("35545C", 0.9f);

        // ================================================================== drawing helpers (any raster, any place)

        /// <summary>A four-hole sewing button, centre (cx, cy), radius rad.</summary>
        static void DrawButton(Raster r, float cx, float cy, float rad, int seed)
        {
            r.Disc(cx, cy, rad, ButtonFill, Pal.Ink, rad * 0.16f);
            r.Ring(cx, cy, rad * 0.72f, rad * 0.1f, Pal.A(ButtonRim, 0.9f));
            float h = rad * 0.26f, hr = rad * 0.13f;
            Vector2[] holes = { new Vector2(-h, h), new Vector2(h, h), new Vector2(-h, -h), new Vector2(h, -h) };
            foreach (var o in holes) r.Circle(cx + o.x, cy + o.y, hr, Pal.Hex("2A2420"));
            // the thread that sews it on, in a cross
            r.Line(cx - h, cy + h, cx + h, cy - h, rad * 0.11f, Thread);
            r.Line(cx - h, cy - h, cx + h, cy + h, rad * 0.11f, Pal.A(Thread, 0.85f));
            r.Arc(cx, cy, rad * 0.82f, Mathf.PI * 0.55f, Mathf.PI * 0.95f, rad * 0.1f, Pal.A(Color.white, 0.55f));
            Sketch.Outline(r, (x, y) => Raster.SdCircle(x, y, cx, cy, rad), rad * 0.1f, Pal.Ink, seed, rad * 0.06f);
        }

        /// <summary>A pine cone standing on its base at (bx, by), height h, tilted by tilt radians.</summary>
        static void DrawPineCone(Raster r, float bx, float by, float h, float tilt, int seed)
        {
            float w = h * 0.36f;
            float ca = Mathf.Cos(tilt), sa = Mathf.Sin(tilt);
            Vector2 P(float px, float py) => new Vector2(bx + px * ca - py * sa, by + px * sa + py * ca);
            // local coordinates: x across, y up from the base
            Sdf Local(System.Func<float, float, float> f) => (x, y) =>
            {
                float dx = x - bx, dy = y - by;
                return f(dx * ca + dy * sa, -dx * sa + dy * ca);
            };
            var body = Local((x, y) =>
            {
                // egg shape, pointed at the top
                float k = Mathf.Clamp01(y / h);
                float half = w * Mathf.Sin(Mathf.PI * Mathf.Pow(k, 0.8f)) * (1f - 0.25f * k) + 0.01f;
                return Mathf.Max(Mathf.Abs(x) - half, Mathf.Max(h * 0.06f - y, y - h));
            });
            Sketch.Wash(r, body, ConeLight, 0.05f, 0.35f);
            // overlapping scales, row by row from the bottom
            int rows = 6;
            for (int i = 0; i < rows; i++)
            {
                float y = h * (0.14f + i * 0.14f);
                float k = Mathf.Clamp01(y / h);
                float half = w * Mathf.Sin(Mathf.PI * Mathf.Pow(k, 0.8f)) * (1f - 0.25f * k);
                int n = Mathf.Max(2, Mathf.RoundToInt(half * 2f / (h * 0.13f)));
                for (int j = 0; j < n; j++)
                {
                    float x = -half + (j + 0.5f + (i % 2) * 0.5f) * (half * 2f / (n + 0.5f));
                    var c = P(x, y);
                    float sr = h * 0.075f;
                    r.Ellipse(c.x, c.y, sr * 1.05f, sr * 0.7f, Pal.A(ConeDark, 0.55f));
                    r.Arc(c.x, c.y + sr * 0.25f, sr, Mathf.PI * 1.1f, Mathf.PI * 1.9f, h * 0.018f, Pal.A(Pal.Ink, 0.75f));
                    r.Ellipse(c.x - sr * 0.2f, c.y + sr * 0.25f, sr * 0.45f, sr * 0.25f, Pal.A(Pal.SandLight, 0.45f));
                }
            }
            Sketch.Hatch(r, (x, y) => Mathf.Max(body(x, y), (x - bx) * ca + (y - by) * sa - w * 0.15f), h * 0.07f, 60f, h * 0.012f, Pal.A(ConeDark, 0.45f));
            Sketch.Outline(r, body, h * 0.035f, Pal.Ink, seed, h * 0.02f);
            // a little stalk at the base
            var s0 = P(0f, h * 0.06f);
            var s1 = P(h * 0.02f, -h * 0.06f);
            r.InkLine(s0.x, s0.y, s1.x, s1.y, h * 0.05f, Pal.WoodDark, Pal.Ink, h * 0.015f);
        }

        /// <summary>A grey pebble, centre (cx, cy).</summary>
        static void DrawPebble(Raster r, float cx, float cy, float rx, float ry, int seed, Color ink)
        {
            Sdf shape = (x, y) => Sketch.Ellipse(x, y, cx, cy, rx, ry) + Mathf.Min(rx, ry) * 0.12f * (Mathf.PerlinNoise(x * 30f / rx * 0.05f + seed, y * 30f / ry * 0.05f) - 0.5f);
            Sketch.Wash(r, shape, Pebble, Mathf.Min(rx, ry) * 0.5f, 0.45f);
            r.Ellipse(cx - rx * 0.3f, cy + ry * 0.35f, rx * 0.35f, ry * 0.22f, Pal.A(PebbleLight, 0.9f));
            Sketch.Stipple(r, shape, Mathf.RoundToInt(rx * ry * 9000f) + 4, rx * 0.04f, rx * 0.08f, Pal.Hex("5E5A56"), seed);
            Sketch.Outline(r, shape, Mathf.Min(rx, ry) * 0.18f, ink, seed, Mathf.Min(rx, ry) * 0.08f);
        }

        /// <summary>A wavy kelp ribbon along the points (top to bottom), wide at the root and narrowing to the tip.</summary>
        static void DrawKelp(Raster r, IList<Vector2> pts, float w0, float w1, int seed, Color ink)
        {
            int n = pts.Count;
            Sdf ribbon = (x, y) =>
            {
                float best = 1e3f;
                for (int i = 0; i + 1 < n; i++)
                {
                    float t = (i + 0.5f) / (n - 1);
                    float wd = Mathf.Lerp(w0, w1, t) * (1f + 0.18f * Mathf.Sin(t * 19f + seed));
                    best = Mathf.Min(best, Raster.SdSegment(x, y, pts[i].x, pts[i].y, pts[i + 1].x, pts[i + 1].y) - wd);
                }
                return best;
            };
            Sketch.Wash(r, ribbon, Kelp, w0 * 0.6f, 0.4f);
            Sketch.Hatch(r, ribbon, w0 * 0.45f, 70f, w0 * 0.08f, Pal.A(KelpDark, 0.45f));
            for (int i = 0; i + 1 < n; i++)
                r.Line(pts[i].x, pts[i].y, pts[i + 1].x, pts[i + 1].y, w0 * 0.12f, Pal.A(KelpDark, 0.8f));
            Sketch.Outline(r, ribbon, w0 * 0.22f, ink, seed, w0 * 0.12f);
        }

        static List<Vector2> KelpPath(Vector2 root, Vector2 tip, float sway, float waves, int n = 14)
        {
            var p = new List<Vector2>(n);
            var d = tip - root;
            var nrm = new Vector2(-d.y, d.x).normalized;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)(n - 1);
                p.Add(root + d * t + nrm * Mathf.Sin(t * waves * Mathf.PI) * sway * (0.3f + 0.7f * t));
            }
            return p;
        }

        /// <summary>A strand that leaves the root, arches forward over ctrl and falls to the tip, with a little ripple.</summary>
        static List<Vector2> KelpArc(Vector2 root, Vector2 ctrl, Vector2 tip, float ripple, int n = 16)
        {
            var p = new List<Vector2>(n);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)(n - 1);
                var a = Vector2.Lerp(root, ctrl, t);
                var b = Vector2.Lerp(ctrl, tip, t);
                var q = Vector2.Lerp(a, b, t);
                var d = Vector2.Lerp(ctrl - root, tip - ctrl, t).normalized;
                p.Add(q + new Vector2(-d.y, d.x) * Mathf.Sin(t * 3f * Mathf.PI) * ripple * t);
            }
            return p;
        }

        /// <summary>The ice person's two strands of kelp fringe, hanging over the forehead.</summary>
        static void DrawKelpFringe(Raster r, float s, Color ink)
        {
            // rooted on the crown, they arch forward and fall over the forehead like a fringe
            DrawKelp(r, KelpArc(new Vector2(-0.16f * s, 1.43f * s), new Vector2(0.06f * s, 1.6f * s), new Vector2(0.1f * s, 1.12f * s), 0.025f * s), 0.062f * s, 0.028f * s, 3, ink);
            DrawKelp(r, KelpArc(new Vector2(-0.02f * s, 1.47f * s), new Vector2(0.36f * s, 1.56f * s), new Vector2(0.43f * s, 1.12f * s), 0.025f * s), 0.058f * s, 0.026f * s, 7, ink);
        }

        /// <summary>Cheeks and mouth only: the eyes are a button or a pebble, drawn separately.</summary>
        static void FaceNoEyes(Raster r, float ex0, float ex1, float ey)
        {
            r.Ellipse(ex0 - 0.05f, ey - 0.12f, 0.06f, 0.028f, Pal.A(Pal.Coral, 0.35f));
            r.Ellipse(ex1 + 0.06f, ey - 0.14f, 0.05f, 0.026f, Pal.A(Pal.Coral, 0.35f));
            float mx = (ex0 + ex1) * 0.5f;
            r.Arc(mx, ey - 0.07f, 0.045f, Mathf.PI * 1.2f, Mathf.PI * 1.8f, 0.012f, Pal.Ink);
        }

        // ================================================================== props worn by the sand person
        // These are separate sprites so they keep their size while his body shrinks.

        /// <summary>A button eye. Pivot at its centre.</summary>
        public static Sprite ButtonEye(int variant) => Cached("ButtonEye" + variant, () =>
        {
            const float rad = 0.08f;
            var r = new Raster(-rad - 0.03f, -rad - 0.03f, rad + 0.03f, rad + 0.03f, 260f);
            DrawButton(r, 0f, 0f, rad, 11 + variant);
            return r.ToSprite(0f, 0f, true);
        });

        /// <summary>The pine cone he wears on his head. Pivot at its base.</summary>
        public static Sprite PineConeHat() => Cached("PineConeHat", () =>
        {
            var r = new Raster(-0.24f, -0.08f, 0.24f, 0.47f, 220f);
            DrawPineCone(r, 0f, 0f, 0.4f, -0.12f, 21);
            return r.ToSprite(0f, 0f, true);
        });

        // ================================================================== things lying on the snow in chapter 2

        /// <summary>A button lying on the snow, a little sunk in. Pivot at its base.</summary>
        public static Sprite ButtonOnSnow(int variant) => Cached("ButtonOnSnow" + variant, () =>
        {
            const float rad = 0.14f;
            var r = new Raster(-0.28f, -0.06f, 0.28f, rad * 2f + 0.05f, 200f);
            r.Ellipse(0f, 0.012f, 0.25f, 0.05f, Pal.A(Pal.SnowShade, 0.9f));
            DrawButton(r, 0f, rad + 0.005f, rad, 31 + variant);
            r.Ellipse(0f, 0.0f, 0.2f, 0.03f, Pal.A(Pal.Snow, 0.95f));
            return r.ToSprite(0f, 0f, true);
        });

        /// <summary>The pine cone lying on its side in the snow. Pivot at its base.</summary>
        public static Sprite PineConeOnSnow() => Cached("PineConeOnSnow", () =>
        {
            var r = new Raster(-0.42f, -0.06f, 0.42f, 0.4f, 200f);
            r.Ellipse(0f, 0.012f, 0.36f, 0.05f, Pal.A(Pal.SnowShade, 0.9f));
            DrawPineCone(r, -0.24f, 0.17f, 0.5f, -1.38f, 41);
            r.Ellipse(0.05f, 0.0f, 0.27f, 0.028f, Pal.A(Pal.Snow, 0.95f));
            return r.ToSprite(0f, 0f, true);
        });

        /// <summary>A small four-point glint that marks something worth picking up.</summary>
        public static Sprite Glint() => Cached("Glint", () =>
        {
            var r = new Raster(-0.16f, -0.16f, 0.16f, 0.16f, 200f);
            r.Glow(0f, 0f, 0.15f, Pal.A(Pal.Yellow, 0.5f));
            Vector2[] star = { new Vector2(0f, 0.13f), new Vector2(0.025f, 0.025f), new Vector2(0.13f, 0f), new Vector2(0.025f, -0.025f),
                               new Vector2(0f, -0.13f), new Vector2(-0.025f, -0.025f), new Vector2(-0.13f, 0f), new Vector2(-0.025f, 0.025f) };
            r.Poly(Pal.A(Color.white, 0.95f), star);
            Sketch.Poly(r, star, true, 0.008f, Pal.A(Pal.Ink, 0.5f), 5, 0.005f);
            return r.ToSprite(0f, 0f);
        });

        // ================================================================== evening

        /// <summary>A 1×1 world-unit white square (tinted overlays).</summary>
        public static Sprite WhitePixel() => Cached("WhitePixel", () =>
        {
            var r = new Raster(-0.5f, -0.5f, 0.5f, 0.5f, 4f);
            r.Rect(-0.6f, -0.6f, 0.6f, 0.6f, Color.white);
            return r.ToSprite(0f, 0f);
        });

        /// <summary>The evening sky that fills the view behind the ranges: dusky blue, a moon and pencilled stars.</summary>
        public static Sprite NightSky() => Cached("NightSky", () =>
        {
            const float hw = 14f, hh = 8f;
            var r = new Raster(-hw, -hh, hw, hh, 18f);
            var top = Pal.Hex("2E3756");
            var mid = Pal.Hex("5B5F84");
            var low = Pal.Hex("C79A8E");
            r.Sample((x, y) =>
            {
                float k = Mathf.InverseLerp(-hh, hh, y);
                return k < 0.45f ? Color.Lerp(low, mid, k / 0.45f) : Color.Lerp(mid, top, (k - 0.45f) / 0.55f);
            }, -hw, -hh, hw, hh);
            // a few pencil strokes across the sky, like the hatching elsewhere
            Sketch.Hatch(r, (x, y) => y < 1f ? 1f : -1f, 0.6f, 8f, 0.03f, Pal.A(Pal.Hex("1E2440"), 0.12f));
            // stars: dots and a few little crosses
            var rng = new System.Random(77);
            for (int i = 0; i < 70; i++)
            {
                float x = Mathf.Lerp(-hw + 0.3f, hw - 0.3f, Rnd(rng)), y = Mathf.Lerp(-0.5f, hh - 0.3f, Rnd(rng));
                float a = 0.45f + 0.55f * Rnd(rng) * Mathf.InverseLerp(-0.5f, hh, y);
                if (i % 9 == 0)
                {
                    float l = 0.12f + Rnd(rng) * 0.08f;
                    r.Line(x - l, y, x + l, y, 0.035f, Pal.A(Pal.Hex("FFF6D8"), a));
                    r.Line(x, y - l, x, y + l, 0.035f, Pal.A(Pal.Hex("FFF6D8"), a));
                }
                else r.Circle(x, y, 0.025f + Rnd(rng) * 0.04f, Pal.A(Pal.Hex("FFF6D8"), a));
            }
            return r.ToSprite(0f, 0f);
        });

        /// <summary>The moon with its glow; drawn in front of the evening tint so it stays bright. Pivot at its centre.</summary>
        public static Sprite Moon() => Cached("Moon", () =>
        {
            var r = new Raster(-2.5f, -2.5f, 2.5f, 2.5f, 40f);
            float mx = 0f, my = 0f, mr = 0.75f;
            r.Glow(mx, my, 2.4f, Pal.A(Pal.Hex("FFF1C7"), 0.3f));
            Sdf moon = (x, y) => Raster.SdCircle(x, y, mx, my, mr);
            Sketch.Wash(r, moon, Pal.Hex("FBF1D2"), 0.12f, 0.35f);
            r.Circle(mx + 0.22f, my + 0.18f, 0.13f, Pal.A(Pal.Hex("D9CFAF"), 0.7f));
            r.Circle(mx - 0.25f, my - 0.2f, 0.09f, Pal.A(Pal.Hex("D9CFAF"), 0.7f));
            r.Circle(mx + 0.05f, my - 0.38f, 0.06f, Pal.A(Pal.Hex("D9CFAF"), 0.6f));
            Sketch.Outline(r, moon, 0.05f, Pal.A(Pal.Ink, 0.8f), 3f, 0.025f);
            return r.ToSprite(0f, 0f);
        });

        // ================================================================== sand left on the snow

        /// <summary>A flat smear of sand lying on the snow (no heap). Pivot at its middle, on the ground line.</summary>
        public static Sprite SandStain(int variant) => Cached("SandStain" + variant, () =>
        {
            float w = 0.42f + 0.06f * variant;
            var r = new Raster(-w - 0.14f, -0.07f, w + 0.14f, 0.07f, 110f);
            float seed = 7.1f + variant * 2.3f;
            Sdf shape = (x, y) =>
            {
                float d = Sketch.Ellipse(x, y, 0.02f * variant, 0.004f, w, 0.042f + 0.005f * variant);
                d = Sketch.SMin(d, Sketch.Ellipse(x, y, -w * 0.45f, 0.008f, w * 0.4f, 0.034f), 0.03f);
                return d + 0.012f * (Mathf.PerlinNoise(x * 11f + seed, seed) - 0.5f);
            };
            Sketch.Wash(r, shape, Pal.Sand, 0.03f, 0.6f);
            Sketch.Stipple(r, shape, 140, 0.006f, 0.013f, Pal.SandDark, 70 + variant);
            Sketch.Outline(r, shape, 0.014f, Pal.A(Pal.InkSoft, 0.9f), seed, 0.005f);
            // a few loose grains scattered past its edge
            var rng = new System.Random(90 + variant);
            for (int i = 0; i < 9; i++)
            {
                float gx = ((float)rng.NextDouble() * 2f - 1f) * (w + 0.1f), gy = ((float)rng.NextDouble() - 0.5f) * 0.05f;
                if (shape(gx, gy) < 0.005f) continue;
                r.Circle(gx, gy, 0.008f + (float)rng.NextDouble() * 0.007f, Pal.A(Pal.SandDark, 0.85f));
            }
            return r.ToSprite(0f, 0f, true);
        });

        // ================================================================== the photo collage at the end

        /// <summary>A drift bottle with a cork, a string and something inside. item: 0 cone, 1 button, 2 pebble, 3 kelp.</summary>
        public static Sprite DriftBottle(int item) => Cached("DriftBottle" + item, () =>
        {
            var r = new Raster(-0.36f, -0.05f, 0.36f, 1.12f, 220f);
            var ink = IceInk;
            Sdf glass = (x, y) => Sketch.SMin(Raster.SdBox(x, y, 0f, 0.34f, 0.24f, 0.32f, 0.11f), Raster.SdBox(x, y, 0f, 0.8f, 0.085f, 0.18f, 0.03f), 0.09f);
            // what is inside, drawn first so the glass tints it
            bool sandGift = item <= 1;
            Sdf floorSdf = (x, y) => Mathf.Max(glass(x, y) + 0.025f, y - (0.1f + 0.02f * Mathf.Sin(x * 22f)));
            r.Fill(floorSdf, r.MinX, r.MinY, r.MaxX, r.MaxY, sandGift ? Pal.Sand : Pal.A(Pal.Snow, 0.95f));
            Sketch.Stipple(r, floorSdf, 60, 0.004f, 0.009f, sandGift ? Pal.SandDark : Pal.SnowShade, 3 + item);
            switch (item)
            {
                case 0: DrawPineCone(r, 0.02f, 0.11f, 0.42f, 0.18f, 51); break;
                case 1: DrawButton(r, 0f, 0.3f, 0.13f, 52); break;
                case 2: DrawPebble(r, 0f, 0.24f, 0.15f, 0.11f, 53, Pal.Ink); break;
                default:
                    DrawKelp(r, KelpPath(new Vector2(-0.08f, 0.12f), new Vector2(0.06f, 0.6f), 0.06f, 1.8f), 0.05f, 0.025f, 54, Pal.Ink);
                    break;
            }
            Sketch.Wash(r, glass, Pal.A(Pal.Sea, 0.38f), 0.06f, 0.35f);
            // highlights on the glass
            r.Line(-0.17f, 0.15f, -0.17f, 0.52f, 0.03f, Pal.A(Color.white, 0.75f));
            r.Line(-0.12f, 0.58f, -0.1f, 0.62f, 0.022f, Pal.A(Color.white, 0.7f));
            r.Line(-0.04f, 0.72f, -0.04f, 0.9f, 0.016f, Pal.A(Color.white, 0.7f));
            Sketch.Outline(r, glass, 0.022f, ink, 4 + item, 0.008f);
            // cork
            r.Box(-0.075f, 0.95f, 0.075f, 1.08f, Pal.Wood, Pal.Ink, 0.014f, 0.02f);
            Sketch.Stipple(r, (x, y) => Raster.SdBox(x, y, 0f, 1.015f, 0.06f, 0.055f), 25, 0.004f, 0.008f, Pal.WoodDark, 7 + item);
            // string round the neck with a little paper tag
            r.Line(-0.1f, 0.86f, 0.1f, 0.88f, 0.018f, Pal.Coral);
            r.Polyline(0.012f, Pal.Coral, new Vector2(0.09f, 0.87f), new Vector2(0.2f, 0.74f), new Vector2(0.24f, 0.66f));
            Vector2[] tag = { new Vector2(0.18f, 0.66f), new Vector2(0.32f, 0.62f), new Vector2(0.3f, 0.5f), new Vector2(0.16f, 0.54f) };
            r.Poly(Pal.Hex("FBF8F1"), tag);
            Sketch.Poly(r, tag, true, 0.01f, Pal.Ink, 60 + item, 0.012f);
            r.Line(0.2f, 0.59f, 0.28f, 0.57f, 0.008f, Pal.InkSoft);
            return r.ToSprite(0f, 0f, true);
        });

        /// <summary>A letter sheet covered in handwriting, with its envelope tucked behind.</summary>
        public static Sprite LetterSheet(int variant) => Cached("LetterSheet" + variant, () =>
        {
            var r = new Raster(-0.75f, -0.6f, 0.75f, 0.6f, 200f);
            var rng = new System.Random(80 + variant);
            // envelope peeking out behind
            Vector2[] env = { new Vector2(-0.68f, -0.52f), new Vector2(0.38f, -0.55f), new Vector2(0.4f, 0.05f), new Vector2(-0.66f, 0.08f) };
            r.Poly(Pal.Hex("F3EAD8"), env);
            Sketch.Poly(r, env, true, 0.014f, Pal.Ink, 81 + variant, 0.02f);
            r.Polyline(0.01f, Pal.InkSoft, new Vector2(-0.66f, 0.06f), new Vector2(-0.14f, -0.24f), new Vector2(0.39f, 0.04f));
            r.Circle(-0.14f, -0.24f, 0.05f, Pal.Coral);
            // the sheet
            Vector2[] sheet = { new Vector2(-0.48f, -0.45f), new Vector2(0.62f, -0.5f), new Vector2(0.66f, 0.55f), new Vector2(-0.44f, 0.56f) };
            r.Poly(Pal.Hex("FBF8F1"), sheet);
            Sketch.Poly(r, sheet, true, 0.014f, Pal.Ink, 85 + variant, 0.02f);
            // lines of "writing": short pencil squiggles
            for (int line = 0; line < 7; line++)
            {
                float y = 0.42f - line * 0.12f;
                float x0 = -0.36f + (line == 0 ? 0f : 0.04f);
                float x1 = line == 6 ? 0.1f + (float)rng.NextDouble() * 0.2f : 0.5f - (float)rng.NextDouble() * 0.12f;
                if (line == 0) x1 = -0.12f;
                Vector2 prev = new Vector2(x0, y);
                for (float x = x0 + 0.02f; x <= x1; x += 0.02f)
                {
                    var p = new Vector2(x, y + 0.016f * Mathf.Sin(x * 70f + line * 2f) * (0.6f + 0.4f * Mathf.Sin(x * 9f + line)));
                    r.Line(prev.x, prev.y, p.x, p.y, 0.009f, Pal.A(Pal.Ink, 0.7f));
                    prev = p;
                }
            }
            // a doodle in the corner: a little sun for the sand letter, a snowflake for the ice one
            if (variant == 0)
            {
                r.Disc(0.46f, -0.33f, 0.06f, Pal.Yellow, Pal.Ink, 0.01f);
                for (int i = 0; i < 8; i++)
                {
                    float a = i * Mathf.PI / 4f;
                    r.Line(0.46f + Mathf.Cos(a) * 0.085f, -0.33f + Mathf.Sin(a) * 0.085f, 0.46f + Mathf.Cos(a) * 0.12f, -0.33f + Mathf.Sin(a) * 0.12f, 0.01f, Pal.Ink);
                }
            }
            else
            {
                for (int i = 0; i < 3; i++)
                {
                    float a = i * Mathf.PI / 3f;
                    r.Line(0.46f - Mathf.Cos(a) * 0.1f, -0.33f - Mathf.Sin(a) * 0.1f, 0.46f + Mathf.Cos(a) * 0.1f, -0.33f + Mathf.Sin(a) * 0.1f, 0.014f, Pal.IceDeep);
                }
                r.Circle(0.46f, -0.33f, 0.02f, Pal.IceDeep);
            }
            return r.ToSprite(0f, 0f, true);
        });

        /// <summary>A child-like crayon self-portrait on a sheet of paper. sand: the sand person's, else the ice person's.</summary>
        public static Sprite SelfPortrait(bool sand) => Cached(sand ? "PortraitSand" : "PortraitIce", () =>
        {
            var r = new Raster(-0.62f, -0.05f, 0.62f, 1.45f, 200f);
            Vector2[] sheet = { new Vector2(-0.56f, 0f), new Vector2(0.56f, 0.02f), new Vector2(0.55f, 1.4f), new Vector2(-0.55f, 1.38f) };
            r.Poly(Pal.Hex("FBF8F1"), sheet);
            Sketch.Poly(r, sheet, true, 0.014f, Pal.Ink, sand ? 91 : 92, 0.02f);
            // ground line and sky doodle in crayon
            var ground = sand ? Pal.Sand : Pal.Hex("D7E9EE");
            r.Fill((x, y) => Mathf.Max(Raster.SdPoly(sheet, x, y) + 0.03f, y - (0.22f + 0.025f * Mathf.Sin(x * 9f))), r.MinX, r.MinY, r.MaxX, r.MaxY, Pal.A(ground, 0.85f));
            if (sand)
            {
                r.Disc(0.36f, 1.18f, 0.09f, Pal.A(Pal.Yellow, 0.9f), Pal.A(Pal.Coral, 0.9f), 0.014f);
                for (int i = 0; i < 8; i++)
                {
                    float a = i * Mathf.PI / 4f;
                    r.Line(0.36f + Mathf.Cos(a) * 0.12f, 1.18f + Mathf.Sin(a) * 0.12f, 0.36f + Mathf.Cos(a) * 0.17f, 1.18f + Mathf.Sin(a) * 0.17f, 0.016f, Pal.A(Pal.Coral, 0.85f));
                }
            }
            else
            {
                for (int k = 0; k < 4; k++)
                {
                    float cx = -0.35f + k * 0.24f, cy = 1.2f - (k % 2) * 0.12f;
                    for (int i = 0; i < 3; i++)
                    {
                        float a = i * Mathf.PI / 3f;
                        r.Line(cx - Mathf.Cos(a) * 0.04f, cy - Mathf.Sin(a) * 0.04f, cx + Mathf.Cos(a) * 0.04f, cy + Mathf.Sin(a) * 0.04f, 0.012f, Pal.A(Pal.IceDeep, 0.9f));
                    }
                }
            }
            // the figure: a wobbly crayon blob like the real one, but drawn by a friend
            const float s = 0.62f;
            float ox = 0f, oy = 0.2f;
            Sdf blob = (x, y) =>
            {
                float lx = (x - ox) / s, ly = (y - oy) / s;
                float b = Sketch.Ellipse(lx, ly, 0f, 0.27f, 0.64f, 0.28f);
                float body = Sketch.Ellipse(lx, ly, -0.03f, 0.88f, 0.5f, 0.6f);
                float arm = Sketch.Ellipse(lx, ly, 0.5f, 0.62f, 0.2f, 0.15f);
                return Sketch.SMin(Sketch.SMin(b, body, 0.12f), arm, 0.06f) * s;
            };
            var fill = sand ? Pal.Sand : Pal.A(Pal.Ice, 0.95f);
            var crayon = sand ? Pal.Hex("B88A55") : Pal.Hex("5E9AAA");
            r.Fill(blob, r.MinX, r.MinY, r.MaxX, r.MaxY, Pal.A(fill, 0.85f));
            Sketch.Hatch(r, blob, 0.035f, sand ? 35f : 120f, 0.012f, Pal.A(crayon, 0.45f));
            Sketch.Outline(r, blob, 0.022f, crayon, sand ? 5f : 9f, 0.02f);
            Sketch.Outline(r, blob, 0.012f, Pal.A(crayon, 0.6f), sand ? 8f : 12f, 0.03f);
            float ey = oy + 1.02f * s;
            if (sand)
            {
                DrawButton(r, ox + 0.1f, ey, 0.055f, 93);
                DrawButton(r, ox + 0.24f, ey - 0.01f, 0.05f, 94);
                DrawPineCone(r, ox - 0.02f, oy + 1.45f * s, 0.24f, -0.15f, 95);
            }
            else
            {
                DrawPebble(r, ox + 0.1f, ey, 0.04f, 0.033f, 96, Pal.Ink);
                DrawPebble(r, ox + 0.22f, ey - 0.012f, 0.037f, 0.031f, 97, Pal.Ink);
                DrawKelp(r, KelpPath(new Vector2(ox - 0.04f, oy + 1.5f * s), new Vector2(ox + 0.06f, oy + 1.13f * s), 0.025f, 1.6f, 10), 0.035f, 0.016f, 98, Pal.Ink);
                DrawKelp(r, KelpPath(new Vector2(ox + 0.13f, oy + 1.5f * s), new Vector2(ox + 0.28f, oy + 1.1f * s), 0.02f, 1.3f, 10), 0.032f, 0.015f, 99, Pal.Ink);
            }
            r.Arc(ox + 0.17f, ey - 0.08f, 0.05f, Mathf.PI * 1.15f, Mathf.PI * 1.85f, 0.014f, Pal.A(Pal.Coral, 0.9f));
            r.Ellipse(ox + 0.03f, ey - 0.09f, 0.04f, 0.02f, Pal.A(Pal.Coral, 0.45f));
            r.Ellipse(ox + 0.31f, ey - 0.1f, 0.035f, 0.018f, Pal.A(Pal.Coral, 0.45f));
            return r.ToSprite(0f, 0f, true);
        });

        /// <summary>A strip of masking tape for sticking things onto the collage.</summary>
        public static Sprite Tape() => Cached("Tape", () =>
        {
            var r = new Raster(-0.3f, -0.08f, 0.3f, 0.08f, 200f);
            Vector2[] p = { new Vector2(-0.27f, -0.06f), new Vector2(-0.24f, -0.02f), new Vector2(-0.28f, 0.06f), new Vector2(0.27f, 0.06f),
                            new Vector2(0.24f, 0.01f), new Vector2(0.28f, -0.06f) };
            r.Poly(Pal.Hex("EFE3B8", 0.78f), p);
            Sketch.Stipple(r, (x, y) => Raster.SdPoly(p, x, y), 40, 0.004f, 0.008f, Pal.A(Pal.Hex("C8B98A"), 0.6f), 17);
            return r.ToSprite(0f, 0f);
        });

        /// <summary>A small sketched heart for the corners of the collage.</summary>
        public static Sprite Heart() => Cached("Heart", () =>
        {
            var r = new Raster(-0.15f, -0.15f, 0.15f, 0.13f, 200f);
            Vector2[] point = { new Vector2(-0.118f, 0.005f), new Vector2(0.118f, 0.005f), new Vector2(0f, -0.125f) };
            Sdf h = (x, y) => Sketch.SMin(
                Mathf.Min(Raster.SdCircle(x, y, -0.056f, 0.03f, 0.066f), Raster.SdCircle(x, y, 0.056f, 0.03f, 0.066f)),
                Raster.SdPoly(point, x, y), 0.02f);
            Sketch.Wash(r, h, Pal.A(Pal.Coral, 0.85f), 0.03f, 0.35f);
            Sketch.Outline(r, h, 0.012f, Pal.Ink, 2f, 0.006f);
            return r.ToSprite(0f, 0f);
        });
    }
}
