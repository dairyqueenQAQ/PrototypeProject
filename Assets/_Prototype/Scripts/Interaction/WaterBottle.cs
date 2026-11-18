using UnityEngine;

namespace Prototype
{
    /// <summary>Level 1, point C: an empty plastic bottle. Clicking it puts it in the item bar (see Inventory).</summary>
    public class WaterBottle : Interactable
    {
        public Transform visual;
        [Tooltip("Water inside the bottle (kept for the scene builder; the bottle is now used from the item bar).")]
        public GameObject water;
        public float carriedScale = 1.3f;
        bool pickedUp;

        void Reset() => prompt = "捡起空矿泉水瓶";

        void Awake()
        {
            if (water) water.SetActive(false);
        }

        public override bool CanInteract(PlayerController player) => !pickedUp && Inventory.Items.Count < Inventory.Slots;

        public override void Interact(PlayerController player)
        {
            pickedUp = true;
            Inventory.Add(ItemKind.EmptyBottle);
            gameObject.SetActive(false);
        }
    }
}
