using System.Collections.Generic;
using UnityEngine;

namespace Prototype
{
    public enum ItemKind { Fish, EmptyBottle, FullBottle, Egg, Chick, HalfBottle }

    public enum UseResult { Done, Failed, Menu }

    /// <summary>
    /// The item bar at the bottom of the screen. Things the player picks up go here instead of being carried;
    /// clicking an item uses it where the player stands (release the fish / fill the bottle on the shore slope,
    /// water the vine next to it, warm up the egg).
    /// </summary>
    public static class Inventory
    {
        public const int Slots = 3;
        public static readonly List<ItemKind> Items = new List<ItemKind>();
        public static event System.Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Items.Clear();
            Changed = null;
        }

        public static void Clear()
        {
            Items.Clear();
            Changed?.Invoke();
        }

        public static bool Has(ItemKind k) => Items.Contains(k);

        public static void Add(ItemKind k)
        {
            if (Items.Count >= Slots) return;
            Items.Add(k);
            Changed?.Invoke();
        }

        public static void Remove(ItemKind k)
        {
            if (Items.Remove(k)) Changed?.Invoke();
        }

        public static void Replace(ItemKind from, ItemKind to)
        {
            int i = Items.IndexOf(from);
            if (i < 0) return;
            Items[i] = to;
            Changed?.Invoke();
        }

        public static bool HasWater() => Has(ItemKind.FullBottle) || Has(ItemKind.HalfBottle);

        /// <summary>Pours half a bottle: full becomes half, half becomes empty.</summary>
        public static bool TakeWater()
        {
            if (Has(ItemKind.FullBottle)) { Replace(ItemKind.FullBottle, ItemKind.HalfBottle); return true; }
            if (Has(ItemKind.HalfBottle)) { Replace(ItemKind.HalfBottle, ItemKind.EmptyBottle); return true; }
            return false;
        }

        /// <summary>Clicked an item in the bar.</summary>
        public static UseResult Use(int index)
        {
            if (index < 0 || index >= Items.Count) return UseResult.Failed;
            var player = PlayerController.Instance;
            if (!player || player.IsLocked) return UseResult.Failed;
            var shore = ShoreZone.Instance;
            bool onShore = shore && shore.Contains(player.transform.position);

            switch (Items[index])
            {
                case ItemKind.Fish:
                    if (!onShore || !StrandedFish.Instance) return UseResult.Failed;
                    Items.RemoveAt(index);
                    Changed?.Invoke();
                    StrandedFish.Instance.Release(shore);
                    if (LevelDirector.Instance) LevelDirector.Instance.AddFlag(ProgressFlags.FishRescued);
                    return UseResult.Done;

                case ItemKind.EmptyBottle:
                case ItemKind.HalfBottle:
                case ItemKind.FullBottle:
                    // on the shore: (re)fill it
                    if (onShore && Items[index] != ItemKind.FullBottle)
                    {
                        Items[index] = ItemKind.FullBottle;
                        Changed?.Invoke();
                        shore.Splash();
                        return UseResult.Done;
                    }
                    // next to a thirsty plant: water it with half the bottle
                    var plant = DryVine.NearestWaterable(player);
                    if (!plant) return UseResult.Failed;
                    plant.Interact(player);
                    return UseResult.Done;

                case ItemKind.Egg:
                    return UseResult.Menu;

                default:
                    return UseResult.Failed;
            }
        }

        /// <summary>The egg's WARM UP option: it hatches into a chick.</summary>
        public static void WarmUpEgg() => Replace(ItemKind.Egg, ItemKind.Chick);
    }
}
