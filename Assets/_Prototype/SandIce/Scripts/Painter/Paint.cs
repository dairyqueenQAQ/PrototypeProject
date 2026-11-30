using System.Collections.Generic;
using UnityEngine;

namespace Prototype.SandIce
{
    /// <summary>
    /// Every sprite of the prototype, painted at runtime in the pencil-on-paper style of the reference.
    /// Sprites are cached by key; the cache survives scene reloads and repaints anything Unity has unloaded.
    /// Local units are world units; most sprites have their pivot at the bottom centre (where they touch the ground).
    /// </summary>
    public static partial class Paint
    {
        static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

        static Sprite Cached(string key, System.Func<Sprite> make)
        {
            if (!cache.TryGetValue(key, out var s) || s == null)
            {
                s = make();
                s.name = key;
                s.texture.name = key;
                cache[key] = s;
            }
            return s;
        }

        static float Rnd(System.Random r) => (float)r.NextDouble();

        // ================================================================== characters

        /// <summary>The legless sand-sculpture silhouette: a big round body sitting on a wider base, one stubby arm.</summary>
        static Sdf BlobShape(float s, float lump, float seed)
        {
            return (x, y) =>
            {
                float b = Sketch.Ellipse(x, y, 0f, 0.27f * s, 0.64f * s, 0.28f * s);
                float body = Sketch.Ellipse(x, y, -0.03f * s, 0.88f * s, 0.5f * s, 0.6f * s);
                float arm = Sketch.Ellipse(x, y, 0.47f * s, 0.6f * s, 0.2f * s, 0.15f * s);
                float d = Sketch.SMin(Sketch.SMin(b, body, 0.12f * s), arm, 0.06f * s);
                return d + lump * (Mathf.PerlinNoise(x * 3.2f / s + seed, y * 3.2f / s + seed) - 0.5f);
            };
        }

        public static Sprite SandPerson() => Cached("SandPerson", () =>
        {
            var r = new Raster(-0.85f, -0.05f, 0.85f, 1.62f, 110f);
            var shape = BlobShape(1f, 0.05f, 2.1f);
            Sketch.Wash(r, shape, Pal.Sand);
            Sketch.Hatch(r, (x, y) => Mathf.Max(shape(x, y), x * 0.85f + (y - 0.55f) * 0.45f + 0.1f), 0.05f, 62f, 0.009f, Pal.A(Pal.SandDark, 0.5f));
            Sketch.Stipple(r, shape, 900, 0.005f, 0.013f, Pal.SandDark, 5);
            Sketch.Stipple(r, shape, 350, 0.005f, 0.011f, Pal.SandLight, 6);
            r.Arc(-0.03f, 0.6f, 0.44f, Mathf.PI * 1.15f, Mathf.PI * 1.75f, 0.013f, Pal.InkSoft);
            r.Arc(0.47f, 0.6f, 0.17f, Mathf.PI * 1.2f, Mathf.PI * 1.8f, 0.012f, Pal.InkSoft);
            Sketch.Outline(r, shape, 0.026f, Pal.Ink, 1.7f);
            // eyes are button props (Paint.ButtonEye) and the hat is a pine cone (Paint.PineConeHat), both added by SandIceGame
            FaceNoEyes(r, 0.16f, 0.33f, 1.02f);
            return r.ToSprite(0f, 0f, true);
        });

        /// <summary>The older sand neighbour: bigger, darker, a twig with a leaf stuck in its head.</summary>
        public static Sprite Friend() => Cached("Friend", () =>
        {
            const float s = 1.22f;
            var r = new Raster(-1.05f, -0.05f, 1.05f, 2.35f, 100f);
            var shape = BlobShape(s, 0.07f, 7.3f);
            r.InkLine(-0.12f, 1.62f, -0.3f, 2.15f, 0.035f, Pal.WoodDark, Pal.Ink, 0.012f);
            r.InkLine(-0.25f, 2.0f, -0.12f, 2.12f, 0.02f, Pal.WoodDark, Pal.Ink, 0.01f);
            r.Ellipse(-0.06f, 2.16f, 0.1f, 0.045f, Pal.Leaf);
            Sketch.Wash(r, shape, Pal.OldSand);
            Sketch.Hatch(r, (x, y) => Mathf.Max(shape(x, y), x * 0.85f + (y - 0.7f) * 0.45f + 0.12f), 0.05f, 62f, 0.01f, Pal.A(Pal.SandDark, 0.6f));
            Sketch.Stipple(r, shape, 1300, 0.006f, 0.015f, Pal.SandDark, 15);
            Sketch.Stipple(r, shape, 300, 0.006f, 0.012f, Pal.SandLight, 16);
            r.Arc(-0.03f * s, 0.6f * s, 0.44f * s, Mathf.PI * 1.15f, Mathf.PI * 1.75f, 0.014f, Pal.InkSoft);
            r.Arc(0.1f, 1.55f, 0.18f, Mathf.PI * 0.2f, Mathf.PI * 0.8f, 0.012f, Pal.InkSoft); // wrinkle
            Sketch.Outline(r, shape, 0.028f, Pal.Ink, 4.1f);
            Face(r, 0.2f, 0.4f, 1.24f, true);
            // a small shell on its belly
            r.Ellipse(-0.18f, 0.55f, 0.09f, 0.07f, Pal.Pink);
            r.Arc(-0.18f, 0.5f, 0.1f, Mathf.PI * 0.15f, Mathf.PI * 0.85f, 0.01f, Pal.InkSoft);
            return r.ToSprite(0f, 0f, true);
        });

        /// <summary>The little ice person: the same blob, but translucent, faceted and cracked.</summary>
        public static Sprite IcePerson() => Cached("IcePerson", () =>
        {
            var r = new Raster(-0.85f, -0.05f, 0.85f, 1.66f, 110f);
            var shape = BlobShape(1f, 0.02f, 5.5f);
            var ink = Pal.Hex("35545C", 0.9f);
            Sketch.Wash(r, shape, Pal.A(Pal.Ice, 0.92f), 0.09f, 0.4f);
            // facets
            Sdf inside = shape;
            var facet = Pal.A(Pal.IceDeep, 0.55f);
            Sketch.Line(r, new Vector2(-0.38f, 1.2f), new Vector2(-0.05f, 0.62f), 0.012f, facet, 1, 0f);
            Sketch.Line(r, new Vector2(-0.05f, 0.62f), new Vector2(0.4f, 0.85f), 0.012f, facet, 2, 0f);
            Sketch.Line(r, new Vector2(-0.05f, 0.62f), new Vector2(-0.2f, 0.12f), 0.012f, facet, 3, 0f);
            Sketch.Line(r, new Vector2(-0.5f, 0.35f), new Vector2(-0.2f, 0.12f), 0.012f, facet, 4, 0f);
            Sketch.Line(r, new Vector2(0.15f, 1.35f), new Vector2(0.4f, 0.85f), 0.012f, facet, 5, 0f);
            Sketch.Hatch(r, (x, y) => Mathf.Max(inside(x, y), x * 0.85f + (y - 0.55f) * 0.45f + 0.12f), 0.06f, 62f, 0.008f, Pal.A(Pal.IceDeep, 0.45f));
            // highlights and a crack
            r.Line(-0.3f, 1.18f, -0.2f, 1.32f, 0.03f, Pal.A(Color.white, 0.9f));
            r.Line(-0.36f, 1.0f, -0.33f, 1.08f, 0.025f, Pal.A(Color.white, 0.85f));
            r.Polyline(0.01f, Pal.A(ink, 0.6f), new Vector2(-0.42f, 0.7f), new Vector2(-0.3f, 0.64f), new Vector2(-0.26f, 0.52f), new Vector2(-0.16f, 0.48f));
            Sketch.Outline(r, shape, 0.024f, ink, 2.9f, 0.008f);
            FaceNoEyes(r, 0.16f, 0.33f, 1.0f);
            // pebble eyes and a fringe of two kelp strands
            DrawPebble(r, 0.16f, 1.03f, 0.05f, 0.042f, 61, ink);
            DrawPebble(r, 0.33f, 1.01f, 0.047f, 0.04f, 62, ink);
            DrawKelpFringe(r, 1f, ink);
            return r.ToSprite(0f, 0f, true);
        });

        static void Face(Raster r, float ex0, float ex1, float ey, bool sleepy)
        {
            if (sleepy)
            {
                r.Line(ex0 - 0.035f, ey, ex0 + 0.035f, ey - 0.008f, 0.018f, Pal.Ink);
                r.Line(ex1 - 0.035f, ey - 0.01f, ex1 + 0.035f, ey - 0.018f, 0.018f, Pal.Ink);
            }
            else
            {
                r.Circle(ex0, ey, 0.036f, Pal.Ink);
                r.Circle(ex1, ey - 0.02f, 0.034f, Pal.Ink);
                r.Circle(ex0 + 0.01f, ey + 0.012f, 0.01f, Color.white);
                r.Circle(ex1 + 0.01f, ey - 0.008f, 0.01f, Color.white);
            }
            r.Ellipse(ex0 - 0.05f, ey - 0.11f, 0.06f, 0.028f, Pal.A(Pal.Coral, 0.35f));
            r.Ellipse(ex1 + 0.05f, ey - 0.13f, 0.05f, 0.026f, Pal.A(Pal.Coral, 0.35f));
            float mx = (ex0 + ex1) * 0.5f;
            r.Arc(mx, ey - 0.06f, 0.045f, Mathf.PI * 1.2f, Mathf.PI * 1.8f, 0.012f, Pal.Ink);
        }

        // ================================================================== bird and letters

        /// <summary>0 = perched, 1 = wings up, 2 = wings down. Faces right; pivot at the feet.</summary>
        public static Sprite Bird(int frame) => Cached("Bird" + frame, () =>
        {
            var r = new Raster(-0.42f, -0.05f, 0.42f, 0.62f, 130f);
            var body = Pal.Hex("A5B8BE");
            var ink = Pal.Ink;
            if (frame == 0)
            {
                r.Line(-0.03f, 0.08f, -0.05f, 0f, 0.012f, ink);
                r.Line(0.04f, 0.08f, 0.05f, 0f, 0.012f, ink);
            }
            Vector2[] tail = { new Vector2(-0.14f, 0.24f), new Vector2(-0.36f, 0.33f), new Vector2(-0.34f, 0.18f) };
            r.Poly(body, tail);
            Sketch.Poly(r, tail, true, 0.012f, ink, 3, 0.02f);
            Sdf b = (x, y) => Mathf.Min(Sketch.Ellipse(x, y, 0f, 0.22f, 0.2f, 0.15f), Raster.SdCircle(x, y, 0.15f, 0.34f, 0.1f));
            Sketch.Wash(r, b, body);
            r.Ellipse(0.04f, 0.16f, 0.12f, 0.065f, Pal.A(Pal.Coral, 0.7f));
            Sketch.Outline(r, b, 0.014f, ink, 1.1f, 0.006f);
            Vector2[] beak = { new Vector2(0.23f, 0.37f), new Vector2(0.33f, 0.345f), new Vector2(0.23f, 0.32f) };
            r.Poly(Pal.Yellow, beak);
            Sketch.Poly(r, beak, true, 0.01f, ink, 5, 0.01f);
            r.Circle(0.17f, 0.37f, 0.02f, ink);
            Vector2[] wing;
            if (frame == 1) wing = new[] { new Vector2(-0.08f, 0.27f), new Vector2(-0.2f, 0.58f), new Vector2(0.1f, 0.3f) };
            else if (frame == 2) wing = new[] { new Vector2(-0.08f, 0.22f), new Vector2(-0.16f, 0.02f), new Vector2(0.1f, 0.2f) };
            else wing = new[] { new Vector2(-0.14f, 0.25f), new Vector2(0.08f, 0.28f), new Vector2(0.04f, 0.18f) };
            var wingCol = Pal.Hex("7F969E");
            r.Poly(wingCol, wing);
            Sketch.Poly(r, wing, true, 0.011f, ink, 9, 0.015f);
            return r.ToSprite(0f, 0f, true);
        });

        public static Sprite Envelope() => Cached("Envelope", () =>
        {
            var r = new Raster(-0.2f, -0.13f, 0.2f, 0.13f, 140f);
            r.Box(-0.17f, -0.1f, 0.17f, 0.1f, Pal.Hex("FBF8F1"), Pal.Ink, 0.012f);
            r.Polyline(0.01f, Pal.InkSoft, new Vector2(-0.16f, 0.09f), new Vector2(0f, -0.01f), new Vector2(0.16f, 0.09f));
            r.Circle(0f, -0.01f, 0.03f, Pal.Coral);
            return r.ToSprite(0f, 0f, true);
        });

        // ================================================================== sand traces

        /// <summary>A small heap of sand left on the snow. Pivot at its base; the bottom edge is left open.</summary>
        public static Sprite Pile(int variant) => Cached("Pile" + variant, () =>
        {
            float w = 0.3f + 0.05f * variant, h = 0.15f + 0.03f * (variant % 2);
            var r = new Raster(-w - 0.22f, -0.004f, w + 0.22f, h + 0.08f, 110f);
            float seed = variant * 3.7f;
            Sdf shape = (x, y) =>
            {
                float d = Sketch.Ellipse(x, y, 0.02f * variant - 0.03f, -0.03f, w, h + 0.03f);
                d = Sketch.SMin(d, Sketch.Ellipse(x, y, w * 0.55f, -0.02f, w * 0.35f, h * 0.6f), 0.04f);
                return d + 0.02f * (Mathf.PerlinNoise(x * 9f + seed, y * 9f) - 0.5f);
            };
            // a sandy stain spreading round the heap, so it reads from far away
            r.Ellipse(0.02f, 0.012f, w + 0.18f, 0.035f, Pal.A(Pal.SandDark, 0.35f));
            Sketch.Wash(r, shape, Pal.Sand, 0.07f, 0.5f);
            Sketch.Hatch(r, (x, y) => Mathf.Max(shape(x, y), x - 0.02f), 0.035f, 60f, 0.008f, Pal.A(Pal.SandDark, 0.55f));
            Sketch.Stipple(r, shape, 320, 0.006f, 0.014f, Pal.SandDark, 30 + variant);
            Sketch.Stipple(r, shape, 80, 0.006f, 0.012f, Pal.SandLight, 40 + variant);
            Sketch.Outline(r, shape, 0.024f, Pal.Ink, seed, 0.01f);
            // a few loose grains thrown round it
            var rng = new System.Random(60 + variant);
            for (int i = 0; i < 14; i++)
            {
                float gx = (Rnd(rng) * 2f - 1f) * (w + 0.18f), gy = 0.01f + Rnd(rng) * 0.04f;
                if (shape(gx, gy) < 0.01f) continue;
                r.Disc(gx, gy, 0.012f + Rnd(rng) * 0.01f, Pal.Sand, Pal.A(Pal.SandDark, 0.9f), 0.006f);
            }
            return r.ToSprite(0f, 0f, true);
        });

        /// <summary>What is left of the sand person at the end of his walk: a lumpy heap with a little arm.</summary>
        public static Sprite Remains() => Cached("Remains", () =>
        {
            var r = new Raster(-0.62f, -0.004f, 0.62f, 0.45f, 110f);
            Sdf shape = (x, y) =>
            {
                float d = Sketch.Ellipse(x, y, 0f, -0.05f, 0.5f, 0.24f);
                d = Sketch.SMin(d, Sketch.Ellipse(x, y, -0.08f, 0.17f, 0.18f, 0.15f), 0.08f);
                d = Sketch.SMin(d, Sketch.Ellipse(x, y, 0.3f, 0.07f, 0.1f, 0.08f), 0.04f);
                return d + 0.03f * (Mathf.PerlinNoise(x * 7f + 2f, y * 7f) - 0.5f);
            };
            Sketch.Wash(r, shape, Pal.Sand);
            Sketch.Hatch(r, (x, y) => Mathf.Max(shape(x, y), x + 0.1f), 0.045f, 60f, 0.008f, Pal.A(Pal.SandDark, 0.45f));
            Sketch.Stipple(r, shape, 500, 0.006f, 0.013f, Pal.SandDark, 77);
            Sketch.Outline(r, shape, 0.02f, Pal.Ink, 6.6f, 0.01f);
            return r.ToSprite(0f, 0f, true);
        });

        /// <summary>A faint sandy smear on the snow, laid along the walking path.</summary>
        public static Sprite Streak() => Cached("Streak", () =>
        {
            var r = new Raster(-0.16f, -0.04f, 0.16f, 0.04f, 100f);
            r.Ellipse(0f, 0f, 0.15f, 0.028f, Pal.A(Pal.Sand, 0.95f));
            Sketch.Stipple(r, (x, y) => Sketch.Ellipse(x, y, 0f, 0f, 0.15f, 0.028f), 26, 0.005f, 0.01f, Pal.SandDark, 3);
            return r.ToSprite(0f, 0f, true);
        });

        public static Sprite Grain() => Cached("Grain", () =>
        {
            var r = new Raster(-0.04f, -0.04f, 0.04f, 0.04f, 120f);
            r.Disc(0f, 0f, 0.028f, Pal.Sand, Pal.A(Pal.SandDark, 0.9f), 0.008f);
            return r.ToSprite(0f, 0f, true);
        });

        // ================================================================== beach

        public static Sprite SandHouse(int variant) => Cached("SandHouse" + variant, () =>
        {
            float s = variant == 0 ? 1f : 0.78f;
            var r = new Raster(-1.7f * s, -0.35f, 1.7f * s, 2.75f * s, 64f);
            Sdf dome = (x, y) => Mathf.Max(Sketch.Ellipse(x, y, 0f, -0.25f, 1.45f * s, 1.75f * s), -(y + 0.3f))
                                 + 0.03f * (Mathf.PerlinNoise(x * 2.5f + variant, y * 2.5f) - 0.5f);
            Sketch.Wash(r, dome, Pal.Sand);
            Sketch.Hatch(r, (x, y) => Mathf.Max(dome(x, y), x + 0.55f * s), 0.07f, 60f, 0.012f, Pal.A(Pal.SandDark, 0.45f));
            Sketch.Stipple(r, dome, 1400, 0.008f, 0.018f, Pal.SandDark, 40 + variant);
            Sketch.Stipple(r, dome, 400, 0.008f, 0.016f, Pal.SandLight, 50 + variant);
            // door
            float dx = 0.32f * s, dw = 0.26f * s, dh = 0.62f * s;
            Sdf door = (x, y) => Mathf.Min(Raster.SdBox(x, y, dx, dh * 0.5f - 0.3f, dw, dh * 0.5f), Raster.SdCircle(x, y, dx, dh - 0.3f, dw));
            r.Fill(door, r.MinX, r.MinY, r.MaxX, r.MaxY, Pal.Hex("6E5F4E", 0.85f));
            Sketch.Outline(r, door, 0.02f, Pal.Ink, 3f, 0.006f);
            if (variant == 0)
            {
                r.Disc(-0.62f, 0.75f, 0.2f, Pal.Teal, Pal.Ink, 0.022f);
                r.Line(-0.62f, 0.57f, -0.62f, 0.93f, 0.012f, Pal.Ink);
                r.Line(-0.8f, 0.75f, -0.44f, 0.75f, 0.012f, Pal.Ink);
            }
            // shells pressed into the wall
            r.Ellipse(-0.9f * s, 0.25f, 0.07f, 0.05f, Pal.Pink);
            r.Ellipse(0.95f * s, 0.55f * s, 0.06f, 0.05f, Pal.Pink);
            Sketch.Outline(r, dome, 0.028f, Pal.Ink, 9f + variant);
            // flag
            float top = 1.5f * s - 0.25f;
            Sketch.Line(r, new Vector2(0.05f, top - 0.05f), new Vector2(0.08f, top + 0.95f * s), 0.022f, Pal.Ink, 7, 0.03f);
            Vector2[] flag = { new Vector2(0.08f, top + 0.92f * s), new Vector2(0.55f, top + 0.8f * s), new Vector2(0.08f, top + 0.66f * s) };
            r.Poly(variant == 0 ? Pal.Coral : Pal.Teal, flag);
            Sketch.Poly(r, flag, true, 0.014f, Pal.Ink, 8, 0.03f);
            return r.ToSprite(0f, 0f, true);
        });

        /// <summary>A driftwood table with years of letters stacked on it.</summary>
        public static Sprite LetterTable() => Cached("LetterTable", () =>
        {
            var r = new Raster(-0.75f, -0.25f, 0.75f, 1.05f, 90f);
            r.InkLine(-0.45f, -0.2f, -0.38f, 0.56f, 0.06f, Pal.Wood, Pal.Ink, 0.014f);
            r.InkLine(0.45f, -0.2f, 0.38f, 0.56f, 0.06f, Pal.Wood, Pal.Ink, 0.014f);
            r.Box(-0.65f, 0.54f, 0.65f, 0.64f, Pal.Wood, Pal.Ink, 0.016f, 0.03f);
            Sketch.Hatch(r, (x, y) => Raster.SdBox(x, y, 0f, 0.59f, 0.62f, 0.035f), 0.05f, 10f, 0.006f, Pal.A(Pal.WoodDark, 0.5f));
            var rng = new System.Random(4);
            float y0 = 0.64f;
            for (int i = 0; i < 7; i++)
            {
                float cx = -0.1f + (Rnd(rng) - 0.5f) * 0.12f, cy = y0 + 0.035f + i * 0.042f;
                float a = (Rnd(rng) - 0.5f) * 0.22f, ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                Vector2 P(float px, float py) => new Vector2(cx + px * ca - py * sa, cy + px * sa + py * ca);
                Vector2[] env = { P(-0.25f, -0.03f), P(0.25f, -0.03f), P(0.25f, 0.03f), P(-0.25f, 0.03f) };
                r.Poly(i % 3 == 1 ? Pal.Hex("F6EEDC") : Pal.Hex("FBF8F1"), env);
                Sketch.Poly(r, env, true, 0.009f, Pal.Ink, 20 + i, 0.015f);
                if (i % 2 == 0) r.Circle(cx + 0.18f * ca, cy + 0.18f * sa, 0.016f, Pal.Coral);
            }
            // a pencil and a little cup
            r.Box(0.3f, 0.64f, 0.46f, 0.86f, Pal.Teal, Pal.Ink, 0.014f, 0.02f);
            r.Line(0.36f, 0.86f, 0.33f, 1.0f, 0.016f, Pal.Yellow);
            r.Line(0.42f, 0.86f, 0.46f, 0.98f, 0.014f, Pal.Coral);
            return r.ToSprite(0f, 0f, true);
        });

        /// <summary>The bird's driftwood perch; the bird sits at y = 1.6.</summary>
        public static Sprite Perch() => Cached("Perch", () =>
        {
            var r = new Raster(-0.55f, -0.3f, 0.55f, 1.8f, 72f);
            r.InkLine(0f, -0.3f, 0.03f, 1.55f, 0.08f, Pal.Wood, Pal.Ink, 0.016f);
            r.InkLine(-0.4f, 1.55f, 0.4f, 1.6f, 0.05f, Pal.Wood, Pal.Ink, 0.014f);
            r.Circle(0.01f, 0.7f, 0.025f, Pal.WoodDark);
            r.Line(-0.02f, 0.2f, 0.0f, 1.3f, 0.008f, Pal.A(Pal.WoodDark, 0.6f));
            return r.ToSprite(0f, 0f, true);
        });

        public static Sprite Signpost() => Cached("Signpost", () =>
        {
            var r = new Raster(-0.7f, -0.3f, 0.8f, 1.75f, 72f);
            r.InkLine(0f, -0.3f, 0f, 1.45f, 0.08f, Pal.Wood, Pal.Ink, 0.016f);
            Vector2[] arrow = { new Vector2(-0.5f, 1.05f), new Vector2(0.45f, 1.05f), new Vector2(0.68f, 1.2f), new Vector2(0.45f, 1.35f), new Vector2(-0.5f, 1.35f) };
            r.Poly(Pal.Wood, arrow);
            Sketch.Poly(r, arrow, true, 0.016f, Pal.Ink, 3, 0.04f);
            r.Polyline(0.03f, Pal.Coral, new Vector2(-0.3f, 1.2f), new Vector2(0.3f, 1.2f));
            r.Polyline(0.03f, Pal.Coral, new Vector2(0.18f, 1.29f), new Vector2(0.3f, 1.2f), new Vector2(0.18f, 1.11f));
            Sdf cap = (x, y) => Mathf.Max(Sketch.Ellipse(x, y, 0f, 1.38f, 0.55f, 0.1f), 1.36f - y);
            r.Fill(cap, r.MinX, r.MinY, r.MaxX, r.MaxY, Pal.Snow);
            Sketch.Outline(r, cap, 0.012f, Pal.InkSoft, 1f, 0.004f);
            return r.ToSprite(0f, 0f, true);
        });

        public static Sprite Shell(int variant) => Cached("Shell" + variant, () =>
        {
            var r = new Raster(-0.2f, -0.03f, 0.2f, 0.26f, 110f);
            if (variant % 2 == 0)
            {
                Sdf fan = (x, y) => Mathf.Max(Raster.SdCircle(x, y, 0f, 0f, 0.16f), -y);
                r.Fill(fan, r.MinX, r.MinY, r.MaxX, r.MaxY, variant == 0 ? Pal.Pink : Pal.SandLight);
                for (int i = 1; i < 6; i++)
                {
                    float a = Mathf.PI * i / 6f;
                    r.Line(0f, 0.01f, Mathf.Cos(a) * 0.15f, Mathf.Sin(a) * 0.15f, 0.008f, Pal.InkSoft);
                }
                Sketch.Outline(r, fan, 0.012f, Pal.Ink, variant, 0.004f);
            }
            else
            {
                var pts = new Vector2[10];
                for (int i = 0; i < 10; i++)
                {
                    float a = Mathf.PI * 0.5f + i * Mathf.PI / 5f, rad = i % 2 == 0 ? 0.13f : 0.05f;
                    pts[i] = new Vector2(Mathf.Cos(a) * rad, 0.11f + Mathf.Sin(a) * rad);
                }
                r.Poly(Pal.Coral, pts);
                Sketch.Poly(r, pts, true, 0.01f, Pal.Ink, 11, 0.01f);
            }
            return r.ToSprite(0f, 0f, true);
        });

        public static Sprite Log() => Cached("Log", () =>
        {
            var r = new Raster(-1.0f, -0.12f, 1.0f, 0.36f, 72f);
            r.InkLine(-0.8f, 0.12f, 0.75f, 0.16f, 0.2f, Pal.Wood, Pal.Ink, 0.018f);
            r.Disc(0.78f, 0.16f, 0.11f, Pal.SandLight, Pal.Ink, 0.016f);
            r.Ring(0.78f, 0.16f, 0.05f, 0.01f, Pal.InkSoft);
            r.Line(-0.6f, 0.13f, 0.4f, 0.15f, 0.01f, Pal.A(Pal.WoodDark, 0.6f));
            r.InkLine(-0.3f, 0.2f, -0.45f, 0.34f, 0.04f, Pal.Wood, Pal.Ink, 0.012f);
            return r.ToSprite(0f, 0f, true);
        });

        // ================================================================== snow

        public static Sprite Rock(int variant, bool snowy) => Cached("Rock" + variant + (snowy ? "s" : ""), () =>
        {
            var rng = new System.Random(100 + variant);
            float w = 0.4f + Rnd(rng) * 0.35f, h = 0.3f + Rnd(rng) * 0.3f;
            var r = new Raster(-w - 0.1f, -0.25f, w + 0.1f, h + 0.15f, 72f);
            var pts = new Vector2[7];
            for (int i = 0; i < 7; i++)
            {
                float a = Mathf.PI * i / 6f;
                float k = 0.75f + Rnd(rng) * 0.3f;
                pts[i] = new Vector2(Mathf.Cos(a) * w * k, -0.2f + Mathf.Sin(a) * (h + 0.2f) * k);
            }
            Sdf shape = (x, y) => Raster.SdPoly(pts, x, y);
            Sketch.Wash(r, shape, Pal.Rock);
            Sketch.Hatch(r, (x, y) => Mathf.Max(shape(x, y), -x + 0.05f), 0.05f, 55f, 0.008f, Pal.InkSoft);
            if (snowy)
            {
                Sdf cap = (x, y) => Mathf.Max(shape(x, y), (h * 0.55f - 0.2f) - y + 0.04f * Mathf.Sin(x * 17f));
                r.Fill(cap, r.MinX, r.MinY, r.MaxX, r.MaxY, Pal.Snow);
                Sketch.Outline(r, cap, 0.01f, Pal.InkFaint, variant, 0.004f);
            }
            Sketch.Poly(r, pts, false, 0.02f, Pal.Ink, 50 + variant, 0.04f);
            return r.ToSprite(0f, 0f, true);
        });

        public static Sprite Pine(int variant) => Cached("Pine" + variant, () =>
        {
            var rng = new System.Random(300 + variant);
            float h = 1.6f + Rnd(rng) * 0.9f, w = 0.5f + Rnd(rng) * 0.2f;
            var r = new Raster(-w - 0.15f, -0.25f, w + 0.15f, h + 0.25f, 56f);
            r.InkLine(0f, -0.25f, 0f, 0.35f, 0.07f, Pal.WoodDark, Pal.Ink, 0.014f);
            var green = Pal.Hex("B9C8B4", 0.85f);
            for (int t = 0; t < 3; t++)
            {
                float y0 = 0.25f + t * h * 0.27f, ww = w * (1f - t * 0.25f), y1 = y0 + h * 0.42f;
                Vector2[] tri = { new Vector2(-ww, y0), new Vector2(ww, y0), new Vector2(0.02f * (t - 1), y1) };
                r.Poly(green, tri);
                Sdf snow = (x, y) => Mathf.Max(Raster.SdPoly(tri, x, y), y0 + (y1 - y0) * 0.55f - y);
                r.Fill(snow, r.MinX, r.MinY, r.MaxX, r.MaxY, Pal.Snow);
                Sketch.Poly(r, tri, true, 0.016f, Pal.Ink, 60 + t + variant * 7, 0.05f);
            }
            return r.ToSprite(0f, 0f, true);
        });

        /// <summary>The ice person's igloo, with a warm yellow window.</summary>
        public static Sprite Igloo() => Cached("Igloo", () =>
        {
            var r = new Raster(-2.6f, -0.35f, 2.2f, 2.3f, 56f);
            r.Glow(-0.55f, 1.0f, 1.3f, Pal.A(Pal.Yellow, 0.45f));
            Sdf dome = (x, y) => Mathf.Max(Sketch.Ellipse(x, y, 0f, -0.25f, 1.7f, 1.95f), -(y + 0.3f));
            Sdf tunnel = (x, y) => Mathf.Min(Raster.SdBox(x, y, -1.75f, 0.15f, 0.55f, 0.45f), Raster.SdCircle(x, y, -1.75f, 0.6f, 0.55f));
            Sdf all = (x, y) => Mathf.Min(dome(x, y), Mathf.Max(tunnel(x, y), -(y + 0.3f)));
            Sketch.Wash(r, all, Pal.Hex("EAF4F6"), 0.1f, 0.4f);
            Sketch.Hatch(r, (x, y) => Mathf.Max(dome(x, y), -x + 0.7f), 0.08f, 120f, 0.01f, Pal.A(Pal.IceDeep, 0.4f));
            // blocks
            var blockInk = Pal.A(Pal.IceDeep, 0.7f);
            for (int row = 1; row < 5; row++)
            {
                float y = -0.3f + row * 0.4f;
                r.Fill((px, py) => Mathf.Max(Mathf.Abs(py - y) - 0.006f, dome(px, py) + 0.03f), r.MinX, r.MinY, r.MaxX, r.MaxY, blockInk);
                for (int c = -4; c <= 4; c++)
                {
                    float x = c * 0.42f + (row % 2) * 0.21f;
                    float yb = y - 0.4f, yt = y;
                    r.Fill((px, py) => Mathf.Max(Raster.SdSegment(px, py, x, yb, x, yt) - 0.006f, dome(px, py) + 0.03f), r.MinX, r.MinY, r.MaxX, r.MaxY, blockInk);
                }
            }
            // window and door
            r.Box(-0.8f, 0.8f, -0.3f, 1.2f, Pal.Yellow, Pal.Ink, 0.02f, 0.04f);
            r.Line(-0.55f, 0.8f, -0.55f, 1.2f, 0.012f, Pal.Ink);
            Sdf door = (x, y) => Mathf.Min(Raster.SdBox(x, y, -2.0f, 0.0f, 0.3f, 0.3f), Raster.SdCircle(x, y, -2.0f, 0.3f, 0.3f));
            r.Fill(door, r.MinX, r.MinY, r.MaxX, r.MaxY, Pal.Hex("4E6A71", 0.85f));
            Sketch.Outline(r, all, 0.028f, Pal.Hex("35545C", 0.9f), 2f);
            return r.ToSprite(0f, 0f, true);
        });

        /// <summary>An ice pillar the bird lands on (top at y = 1.3).</summary>
        public static Sprite IcePost() => Cached("IcePost", () =>
        {
            var r = new Raster(-0.4f, -0.3f, 0.4f, 1.45f, 72f);
            Vector2[] p = { new Vector2(-0.16f, -0.3f), new Vector2(0.16f, -0.3f), new Vector2(0.2f, 1.1f), new Vector2(0.05f, 1.3f), new Vector2(-0.18f, 1.18f) };
            r.Poly(Pal.Ice, p);
            r.Line(-0.05f, -0.2f, 0.05f, 1.2f, 0.012f, Pal.A(Pal.IceDeep, 0.6f));
            r.Line(-0.1f, 0.9f, -0.06f, 1.1f, 0.025f, Pal.A(Color.white, 0.9f));
            Sketch.Poly(r, p, true, 0.018f, Pal.Hex("35545C", 0.9f), 9, 0.03f);
            return r.ToSprite(0f, 0f, true);
        });

        // ================================================================== puzzle parts

        public static Sprite HoleWater(float w, float h) => Cached("HoleWater", () =>
        {
            var r = new Raster(-w * 0.5f, 0f, w * 0.5f, h, 64f);
            r.Shade((x, y) => 0.75f + 0.2f * (1f - y / h), r.MinX, r.MinY, r.MaxX, r.MaxY, Pal.ColdWater);
            var rng = new System.Random(8);
            for (int i = 0; i < 14; i++)
            {
                float x = Mathf.Lerp(-w * 0.45f, w * 0.35f, Rnd(rng)), y = Mathf.Lerp(0.1f, h - 0.1f, Rnd(rng));
                r.Line(x, y, x + 0.2f + Rnd(rng) * 0.25f, y, 0.012f, Pal.A(Color.white, 0.35f));
            }
            r.Line(-w * 0.5f, h - 0.02f, w * 0.5f, h - 0.02f, 0.025f, Pal.A(Pal.Ice, 0.9f));
            return r.ToSprite(0f, 0f);
        });

        public static Sprite HoleSand(float w, float h) => Cached("HoleSand", () =>
        {
            var r = new Raster(-w * 0.5f, 0f, w * 0.5f, h, 64f);
            Sdf all = (x, y) => Raster.SdBox(x, y, 0f, h * 0.5f, w * 0.5f, h * 0.5f);
            r.Fill(all, r.MinX, r.MinY, r.MaxX, r.MaxY, Pal.Sand);
            Sketch.Stipple(r, all, 900, 0.008f, 0.018f, Pal.SandDark, 12);
            Sketch.Stipple(r, all, 250, 0.008f, 0.015f, Pal.SandLight, 13);
            r.Line(-w * 0.5f, h - 0.015f, w * 0.5f, h - 0.015f, 0.02f, Pal.A(Pal.SandDark, 0.8f));
            return r.ToSprite(0f, 0f);
        });

        public static Sprite Vapor(int variant) => Cached("Vapor" + variant, () =>
        {
            var r = new Raster(-0.25f, 0f, 0.25f, 1.1f, 64f);
            Sketch.Squiggle(r, 0f, 0f, 1.0f, 0.09f + variant * 0.03f, 1.5f + variant * 0.5f, 0.018f, Pal.InkSoft);
            return r.ToSprite(0f, 0f);
        });

        /// <summary>Ice shards around the hole's lip (one side; flip for the other).</summary>
        public static Sprite IceRim() => Cached("IceRim", () =>
        {
            var r = new Raster(-0.45f, -0.05f, 0.25f, 0.32f, 96f);
            var ink = Pal.Hex("35545C", 0.85f);
            Vector2[][] shards =
            {
                new[] { new Vector2(-0.4f, 0f), new Vector2(-0.3f, 0.22f), new Vector2(-0.2f, 0f) },
                new[] { new Vector2(-0.22f, 0f), new Vector2(-0.08f, 0.3f), new Vector2(0.02f, 0f) },
                new[] { new Vector2(0f, 0f), new Vector2(0.1f, 0.16f), new Vector2(0.2f, 0f) },
            };
            int k = 0;
            foreach (var s in shards)
            {
                r.Poly(Pal.A(Pal.Ice, 0.95f), s);
                Sketch.Poly(r, s, false, 0.014f, ink, 70 + k++, 0.02f);
            }
            return r.ToSprite(0f, 0f, true);
        });

        public static Sprite BalancePost(float h) => Cached("BalancePost", () =>
        {
            var r = new Raster(-0.9f, -0.3f, 0.9f, h + 0.25f, 64f);
            r.InkLine(-0.75f, -0.25f, -0.06f, h * 0.65f, 0.08f, Pal.Wood, Pal.Ink, 0.014f);
            r.InkLine(0.75f, -0.25f, 0.06f, h * 0.65f, 0.08f, Pal.Wood, Pal.Ink, 0.014f);
            r.Box(-0.1f, -0.3f, 0.1f, h, Pal.Wood, Pal.Ink, 0.018f);
            Sketch.Hatch(r, (x, y) => Raster.SdBox(x, y, -0.04f, h * 0.5f, 0.05f, h * 0.5f), 0.06f, 80f, 0.006f, Pal.A(Pal.WoodDark, 0.5f));
            r.Disc(0f, h, 0.12f, Pal.Hex("9AA3A6"), Pal.Ink, 0.018f);
            return r.ToSprite(0f, 0f, true);
        });

        public static Sprite Beam(float len) => Cached("Beam", () =>
        {
            float hl = len * 0.5f;
            var r = new Raster(-hl - 0.12f, -0.14f, hl + 0.12f, 0.14f, 72f);
            r.Box(-hl - 0.08f, -0.075f, hl + 0.08f, 0.075f, Pal.Wood, Pal.Ink, 0.016f, 0.03f);
            r.Line(-hl + 0.1f, 0.01f, hl - 0.3f, 0.015f, 0.008f, Pal.A(Pal.WoodDark, 0.6f));
            r.Line(-hl + 0.6f, -0.03f, hl - 0.1f, -0.035f, 0.008f, Pal.A(Pal.WoodDark, 0.5f));
            r.Disc(-hl, 0f, 0.045f, Pal.Hex("9AA3A6"), Pal.Ink, 0.012f);
            r.Disc(hl, 0f, 0.045f, Pal.Hex("9AA3A6"), Pal.Ink, 0.012f);
            r.Disc(0f, 0f, 0.07f, Pal.Hex("9AA3A6"), Pal.Ink, 0.014f);
            return r.ToSprite(0f, 0f, true);
        });

        /// <summary>The scale pan; pivot at the middle of its rim.</summary>
        public static Sprite Pan() => Cached("Pan", () =>
        {
            var r = new Raster(-0.62f, -0.32f, 0.62f, 0.06f, 90f);
            Sdf bowl = (x, y) => Mathf.Max(Sketch.Ellipse(x, y, 0f, 0f, 0.56f, 0.28f), y);
            var brass = Pal.Hex("D8B866");
            Sketch.Wash(r, bowl, brass, 0.06f, 0.35f);
            Sketch.Hatch(r, (x, y) => Mathf.Max(bowl(x, y), x + 0.15f), 0.04f, 60f, 0.007f, Pal.A(Pal.WoodDark, 0.5f));
            Sketch.Outline(r, bowl, 0.02f, Pal.Ink, 1f, 0.004f);
            r.Box(-0.6f, -0.02f, 0.6f, 0.03f, brass, Pal.Ink, 0.012f, 0.02f);
            return r.ToSprite(0f, 0f, true);
        });

        /// <summary>The heap of sand that builds up in the pan; pivot at its base.</summary>
        public static Sprite PanSand() => Cached("PanSand", () =>
        {
            var r = new Raster(-0.52f, -0.02f, 0.52f, 0.3f, 90f);
            Sdf heap = (x, y) => Mathf.Max(Sketch.Ellipse(x, y, 0f, -0.04f, 0.48f, 0.28f), -y)
                                 + 0.015f * (Mathf.PerlinNoise(x * 10f, y * 10f) - 0.5f);
            Sketch.Wash(r, heap, Pal.Sand);
            Sketch.Stipple(r, heap, 260, 0.006f, 0.013f, Pal.SandDark, 91);
            Sketch.Outline(r, heap, 0.016f, Pal.InkSoft, 2f, 0.006f);
            return r.ToSprite(0f, 0f, true);
        });

        /// <summary>A heavy plank gate with a hazard-striped bottom rail. Pivot at the bottom centre.</summary>
        public static Sprite Gate(float w, float h) => Cached("Gate", () =>
        {
            float hw = w * 0.5f;
            var r = new Raster(-hw - 0.05f, -0.05f, hw + 0.05f, h + 0.05f, 72f);
            int planks = 3;
            for (int i = 0; i < planks; i++)
            {
                float x0 = -hw + i * w / planks, x1 = x0 + w / planks;
                r.Box(x0, 0f, x1, h, i == 1 ? Pal.Wood : Pal.Hex("B79B75"), Pal.Ink, 0.016f);
                r.Line((x0 + x1) * 0.5f, 0.3f, (x0 + x1) * 0.5f + 0.02f, h - 0.3f, 0.007f, Pal.A(Pal.WoodDark, 0.6f));
            }
            r.Box(-hw, h * 0.72f, hw, h * 0.8f, Pal.Hex("9AA3A6"), Pal.Ink, 0.014f);
            r.Box(-hw, h * 0.32f, hw, h * 0.4f, Pal.Hex("9AA3A6"), Pal.Ink, 0.014f);
            // hazard stripes along the bottom, like the barrier in the reference
            Sdf rail = (x, y) => Raster.SdBox(x, y, 0f, 0.12f, hw, 0.11f);
            r.Fill(rail, r.MinX, r.MinY, r.MaxX, r.MaxY, Pal.Yellow);
            Sketch.Hatch(r, rail, 0.16f, 45f, 0.07f, Pal.Hex("2E2C2A", 0.9f));
            Sketch.Outline(r, rail, 0.014f, Pal.Ink, 4f, 0.002f);
            r.Disc(0f, h - 0.02f, 0.05f, Pal.Hex("9AA3A6"), Pal.Ink, 0.012f);
            return r.ToSprite(0f, 0f, true);
        });

        public static Sprite GatePost(float h) => Cached("GatePost", () =>
        {
            var r = new Raster(-0.12f, -0.35f, 0.12f, h + 0.1f, 72f);
            r.Box(-0.08f, -0.35f, 0.08f, h, Pal.Wood, Pal.Ink, 0.016f);
            Sdf cap = (x, y) => Mathf.Max(Sketch.Ellipse(x, y, 0f, h, 0.12f, 0.06f), h - 0.01f - y);
            r.Fill(cap, r.MinX, r.MinY, r.MaxX, r.MaxY, Pal.Snow);
            return r.ToSprite(0f, 0f, true);
        });

        // ================================================================== sky, sea, ranges

        /// <summary>Tileable paper grain, drawn over everything at very low strength.</summary>
        public static Sprite PaperGrain() => Cached("PaperGrain", () =>
        {
            var r = new Raster(0f, 0f, 4f, 4f, 64f);
            r.Sample((x, y) =>
            {
                uint h = (uint)(Mathf.FloorToInt(x * 64f) * 73856093) ^ (uint)(Mathf.FloorToInt(y * 64f) * 19349663);
                h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
                float n = (h & 0xffff) / 65535f;
                if (n > 0.93f) return new Color(0.2f, 0.18f, 0.16f, (n - 0.93f) * 0.9f);
                if (n < 0.05f) return new Color(1f, 1f, 1f, 0.05f);
                return new Color(0f, 0f, 0f, 0f);
            }, 0f, 0f, 4f, 4f);
            var rng = new System.Random(2);
            for (int i = 0; i < 18; i++)
            {
                float x = 0.3f + Rnd(rng) * 3.4f, y = 0.3f + Rnd(rng) * 3.4f, a = Rnd(rng) * Mathf.PI;
                float l = 0.08f + Rnd(rng) * 0.2f;
                r.Line(x, y, x + Mathf.Cos(a) * l, y + Mathf.Sin(a) * l, 0.008f, new Color(0.3f, 0.27f, 0.24f, 0.06f));
            }
            var tex = r.ToTexture();
            tex.wrapMode = TextureWrapMode.Repeat;
            return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), Vector2.zero, 64f, 0, SpriteMeshType.FullRect);
        });

        public static Sprite Sun() => Cached("Sun", () =>
        {
            var r = new Raster(-2.4f, -2.4f, 2.4f, 2.4f, 40f);
            r.Glow(0f, 0f, 2.3f, Pal.A(Pal.Yellow, 0.35f));
            for (int i = 0; i < 14; i++)
            {
                float a = i * Mathf.PI * 2f / 14f;
                Sketch.Line(r, new Vector2(Mathf.Cos(a) * 0.72f, Mathf.Sin(a) * 0.72f), new Vector2(Mathf.Cos(a) * 1.05f, Mathf.Sin(a) * 1.05f), 0.03f, Pal.Ink, i, 0.03f);
            }
            Sdf disc = (x, y) => Raster.SdCircle(x, y, 0f, 0f, 0.58f);
            Sketch.Wash(r, disc, Pal.Yellow, 0.1f, 0.35f);
            Sketch.Outline(r, disc, 0.03f, Pal.Ink, 3f, 0.01f);
            return r.ToSprite(0f, 0f);
        });

        public static Sprite Cloud(int variant) => Cached("Cloud" + variant, () =>
        {
            var rng = new System.Random(500 + variant);
            var r = new Raster(-2.0f, -0.2f, 2.0f, 1.3f, 40f);
            int n = 4 + variant % 2;
            var c = new Vector3[n];
            for (int i = 0; i < n; i++)
                c[i] = new Vector3(-1.3f + 2.6f * i / (n - 1) + (Rnd(rng) - 0.5f) * 0.3f, 0.3f + Rnd(rng) * 0.35f, 0.3f + Rnd(rng) * 0.3f);
            Sdf shape = (x, y) =>
            {
                float d = 1e3f;
                foreach (var k in c) d = Mathf.Min(d, Raster.SdCircle(x, y, k.x, k.y, k.z));
                return Mathf.Max(d, 0.05f - y);
            };
            r.Fill(shape, r.MinX, r.MinY, r.MaxX, r.MaxY, Pal.A(Color.white, 0.55f));
            Sketch.Outline(r, shape, 0.03f, Pal.InkSoft, variant, 0.02f);
            return r.ToSprite(0f, 0f);
        });

        /// <summary>The sea at the left edge of the beach. Its local origin is world (0, 0).</summary>
        public static Sprite Sea(float x0, float x1, float surface, System.Func<float, float> ground) => Cached("Sea", () =>
        {
            // the water only fills the space above the sea bed, so it meets the shore instead of ending in a straight cut
            float Surf(float x) => surface + 0.04f * Mathf.Sin(x * 3.1f) + 0.02f * Mathf.Sin(x * 7.3f);
            float shoreX = x1;
            for (float x = x0; x <= x1; x += 0.01f) if (ground(x) > Surf(x)) { shoreX = x; break; }
            var r = new Raster(x0, -7f, x1, surface + 0.25f, 28f);
            Sdf water = (x, y) => Mathf.Max(y - Surf(x), ground(x) - 0.03f - y);
            Sketch.Wash(r, water, Pal.A(Pal.Sea, 0.88f), 0.12f, 0.25f);
            var rng = new System.Random(3);
            for (int i = 0; i < 90; i++)
            {
                float x = Mathf.Lerp(x0 + 0.3f, shoreX - 0.4f, Rnd(rng)), y = Mathf.Lerp(-6.5f, surface - 0.2f, Mathf.Sqrt(Rnd(rng)));
                if (y - 0.25f < ground(x)) continue;
                float l = 0.15f + Rnd(rng) * 0.3f;
                r.Arc(x, y - 0.12f, l, Mathf.PI * 0.3f, Mathf.PI * 0.7f, 0.018f, Pal.A(Pal.Hex("4F7F86"), 0.45f));
            }
            var top = new List<Vector2>();
            for (float x = x0; x <= shoreX; x += 0.1f) top.Add(new Vector2(x, Surf(x)));
            top.Add(new Vector2(shoreX, Surf(shoreX)));
            Sketch.Curve(r, top, 0.03f, Pal.Ink);
            for (int i = 0; i < 6; i++) r.Ellipse(shoreX - 0.25f - i * 0.25f, surface + 0.02f, 0.12f, 0.03f, Pal.A(Color.white, 0.8f));
            return r.ToSprite(0f, 0f);
        });

        /// <summary>A few wave crests that bob on top of the sea.</summary>
        public static Sprite Waves() => Cached("Waves", () =>
        {
            var r = new Raster(-6f, -0.4f, 6f, 0.4f, 40f);
            var rng = new System.Random(6);
            for (int i = 0; i < 9; i++)
            {
                float x = -5.5f + i * 1.3f + Rnd(rng) * 0.4f, y = -0.2f + Rnd(rng) * 0.35f;
                r.Arc(x, y - 0.2f, 0.25f, Mathf.PI * 0.25f, Mathf.PI * 0.75f, 0.025f, Pal.Ink);
            }
            return r.ToSprite(0f, 0f);
        });

        /// <summary>
        /// A long strip of distant ranges: soft dunes on the left turning into snowy peaks on the right.
        /// Local origin is the bottom-left corner. "near" ranges are taller with darker lines and hatching.
        /// </summary>
        public static Sprite Range(string key, float width, float height, float skirt, float snowFrom, float snowTo, bool near, int seed) => Cached(key, () =>
        {
            // the skirt is solid land under the ridges, so the strip never shows a bottom edge above the ground
            var r = new Raster(0f, 0f, width, height + skirt, near ? 22f : 18f);
            var rng = new System.Random(seed);
            int peaks = Mathf.CeilToInt(width / (near ? 4.2f : 3.2f));
            var px = new float[peaks];
            var ph = new float[peaks];
            var ps = new float[peaks];
            for (int i = 0; i < peaks; i++)
            {
                px[i] = (i + 0.2f + Rnd(rng) * 0.6f) * width / peaks;
                ph[i] = height * (near ? 0.45f : 0.55f) + Rnd(rng) * height * 0.35f;
                ps[i] = 0.55f + Rnd(rng) * 0.4f;
            }
            float Snowy(float x) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(snowFrom, snowTo, x));
            float RidgeExact(float x)
            {
                float peak = 0f;
                for (int i = 0; i < peaks; i++) peak = Mathf.Max(peak, ph[i] - Mathf.Abs(x - px[i]) * ps[i] * (near ? 1.1f : 1f));
                float dune = height * (near ? 0.22f : 0.3f) + Mathf.Sin(x * 0.55f + seed) * height * 0.06f + Mathf.Sin(x * 1.3f) * height * 0.03f;
                return skirt + Mathf.Lerp(dune, peak, Snowy(x)) + (Mathf.PerlinNoise(x * 1.7f, seed) - 0.5f) * 0.12f;
            }
            // one ridge height per pixel column, so the per-pixel passes below stay cheap
            var cols = new float[r.Width + 8];
            for (int i = 0; i < cols.Length; i++) cols[i] = RidgeExact((i + 0.5f) / r.Ppu);
            float Ridge(float x) => cols[Mathf.Clamp(Mathf.FloorToInt(x * r.Ppu), 0, cols.Length - 1)];
            Sdf land = (x, y) => y - Ridge(x);
            r.Shade((x, y) => land(x, y) < 0f ? 1f : 0f, r.MinX, r.MinY, r.MaxX, r.MaxY, Pal.Paper);
            r.Shade((x, y) => land(x, y) < 0f ? (1f - Snowy(x)) : 0f, r.MinX, r.MinY, r.MaxX, r.MaxY, Pal.A(Pal.SandLight, near ? 0.9f : 0.6f));
            // snow caps: the upper part of each snowy peak
            r.Shade((x, y) =>
            {
                float rr = Ridge(x);
                if (y > rr) return 0f;
                float cap = rr - height * 0.22f - 0.15f * Mathf.Sin(x * 4f);
                return y > cap ? Snowy(x) : Snowy(x) * 0.35f;
            }, r.MinX, r.MinY, r.MaxX, r.MaxY, near ? Pal.Snow : Pal.A(Pal.SnowShade, 0.6f));
            if (near)
            {
                Sketch.Hatch(r, (x, y) =>
                {
                    float rr = Ridge(x);
                    bool shadow = Ridge(x + 0.05f) < rr;
                    return shadow ? Mathf.Max(y - rr, 0.3f - Snowy(x)) : 1f;
                }, 0.12f, 65f, 0.012f, Pal.A(Pal.Hex("383634"), 0.22f));
            }
            var top = new List<Vector2>();
            for (float x = 0f; x <= width; x += 0.12f) top.Add(new Vector2(x, Ridge(x)));
            Sketch.Curve(r, top, 0.03f, near ? Pal.A(Pal.Ink, 0.42f) : Pal.InkSoft);
            if (!near)
            {
                // faint construction lines, like the overshooting pencil guides in the reference
                Sketch.Line(r, new Vector2(0.5f, skirt + height * 0.95f), new Vector2(width - 0.5f, skirt + height * 0.95f), 0.02f, Pal.InkFaint, 4, 0.4f);
            }
            return r.ToSprite(0f, 0f);
        });
    }
}
