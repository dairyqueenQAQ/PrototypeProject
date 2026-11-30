using System.Collections.Generic;
using UnityEngine;

namespace Prototype.SandIce
{
    /// <summary>Where everything sits on the shared map (world units; x grows from the beach towards the ice field).</summary>
    public static class Layout
    {
        public static readonly Vector2[] Ground =
        {
            new Vector2(-16f, -6.2f), new Vector2(-6f, -5.6f), new Vector2(-2.2f, -2f), new Vector2(-0.4f, -0.5f), new Vector2(0.6f, 0f),
            new Vector2(22f, 0f), new Vector2(25f, 0.25f), new Vector2(29f, 1.1f), new Vector2(34f, 2.3f),
            new Vector2(39f, 3.5f), new Vector2(43f, 4.5f), new Vector2(49f, 4.5f), new Vector2(52f, 5.2f),
            // a long flat stretch of snow after the sand person's last spot (72), where his buttons and pine cone fall off
            new Vector2(56f, 6.3f), new Vector2(59.5f, 7f), new Vector2(81f, 7f), new Vector2(86f, 7.25f), new Vector2(91f, 7f),
            new Vector2(97f, 7f), new Vector2(102f, 7.6f), new Vector2(107f, 8f), new Vector2(120f, 8f),
        };

        public const float SnowStart = 22f;
        public const float SeaSurface = -0.18f;
        public const float WalkMinX = 0.8f, WalkMaxX = 115.5f;
        public const float CamMinX = -3.5f, CamMaxX = 117f;

        public const float HouseX = 2.6f, SandStartX = 4.6f, TableX = 6.4f, PerchX = 9.8f;
        public const float FriendX = 13.4f, FriendHouseX = 16.2f, SignX = 20.8f;
        /// <summary>The sand person cannot leave the beach before the bird has the letter.</summary>
        public const float BeachLimitX = 19.4f;

        public const float HoleX0 = 45f, HoleX1 = 47.6f, HoleDepth = 1.25f;
        public const float PivotX = 64.2f;
        /// <summary>Where the sand person's walk ends, a little past the gate.</summary>
        public const float SandEndX = 72f;

        /// <summary>The ice person's home, twice as far from SandEndX as it used to be.</summary>
        public const float IcePostX = 108.2f, IceStartX = 109.8f, IglooX = 112.8f;
    }

    /// <summary>Builds the static scenery at runtime: ground, sea, sky layers and props.</summary>
    public static class World
    {
        const float GroundPpu = 32f;

        static SpriteRenderer Place(Transform parent, string name, Sprite s, int order, Vector3 pos, bool flip = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = s;
            sr.sortingOrder = order;
            sr.flipX = flip;
            return sr;
        }

        static float Hash(int x, int y)
        {
            uint h = (uint)(x * 73856093) ^ (uint)(y * 19349663);
            h ^= h >> 13;
            h *= 0x5bd1e995;
            h ^= h >> 15;
            return (h & 0xffff) / 65535f;
        }

        // ------------------------------------------------------------------ ground

        public static void BuildGround(Transform parent, Track track, float holeX0, float holeX1, float holeDepth)
        {
            var root = new GameObject("Ground").transform;
            root.SetParent(parent, false);
            float start = track.MinX, end = track.MaxX;
            for (float a = start; a < end - 0.01f; a += 10f)
            {
                float b = Mathf.Min(end, a + 10f);
                var s = GroundChunk(track, a, b, holeX0, holeX1, holeDepth);
                Place(root, "Ground " + a, s, Z.Ground, Vector3.zero);
            }
        }

        static float Wobble(float x) => (Mathf.PerlinNoise(x * 0.9f, 3.3f) - 0.5f) * 0.04f;

        /// <summary>One 10-unit slice of the ground, painted in world coordinates (so it is placed at the origin).</summary>
        static Sprite GroundChunk(Track track, float a, float b, float hx0, float hx1, float hDepth)
        {
            // the top edge, with the ice hole cut in as a notch
            var top = new List<Vector2>();
            const float step = 0.2f;
            float holeY = track.GroundAt((hx0 + hx1) * 0.5f);
            bool notchAdded = false;
            for (float x = a - 0.6f; x <= b + 0.6f; x += step)
            {
                if (x > hx0 && x < hx1)
                {
                    if (!notchAdded)
                    {
                        top.Add(new Vector2(hx0, holeY));
                        top.Add(new Vector2(hx0 + 0.12f, holeY - hDepth));
                        top.Add(new Vector2(hx1 - 0.12f, holeY - hDepth));
                        top.Add(new Vector2(hx1, holeY));
                        notchAdded = true;
                    }
                    continue;
                }
                top.Add(new Vector2(x, track.GroundAt(x) + Wobble(x)));
            }

            float minY = float.MaxValue, maxY = float.MinValue;
            foreach (var p in top)
            {
                minY = Mathf.Min(minY, p.y);
                maxY = Mathf.Max(maxY, p.y);
            }
            var r = new Raster(a - 0.02f, minY - 7.5f, b + 0.02f, maxY + 0.4f, GroundPpu);

            // surface height per pixel column (straight from the top polyline, so the notch is included)
            var cols = new float[r.Width];
            int seg = 0;
            for (int i = 0; i < cols.Length; i++)
            {
                float x = r.MinX + (i + 0.5f) / r.Ppu;
                while (seg < top.Count - 2 && top[seg + 1].x < x) seg++;
                var p0 = top[seg];
                var p1 = top[seg + 1];
                float t = Mathf.Clamp01((x - p0.x) / Mathf.Max(1e-5f, p1.x - p0.x));
                cols[i] = Mathf.Lerp(p0.y, p1.y, t);
            }
            float G(float x) => cols[Mathf.Clamp(Mathf.FloorToInt((x - r.MinX) * r.Ppu), 0, cols.Length - 1)];

            float snowX = track.snowStartX;
            float iceA = hx0 - 1.4f, iceB = hx1 + 1.4f;
            var sandGround = Pal.SandGround;
            var wetSand = Pal.Hex("D3C29E");
            var rock = Pal.Rock;
            var snow = Pal.Snow;
            var shade = Pal.SnowShade;
            var ice = Pal.Ice;
            var ink = Pal.Hex("383634");

            r.Sample((x, y) =>
            {
                float d = G(x) - y; // depth below the surface
                float cov = Mathf.Clamp01(0.5f + d * r.Ppu);
                if (cov <= 0f) return Color.clear;

                int ix = Mathf.FloorToInt(x * r.Ppu), iy = Mathf.FloorToInt(y * r.Ppu);
                float n = Hash(ix, iy);

                // ragged beach / snow boundary
                float sx = x + (Mathf.PerlinNoise(x * 1.1f, y * 1.4f) - 0.5f) * 1.4f + (Mathf.PerlinNoise(x * 6f, y * 6f) - 0.5f) * 0.25f;
                float snowness = Mathf.InverseLerp(snowX - 0.06f, snowX + 0.06f, sx);

                Color sandCol = Color.Lerp(wetSand, sandGround, Mathf.InverseLerp(0f, 2f, x));
                if (n > 0.975f) sandCol = Color.Lerp(sandCol, Pal.SandDark, 0.7f);
                else if (n < 0.02f) sandCol = Color.Lerp(sandCol, Color.white, 0.6f);

                float band = 0.5f + 0.07f * Mathf.Sin(x * 2.3f) + 0.04f * Mathf.Sin(x * 5.1f);
                Color snowCol;
                if (d < band)
                {
                    snowCol = snow;
                    if (d > band - 0.12f) snowCol = Color.Lerp(snow, shade, 0.6f);
                    if (x > iceA && x < iceB && d < 0.3f) snowCol = Color.Lerp(snowCol, ice, 0.55f);
                }
                else
                {
                    snowCol = rock;
                    float t = (x * 0.72f + y * 0.69f) / 0.24f;
                    if (Mathf.Abs(t - Mathf.Round(t)) * 0.24f < 0.012f && d > band + 0.25f) snowCol = Color.Lerp(rock, ink, 0.13f);
                    if (n > 0.985f) snowCol = Color.Lerp(snowCol, ink, 0.2f);
                }

                var c = Color.Lerp(sandCol, snowCol, snowness);
                // faint strata lines deep in the ground
                for (int k = 0; k < 3; k++)
                {
                    float sd = 1.7f + k * 1.6f + 0.12f * Mathf.Sin(x * 0.7f + k);
                    if (Mathf.Abs(d - sd) < 0.016f) c = Color.Lerp(c, ink, 0.18f);
                }
                c.a = cov;
                return c;
            }, r.MinX, r.MinY, r.MaxX, r.MaxY);

            // snow band underside, a light pencil line
            var under = new List<Vector2>();
            for (float x = Mathf.Max(a - 0.1f, snowX + 0.4f); x <= b + 0.1f; x += 0.15f)
            {
                if (x > hx0 - 0.05f && x < hx1 + 0.05f) { Sketch.Curve(r, under, 0.018f, Pal.InkFaint); under.Clear(); continue; }
                under.Add(new Vector2(x, G(x) - (0.5f + 0.07f * Mathf.Sin(x * 2.3f) + 0.04f * Mathf.Sin(x * 5.1f))));
            }
            Sketch.Curve(r, under, 0.018f, Pal.InkFaint);

            // surface marks: little strokes in the snow, stipple on the sand
            var rng = new System.Random(Mathf.FloorToInt(a * 7f) + 99);
            for (float x = a; x < b; x += 0.35f + (float)rng.NextDouble() * 0.5f)
            {
                if (x > hx0 - 0.2f && x < hx1 + 0.2f) continue;
                float g = G(x);
                if (x > snowX + 0.5f)
                {
                    float len = 0.12f + (float)rng.NextDouble() * 0.15f, dy = 0.08f + (float)rng.NextDouble() * 0.2f;
                    float sl = track.SlopeAt(x);
                    r.Line(x, g - dy, x + len, g - dy + sl * len, 0.012f, Pal.A(Pal.IceDeep, 0.45f));
                }
                else if (x < snowX - 1f && x > 0.5f && rng.NextDouble() < 0.5)
                {
                    r.Arc(x, g - 0.18f, 0.08f, Mathf.PI * 0.2f, Mathf.PI * 0.8f, 0.012f, Pal.A(Pal.SandDark, 0.6f));
                }
            }

            // cracks in the ice around the hole
            if (b > iceA && a < iceB)
            {
                var crng = new System.Random(5);
                for (int i = 0; i < 6; i++)
                {
                    bool left = i % 2 == 0;
                    float x0 = left ? hx0 - 0.1f : hx1 + 0.1f;
                    float dir = left ? -1f : 1f;
                    var p = new Vector2(x0, holeY - 0.05f - (float)crng.NextDouble() * 0.15f);
                    for (int j = 0; j < 3; j++)
                    {
                        var q = p + new Vector2(dir * (0.2f + (float)crng.NextDouble() * 0.3f), ((float)crng.NextDouble() - 0.5f) * 0.12f);
                        q.y = Mathf.Min(q.y, holeY - 0.03f);
                        r.Line(p.x, p.y, q.x, q.y, 0.012f, Pal.A(Pal.Hex("35545C"), 0.6f));
                        p = q;
                    }
                }
            }

            // the pencil edge along the surface, drawn twice
            Sketch.Curve(r, top, 0.042f, Pal.Ink);
            var shifted = new List<Vector2>(top.Count);
            foreach (var p in top) shifted.Add(p + new Vector2(0.01f, -0.028f + Wobble(p.x * 3f) * 0.5f));
            Sketch.Curve(r, shifted, 0.014f, Pal.InkSoft);

            return r.ToSprite(0f, 0f);
        }

        // ------------------------------------------------------------------ sea and sky

        public static void BuildSea(Transform parent, Track track, out Transform waves)
        {
            Place(parent, "Sea", Paint.Sea(-16f, 1.2f, Layout.SeaSurface, track.GroundAt), Z.Sea, Vector3.zero);
            waves = Place(parent, "Waves", Paint.Waves(), Z.Sea + 1, new Vector3(-7.5f, Layout.SeaSurface - 0.45f, 0f)).transform;
        }

        /// <summary>Sun, clouds and two mountain strips, each moving at its own fraction of the camera's speed.</summary>
        public static void BuildSky(Transform parent, CameraFollow2D follow, float camSize)
        {
            float half = camSize * 16f / 9f;
            float camX0 = Layout.CamMinX + half, camX1 = Layout.CamMaxX - half;
            float camY0 = 1.65f;

            Parallax Layer(string name, Sprite s, int order, float fx, float fy, float atX, float atY)
            {
                // atX/atY: where the layer's origin sits when the camera is at its left-most, lowest point
                var sr = Place(parent, name, s, order, Vector3.zero);
                var p = new Parallax
                {
                    t = sr.transform,
                    factor = new Vector2(fx, fy),
                    offset = new Vector2(atX - camX0 * fx, atY - camY0 * fy),
                };
                follow.layers.Add(p);
                return p;
            }

            Layer("Sun", Paint.Sun(), Z.Sky, 0.96f, 0.96f, camX0 - 5.6f, camY0 + 3.1f);
            var clouds = new[] { (-7.5f, 3.9f, 0), (-1.5f, 4.4f, 1), (4.5f, 3.6f, 2), (10f, 4.6f, 3), (16f, 3.8f, 0), (22f, 4.3f, 1) };
            foreach (var (dx, dy, v) in clouds)
                Layer("Cloud", Paint.Cloud(v), Z.Clouds, 0.92f, 0.9f, camX0 + dx, camY0 + dy);

            // far strip: pale, mostly dunes on the left, snowy peaks towards the right
            float fxFar = 0.88f, fxNear = 0.7f;
            float farW = (1f - fxFar) * (camX1 - camX0) + half * 2f + 6f;
            float nearW = (1f - fxNear) * (camX1 - camX0) + half * 2f + 6f;
            const float skirt = 3f;
            Layer("Far Range", Paint.Range("FarRange", farW, 6f, skirt, farW * 0.25f, farW * 0.6f, false, 11), Z.Far, fxFar, 0.85f, camX0 - half - 3f, -0.4f - skirt);
            Layer("Near Range", Paint.Range("NearRange", nearW, 4.6f, skirt, nearW * 0.3f, nearW * 0.55f, true, 23), Z.Near, fxNear, 0.75f, camX0 - half - 3f, -0.6f - skirt);
        }

        public static void BuildPaperGrain(Transform cam)
        {
            var sr = Place(cam, "Paper Grain", Paint.PaperGrain(), 500, Vector3.zero);
            sr.drawMode = SpriteDrawMode.Tiled;
            sr.size = new Vector2(36f, 20f);
            sr.transform.localPosition = new Vector3(-18f, -10f, 10f);
        }

        // ------------------------------------------------------------------ props

        public static void BuildProps(Transform parent, Track track)
        {
            var root = new GameObject("Props").transform;
            root.SetParent(parent, false);
            Vector3 On(float x, float sink = 0f) => new Vector3(x, track.GroundAt(x) - sink, 0f);

            Place(root, "Sand House", Paint.SandHouse(0), Z.Prop, On(Layout.HouseX));
            Place(root, "Letter Table", Paint.LetterTable(), Z.Prop + 1, On(Layout.TableX));
            Place(root, "Perch", Paint.Perch(), Z.Prop, On(Layout.PerchX));
            Place(root, "Friend House", Paint.SandHouse(1), Z.Prop, On(Layout.FriendHouseX));
            Place(root, "Log", Paint.Log(), Z.Prop + 1, On(18.2f, 0.05f));
            Place(root, "Signpost", Paint.Signpost(), Z.Prop, On(Layout.SignX));

            float[] shells = { 1.4f, 8.2f, 11.6f, 14.6f, 19.6f, 21.2f };
            for (int i = 0; i < shells.Length; i++)
                Place(root, "Shell", Paint.Shell(i % 3), Z.Shell, On(shells[i], 0.02f), i % 2 == 1);

            float[] rocks = { 26.3f, 31.6f, 36.9f, 41.2f, 50.6f, 54.8f, 58.3f, 74.6f, 83.1f, 91.4f, 99.6f, 104.3f, 115f };
            for (int i = 0; i < rocks.Length; i++)
                Place(root, "Rock", Paint.Rock(i % 5, true), Z.Prop + 2, On(rocks[i]), i % 2 == 0);

            float[] pines = { 27.8f, 33.3f, 38.3f, 52.4f, 56.5f, 75.9f, 79.4f, 87.6f, 95.9f, 101.4f, 105.7f, 116.5f };
            for (int i = 0; i < pines.Length; i++)
                Place(root, "Pine", Paint.Pine(i % 4), Z.Pine, On(pines[i], 0.1f), i % 2 == 1);

            Place(root, "Igloo", Paint.Igloo(), Z.Prop, On(Layout.IglooX));
            Place(root, "Ice Post", Paint.IcePost(), Z.Prop + 1, On(Layout.IcePostX));
        }
    }
}
