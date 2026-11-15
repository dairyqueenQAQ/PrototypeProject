using UnityEngine;

namespace Prototype
{
    /// <summary>Level 1: the riverbank where the carried fish is released. Sets FishRescued.</summary>
    public class FishReleaseZone : Interactable
    {
        public Transform splashPoint;
        public Vector3 swimDirection = Vector3.left;
        public GameObject marker;
        bool done;

        void Reset() => prompt = "把小鱼放回河里";

        void Update()
        {
            if (marker) marker.SetActive(!done && PlayerController.Instance && PlayerController.Instance.Carried);
        }

        public override bool CanInteract(PlayerController player) => !done && player.Carried != null;

        public override void Interact(PlayerController player)
        {
            done = true;
            var fish = player.DropCarried();
            if (fish) fish.ReleaseInto(splashPoint ? splashPoint.position : transform.position, swimDirection);
            LevelDirector.Instance.AddFlag(ProgressFlags.FishRescued);
        }
    }
}
