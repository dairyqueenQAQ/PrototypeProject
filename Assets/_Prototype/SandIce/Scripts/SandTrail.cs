using System.Collections.Generic;
using UnityEngine;

namespace Prototype.SandIce
{
    /// <summary>
    /// Everything the sand person leaves on the snow: little heaps where chunks fell off, faint smears along his
    /// path, and finally what is left of him. Nothing is ever removed, so the second level walks past all of it.
    /// </summary>
    public class SandTrail : MonoBehaviour
    {
        Track track;
        public readonly List<Transform> piles = new List<Transform>();
        public int StreakCount { get; private set; }
        public Transform RemainsObject { get; private set; }

        public void Init(Track t)
        {
            track = t;
        }

        SpriteRenderer Make(string name, Sprite sprite, int order, float x, float sink)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(x, track.GroundAt(x) - sink, 0f);
            go.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan(track.SlopeAt(x)) * Mathf.Rad2Deg);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = order;
            return sr;
        }

        public void Streak(float x)
        {
            var sr = Make("Streak", Paint.Streak(), Z.Streak, x, 0.015f);
            sr.color = new Color(1f, 1f, 1f, Random.Range(0.35f, 0.7f));
            sr.transform.localScale = new Vector3(Random.Range(0.8f, 1.3f), 1f, 1f);
            StreakCount++;
        }

        /// <summary>A heap of the given amount of sand (in body percent).</summary>
        public void DropPile(float x, float amount, float chunkSand, bool pop = true)
        {
            var sr = Make("SandPile", Paint.Pile(Random.Range(0, 4)), Z.Pile, x, 0.03f);
            float s = Mathf.Lerp(0.55f, 1.05f, Mathf.Clamp01(amount / Mathf.Max(0.01f, chunkSand)));
            sr.flipX = Random.value < 0.5f;
            var target = new Vector3(s, s, 1f);
            if (pop) StartCoroutine(Tween.Pop(sr.transform, target, 0.35f));
            else sr.transform.localScale = target;
            piles.Add(sr.transform);
        }

        /// <summary>What is left of the sand person where he stopped.</summary>
        public Transform DropRemains(float x, bool facingRight, float scale)
        {
            var sr = Make("SandRemains", Paint.Remains(), Z.Pile, x, 0.03f);
            sr.flipX = !facingRight;
            sr.transform.localScale = new Vector3(scale, scale, 1f);
            RemainsObject = sr.transform;
            return sr.transform;
        }
    }
}
