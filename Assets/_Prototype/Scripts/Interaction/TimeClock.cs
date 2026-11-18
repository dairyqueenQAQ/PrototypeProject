using System.Collections;
using UnityEngine;

namespace Prototype
{
    /// <summary>Level 1, the top: the clock. Turning its hands makes the years go by (time skip to level 2).</summary>
    public class TimeClock : Interactable
    {
        public Transform hourHand;
        public Transform minuteHand;
        bool used;

        void Reset() => prompt = "拨动时钟";

        void Update()
        {
            // the dial faces the camera along its local +Z, so a positive turn about Z reads as clockwise
            if (!used && minuteHand) minuteHand.Rotate(0f, 0f, 12f * Time.deltaTime, Space.Self);
        }

        public override bool CanInteract(PlayerController player) =>
            !used && LevelDirector.Instance && LevelDirector.Instance.CurrentEra == Era.Past;

        public override void Interact(PlayerController player)
        {
            used = true;
            StartCoroutine(Spin(player));
        }

        IEnumerator Spin(PlayerController player)
        {
            player.Lock();
            for (float t = 0f; t < 1.8f; t += Time.deltaTime)
            {
                float speed = Mathf.Lerp(90f, 1440f, t / 1.8f);
                if (minuteHand) minuteHand.Rotate(0f, 0f, speed * Time.deltaTime, Space.Self);
                if (hourHand) hourHand.Rotate(0f, 0f, speed / 12f * Time.deltaTime, Space.Self);
                yield return null;
            }
            player.Unlock();
            LevelDirector.Instance.OnClockTurned();
        }
    }
}
