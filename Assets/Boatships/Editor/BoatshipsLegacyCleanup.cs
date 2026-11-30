using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Boatships.Editor
{
    /// <summary>
    /// One-shot tool that removes the milestone prototype scenes, their builders, the runtime scripts
    /// only they used and Unity template leftovers, then makes Boatships_Campaign the only build scene.
    /// Removes itself when it is done. Assets go to the OS trash; git also has every file.
    /// </summary>
    public static class BoatshipsLegacyCleanup
    {
        private const string k_CampaignScene = "Assets/Boatships/Scenes/Boatships_Campaign.unity";
        private const string k_Scenes = "Assets/Boatships/Scenes/";
        private const string k_Editor = "Assets/Boatships/Editor/";

        private static readonly string[] k_LegacyAssets =
        {
            // Milestone scenes and the copies made by rerunning their builders
            k_Scenes + "Boatships_Prototype.unity",
            k_Scenes + "Boatships_VoxelPrototype.unity",
            k_Scenes + "Boatships_ShipyardPrototype.unity",
            k_Scenes + "Boatships_ShipyardPrototype 1.unity",
            k_Scenes + "Boatships_CombatPrototype.unity",
            k_Scenes + "Boatships_EnemyAIPrototype.unity",
            k_Scenes + "Boatships_EnemyAIPrototype 1.unity",
            k_Scenes + "Boatships_FloodingPrototype.unity",
            k_Scenes + "Boatships_FloodingPrototype 1.unity",
            k_Scenes + "Boatships_ArchipelagoPrototype.unity",
            k_Scenes + "Boatships_PortsPrototype.unity",
            k_Scenes + "Boatships_PortsPrototype 1.unity",
            k_Scenes + "Boatships_InventoryLootPrototype.unity",
            k_Scenes + "Boatships_MissionsRewardsPrototype.unity",
            k_Scenes + "Boatships_MissionsRewardsPrototype 1.unity",
            k_Scenes + "Boatships_ShipPersistenceTest.unity",
            k_Scenes + "Boatships_ShipPersistenceTest 1.unity",
            k_Scenes + "Boatships_ShipPersistenceTest 2.unity",
            k_Scenes + "Boatships_M12_CrewManagement.unity",
            "Assets/_Recovery",

            // Materials only the milestone scenes used
            "Assets/Boatships/Materials/Deck.mat",
            "Assets/Boatships/Materials/PracticeTargetRed.mat",

            // Milestone builders
            k_Editor + "BoatshipsPrototypeBuilder.cs",
            k_Editor + "BoatshipsVoxelPrototypeBuilder.cs",
            k_Editor + "BoatshipsShipyardPrototypeBuilder.cs",
            k_Editor + "BoatshipsCombatPrototypeBuilder.cs",
            k_Editor + "BoatshipsEnemyAIPrototypeBuilder.cs",
            k_Editor + "BoatshipsFloodingPrototypeBuilder.cs",
            k_Editor + "BoatshipsArchipelagoPrototypeBuilder.cs",
            k_Editor + "BoatshipsPortPrototypeBuilder.cs",
            k_Editor + "BoatshipsLootPrototypeBuilder.cs",
            k_Editor + "BoatshipsMissionsPrototypeBuilder.cs",
            k_Editor + "BoatshipsCrewMilestoneBuilder.cs",
            k_Editor + "BoatshipsCrewProgressionBuilder.cs",
            k_Editor + "BoatshipsRescueBuilder.cs",
            k_Editor + "BoatshipsShipPersistenceBuilder.cs",

            // Runtime scripts that only the milestone scenes and builders used
            "Assets/Boatships/Scripts/IsometricFollowCamera.cs",
            "Assets/Boatships/Scripts/Saving/BoatshipsShipSaveHUD.cs",

            // Unity template leftovers (SampleSceneProfile stays: the URP assets use it)
            "Assets/Scenes/SampleScene.unity",
            "Assets/TutorialInfo",
            "Assets/Readme.asset",

            // This tool
            k_Editor + "BoatshipsLegacyCleanup.cs",
        };

        [MenuItem("Tools/Boatships/Remove Legacy Prototypes")]
        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("Boatships", "Exit Play Mode first.", "OK");
                return;
            }
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(k_CampaignScene) == null)
            {
                EditorUtility.DisplayDialog("Boatships", "Missing " + k_CampaignScene + ". Nothing was removed.", "OK");
                return;
            }

            string[] existing = k_LegacyAssets.Where(path => AssetDatabase.LoadMainAssetAtPath(path) != null).ToArray();
            string message = "Move " + existing.Length + " legacy assets to the trash and make Boatships_Campaign " +
                "the only build scene?\n\nThe old milestone scenes, their builders and Unity template files " +
                "will be removed. This cannot be undone in Unity; restore from git or the OS trash if needed.";
            if (!EditorUtility.DisplayDialog("Remove legacy prototypes", message, "Remove", "Cancel")) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            // Never delete a scene that is open.
            EditorSceneManager.OpenScene(k_CampaignScene, OpenSceneMode.Single);

            var failed = new List<string>();
            AssetDatabase.MoveAssetsToTrash(existing, failed);
            RemoveEmptyFolder("Assets/Scenes");

            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(k_CampaignScene, true) };
            AssetDatabase.SaveAssets();

            if (failed.Count > 0)
                Debug.LogError("Boatships legacy cleanup could not remove:\n" + string.Join("\n", failed));
            else
                Debug.Log("Boatships legacy cleanup removed " + existing.Length + " assets. Boatships_Campaign is the only build scene.");
        }

        private static void RemoveEmptyFolder(string folder)
        {
            if (!AssetDatabase.IsValidFolder(folder)) return;
            if (AssetDatabase.FindAssets(string.Empty, new[] { folder }).Length == 0)
                AssetDatabase.DeleteAsset(folder);
        }
    }
}
