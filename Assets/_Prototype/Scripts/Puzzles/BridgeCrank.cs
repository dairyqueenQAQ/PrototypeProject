using System.Collections;
using UnityEngine;

namespace Prototype
{
    /// <summary>A wooden winch beside the trench: each use turns the rotating bridge a quarter turn.</summary>
    public class BridgeCrank : Interactable
    {
        public RotatingBridge bridge;
        [Tooltip("Spokes that spin while the bridge turns.")]
        public Transform handle;
        bool busy;

        void Reset() => prompt = "转动绞盘，旋转木桥";

        public override bool CanInteract(PlayerController player) => !busy && bridge && !bridge.IsMoving && player.Carried == null;

        public override void Interact(PlayerController player) => StartCoroutine(Run(player));

        IEnumerator Run(PlayerController player)
        {
            busy = true;
            player.Lock();
            if (bridge.Turn())
            {
                float spin = 360f / Mathf.Max(0.1f, bridge.Duration);
                while (bridge.IsMoving)
                {
                    if (handle) handle.Rotate(0f, spin * Time.deltaTime, 0f, Space.World);
                    yield return null;
                }
                if (LevelDirector.Instance) yield return LevelDirector.Instance.RefreshNavMesh();
            }
            player.Unlock();
            busy = false;
        }
    }
}
