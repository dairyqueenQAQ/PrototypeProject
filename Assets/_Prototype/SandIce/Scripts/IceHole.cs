using System.Collections;
using UnityEngine;

namespace Prototype.SandIce
{
    /// <summary>
    /// Puzzle 1: a hole in the ice full of freezing water across the path. Sand poured in settles on the bottom and
    /// rises; once full the water is gone, the hole is a strip of sand and the path is open.
    /// The pit itself is a notch cut into the ground sprite; the water and sand sit behind the ground.
    /// </summary>
    public class IceHole : MonoBehaviour
    {
        public float x0, x1, surfaceY, depth;
        public float need = 20f;
        public float filled;
        public bool Done { get; private set; }

        SpriteRenderer water, sandFill;
        Transform[] vapor;
        float t;

        public float Width => x1 - x0;
        public float Center => (x0 + x1) * 0.5f;
        public bool Contains(float x) => x >= x0 && x <= x1;

        public void Build(float left, float right, float surface, float pitDepth, float needSand)
        {
            x0 = left;
            x1 = right;
            surfaceY = surface;
            depth = pitDepth;
            need = needSand;
            transform.position = new Vector3(Center, surfaceY - depth, 0f);

            sandFill = MakeChild("Sand", Paint.HoleSand(Width, depth), Z.HoleSand, Vector3.zero);
            sandFill.transform.localScale = new Vector3(1f, 0f, 1f);
            water = MakeChild("Water", Paint.HoleWater(Width, depth - 0.12f), Z.HoleWater, Vector3.zero);

            var rimL = MakeChild("RimL", Paint.IceRim(), Z.Rim, new Vector3(-Width * 0.5f - 0.05f, depth - 0.02f, 0f));
            rimL.flipX = true;
            MakeChild("RimR", Paint.IceRim(), Z.Rim, new Vector3(Width * 0.5f + 0.05f, depth - 0.02f, 0f));

            vapor = new Transform[3];
            for (int i = 0; i < vapor.Length; i++)
            {
                var v = MakeChild("Vapor" + i, Paint.Vapor(i % 2), Z.Rim, new Vector3((i - 1) * Width * 0.3f, depth - 0.1f, 0f));
                vapor[i] = v.transform;
            }
        }

        SpriteRenderer MakeChild(string name, Sprite s, int order, Vector3 local)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = local;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = s;
            sr.sortingOrder = order;
            return sr;
        }

        float Level => Mathf.Clamp01(filled / need);

        /// <summary>Where poured sand should land right now.</summary>
        public Vector2 PourTarget => new Vector2(Center, surfaceY - depth + depth * Level + 0.04f);

        /// <summary>Accepts poured sand; returns how much was actually used.</summary>
        public float Accept(float amount)
        {
            if (Done) return 0f;
            float a = Mathf.Min(amount, need - filled);
            filled += a;
            sandFill.transform.localScale = new Vector3(1f, Level, 1f);
            if (filled >= need - 0.001f) StartCoroutine(Complete());
            return a;
        }

        IEnumerator Complete()
        {
            Done = true;
            sandFill.transform.localScale = Vector3.one;
            for (float k = 0f; k < 0.8f; k += Time.deltaTime)
            {
                float a = 1f - k / 0.8f;
                water.color = new Color(1f, 1f, 1f, a);
                foreach (var v in vapor) v.GetComponent<SpriteRenderer>().color = new Color(1f, 1f, 1f, a);
                yield return null;
            }
            water.gameObject.SetActive(false);
            foreach (var v in vapor) v.gameObject.SetActive(false);
        }

        /// <summary>Skip straight to "filled" (debug jump to the second level).</summary>
        public void SetFilledInstant()
        {
            filled = need;
            Done = true;
            sandFill.transform.localScale = Vector3.one;
            water.gameObject.SetActive(false);
            foreach (var v in vapor) v.gameObject.SetActive(false);
        }

        void Update()
        {
            if (Done) return;
            t += Time.deltaTime;
            for (int i = 0; i < vapor.Length; i++)
            {
                float k = Mathf.Repeat(t * 0.35f + i * 0.33f, 1f);
                vapor[i].localPosition = new Vector3((i - 1) * Width * 0.3f + Mathf.Sin(t + i) * 0.05f, depth - 0.15f + k * 0.5f, 0f);
                vapor[i].localScale = Vector3.one * (0.5f + k * 0.5f);
                vapor[i].GetComponent<SpriteRenderer>().color = new Color(1f, 1f, 1f, Mathf.Sin(k * Mathf.PI) * (1f - Level * 0.7f));
            }
        }
    }
}
