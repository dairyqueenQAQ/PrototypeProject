using System.Collections.Generic;
using UnityEngine;

namespace Prototype.Noodle
{
    /// <summary>
    /// The bubbles that come up round the summit. A ring of them hovers within easy reach of the edge, others keep
    /// streaming past further out. Jump onto any of them to end the game.
    /// </summary>
    public class NoodleBubbles : MonoBehaviour
    {
        class Bubble
        {
            public Transform t;
            public SpriteRenderer sprite;
            public float r, angle, dist, y, speed, phase, delay, age;
            public bool hover;
        }

        const int Reachable = 12, Streaming = 60;
        const float StartBelow = 3.2f, EndAbove = 5f;

        readonly List<Bubble> bubbles = new List<Bubble>();
        Vector3 centre;
        Camera cam;
        float age;
        bool frozen;

        public bool Ready => age > 1.5f;

        public static NoodleBubbles Create(Vector3 summitTop, Camera cam)
        {
            var b = new GameObject("Bubbles").AddComponent<NoodleBubbles>();
            b.centre = summitTop;
            b.cam = cam;
            for (int i = 0; i < Reachable + Streaming; i++) b.Add(i);
            return b;
        }

        void Add(int i)
        {
            var go = new GameObject("Bubble");
            go.transform.SetParent(transform, false);
            var b = new Bubble { t = go.transform, sprite = NoodleArt.BubbleSprite(go), phase = Random.value * 6.28f };
            b.hover = i < Reachable;
            if (b.hover)
            {
                b.r = Random.Range(0.28f, 0.42f);
                b.angle = (i + Random.Range(-0.25f, 0.25f)) * Mathf.PI * 2f / Reachable;
                b.dist = Random.Range(1.05f, 1.45f);
                b.y = Random.Range(0.05f, 0.5f);
                b.delay = Random.Range(0f, 2f);
            }
            else
            {
                Scatter(b);
                b.delay = Random.Range(0f, 6f);
            }
            b.sprite.color = new Color(1f, 1f, 1f, 0f);
            bubbles.Add(b);
        }

        static void Scatter(Bubble b)
        {
            b.r = Random.Range(0.1f, 0.5f);
            b.angle = Random.value * Mathf.PI * 2f;
            b.dist = Random.Range(1.5f, 4.6f);
            b.speed = Random.Range(0.5f, 1.2f);
            b.age = 0f;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            age += dt;
            foreach (var b in bubbles)
            {
                if (b.delay > 0f) { b.delay -= dt; continue; }
                if (!frozen || !b.hover) b.age += dt;
                float y, alpha;
                if (b.hover)
                {
                    float k = Mathf.Clamp01(b.age / 2.2f);
                    k = 1f - (1f - k) * (1f - k) * (1f - k);
                    y = Mathf.Lerp(-StartBelow, b.y, k) + Mathf.Sin(b.age * 1.3f + b.phase) * 0.06f;
                    alpha = Mathf.Clamp01(b.age / 0.8f);
                }
                else
                {
                    y = -StartBelow + b.age * b.speed;
                    alpha = Mathf.Clamp01(b.age / 0.8f) * Mathf.Clamp01((EndAbove - y) / 1.5f);
                    if (y > EndAbove) Scatter(b);
                }
                float a = b.angle + Mathf.Sin(b.age * 0.35f + b.phase) * 0.12f;
                float d = b.dist + Mathf.Sin(b.age * 0.8f + b.phase * 2f) * 0.05f;
                b.t.position = centre + new Vector3(Mathf.Cos(a) * d, y, Mathf.Sin(a) * d);
                float w = Mathf.Sin(age * 3.1f + b.phase) * 0.04f;
                b.t.localScale = new Vector3(b.r * 2f * (1f + w), b.r * 2f * (1f - w), 1f);
                b.sprite.color = new Color(1f, 1f, 1f, alpha);
            }
        }

        void LateUpdate()
        {
            if (cam == null) return;
            Quaternion face = cam.transform.rotation;
            foreach (var b in bubbles) b.t.rotation = face;
        }

        /// <summary>The bubble touching a player standing at <paramref name="feet"/>, if any.</summary>
        public Transform Touching(Vector3 feet)
        {
            Vector3 p = feet + Vector3.up * 0.14f;
            foreach (var b in bubbles)
                if (b.sprite.color.a > 0.5f && b.r > 0.2f && (b.t.position - p).magnitude < b.r + 0.16f) return b.t;
            return null;
        }

        /// <summary>The hovering bubble closest to a point (used by the debug autopilot).</summary>
        public Vector3 Nearest(Vector3 p)
        {
            Vector3 best = centre;
            float dist = float.MaxValue;
            foreach (var b in bubbles)
            {
                if (!b.hover) continue;
                float d = (b.t.position - p).sqrMagnitude;
                if (d < dist) { dist = d; best = b.t.position; }
            }
            return best;
        }

        /// <summary>Hands a bubble over to the ending, which moves it from now on.</summary>
        public void Take(Transform t)
        {
            bubbles.RemoveAll(b => b.t == t);
            t.SetParent(null, true);
            frozen = true;
        }
    }
}
