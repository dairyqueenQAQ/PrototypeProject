using UnityEngine;

namespace Prototype
{
    /// <summary>Marks which era an object exists in, and which progress flags it needs (for grown helpers).</summary>
    public class EraObject : MonoBehaviour
    {
        public EraMask era = EraMask.Both;
        [Tooltip("All of these flags must be set for the object to appear.")]
        public ProgressFlags requires = ProgressFlags.None;

        public bool IsVisibleIn(Era current, ProgressFlags flags)
        {
            bool on = era == EraMask.Both
                      || (era == EraMask.PastOnly && current == Era.Past)
                      || (era == EraMask.FutureOnly && current == Era.Future);
            if (on && requires != ProgressFlags.None) on = (flags & requires) == requires;
            return on;
        }

        public void Apply(Era current, ProgressFlags flags) => gameObject.SetActive(IsVisibleIn(current, flags));

        /// <summary>Applies an era to every EraObject under root (including inactive ones).</summary>
        public static void ApplyAll(Transform root, Era current, ProgressFlags flags)
        {
            foreach (var e in root.GetComponentsInChildren<EraObject>(true)) e.Apply(current, flags);
        }

        public static void ShowAll(Transform root)
        {
            foreach (var e in root.GetComponentsInChildren<EraObject>(true)) e.gameObject.SetActive(true);
        }
    }
}
