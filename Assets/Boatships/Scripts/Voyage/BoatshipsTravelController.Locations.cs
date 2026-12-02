using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Boatships
{
    /// <summary>Where the player is and every change of place. The campaign is one world: the map is that world with
    /// its 3D view switched off, and each local mode is the flagship placed somewhere in it. Each mode has its own
    /// update (<see cref="UpdateMode"/>), and every change goes through <see cref="SwitchMode"/>.
    /// <code>
    /// Map ──EnterPort──▶ Port ──undock──▶ Map           Map ──EnterTown──▶ Town ──leave──▶ Map (town menu)
    /// Map ──EnterBattle / BeginPortBattle──▶ Battle     Town ──docked / GoAboard──▶ Port ──GoAshore──▶ Town
    /// Map ──EnterIsland──▶ Island ──raid──▶ Battle      Battle / Island ──recovered at a port──▶ Port
    /// Map ──StartCrewBattle──▶ CrewBattle ──over──▶ Map  Battle / Island / Port ──ReturnToMap──▶ Map
    /// sinking on the map ──TowToPort──▶ Port
    /// </code></summary>
    public sealed partial class BoatshipsTravelController
    {
        // ───────────────────────────── The current place ─────────────────────────────

        /// <summary>The player changed place: the mode left, then the mode entered. Raised once the new place is
        /// shown (the destination island is already built; its neighbours may still be streaming in).</summary>
        public event Action<TravelMode, TravelMode> ModeChanged;

        /// <summary>The one place the mode changes: shows the map or the 3D world to match, and shows or hides the
        /// flagship. Ship controls are left to the caller, because a battle on deck may hold them itself.</summary>
        private void SwitchMode(TravelMode next)
        {
            TravelMode previous = Mode;
            Mode = next;
            SetMapPresentation(next == TravelMode.Map);
            UpdateFlagshipVisibility();
            if (previous != next) ModeChanged?.Invoke(previous, next);
        }

        /// <summary>Whether the flagship sails and fires under the player's command in a mode.</summary>
        private static bool ShipUnderCommand(TravelMode mode) =>
            mode == TravelMode.Battle || mode == TravelMode.Island || mode == TravelMode.Port;

        private void SetShipControls(bool enabled)
        {
            if (movement != null) movement.enabled = enabled;
            if (weapons != null) weapons.enabled = enabled;
        }

        /// <summary>The flagship model is only shown when the player owns it and is not aboard someone else's ship.</summary>
        private void UpdateFlagshipVisibility()
        {
            bool hide = Mode != TravelMode.Map && (!character.OwnsShip || Mode == TravelMode.CrewBattle);
            if (hide == flagshipHidden || ship == null) return;
            flagshipHidden = hide;
            if (hide)
            {
                hiddenRenderers.Clear(); hiddenColliders.Clear();
                foreach (Renderer part in ship.GetComponentsInChildren<Renderer>())
                    if (part.enabled) { part.enabled = false; hiddenRenderers.Add(part); }
                foreach (Collider part in ship.GetComponentsInChildren<Collider>())
                    if (part.enabled) { part.enabled = false; hiddenColliders.Add(part); }
            }
            else
            {
                foreach (Renderer part in hiddenRenderers) if (part != null) part.enabled = true;
                foreach (Collider part in hiddenColliders) if (part != null) part.enabled = true;
                hiddenRenderers.Clear(); hiddenColliders.Clear();
            }
        }

        private void SetMapPresentation(bool map)
        {
            if (presentationApplied && mapPresentation == map) return;
            presentationApplied = true;
            mapPresentation = map;
            if (director != null) director.Suspended = map;
            if (docking != null) docking.OnWorldMap = map;
            // On the world map the 3D scene is not shown: stop streaming islands (and their towns, forts and
            // townsfolk) and stop deforming the ocean mesh. Ship buoyancy still samples the wave function.
            if (world != null) world.Suspended = map;
            if (ocean != null) ocean.enabled = !map;
            if (map)
            {
                cameras.Clear();
                foreach (Camera camera in Camera.allCameras)
                {
                    UniversalAdditionalCameraData data = camera.GetComponent<UniversalAdditionalCameraData>();
                    cameras.Add(new CameraState { Camera = camera, Mask = camera.cullingMask,
                        Flags = camera.clearFlags, Color = camera.backgroundColor,
                        HasCameraData = data != null, PostProcessing = data != null && data.renderPostProcessing });
                    // Only a clear colour is drawn behind the map UI: skip the full-screen post-processing passes.
                    if (data != null) data.renderPostProcessing = false;
                    camera.cullingMask = 0;
                    camera.clearFlags = CameraClearFlags.SolidColor;
                    camera.backgroundColor = BoatshipsUI.Background;
                }
            }
            else
            {
                foreach (CameraState saved in cameras)
                {
                    if (saved.Camera == null) continue;
                    saved.Camera.cullingMask = saved.Mask;
                    saved.Camera.clearFlags = saved.Flags;
                    saved.Camera.backgroundColor = saved.Color;
                    if (saved.HasCameraData)
                    {
                        UniversalAdditionalCameraData data = saved.Camera.GetComponent<UniversalAdditionalCameraData>();
                        if (data != null) data.renderPostProcessing = saved.PostProcessing;
                    }
                }
                cameras.Clear();
            }
        }

        private void ExitFirstPerson()
        {
            if (shipBattle != null && shipBattle.Active) shipBattle.End();
            if (islandExpedition != null && islandExpedition.Active) islandExpedition.End();
            if (crewBattle != null && crewBattle.Active) return;
            leaveBuilding = null;
            if (activeTown != null)
            {
                activeTown.Handler = null;
                // Only the stand-in town is torn down; a port's own harbour town stays with its island.
                if (activeTown == town) town.Clear();
                activeTown = null;
            }
            if (fps != null) fps.End();
        }

        // ───────────────────────────── Each mode's update ─────────────────────────────

        private void UpdateMode()
        {
            switch (Mode)
            {
                case TravelMode.Map: UpdateMap(); break;
                case TravelMode.CrewBattle: UpdateCrewBattle(); break;
                case TravelMode.Town: UpdateTown(); break;
                case TravelMode.Port: UpdatePort(); break;
                default: UpdateAtSea(); break;
            }
        }

        private void UpdateMap()
        {
            SetMapPresentation(true);
            SetShipControls(false);
            if (flooding != null && flooding.IsSinking && character.OwnsShip) { TowToPort(); return; }
            if (docking.IsDocked)
            {
                if (Captain && AtIsland(out ArchipelagoWorld.IslandSite port) && port.Kind == IslandKind.PortSite)
                { EnterPort(port); return; }
                docking.Undock();
            }
            bool running = !view.MenuOpen && !Paused && !OverlayOpen && Time.timeScale > 0f;
            if (running) Simulate(Time.deltaTime);
            SyncShipToParty();
        }

        /// <summary>Keeps the 3D world shown in every local mode (another system may have changed it).</summary>
        private void KeepLocalPresentation()
        {
            SetMapPresentation(false);
            UpdateFlagshipVisibility();
        }

        private void UpdateCrewBattle()
        {
            KeepLocalPresentation();
            SetShipControls(false);
            if (crewBattle == null || !crewBattle.Active) SwitchMode(TravelMode.Map);
        }

        private void UpdateTown()
        {
            KeepLocalPresentation();
            SetShipControls(false);
            if (docking.IsDocked) WalkToHarbour();
            else if (fps == null || !fps.Active) ReturnToMap(false);
        }

        private void UpdatePort()
        {
            KeepLocalPresentation();
            if (!character.OwnsShip) { ReturnToMap(false); return; }
            if (!docking.IsDocked) ReturnToMap(true);
        }

        /// <summary>Battle and Island: the flagship at sea under the player's command.</summary>
        private void UpdateAtSea()
        {
            KeepLocalPresentation();
            if (!character.OwnsShip) { ReturnToMap(false); return; }
            if (docking.IsDocked) { RecoveredAtPort(); return; }
            if (Mode == TravelMode.Battle && shipBattle != null && fps != null && battleIds.Count > 0)
            {
                if (shipBattle.Active) shipBattle.SyncEnemies(battleIds);
                else if (!shipBattle.Abandoned && !fps.Active && (flooding == null || !flooding.IsSinking) && ship != null)
                    shipBattle.Begin(ship.GetComponent<ShipCombatTarget>(), movement, weapons, battleIds);
            }
            // Exploring a coast is done in first person too: at the wheel, then ashore on foot.
            if (Mode == TravelMode.Island && hasLocalIsland && islandExpedition != null && !islandExpedition.Active &&
                fps != null && !fps.Active && ship != null)
                islandExpedition.Begin(ship.GetComponent<ShipCombatTarget>(), movement, localIsland);
            HandleCompanyOrdersKey();
            if (!battleWon && battleIds.Count > 0 && director.RemainingHostiles(battleIds) == 0) WinBattle();
            if (pendingPrizes.Count > 0 && !view.MenuOpen && !OverlayOpen && !FirstPersonActive &&
                (battleIds.Count == 0 || director.RemainingHostiles(battleIds) == 0))
            {
                string id = pendingPrizes[0];
                pendingPrizes.RemoveAt(0);
                PrizeMenu(id);
            }
            // Prizes first (a new company ship adds room in her hold), then the survivors.
            else if (battleWon && !prisonersOffered && pendingPrizes.Count == 0 && !view.MenuOpen && !OverlayOpen && !FirstPersonActive)
            {
                prisonersOffered = true;
                SurvivorsMenu();
            }
        }

        // ───────────────────────────── Entering a place ─────────────────────────────

        /// <summary>Common entry to every local mode: ends any first-person session left over, resets the battle
        /// bookkeeping, shows the 3D world and hands the player the ship's controls where they command her.</summary>
        private void EnterLocal(TravelMode mode, ArchipelagoWorld.IslandSite site, bool hasSite)
        {
            if (shipBattle != null) { shipBattle.End(); shipBattle.ResetAbandoned(); }
            if (islandExpedition != null) islandExpedition.End();
            SwitchMode(mode);
            localIsland = site; hasLocalIsland = hasSite;
            battleIds.Clear(); battlePartyId = null; battleWon = false; raidBattle = false; prisonersOffered = false;
            ShipCustomization shipyard = ship != null ? ship.GetComponent<ShipCustomization>() : null;
            if (mode != TravelMode.Port && shipyard != null && shipyard.InShipyard) shipyard.SetShipyard(false);
            SetShipControls(ShipUnderCommand(mode));
            director.RegroupFleet();
            character.ApplyShipColors();
            Save();
        }

        private void EnterPort(ArchipelagoWorld.IslandSite port)
        {
            if (!Captain) return;
            ClearResume(); // GoAboard sets it again once the ship is docked
            ExitFirstPerson();
            if (!docking.IsDocked) PlaceShip(KeepOnWater(BoatshipsTown.MooringPoint(port)), port.Center); // moor at the town pier
            EnterLocal(TravelMode.Port, port, true);
            if (!docking.IsDocked) docking.Dock();
            if (!docking.IsDocked) { Notify(docking.Status); ReturnToMap(false); }
        }

        /// <summary>Walks ashore at the town's pier. <paramref name="announce"/> greets the player (not when they are
        /// only passing through to the building they came from).</summary>
        private void EnterTown(ArchipelagoWorld.IslandSite site, bool announce = true)
        {
            if (fps == null || town == null || OnJob) return;
            if (docking.IsDocked) docking.Undock();
            // Moor beside the town's pier.
            BoatshipsTown harbour = BoatshipsTown.For(site.Cell);
            Vector2 mooring = harbour != null ? harbour.Mooring : BoatshipsTown.MooringPoint(site);
            PlaceShip(KeepOnWater(mooring), site.Center);
            EnterLocal(TravelMode.Town, site, true);
            townSite = site;
            state.lastPort = site.Cell;
            if (harbour == null) harbour = BoatshipsTown.For(site.Cell); // the island may have streamed in after the move
            Vector3 spawn;
            float facing;
            IReadOnlyList<FpsInteractable> doors;
            if (harbour != null)
            {
                doors = harbour.Doors; spawn = harbour.Spawn; facing = harbour.Facing;
            }
            else
            {
                // Island not loaded: build a stand-in town at the same harbour spot.
                harbour = town;
                doors = town.Build(site, world.Seed, new Vector3(mooring.x, 0f, mooring.y), service => town.Handler?.Invoke(service),
                    out spawn, out facing);
            }
            activeTown = harbour;
            harbour.Handler = service => TownService(service);
            streetDoors.Clear();
            streetDoors.AddRange(doors);
            WalkStreets(spawn, facing);
            if (announce) Notify("Welcome to " + BoatshipsNames.Island(site) + ". Walk up to a door to go inside.");
        }

        /// <summary>Lands the player at a town's pier for a first-person fight through its streets.
        /// Returns the town (its plaza is the objective), or null if it could not be entered.</summary>
        public BoatshipsTown BeginTownAssault(ArchipelagoWorld.IslandSite site, Action retreat)
        {
            if (fps == null || town == null || !Captain) return null;
            if (docking.IsDocked) docking.Undock();
            BoatshipsTown harbour = BoatshipsTown.For(site.Cell);
            Vector2 mooring = harbour != null ? harbour.Mooring : BoatshipsTown.MooringPoint(site);
            PlaceShip(KeepOnWater(mooring), site.Center);
            EnterLocal(TravelMode.Town, site, true);
            townSite = site;
            if (harbour == null) harbour = BoatshipsTown.For(site.Cell);
            Vector3 spawn;
            float facing;
            if (harbour == null)
            {
                harbour = town;
                town.Build(site, world.Seed, new Vector3(mooring.x, 0f, mooring.y), null, out spawn, out facing);
            }
            else { spawn = harbour.Spawn; facing = harbour.Facing; }
            activeTown = harbour;
            harbour.Handler = null;
            fps.BeginGround(spawn, facing);
            fps.CombatMode = true;
            fps.SetExit("Sound the retreat", retreat);
            return harbour;
        }

        private void EnterIsland(ArchipelagoWorld.IslandSite site, bool raid)
        {
            if (!Captain) return;
            PlaceShip(Coast(site, state.position, 14f), site.Center);
            EnterLocal(TravelMode.Island, site, true);
            if (!raid) return; // BoatshipsIslandExpedition takes over in first person on the next frame
            int tier = Mathf.Clamp(CampaignTier() + 1, 1, 5);
            var kinds = new List<EncounterKind> { EncounterKind.Raider, EncounterKind.Brig };
            if (tier >= 4) kinds.Add(EncounterKind.Raider);
            battleIds.AddRange(director.SpawnBattle(kinds, tier, 40f));
            raidBattle = battleIds.Count > 0;
            raidCell = site.Cell;
            SwitchMode(TravelMode.Battle);
            Notify(raidBattle ? "The haven's defenders put to sea!" : "The pirates are nowhere to be seen.");
        }

        private void EnterBattle(MapParty party)
        {
            if (!Captain || party == null) return;
            PlaceShip(KeepOnWater(state.position), party.position);
            EnterLocal(TravelMode.Battle, default, false);
            var kinds = new List<EncounterKind>();
            if (party.faction == MapFaction.Merchant) kinds.Add(EncounterKind.Brig);
            else if (party.faction == MapFaction.Navy)
            {
                kinds.Add(EncounterKind.Patrol);
                if (party.tier >= 3) kinds.Add(EncounterKind.Patrol);
            }
            else
            {
                kinds.Add(party.tier <= 2 ? EncounterKind.Raider : EncounterKind.Brig);
                if (party.tier >= 3) kinds.Add(EncounterKind.Raider);
                if (party.tier >= 5) kinds.Add(EncounterKind.Raider);
            }
            List<EncounterKind> custom = FleetOverride?.Invoke(party);
            if (custom != null && custom.Count > 0) kinds = custom;
            battleIds.AddRange(director.SpawnBattle(kinds, party.tier, 40f));
            if (battleIds.Count == 0) { Notify("The battle could not begin."); ReturnToMap(false); return; }
            battlePartyId = party.id;
            Notify("Battle! Sink or board " + Describe(party) + ". Sail 120m away to escape.");
        }

        /// <summary>A sea battle off a port's harbour (bombarding its fort, or breaking a siege of it).</summary>
        public bool BeginPortBattle(ArchipelagoWorld.IslandSite site, IList<EncounterKind> kinds, int tier, Action won)
        {
            if (!Captain || !Live) return false;
            Vector2 mooring = BoatshipsTown.MooringPoint(site);
            Vector2 outward = (mooring - site.Center).sqrMagnitude > 0.01f ? (mooring - site.Center).normalized : Vector2.down;
            PlaceShip(KeepOnWater(mooring + outward * 24f), site.Center);
            EnterLocal(TravelMode.Battle, site, true);
            battleIds.AddRange(director.SpawnBattle(kinds, Mathf.Clamp(tier, 1, 5), 26f));
            portBattleWon = won;
            return true;
        }

        /// <summary>Editor play-validation helper: spawns a pirate beside the flagship and starts the battle.</summary>
        public void BeginTestBattle()
        {
            if (!Live || !Captain) return;
            if (Mode == TravelMode.Port && docking.IsDocked) docking.Undock();
            if (Mode != TravelMode.Map) ReturnToMap(false);
            var pirate = new MapParty { id = "party_" + state.serial++, name = "Test Raider", faction = MapFaction.Pirate,
                tier = 1, position = state.position + Vector2.up * 5f, speed = 15f, destination = state.lastPort };
            state.parties.Add(pirate);
            EnterBattle(pirate);
        }

        /// <summary>Editor play-validation helper: walks ashore into the town of the port the flagship is docked at.</summary>
        public bool VisitTownForTesting()
        {
            if (!Live || !docking.IsDocked) return false;
            EnterTown(docking.DockedPort);
            return Mode == TravelMode.Town;
        }

        // ───────────────────────────── Moving between local places ─────────────────────────────

        /// <summary>Town → Port: the player walked back aboard and the ship is docked at the pier.</summary>
        private void WalkToHarbour()
        {
            ExitFirstPerson();
            SwitchMode(TravelMode.Port);
        }

        /// <summary>Battle or Island → Port: the flagship was recovered at a port (e.g. from the campaign menu).</summary>
        private void RecoveredAtPort()
        {
            battleIds.Clear(); battlePartyId = null; raidBattle = false;
            SwitchMode(TravelMode.Port);
        }

        /// <summary>The sinking flagship is towed into the nearest port.</summary>
        private void TowToPort()
        {
            Vector3 from = ship != null ? ship.position : new Vector3(state.position.x, 0f, state.position.y);
            if (!world.TryNearestIslandOfKind(from, IslandKind.PortSite, out ArchipelagoWorld.IslandSite port)) return;
            director.DismissUnresolved();
            battleIds.Clear(); battlePartyId = null;
            PlaceShip(Coast(port, new Vector2(from.x, from.z), 6f), port.Center);
            EnterLocal(TravelMode.Port, port, true);
            if (!docking.IsDocked) docking.Dock();
            Notify("Your crew limped the stricken ship into " + BoatshipsNames.Island(port) + ". Repair her at the harbor.");
            if (!docking.IsDocked) ReturnToMap(false);
        }

        public void AbandonShip() { if (ShowAbandonShip) TowToPort(); }

        private void WinBattle()
        {
            battleWon = true;
            Action won = portBattleWon;
            portBattleWon = null;
            won?.Invoke();
            MapParty party = FindParty(battlePartyId);
            if (party != null)
            {
                MapFaction beaten = party.faction;
                PartyDefeated?.Invoke(party);
                state.parties.Remove(party);
                if (beaten == MapFaction.Pirate)
                    economy.TryCampaignChange(progress => { progress.navyReputation += 3; progress.merchantReputation += 2; });
            }
            if (raidBattle) state.raids.Add(new MapRaid { cell = raidCell, hour = state.hours });
            string gunnery = character.AddExperience(CharacterSkill.Gunnery, 25);
            string leadership = character.AddExperience(CharacterSkill.Leadership, 10);
            Notify("Victory! Collect the floating cargo, then return to the World Map." +
                (gunnery != null ? " " + gunnery : "") + (leadership != null ? " " + leadership : ""));
            BattleWon?.Invoke(party, raidBattle);
            Save();
        }

        // ───────────────────────────── Back to the map ─────────────────────────────

        public bool CanLeaveLocal(out string reason)
        {
            reason = null;
            if (Mode == TravelMode.Map) return false;
            if (Mode == TravelMode.Port) { reason = "Use Depart in the harbor menu."; return false; }
            if (Mode == TravelMode.Town || Mode == TravelMode.CrewBattle) return false;
            if (flooding != null && flooding.IsSinking) { reason = "Your ship is sinking!"; return false; }
            director.NearestEnemy(out EncounterRecord record, out float distance);
            if (record != null && distance < LeaveDistance)
            {
                reason = "Enemy " + distance.ToString("0") + "m away — sink them or sail " + LeaveDistance.ToString("0") + "m clear.";
                return false;
            }
            return true;
        }

        public void LeaveLocal()
        {
            if (!CanLeaveLocal(out string reason)) { Notify(reason); return; }
            bool exploring = Mode == TravelMode.Island && hasLocalIsland;
            ArchipelagoWorld.IslandSite site = localIsland;
            ReturnToMap(false);
            // Leaving a coast goes one step up, to the island's menu, as leaving a town's streets does.
            if (exploring && Mode == TravelMode.Map) IslandMenu(site, null);
        }

        /// <summary>Leaves a first-person town visit or assault for the world map.</summary>
        public void LeaveTown() { if (Mode == TravelMode.Town) ReturnToMap(false); }

        public string LocalStatus
        {
            get
            {
                if (Mode == TravelMode.Map) return "";
                string place = hasLocalIsland ? BoatshipsNames.Island(localIsland) : "Open sea";
                if (Mode == TravelMode.Battle)
                {
                    int remaining = battleIds.Count > 0 ? director.RemainingHostiles(battleIds) : 0;
                    if (remaining == 0) return "Battle won — " + place;
                    director.NearestEnemy(out EncounterRecord nearest, out _);
                    int company = economy.CompanySize;
                    return "Battle — " + remaining + " enemy vessel(s) remaining" +
                        (nearest != null && nearest.crewMax > 0 ? "   Nearest crew " + nearest.crew + "/" + nearest.crewMax : "") +
                        (company > 0 ? "   Company " + director.CompanyEngaged + "/" + company + " engaged — orders: " +
                            director.Orders + " [O]" : "");
                }
                return place;
            }
        }

        /// <summary>Any local mode → Map. A battle left with enemies still afloat counts as an escape; the flagship's
        /// position in the 3D world becomes the party's position on the map.</summary>
        private void ReturnToMap(bool fromPort)
        {
            ClearResume();
            ExitFirstPerson();
            bool fled = Mode == TravelMode.Battle && !battleWon && battleIds.Count > 0 && director.RemainingHostiles(battleIds) > 0;
            director.DismissUnresolved();
            MapParty party = FindParty(battlePartyId);
            if (fled && party != null)
            {
                party.cooldown = 25f;
                Vector2 away = party.position - state.position;
                party.position = KeepOnWater(party.position + (away.sqrMagnitude > 0.01f ? away.normalized : Vector2.up) * 15f);
                Notify("You escaped from " + Describe(party) + ".");
            }
            // Survivors nobody went back for are lost once you sail away.
            foreach (string id in battleIds) economy.LeaveSurvivors(id);
            battleIds.Clear(); battlePartyId = null; battleWon = false; raidBattle = false; prisonersOffered = false;
            portBattleWon = null;
            if (pendingPrizes.Count > 0)
            {
                pendingPrizes.Clear();
                Notify("Your prizes follow under prize crews. Give them orders from Company (Fleet, L) or at any port.");
            }
            if (ship != null) state.position = KeepOnWater(new Vector2(ship.position.x, ship.position.z));
            Vector3 forward = ship != null ? ship.forward : Vector3.forward;
            if (new Vector2(forward.x, forward.z).sqrMagnitude > 0.01f) state.heading = new Vector2(forward.x, forward.z).normalized;
            state.hasTarget = false; state.interceptId = null;
            SwitchMode(TravelMode.Map);
            if (fromPort && hasLocalIsland) Notify("You set sail from " + BoatshipsNames.Island(localIsland) + ".");
            hasLocalIsland = false;
            Save();
        }
    }
}
