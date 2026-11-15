using System.Collections;
using UnityEngine;

namespace Prototype
{
    /// <summary>Level 1: a small bird tangled in a net. Untangling it sets BirdRescued.</summary>
    public class TrappedBird : Interactable
    {
        public GameObject net;
        public Transform bird;
        public float untangleTime = 1.4f;
        bool done;

        void Reset() => prompt = "解开缠住小鸟的网";

        void Update()
        {
            if (done || !bird) return;
            // struggle a little so it reads as "stuck"
            bird.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 18f) * 12f);
        }

        public override bool CanInteract(PlayerController player) => !done && player.Carried == null;

        public override void Interact(PlayerController player)
        {
            done = true;
            StartCoroutine(Run(player));
        }

        IEnumerator Run(PlayerController player)
        {
            player.Lock();
            Vector3 netScale = net.transform.localScale;
            for (float t = 0f; t < untangleTime; t += Time.deltaTime)
            {
                float k = t / untangleTime;
                float wobble = 1f + Mathf.Sin(t * 30f) * 0.06f * (1f - k);
                net.transform.localScale = Vector3.Scale(netScale, new Vector3(wobble * (1f - k * 0.7f), 1f - k * 0.85f, 1f));
                yield return null;
            }
            net.SetActive(false);
            LevelDirector.Instance.AddFlag(ProgressFlags.BirdRescued);
            player.Unlock();

            bird.localRotation = Quaternion.identity;
            Vector3 p = bird.position;
            yield return Tween.Move(bird, p + Vector3.up * 0.3f, 0.15f);
            yield return Tween.Move(bird, p, 0.15f);
            yield return Tween.Move(bird, p + Vector3.up * 0.3f, 0.15f);
            // fly off over the valley and away
            yield return Tween.Move(bird, p + new Vector3(10f, 7f, 10f), 2.2f, 2f);
            bird.gameObject.SetActive(false);
        }
    }
}
