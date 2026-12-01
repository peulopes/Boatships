#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Boatships.Editor
{
    public static class BoatshipsCampaignBuilder
    {
        private const string CampaignScenePath = "Assets/Boatships/Scenes/Boatships_Campaign.unity";

        private static T Required<T>() where T : Object
        {
            T value = Object.FindAnyObjectByType<T>();
            if (value == null) throw new InvalidOperationException("The scene is missing " + typeof(T).Name + ". Open " + CampaignScenePath + " first.");
            return value;
        }

        [MenuItem("Tools/Boatships/Validate Campaign")]
        public static void ValidateCampaign()
        {
            Required<BoatshipsSaveCoordinator>(); Required<BoatshipsConstruction>();
            Required<BoatshipsEncounterDirector>(); Required<BoatshipsBoarding>();
            Required<BoatshipsCampaignJournal>(); Required<BoatshipsMobilePresentation>(); Required<BoatshipsCampaignHUD>();
            foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
            {
                foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
                    if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(child.gameObject) > 0)
                        throw new InvalidOperationException(child.name + " contains a missing script.");
            }
            Debug.Log("Boatships campaign component and reference validation passed.");
        }

        [MenuItem("Tools/Boatships/Run Hull Regression Checks")]
        public static void RunHullChecks()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Exit Play Mode to run hull checks.");
            VoxelHull source = Required<BoatshipsCrewProgression>().GetComponent<ShipCombatTarget>().Hull;
            GameObject firstObject = new GameObject("Hull validation A", typeof(MeshFilter), typeof(MeshRenderer));
            GameObject secondObject = new GameObject("Hull validation B", typeof(MeshFilter), typeof(MeshRenderer));
            try
            {
                VoxelHull first = firstObject.AddComponent<VoxelHull>();
                VoxelHull second = secondObject.AddComponent<VoxelHull>();
                first.Configure(source.Definition, source.GetComponent<Renderer>().sharedMaterial);
                second.Configure(source.Definition, source.GetComponent<Renderer>().sharedMaterial);
                int baseline = first.TotalBlocks;
                first.EnableStructuralIntegrity(); second.EnableStructuralIntegrity();
                HullDefinition definition = first.Definition;
                bool testedAddition = false;
                for (int x = 0; x < definition.Width && !testedAddition; x++)
                for (int y = 0; y < definition.Height && !testedAddition; y++)
                for (int z = 0; z < definition.Length && !testedAddition; z++)
                {
                    if (definition.ContainsBlock(x, y, z) || !first.CanEditCell(x, y, z, true)) continue;
                    first.TryEditCell(x, y, z, true);
                    second.RestoreVoxelDamage(first.CaptureVoxelDamage());
                    Require(second.HasBlock(x, y, z), "Added hull cell did not survive snapshot restoration.");
                    first.TryEditCell(x, y, z, false);
                    testedAddition = true;
                }
                Require(testedAddition, "No valid buildable cell was found.");
                int cx = definition.Width / 2, cy = definition.Height - 1, cz = definition.Length / 2;
                Require(first.TryEditCell(cx, cy, cz, false), "Could not edit a deck block.");
                second.RestoreVoxelDamage(first.CaptureVoxelDamage()); second.ResetHull();
                Require(!second.IsDesignedCell(cx, cy, cz) && !second.HasBlock(cx, cy, cz),
                    "Port repair replaced a removed design cell.");
                Vector3 removedCell = definition.BlockCenter(cx, cy, cz);
                Require(second.TryNearestDeckPoint(removedCell, out Vector3 station) &&
                    new Vector2(station.x - removedCell.x, station.z - removedCell.z).magnitude >= definition.BlockSize * 0.9f,
                    "A boarding station was placed over a missing deck cell.");
                first.ResetDesign();
                first.ApplyImpactWorld(first.transform.TransformPoint(definition.BlockCenter(cx, cy, cz)), 5f, 0.05f);
                second.RestoreVoxelDamage(first.CaptureVoxelDamage());
                Require(second.CaptureVoxelDamage().Count == first.CaptureVoxelDamage().Count, "Legacy damage restoration mismatch.");
                first.ResetDesign();
                for (int x = 0; x < definition.Width; x++)
                for (int y = 0; y < definition.Height; y++)
                    if (first.HasBlock(x, y, cz)) first.TryEditCell(x, y, cz, false);
                Require(first.RemainingBlocks < baseline * 0.65f, "Disconnected hull sections were retained.");
                Debug.Log("Boatships hull regression checks passed. Added cells, edited layouts, repairs, legacy damage and disconnected sections verified.");
            }
            finally { Object.DestroyImmediate(firstObject); Object.DestroyImmediate(secondObject); }
        }

        private static void Require(bool condition, string message)
        { if (!condition) throw new InvalidOperationException(message); }

        [MenuItem("Tools/Boatships/Run Save Regression Checks")]
        public static void RunSaveChecks()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Exit Play Mode before save checks.");
            string directory = Path.GetFullPath("Temp/BoatshipsSaveChecks/" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            string account = Path.Combine(directory, "boatships_port_seed_1234.json");
            string ship = Path.Combine(directory, "boatships_ship_v1_1234.json");
            string checkpoint = Path.Combine(directory, "boatships_slot_0_seed_1234.json");
            try
            {
                File.WriteAllText(account, "{\"gold\":100}");
                File.WriteAllText(ship + ".bak", "{\"seed\":1234}");
                BoatshipsSaveStore.Initialize(0, directory);
                Require(BoatshipsSaveStore.Read(account).Contains("100"), "Legacy economy migration failed.");
                Require(BoatshipsSaveStore.Exists(ship + ".bak") && BoatshipsSaveStore.Read(ship + ".bak").Contains("1234"),
                    "Legacy ship backup migration failed.");
                BoatshipsSaveStore.Write(account, "{\"gold\":80}");
                BoatshipsSaveStore.Write(ship, "{\"seed\":1234}");
                Require(!File.Exists(checkpoint), "Checkpoint committed before the frame snapshot completed.");
                Require(BoatshipsSaveStore.Commit(), "Could not commit checkpoint.");
                BoatshipsSaveStore.Initialize(0, directory);
                Require(BoatshipsSaveStore.Read(account).Contains("80") && BoatshipsSaveStore.Exists(ship),
                    "World documents did not reload together.");
                BoatshipsSaveStore.Write(account, "{\"gold\":60}");
                Require(BoatshipsSaveStore.Commit(), "Second checkpoint failed.");
                File.WriteAllText(checkpoint, "corrupt");
                BoatshipsSaveStore.Initialize(0, directory);
                Require(BoatshipsSaveStore.Read(account).Contains("80"), "Backup checkpoint recovery failed.");
                BoatshipsSaveStore.Initialize(1, directory);
                Require(!BoatshipsSaveStore.Exists(account), "New slot imported another slot's account.");
                BoatshipsSaveStore.Write(account, "{\"gold\":500}"); BoatshipsSaveStore.Commit();
                BoatshipsSaveStore.Initialize(0, directory);
                Require(BoatshipsSaveStore.Read(account).Contains("80"), "Slot isolation failed.");
                Debug.Log("Boatships save regression checks passed. Migration, staged checkpoints, reload, backup recovery and slot isolation verified.");
            }
            finally { BoatshipsSaveStore.Shutdown(); }
        }

        [MenuItem("Tools/Boatships/Run Trade Regression Checks")]
        public static void RunTradeChecks()
        {
            var goods = new List<ItemDef>(BoatshipsItems.OfKind(ItemKind.TradeGood));
            foreach (ItemDef good in goods)
            {
                Require(BoatshipsTradeMarket.Producers(good, 1).Count == 1 && BoatshipsTradeMarket.BestMarkets(good, 1).Count == 1,
                    good.Name + " needs an area that makes it and an area that wants it.");
                TradeArea maker = BoatshipsTradeMarket.Producers(good, 1)[0], buyer = BoatshipsTradeMarket.BestMarkets(good, 1)[0];
                float bought = 0f, sold = 0f;
                for (int cell = 0; cell < 16; cell++)
                for (int day = 1; day <= 28; day += 3)
                {
                    bought += BoatshipsTradeMarket.QuoteBuy(new MarketStall(good, BoatshipsTradeMarket.RestingValue(good, TradeSite(maker, cell), day), 0f), 10, 0f);
                    sold += BoatshipsTradeMarket.QuoteSell(new MarketStall(good, BoatshipsTradeMarket.RestingValue(good, TradeSite(buyer, cell), day), 0f), 10, 0f);
                }
                Require(sold > bought * 1.15f, "Carrying " + good.Name + " from " + BoatshipsTradeMarket.AreaName(maker) + " to " +
                    BoatshipsTradeMarket.AreaName(buyer) + " does not pay well enough.");
            }
            foreach (TradeArea area in BoatshipsTradeMarket.Areas)
            {
                Require(BoatshipsTradeMarket.Exports(area).Count > 0 && BoatshipsTradeMarket.Imports(area).Count > 0,
                    BoatshipsTradeMarket.AreaName(area) + " needs goods to sell and goods it wants.");
                for (int cell = 0; cell < 4; cell++)
                for (int day = 1; day <= 40; day += 3)
                foreach (ItemDef good in goods)
                {
                    float value = BoatshipsTradeMarket.RestingValue(good, TradeSite(area, cell), day);
                    float limit = BoatshipsTradeMarket.PressureLimit(good);
                    foreach (float start in new[] { -limit, -BoatshipsTradeMarket.Depth(good), 0f, BoatshipsTradeMarket.Depth(good), limit })
                    foreach (int count in new[] { 1, 5, 40 })
                    {
                        // Buying then selling straight back (and the reverse) at one port must lose money, even for a master trader.
                        int paid = BoatshipsTradeMarket.QuoteBuy(new MarketStall(good, value, start), count, BoatshipsTradeMarket.MaxTradeEdge);
                        int refund = BoatshipsTradeMarket.QuoteSell(new MarketStall(good, value, start + count), count, BoatshipsTradeMarket.MaxTradeEdge);
                        int takings = BoatshipsTradeMarket.QuoteSell(new MarketStall(good, value, start), count, BoatshipsTradeMarket.MaxTradeEdge);
                        int buyBack = BoatshipsTradeMarket.QuoteBuy(new MarketStall(good, value, start - count), count, BoatshipsTradeMarket.MaxTradeEdge);
                        Require(refund < paid && takings < buyBack, "A round trip of " + count + " " + good.Name + " at one port in " +
                            BoatshipsTradeMarket.AreaName(area) + " paid a profit.");
                    }
                }
            }
            ItemDef silk = BoatshipsItems.Get("silk");
            var calm = new MarketStall(silk, 100f, 0f);
            Require(BoatshipsTradeMarket.UnitSellPrice(calm, 10, 0f) < BoatshipsTradeMarket.UnitSellPrice(calm, 0, 0f) &&
                BoatshipsTradeMarket.QuoteSell(calm, 20, 0f) < 20 * BoatshipsTradeMarket.UnitSellPrice(calm, 0, 0f),
                "Selling more of a good at one port did not lower what its buyers pay.");
            Require(BoatshipsTradeMarket.UnitBuyPrice(calm, 10, 0f) > BoatshipsTradeMarket.UnitBuyPrice(calm, 0, 0f),
                "Buying up a good did not raise its price.");
            Require(Mathf.Abs(BoatshipsTradeMarket.Decay(-40f, 24f * 10f)) < 5f, "A glutted market did not recover within ten days.");

            InventoryState legacy = InventoryState.Parse(
                "{\"version\":1,\"weapon\":\"rapier\",\"cargo\":[{\"id\":\"silk\",\"count\":3},{\"id\":\"gone_good\",\"count\":2}]}");
            Require(legacy.version == InventoryState.CurrentVersion && legacy.weapon == "rapier" && legacy.market != null &&
                legacy.cargo.Count == 1 && legacy.cargo[0].count == 3 && legacy.cargo[0].paid == 0,
                "A version 1 inventory did not upgrade with its cargo intact.");
            bool rejected = false;
            try { InventoryState.Parse("{\"version\":99}"); }
            catch (InvalidDataException) { rejected = true; }
            Require(rejected, "An inventory from a newer version was not rejected.");
            Debug.Log("Boatships trade regression checks passed. Regional routes, same-port round trips, market gluts, recovery and inventory upgrade verified.");
        }

        private static ArchipelagoWorld.IslandSite TradeSite(TradeArea area, int index)
        {
            var site = new ArchipelagoWorld.IslandSite { Cell = new Vector2Int(index * 3 - 7, index * 5 % 9 - 4) };
            if (area == TradeArea.VolcanicIsles) site.Biome = IslandBiome.Volcanic;
            else if (area == TradeArea.FrozenIsles) site.Biome = IslandBiome.Frozen;
            else if (area != TradeArea.TropicalIsles)
                site.Region = (ContinentRegion)((int)area - (int)TradeArea.Polynesia + (int)ContinentRegion.Polynesia);
            Require(BoatshipsTradeMarket.AreaOf(site) == area, "Trade area lookup failed for " + area + ".");
            return site;
        }

        public static void ValidateBatch()
        {
            EditorSceneManager.OpenScene(CampaignScenePath, OpenSceneMode.Single);
            ValidateCampaign();
            RunHullChecks();
            RunSaveChecks();
            RunTradeChecks();
            File.WriteAllText("Library/boatships-validation-passed.txt", SceneManager.GetActiveScene().path);
            Debug.Log("BOATSHIPS_BATCH_VALIDATION_PASSED");
        }

        [MenuItem("Tools/Boatships/Build Android Development APK")]
        public static void BuildAndroid() => Build(BuildTarget.Android, "Builds/Android/Boatships.apk");

        public static void BuildAndroidBatch()
        {
            OpenLatestCampaign();
            BuildAndroid();
        }

        [MenuItem("Tools/Boatships/Export iOS Development Project")]
        public static void BuildIOS() => Build(BuildTarget.iOS, "Builds/iOS");

        public static void BuildIOSBatch()
        {
            OpenLatestCampaign();
            BuildIOS();
        }

        private static void OpenLatestCampaign()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(CampaignScenePath) == null)
                throw new InvalidOperationException("Missing campaign scene: " + CampaignScenePath);
            EditorSceneManager.OpenScene(CampaignScenePath, OpenSceneMode.Single);
        }

        private static void Build(BuildTarget target, string destination)
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Exit Play Mode before building.");
            ValidateCampaign();
            RunHullChecks();
            RunSaveChecks();
            RunTradeChecks();
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            string scene = SceneManager.GetActiveScene().path;
            Directory.CreateDirectory(Path.GetDirectoryName(destination));
            bool customKeystore = PlayerSettings.Android.useCustomKeystore;
            bool bundle = EditorUserBuildSettings.buildAppBundle;
            string productName = PlayerSettings.productName;
            try
            {
                PlayerSettings.productName = "Boatships";
                if (target == BuildTarget.Android)
                {
                    PlayerSettings.Android.useCustomKeystore = false;
                    EditorUserBuildSettings.buildAppBundle = false;
                }
                BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                    scenes = new[] { scene }, locationPathName = destination,
                    target = target, options = BuildOptions.Development });
                if (report.summary.result != BuildResult.Succeeded)
                    throw new InvalidOperationException(target + " development build failed. Check the Unity build report.");
                Debug.Log(target + " development build created at " + destination + ". Device validation is required.");
            }
            finally
            {
                PlayerSettings.Android.useCustomKeystore = customKeystore;
                EditorUserBuildSettings.buildAppBundle = bundle;
                PlayerSettings.productName = productName;
            }
        }
    }
}
#endif
