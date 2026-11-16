using System.Collections;
using UnityEngine;

namespace Prototype
{
    /// <summary>
    /// A plank bridge on a central post. State = quarter turns from <see cref="baseYaw"/>; a straight plank spans the
    /// gap at state 0 and 2. Turning lifts the plank a little, swings it 90 degrees and sets it down again.
    /// Turned across the gap (odd states) it rests higher up its post, out of step reach, because a plank almost as
    /// wide as the gap would otherwise still join both sides.
    /// </summary>
    public class RotatingBridge : PuzzleMechanism
    {
        public float baseYaw;
        [Tooltip("How much higher the plank rests when it is turned across the gap.")]
        public float offHeight = 1f;
        public float liftHeight = 0.3f;
        public float liftTime = 0.25f;
        public float turnTime = 0.9f;
        [HideInInspector] public Vector3 restPosition;

        public float Duration => liftTime * 2f + turnTime;

        public override void SetStateInstant(int s)
        {
            StopAllCoroutines();
            IsMoving = false;
            State = ((s % 4) + 4) % 4;
            transform.SetPositionAndRotation(RestFor(State), Quaternion.Euler(0f, baseYaw + 90f * State, 0f));
        }

        Vector3 RestFor(int s) => restPosition + Vector3.up * ((s & 1) == 1 ? offHeight : 0f);

        /// <summary>Starts a quarter turn; ignored while already turning.</summary>
        public bool Turn()
        {
            if (IsMoving) return false;
            StartCoroutine(TurnRoutine());
            return true;
        }

        IEnumerator TurnRoutine()
        {
            IsMoving = true;
            Vector3 from = RestFor(State), to = RestFor(State + 1);
            Vector3 up = new Vector3(from.x, Mathf.Max(from.y, to.y) + liftHeight, from.z);
            float fromYaw = baseYaw + 90f * State;
            State = (State + 1) % 4;

            yield return Tween.Move(transform, up, liftTime);
            for (float t = 0f; t < turnTime; t += Time.deltaTime)
            {
                transform.rotation = Quaternion.Euler(0f, fromYaw + 90f * Tween.Smooth(t / turnTime), 0f);
                yield return null;
            }
            transform.rotation = Quaternion.Euler(0f, fromYaw + 90f, 0f);
            yield return Tween.Move(transform, to, liftTime);
            IsMoving = false;
        }
    }
}
