using System;
using System.Collections.Generic;
using UnityEngine;

namespace Prototype
{
    /// <summary>Flat item-bar icons painted at runtime from signed-distance shapes (no texture assets needed).</summary>
    public static class ItemIcons
    {
        const int S = 160;
        static readonly Dictionary<ItemKind, Sprite> cache = new Dictionary<ItemKind, Sprite>();

        public static Sprite Get(ItemKind k)
        {
            if (cache.TryGetValue(k, out var s) && s) return s;
            var p = new Painter();
            switch (k)
            {
                case ItemKind.Fish: Fish(p); break;
                case ItemKind.EmptyBottle: Bottle(p, 0f); break;
                case ItemKind.FullBottle: Bottle(p, 1f); break;
                case ItemKind.HalfBottle: Bottle(p, 0.5f); break;
                case ItemKind.Egg: Egg(p); break;
                case ItemKind.Chick: Chick(p); break;
            }
            s = p.ToSprite(k.ToString());
            cache[k] = s;
            return s;
        }

        // ---------------------------------------------------------------- shapes (uv space 0..1, y up)

        static Func<Vector2, float> Circle(float cx, float cy, float r) => q => Vector2.Distance(q, new Vector2(cx, cy)) - r;

        static Func<Vector2, float> Ellipse(float cx, float cy, float rx, float ry, float rotDeg = 0f)
        {
            float a = -rotDeg * Mathf.Deg2Rad, ca = Mathf.Cos(a), sa = Mathf.Sin(a);
            return q =>
            {
                float x = q.x - cx, y = q.y - cy;
                float u = x * ca - y * sa, v = x * sa + y * ca;
                float k = new Vector2(u / rx, v / ry).magnitude;
                return (k - 1f) * Mathf.Min(rx, ry);
            };
        }

        static Func<Vector2, float> RoundBox(float x0, float y0, float x1, float y1, float r)
        {
            Vector2 c = new Vector2((x0 + x1) * 0.5f, (y0 + y1) * 0.5f), h = new Vector2((x1 - x0) * 0.5f - r, (y1 - y0) * 0.5f - r);
            return q =>
            {
                Vector2 d = new Vector2(Mathf.Abs(q.x - c.x) - h.x, Mathf.Abs(q.y - c.y) - h.y);
                return new Vector2(Mathf.Max(d.x, 0f), Mathf.Max(d.y, 0f)).magnitude + Mathf.Min(Mathf.Max(d.x, d.y), 0f) - r;
            };
        }

        static Func<Vector2, float> Segment(Vector2 a, Vector2 b, float w) => q =>
        {
            Vector2 pa = q - a, ba = b - a;
            float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / ba.sqrMagnitude);
            return (pa - ba * h).magnitude - w;
        };

        static Func<Vector2, float> Polyline(float w, params Vector2[] pts) => q =>
        {
            float d = float.MaxValue;
            for (int i = 0; i < pts.Length - 1; i++) d = Mathf.Min(d, Segment(pts[i], pts[i + 1], w)(q));
            return d;
        };

        static Func<Vector2, float> Tri(Vector2 a, Vector2 b, Vector2 c)
        {
            float area = (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
            if (area < 0f) { var t = b; b = c; c = t; }
            return q =>
            {
                float E(Vector2 p0, Vector2 p1)
                {
                    Vector2 e = p1 - p0, n = new Vector2(e.y, -e.x).normalized;
                    return Vector2.Dot(q - p0, n);
                }
                return Mathf.Max(E(a, b), Mathf.Max(E(b, c), E(c, a)));
            };
        }

        static Func<Vector2, float> Union(params Func<Vector2, float>[] f) => q =>
        {
            float d = float.MaxValue;
            foreach (var g in f) d = Mathf.Min(d, g(q));
            return d;
        };

        static Func<Vector2, float> Inter(Func<Vector2, float> a, Func<Vector2, float> b) => q => Mathf.Max(a(q), b(q));
        static Func<Vector2, float> Minus(Func<Vector2, float> a, Func<Vector2, float> b) => q => Mathf.Max(a(q), -b(q));

        static Color Hex(string h) { ColorUtility.TryParseHtmlString(h, out var c); return c; }
        static readonly Color Ink = new Color(0.16f, 0.13f, 0.11f, 0.95f);

        // ---------------------------------------------------------------- icons

        static void Fish(Painter p)
        {
            // a little whale, the same colours as the whale of the ending
            Color body = Hex("#5F7F8C"), belly = Hex("#C8D6DA"), dark = Hex("#4A6672");
            var torso = Ellipse(0.53f, 0.5f, 0.3f, 0.2f);
            var stock = Ellipse(0.24f, 0.53f, 0.11f, 0.075f, 12f);
            var flukeA = Tri(new Vector2(0.17f, 0.55f), new Vector2(0.04f, 0.72f), new Vector2(0.11f, 0.52f));
            var flukeB = Tri(new Vector2(0.17f, 0.53f), new Vector2(0.03f, 0.40f), new Vector2(0.12f, 0.55f));
            var whole = Union(torso, stock, flukeA, flukeB);
            p.Fill(whole, Ink, 0.022f);
            p.Fill(whole, body);
            p.Fill(Inter(torso, Ellipse(0.56f, 0.38f, 0.3f, 0.13f)), belly);
            p.Fill(Tri(new Vector2(0.5f, 0.42f), new Vector2(0.4f, 0.27f), new Vector2(0.58f, 0.4f)), Ink, 0.018f);
            p.Fill(Tri(new Vector2(0.5f, 0.42f), new Vector2(0.4f, 0.27f), new Vector2(0.58f, 0.4f)), dark);
            p.Fill(Circle(0.71f, 0.53f, 0.028f), Ink);
            p.Fill(Polyline(0.008f, new Vector2(0.76f, 0.44f), new Vector2(0.8f, 0.45f)), Ink);
        }

        static void Bottle(Painter p, float level)
        {
            var body = RoundBox(0.35f, 0.1f, 0.65f, 0.66f, 0.07f);
            var shoulder = Ellipse(0.5f, 0.66f, 0.15f, 0.1f);
            var neck = RoundBox(0.44f, 0.66f, 0.56f, 0.82f, 0.02f);
            var outline = Union(body, shoulder, neck);
            var cap = RoundBox(0.42f, 0.8f, 0.58f, 0.92f, 0.025f);
            p.Fill(outline, Ink, 0.02f);
            p.Fill(outline, new Color(0.86f, 0.94f, 0.98f, 1f));   // clear plastic
            bool full = level > 0.75f;
            if (level > 0f)
            {
                float top = Mathf.Lerp(0.1f, 0.6f, level);
                p.Fill(Inter(Union(body, shoulder), q => q.y - top), Hex("#2F86D6"));
                p.Fill(Inter(Union(body, shoulder), q => Mathf.Abs(q.y - (top - 0.015f)) - 0.018f), Hex("#7CC4F2"));
                p.Fill(Circle(0.44f, 0.2f, 0.025f), new Color(1f, 1f, 1f, 0.75f));
                if (full)
                {
                    p.Fill(Circle(0.55f, 0.38f, 0.018f), new Color(1f, 1f, 1f, 0.75f));
                    p.Fill(Circle(0.47f, 0.48f, 0.014f), new Color(1f, 1f, 1f, 0.75f));
                }
                else p.Fill(Circle(0.55f, 0.26f, 0.016f), new Color(1f, 1f, 1f, 0.75f));
            }
            else
            {
                // empty: a dry streak and a single drop at the bottom
                p.Fill(Inter(body, q => q.y - 0.14f), new Color(0.62f, 0.74f, 0.8f, 0.6f));
            }
            p.Fill(RoundBox(0.39f, 0.18f, 0.43f, 0.6f, 0.02f), new Color(1f, 1f, 1f, 0.7f)); // shine
            p.Fill(RoundBox(0.35f, 0.42f, 0.65f, 0.5f, 0.0f), full ? new Color(1f, 1f, 1f, 0.35f) : new Color(1f, 1f, 1f, 0.5f)); // label
            p.Fill(cap, Ink, 0.018f);
            p.Fill(cap, Hex("#2F6FB0"));
        }

        static void Egg(Painter p)
        {
            var shell = Ellipse(0.5f, 0.48f, 0.27f, 0.36f);
            p.Fill(shell, Ink, 0.02f);
            p.Fill(shell, Hex("#F3ECDC"));
            p.Fill(Inter(shell, Ellipse(0.42f, 0.56f, 0.17f, 0.25f)), new Color(1f, 1f, 1f, 0.35f));
            var rng = new System.Random(7);
            for (int k = 0; k < 11; k++)
            {
                float x = 0.3f + (float)rng.NextDouble() * 0.4f, y = 0.2f + (float)rng.NextDouble() * 0.5f;
                p.Fill(Inter(shell, Circle(x, y, 0.012f + (float)rng.NextDouble() * 0.012f)), Hex("#B8A586"));
            }
            p.Fill(Inter(shell, Polyline(0.011f, new Vector2(0.22f, 0.6f), new Vector2(0.32f, 0.68f), new Vector2(0.4f, 0.6f),
                new Vector2(0.49f, 0.7f), new Vector2(0.58f, 0.61f), new Vector2(0.67f, 0.69f), new Vector2(0.78f, 0.6f))), Ink);
            p.Fill(Polyline(0.009f, new Vector2(0.49f, 0.7f), new Vector2(0.5f, 0.77f), new Vector2(0.46f, 0.81f)), Ink);
        }

        static void Chick(Painter p)
        {
            Color yellow = Hex("#F4C431"), wing = Hex("#E2A91F"), orange = Hex("#E8833A");
            var body = Ellipse(0.5f, 0.36f, 0.27f, 0.23f);
            var head = Circle(0.55f, 0.64f, 0.17f);
            var tuft = Ellipse(0.53f, 0.83f, 0.03f, 0.06f, -20f);
            var whole = Union(body, head, tuft);
            // feet
            p.Fill(Polyline(0.016f, new Vector2(0.42f, 0.14f), new Vector2(0.42f, 0.06f), new Vector2(0.37f, 0.04f)), orange);
            p.Fill(Polyline(0.016f, new Vector2(0.56f, 0.14f), new Vector2(0.56f, 0.06f), new Vector2(0.61f, 0.04f)), orange);
            p.Fill(whole, Ink, 0.02f);
            p.Fill(whole, yellow);
            p.Fill(Ellipse(0.4f, 0.35f, 0.13f, 0.09f, 25f), wing);
            var beak = Tri(new Vector2(0.7f, 0.68f), new Vector2(0.83f, 0.63f), new Vector2(0.7f, 0.59f));
            p.Fill(beak, Ink, 0.012f);
            p.Fill(beak, orange);
            p.Fill(Circle(0.61f, 0.69f, 0.026f), Ink);
            p.Fill(Circle(0.62f, 0.7f, 0.009f), Color.white);
            p.Fill(Circle(0.66f, 0.6f, 0.03f), new Color(1f, 0.55f, 0.45f, 0.45f));
            // a bit of shell still around its bottom
            var shellCup = Inter(Ellipse(0.5f, 0.2f, 0.3f, 0.14f), q => q.y - (0.22f + (Mathf.Repeat(q.x * 12.5f, 1f) < 0.5f ? 0.03f : -0.01f)));
            p.Fill(shellCup, Ink, 0.018f);
            p.Fill(shellCup, Hex("#F3ECDC"));
        }

        // ---------------------------------------------------------------- painter

        class Painter
        {
            readonly Color[] px = new Color[S * S];

            /// <summary>Paints a shape (signed distance in uv units, negative inside), anti-aliased. grow > 0 thickens it.</summary>
            public void Fill(Func<Vector2, float> sdf, Color c, float grow = 0f)
            {
                for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    var q = new Vector2((x + 0.5f) / S, (y + 0.5f) / S);
                    float d = sdf(q) - grow;
                    float cov = Mathf.Clamp01(0.5f - d * S);
                    if (cov <= 0f) continue;
                    int i = y * S + x;
                    float a = c.a * cov;
                    Color dst = px[i];
                    float outA = a + dst.a * (1f - a);
                    if (outA <= 0f) continue;
                    Color rgb = (c * a + dst * dst.a * (1f - a)) / outA;
                    rgb.a = outA;
                    px[i] = rgb;
                }
            }

            public Sprite ToSprite(string name)
            {
                var tex = new Texture2D(S, S, TextureFormat.RGBA32, false) { name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                tex.SetPixels(px);
                tex.Apply();
                return Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 100f);
            }
        }
    }
}
