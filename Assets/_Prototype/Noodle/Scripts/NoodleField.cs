using System.Collections.Generic;
using UnityEngine;
using T = Prototype.Noodle.NoodleTuning;

namespace Prototype.Noodle
{
    /// <summary>
    /// Builds the field of upright "noodles" on a grid. First a climbing route is laid down (a spiral that winds up and
    /// inwards), then the finale: three pairs of broad sticks that rise and lean together into footholds, and the
    /// summit in the middle. Everything else is filler packed around it with height caps so nothing blocks a jump and no
    /// thick block offers a shortcut.
    /// Everything bobs. Along the route some platforms are gathered from several noodles as you approach, some real ones
    /// drop a little before you reach them, and some tempting neighbours (decoys) go under altogether.
    /// </summary>
    public class NoodleField : MonoBehaviour
    {
        public int seed = 583;
        public int routeSteps = 34;

        public readonly List<NoodlePillar> pillars = new List<NoodlePillar>();
        public readonly List<NoodlePillar> route = new List<NoodlePillar>();
        public readonly List<NoodlePillar> wedges = new List<NoodlePillar>();
        public NoodlePillar summit;
        public Vector3 wedgeDirIn;               // horizontal direction from the last route platform to the summit
        public readonly List<Vector3> finalePoints = new List<Vector3>(); // where the leaning pairs meet (world)

        // grid
        int n;
        int[,] owner;                            // -1 free, -2 void, else pillar slot
        System.Random rng;

        struct Plat
        {
            public int i0, j0, w, d;
            public float h;
            public Vector2 c;
            public PillarKind kind;
            public bool merge;                   // gathered from several noodles
            public float dip;                    // how far it drops before you get there
            public float LowH => h - dip;
        }

        struct DecoyPlat { public Plat plat; public int step; }
        readonly List<DecoyPlat> decoys = new List<DecoyPlat>();

        /// <summary>Anything filler must keep clear of: a platform (box), a jump corridor (segment) or a leaning stick's path.</summary>
        struct Keep
        {
            public int type;                     // 0 box, 1 segment, 2 lean sweep
            public Vector2 a, b;                 // box: centre/half-size ; segment and sweep: endpoints
            public float h, h2;                  // box/segment heights ; sweep: stick length
        }

        readonly List<Plat> plats = new List<Plat>();
        readonly List<Keep> keeps = new List<Keep>();
        readonly List<Vector3> routePoints = new List<Vector3>(); // x,z centre + height, for "nearest route height"

        float Rand(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        int RandI(int a, int bInclusive) => rng.Next(a, bInclusive + 1);

        Vector2 CellCenter(int i, int j) => new Vector2((i - n * 0.5f + 0.5f) * T.Cell, (j - n * 0.5f + 0.5f) * T.Cell);
        Vector2 RectCenter(int i0, int j0, int w, int d) => new Vector2((i0 + w * 0.5f - n * 0.5f) * T.Cell, (j0 + d * 0.5f - n * 0.5f) * T.Cell);

        bool InDisk(int i, int j) => CellCenter(i, j).magnitude <= T.FieldRadius;

        bool Free(int i0, int j0, int w, int d, int margin = 0)
        {
            for (int i = i0 - margin; i < i0 + w + margin; i++)
                for (int j = j0 - margin; j < j0 + d + margin; j++)
                {
                    if (i < 0 || j < 0 || i >= n || j >= n) return false;
                    bool inside = i >= i0 && i < i0 + w && j >= j0 && j < j0 + d;
                    if (inside && !InDisk(i, j)) return false;
                    if (owner[i, j] != -1) return false;
                }
            return true;
        }

        void Claim(int i0, int j0, int w, int d, int id)
        {
            for (int i = i0; i < i0 + w; i++)
                for (int j = j0; j < j0 + d; j++)
                    if (i >= 0 && j >= 0 && i < n && j < n) owner[i, j] = id;
        }

        void SnapRect(Vector2 c, int w, int d, out int i0, out int j0)
        {
            i0 = Mathf.RoundToInt(c.x / T.Cell + n * 0.5f - w * 0.5f);
            j0 = Mathf.RoundToInt(c.y / T.Cell + n * 0.5f - d * 0.5f);
        }

        static float BoxGap(Vector2 ca, Vector2 ha, Vector2 cb, Vector2 hb)
        {
            float gx = Mathf.Max(0f, Mathf.Abs(ca.x - cb.x) - (ha.x + hb.x));
            float gz = Mathf.Max(0f, Mathf.Abs(ca.y - cb.y) - (ha.y + hb.y));
            return Mathf.Sqrt(gx * gx + gz * gz);
        }

        static bool BoxOverlap(Vector2 ca, Vector2 ha, Vector2 cb, Vector2 hb)
            => Mathf.Abs(ca.x - cb.x) < ha.x + hb.x && Mathf.Abs(ca.y - cb.y) < ha.y + hb.y;

        static float SegDist(Vector2 p, Vector2 a, Vector2 b, out float t)
        {
            Vector2 ab = b - a;
            float len2 = Mathf.Max(1e-6f, ab.sqrMagnitude);
            t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2);
            return (a + ab * t - p).magnitude;
        }

        Vector2 Half(Plat p) => new Vector2(p.w, p.d) * (T.Cell * 0.5f);

        // ======================================================================= build

        public void Build(Material[] tints)
        {
            rng = new System.Random(seed);
            n = Mathf.CeilToInt(T.FieldRadius * 2f / T.Cell) + 2;
            if (n % 2 == 1) n++;
            owner = new int[n, n];
            for (int i = 0; i < n; i++) for (int j = 0; j < n; j++) owner[i, j] = -1;

            BuildSummitSlot();
            BuildRoute();
            PlanMovers();
            AddRouteKeeps();
            BuildFinale(tints);
            BuildFiller(tints);
            SpawnRouteAndSummit(tints);
            EnforceSummitTallest();
            AssignLeans();
            AssignBobbing();
        }

        // ----------------------------------------------------------------- summit slot

        Plat summitPlat;
        float summitHeight;
        float Ceiling => summitHeight - 0.6f;      // every other noodle stays at least this far below the summit
        public float SummitHeight => summitHeight;

        void BuildSummitSlot()
        {
            int s = 5;
            int i0 = n / 2 - 3, j0 = n / 2 - 3;
            summitPlat = new Plat { i0 = i0, j0 = j0, w = s, d = s, c = RectCenter(i0, j0, s, s), kind = PillarKind.Summit };
            Claim(i0, j0, s, s, -3);
        }

        // ----------------------------------------------------------------- route

        void BuildRoute()
        {
            float phi = 0.4f;
            float r = 6.3f;
            var start = new Plat { w = 5, d = 5, h = 3.2f, kind = PillarKind.Route };
            Vector2 sc = new Vector2(Mathf.Cos(phi), Mathf.Sin(phi)) * r;
            SnapRect(sc, 5, 5, out start.i0, out start.j0);
            start.c = RectCenter(start.i0, start.j0, 5, 5);
            Claim(start.i0, start.j0, 5, 5, -3);
            plats.Add(start);

            for (int step = 1; step <= routeSteps; step++)
            {
                Plat prev = plats[plats.Count - 1];
                float p = step / (float)routeSteps;
                bool last2 = step >= routeSteps - 1;

                float rise;
                if (step % 5 == 3) rise = Rand(0.5f, 0.72f);             // wants the double jump
                else if (rng.NextDouble() < 0.12) rise = Rand(-0.35f, -0.12f); // a little drop for rhythm
                else rise = Rand(0.12f, 0.35f);                          // an easy single jump

                int w = RandI(4, 6), d = RandI(4, 6);
                if (step % 8 == 0) { w = 6; d = 6; }                     // a roomier rest spot now and then

                float rTarget = last2 ? 3.9f : Mathf.Clamp(Mathf.Lerp(6.3f, 3.9f, p) + Rand(-0.2f, 0.2f), 3.8f, 6.5f);
                float wantGap = Rand(0.12f, Mathf.Max(0.18f, T.SafeGap(rise) * 0.85f));

                Plat best = default;
                bool found = false;
                float prevR = prev.c.magnitude;
                float prevPhi = Mathf.Atan2(prev.c.y, prev.c.x);
                float centreDist = wantGap + (prev.w + prev.d + w + d) * T.Cell * 0.25f;

                for (int attempt = 0; attempt < 24 && !found; attempt++)
                {
                    float rr = rTarget + (attempt % 6 - 2.5f) * 0.12f * (attempt / 6);
                    float cosD = (prevR * prevR + rr * rr - centreDist * centreDist) / (2f * prevR * rr);
                    float dphi = Mathf.Acos(Mathf.Clamp(cosD, -1f, 1f));
                    if (dphi < 0.05f) dphi = 0.05f;
                    Vector2 c = new Vector2(Mathf.Cos(prevPhi + dphi), Mathf.Sin(prevPhi + dphi)) * rr;

                    var cand = new Plat { w = w, d = d, h = prev.h + rise, kind = PillarKind.Route };
                    SnapRect(c, w, d, out cand.i0, out cand.j0);
                    cand.c = RectCenter(cand.i0, cand.j0, w, d);

                    if (!Free(cand.i0, cand.j0, w, d, 1)) { centreDist += 0.1f; continue; }

                    float gap = BoxGap(prev.c, Half(prev), cand.c, Half(cand));
                    bool overlap = BoxOverlap(prev.c, Half(prev), cand.c, Half(cand));
                    float maxGap = T.SafeGap(rise);
                    if (overlap || gap < 0.08f) { centreDist += 0.12f; continue; }
                    if (gap > maxGap) { centreDist -= (gap - maxGap) + 0.05f; continue; }

                    // the new column must not stand inside an older (lower) jump corridor
                    bool blocks = false;
                    for (int k = 0; k + 1 < plats.Count - 1 && !blocks; k++)
                    {
                        float dist = SegDist(cand.c, plats[k].c, plats[k + 1].c, out _);
                        if (dist < 0.55f + Half(cand).magnitude) blocks = true;
                    }
                    if (blocks) { centreDist += 0.15f; continue; }

                    best = cand;
                    found = true;
                }

                if (!found)
                {
                    // fall back to an easy step straight along the tangent
                    rise = 0.25f;
                    for (float extra = 0f; extra < 1.5f && !found; extra += 0.1f)
                    {
                        float dphi = (0.9f + extra) / Mathf.Max(1f, prevR);
                        Vector2 c = new Vector2(Mathf.Cos(prevPhi + dphi), Mathf.Sin(prevPhi + dphi)) * prevR;
                        var cand = new Plat { w = 3, d = 3, h = prev.h + rise, kind = PillarKind.Route };
                        SnapRect(c, 3, 3, out cand.i0, out cand.j0);
                        cand.c = RectCenter(cand.i0, cand.j0, 3, 3);
                        if (!Free(cand.i0, cand.j0, 3, 3)) continue;
                        if (BoxOverlap(prev.c, Half(prev), cand.c, Half(cand))) continue;
                        if (BoxGap(prev.c, Half(prev), cand.c, Half(cand)) > T.SafeGap(rise)) continue;
                        best = cand;
                        found = true;
                    }
                }

                if (!found)
                {
                    Debug.LogWarning("[Noodle] Route stopped early at step " + step);
                    break;
                }

                Claim(best.i0, best.j0, best.w, best.d, -3);
                plats.Add(best);
            }
        }

        // ----------------------------------------------------------------- platforms that move as you approach

        const float MaxDippedRise = 0.85f;       // the jump out of a dipped platform must stay comfortable

        void PlanMovers()
        {
            int lastK = plats.Count - 1;
            for (int k = 4; k < lastK; k += 4)          // 4, 8, 12 ... gather out of several noodles
            {
                var p = plats[k];
                p.merge = true;
                plats[k] = p;
            }

            for (int k = 6; k < lastK; k += 4)          // 6, 10, 14 ... (or a neighbour) drop a little
            {
                foreach (int c in new[] { k, k + 1, k - 1 })
                {
                    if (c >= lastK || plats[c].merge) continue;
                    float dip = Mathf.Min(0.6f, MaxDippedRise - (plats[c + 1].h - plats[c].h));
                    if (dip < 0.35f) continue;
                    var p = plats[c];
                    p.dip = dip;
                    plats[c] = p;
                    break;
                }
            }

            for (int k = 5; k < lastK; k += 3) TryPlaceDecoy(k);
        }

        /// <summary>A foothold beside platform k that looks just as good from the one before it, until it goes under.</summary>
        void TryPlaceDecoy(int k)
        {
            Plat prev = plats[k - 1], real = plats[k];
            float phi = Mathf.Atan2(real.c.y, real.c.x), r = real.c.magnitude;
            int flip = rng.Next(2) * 2 - 1;
            for (int attempt = 0; attempt < 60; attempt++)
            {
                float side = (attempt % 2 == 0 ? flip : -flip) * (0.85f + 0.12f * (attempt / 6));
                float dphi = ((attempt / 2) % 3 - 1) * 0.12f;
                int size = attempt < 40 ? 4 : 3;
                Vector2 c = new Vector2(Mathf.Cos(phi + dphi), Mathf.Sin(phi + dphi)) * (r + side);
                var cand = new Plat { w = size, d = size, h = real.h + Rand(-0.08f, 0.06f), kind = PillarKind.Decoy };
                SnapRect(c, size, size, out cand.i0, out cand.j0);
                cand.c = RectCenter(cand.i0, cand.j0, size, size);

                if (!Free(cand.i0, cand.j0, size, size, 1)) continue;
                float gap = BoxGap(prev.c, Half(prev), cand.c, Half(cand));
                if (gap < 0.08f || gap > T.SafeGap(cand.h - prev.h) + 0.1f) continue;

                bool blocks = false;
                float rad = Half(cand).magnitude;
                for (int s = 0; s + 1 < plats.Count && !blocks; s++)
                    blocks = SegDist(cand.c, plats[s].c, plats[s + 1].c, out _) < rad + (s == k - 1 || s == k ? 0.2f : 0.4f);
                if (blocks) continue;

                Claim(cand.i0, cand.j0, size, size, -3);
                decoys.Add(new DecoyPlat { plat = cand, step = k });
                return;
            }
        }

        void AddRouteKeeps()
        {
            for (int k = 0; k < plats.Count; k++)
            {
                var p = plats[k];
                keeps.Add(new Keep { type = 0, a = p.c, b = Half(p), h = p.LowH });
                routePoints.Add(new Vector3(p.c.x, p.LowH, p.c.y));
                if (k > 0)
                {
                    var q = plats[k - 1];
                    keeps.Add(new Keep { type = 1, a = q.c, b = p.c, h = Mathf.Min(p.LowH, q.LowH), h2 = Mathf.Max(p.h, q.h) });
                }
            }
            foreach (var d in decoys) keeps.Add(new Keep { type = 0, a = d.plat.c, b = Half(d.plat), h = d.plat.h });
        }

        // ----------------------------------------------------------------- finale: leaning pairs + summit

        struct WedgeSpec { public Vector2 point; public float y; }
        readonly List<WedgeSpec> wedgeSpecs = new List<WedgeSpec>();

        void BuildFinale(Material[] tints)
        {
            Plat last = plats[plats.Count - 1];
            Vector2 toSummit = summitPlat.c - last.c;
            Vector2 dirIn = toSummit.normalized;
            wedgeDirIn = new Vector3(dirIn.x, 0f, dirIn.y);
            Vector2 lateral = new Vector2(-dirIn.y, dirIn.x);

            const float rise = 0.55f;
            float lastHalfAlong = Mathf.Abs(Vector2.Dot(Half(last), new Vector2(Mathf.Abs(dirIn.x), Mathf.Abs(dirIn.y))));
            float summitHalfAlong = Mathf.Abs(Vector2.Dot(Half(summitPlat), new Vector2(Mathf.Abs(dirIn.x), Mathf.Abs(dirIn.y))));
            float span = toSummit.magnitude - lastHalfAlong - summitHalfAlong;
            // three footholds fill the way to the summit, with only slits between them
            float wedgeDepth = Mathf.Clamp((span - 4f * T.WedgeGap) / 3f, 0.5f, 1f);
            float gap = Mathf.Max(0.05f, (span - 3f * wedgeDepth) / 4f);

            float along = lastHalfAlong + gap + wedgeDepth * 0.5f;
            for (int k = 0; k < 3; k++)
            {
                Vector2 pnt = last.c + dirIn * along;
                wedgeSpecs.Add(new WedgeSpec { point = pnt, y = last.h + rise * (k + 1) });
                finalePoints.Add(new Vector3(pnt.x, last.h + rise * (k + 1), pnt.y));
                along += wedgeDepth + gap;
            }

            summitHeight = last.h + rise * 3f + 0.65f;
            summitPlat.h = summitHeight;

            // keep the line of the finale clear
            Vector2 prevC = last.c; float prevH = last.h;
            foreach (var w in wedgeSpecs)
            {
                keeps.Add(new Keep { type = 0, a = w.point, b = new Vector2(0.75f, 0.75f), h = w.y });
                keeps.Add(new Keep { type = 1, a = prevC, b = w.point, h = Mathf.Min(prevH, w.y), h2 = Mathf.Max(prevH, w.y) });
                routePoints.Add(new Vector3(w.point.x, w.y, w.point.y));
                prevC = w.point; prevH = w.y;
            }
            keeps.Add(new Keep { type = 1, a = prevC, b = summitPlat.c, h = prevH, h2 = summitHeight });
            keeps.Add(new Keep { type = 0, a = summitPlat.c, b = Half(summitPlat), h = summitHeight });
            routePoints.Add(new Vector3(summitPlat.c.x, summitHeight, summitPlat.c.y));

            // the leaning pairs: two broad sticks either side of each point that tip in until their tops meet
            const float side = T.WedgeSide;
            const float width = T.WedgeWidth;
            int idx = 0;
            foreach (var w in wedgeSpecs)
            {
                for (int s = -1; s <= 1; s += 2)
                {
                    Vector2 basePos = w.point + lateral * (side * s);
                    Vector2 bc = basePos;       // off the grid, so the tops meet squarely
                    // claim the cells under it, and a halo so filler doesn't hug the stick as it moves
                    for (int i = 0; i < n; i++)
                        for (int j = 0; j < n; j++)
                        {
                            Vector2 o = CellCenter(i, j) - bc;
                            if (Mathf.Abs(Vector2.Dot(o, lateral)) < width * 0.5f + 0.25f && Mathf.Abs(Vector2.Dot(o, dirIn)) < wedgeDepth * 0.5f + 0.25f && owner[i, j] == -1)
                                owner[i, j] = -3;
                        }

                    Vector2 toPoint = w.point - bc;
                    float D = toPoint.magnitude;
                    Vector2 dir = toPoint / Mathf.Max(1e-4f, D);

                    // solve stick length L and lean angle th so the inner top edge reaches the point at height y:
                    //   L sin th + (w/2) cos th = D + overlap   and   L cos th - (w/2) sin th = y
                    float overlap = 0.015f;
                    float L = w.y, th = 0f;
                    for (int it = 0; it < 8; it++)
                    {
                        th = Mathf.Asin(Mathf.Clamp((D + overlap - width * 0.5f * Mathf.Cos(th)) / L, -1f, 1f));
                        L = (w.y + width * 0.5f * Mathf.Sin(th)) / Mathf.Cos(th);
                    }

                    var pillar = MakePillar("Wedge_" + idx++, bc, width, wedgeDepth, L, PillarKind.Wedge, tints, false);
                    pillar.cellsW = Mathf.RoundToInt(width / T.Cell); pillar.cellsD = Mathf.RoundToInt(wedgeDepth / T.Cell);
                    pillar.sunkUntilLean = T.WedgeSunk;
                    var dir3 = new Vector3(dir.x, 0f, dir.y);
                    Quaternion yaw = Quaternion.LookRotation(Vector3.Cross(dir3, Vector3.up), Vector3.up); // local x along dir
                    pillar.uprightRot = yaw;
                    pillar.transform.rotation = yaw;
                    Vector3 axis = Vector3.Cross(Vector3.up, dir3);
                    pillar.leanRot = Quaternion.AngleAxis(th * Mathf.Rad2Deg, axis) * yaw;
                    pillar.leanDelay = Rand(0.05f, 0.25f);
                    pillar.landableAfterLean = true;
                    wedges.Add(pillar);

                    keeps.Add(new Keep { type = 2, a = bc, b = w.point, h = L });
                }
            }
        }

        // ----------------------------------------------------------------- filler

        static readonly Vector2Int[] Sizes =
        {
            new Vector2Int(1,1), new Vector2Int(1,1), new Vector2Int(1,1), new Vector2Int(1,2), new Vector2Int(2,1),
            new Vector2Int(2,2), new Vector2Int(2,2), new Vector2Int(1,3), new Vector2Int(2,3), new Vector2Int(3,2),
            new Vector2Int(3,3), new Vector2Int(3,3), new Vector2Int(3,4), new Vector2Int(4,3), new Vector2Int(4,4),
            new Vector2Int(2,4), new Vector2Int(4,2), new Vector2Int(5,4), new Vector2Int(6,6), new Vector2Int(4,6),
        };

        void BuildFiller(Material[] tints)
        {
            var cells = new List<Vector2Int>();
            for (int i = 0; i < n; i++)
                for (int j = 0; j < n; j++)
                    if (owner[i, j] == -1 && InDisk(i, j)) cells.Add(new Vector2Int(i, j));
            for (int k = cells.Count - 1; k > 0; k--)
            {
                int m = rng.Next(k + 1);
                var tmp = cells[k]; cells[k] = cells[m]; cells[m] = tmp;
            }

            float noiseOff = Rand(0f, 100f);
            int count = 0;

            foreach (var cell in cells)
            {
                if (owner[cell.x, cell.y] != -1) continue;

                Vector2 cc = CellCenter(cell.x, cell.y);
                float r = cc.magnitude;
                bool spire = r < 1.8f;

                Vector2Int size = Sizes[rng.Next(Sizes.Length)];
                if (spire) size = new Vector2Int(Mathf.Min(size.x, 2), Mathf.Min(size.y, 2));
                if (r > T.WallRadius && rng.NextDouble() < 0.5) size = new Vector2Int(Mathf.Min(size.x, 2), Mathf.Min(size.y, 2));

                int w = size.x, d = size.y;
                bool ok = false;
                while (!ok)
                {
                    if (Free(cell.x, cell.y, w, d)) { ok = true; break; }
                    if (w == 1 && d == 1) break;
                    if (w >= d) w--; else d--;
                }
                if (!ok) { owner[cell.x, cell.y] = -2; continue; }

                Vector2 c = RectCenter(cell.x, cell.y, w, d);
                Vector2 half = new Vector2(w, d) * (T.Cell * 0.5f);
                r = c.magnitude;
                bool landable = Mathf.Min(w, d) >= T.LandableCells;
                PillarKind kind = r > T.WallRadius ? PillarKind.Wall : (r < 1.8f ? PillarKind.Spire : PillarKind.Filler);

                float nearestH = NearestRouteHeight(c, out float nearestDist);

                float h;
                float pn = Mathf.PerlinNoise(c.x * 0.33f + noiseOff, c.y * 0.33f - noiseOff);
                float pn2 = Mathf.PerlinNoise(c.x * 1.7f - noiseOff, c.y * 1.7f + noiseOff);
                switch (kind)
                {
                    case PillarKind.Wall:
                        {
                            // a tall rim, but always under the summit
                            float top = Ceiling - 0.2f;
                            float bottom = Mathf.Min(top, Mathf.Max(nearestH + 2.5f, top * 0.6f));
                            h = Mathf.Lerp(bottom, top, Mathf.Clamp01(pn * 0.75f + pn2 * 0.35f));
                            break;
                        }
                    case PillarKind.Spire:
                        h = summitHeight - 0.9f - r * 2.4f + (pn2 - 0.6f) * 2f;
                        break;
                    default:
                        h = 0.8f + pn * 8f + (r / T.FieldRadius) * 4f + (pn2 - 0.5f) * 2f;
                        if (!landable && rng.NextDouble() < 0.45) h += Rand(2f, 9f);  // stray tall sticks
                        if (landable) h = Mathf.Min(h, nearestH - 1.3f);
                        break;
                }
                h = Mathf.Min(h, Ceiling - Rand(0f, 0.8f));   // nothing outgrows the summit

                h = Mathf.Min(h, Cap(c, half, landable));
                if (h < 0.3f)
                {
                    // nothing fits here; leave a low stub so the floor never shows
                    h = Mathf.Min(0.25f, Mathf.Max(0.12f, h));
                    if (Cap(c, half, landable) < 0.12f) { Claim(cell.x, cell.y, w, d, -2); continue; }
                }

                Claim(cell.x, cell.y, w, d, count);
                var pillar = MakePillar("N" + count, c, w * T.Cell, d * T.Cell, h, kind, tints, landable);
                pillar.cellsW = w; pillar.cellsD = d;
                count++;
            }
        }

        float NearestRouteHeight(Vector2 c, out float dist)
        {
            dist = float.MaxValue;
            float h = 0f;
            foreach (var p in routePoints)
            {
                float dd = (new Vector2(p.x, p.z) - c).magnitude;
                if (dd < dist) { dist = dd; h = p.y; }
            }
            return h;
        }

        /// <summary>Highest a filler block at this spot may stand without blocking a jump or offering a shortcut.</summary>
        float Cap(Vector2 c, Vector2 half, bool landable)
        {
            float cap = 99f;
            float rad = half.magnitude;
            foreach (var k in keeps)
            {
                switch (k.type)
                {
                    case 0:
                        {
                            float g = BoxGap(c, half, k.a, k.b);
                            if (g < 0.5f) cap = Mathf.Min(cap, k.h - 0.8f);
                            else if (g < 1.6f) cap = Mathf.Min(cap, landable ? k.h - 1.3f : k.h + 2.6f);
                            break;
                        }
                    case 1:
                        {
                            float dist = SegDist(c, k.a, k.b, out _) - rad;
                            if (dist < 0.45f) cap = Mathf.Min(cap, k.h - 0.8f);
                            break;
                        }
                    case 2:
                        {
                            float dist = SegDist(c, k.a, k.b, out float t) - rad;
                            if (dist < 0.75f) cap = Mathf.Min(cap, Mathf.Max(0f, t * k.h - 1.4f));
                            break;
                        }
                }
            }
            return cap;
        }

        // ----------------------------------------------------------------- route + summit pillars

        void SpawnRouteAndSummit(Material[] tints)
        {
            for (int k = 0; k < plats.Count; k++)
            {
                var p = plats[k];
                var pillar = MakePillar("Route_" + k, p.c, p.w * T.Cell, p.d * T.Cell, p.h, PillarKind.Route, tints, true);
                pillar.cellsW = p.w; pillar.cellsD = p.d;
                pillar.routeIndex = k;
                route.Add(pillar);
                if (p.merge) SplitIntoPieces(pillar, p, tints);
                if (p.dip > 0f)
                    movers.Add(new Mover { pillar = pillar, depth = p.dip, trigger = k - (k % 4 < 2 ? T.SinkAhead : 1), duration = T.SinkTime });
            }
            foreach (var d in decoys)
            {
                var p = d.plat;
                var pillar = MakePillar("Decoy_" + d.step, p.c, p.w * T.Cell, p.d * T.Cell, p.h, PillarKind.Decoy, tints, true);
                pillar.cellsW = p.w; pillar.cellsD = p.d;
                movers.Add(new Mover { pillar = pillar, depth = T.DecoySink, trigger = d.step - (d.step % 2 == 0 ? T.SinkAhead : 1), duration = T.SinkTime });
            }
            summit = MakePillar("Summit", summitPlat.c, summitPlat.w * T.Cell, summitPlat.d * T.Cell, summitHeight, PillarKind.Summit, tints, true);
            summit.cellsW = summitPlat.w; summit.cellsD = summitPlat.d;
            summit.routeIndex = plats.Count;
        }

        /// <summary>Cuts a route platform into thin noodles that start out splayed and low; the pillar itself stays as an invisible anchor.</summary>
        void SplitIntoPieces(NoodlePillar whole, Plat p, Material[] tints)
        {
            whole.GetComponent<MeshRenderer>().enabled = false;
            Destroy(whole.GetComponent<BoxCollider>());
            var m = new Merge { anchor = whole, trigger = whole.routeIndex - T.GatherAhead };

            int[] Cuts(int cells) => cells == 4 ? new[] { 2, 2 } : cells == 5 ? new[] { 2, 1, 2 } : cells == 6 ? new[] { 2, 2, 2 } : new[] { 1, 2 };
            int x = p.i0;
            foreach (int cw in Cuts(p.w))
            {
                int z = p.j0;
                foreach (int cd in Cuts(p.d))
                {
                    Vector2 c = RectCenter(x, z, cw, cd);
                    var piece = MakePillar(whole.name + "_piece", c, cw * T.Cell, cd * T.Cell, p.h, PillarKind.Route, tints, false);
                    piece.cellsW = cw; piece.cellsD = cd;
                    piece.anchor = whole;
                    piece.routeIndex = whole.routeIndex;
                    piece.gather = 0f;
                    piece.gatherDelay = Rand(0f, 0.4f);
                    piece.gatherDrop = Rand(0.5f, 1.7f);
                    Vector2 off = c - p.c;
                    if (off.magnitude > 0.02f)
                    {
                        Vector3 dir = new Vector3(off.x, 0f, off.y).normalized;
                        float spread = Rand(0.14f, 0.28f);
                        piece.splayRot = Quaternion.AngleAxis(Mathf.Asin(Mathf.Clamp01(spread / p.h)) * Mathf.Rad2Deg, Vector3.Cross(Vector3.up, dir));
                    }
                    m.pieces.Add(piece);
                    z += cd;
                }
                x += cw;
            }
            merges.Add(m);
        }

        /// <summary>Safety net: the summit is the highest noodle in the whole pot.</summary>
        void EnforceSummitTallest()
        {
            foreach (var p in pillars)
            {
                if (p == summit || p.kind == PillarKind.Wedge || p.height <= Ceiling) continue;
                p.height = Ceiling;
                var s = p.transform.localScale;
                p.transform.localScale = new Vector3(s.x, Ceiling, s.z);
            }
        }

        NoodlePillar MakePillar(string name, Vector2 c, float w, float d, float h, PillarKind kind, Material[] tints, bool landable)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(c.x, 0f, c.y);
            go.transform.localScale = new Vector3(w, h, d);
            go.AddComponent<MeshFilter>().sharedMesh = NoodleArt.BaseCube;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = tints[rng.Next(tints.Length)];
            var col = go.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.5f, 0f);
            col.size = Vector3.one;

            var p = go.AddComponent<NoodlePillar>();
            p.kind = kind;
            p.height = h;
            p.landable = landable;
            p.Init(col);
            p.uprightRot = go.transform.rotation;
            p.leanRot = go.transform.rotation;
            pillars.Add(p);
            return p;
        }

        // ----------------------------------------------------------------- leaning

        void AssignLeans()
        {
            float off = Rand(0f, 50f);
            foreach (var p in pillars)
            {
                if (p.kind == PillarKind.Wedge || p.kind == PillarKind.Summit) continue;

                Vector3 pos = p.transform.position;
                Vector2 c = new Vector2(pos.x, pos.z);
                Vector3 outward = c.sqrMagnitude > 1e-4f ? new Vector3(c.x, 0f, c.y).normalized : Vector3.forward;
                NearestRouteHeight(c, out float dist);
                float angle;
                Vector3 dir = outward;

                if (p.routeIndex == plats.Count - 1)
                {
                    angle = 0f;                                 // stays put, so the first gap of the finale doesn't open up
                }
                else if (p.kind == PillarKind.Route || dist < 2.5f)
                {
                    angle = 0.5f;                               // the path drifts together, so gaps stay the same
                }
                else if (p.kind == PillarKind.Wall)
                {
                    angle = 3f + Mathf.PerlinNoise(c.x * 0.4f + off, c.y * 0.4f) * 3f;
                }
                else if (p.kind == PillarKind.Spire)
                {
                    angle = 1f;
                }
                else
                {
                    float pn = Mathf.PerlinNoise(c.x * 0.3f + off, c.y * 0.3f - off);
                    angle = 1.5f + pn * 3f;
                    float swing = (Mathf.PerlinNoise(c.x * 0.25f - off, c.y * 0.25f + off) - 0.5f) * 120f;
                    dir = Quaternion.AngleAxis(swing, Vector3.up) * outward;
                }

                Vector3 axis = Vector3.Cross(Vector3.up, dir);
                p.leanRot = Quaternion.AngleAxis(angle, axis) * p.uprightRot;
                p.leanDelay = Rand(0f, 0.35f);
            }
            foreach (var p in pillars)
                if (p.anchor != null) { p.leanRot = p.anchor.leanRot; p.leanDelay = p.anchor.leanDelay; }
        }

        // ----------------------------------------------------------------- bobbing

        void AssignBobbing()
        {
            float off = Rand(0f, 50f);
            int wedge = 0;
            foreach (var p in pillars)
            {
                Vector2 c = new Vector2(p.basePos.x, p.basePos.z);
                // neighbours roughly share a phase, so swells roll through the field
                float wave = Mathf.PerlinNoise(c.x * 0.22f + off, c.y * 0.22f - off) * Mathf.PI * 6f;
                switch (p.kind)
                {
                    case PillarKind.Route:
                    case PillarKind.Decoy:
                    case PillarKind.Summit:
                        p.bobAmp = p.anchor != null ? 0.1f : 0.07f;
                        p.bobFreq = Mathf.PI * 2f / Rand(4.5f, 6f);
                        p.bobPhase = wave + Rand(0f, 1f);
                        break;
                    case PillarKind.Wedge:
                        // the two sticks of a pair move as one, or their tops would part
                        int pair = wedge++ / 2;
                        p.bobAmp = 0.05f;
                        p.bobFreq = Mathf.PI * 2f / 5.5f;
                        p.bobPhase = pair * 1.1f;
                        break;
                    default:
                        bool wide = p.landable;
                        p.bobAmp = wide ? Rand(0.08f, 0.14f) : Rand(0.12f, 0.3f);
                        p.bobFreq = Mathf.PI * 2f / Rand(2.6f, 5.5f);
                        p.bobPhase = wave + Rand(0f, 2.2f);
                        if (!wide)
                        {
                            p.swayAmp = Rand(0.3f, 0.9f);
                            p.swayAxis = Quaternion.AngleAxis(Rand(0f, 360f), Vector3.up) * Vector3.right;
                        }
                        break;
                }
            }
        }

        // ----------------------------------------------------------------- per-frame motion

        class Mover
        {
            public NoodlePillar pillar;
            public float depth, duration;
            public int trigger = int.MaxValue;   // starts once the player has reached this route platform
            public float t = -1f;
        }

        class Merge
        {
            public NoodlePillar anchor;
            public readonly List<NoodlePillar> pieces = new List<NoodlePillar>();
            public int trigger;
            public float t = -1f;
        }

        readonly List<Mover> movers = new List<Mover>();
        readonly List<Merge> merges = new List<Merge>();
        float time, heatNow = 0.6f;
        int lastCp = -1;

        /// <summary>Something near the player just went under or gathered (world position, 0..1 size).</summary>
        public System.Action<Vector3, float> onDisturbed;

        public int MoversStarted { get; private set; }
        public int MergesDone { get; private set; }
        public int MergeCount => merges.Count;
        public int DecoyCount => decoys.Count;

        /// <param name="heat">0..1, how hot the water has got</param>
        /// <param name="lean">0..1, the lean phase</param>
        /// <param name="cp">route index the player has reached</param>
        public void Tick(float dt, float heat, float lean, int cp, Vector3 player)
        {
            time += dt;
            heatNow = Mathf.MoveTowards(heatNow, Mathf.Lerp(0.6f, 1.5f, heat), dt * 0.2f);

            if (cp > lastCp)
            {
                if (lastCp >= 0) PlungeAhead(cp);
                lastCp = cp;
            }
            TickMerges(dt, cp);
            TickMovers(dt, cp);

            const float solid = 3f;
            foreach (var p in pillars)
            {
                p.Pose(time, heatNow, lean);
                float dx = p.basePos.x - player.x, dz = p.basePos.z - player.z;
                p.SetSolid(dx * dx + dz * dz < solid * solid);
            }
            Physics.SyncTransforms();
        }

        void TickMerges(float dt, int cp)
        {
            foreach (var m in merges)
            {
                if (m.t >= 1f) continue;
                if (m.t < 0f)
                {
                    if (cp < m.trigger) continue;
                    m.t = 0f;
                    onDisturbed?.Invoke(m.anchor.TopCenter, 0.7f);
                }
                // hurry up if the player is already on the platform before it
                float speed = cp >= m.anchor.routeIndex - 1 ? 2.2f : 1f;
                m.t = Mathf.Min(1f, m.t + dt * speed / T.GatherTime);
                foreach (var p in m.pieces)
                {
                    float k = Mathf.Clamp01((m.t - p.gatherDelay) / (1f - p.gatherDelay));
                    p.gather = k * k * (3f - 2f * k);
                    if (m.t > 0.75f) p.landable = true;
                }
                if (m.t >= 1f) MergesDone++;
            }
        }

        void TickMovers(float dt, int cp)
        {
            for (int i = movers.Count - 1; i >= 0; i--)
            {
                var m = movers[i];
                if (m.t < 0f)
                {
                    if (cp < m.trigger) continue;
                    m.t = 0f;
                    MoversStarted++;
                    m.pillar.sunk = true;
                    if (m.pillar.kind != PillarKind.Filler) onDisturbed?.Invoke(m.pillar.TopCenter, Mathf.Clamp01(0.4f + m.depth * 0.15f));
                }
                m.t = Mathf.Min(1f, m.t + dt / m.duration);
                // a shiver first, then it gives way
                const float shiver = 0.22f;
                float k = Mathf.Clamp01((m.t - shiver) / (1f - shiver));
                k = k * k * (3f - 2f * k);
                float tremble = m.t < 1f ? Mathf.Sin(m.t * 70f) * 0.018f * (1f - k) : 0f;
                m.pillar.shift = -m.depth * k + tremble;
                if (m.t >= 1f) movers.RemoveAt(i);
            }
        }

        /// <summary>Set dressing: a few noodles ahead of the player go under as they get closer.</summary>
        void PlungeAhead(int cp)
        {
            if (cp < 2 || cp + 2 >= route.Count) return;
            Vector3 ahead = route[cp + 2].basePos;
            float eye = route[cp].TopCenter.y;
            int want = 2 + cp / 10;
            for (int tries = 0; tries < 200 && want > 0; tries++)
            {
                var p = pillars[rng.Next(pillars.Count)];
                if (p.kind != PillarKind.Filler || p.sunk || p.landable || p.height < eye - 0.9f) continue;
                Vector3 d = p.basePos - ahead; d.y = 0f;
                if (d.sqrMagnitude > 2.4f * 2.4f) continue;
                p.sunk = true;
                movers.Add(new Mover { pillar = p, depth = Rand(0.9f, 2.4f), trigger = cp, duration = Rand(1.6f, 3f) });
                want--;
            }
        }

        // ----------------------------------------------------------------- collapse into the pot

        public void PrepareCollapse()
        {
            foreach (var p in pillars)
            {
                Vector3 pos = p.transform.position;
                Vector2 c = new Vector2(pos.x, pos.z);
                float r = c.magnitude;
                Vector3 inward = r > 0.05f ? new Vector3(-c.x, 0f, -c.y) / r : Vector3.forward;
                Vector3 dir = Quaternion.AngleAxis(Rand(-55f, 55f), Vector3.up) * inward;
                float tipAngle = Rand(52f, 86f);
                float len = Mathf.Min(p.height, Rand(3.5f, 10f));
                // keep the tip inside the pot
                float reach = len * Mathf.Sin(tipAngle * Mathf.Deg2Rad);
                Vector2 tip = c + new Vector2(dir.x, dir.z) * reach;
                if (tip.magnitude > T.PotInnerRadius - 0.6f)
                    len *= Mathf.Clamp01((T.PotInnerRadius - 0.6f) / Mathf.Max(0.01f, tip.magnitude)) * 0.9f;

                p.SetSolid(false);
                p.startPos = pos;
                p.startRot = p.transform.rotation;
                p.startScale = p.transform.localScale;
                p.endPos = new Vector3(pos.x, Rand(-0.2f, 0.6f), pos.z);
                p.endRot = Quaternion.AngleAxis(tipAngle, Vector3.Cross(Vector3.up, dir)) * p.uprightRot;
                p.endScale = new Vector3(p.startScale.x, Mathf.Max(0.3f, len), p.startScale.z);
                p.collapseDelay = Rand(0f, 0.5f) + (1f - Mathf.Clamp01(r / T.FieldRadius)) * 0.05f;
            }
        }

        public void SetCollapse(float t)
        {
            foreach (var p in pillars) p.ApplyCollapse(t);
        }
    }
}
