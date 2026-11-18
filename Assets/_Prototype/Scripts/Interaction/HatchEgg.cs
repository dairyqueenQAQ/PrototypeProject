using UnityEngine;

namespace Prototype
{
    /// <summary>Level 1, nest I: an egg about to hatch. Clicking it puts it in the item bar, where WARM UP hatches it.</summary>
    public class HatchEgg : Interactable
    {
        public Transform visual;
        bool taken;

        void Reset() => prompt = "捡起快要破壳的鸟蛋";

        public override bool CanInteract(PlayerController player) => !taken && Inventory.Items.Count < Inventory.Slots;

        public override void Interact(PlayerController player)
        {
            taken = true;
            Inventory.Add(ItemKind.Egg);
            gameObject.SetActive(false);
        }
    }
}
