using System.Collections;
using UnityEngine;

namespace Prototype
{
    /// <summary>
    /// Level 1, point G: a withered vine at the foot of the cliff. A thought bubble with a water drop floats above it
    /// while the player is near. Pouring the bottle's water on it pops out a little leaf (sets VinePlanted); years
    /// later it has grown into the big vine that links tiers 1-3.
    /// </summary>
    public class DryVine : Interactable
    {
        static readonly System.Collections.Generic.List<DryVine> all = new System.Collections.Generic.List<DryVine>();
        [Tooltip("Progress flag set when this plant is watered.")]
        public ProgressFlags grants = ProgressFlags.VinePlanted;
        [Tooltip("How close (horizontally) the player must stand to water the vine from the item bar.")]
        public float waterReach = 2.6f;
        public Transform bubble;
        [Tooltip("Child of the bubble holding the little trailing puffs; turned so they point at aimAt.")]
        public Transform tail;
        [Tooltip("The point of the vine the bubble's tail points to.")]
        public Transform aimAt;
        [Tooltip("Small leaf that pops out when watered.")]
        public Transform sprout;
        public Transform[] burstLeaves;
        public float showDistance = 9f;
        bool watered;
        Vector3 bubbleScale, bubbleHome;
        float shown;

        void Reset() => prompt = "给干枯的藤蔓浇水";

        void Awake()
        {
            all.Add(this);
            if (bubble)
            {
                bubbleScale = bubble.localScale;
                bubbleHome = bubble.position;
                bubble.localScale = Vector3.zero;
            }
            if (sprout) sprout.gameObject.SetActive(false);
            if (burstLeaves != null) foreach (var l in burstLeaves) if (l) l.gameObject.SetActive(false);
        }

        void OnDestroy() => all.Remove(this);

        /// <summary>The thirsty plant the player stands next to (with water in the bottle), if any.</summary>
        public static DryVine NearestWaterable(PlayerController p)
        {
            DryVine best = null;
            float bestD = float.MaxValue;
            foreach (var v in all)
            {
                if (!v || !v.isActiveAndEnabled || !v.CanBeWateredFrom(p)) continue;
                float d = (p.transform.position - v.InteractionPosition).sqrMagnitude;
                if (d < bestD) { bestD = d; best = v; }
            }
            return best;
        }

        /// <summary>The player has water in the bottle and stands next to the plant.</summary>
        public bool CanBeWateredFrom(PlayerController p)
        {
            if (watered || !p || !Inventory.HasWater()) return false;
            Vector3 d = p.transform.position - InteractionPosition;
            return Mathf.Abs(d.y) < 1.5f && new Vector2(d.x, d.z).magnitude <= waterReach;
        }

        void Update()
        {
            if (watered || !bubble) return;
            var p = PlayerController.Instance;
            bool near = p && (p.transform.position - bubbleHome).sqrMagnitude < showDistance * showDistance;
            shown = Mathf.MoveTowards(shown, near ? 1f : 0f, Time.deltaTime * 3f);
            bubble.localScale = bubbleScale * Tween.Smooth(shown);
            bubble.position = bubbleHome + Vector3.up * Mathf.Sin(Time.time * 2.2f) * 0.08f;
            var cam = Camera.main;
            if (cam)
            {
                bubble.rotation = cam.transform.rotation;
                if (tail && aimAt)
                {
                    // point the tail (its local -Y) at the vine, as seen on screen
                    Vector3 local = Quaternion.Inverse(cam.transform.rotation) * (aimAt.position - bubble.position);
                    float ang = Mathf.Atan2(local.x, -local.y) * Mathf.Rad2Deg;
                    tail.localRotation = Quaternion.Euler(0f, 0f, ang);
                }
            }
        }

        public override bool CanInteract(PlayerController player) => !watered && Inventory.HasWater();

        /// <summary>Watered with half a bottle from the item bar (clicking the plant, or the bottle next to it).</summary>
        public override void Interact(PlayerController player)
        {
            if (watered || !Inventory.TakeWater()) return;
            watered = true;
            StartCoroutine(Water(player));
        }

        IEnumerator Water(PlayerController player)
        {
            player.Lock();
            // a few drops rain onto the vine
            Material dropMat = null;
            if (bubble)
                foreach (var r in bubble.GetComponentsInChildren<Renderer>(true))
                    if (r.name == "Drop") { dropMat = r.sharedMaterial; break; }
            Vector3 top = (aimAt ? aimAt.position : transform.position) + Vector3.up * 1.6f;
            for (int k = 0; k < 7; k++)
            {
                var d = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(d.GetComponent<Collider>());
                if (dropMat) d.GetComponent<Renderer>().sharedMaterial = dropMat;
                d.transform.localScale = new Vector3(0.14f, 0.2f, 0.14f);
                d.transform.position = top + new Vector3(Random.Range(-0.4f, 0.4f), Random.Range(0f, 0.4f), Random.Range(-0.4f, 0.4f));
                StartCoroutine(Fall(d.transform, 1.8f));
                yield return new WaitForSeconds(0.07f);
            }
            yield return new WaitForSeconds(0.5f);

            // the bubble disappears, then a leaf bursts out
            if (bubble)
            {
                yield return Tween.Scale(bubble, Vector3.zero, 0.2f);
                bubble.gameObject.SetActive(false);
            }
            if (sprout)
            {
                Vector3 s = sprout.localScale;
                sprout.gameObject.SetActive(true);
                StartCoroutine(Tween.Pop(sprout, s, 0.35f));
            }
            if (burstLeaves != null)
                foreach (var l in burstLeaves)
                {
                    if (!l) continue;
                    Vector3 s = l.localScale;
                    l.gameObject.SetActive(true);
                    StartCoroutine(Tween.Pop(l, s, 0.3f));
                    yield return new WaitForSeconds(0.05f);
                }
            LevelDirector.Instance.AddFlag(grants);
            yield return new WaitForSeconds(0.3f);
            player.Unlock();
        }

        static IEnumerator Fall(Transform d, float dist)
        {
            Vector3 from = d.position, to = from + Vector3.down * dist;
            for (float t = 0f; t < 0.45f; t += Time.deltaTime)
            {
                d.position = Vector3.Lerp(from, to, (t / 0.45f) * (t / 0.45f));
                yield return null;
            }
            Destroy(d.gameObject);
        }


    }
}
