using System.Collections;
using UnityEngine;

namespace Prototype
{
    /// <summary>
    /// Level 1, left of G: a broken log leaning against the cliff. The player climbs it to the next tier,
    /// then it cracks and falls apart, so there is no way back down.
    /// It only takes the player's weight once the vine at G has been watered (otherwise level 2 could not be finished).
    /// </summary>
    public class BreakingLog : Interactable
    {
        public Transform bottom;
        public Transform top;
        [Tooltip("Optional point just over the cliff edge, so the climb does not cut through the corner.")]
        public Transform via;
        public Transform visual;
        public Transform[] pieces;
        public ProgressFlags requires = ProgressFlags.VinePlanted;
        public string notReadyText = "藤蔓看起来很渴……先给它浇点水吧";
        bool broken, busy;

        void Reset() => prompt = "顺着断木爬上去";

        public override Vector3 InteractionPosition => bottom ? bottom.position : transform.position;

        public override bool CanInteract(PlayerController player) => !broken && !busy;

        public override void Interact(PlayerController player)
        {
            var dir = LevelDirector.Instance;
            if (dir && (dir.Flags & requires) != requires)
            {
                dir.Toast(notReadyText);
                return;
            }
            busy = true;
            StartCoroutine(Run(player));
        }

        IEnumerator Run(PlayerController player)
        {
            yield return player.ClimbAlong(bottom.position, top.position, via ? via.position : (Vector3?)null);
            broken = true;
            foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;

            // crack: shake, then the pieces tumble down and vanish
            Vector3 home = visual.localPosition;
            for (float t = 0f; t < 0.5f; t += Time.deltaTime)
            {
                visual.localPosition = home + Random.insideUnitSphere * 0.06f;
                yield return null;
            }
            visual.localPosition = home;
            if (pieces != null)
                for (int i = 0; i < pieces.Length; i++)
                    if (pieces[i]) StartCoroutine(Fall(pieces[i], i));
            yield return new WaitForSeconds(1.2f);
            visual.gameObject.SetActive(false);
            busy = false;
        }

        IEnumerator Fall(Transform p, int i)
        {
            Vector3 from = p.position;
            Quaternion r0 = p.rotation;
            Vector3 drop = from + new Vector3(i == 0 ? 0.6f : 1.2f, -2.2f, i == 0 ? -0.4f : 0.5f);
            Quaternion r1 = r0 * Quaternion.Euler(i == 0 ? 50f : -70f, 30f, 40f);
            Vector3 s0 = p.localScale;
            for (float t = 0f; t < 1f; t += Time.deltaTime)
            {
                float k = t * t;
                p.position = Vector3.Lerp(from, drop, k);
                p.rotation = Quaternion.Slerp(r0, r1, t);
                p.localScale = Vector3.Lerp(s0, s0 * 0.4f, Mathf.Clamp01(t * 1.5f - 0.5f));
                yield return null;
            }
            p.gameObject.SetActive(false);
        }
    }
}
