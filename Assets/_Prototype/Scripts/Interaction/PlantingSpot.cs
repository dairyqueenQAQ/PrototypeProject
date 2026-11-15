using System.Collections;
using UnityEngine;

namespace Prototype
{
    /// <summary>Level 1: a patch of soil where a sapling or vine can be planted.</summary>
    public class PlantingSpot : Interactable
    {
        public enum PlantType { Tree, Vine }

        public PlantType type;
        public Transform sprout;
        bool planted;

        void Reset() => prompt = "种下植物";

        public override bool CanInteract(PlayerController player) => !planted && player.Carried == null;

        public override string GetPrompt(PlayerController player) => type == PlantType.Tree ? "种下一棵树苗" : "种下一株藤蔓";

        public override void Interact(PlayerController player)
        {
            planted = true;
            StartCoroutine(Plant(player));
        }

        IEnumerator Plant(PlayerController player)
        {
            player.Lock();
            yield return new WaitForSeconds(0.4f);
            Vector3 target = sprout.localScale;
            sprout.gameObject.SetActive(true);
            yield return Tween.Pop(sprout, target, 0.5f);
            LevelDirector.Instance.AddFlag(type == PlantType.Tree ? ProgressFlags.TreePlanted : ProgressFlags.VinePlanted);
            player.Unlock();
        }
    }
}
