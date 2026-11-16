using System.Collections;
using UnityEngine;

namespace Prototype
{
    /// <summary>
    /// A stone plate in the ground. Clicking it walks the player onto it; standing on it toggles its pillars
    /// (up goes down, down comes up). The dots on the plate show which steps it moves.
    /// Walking across the plate on the way somewhere else does not press it.
    /// </summary>
    public class PressurePlate : Interactable
    {
        public RisingPillar[] targets;
        [Tooltip("Visual part that dips when pressed.")]
        public Transform top;
        bool busy;

        void Reset() => prompt = "踩下石板";

        public override bool CanInteract(PlayerController player) => !busy && player.Carried == null;

        public override void Interact(PlayerController player) => StartCoroutine(Press(player));

        IEnumerator Press(PlayerController player)
        {
            busy = true;
            player.Lock();
            Vector3 rest = top ? top.localPosition : Vector3.zero;
            if (top) yield return Tween.Move(top, rest + Vector3.down * 0.06f, 0.12f, 0f, true);

            foreach (var t in targets) if (t) t.Toggle();
            while (AnyMoving()) yield return null;
            if (LevelDirector.Instance) yield return LevelDirector.Instance.RefreshNavMesh();

            if (top) yield return Tween.Move(top, rest, 0.15f, 0f, true);
            player.Unlock();
            busy = false;
        }

        bool AnyMoving()
        {
            foreach (var t in targets) if (t && t.IsMoving) return true;
            return false;
        }
    }
}
