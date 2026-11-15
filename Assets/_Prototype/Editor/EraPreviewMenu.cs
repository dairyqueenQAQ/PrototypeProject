using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Prototype.EditorTools
{
    /// <summary>Editor-only: show just one era of the mountain while editing (Prototype/Preview/...).</summary>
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

        [MenuItem("Prototype/Preview/Level 2 (all helpers)")]
        static void FutureAll() => Apply(Era.Future, ProgressFlags.All);

        [MenuItem("Prototype/Preview/Level 2 (no helpers)")]
        static void FutureNone() => Apply(Era.Future, ProgressFlags.None);

        [MenuItem("Prototype/Preview/Show Everything")]
        public static void ShowEverything()
        {
            var root = Root();
            if (!root) return;
            EraObject.ShowAll(root);
            EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
        }

        static void Apply(Era era, ProgressFlags flags)
        {
            var root = Root();
            if (!root) return;
            EraObject.ApplyAll(root, era, flags);
            EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
        }
    }
}
