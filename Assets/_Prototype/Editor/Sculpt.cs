using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Prototype.EditorTools
{
    /// <summary>
    /// Procedural visuals for MountainBuilder (visual only; colliders stay on the simple grid columns):
    /// a rugged pyramid mesh with uneven cliff faces and broken edges, leafy vines built like the original GrownVine
    /// model (green backing sheet + wavy stems + diamond leaves), tiny grass tufts, and tileable ground / cliff textures.
    /// </summary>
    public static class Sculpt
    {
        public const string GenFolder = "Assets/_Prototype/Art/Generated";

        // ------------------------------------------------------------------ mesh kit

        public class Kit
        {
            public readonly List<Vector3> v = new List<Vector3>();
            public readonly List<Vector2> uv = new List<Vector2>();
            public readonly List<Vector3> nrm = new List<Vector3>(); // only used when manualNormals
            readonly List<int>[] subs;
            public bool manualNormals;

            public Kit(int submeshes)
            {
                subs = new List<int>[submeshes];
                for (int i = 0; i < submeshes; i++) subs[i] = new List<int>();
            }

            public int V(Vector3 p, Vector2 t)
            {
                v.Add(p);
                uv.Add(t);
                if (manualNormals) nrm.Add(Vector3.up);
                return v.Count - 1;
            }

            public int V(Vector3 p) => V(p, new Vector2(p.x * 0.25f, p.z * 0.25f));

            /// <summary>Adds a triangle whose front face points along <paramref name="outward"/>.</summary>
            public void Tri(int s, int a, int b, int c, Vector3 outward)
            {
                Vector3 n = Vector3.Cross(v[b] - v[a], v[c] - v[a]);
                if (Vector3.Dot(n, outward) < 0f) { int t = b; b = c; c = t; }
                subs[s].Add(a); subs[s].Add(b); subs[s].Add(c);
            }

            /// <summary>a-b-c-d around the quad.</summary>
            public void Quad(int s, int a, int b, int c, int d, Vector3 outward)
            {
                Tri(s, a, b, c, outward);
                Tri(s, a, c, d, outward);
            }

            public Mesh ToMesh(string name)
            {
                var m = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
                m.SetVertices(v);
                m.SetUVs(0, uv);
                m.subMeshCount = subs.Length;
                for (int i = 0; i < subs.Length; i++) m.SetTriangles(subs[i], i);
                if (manualNormals) m.SetNormals(nrm); else m.RecalculateNormals();
                m.RecalculateBounds();
                m.RecalculateTangents();
                return m;
            }
        }

        static float R(System.Random r, float a, float b) => a + (float)r.NextDouble() * (b - a);

        // ------------------------------------------------------------------ rugged pyramid

        public delegate float HeightFn(int i, int j); // walkable top height of a cell, or float.NegativeInfinity

        /// <summary>
        /// Builds the pyramid's visual mesh: submesh 0 = ground (cell tops), submesh 1 = cliffs.
        /// Cell tops stay flat where the player walks; cliff faces bulge outward by a noisy amount and their top edges
        /// crumble, so the tiers read as rock rather than a layer cake. <paramref name="calm"/> rectangles (x/z) keep
        /// cliffs nearly flat where props must sit against them (vine, valve, stump, log, bridge, rock pile).
        /// </summary>
        public static Mesh Pyramid(int nx, int nz, float cell, float baseY, HeightFn height, List<Rect> calm)
        {
            var k = new Kit(2);
            const int S = 4;                 // subdivisions per cell edge (0.5 m)
            float step = cell / S;

            float H(int i, int j) => (i < 0 || j < 0 || i >= nx || j >= nz) ? float.NegativeInfinity : height(i, j);

            bool IsCalm(float x, float z)
            {
                foreach (var r in calm) if (r.Contains(new Vector2(x, z))) return true;
                return false;
            }

            // outward horizontal direction at a point on the grid lines, at height y
            Vector3 Out(float x, float y, float z)
            {
                var cand = new List<(int, int)>();
                int[] xs = Cands(x, cell), zs = Cands(z, cell);
                foreach (int i in xs) foreach (int j in zs) cand.Add((i, j));
                Vector3 d = Vector3.zero;
                var p = new Vector3(x, 0, z);
                foreach (var (i, j) in cand)
                {
                    var c = new Vector3((i + 0.5f) * cell, 0, (j + 0.5f) * cell);
                    if (H(i, j) > y) d -= (c - p); else d += (c - p);
                }
                d.y = 0;
                return d.sqrMagnitude > 1e-6f ? d.normalized : Vector3.zero;
            }

            float Mag(float x, float y, float z)
            {
                if (IsCalm(x, z)) return 0.03f;
                // long bulges (about 3 m) so the tier outlines wander, plus ledges that change every half metre of height
                float a = Noise(x * 0.33f + y * 0.15f, z * 0.33f - y * 0.27f);
                float b = Noise(x * 1.3f + 11f + y * 1.6f, z * 1.3f - y * 1.1f);
                return 0.08f + 0.5f * a * a + 0.24f * b;
            }

            float Drop(float x, float y, float z)
            {
                if (IsCalm(x, z)) return 0.02f;
                float a = Noise(x * 1.1f + 5f, z * 1.1f - 3f + y);
                float d = 0.06f + 0.2f * a;
                if (a > 0.6f) d += 0.42f * (a - 0.6f) / 0.4f; // a chipped notch in the rim
                return d;
            }

            Vector3 EdgeVertex(float x, float yTop, float z)
            {
                Vector3 o = Out(x, yTop - 0.01f, z);
                if (o == Vector3.zero) return new Vector3(x, yTop, z);
                Vector3 p = new Vector3(x, yTop - Drop(x, yTop, z), z) + o * Mag(x, yTop, z);
                return p;
            }

            bool IsEdge(float x, float yTop, float z)
            {
                foreach (int i in Cands(x, cell))
                foreach (int j in Cands(z, cell))
                    if (H(i, j) < yTop - 0.01f) return true;
                return false;
            }

            for (int i = 0; i < nx; i++)
            for (int j = 0; j < nz; j++)
            {
                float top = H(i, j);
                if (float.IsNegativeInfinity(top)) continue;
                float x0 = i * cell, z0 = j * cell;

                // ---- top: flat inside, crumbled where it meets a drop
                var idx = new int[S + 1, S + 1];
                for (int a = 0; a <= S; a++)
                for (int b = 0; b <= S; b++)
                {
                    float x = x0 + a * step, z = z0 + b * step;
                    bool onBoundary = a == 0 || b == 0 || a == S || b == S;
                    Vector3 p = onBoundary && IsEdge(x, top, z) ? EdgeVertex(x, top, z) : new Vector3(x, top, z);
                    // the ring just inside a crumbled edge sags a little
                    if (!onBoundary && !IsCalm(x, z) && NearEdge(a, b, S, i, j, top, H))
                        p.y -= 0.03f + 0.05f * Noise(x * 2.1f, z * 2.1f);
                    idx[a, b] = k.V(p, new Vector2(x * 0.25f, z * 0.25f));
                }
                for (int a = 0; a < S; a++)
                for (int b = 0; b < S; b++)
                    k.Quad(0, idx[a, b], idx[a + 1, b], idx[a + 1, b + 1], idx[a, b + 1], Vector3.up);

                // ---- cliffs on the four sides where the neighbour is lower
                foreach (var (di, dj) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    float nb = H(i + di, j + dj);
                    if (nb >= top - 0.01f) continue;
                    float y0 = float.IsNegativeInfinity(nb) ? baseY : nb;
                    Vector3 nrm = new Vector3(di, 0, dj);
                    // the edge line of this side, as S+1 points along it
                    Vector3 e0, e1;
                    if (di == 1) { e0 = new Vector3(x0 + cell, 0, z0); e1 = new Vector3(x0 + cell, 0, z0 + cell); }
                    else if (di == -1) { e0 = new Vector3(x0, 0, z0); e1 = new Vector3(x0, 0, z0 + cell); }
                    else if (dj == 1) { e0 = new Vector3(x0, 0, z0 + cell); e1 = new Vector3(x0 + cell, 0, z0 + cell); }
                    else { e0 = new Vector3(x0, 0, z0); e1 = new Vector3(x0 + cell, 0, z0); }

                    int rows = Mathf.Max(1, Mathf.RoundToInt((top - y0) / 0.5f));
                    var w = new int[S + 1, rows + 1];
                    for (int a = 0; a <= S; a++)
                    {
                        Vector3 e = Vector3.Lerp(e0, e1, a / (float)S);
                        for (int r = 0; r <= rows; r++)
                        {
                            float y = Mathf.Lerp(y0, top, r / (float)rows);
                            Vector3 p;
                            if (r == rows) p = EdgeVertex(e.x, top, e.z);
                            else
                            {
                                Vector3 o = Out(e.x, y + 0.01f, e.z);
                                if (o == Vector3.zero) o = nrm;
                                p = new Vector3(e.x, y, e.z) + o * Mag(e.x, y, e.z);
                                if (r == 0 && y0 > baseY) p.y -= 0.06f; // tuck the foot into the ground below
                            }
                            float u = (di != 0 ? e.z : e.x) * 0.25f;
                            w[a, r] = k.V(p, new Vector2(u, y * 0.25f));
                        }
                    }
                    for (int a = 0; a < S; a++)
                    for (int r = 0; r < rows; r++)
                        k.Quad(1, w[a, r], w[a + 1, r], w[a + 1, r + 1], w[a, r + 1], nrm);
                }
            }
            return k.ToMesh("PyramidMesh");
        }

        static bool NearEdge(int a, int b, int S, int i, int j, float top, System.Func<int, int, float> H)
        {
            if (a == 1 && H(i - 1, j) < top - 0.01f) return true;
            if (a == S - 1 && H(i + 1, j) < top - 0.01f) return true;
            if (b == 1 && H(i, j - 1) < top - 0.01f) return true;
            if (b == S - 1 && H(i, j + 1) < top - 0.01f) return true;
            return false;
        }

        /// <summary>Cells whose closed footprint contains coordinate c along one axis.</summary>
        static int[] Cands(float c, float cell)
        {
            float f = c / cell;
            int r = Mathf.RoundToInt(f);
            if (Mathf.Abs(f - r) < 1e-3f) return new[] { r - 1, r };
            return new[] { Mathf.FloorToInt(f) };
        }

        static float Noise(float x, float z) => Mathf.PerlinNoise(x + 37.13f, z + 91.71f);

        // ------------------------------------------------------------------ vines

        /// <summary>A rectangle the vine covers: strands run along <see cref="along"/>, it is <see cref="width"/> wide
        /// across, and its leaves face <see cref="normal"/>.</summary>
        public struct Panel
        {
            public Vector3 origin, along, across, normal;
            public float length, width;

            public Panel(Vector3 origin, Vector3 along, float length, Vector3 across, float width, Vector3 normal)
            {
                this.origin = origin; this.along = along.normalized; this.length = length;
                this.across = across.normalized; this.width = width; this.normal = normal.normalized;
            }
        }

        /// <summary>
        /// Vine mesh in the style of the original GrownVine model. Submeshes: 0 backing sheet, 1 stems, 2 light leaves,
        /// 3 dark leaves. A dry vine has no sheet, thinner stems and only a few leaves.
        /// </summary>
        public static Mesh Vine(string name, IEnumerable<Panel> panels, int seed, bool dry)
        {
            var k = new Kit(4);
            var r = new System.Random(seed);
            foreach (var p in panels)
            {
                Vector3 v = p.along, u = p.across, n = p.normal;
                float L = p.length, W = p.width;

                // no backing sheet: only stems and leaves, so the rock / ground shows between them

                int strands = Mathf.Max(2, Mathf.RoundToInt(W / (dry ? 0.5f : 0.34f)));
                for (int s = 0; s < strands; s++)
                {
                    float x0 = -W * 0.5f + W * (s + 0.5f) / strands + R(r, -0.06f, 0.06f);
                    float ph = R(r, 0f, 6f);
                    var pts = new List<Vector3>();
                    for (float d = 0f; d <= L + 1e-3f; d += 0.28f)
                        pts.Add(p.origin + v * d + u * (x0 + 0.13f * Mathf.Sin(ph + d * 3.1f))
                                + n * (0.11f + 0.035f * Mathf.Sin(ph * 2f + d * 5f)));
                    Tube(k, 1, pts, dry ? 0.032f : 0.05f, 5);
                    for (int q = 1; q < pts.Count; q++)
                    {
                        foreach (int side in new[] { -1, 1 })
                        {
                            if (r.NextDouble() < (dry ? 0.82 : 0.1)) continue;
                            Vector3 dir = u * (side * R(r, 0.5f, 0.9f)) + v * R(r, -0.1f, 0.6f) + n * R(r, 0.1f, 0.35f);
                            Vector3 b = pts[q] + v * R(r, -0.08f, 0.08f) + n * 0.04f;
                            Leaf(k, r.NextDouble() < 0.6 ? 2 : 3, b, dir, n + v * 0.25f,
                                R(r, 0.3f, 0.4f), R(r, 0.2f, 0.26f), 0.03f);
                        }
                    }
                }

                if (!dry)
                {
                    int extra = Mathf.RoundToInt(L * W * 5f);
                    for (int e = 0; e < extra; e++)
                    {
                        Vector3 b = p.origin + v * R(r, 0f, L) + u * R(r, -W * 0.45f, W * 0.45f) + n * R(r, 0.06f, 0.16f);
                        float a = R(r, 0f, Mathf.PI * 2f);
                        Vector3 dir = u * Mathf.Cos(a) + v * Mathf.Sin(a) + n * 0.15f;
                        Leaf(k, r.NextDouble() < 0.5 ? 2 : 3, b, dir, n, R(r, 0.28f, 0.38f), 0.22f, 0.03f);
                    }
                }
            }
            return k.ToMesh(name);
        }

        /// <summary>A thin strip between two edge polylines, thickened along n.</summary>
        static void Strip(Kit k, int s, List<Vector3> left, List<Vector3> right, Vector3 n, float thick)
        {
            Vector3 h = n * (thick * 0.5f);
            int[] lt = new int[left.Count], rt = new int[left.Count], lb = new int[left.Count], rb = new int[left.Count];
            for (int i = 0; i < left.Count; i++)
            {
                lt[i] = k.V(left[i] + h); rt[i] = k.V(right[i] + h);
                lb[i] = k.V(left[i] - h); rb[i] = k.V(right[i] - h);
            }
            for (int i = 0; i < left.Count - 1; i++)
            {
                k.Quad(s, lt[i], rt[i], rt[i + 1], lt[i + 1], n);
                k.Quad(s, lb[i], rb[i], rb[i + 1], lb[i + 1], -n);
            }
        }

        static void Tube(Kit k, int s, List<Vector3> pts, float radius, int sides)
        {
            int N = pts.Count;
            if (N < 2) return;
            var rings = new int[N, sides];
            Vector3 prev = Vector3.zero;
            for (int i = 0; i < N; i++)
            {
                Vector3 t = (pts[Mathf.Min(i + 1, N - 1)] - pts[Mathf.Max(i - 1, 0)]).normalized;
                Vector3 refv = i == 0 ? (Mathf.Abs(t.y) < 0.9f ? Vector3.up : Vector3.right) : prev;
                Vector3 nr = (refv - t * Vector3.Dot(refv, t)).normalized;
                Vector3 b = Vector3.Cross(t, nr);
                prev = nr;
                for (int q = 0; q < sides; q++)
                {
                    float a = 2f * Mathf.PI * q / sides;
                    rings[i, q] = k.V(pts[i] + (Mathf.Cos(a) * nr + Mathf.Sin(a) * b) * radius);
                }
            }
            for (int i = 0; i < N - 1; i++)
            {
                Vector3 axis = (pts[i] + pts[i + 1]) * 0.5f;
                for (int q = 0; q < sides; q++)
                {
                    int q1 = (q + 1) % sides;
                    int a = rings[i, q], b = rings[i, q1], c = rings[i + 1, q1], d = rings[i + 1, q];
                    Vector3 mid = (k.v[a] + k.v[b] + k.v[c] + k.v[d]) * 0.25f;
                    k.Quad(s, a, b, c, d, mid - axis);
                }
            }
        }

        /// <summary>Thick diamond leaf from base along d; nrm is the side it faces.</summary>
        static void Leaf(Kit k, int s, Vector3 b, Vector3 d, Vector3 nrm, float L, float W, float T)
        {
            d.Normalize();
            Vector3 n = nrm - d * Vector3.Dot(nrm, d);
            if (n.sqrMagnitude < 1e-6f) n = Vector3.Cross(d, Vector3.right);
            n.Normalize();
            Vector3 side = Vector3.Cross(d, n).normalized;
            Vector3 mid = b + d * (L * 0.42f);
            int ib = k.V(b), it = k.V(b + d * L), il = k.V(mid + side * W * 0.5f), ir = k.V(mid - side * W * 0.5f);
            int iu = k.V(mid + n * T), idn = k.V(mid - n * T);
            Vector3 c = mid;
            void F(int x, int y, int z) => k.Tri(s, x, y, z, (k.v[x] + k.v[y] + k.v[z]) / 3f - c);
            F(ib, il, iu); F(il, it, iu); F(it, ir, iu); F(ir, ib, iu);
            F(ib, idn, il); F(il, idn, it); F(it, idn, ir); F(ir, idn, ib);
        }

        // ------------------------------------------------------------------ grass

        /// <summary>Tiny grass tufts (a few thin blades each) at the given ground points. Submesh 0 dark, 1 light.</summary>
        public static Mesh Grass(string name, List<Vector3> points, int seed, float hMin, float hMax)
        {
            var k = new Kit(2) { manualNormals = true };
            var r = new System.Random(seed);
            foreach (var p in points)
            {
                // tufts differ: some sparse and short, some dense and tall, each leaning its own way
                int blades = r.Next(3, 11);
                float tuftScale = R(r, 0.55f, 1.35f);
                float tuftLean = R(r, 0f, Mathf.PI * 2f);
                float spread = R(r, 0.04f, 0.16f);
                for (int bl = 0; bl < blades; bl++)
                {
                    float a = tuftLean + R(r, -1.4f, 1.4f) + (r.NextDouble() < 0.3 ? Mathf.PI : 0f);
                    Vector3 dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                    Vector3 c = p + new Vector3(R(r, -spread, spread), 0.005f, R(r, -spread, spread));
                    float h = R(r, hMin, hMax) * tuftScale * R(r, 0.55f, 1.15f);
                    float w = R(r, 0.022f, 0.055f) * Mathf.Lerp(0.8f, 1.3f, tuftScale - 0.55f);
                    float lean = R(r, 0.15f, 0.75f);
                    Vector3 side = new Vector3(-dir.z, 0, dir.x) * w;
                    Vector3 mid = c + Vector3.up * (h * 0.55f) + dir * (h * lean * 0.3f);
                    Vector3 tip = c + Vector3.up * h + dir * (h * lean);
                    int sm = r.NextDouble() < 0.35 ? 1 : 0;
                    Vector3 face = Vector3.Cross(side, Vector3.up);
                    int i0 = k.V(c - side), i1 = k.V(c + side);
                    int i2 = k.V(mid - side * 0.65f), i3 = k.V(mid + side * 0.65f), i4 = k.V(tip);
                    k.Quad(sm, i0, i1, i3, i2, face);
                    k.Tri(sm, i2, i3, i4, face);
                }
            }
            return k.ToMesh(name);
        }

        // ------------------------------------------------------------------ tree trunks

        /// <summary>
        /// A bark-covered trunk along a polyline (world points), with ridged bark, an optional root flare at the start and
        /// jagged broken ends. Submesh 0 bark, 1 pale inner wood (end faces). Vertices are relative to <paramref name="pivot"/>,
        /// so the object can be placed (and fall / rotate) around that point.
        /// </summary>
        public static Mesh Trunk(string name, Vector3[] axis, float[] radii, Vector3 pivot, int seed,
            bool rootFlare, bool brokenStart, bool brokenEnd, List<(float t, Vector3 dir, float len, float r)> stubs = null)
        {
            var k = new Kit(2);
            var rnd = new System.Random(seed);
            const int sides = 14;
            // resample the axis every ~0.16 m
            var pts = new List<Vector3>();
            var rad = new List<float>();
            float total = 0f;
            for (int i = 1; i < axis.Length; i++) total += Vector3.Distance(axis[i - 1], axis[i]);
            int rings = Mathf.Max(4, Mathf.CeilToInt(total / 0.16f));
            for (int q = 0; q <= rings; q++)
            {
                float t = q / (float)rings;
                pts.Add(AlongPolyline(axis, t));
                rad.Add(SampleRadii(radii, t));
            }
            float ph = R(rnd, 0f, 6f);
            var ring = new int[rings + 1, sides];
            Vector3 prevN = Vector3.zero;
            for (int q = 0; q <= rings; q++)
            {
                float t = q / (float)rings;
                Vector3 tan = (pts[Mathf.Min(q + 1, rings)] - pts[Mathf.Max(q - 1, 0)]).normalized;
                Vector3 refv = q == 0 ? (Mathf.Abs(tan.y) < 0.9f ? Vector3.up : Vector3.right) : prevN;
                Vector3 nr = (refv - tan * Vector3.Dot(refv, tan)).normalized;
                Vector3 bn = Vector3.Cross(tan, nr);
                prevN = nr;
                for (int a = 0; a < sides; a++)
                {
                    float ang = 2f * Mathf.PI * a / sides;
                    // bark ridges that twist slowly, plus a little noise
                    float r = rad[q] * (1f + 0.07f * Mathf.Sin(ang * 6f + t * 4f + ph) + 0.05f * (Noise(a * 1.7f + ph, q * 0.9f) - 0.5f));
                    if (rootFlare && t < 0.3f)
                    {
                        float f = 1f - t / 0.3f;
                        float lobes = Mathf.Max(0f, Mathf.Cos(ang * 5f + ph));
                        r *= 1f + 0.55f * f * f + 0.6f * f * f * lobes;
                    }
                    Vector3 p = pts[q] + (Mathf.Cos(ang) * nr + Mathf.Sin(ang) * bn) * r;
                    // jagged break: splinters stick out along the axis
                    if (q == rings && brokenEnd) p += tan * (rad[q] * R(rnd, -0.1f, 0.9f));
                    if (q == 0 && brokenStart) p -= tan * (rad[q] * R(rnd, -0.1f, 0.9f));
                    ring[q, a] = k.V(p - pivot, new Vector2(a / (float)sides, t * total));
                }
            }
            for (int q = 0; q < rings; q++)
            {
                Vector3 c = (pts[q] + pts[q + 1]) * 0.5f - pivot;
                for (int a = 0; a < sides; a++)
                {
                    int a1 = (a + 1) % sides;
                    int i0 = ring[q, a], i1 = ring[q, a1], i2 = ring[q + 1, a1], i3 = ring[q + 1, a];
                    Vector3 mid = (k.v[i0] + k.v[i1] + k.v[i2] + k.v[i3]) * 0.25f;
                    k.Quad(0, i0, i1, i2, i3, mid - c);
                }
            }
            // end faces: pale wood (a broken end sits a little inside its splinters)
            for (int e = 0; e < 2; e++)
            {
                int q = e == 0 ? 0 : rings;
                bool broken = e == 0 ? brokenStart : brokenEnd;
                Vector3 tan = (pts[e == 0 ? 1 : rings] - pts[e == 0 ? 0 : rings - 1]).normalized;
                Vector3 outward = e == 0 ? -tan : tan;
                Vector3 center = pts[q] + outward * (broken ? rad[q] * 0.15f : 0f);
                int ic = k.V(center - pivot);
                for (int a = 0; a < sides; a++)
                {
                    int a1 = (a + 1) % sides;
                    k.Tri(1, ic, ring[q, a], ring[q, a1], outward);
                }
            }
            // branch stubs: short tapered cones
            if (stubs != null)
                foreach (var st in stubs)
                {
                    Vector3 b = AlongPolyline(axis, st.t);
                    var tube = new List<Vector3> { b, b + st.dir.normalized * st.len * 0.6f, b + st.dir.normalized * st.len };
                    int ringsS = tube.Count;
                    var idx = new int[ringsS, 6];
                    for (int q = 0; q < ringsS; q++)
                    {
                        Vector3 tan = st.dir.normalized;
                        Vector3 nr = Vector3.Cross(tan, Mathf.Abs(tan.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
                        Vector3 bn = Vector3.Cross(tan, nr);
                        float r = st.r * (q == 0 ? 1f : q == 1 ? 0.7f : 0.35f);
                        for (int a = 0; a < 6; a++)
                        {
                            float ang = 2f * Mathf.PI * a / 6;
                            idx[q, a] = k.V(tube[q] + (Mathf.Cos(ang) * nr + Mathf.Sin(ang) * bn) * r - pivot);
                        }
                    }
                    for (int q = 0; q < ringsS - 1; q++)
                    {
                        Vector3 c = (tube[q] + tube[q + 1]) * 0.5f - pivot;
                        for (int a = 0; a < 6; a++)
                        {
                            int a1 = (a + 1) % 6;
                            int i0 = idx[q, a], i1 = idx[q, a1], i2 = idx[q + 1, a1], i3 = idx[q + 1, a];
                            k.Quad(0, i0, i1, i2, i3, (k.v[i0] + k.v[i2]) * 0.5f - c);
                        }
                    }
                    int tip = k.V(tube[ringsS - 1] + st.dir.normalized * 0.02f - pivot);
                    for (int a = 0; a < 6; a++) k.Tri(1, tip, idx[ringsS - 1, a], idx[ringsS - 1, (a + 1) % 6], st.dir);
                }
            return k.ToMesh(name);
        }

        public static Vector3 AlongPolyline(Vector3[] pts, float t)
        {
            float total = 0f;
            for (int i = 1; i < pts.Length; i++) total += Vector3.Distance(pts[i - 1], pts[i]);
            float d = Mathf.Clamp01(t) * total;
            for (int i = 1; i < pts.Length; i++)
            {
                float seg = Vector3.Distance(pts[i - 1], pts[i]);
                if (d <= seg || i == pts.Length - 1) return Vector3.Lerp(pts[i - 1], pts[i], seg > 1e-5f ? Mathf.Clamp01(d / seg) : 0f);
                d -= seg;
            }
            return pts[pts.Length - 1];
        }

        static float SampleRadii(float[] r, float t)
        {
            if (r.Length == 1) return r[0];
            float f = Mathf.Clamp01(t) * (r.Length - 1);
            int i = Mathf.Min(Mathf.FloorToInt(f), r.Length - 2);
            return Mathf.Lerp(r[i], r[i + 1], f - i);
        }

        // ------------------------------------------------------------------ water drop

        /// <summary>A teardrop (round bottom, pointed top), centred on the round part; height 1.5 x the bottom's diameter
        /// ratio: bottom at y -0.5, tip at y +1.0 for a unit size.</summary>
        public static Mesh Drop(string name)
        {
            var k = new Kit(1);
            const float Rb = 0.5f, tipY = 1.0f; // sphere of radius 0.5 at the origin, tip 1.0 above its centre
            // profile from the bottom pole up the sphere to the tangent point, then straight to the tip
            float d = tipY;                                   // centre to tip
            float beta = Mathf.Acos(Rb / d);                  // tangent angle from the up axis
            var prof = new List<Vector2>();
            int arc = 12;
            for (int i = 0; i <= arc; i++)
            {
                float a = Mathf.Lerp(Mathf.PI, beta, i / (float)arc); // angle from +Y
                prof.Add(new Vector2(Mathf.Sin(a) * Rb, Mathf.Cos(a) * Rb));
            }
            Vector2 tp = prof[prof.Count - 1];
            for (int i = 1; i <= 6; i++) prof.Add(Vector2.Lerp(tp, new Vector2(0f, tipY), i / 6f));
            const int sides = 20;
            var idx = new int[prof.Count, sides];
            for (int i = 0; i < prof.Count; i++)
            for (int a = 0; a < sides; a++)
            {
                float ang = 2f * Mathf.PI * a / sides;
                idx[i, a] = k.V(new Vector3(Mathf.Cos(ang) * prof[i].x, prof[i].y, Mathf.Sin(ang) * prof[i].x));
            }
            for (int i = 0; i < prof.Count - 1; i++)
            for (int a = 0; a < sides; a++)
            {
                int a1 = (a + 1) % sides;
                int i0 = idx[i, a], i1 = idx[i, a1], i2 = idx[i + 1, a1], i3 = idx[i + 1, a];
                Vector3 mid = (k.v[i0] + k.v[i1] + k.v[i2] + k.v[i3]) * 0.25f;
                Vector3 axisPt = new Vector3(0f, Mathf.Clamp(mid.y, -0.2f, 0.3f), 0f);
                k.Tri(0, i0, i1, i2, mid - axisPt);
                k.Tri(0, i0, i2, i3, mid - axisPt);
            }
            return k.ToMesh(name);
        }

        // ------------------------------------------------------------------ textures

        public enum Tex { GroundDry, GroundLush, CliffDry, CliffLush }

        /// <summary>A tileable 512 x 512 texture; one tile covers 4 m (uv = world / 4).</summary>
        public static Texture2D MakeTexture(Tex kind)
        {
            const int S = 512;
            var t = new Texture2D(S, S, TextureFormat.RGBA32, true) { name = "T_" + kind, wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, anisoLevel = 4 };
            var px = new Color[S * S];
            for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float u = x / (float)S, v = y / (float)S;
                float f1 = Fbm(u, v, 1), f2 = Fbm(u, v, 2), f3 = Fbm(u, v, 3);
                float speck = Hash(x, y, 9);
                Color c;
                switch (kind)
                {
                    case Tex.GroundDry:
                        c = Color.Lerp(H("#BDA25E"), H("#D9C683"), f1);
                        c = Color.Lerp(c, H("#A88F50"), Smooth(0.55f, 0.7f, f2) * 0.7f);
                        c = Color.Lerp(c, H("#E6D9A4"), Smooth(0.62f, 0.75f, f3) * 0.4f);
                        if (speck > 0.985f) c = Color.Lerp(c, H("#8E7845"), 0.5f);
                        break;
                    case Tex.GroundLush:
                        c = Color.Lerp(H("#6DAD4A"), H("#93CB61"), f1);
                        c = Color.Lerp(c, H("#4F8D3B"), Smooth(0.55f, 0.7f, f2) * 0.75f);
                        c = Color.Lerp(c, H("#B3DD78"), Smooth(0.63f, 0.76f, f3) * 0.45f);
                        if (speck > 0.988f) c = Color.Lerp(c, H("#E9F2A0"), 0.6f);
                        break;
                    default:
                    {
                        c = Color.Lerp(H("#9C8C79"), H("#C0B29E"), f1);
                        float strata = 0.5f + 0.5f * Mathf.Sin((v * 16f + f2 * 2.5f) * Mathf.PI * 2f);
                        c = Color.Lerp(c, H("#8A7B69"), strata * 0.18f);
                        if (Mathf.Abs(f3 - 0.5f) < 0.012f) c = Color.Lerp(c, H("#6E6152"), 0.7f);
                        if (speck > 0.99f) c = Color.Lerp(c, H("#D9CEBD"), 0.5f);
                        if (kind == Tex.CliffLush)
                        {
                            // moss hangs from the top of each 2 m tier (v * 2 wraps once per tier) plus loose patches
                            float below = 1f - Mathf.Repeat(v * 2f, 1f);
                            float band = Smooth(0.42f + 0.25f * f2, 0.18f + 0.25f * f2, below);
                            float patch = Smooth(0.6f, 0.72f, f3);
                            float moss = Mathf.Clamp01(Mathf.Max(band, patch * 0.85f));
                            c = Color.Lerp(c, Color.Lerp(H("#5A9140"), H("#80B655"), f1), moss);
                        }
                        break;
                    }
                }
                c.a = 1f;
                px[y * S + x] = c;
            }
            t.SetPixels(px);
            t.Apply(true);
            return t;
        }

        static float Smooth(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        static Color H(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out var c);
            return c;
        }

        static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 73856093) ^ (uint)(y * 19349663) ^ (uint)(seed * 83492791);
                h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
                return (h & 0xFFFFFF) / 16777215f;
            }
        }

        /// <summary>Periodic value noise (period p cells over the unit square), smoothly interpolated.</summary>
        static float PNoise(float u, float v, int p, int seed)
        {
            float x = u * p, y = v * p;
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
            int X0 = ((x0 % p) + p) % p, Y0 = ((y0 % p) + p) % p, X1 = (X0 + 1) % p, Y1 = (Y0 + 1) % p;
            float a = Hash(X0, Y0, seed), b = Hash(X1, Y0, seed), c = Hash(X0, Y1, seed), d = Hash(X1, Y1, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        static float Fbm(float u, float v, int seed)
        {
            float sum = 0f, amp = 0.5f, norm = 0f;
            int p = 4;
            for (int o = 0; o < 5; o++)
            {
                sum += amp * PNoise(u, v, p, seed * 31 + o);
                norm += amp;
                amp *= 0.5f;
                p *= 2;
            }
            return sum / norm;
        }

        // ------------------------------------------------------------------ assets

        public static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int cut = path.LastIndexOf('/');
            EnsureFolder(path.Substring(0, cut));
            AssetDatabase.CreateFolder(path.Substring(0, cut), path.Substring(cut + 1));
        }

        /// <summary>Saves (or replaces) a generated mesh / texture asset and returns the saved object.</summary>
        public static T Save<T>(T obj, string fileName) where T : Object
        {
            EnsureFolder(GenFolder);
            string path = $"{GenFolder}/{fileName}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (existing && existing is Mesh em && obj is Mesh nm)
            {
                // replace in place so references stay valid
                em.Clear();
                EditorUtility.CopySerialized(nm, em);
                EditorUtility.SetDirty(em);
                return existing;
            }
            if (existing) AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(obj, path);
            return obj;
        }
    }
}
