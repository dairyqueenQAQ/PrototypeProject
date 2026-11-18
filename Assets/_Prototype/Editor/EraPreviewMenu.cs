using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Prototype.EditorTools
{
    /// <summary>Editor-only: show just one era of the pyramid while editing (Prototype/Preview/...).</summary>
    public static class EraPreviewMenu
    {
        public static Transform Root()
        {
            var go = GameObject.Find(MountainBuilder.RootName);
            if (!go) Debug.LogWarning("[Prototype] No Mountain_Generated in the open scene. Run Prototype/Rebuild Mountain first.");
            return go ? go.transform : null;
        }

        [MenuItem("Prototype/Preview/Level 1 (Past)")]
        static void Past() => Apply(Era.Past, ProgressFlags.None);

        [MenuItem("Prototype/Preview/Level 2 (vine grown)")]
        static void FutureAll() => Apply(Era.Future, ProgressFlags.All);

        [MenuItem("Prototype/Preview/Level 2 (vine not watered)")]
        static void FutureNone() => Apply(Era.Future, ProgressFlags.None);

        [MenuItem("Prototype/Preview/Show Everything")]
        public static void ShowEverything()
        {
            var root = Root();
            if (!root) return;
            EraObject.ShowAll(root);
            EraMaterialSwap.ApplyAll(root, Era.Past);
            EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
        }

        static void Apply(Era era, ProgressFlags flags)
        {
            var root = Root();
            if (!root) return;
            EraObject.ApplyAll(root, era, flags);
            EraMaterialSwap.ApplyAll(root, era);
            EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
        }
    }
}
