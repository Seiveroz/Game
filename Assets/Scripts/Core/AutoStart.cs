// -----------------------------------------------------------------------------
//  AutoStart.cs — makes the game run from ANY scene.
//
//  Unity calls this method after the first scene has loaded.  If the scene does
//  not contain a GameBootstrap object, one is created automatically, so pressing
//  Play in the default SampleScene (or in any empty scene) starts the whole game.
//  It can be switched off from the menu "Football Life / Auto start".
// -----------------------------------------------------------------------------
using UnityEngine;

namespace FootballLife.Core
{
    public static class AutoStart
    {
        public const string PrefKey = "fl_auto_boot";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (PlayerPrefs.GetInt(PrefKey, 1) == 0) return;
            if (Object.FindObjectOfType<GameBootstrap>() != null) return;

            GameObject go = new GameObject("FootballLife_Bootstrap");
            go.AddComponent<GameBootstrap>();
            Debug.Log("[Football Life] No bootstrap found in the scene — started the game automatically.");
        }
    }
}
