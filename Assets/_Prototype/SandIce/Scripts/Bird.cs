using System.Collections;
using UnityEngine;

namespace Prototype.SandIce
{
    /// <summary>The letter bird: hops and pecks while perched, flaps along a curve when carrying a letter.</summary>
    public class Bird : MonoBehaviour
    {
        SpriteRenderer sr, letter;
        Transform body;
        public bool Flying { get; private set; }
        float idleT, nextHop;

        public void Init()
        {
            body = new GameObject("Body").transform;
            body.SetParent(transform, false);
            sr = body.gameObject.AddComponent<SpriteRenderer>();
            sr.sprite = Paint.Bird(0);
            sr.sortingOrder = Z.Bird;
            var l = new GameObject("Letter");
            l.transform.SetParent(body, false);
            l.transform.localPosition = new Vector3(0.3f, 0.28f, 0f);
            l.transform.localRotation = Quaternion.Euler(0f, 0f, -20f);
            letter = l.AddComponent<SpriteRenderer>();
            letter.sprite = Paint.Envelope();
            letter.sortingOrder = Z.Bird + 1;
            letter.enabled = false;
            nextHop = Random.Range(1.5f, 3f);
        }

        public void SetLetter(bool on) => letter.enabled = on;

        public void Face(bool right)
        {
            sr.flipX = !right;
            var p = letter.transform.localPosition;
            letter.transform.localPosition = new Vector3(Mathf.Abs(p.x) * (right ? 1f : -1f), p.y, 0f);
            letter.transform.localRotation = Quaternion.Euler(0f, 0f, right ? -20f : 20f);
        }

        /// <summary>Flies along a curve that bulges up by arc, flapping the whole way.</summary>
        public IEnumerator FlyTo(Vector3 to, float duration, float arc, bool landing)
        {
            Flying = true;
            Vector3 from = transform.position;
            Vector3 ctrl = (from + to) * 0.5f + Vector3.up * arc;
            Face(to.x >= from.x);
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                float k = t / duration;
                if (landing) k = 1f - (1f - k) * (1f - k);
                var a = Vector3.Lerp(from, ctrl, k);
                var b = Vector3.Lerp(ctrl, to, k);
                transform.position = Vector3.Lerp(a, b, k);
                sr.sprite = Paint.Bird(Mathf.FloorToInt(t / 0.09f) % 2 == 0 ? 1 : 2);
                body.localPosition = Vector3.zero;
                yield return null;
            }
            transform.position = to;
            sr.sprite = Paint.Bird(landing ? 0 : 1);
            Flying = false;
        }

        void Update()
        {
            if (Flying) return;
            idleT += Time.deltaTime;
            nextHop -= Time.deltaTime;
            float hop = 0f;
            if (nextHop < 0.25f && nextHop > 0f) hop = Mathf.Sin((0.25f - nextHop) / 0.25f * Mathf.PI) * 0.08f;
            if (nextHop <= 0f) nextHop = Random.Range(1.5f, 3.5f);
            body.localPosition = new Vector3(0f, hop, 0f);
            body.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(idleT * 1.7f) * 4f);
        }
    }
}
