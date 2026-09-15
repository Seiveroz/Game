// -----------------------------------------------------------------------------
//  BootSceneTool.cs — optional scene based setup.
//
//  The game does not need a scene at all (see AutoStart.cs).  If you prefer a
//  normal scene with one object in it — the way most tutorials show it — use:
//
//      Football Life / Create Boot scene
//
//  It creates Assets/Scenes/Boot.unity with a single "FootballLife" object that
//  has the GameBootstrap component, adds it to the build settings and opens it.
// -----------------------------------------------------------------------------
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using FootballLife.Core;

namespace FootballLife.EditorTools
{
    public static class BootSceneTool
    {
        private const string ScenePath = "Assets/Scenes/Boot.unity";

        [MenuItem("Football Life/Create Boot scene")]
        public static void CreateBootScene()
        {
            if (!Directory.Exists("Assets/Scenes")) Directory.CreateDirectory("Assets/Scenes");

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            GameObject go = new GameObject("FootballLife");
            go.AddComponent<GameBootstrap>();
            go.transform.position = Vector3.zero;

            bool saved = EditorSceneManager.SaveScene(scene, ScenePath);
            if (!saved)
            {
                Debug.LogError("[Football Life] Could not save the boot scene.");
                return;
            }
            AssetDatabase.Refresh();

            // add it to the build settings as the first scene
            var list = new System.Collections.Generic.List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            bool found = false;
            for (int i = 0; i < list.Count; i++) if (list[i].path == ScenePath) { found = true; }
            if (!found) list.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = list.ToArray();

            Debug.Log("[Football Life] Boot scene created at " + ScenePath + " — press Play.");
        }

        [MenuItem("Football Life/Open documentation")]
        public static void OpenDocs()
        {
            string path = Path.Combine(Directory.GetCurrentDirectory(), "Docs/README-FA.md");
            if (!File.Exists(path)) path = Path.Combine(Directory.GetCurrentDirectory(), "README.md");
            if (File.Exists(path)) EditorUtility.RevealInFinder(path);
            else Debug.Log("[Football Life] Documentation file not found.");
        }
    }
}
