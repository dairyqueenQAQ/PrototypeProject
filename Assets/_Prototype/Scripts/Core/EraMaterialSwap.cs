using UnityEngine;

namespace Prototype
{
    /// <summary>
    /// Lives on the generated mountain root. The terrain is the same in both eras; only its ground caps change colour:
    /// withered yellow in the past, lush green years later. past[i] is swapped for future[i] (and back).
    /// </summary>
    public class EraMaterialSwap : MonoBehaviour
    {
        public Material[] past;
        public Material[] future;

        public void Apply(Era era)
        {
            if (past == null || future == null) return;
            int n = Mathf.Min(past.Length, future.Length);
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                var arr = r.sharedMaterials;
                bool changed = false;
                for (int s = 0; s < arr.Length; s++)
                {
                    var m = arr[s];
                    if (!m) continue;
                    for (int i = 0; i < n; i++)
                    {
                        if (era == Era.Future && m == past[i]) { arr[s] = future[i]; changed = true; break; }
                        if (era == Era.Past && m == future[i]) { arr[s] = past[i]; changed = true; break; }
                    }
                }
                if (changed) r.sharedMaterials = arr;
            }
        }

        public static void ApplyAll(Transform root, Era era)
        {
            if (!root) return;
            var s = root.GetComponent<EraMaterialSwap>();
            if (s) s.Apply(era);
        }
    }
}
