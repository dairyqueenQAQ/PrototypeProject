using System.Collections;
using UnityEngine;

namespace Prototype
{
    /// <summary>
    /// The shining golden spot left of the gap D. In level 2, touching it calls the whale from the distance;
    /// the whale swims up, carries the player away, and the game ends.
    /// </summary>
    public class WhaleFinale : Interactable
    {
        public Transform whale;
        [Tooltip("World points the whale swims through to reach the shore.")]
        public Transform[] approachPath;
        [Tooltip("World points the whale swims through when leaving with the player.")]
        public Transform[] exitPath;
        public Vector3 seatOffset = new Vector3(0f, 2.2f, 0f);
        public float speed = 7f;
        [Tooltip("Pulsing glow disc and rotating star rays.")]
        public Transform glow;
        public Transform rays;
        bool done;
        Vector3 whaleHome, glowScale;

        void Reset() => prompt = "触碰金色的光";

        void Awake()
        {
            if (whale) whaleHome = whale.position;
            if (glow) glowScale = glow.localScale;
        }

        void Update()
        {
            if (glow) glow.localScale = glowScale * (1f + Mathf.Sin(Time.time * 3f) * 0.08f);
            if (rays) rays.Rotate(0f, 40f * Time.deltaTime, 0f, Space.World);
            if (!done && whale) whale.position = whaleHome + Vector3.up * Mathf.Sin(Time.time * 1.3f) * 0.12f;
        }

        public override bool CanInteract(PlayerController player) =>
            !done && LevelDirector.Instance && LevelDirector.Instance.CurrentEra == Era.Future;

        public override void Interact(PlayerController player)
        {
            done = true;
            StartCoroutine(Run(player));
        }

        IEnumerator Run(PlayerController player)
        {
            player.Lock();
            if (glow) yield return Tween.Scale(glow, glowScale * 1.8f, 0.4f);
            foreach (var wp in approachPath) yield return Travel(wp.position);
            yield return player.Mount(whale, seatOffset);
            yield return new WaitForSeconds(0.4f);
            foreach (var wp in exitPath) yield return Travel(wp.position);
            LevelDirector.Instance.OnFinale();
        }

        IEnumerator Travel(Vector3 to)
        {
            Vector3 dir = to - whale.position;
            dir.y = 0f;
            Quaternion look = dir.sqrMagnitude > 0.01f ? Quaternion.LookRotation(dir) : whale.rotation;
            while ((whale.position - to).sqrMagnitude > 0.0025f)
            {
                whale.position = Vector3.MoveTowards(whale.position, to, speed * Time.deltaTime);
                whale.rotation = Quaternion.Slerp(whale.rotation, look, 3f * Time.deltaTime);
                yield return null;
            }
        }
    }
}
