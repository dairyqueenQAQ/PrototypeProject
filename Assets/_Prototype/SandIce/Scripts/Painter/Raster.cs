using UnityEngine;

namespace Prototype.SandIce
{
    /// <summary>Signed distance in local units: negative inside the shape.</summary>
    public delegate float Sdf(float x, float y);

    /// <summary>
    /// A tiny anti-aliased software painter. Shapes are given in local units (the same units the sprite will use
    /// in the world), filled through signed distance functions and composited "over" each other.
    /// Copied from the Jigsaw prototype so this prototype does not depend on it. Every sprite is painted at runtime.
    /// </summary>
    public class Raster
    {
        public readonly int Width, Height;
        public readonly float Ppu, MinX, MinY;
        readonly Color[] px;

        public Raster(float minX, float minY, float maxX, float maxY, float ppu)
        {
            Ppu = ppu;
            MinX = minX;
            MinY = minY;
            Width = Mathf.Max(1, Mathf.CeilToInt((maxX - minX) * ppu));
            Height = Mathf.Max(1, Mathf.CeilToInt((maxY - minY) * ppu));
            px = new Color[Width * Height];
            var clear = new Color(1f, 1f, 1f, 0f);
            for (int i = 0; i < px.Length; i++) px[i] = clear;
        }

        public float MaxX => MinX + Width / Ppu;
        public float MaxY => MinY + Height / Ppu;

        // ---------------------------------------------------------------- distance functions

        public static float SdBox(float x, float y, float cx, float cy, float hx, float hy, float r = 0f)
        {
            r = Mathf.Min(r, Mathf.Min(hx, hy));
            float qx = Mathf.Abs(x - cx) - hx + r, qy = Mathf.Abs(y - cy) - hy + r;
            float ox = Mathf.Max(qx, 0f), oy = Mathf.Max(qy, 0f);
            return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
        }

        public static float SdCircle(float x, float y, float cx, float cy, float r)
        {
            float dx = x - cx, dy = y - cy;
            return Mathf.Sqrt(dx * dx + dy * dy) - r;
        }

        public static float SdSegment(float x, float y, float ax, float ay, float bx, float by)
        {
            float pax = x - ax, pay = y - ay, bax = bx - ax, bay = by - ay;
            float h = Mathf.Clamp01((pax * bax + pay * bay) / (bax * bax + bay * bay + 1e-9f));
            float dx = pax - bax * h, dy = pay - bay * h;
            return Mathf.Sqrt(dx * dx + dy * dy);
        }

        public static float SdPoly(Vector2[] v, float x, float y)
        {
            float d = (x - v[0].x) * (x - v[0].x) + (y - v[0].y) * (y - v[0].y);
            float s = 1f;
            for (int i = 0, j = v.Length - 1; i < v.Length; j = i, i++)
            {
                float ex = v[j].x - v[i].x, ey = v[j].y - v[i].y;
                float wx = x - v[i].x, wy = y - v[i].y;
                float h = Mathf.Clamp01((wx * ex + wy * ey) / (ex * ex + ey * ey + 1e-9f));
                float bx = wx - ex * h, by = wy - ey * h;
                d = Mathf.Min(d, bx * bx + by * by);
                bool c1 = y >= v[i].y, c2 = y < v[j].y, c3 = ex * wy > ey * wx;
                if ((c1 && c2 && c3) || (!c1 && !c2 && !c3)) s = -s;
            }
            return s * Mathf.Sqrt(d);
        }

        // ---------------------------------------------------------------- core fill

        // optional clip rectangle in pixels (inclusive)
        int cx0, cy0, cx1 = int.MaxValue, cy1 = int.MaxValue;

        /// <summary>Restricts painting to a local rectangle until ClearClip.</summary>
        public void SetClip(float x0, float y0, float x1, float y1)
        {
            cx0 = Mathf.FloorToInt((x0 - MinX) * Ppu);
            cy0 = Mathf.FloorToInt((y0 - MinY) * Ppu);
            cx1 = Mathf.CeilToInt((x1 - MinX) * Ppu) - 1;
            cy1 = Mathf.CeilToInt((y1 - MinY) * Ppu) - 1;
        }

        public void ClearClip()
        {
            cx0 = cy0 = 0;
            cx1 = cy1 = int.MaxValue;
        }

        void PixelRange(float x0, float y0, float x1, float y1, float pad, out int ix0, out int iy0, out int ix1, out int iy1)
        {
            ix0 = Mathf.Max(Mathf.Max(0, cx0), Mathf.FloorToInt((x0 - pad - MinX) * Ppu));
            ix1 = Mathf.Min(Mathf.Min(Width - 1, cx1), Mathf.CeilToInt((x1 + pad - MinX) * Ppu));
            iy0 = Mathf.Max(Mathf.Max(0, cy0), Mathf.FloorToInt((y0 - pad - MinY) * Ppu));
            iy1 = Mathf.Min(Mathf.Min(Height - 1, cy1), Mathf.CeilToInt((y1 + pad - MinY) * Ppu));
        }

        /// <summary>Paints colours given per point (used to copy override art in).</summary>
        public void Sample(System.Func<float, float, Color> color, float x0, float y0, float x1, float y1)
        {
            PixelRange(x0, y0, x1, y1, 0f, out int ix0, out int iy0, out int ix1, out int iy1);
            for (int iy = iy0; iy <= iy1; iy++)
            {
                float y = MinY + (iy + 0.5f) / Ppu;
                for (int ix = ix0; ix <= ix1; ix++)
                {
                    float x = MinX + (ix + 0.5f) / Ppu;
                    var c = color(x, y);
                    if (c.a <= 0.001f) continue;
                    Blend(iy * Width + ix, c, c.a);
                }
            }
        }

        public void Fill(Sdf sdf, float x0, float y0, float x1, float y1, Color c)
        {
            float pad = 2f / Ppu;
            PixelRange(x0, y0, x1, y1, pad, out int ix0, out int iy0, out int ix1, out int iy1);
            for (int iy = iy0; iy <= iy1; iy++)
            {
                float y = MinY + (iy + 0.5f) / Ppu;
                int row = iy * Width;
                for (int ix = ix0; ix <= ix1; ix++)
                {
                    float x = MinX + (ix + 0.5f) / Ppu;
                    float a = Mathf.Clamp01(0.5f - sdf(x, y) * Ppu) * c.a;
                    if (a <= 0.001f) continue;
                    Blend(row + ix, c, a);
                }
            }
        }

        void Blend(int i, Color c, float a)
        {
            Color d = px[i];
            float k = d.a * (1f - a);
            float outA = a + k;
            if (outA <= 1e-5f) return;
            px[i] = new Color((c.r * a + d.r * k) / outA, (c.g * a + d.g * k) / outA, (c.b * a + d.b * k) / outA, outA);
        }

        /// <summary>Paints a colour whose alpha comes from a function (gradients, glows).</summary>
        public void Shade(System.Func<float, float, float> alpha, float x0, float y0, float x1, float y1, Color c)
        {
            PixelRange(x0, y0, x1, y1, 0f, out int ix0, out int iy0, out int ix1, out int iy1);
            for (int iy = iy0; iy <= iy1; iy++)
            {
                float y = MinY + (iy + 0.5f) / Ppu;
                for (int ix = ix0; ix <= ix1; ix++)
                {
                    float x = MinX + (ix + 0.5f) / Ppu;
                    float a = Mathf.Clamp01(alpha(x, y)) * c.a;
                    if (a <= 0.001f) continue;
                    Blend(iy * Width + ix, c, a);
                }
            }
        }

        public void Glow(float cx, float cy, float r, Color c)
        {
            Shade((x, y) =>
            {
                float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) / r;
                float k = Mathf.Clamp01(1f - d);
                return k * k;
            }, cx - r, cy - r, cx + r, cy + r, c);
        }

        /// <summary>Multiplies the alpha of everything painted so far by the coverage of a shape.</summary>
        public void Clip(Sdf sdf)
        {
            for (int iy = 0; iy < Height; iy++)
            {
                float y = MinY + (iy + 0.5f) / Ppu;
                for (int ix = 0; ix < Width; ix++)
                {
                    float x = MinX + (ix + 0.5f) / Ppu;
                    int i = iy * Width + ix;
                    var c = px[i];
                    c.a *= Mathf.Clamp01(0.5f - sdf(x, y) * Ppu);
                    px[i] = c;
                }
            }
        }

        /// <summary>A stroke of width w just inside the boundary of a shape.</summary>
        public void Stroke(Sdf sdf, float w, Color c)
        {
            Fill((x, y) => Mathf.Abs(sdf(x, y) + w * 0.5f) - w * 0.5f, MinX, MinY, MaxX, MaxY, c);
        }

        // ---------------------------------------------------------------- shapes

        public void Rect(float x0, float y0, float x1, float y1, Color c, float r = 0f)
        {
            if (x1 < x0) { var t = x0; x0 = x1; x1 = t; }
            if (y1 < y0) { var t = y0; y0 = y1; y1 = t; }
            float cx = (x0 + x1) * 0.5f, cy = (y0 + y1) * 0.5f, hx = (x1 - x0) * 0.5f, hy = (y1 - y0) * 0.5f;
            Fill((x, y) => SdBox(x, y, cx, cy, hx, hy, r), x0, y0, x1, y1, c);
        }

        /// <summary>A filled rectangle with an ink outline.</summary>
        public void Box(float x0, float y0, float x1, float y1, Color fill, Color ink, float line = 0.025f, float r = 0f)
        {
            Rect(x0, y0, x1, y1, ink, r);
            Rect(x0 + line, y0 + line, x1 - line, y1 - line, fill, Mathf.Max(0f, r - line));
        }

        public void Circle(float cx, float cy, float r, Color c)
        {
            Fill((x, y) => SdCircle(x, y, cx, cy, r), cx - r, cy - r, cx + r, cy + r, c);
        }

        public void Disc(float cx, float cy, float r, Color fill, Color ink, float line = 0.025f)
        {
            Circle(cx, cy, r, ink);
            Circle(cx, cy, r - line, fill);
        }

        public void Ring(float cx, float cy, float r, float w, Color c)
        {
            Fill((x, y) => Mathf.Abs(SdCircle(x, y, cx, cy, r)) - w * 0.5f, cx - r - w, cy - r - w, cx + r + w, cy + r + w, c);
        }

        public void Ellipse(float cx, float cy, float rx, float ry, Color c)
        {
            float m = Mathf.Min(rx, ry);
            Fill((x, y) =>
            {
                float dx = (x - cx) / rx, dy = (y - cy) / ry;
                return (Mathf.Sqrt(dx * dx + dy * dy) - 1f) * m;
            }, cx - rx, cy - ry, cx + rx, cy + ry, c);
        }

        public void Line(float ax, float ay, float bx, float by, float w, Color c)
        {
            float h = w * 0.5f;
            Fill((x, y) => SdSegment(x, y, ax, ay, bx, by) - h,
                Mathf.Min(ax, bx) - h, Mathf.Min(ay, by) - h, Mathf.Max(ax, bx) + h, Mathf.Max(ay, by) + h, c);
        }

        /// <summary>A capsule with an ink outline (limbs, handles, pipes).</summary>
        public void InkLine(float ax, float ay, float bx, float by, float w, Color fill, Color ink, float line = 0.022f)
        {
            Line(ax, ay, bx, by, w + line * 2f, ink);
            Line(ax, ay, bx, by, w, fill);
        }

        public void Polyline(float w, Color c, params Vector2[] p)
        {
            for (int i = 0; i + 1 < p.Length; i++) Line(p[i].x, p[i].y, p[i + 1].x, p[i + 1].y, w, c);
        }

        public void Poly(Color c, params Vector2[] v)
        {
            float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
            foreach (var p in v)
            {
                x0 = Mathf.Min(x0, p.x); y0 = Mathf.Min(y0, p.y);
                x1 = Mathf.Max(x1, p.x); y1 = Mathf.Max(y1, p.y);
            }
            Fill((x, y) => SdPoly(v, x, y), x0, y0, x1, y1, c);
        }

        /// <summary>An arc of a circle from angle a0 to a1 (radians, counter-clockwise).</summary>
        public void Arc(float cx, float cy, float r, float a0, float a1, float w, Color c)
        {
            float mid = (a0 + a1) * 0.5f, half = Mathf.Abs(a1 - a0) * 0.5f;
            float ax = cx + Mathf.Cos(a0) * r, ay = cy + Mathf.Sin(a0) * r;
            float bx = cx + Mathf.Cos(a1) * r, by = cy + Mathf.Sin(a1) * r;
            Fill((x, y) =>
            {
                float ang = Mathf.Atan2(y - cy, x - cx);
                float delta = Mathf.DeltaAngle(mid * Mathf.Rad2Deg, ang * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                float d = Mathf.Abs(delta) <= half
                    ? Mathf.Abs(SdCircle(x, y, cx, cy, r))
                    : Mathf.Min(Mathf.Sqrt((x - ax) * (x - ax) + (y - ay) * (y - ay)), Mathf.Sqrt((x - bx) * (x - bx) + (y - by) * (y - by)));
                return d - w * 0.5f;
            }, cx - r - w, cy - r - w, cx + r + w, cy + r + w, c);
        }

        /// <summary>A toothed gear; radius is the pitch radius.</summary>
        public void Gear(float cx, float cy, float r, int teeth, float depth, Color c, float angle = 0f)
        {
            float outer = r + depth;
            Fill((x, y) =>
            {
                float dx = x - cx, dy = y - cy;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Atan2(dy, dx) - angle;
                float wave = Mathf.Cos(a * teeth);
                float prof = r + depth * Mathf.Clamp(wave * 2.2f, -1f, 1f);
                return (dist - prof) * 0.8f;
            }, cx - outer, cy - outer, cx + outer, cy + outer, c);
        }

        // ---------------------------------------------------------------- output

        /// <summary>Spreads colour into fully transparent pixels so bilinear filtering shows no dark fringes.</summary>
        void Bleed()
        {
            var filled = new bool[px.Length];
            for (int i = 0; i < px.Length; i++) filled[i] = px[i].a > 0.004f;
            for (int pass = 0; pass < 2; pass++)
            {
                var next = (bool[])filled.Clone();
                for (int iy = 0; iy < Height; iy++)
                for (int ix = 0; ix < Width; ix++)
                {
                    int i = iy * Width + ix;
                    if (filled[i]) continue;
                    float r = 0, g = 0, b = 0, n = 0;
                    for (int k = 0; k < 4; k++)
                    {
                        int nx = ix + (k == 0 ? 1 : k == 1 ? -1 : 0), ny = iy + (k == 2 ? 1 : k == 3 ? -1 : 0);
                        if (nx < 0 || ny < 0 || nx >= Width || ny >= Height) continue;
                        int j = ny * Width + nx;
                        if (!filled[j]) continue;
                        r += px[j].r; g += px[j].g; b += px[j].b; n++;
                    }
                    if (n <= 0) continue;
                    px[i] = new Color(r / n, g / n, b / n, px[i].a);
                    next[i] = true;
                }
                filled = next;
            }
        }

        public Texture2D ToTexture(bool mips = false)
        {
            Bleed();
            var t = new Texture2D(Width, Height, TextureFormat.RGBA32, mips, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                anisoLevel = 2
            };
            t.SetPixels(px);
            t.Apply(mips, true);
            return t;
        }

        /// <summary>Makes a sprite whose pivot is the given local point.</summary>
        public Sprite ToSprite(float pivotX = 0f, float pivotY = 0f, bool mips = false)
        {
            var tex = ToTexture(mips);
            var pivot = new Vector2((pivotX - MinX) * Ppu / Width, (pivotY - MinY) * Ppu / Height);
            return Sprite.Create(tex, new Rect(0, 0, Width, Height), pivot, Ppu, 0, SpriteMeshType.FullRect);
        }
    }
}
