// -----------------------------------------------------------------------------
//  LegacyMigrationTool.cs — helps when you copy these Scripts into an existing
//  project that already has older versions of the same systems (for example an
//  old PlayerController.cs or BallController.cs).  Two identical class names in
//  one project produce compiler errors, so this tool moves the old files into
//  Assets/_Legacy_Backup/ (nothing is deleted, you can always move them back).
//
//  Menu: Football Life / Move legacy scripts to backup
// -----------------------------------------------------------------------------
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace FootballLife.EditorTools
{
    public static class LegacyMigrationTool
    {
        private static readonly string[] LegacyFileNames =
        {
            "PlayerController.cs", "PlayerMovement.cs", "BallController.cs", "BallPhysics.cs",
            "AIPlayerController.cs", "PlayerAI.cs", "MatchManager.cs", "GameManager.cs",
            "TeamManager.cs", "FootballAI.cs", "AIMovement.cs", "FormationManager.cs",
            "HeaderSystem.cs", "CrossSystem.cs", "DribbleSystem.cs", "TackleSystem.cs",
            "GoalkeeperAI.cs", "GoalkeeperController.cs", "PlayerBrain.cs", "TeamController.cs",
            "ThirdPersonCamera.cs", "CameraFollow.cs", "MatchCamera.cs", "HudController.cs",
            "UIManager.cs", "GameBootstrap.cs", "MatchEngine.cs", "MatchRules.cs", "PlayerRig.cs",
            "PlayerMotor.cs", "PlayerEntity.cs", "PlayerAttributes.cs", "KickSystem.cs",
            "SpatialHash.cs", "MeshKit.cs", "TexKit.cs", "ShaderKit.cs", "MathX.cs", "Rb.cs",
            "Pitch.cs", "GameRoot.cs", "GameTuning.cs", "MatchStats.cs", "Commentary.cs",
            "FormationData.cs", "TacticsData.cs", "Loc.cs", "PlayerFactory.cs", "Inp.cs",
            "MatchConfig.cs", "AutoStart.cs", "CrowdSystem.cs", "PitchBuilder.cs",
            "StadiumBuilder.cs", "EnvironmentBuilder.cs", "PlayerInputController.cs", "GameMenuUI.cs"
        };

        [MenuItem("Football Life/Move legacy scripts to backup")]
        public static void MoveLegacy()
        {
            string backupDir = "Assets/_Legacy_Backup";
            if (!Directory.Exists(backupDir)) Directory.CreateDirectory(backupDir);

            List<string> moved = new List<string>();
            string[] guids = AssetDatabase.FindAssets("t:MonoScript");
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.StartsWith("Assets/Scripts/") || path.StartsWith("Assets/Editor/") || path.StartsWith(backupDir))
                    continue;

                string file = Path.GetFileName(path);
                for (int i = 0; i < LegacyFileNames.Length; i++)
                {
                    if (file != LegacyFileNames[i]) continue;
                    string target = backupDir + "/" + file;
                    if (File.Exists(target)) target = backupDir + "/" + Path.GetFileNameWithoutExtension(file) + "_old.cs";
                    AssetDatabase.MoveAsset(path, target);
                    moved.Add(file);
                    break;
                }
            }

            AssetDatabase.Refresh();
            if (moved.Count == 0)
                Debug.Log("[Football Life] No conflicting legacy scripts were found — the project is clean.");
            else
                Debug.Log("[Football Life] Moved " + moved.Count + " legacy script(s) to " + backupDir + ": " + string.Join(", ", moved.ToArray()));
        }
    }
}
