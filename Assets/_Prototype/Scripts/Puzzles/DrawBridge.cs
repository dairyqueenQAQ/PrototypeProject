using System.Collections;
using UnityEngine;

namespace Prototype
{
    /// <summary>
    /// The bridge between E (tier 2) and F (the tower on the dock): two leaves hinged at each end.
    /// State 0 = both leaves raised (the bridge is broken, nobody can cross); 1 = lowered and joined (walkable).
    /// </summary>
    public class DrawBridge : PuzzleMechanism
    {
        [Tooltip("Hinge of the leaf on the tier-2 side; its deck points along +Z.")]
        public Transform leafA;
        [Tooltip("Hinge of the leaf on the tower side; its deck points along -Z.")]
        public Transform leafB;
        public float raisedAngle = 72f;
        public float closeTime = 1.6f;

        public float Duration => closeTime;

        Quaternion RotA(int s) => Quaternion.Euler(s == 1 ? 0f : -raisedAngle, 0f, 0f);
        Quaternion RotB(int s) => Quaternion.Euler(s == 1 ? 0f : raisedAngle, 0f, 0f);

        public override void SetStateInstant(int s)
        {
            StopAllCoroutines();
            IsMoving = false;
            State = s != 0 ? 1 : 0;
            if (leafA) leafA.localRotation = RotA(State);
            if (leafB) leafB.localRotation = RotB(State);
        }

        /// <summary>Lowers both leaves; ignored when already closed or moving.</summary>
        public bool Close()
        {
            if (IsMoving || State == 1) return false;
            StartCoroutine(CloseRoutine());
            return true;
        }

        IEnumerator CloseRoutine()
        {
            IsMoving = true;
            Quaternion a0 = RotA(0), a1 = RotA(1), b0 = RotB(0), b1 = RotB(1);
            for (float t = 0f; t < closeTime; t += Time.deltaTime)
            {
                // ease in, then a small bounce as the leaves meet
                float k = Tween.Smooth(t / closeTime);
                if (leafA) leafA.localRotation = Quaternion.Slerp(a0, a1, k);
                if (leafB) leafB.localRotation = Quaternion.Slerp(b0, b1, k);
                yield return null;
            }
            State = 1;
            if (leafA) leafA.localRotation = a1;
            if (leafB) leafB.localRotation = b1;
            IsMoving = false;
        }
    }
}
