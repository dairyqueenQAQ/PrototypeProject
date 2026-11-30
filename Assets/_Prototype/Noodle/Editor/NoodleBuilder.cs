using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Prototype.Noodle.EditorTools
{
    /// <summary>
    /// Rebuilds the Noodle scene: just the NoodleGame object. The field, bug, camera, steam, pot and kitchen are all
    /// built by NoodleGame at runtime, so this only matters if the scene file goes missing.
    /// Also offers a menu item to set the Game view to a 1080x1920 portrait size.
    /// </summary>
    public static class NoodleBuilder
    {
        public const string ScenePath = "Assets/_Prototype/Noodle/Scenes/Noodle.unity";

        [MenuItem("Prototype/Build Noodle Scene")]
        public static void BuildFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildScene();
        }

        public static void BuildScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            new GameObject("NoodleGame").AddComponent<NoodleGame>();
            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            EditorSceneManager.SaveScene(scene, ScenePath);
            AddToBuildSettings(ScenePath);
            Debug.Log("[Noodle] Scene built at " + ScenePath);
        }

        [MenuItem("Prototype/Open Noodle Scene")]
        public static void Open()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (!File.Exists(ScenePath)) BuildScene();
            else EditorSceneManager.OpenScene(ScenePath);
            AddToBuildSettings(ScenePath);
        }

        static void AddToBuildSettings(string path)
        {
            var list = EditorBuildSettings.scenes.ToList();
            if (list.Any(s => s.path == path)) return;
            list.Add(new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = list.ToArray();
        }
    }
}
