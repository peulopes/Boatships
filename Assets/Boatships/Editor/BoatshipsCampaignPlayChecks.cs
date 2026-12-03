#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Boatships.Editor
{
    [InitializeOnLoad]
    public static class BoatshipsCampaignPlayChecks
    {
        private const string RunningKey = "Boatships.PlayChecks";
        private static bool started;
        private static string runtimeError;

        static BoatshipsCampaignPlayChecks()
        {
            if (SessionState.GetBool(RunningKey, false)) EditorApplication.update += AwaitPlay;
        }

        public static void BeginBatch()
        {
            string source = null;
            if (File.Exists("Library/boatships-validation-passed.txt"))
                source = File.ReadAllText("Library/boatships-validation-passed.txt");
            else
            {
                DateTime latest = DateTime.MinValue;
                foreach (string guid in AssetDatabase.FindAssets("Boatships_Campaign t:Scene", new[] { "Assets/Boatships/Scenes" }))
                {
                    string candidate = AssetDatabase.GUIDToAssetPath(guid);
                    DateTime modified = File.GetLastWriteTimeUtc(candidate);
                    if (modified <= latest) continue;
                    source = candidate; latest = modified;
                }
            }
            if (source == null) throw new InvalidOperationException("Run ValidateBatch first.");
            string path = AssetDatabase.GenerateUniqueAssetPath("Assets/Boatships/Scenes/Boatships_PlayValidation.unity");
            if (!AssetDatabase.CopyAsset(source, path)) throw new IOException("Could not create the play validation scene.");
            EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            BoatshipsSaveCoordinator coordinator = Object.FindAnyObjectByType<BoatshipsSaveCoordinator>();
            SerializedObject serialized = new SerializedObject(coordinator);
            string saveDirectory = Path.GetFullPath("Temp/PlayChecks/" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(saveDirectory);
            serialized.FindProperty("validationDirectory").stringValue = saveDirectory;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            var buildScenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            buildScenes.Add(new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = buildScenes.ToArray();
            SessionState.SetBool(RunningKey, true);
            started = false;
            runtimeError = null;
            EditorApplication.update -= AwaitPlay;
            EditorApplication.update += AwaitPlay;
            EditorApplication.EnterPlaymode();
        }

        private static void AwaitPlay()
        {
            if (!EditorApplication.isPlaying || started) return;
            started = true;
            EditorApplication.update -= AwaitPlay;
            Run();
        }

        private static void Check(bool condition, string message)
        { if (!condition) throw new InvalidOperationException(message); }

        /// <summary>Longer than any UI transition, so audited screens have finished fading in.</summary>
        private const int SettleMilliseconds = 450;

        /// <summary>Opens every campaign page and holds each to the UI rules. The open panel must own the keyboard.</summary>
        private static async Task CheckCampaignPages(BoatshipsCampaignHUD hud, Transform overlay)
        {
            for (int page = BoatshipsCampaignHUD.HullPage; page <= BoatshipsCampaignHUD.HelpPage; page++)
            {
                hud.OpenCampaignPage(page);
                await Task.Delay(SettleMilliseconds);
                BoatshipsUIAudit.Require(overlay, "Campaign page " + (page + 1));
            }
            Check(BoatshipsUIModals.Top >= BoatshipsUILayer.CampaignPanel && !BoatshipsUIModals.GameplayKeys,
                "The open campaign panel did not take the keyboard from the game.");
        }

        /// <summary>Walks character creation with its own buttons: Next through every step (each held to the UI rules),
        /// Back one step, a click on a step already reached, and a click on one not yet reached, which must do nothing.</summary>
        private static async Task CheckCharacterCreation(BoatshipsCharacterCreation creation)
        {
            Transform screen = creation.transform.Find("Boatships Character Creation");
            Check(screen != null, "The character creation screen was not found.");
            Button next = screen.Find("Safe Area/Footer/Next").GetComponent<Button>();
            Button back = screen.Find("Safe Area/Footer/Back").GetComponent<Button>();
            Transform steps = screen.Find("Safe Area/Steps");
            Check(creation.CurrentStep == CreationStep.Homeland, "Character creation did not open at its first step.");
            Check(BoatshipsUIModals.Top == BoatshipsUILayer.CharacterCreation, "Character creation did not take the keyboard over the main menu.");
            steps.Find("Step 3").GetComponent<Button>().onClick.Invoke();
            Check(creation.CurrentStep == CreationStep.Homeland, "Character creation jumped ahead to a step not yet reached.");
            for (int step = 0; step < CharacterCreationDraft.StepCount; step++)
            {
                await Task.Delay(SettleMilliseconds);
                Check((int)creation.CurrentStep == step, "Next did not lead to character creation step " + (step + 1) + ".");
                BoatshipsUIAudit.Require(screen, "Character creation step " + (step + 1));
                if (step < CharacterCreationDraft.StepCount - 1) next.onClick.Invoke();
            }
            back.onClick.Invoke();
            Check(creation.CurrentStep == CreationStep.Colours, "Back did not return to the previous creation step.");
            steps.Find("Step 2").GetComponent<Button>().onClick.Invoke();
            Check(creation.CurrentStep == CreationStep.Background, "Clicking a step already reached did not return to it.");
        }

        /// <summary>Picks a story menu option by the start of its label, as a click would.</summary>
        private static void ChooseMenuOption(BoatshipsWorldMapView view, string label)
        {
            Transform options = view.transform.Find("Boatships Menus/Safe Area/Map Menu/Card/Options");
            Check(options != null, "The story menu's options were not found.");
            foreach (Transform option in options)
            {
                Text caption = option.gameObject.activeSelf ? option.GetComponentInChildren<Text>() : null;
                // Options read "[n]   Label".
                if (caption == null || !(caption.text.StartsWith(label) || caption.text.Contains("]   " + label))) continue;
                option.GetComponent<Button>().onClick.Invoke();
                return;
            }
            throw new InvalidOperationException("The menu '" + view.MenuTitle + "' has no option '" + label + "'.");
        }

        /// <summary>A sea battle fought in first person: every ship sails at the realistic first-person pace, far slower
        /// than the command view's, and the flagship's anchor, let go from the helm, brings her up, holds her where she
        /// lies, and frees her again once the crew have weighed it.</summary>
        private static async Task CheckSeamanship(BoatshipsTravelController travel, ShipArcadeController sailing, float arcadeFullSpeed)
        {
            for (int i = 0; i < 60 && !(travel.FirstPersonActive && sailing.ExternalControl); i++) await Task.Delay(100);
            Check(travel.FirstPersonActive && sailing.ExternalControl, "The battle did not put the captain at the flagship's wheel in first person.");
            Check(BoatshipsSeaPace.FirstPerson && Mathf.Approximately(BoatshipsSeaPace.SpeedScale, BoatshipsSeaPace.FirstPersonSpeedScale),
                "Ships did not sail at the first-person pace in a first-person battle.");
            Check(sailing.FullSpeed < arcadeFullSpeed * 0.5f, "The flagship still sails at the arcade pace in first person: full speed " +
                sailing.FullSpeed + " against " + arcadeFullSpeed + " in the command view.");

            BoatshipsAnchor anchor = sailing.Anchor;
            Check(anchor.State == AnchorState.Stowed && anchor.LetGo(0f), "Could not let go the flagship's anchor.");
            for (int i = 0; i < 30 && anchor.State == AnchorState.Falling; i++) await Task.Delay(100);
            await Task.Delay(Mathf.CeilToInt(BoatshipsAnchor.BringUpSeconds * 1000f) + 200);
            Check(anchor.State == AnchorState.Holding && Mathf.Abs(sailing.CurrentSpeed) < 0.01f,
                "The anchor did not bring the flagship up: " + anchor.State + " at " + sailing.CurrentSpeed + " m/s.");
            Vector3 held = sailing.transform.position;
            await Task.Delay(600);
            Vector3 drift = sailing.transform.position - held;
            drift.y = 0f;
            Check(drift.magnitude < 0.05f, "The flagship moved " + drift.magnitude + " m while riding at anchor.");
            Check(anchor.Weigh() && anchor.State == AnchorState.Weighing, "The crew could not weigh the anchor.");
            await Task.Delay(Mathf.CeilToInt(BoatshipsAnchor.WeighSeconds * 1000f) + 300);
            Check(anchor.State == AnchorState.Stowed, "The anchor was never weighed: " + anchor.State + ".");
        }

        /// <summary>After the flagship is recovered at a port mid-battle: the battle has become the harbour, the town
        /// can be walked in first person with the ship out of the player's hands, and leaving it returns to the map.
        /// Every exit leads one step back: a building's exit to the street, the street to the town's menu, the harbour
        /// services and the shipyard back into the building they were opened from, a submenu's Back to its menu.</summary>
        private static async Task CheckLocationChanges(BoatshipsTravelController travel)
        {
            Check(travel.Mode == TravelMode.Port, "Recovering the flagship at a port did not switch the battle to the harbour.");
            Check(travel.VisitTownForTesting() && travel.FirstPersonActive, "Could not walk ashore into the port town.");
            ShipArcadeController sailing = Object.FindAnyObjectByType<BoatshipsCrewProgression>().GetComponent<ShipArcadeController>();
            Check(sailing == null || !sailing.enabled, "The flagship could still be sailed while the captain was ashore.");
            BoatshipsInteriors interiors = Object.FindAnyObjectByType<BoatshipsInteriors>();
            Check(interiors != null, "The building interiors were not installed.");
            foreach (TownService building in new[] { TownService.Tavern, TownService.Store, TownService.Shipwright, TownService.Harbor })
            {
                Check(travel.VisitBuildingForTesting(building) && travel.FirstPersonActive && travel.Mode == TravelMode.Town,
                    "Could not step into the port's " + building + ".");
                Check(travel.LeaveBuildingForTesting() && travel.FirstPersonActive && !interiors.IsOpen,
                    "Stepping out of the " + building + " did not return to the street.");
            }
            BoatshipsFirstPerson walker = Object.FindAnyObjectByType<BoatshipsFirstPerson>();
            BoatshipsWorldMapView mapView = Object.FindAnyObjectByType<BoatshipsWorldMapView>();
            PortDemoUI portServices = Object.FindAnyObjectByType<PortDemoUI>();
            PortDocking docking = Object.FindAnyObjectByType<PortDocking>();
            await Task.Delay(SettleMilliseconds);
            BoatshipsUIAudit.Require(walker.transform.Find("Boatships First Person HUD"), "The first-person HUD");

            Check(travel.VisitBuildingForTesting(TownService.Tavern) && walker.UseExitForTesting() && travel.Mode == TravelMode.Town &&
                travel.CurrentBuilding == null && !interiors.IsOpen, "The tavern's exit (Tab) did not step out onto the street.");

            Check(travel.VisitBuildingForTesting(TownService.Harbor) && travel.GoAboardForTesting(false),
                "The harbour master could not take the player aboard for the harbour services.");
            await Task.Delay(SettleMilliseconds);
            Transform shore = portServices.transform.Find("PortOverlay/Content/FooterRow/ShoreButton");
            Check(shore != null && shore.gameObject.activeInHierarchy && travel.ShoreLeaveLabel == "Back to the harbour office",
                "The harbour services offered no way back to the harbour office.");
            BoatshipsUIAudit.Require(portServices.transform.Find("PortOverlay"), "The harbour services");
            shore.GetComponent<Button>().onClick.Invoke();
            Check(travel.Mode == TravelMode.Town && travel.CurrentBuilding == TownService.Harbor && interiors.IsOpen,
                "Going ashore from the harbour services did not return to the harbour office.");

            Check(walker.UseExitForTesting() && travel.VisitBuildingForTesting(TownService.Shipwright) && travel.GoAboardForTesting(true),
                "The shipwright could not open the shipyard.");
            await Task.Delay(SettleMilliseconds);
            BoatshipsDryDock dock = Object.FindAnyObjectByType<BoatshipsDryDock>();
            BoatshipsDryDockUI dockUI = dock != null ? dock.GetComponent<BoatshipsDryDockUI>() : null;
            Transform shipyardBack = dockUI != null ? dockUI.ScreenCanvas.transform.Find("Safe Area/LEAVE DOCK  [Tab]") : null;
            Check(shipyardBack != null && shipyardBack.gameObject.activeInHierarchy && dockUI.Visible &&
                shipyardBack.GetComponentInChildren<Text>().text == "Back to the shipwright's  [Tab]",
                "The dry dock showed no way back to the shipwright.");
            shipyardBack.GetComponent<Button>().onClick.Invoke();
            Check(travel.Mode == TravelMode.Town && travel.CurrentBuilding == TownService.Shipwright && !docking.ViewingShipyard,
                "Leaving the shipyard did not return to the shipwright's.");

            Check(walker.UseExitForTesting() && travel.CurrentBuilding == null, "Could not step out of the shipwright's.");
            Check(walker.UseExitForTesting() && travel.Mode == TravelMode.Map && mapView.MenuOpen,
                "Leaving the street (Tab) did not return to the town's menu.");
            Check(BoatshipsUIModals.Top == BoatshipsUILayer.StoryMenu && !BoatshipsUIModals.GameplayKeys && docking.OnWorldMap,
                "Game keys (or docking's E) stayed live under the town's menu.");
            string townTitle = mapView.MenuTitle;
            await Task.Delay(SettleMilliseconds);
            BoatshipsUIAudit.Require(mapView.transform.Find("Boatships Menus"), "The town menu");
            ChooseMenuOption(mapView, "Market and armourer");
            Check(mapView.MenuTitle == "General Store", "The town menu's market option did not open the store.");
            await Task.Delay(SettleMilliseconds);
            BoatshipsUIAudit.Require(mapView.transform.Find("Boatships Menus"), "The store menu");
            ChooseMenuOption(mapView, "Back");
            Check(mapView.MenuTitle == townTitle, "Back from the store did not return to the town's menu.");
            ChooseMenuOption(mapView, "Walk into town");
            Check(travel.Mode == TravelMode.Town && travel.FirstPersonActive && !mapView.MenuOpen, "Could not walk back into town from its menu.");

            Check(travel.VisitBuildingForTesting(TownService.Tavern), "Could not step back into the tavern.");
            travel.LeaveTown();
            Check(travel.Mode == TravelMode.Map && !travel.FirstPersonActive, "Leaving the town did not return to the world map.");
            Check(!interiors.IsOpen, "Leaving the town from inside the tavern left the tavern open.");
        }

        /// <summary>Buys silk at the port and sells it straight back: gold and hold must agree with the quotes, the
        /// round trip must lose money, and the sale must lower what the port pays for the next lot.</summary>
        private static void CheckCargoTrade(PortEconomy economy, ArchipelagoWorld.IslandSite port)
        {
            BoatshipsInventory inventory = Object.FindAnyObjectByType<BoatshipsInventory>();
            Check(inventory != null && inventory.Ready, "The cargo hold was not ready at the starting port.");
            ItemDef silk = BoatshipsItems.Get("silk");
            float edge = inventory.TradeEdge;
            int count = Mathf.Min(3, BoatshipsTradeMarket.MostAffordable(inventory.StallAt(port, silk), economy.Gold, inventory.Free, edge));
            Check(count > 0, "Could not afford any silk to test the market.");
            int gold = economy.Gold, held = inventory.CargoCount("silk");
            int quote = BoatshipsTradeMarket.QuoteBuy(inventory.StallAt(port, silk), count, edge);
            Check(inventory.TryBuyCargo(port, "silk", count, out int paid) && paid == quote && economy.Gold == gold - paid &&
                inventory.CargoCount("silk") == held + count, "Buying cargo did not charge the quoted price or fill the hold.");
            MarketStall beforeSale = inventory.StallAt(port, silk);
            Check(inventory.TrySellCargo(port, "silk", count, out int earned, out int profit) && economy.Gold == gold - paid + earned &&
                inventory.CargoCount("silk") == held, "Selling cargo did not pay out or empty the hold.");
            Check(earned < paid && (held > 0 || profit == earned - paid), "Buying and selling straight back at one port made a profit.");
            MarketStall afterSale = inventory.StallAt(port, silk);
            Check(afterSale.Pressure < beforeSale.Pressure &&
                BoatshipsTradeMarket.UnitSellPrice(afterSale, 0, edge) <= BoatshipsTradeMarket.UnitSellPrice(beforeSale, 0, edge),
                "Selling silk did not lower what the port pays for it.");
        }

        /// <summary>The shipwright's dry dock and the campaign screen's Open Shipyard both open the dry dock: its camera
        /// takes over the view and the flagship is drawn on her keel blocks with shipwrights at work round her. A gun port
        /// is armed and cleared, a paint is bought and saved in the captain's colours, the upgrades agree with the
        /// journal, the campaign menu can be opened over the dock, and leaving gives the view back with the real ship
        /// still at her moorings.</summary>
        private static async Task CheckDryDock(PortDocking docking, PortEconomy economy, BoatshipsSaveCoordinator saves)
        {
            BoatshipsDryDock dock = Object.FindAnyObjectByType<BoatshipsDryDock>();
            BoatshipsTravelController travel = Object.FindAnyObjectByType<BoatshipsTravelController>();
            BoatshipsCampaignHUD campaignHud = Object.FindAnyObjectByType<BoatshipsCampaignHUD>();
            BoatshipsMobilePresentation presentation = Object.FindAnyObjectByType<BoatshipsMobilePresentation>();
            Check(dock != null && travel != null, "The dry dock was not installed.");
            Check(docking.IsDocked, "The flagship was not docked to visit the dry dock.");
            Transform ship = Object.FindAnyObjectByType<BoatshipsCrewProgression>().transform;
            ShipCustomization shipyard = ship.GetComponent<ShipCustomization>();
            VoxelHull hull = ship.GetComponentInChildren<VoxelHull>();
            Camera main = Camera.main;
            economy.TryAdjustGold(1500); // the refits below are paid for, whatever the voyage so far has earned
            // A story menu the voyage so far left open would sit over the dock until answered: close it first.
            BoatshipsWorldMapView view = Object.FindAnyObjectByType<BoatshipsWorldMapView>();
            Transform menu = view != null ? view.transform.Find("Boatships Menus/Safe Area/Map Menu") : null;
            if (menu != null && menu.gameObject.activeSelf)
            {
                Text title = menu.GetComponentInChildren<Text>();
                Debug.Log("Dry dock check: closed the menu \"" + (title != null ? title.text : "") + "\" left open by the voyage.");
                menu.gameObject.SetActive(false);
            }

            Check(travel.OpenDryDockForTesting() && dock.IsOpen && travel.Mode == TravelMode.Port,
                "The shipwright's \"Take her into the dry dock\" did not open the dry dock in port.");
            Check(dock.ShowCamera.enabled && Camera.main == null && (main == null || !main.enabled),
                "The dry dock's camera did not take over the view.");
            await Task.Delay(300);
            dock.Leave();
            Check(!dock.IsOpen && !travel.InShipyard && docking.IsDocked && travel.Mode == TravelMode.Port && !dock.ShowCamera.enabled &&
                (main == null || main.enabled), "Leaving the dry dock did not return to the harbour.");
            bool canvasShown = presentation.Canvas.enabled;

            campaignHud.OpenCampaignPage(BoatshipsCampaignHUD.HullPage);
            Transform open = presentation.SafeRoot.Find("Campaign Overlay/Campaign Panel/Scroll View/Content/Open Shipyard");
            Check(open != null, "The campaign screen's hull page had no Open Shipyard button in port.");
            open.GetComponent<Button>().onClick.Invoke();
            Check(!campaignHud.BlockingOverlayOpen && dock.IsOpen && travel.InShipyard, "Open Shipyard did not take the ship into the dry dock.");
            Vector3 moored = ship.position;
            Check(dock.ShowCamera != null && dock.ShowCamera.enabled && Camera.main == null && (main == null || !main.enabled),
                "The dry dock's camera did not take over the view.");
            Check(!presentation.Canvas.enabled, "The harbour screens stayed up over the dry dock.");
            Check(dock.MirroredParts > 0, "The flagship was not shown in the dry dock.");
            Check(dock.Stage.GetComponentsInChildren<BoatshipsDockWorker>().Length >= 5, "No shipwrights were at work in the dry dock.");
            await Task.Delay(1600);
            RenderDryDock(dock, "Paint");

            // Arm a gun port and clear it again (or the other way round), through the dock's own purchases.
            dock.ShowCategory(DryDockCategory.Armament);
            DryDockGroup port = null;
            foreach (DryDockGroup group in dock.Shop.Groups)
                if (group.Options.Count == 2 && group.Options[1].State != DryDockOptionState.Locked) { port = group; break; }
            Check(port != null, "The dry dock listed no gun port to arm.");
            int guns = shipyard.CountInstalled(HullHardpointType.Cannon);
            bool mounted = port.Options[1].State == DryDockOptionState.Current;
            string portName = port.Name;
            int parts = dock.MirroredParts;
            Check(dock.Purchase(port.Options[mounted ? 0 : 1]) &&
                shipyard.CountInstalled(HullHardpointType.Cannon) == guns + (mounted ? -1 : 1) && dock.MirroredParts != parts,
                "Refitting " + portName + " in the dry dock did not change her guns. " + dock.Shop.LastMessage);
            port = DryDockGroupNamed(dock.Shop, portName);
            Check(port != null && dock.Purchase(port.Options[mounted ? 1 : 0]) && shipyard.CountInstalled(HullHardpointType.Cannon) == guns,
                "Refitting " + portName + " back did not restore her guns. " + dock.Shop.LastMessage);
            Check(dock.Shop.Stats.Guns == guns, "The dry dock's firepower did not count the guns aboard.");
            await Task.Delay(1400);
            RenderDryDock(dock, "Armament");

            // A deck slot's choices, with a fitting highlighted so the stats show what it would change.
            dock.ShowCategory(DryDockCategory.Fittings);
            if (dock.Shop.Groups.Count > 0)
            {
                dock.OpenPart(0);
                List<DryDockOption> fittings = dock.Shop.Groups[0].Options;
                int pick = fittings.FindIndex(option => option.State == DryDockOptionState.Available && option.Icon == DryDockIcon.Crate);
                if (pick >= 0) dock.Highlight(pick);
                await Task.Delay(1400);
                RenderDryDock(dock, "Fittings");
            }

            dock.ShowCategory(DryDockCategory.Upgrades);
            DryDockGroup timbers = DryDockGroupNamed(dock.Shop, "Hull timbers");
            BoatshipsCampaignJournal journal = Object.FindAnyObjectByType<BoatshipsCampaignJournal>();
            Check(timbers != null && timbers.Options.Count == BoatshipsCampaignJournal.MaxUpgradeLevel &&
                (journal.UpgradeLevel(BoatshipsCampaignJournal.HullUpgrade) >= 1) == (timbers.Options[0].State == DryDockOptionState.Current),
                "The dry dock's hull upgrades did not match the campaign journal.");
            await Task.Delay(1400);
            RenderDryDock(dock, "Upgrades");

            dock.ShowCategory(DryDockCategory.Shipwright);
            Check(DryDockGroupNamed(dock.Shop, "Hull repairs") != null && DryDockGroupNamed(dock.Shop, "New hull") != null,
                "The dry dock's shipwright listed no repairs or hulls.");
            await Task.Delay(1400);
            RenderDryDock(dock, "Shipwright");

            // A new coat of paint, bought in the dock, is the captain's and goes into the save.
            dock.ShowCategory(DryDockCategory.Paint);
            DryDockGroup hullPaint = DryDockGroupNamed(dock.Shop, "Hull paint");
            Check(hullPaint != null, "The dry dock had no hull paints.");
            for (int i = 0; i < dock.Shop.Groups.Count; i++) if (dock.Shop.Groups[i] == hullPaint) dock.OpenPart(i);
            int paintIndex = hullPaint.Options.FindIndex(option => option.State == DryDockOptionState.Available && option.Name == "Oxblood red");
            if (paintIndex < 0) paintIndex = hullPaint.Options.FindIndex(option => option.State == DryDockOptionState.Available && option.Livery.HullPainted);
            Check(paintIndex >= 0, "The dry dock offered no new hull paint.");
            DryDockOption paint = hullPaint.Options[paintIndex];
            dock.Highlight(paintIndex);
            await Task.Delay(1400);
            RenderDryDock(dock, "Paint choices");
            int goldBeforePaint = economy.Gold;
            Check(dock.Purchase(paint) && economy.Gold == goldBeforePaint - BoatshipsLivery.HullPaintPrice,
                "Painting the hull in the dry dock did not charge the painters' price. " + dock.Shop.LastMessage);
            ShipLivery livery = travel.Character.Livery;
            Check(livery.HullPainted && livery.Hull == paint.Livery.Hull, "The new hull paint was not the captain's colours.");
            Check(saves.SaveCheckpoint(), "Could not save the repainted ship.");
            CharacterProfile savedProfile = JsonUtility.FromJson<CharacterProfile>(BoatshipsSaveStore.Read(
                Path.Combine(Application.persistentDataPath, "boatships_character_v1_" + saves.WorldSeed + ".json")));
            Check(savedProfile != null && savedProfile.version == CharacterProfile.CurrentVersion && savedProfile.hullPainted &&
                savedProfile.hullColor == paint.Livery.Hull, "The hull paint was not saved with the captain.");

            // The campaign menu opens over the dock and closes back to it.
            campaignHud.OpenCampaignPage(BoatshipsCampaignHUD.HelpPage);
            await Task.Delay(200);
            Check(presentation.Canvas.enabled && dock.IsOpen, "The campaign menu could not be opened over the dry dock.");
            presentation.SafeRoot.Find("Campaign Overlay/Campaign Panel/Return to game  [Esc]").GetComponent<Button>().onClick.Invoke();
            await Task.Delay(200);
            Check(!presentation.Canvas.enabled && dock.IsOpen, "Closing the campaign menu did not return to the dry dock.");

            dock.Leave();
            Check(!dock.IsOpen && !travel.InShipyard && docking.IsDocked && travel.Mode == TravelMode.Port,
                "Leaving the dry dock again did not return to the harbour.");
            Check(!dock.ShowCamera.enabled && (main == null || main.enabled) && presentation.Canvas.enabled == canvasShown,
                "Leaving the dry dock did not give the view back.");
            Check((ship.position - moored).sqrMagnitude < 1f && hull != null, "The real flagship left her moorings while in the dry dock.");
        }

        /// <summary>An encounter on a continent's waters sails one of the ship classes chosen for her, on that class's hull
        /// with that class's guns.</summary>
        private static void CheckEncounterClass(ShipCombatTarget target, EncounterRecord encounter)
        {
            ArchipelagoWorld world = Object.FindAnyObjectByType<ArchipelagoWorld>();
            EnemyShipAI enemy = target.GetComponent<EnemyShipAI>();
            RegionalShipClass vessel = encounter.VesselClass;
            Check(encounter.regionChosen && enemy != null && enemy.VesselClass == vessel,
                "The enemy ship did not sail the class chosen for her encounter.");
            Check(world == null || !world.HasContinent || vessel != null, "An encounter on the continent's waters sailed no ship class.");
            if (vessel == null) return;
            Check(target.Hull.Definition.HullId == vessel.HullId &&
                target.Hull.Definition.CountSlots(HullHardpointType.Cannon) == vessel.GunsPerSide * 2,
                "The enemy " + vessel.VesselName + " was not built on her class's hull and gun ports.");
            Check(encounter.crewMax >= vessel.CrewNeeded, "The enemy " + vessel.VesselName + " sailed short of the hands she needs.");
        }

        /// <summary>Commissions a Japanese sekibune as if at a Japanese city's yard and checks she sails, arms, mans and
        /// saves as her class; then rebuilds the sloop, so the rest of the run sails the ship it expects.</summary>
        private static void CheckShipClasses(PortEconomy economy, BoatshipsSaveCoordinator saves)
        {
            BoatshipsShipCommissions commissions = Object.FindAnyObjectByType<BoatshipsShipCommissions>();
            Transform ship = Object.FindAnyObjectByType<BoatshipsCrewProgression>().transform;
            VoxelHull hull = ship.GetComponentInChildren<VoxelHull>();
            ShipCustomization shipyard = ship.GetComponent<ShipCustomization>();
            ShipArcadeController movement = ship.GetComponent<ShipArcadeController>();
            BoatshipsShipSaveManager shipSaves = Object.FindAnyObjectByType<BoatshipsShipSaveManager>();
            Check(commissions != null && commissions.FlagshipClass != null && hull != null && movement != null && shipSaves != null,
                "The flagship sailed no vessel class.");
            RegionalShipClass sloop = commissions.FlagshipClass;
            RegionalShipClass sekibune = BoatshipsRegionalHulls.FleetClass(ContinentRegion.Japan, ShipSize.Medium);
            var city = new ArchipelagoWorld.IslandSite { Region = ContinentRegion.Japan };
            var offers = new List<ShipCommissionOffer>();
            commissions.ListOffers(city, offers);
            int pick = offers.FindIndex(offer => offer.Class == sekibune);
            Check(offers.Count == 4 && pick >= 0 && !offers[pick].Current && offers[pick].TradeIn > 0 &&
                offers[pick].Price == sekibune.Price - offers[pick].TradeIn,
                "A Japanese yard did not offer its three ships and the sloop, with the old hull in part-exchange.");

            int gold = economy.Gold;
            economy.TryAdjustGold(offers[pick].Price);
            Check(commissions.Commission(offers[pick]) && economy.Gold == gold, "Could not commission a sekibune.");
            Check(commissions.FlagshipClass == sekibune && hull.Definition.HullId == sekibune.HullId,
                "The sekibune did not become the flagship's hull.");
            Check(Mathf.Approximately(movement.ClassSpeedMultiplier, sekibune.Speed) &&
                Mathf.Approximately(movement.ClassTurnMultiplier, sekibune.Turning) &&
                Mathf.Approximately(movement.ClassAccelerationMultiplier, sekibune.Acceleration),
                "The sekibune did not sail with her class's speed, turning and acceleration.");
            Check(hull.Definition.CountSlots(HullHardpointType.Cannon) == sekibune.GunsPerSide * 2 &&
                shipyard.CountInstalled(HullHardpointType.Cannon) <= sekibune.GunsPerSide * 2,
                "The sekibune's gun ports did not match her class.");
            Check(economy.Crew.Count <= sekibune.CrewRoom, "More sailors stayed aboard than the sekibune has berths for.");
            bool sail = false;
            foreach (Renderer renderer in ship.GetComponentsInChildren<Renderer>()) sail |= renderer.name == "Sail";
            Check(sail, "The sekibune flew no sail for the captain's colours.");
            Check(saves.SaveCheckpoint(), "Could not save the sekibune.");
            ShipSaveRecord saved = JsonUtility.FromJson<ShipSaveRecord>(BoatshipsSaveStore.Read(shipSaves.SaveFilePath));
            Check(saved != null && saved.hullId == sekibune.HullId, "The sekibune's hull was not saved.");

            commissions.ListOffers(city, offers);
            pick = offers.FindIndex(offer => offer.Class == sloop);
            Check(pick >= 0 && offers.Exists(offer => offer.Current && offer.Class == sekibune),
                "The yard did not mark the sekibune as the flagship's class.");
            economy.TryAdjustGold(offers[pick].Price);
            Check(commissions.Commission(offers[pick]) && commissions.FlagshipClass == sloop &&
                Mathf.Approximately(movement.ClassSpeedMultiplier, sloop.Speed), "Could not rebuild the sloop.");
            Check(saves.SaveCheckpoint(), "Could not save the rebuilt sloop.");
        }

        private static DryDockGroup DryDockGroupNamed(BoatshipsDryDockShop shop, string name)
        {
            foreach (DryDockGroup group in shop.Groups) if (group.Name == name) return group;
            return null;
        }

        /// <summary>Saves what the dry dock shows, screen included, as BoatshipsDryDock_[name].png in the folder named by
        /// the BOATSHIPS_SCREENSHOTS environment variable (Library when unset).</summary>
        private static void RenderDryDock(BoatshipsDryDock dock, string name)
        {
            string folder = Environment.GetEnvironmentVariable("BOATSHIPS_SCREENSHOTS");
            if (string.IsNullOrEmpty(folder)) folder = "Library";
            Directory.CreateDirectory(folder);
            BoatshipsDryDockUI screen = dock.GetComponent<BoatshipsDryDockUI>();
            Check(screen != null && screen.Visible, "The dry dock's screen was not shown (" + name + ").");
            dock.DrawShip(); // the copy is drawn per frame; this render happens between frames
            Render(dock.ShowCamera, screen != null ? screen.ScreenCanvas : null,
                Path.Combine(folder, "BoatshipsDryDock_" + name.Replace(' ', '_') + ".png"));
        }

        /// <summary>A new campaign sails the globe: it starts in a capital, with only the waters round it charted and ships
        /// about, charts more as they are sighted, and saves its charts with the checkpoint.</summary>
        private static async Task CheckGlobe(BoatshipsTravelController travel, ArchipelagoWorld world, BoatshipsSaveCoordinator saves)
        {
            Check(world.IsGlobe, "A new campaign did not get the globe.");
            BoatshipsCharts charts = Object.FindAnyObjectByType<BoatshipsCharts>();
            for (int i = 0; i < 30 && charts != null && !charts.Active; i++) await Task.Delay(100);
            Check(charts != null && charts.Active, "The globe has no charts (fog of war).");
            Check(travel.AtIsland(out ArchipelagoWorld.IslandSite home) && home.Kind == IslandKind.PortSite && home.OnContinent,
                "A new captain did not start in a nation's capital.");
            Vector2 here = travel.Position;
            Check(charts.IsExplored(here) && charts.IsExplored(home.Center), "The waters round the home port were not charted.");
            Vector2 far = here + (here.sqrMagnitude > 1f ? -here.normalized : Vector2.right) * 1500f;
            Check(!charts.IsExplored(far), "Waters far from home were charted before anyone sailed them.");
            charts.Reveal(far, 60f);
            Check(charts.IsExplored(far), "Sighted waters were not charted.");
            int nearby = 0;
            foreach (MapParty party in travel.Parties) if ((party.position - here).sqrMagnitude < 2000f * 2000f) nearby++;
            Check(nearby > 0, "No ships sail the waters round the home port.");
            Check(saves.SaveCheckpoint(), "Could not save the charts: " + saves.Status);
            string path = BoatshipsCharts.SavePath(world.Seed);
            var restored = new bool[charts.Explored.Length];
            Check(BoatshipsSaveStore.Exists(path) && BoatshipsCharts.Decode(JsonUtility.FromJson<ChartsState>(BoatshipsSaveStore.Read(path)), restored),
                "The charts were not saved with the checkpoint.");
            for (int i = 0; i < restored.Length; i++) Check(restored[i] == charts.Explored[i], "The saved charts differ from the captain's.");
        }

        private static async void Run()
        {
            Application.logMessageReceived += ObserveLog;
            try
            {
                await Task.Delay(2500);
                RenderScreenshot();
                await Task.Delay(500);
                Time.timeScale = 1f;
                BoatshipsSaveCoordinator saves = Object.FindAnyObjectByType<BoatshipsSaveCoordinator>();
                PortEconomy economy = Object.FindAnyObjectByType<PortEconomy>();
                PortDocking docking = Object.FindAnyObjectByType<PortDocking>();
                BoatshipsConstruction construction = Object.FindAnyObjectByType<BoatshipsConstruction>();
                BoatshipsCrewManager crew = construction.GetComponent<BoatshipsCrewManager>();
                BoatshipsCampaignJournal journal = Object.FindAnyObjectByType<BoatshipsCampaignJournal>();
                BoatshipsEncounterDirector director = Object.FindAnyObjectByType<BoatshipsEncounterDirector>();
                BoatshipsBoarding boarding = Object.FindAnyObjectByType<BoatshipsBoarding>();
                Check(saves != null && economy.CanCheckpoint && construction.Hull != null, "Campaign did not initialize.");
                BoatshipsMobilePresentation presentation = Object.FindAnyObjectByType<BoatshipsMobilePresentation>();
                Transform startMenu = presentation.SafeRoot.Find("Boatships Main Menu");
                Check(startMenu != null && startMenu.gameObject.activeSelf, "The startup menu was missing.");
                // A fresh save has no character yet, so character creation may already be open above the main menu.
                Check(BoatshipsUIModals.Top >= BoatshipsUILayer.MainMenu && !BoatshipsUIModals.GameplayKeys,
                    "The main menu did not take the keyboard from the game.");
                BoatshipsUIAudit.Require(startMenu, "The main menu");
                startMenu.Find("Start Panel/Continue").GetComponent<Button>().onClick.Invoke();
                Check(!startMenu.gameObject.activeSelf, "Continue did not dismiss the startup menu.");
                Transform guide = presentation.SafeRoot.Find("Campaign Overlay/Campaign Panel/Scroll View/Content/Skip Guide");
                if (guide != null && guide.gameObject.activeInHierarchy) guide.GetComponent<Button>().onClick.Invoke();
                BoatshipsCampaignHUD campaignHud = Object.FindAnyObjectByType<BoatshipsCampaignHUD>();
                campaignHud.OpenCampaignPage(BoatshipsCampaignHUD.HullPage);
                Check(campaignHud.BlockingOverlayOpen, "The campaign screen did not open.");
                await CheckCampaignPages(campaignHud, presentation.SafeRoot.Find("Campaign Overlay"));
                presentation.SafeRoot.Find("Campaign Overlay/Campaign Panel/Navigation/Settings").GetComponent<Button>().onClick.Invoke();
                presentation.SafeRoot.Find("Campaign Overlay/Campaign Panel/Scroll View/Content/Main Menu").GetComponent<Button>().onClick.Invoke();
                int previousSeed = saves.WorldSeed;
                Check(saves.SaveCheckpoint(), "Could not save before starting a new game.");
                string previousAccount = Path.Combine(Application.persistentDataPath, "boatships_port_seed_" + previousSeed + ".json");
                string previousSnapshot = BoatshipsSaveStore.Read(previousAccount);
                startMenu.Find("Start Panel/New Game").GetComponent<Button>().onClick.Invoke();
                BoatshipsCharacterCreation creation = Object.FindAnyObjectByType<BoatshipsCharacterCreation>();
                Check(creation != null && creation.IsOpen, "New Game did not open character creation.");
                await CheckCharacterCreation(creation);
                creation.BeginForTesting(CharacterBackground.MerchantsChild);
                await Task.Delay(1200);
                saves = Object.FindAnyObjectByType<BoatshipsSaveCoordinator>();
                economy = Object.FindAnyObjectByType<PortEconomy>();
                docking = Object.FindAnyObjectByType<PortDocking>();
                construction = Object.FindAnyObjectByType<BoatshipsConstruction>();
                crew = construction.GetComponent<BoatshipsCrewManager>();
                journal = Object.FindAnyObjectByType<BoatshipsCampaignJournal>();
                director = Object.FindAnyObjectByType<BoatshipsEncounterDirector>();
                boarding = Object.FindAnyObjectByType<BoatshipsBoarding>();
                Check(saves.WorldSeed != previousSeed && economy.ActiveSeed == saves.WorldSeed,
                    "New Game did not initialize a fresh world.");
                Check(economy.Gold == 650 && economy.Crew.Count == 0, "New Game retained earlier inventory or crew.");
                Check(BoatshipsSaveStore.Read(previousAccount) == previousSnapshot, "New Game changed the earlier campaign save.");
                BoatshipsWorldMapView worldMap = Object.FindAnyObjectByType<BoatshipsWorldMapView>();
                BoatshipsTravelController voyage = Object.FindAnyObjectByType<BoatshipsTravelController>();
                if (voyage != null && voyage.Mode == TravelMode.Map)
                {
                    Check(docking.OnWorldMap, "Docking still listened for E on the world map, where E opens the port's menu.");
                    await Task.Delay(SettleMilliseconds);
                    BoatshipsUIAudit.Require(worldMap.transform.Find("Boatships World Map"), "The world map");
                    if (worldMap.MenuOpen) BoatshipsUIAudit.Require(worldMap.transform.Find("Boatships Menus"), "The welcome menu");
                }
                Check(voyage != null, "The voyage layer was not installed for the new campaign.");
                await CheckGlobe(voyage, director.World, saves);
                docking.JumpToPortForTesting();
                await Task.Delay(350);
                docking.Dock();
                Check(docking.IsDocked, "Could not dock at the starting port. " + docking.Status +
                    " Distance " + docking.DistanceToPort + " / " + docking.DockingDistance);
                int gold = economy.Gold;
                journal.BuyUpgrade(0);
                Check(economy.Campaign.hullLevel == 1 && economy.Gold == gold - 80, "Upgrade purchase failed.");
                HullDefinition definition = construction.Hull.Definition;
                bool built = false;
                for (int x = 0; x < definition.Width && !built; x++)
                for (int y = 0; y < definition.Height && !built; y++)
                for (int z = 0; z < definition.Length && !built; z++)
                {
                    if (definition.ContainsBlock(x, y, z) || !construction.Hull.CanEditCell(x, y, z, true)) continue;
                    int wood = economy.Wood;
                    built = construction.Edit(x, y, z, true);
                    Check(built && economy.Wood == wood - 1, "Building did not consume exactly one wood.");
                }
                Check(built, "Could not build an adjacent hull cell.");
                Check(economy.Recruit(docking.DockedPort, 0), "Could not recruit a sailor.");
                CheckCargoTrade(economy, docking.DockedPort);
                journal.ContractAction();
                Check(economy.Campaign.contractAccepted, "Could not accept a campaign contract.");
                await Task.Delay(1500);
                Check(crew.ActiveCrewCount > 0 && crew.SelectedCrewKey != null, "Recruited crew did not appear.");
                for (int i = 0; i < 5 && crew.GetCrewDuty(crew.SelectedCrewKey) != CrewDuty.Fighter; i++) crew.CycleSelectedDuty();
                Check(crew.GetCrewDuty(crew.SelectedCrewKey) == CrewDuty.Fighter, "Fighter duty could not be assigned.");
                await CheckDryDock(docking, economy, saves);
                docking.Undock();
                BoatshipsTravelController travel = Object.FindAnyObjectByType<BoatshipsTravelController>();
                Check(travel != null && travel.Character.HasCharacter, "The created character was not applied.");
                ShipArcadeController sailing = Object.FindAnyObjectByType<BoatshipsCrewProgression>().GetComponent<ShipArcadeController>();
                Check(sailing != null, "The flagship had no sailing controls.");
                float arcadeFullSpeed = BoatshipsSeaPace.AtArcadePace(sailing.FullSpeed);
                travel.BeginTestBattle();
                BoatshipsTransitionCurtain curtain = Object.FindAnyObjectByType<BoatshipsTransitionCurtain>();
                Check(curtain != null && curtain.Covering, "Leaving the map for a battle did not cover the view while islands streamed in.");
                await Task.Delay(1000);
                Check(travel.Mode == TravelMode.Battle, "The world-map battle did not start.");
                await CheckSeamanship(travel, sailing, arcadeFullSpeed);
                ShipCombatTarget target = director.NearestEnemy(out EncounterRecord encounter, out _);
                Check(target != null && encounter != null, "Repeatable encounters did not spawn.");
                CheckEncounterClass(target, encounter);
                ShipFlooding flooding = target.GetComponent<ShipFlooding>();
                if (flooding != null) flooding.enabled = false;
                // Shoot away her stern half, on her own class's hull rather than the flagship's.
                HullDefinition enemyHull = target.Hull.Definition;
                var damage = new List<ShipVoxelRecord>();
                for (int x = 0; x < enemyHull.Width; x++)
                for (int y = 0; y < enemyHull.Height; y++)
                for (int z = 0; z < enemyHull.Length / 2; z++)
                    if (enemyHull.ContainsBlock(x, y, z)) damage.Add(new ShipVoxelRecord { x = x, y = y, z = z, health = 0f });
                target.Hull.RestoreVoxelDamage(damage);
                construction.GetComponent<Rigidbody>().position = target.transform.position + target.transform.right * 5f;
                Check(encounter.crew > 0 && encounter.crewMax >= encounter.crew, "Enemy ship was spawned without a crew.");
                encounter.crew = 1;
                await Task.Delay(350);
                boarding.Begin();
                Check(boarding.InProgress, "Could not begin boarding a weakened nearby enemy. " + boarding.Status);
                await Task.Delay(5500);
                Check(!curtain.Covering, "The arrival curtain never lifted from the battle.");
                Check(economy.Campaign.captures == 1 && !boarding.InProgress, "Boarding did not capture the enemy vessel.");
                Check(encounter.captured && encounter.crew == 0 && encounter.AwaitingOrders,
                    "Killing the whole enemy crew did not leave her captured and awaiting orders.");
                int crewBefore = economy.Crew.Count;
                string captainKey = economy.Crew[0].offerKey;
                Check(economy.AppointCaptain(encounter.id, captainKey) && encounter.InCompany && economy.CompanySize == 1 &&
                    economy.Crew.Count == crewBefore - 1, "Could not appoint a captain to the captured ship. " + economy.LastMessage);
                int goldBeforeSale = economy.Gold;
                int prizeValue = encounter.PrizeValue;
                Check(director.SellCaptured(encounter.id, out int salePrice) && salePrice == prizeValue &&
                    economy.Gold == goldBeforeSale + prizeValue && economy.CompanySize == 0 &&
                    economy.Crew.Count == crewBefore && new List<PortEconomy.CrewMember>(economy.Crew).Exists(member => member.offerKey == captainKey),
                    "Selling a company ship did not pay out and return her captain. " + economy.LastMessage);
                encounter.survivedBlade = 2; encounter.survivedCannon = 1; encounter.prisonersResolved = false;
                Check(economy.TakePrisoners(encounter.id, 2) == 2 && economy.Prisoners.Count == 2 &&
                    economy.Prisoners[0].wound == Incapacitation.Blade && encounter.prisonersResolved && encounter.Survivors == 0,
                    "Prisoners were not taken within the limit, fittest first. " + economy.LastMessage);
                int goldBeforeBounty = economy.Gold;
                Check(economy.HandOverPrisoners(out int handedOver, out int bounty) && handedOver == 2 &&
                    economy.Gold == goldBeforeBounty + bounty && economy.Prisoners.Count == 0, "Prisoner bounty was not paid.");
                int beforeCargo = economy.Gold;
                director.CollectNearbyCargo();
                Check(economy.Gold > beforeCargo, "Captured cargo could not be collected.");
                int afterCargo = economy.Gold;
                director.CollectNearbyCargo();
                Check(economy.Gold == afterCargo, "Cargo collection duplicated rewards.");
                Check(saves.SaveCheckpoint(), "Unified campaign checkpoint failed: " + saves.Status);
                string shipPath = Object.FindAnyObjectByType<BoatshipsShipSaveManager>().SaveFilePath;
                ShipSaveRecord saved = JsonUtility.FromJson<ShipSaveRecord>(BoatshipsSaveStore.Read(shipPath));
                Check(saved.damagedVoxels.Exists(cell => cell.addedToDesign), "Built hull layout was missing from the checkpoint.");
                ShipFlooding ownFlood = construction.GetComponent<ShipFlooding>();
                construction.Hull.ApplyImpactWorld(construction.Hull.transform.TransformPoint(
                    definition.BlockCenter(definition.Width / 2, 0, definition.Length / 2)), 300f, 0.6f);
                ShipFloodRecord sinking = ownFlood.CaptureFlooding();
                sinking.isSinking = true;
                ownFlood.RestoreFlooding(sinking);
                await Task.Delay(800);
                construction.RecoverAtPort();
                await Task.Delay(350);
                Check(docking.IsDocked && !ownFlood.IsSinking, "A sunken flagship could not recover at a port. " +
                    construction.Status + " " + docking.Status);
                var survivors = new Dictionary<string, Vector3>();
                construction.GetComponent<BoatshipsCrewProgression>().GetSurvivors(survivors);
                Check(survivors.Count > 0, "Overboard crew did not remain at sea after flagship recovery.");
                Check(saves.SaveCheckpoint(), "Could not save the recovered flagship and survivors together.");
                CheckShipClasses(economy, saves);
                await CheckLocationChanges(travel);
                Check(string.IsNullOrEmpty(runtimeError), "Runtime error: " + runtimeError);
                File.WriteAllText("Library/boatships-play-validation-passed.txt", "UI audits (main menu, campaign pages, character creation steps, world map, story menus, harbour services, first-person HUD), the character creation stepper, keyboard ownership, upgrade, construction, recruiting, cargo trading, Fighter duty, contracts, encounters, boarding, capture, the first-person sailing pace and the anchor, cargo deduplication, unified checkpoints, flagship recovery, survivor persistence, the dry dock, regional ship classes (encounters, commissions and their saves), the globe (a capital start, fog of war, nearby ships, charts saved) and location changes (building, street, town menu, harbour services and shipyard return paths) passed.");
                Debug.Log("BOATSHIPS_PLAY_VALIDATION_PASSED");
                SessionState.SetBool(RunningKey, false);
                EditorApplication.Exit(0);
            }
            catch (Exception ex)
            {
                File.WriteAllText("Library/boatships-play-validation-failed.txt", ex.ToString() + "\n" + runtimeError);
                Debug.LogException(ex);
                SessionState.SetBool(RunningKey, false);
                EditorApplication.Exit(1);
            }
            finally { Application.logMessageReceived -= ObserveLog; }
        }

        private static void ObserveLog(string condition, string stack, LogType type)
        {
            if (stack.Contains("UnityEditor.Search.")) return;
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
                runtimeError = condition + "\n" + stack;
        }

        private static void RenderScreenshot() =>
            Render(Camera.main, Object.FindAnyObjectByType<Canvas>(), "Library/BoatshipsCampaign.png");

        /// <summary>Renders a camera with an overlay canvas drawn over it into a 1280×720 PNG.</summary>
        private static void Render(Camera camera, Canvas canvas, string path)
        {
            if (camera == null || canvas == null) return;
            RenderTexture target = new RenderTexture(1280, 720, 24);
            RenderTexture previousTarget = camera.targetTexture;
            RenderTexture previousActive = RenderTexture.active;
            RenderMode previousMode = canvas.renderMode;
            Camera previousCamera = canvas.worldCamera;
            float previousDistance = canvas.planeDistance;
            Texture2D screenshot = null;
            try
            {
                target.Create();
                camera.targetTexture = target;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = camera.nearClipPlane + 0.5f;
                Canvas.ForceUpdateCanvases();
                RenderPipeline.SubmitRenderRequest(camera,
                    new UniversalRenderPipeline.SingleCameraRequest { destination = target });
                RenderTexture.active = target;
                screenshot = new Texture2D(1280, 720, TextureFormat.RGB24, false);
                screenshot.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
                screenshot.Apply();
                File.WriteAllBytes(path, screenshot.EncodeToPNG());
            }
            finally
            {
                canvas.renderMode = previousMode;
                canvas.worldCamera = previousCamera;
                canvas.planeDistance = previousDistance;
                camera.targetTexture = previousTarget;
                RenderTexture.active = previousActive;
                target.Release(); Object.Destroy(target);
                if (screenshot != null) Object.Destroy(screenshot);
            }
        }
    }
}
#endif
