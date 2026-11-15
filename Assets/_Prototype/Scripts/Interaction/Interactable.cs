using UnityEngine;

namespace Prototype
{
    /// <summary>Something the player can click: they walk to the interaction point, then Interact() runs.</summary>
    public abstract class Interactable : MonoBehaviour
    {
        public Transform interactionPoint;
        [Tooltip("Horizontal distance from the interaction point at which the interaction fires.")]
        public float range = 1.0f;
        public string prompt = "互动";

        public virtual Vector3 InteractionPosition => interactionPoint ? interactionPoint.position : transform.position;

        public virtual bool CanInteract(PlayerController player) => true;

        public virtual string GetPrompt(PlayerController player) => prompt;

        public abstract void Interact(PlayerController player);
    }
}
