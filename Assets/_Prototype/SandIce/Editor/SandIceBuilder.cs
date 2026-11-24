using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Prototype.SandIce.EditorTools
{
    /// <summary>
    /// Creates the Sand &amp; Ice scene: an orthographic camera and the SandIceGame object. Everything else (map, art,
    /// characters, UI) is built by SandIceGame at runtime, so rebuilding only matters if the scene file is lost.
    /// </summary>
    public static class SandIceBuilder
    {
        public const string ScenePath = "Assets/_Prototype/SandIce/Scenes/SandIce.unity";

        [MenuItem("Prototype/Build Sand & Ice Scene")]
        public static void BuildFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildScene();
        }

        /// <summary>Builds and saves the scene without asking anything (safe to call from scripts).</summary>
        public static void BuildScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            camGo.tag = "MainCamera";
            var cam = camGo.GetComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 5.5f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Pal.Paper;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 100f;
            camGo.transform.position = new Vector3(6.3f, 1.65f, -20f);

            new GameObject("SandIceGame").AddComponent<SandIceGame>();

            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            EditorSceneManager.SaveScene(scene, ScenePath);
            AddToBuildSettings(ScenePath);
            Debug.Log("[SandIce] Scene built at " + ScenePath);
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
