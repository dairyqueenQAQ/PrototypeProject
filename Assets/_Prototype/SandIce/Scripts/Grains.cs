using System.Collections.Generic;
using UnityEngine;

namespace Prototype.SandIce
{
    /// <summary>A small pool of sand grains: puffs when a chunk falls off, and the arcing stream when pouring.</summary>
    public class Grains : MonoBehaviour
    {
        class G
        {
            public Transform t;
            public SpriteRenderer sr;
            public Vector2 v;
            public float life, max, floorY, size;
            public bool alive, useGround;
        }

        readonly List<G> pool = new List<G>();
        Track track;
        float streamCarry;

        public void Init(Track t, int count = 220)
        {
            track = t;
            var sprite = Paint.Grain();
            for (int i = 0; i < count; i++)
            {
                var go = new GameObject("Grain");
                go.transform.SetParent(transform, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = sprite;
                sr.sortingOrder = Z.Grain;
                go.SetActive(false);
                pool.Add(new G { t = go.transform, sr = sr });
            }
        }

        G Take()
        {
            foreach (var g in pool)
                if (!g.alive) return g;
            return null;
        }

        void Emit(Vector2 pos, Vector2 vel, float life, float floorY, bool useGround, float size)
        {
            var g = Take();
            if (g == null) return;
            g.alive = true;
            g.t.gameObject.SetActive(true);
            g.t.position = pos;
            g.v = vel;
            g.life = 0f;
            g.max = life;
            g.floorY = floorY;
            g.useGround = useGround;
            g.size = size;
            g.t.localScale = Vector3.one * size;
            g.sr.color = Color.white;
        }

        /// <summary>A little burst of grains at the feet (a chunk of sand fell off).</summary>
        public void Puff(Vector2 pos, int n, float size = 1f)
        {
            for (int i = 0; i < n; i++)
            {
                var v = new Vector2(Random.Range(-1.4f, 1.4f), Random.Range(0.6f, 2.2f));
                Emit(pos + new Vector2(Random.Range(-0.15f, 0.15f), Random.Range(0f, 0.2f)), v, 1.2f, 0f, true, size * Random.Range(0.6f, 1.1f));
            }
        }

        /// <summary>Call every frame while pouring: grains arc from the body to the target.</summary>
        public void Stream(Vector2 from, Vector2 to, float dt, float perSecond = 70f)
        {
            streamCarry += perSecond * dt;
            while (streamCarry >= 1f)
            {
                streamCarry -= 1f;
                float T = Random.Range(0.38f, 0.5f);
                var target = to + new Vector2(Random.Range(-0.18f, 0.18f), 0f);
                var start = from + Random.insideUnitCircle * 0.05f;
                // ballistic: target = start + v T + ½ g T²
                var v = (target - start) / T - 0.5f * Physics2D.gravity * T;
                Emit(start, v, T + 0.05f, target.y, false, Random.Range(0.7f, 1.1f));
            }
        }

        void Update()
        {
            float dt = Time.deltaTime;
            var g2 = Physics2D.gravity;
            foreach (var g in pool)
            {
                if (!g.alive) continue;
                g.life += dt;
                g.v += g2 * dt;
                var p = (Vector2)g.t.position + g.v * dt;
                float floor = g.useGround ? track.GroundAt(p.x) + 0.01f : g.floorY;
                if (g.v.y < 0f && p.y <= floor) p.y = floor;
                g.t.position = p;
                float fade = Mathf.Clamp01((g.max - g.life) / 0.25f);
                g.sr.color = new Color(1f, 1f, 1f, fade);
                if (g.life >= g.max || (g.v.y < 0f && p.y <= floor && !g.useGround))
                {
                    g.alive = false;
                    g.t.gameObject.SetActive(false);
                }
            }
        }
    }
}
