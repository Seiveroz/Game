// -----------------------------------------------------------------------------
//  ProjectAutoSetup.cs — one time project configuration when Unity first opens
//  this project: company/product name, colour space, quality settings, the
//  physics layers used by the game and the automatic boot preference.
//
//  Menu: Football Life / Setup project settings
// -----------------------------------------------------------------------------
using UnityEditor;
using UnityEngine;

namespace FootballLife.EditorTools
{
    [InitializeOnLoad]
    public static class ProjectAutoSetup
    {
        private const string DoneKey = "FootballLife_SetupDone_v1";
        private const string PrefKey = "fl_auto_boot";

        static ProjectAutoSetup()
        {
            EditorApplication.delayCall += RunOnce;
        }

        private static void RunOnce()
        {
            if (EditorPrefs.GetBool(DoneKey, false)) return;
            EditorPrefs.SetBool(DoneKey, true);
            Apply(false);
        }

        [MenuItem("Football Life/Setup project settings")]
        public static void ApplyFromMenu()
        {
            Apply(true);
        }

        private static void Apply(bool force)
        {
            PlayerSettings.companyName = "Football Life Studio";
            PlayerSettings.productName = "Football Life - World Simulator";
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.defaultScreenWidth = 1600;
            PlayerSettings.defaultScreenHeight = 900;
            PlayerSettings.runInBackground = true;

            // physics tuned for a football simulation
            Physics.gravity = new Vector3(0f, -9.81f, 0f);
            Physics.defaultSolverIterations = 8;
            Physics.defaultSolverVelocityIterations = 2;
            Physics.bounceThreshold = 0.6f;
            Physics.sleepThreshold = 0.02f;
            Time.fixedDeltaTime = 0.02f;

            QualitySettings.vSyncCount = 0;
            QualitySettings.antiAliasing = 2;
            QualitySettings.shadowDistance = 140f;
            QualitySettings.shadowCascades = 2;
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.Enable;
            QualitySettings.softParticles = false;
            QualitySettings.pixelLightCount = 4;

            PlayerPrefs.SetInt(PrefKey, 1);

            if (force)
            {
                AssetDatabase.SaveAssets();
                Debug.Log("[Football Life] Project settings applied (colour space: Linear, physics, quality).");
            }
            else
            {
                Debug.Log("[Football Life] First time setup complete. Press Play to start a match.");
            }
        }

        [MenuItem("Football Life/Auto start/Enable")]
        public static void EnableAutoStart()
        {
            PlayerPrefs.SetInt(PrefKey, 1);
            PlayerPrefs.Save();
            Debug.Log("[Football Life] Auto start enabled: pressing Play in any scene will build the game.");
        }

        [MenuItem("Football Life/Auto start/Disable (only manual Bootstrap objects)")]
        public static void DisableAutoStart()
        {
            PlayerPrefs.SetInt(PrefKey, 0);
            PlayerPrefs.Save();
            Debug.Log("[Football Life] Auto start disabled.");
        }
    }
}
