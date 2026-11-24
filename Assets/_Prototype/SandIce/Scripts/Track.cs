using System.Collections.Generic;
using UnityEngine;

namespace Prototype.SandIce
{
    /// <summary>Something that stops a walker at an edge until it opens (the ice hole, the gate, the beach before the letter is sent).</summary>
    public class Blocker
    {
        public string name;
        /// <summary>World x of the obstacle's edge.</summary>
        public float x;
        /// <summary>+1 stops someone walking right into the edge, -1 someone walking left.</summary>
        public int dir;
        public System.Func<bool> closed;
    }

    /// <summary>
    /// The shared side-scrolling map: one ground polyline both characters walk on, where the beach turns to snow,
    /// and the blockers. Walkers have no physics; their feet are always at GroundAt(x).
    /// </summary>
    public class Track
    {
        public readonly Vector2[] pts;
        public readonly List<Blocker> blockers = new List<Blocker>();

        /// <summary>World x where the beach ends and the snow begins.</summary>
        public float snowStartX;

        /// <summary>Stretches of snow that no longer cost sand (the filled hole).</summary>
        public readonly List<System.Func<float, bool>> safeOnSnow = new List<System.Func<float, bool>>();

        public Track(Vector2[] points, float snowStart)
        {
            pts = points;
            snowStartX = snowStart;
        }

        public float MinX => pts[0].x;
        public float MaxX => pts[pts.Length - 1].x;

        int Segment(float x)
        {
            if (x <= pts[0].x) return 0;
            for (int i = 0; i < pts.Length - 1; i++)
                if (x <= pts[i + 1].x) return i;
            return pts.Length - 2;
        }

        public float GroundAt(float x)
        {
            int i = Segment(x);
            var a = pts[i];
            var b = pts[i + 1];
            float t = Mathf.Clamp01((x - a.x) / Mathf.Max(1e-5f, b.x - a.x));
            return Mathf.Lerp(a.y, b.y, t);
        }

        /// <summary>dy/dx of the ground under x.</summary>
        public float SlopeAt(float x)
        {
            int i = Segment(x);
            var a = pts[i];
            var b = pts[i + 1];
            return (b.y - a.y) / Mathf.Max(1e-5f, b.x - a.x);
        }

        public bool IsSnow(float x) => x >= snowStartX;

        /// <summary>True where walking costs the sand person his sand.</summary>
        public bool CostsSand(float x)
        {
            if (!IsSnow(x)) return false;
            foreach (var safe in safeOnSnow)
                if (safe(x)) return false;
            return true;
        }

        public Blocker AddBlocker(string name, float x, int dir, System.Func<bool> closed)
        {
            var b = new Blocker { name = name, x = x, dir = dir, closed = closed };
            blockers.Add(b);
            return b;
        }
    }
}
