using System.Collections;
using UnityEngine;

namespace Prototype
{
    /// <summary>Point E: a valve wheel on the tier-2 wall. Turning it lowers the draw bridge so tier 2 can be reached from F.</summary>
    public class BridgeValve : Interactable
    {
        public DrawBridge bridge;
        [Tooltip("Wheel that spins while the bridge closes (spins about its local Z).")]
        public Transform wheel;
        bool busy;

        void Reset() => prompt = "转动阀门，放下吊桥";

        public override bool CanInteract(PlayerController player) =>
            !busy && bridge && !bridge.IsMoving && bridge.State == 0;

        public override void Interact(PlayerController player) => StartCoroutine(Run(player));

        IEnumerator Run(PlayerController player)
        {
            busy = true;
            player.Lock();
            // a stiff first half-turn, then the bridge comes down while the wheel keeps spinning
            for (float t = 0f; t < 0.6f; t += Time.deltaTime)
            {
                if (wheel) wheel.Rotate(0f, 0f, 240f * Time.deltaTime, Space.Self);
                yield return null;
            }
            if (bridge.Close())
            {
                while (bridge.IsMoving)
                {
                    if (wheel) wheel.Rotate(0f, 0f, 360f * Time.deltaTime, Space.Self);
                    yield return null;
                }
                if (LevelDirector.Instance) yield return LevelDirector.Instance.RefreshNavMesh();
            }
            player.Unlock();
            busy = false;
        }
    }
}
