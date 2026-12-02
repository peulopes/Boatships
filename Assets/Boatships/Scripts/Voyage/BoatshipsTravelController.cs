using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Boatships
{
    /// <summary>Map = strategic world map (Bannerlord-style). The other modes are the local 3D scene.</summary>
    /// <summary>Town = walking the port in first person. CrewBattle = first-person fight aboard an AI employer.</summary>
    public enum TravelMode { Map, Port, Island, Battle, Town, CrewBattle }
    public enum MapFaction { Merchant, Navy, Pirate }
    public enum MapJobKind { None, Crew, Passage }

    [Serializable]
    public sealed class MapParty
    {
        public string id;
        public string name;
        public MapFaction faction;
        public int tier = 1;
        public Vector2 position;
        public Vector2 heading = Vector2.up;
        public Vector2Int destination;
        public float speed = 16f;
        public float cooldown;
        public bool employer;
        /// <summary>A war fleet sent to besiege one of the player's cities (it parks there once it arrives).</summary>
        public bool siegeFleet;
        public Vector2Int siegeTarget;
        /// <summary>A named sea lord's fleet (see BoatshipsRealm). Lords sail with a man-o'-war.</summary>
        public string lordId;
        /// <summary>Named captain shown when hailing her (lords, bounty targets, escorted merchants).</summary>
        public string captain;
        /// <summary>The request (quest) this party belongs to, if any.</summary>
        public string questId;
        [NonSerialized] public bool chasing;
    }

    [Serializable]
    public sealed class MapJob
    {
        public MapJobKind kind;
        public MapFaction employer;
        public string ship;
        public string role;
        public CharacterSkill skill;
        public Vector2Int origin;
        public Vector2Int destination;
        public int pay;
        public string partyId;
    }

    [Serializable]
    public sealed class MapRaid
    {
        public Vector2Int cell;
        public float hour;
    }

    [Serializable]
    public sealed class WorldMapState
    {
        public int version = 1;
        public Vector2 position;
        public Vector2 heading = Vector2.up;
        public float hours = 8f;
        public bool hasTarget;
        public Vector2 target;
        public bool targetIsIsland;
        public Vector2Int targetIsland;
        public string interceptId;
        public Vector2Int lastPort;
        public bool starving;
        public int serial;
        public MapJob job = new MapJob();
        public List<MapParty> parties = new List<MapParty>();
        public List<MapRaid> raids = new List<MapRaid>();
    }

    public struct JobOffer
    {
        public MapFaction Employer;
        public string Ship;
        public string Role;
        public CharacterSkill Skill;
        public ArchipelagoWorld.IslandSite Destination;
        public int Pay;
        public float Days;
        public string Risk;
    }

    public struct PassageOffer
    {
        public ArchipelagoWorld.IslandSite Destination;
        public int Cost;
        public float Days;
    }

    /// <summary>Owns the travel loop: world-map movement, AI parties, jobs aboard AI ships, encounters,
    /// and the transitions into the local 3D scene (harbor, island coast, battle) and back.</summary>
    [DefaultExecutionOrder(900)]
    public sealed partial class BoatshipsTravelController : MonoBehaviour
    {
        public const float HoursPerSecond = 1.2f;
        public const float BaseSpeed = 20f;
        public const float LeaveDistance = 120f;
        private const float ContactDistance = 7f;
        private const float ArrivalMargin = 11f;
        private const float RaidCooldownHours = 24f * 5f;

        private static readonly string[] RoleNames = { "Deckhand", "Lookout", "Gunner's mate", "Marine", "Purser", "Bosun" };
        private static readonly CharacterSkill[] RoleSkills = { CharacterSkill.Sailing, CharacterSkill.Sailing,
            CharacterSkill.Gunnery, CharacterSkill.Fighting, CharacterSkill.Trade, CharacterSkill.Leadership };
        private static readonly float[] StepAngles = { 0f, 30f, -30f, 60f, -60f, 90f, -90f, 125f, -125f };

        [SerializeField] private ArchipelagoWorld world;
        [SerializeField] private PortEconomy economy;
        [SerializeField] private PortDocking docking;
        [SerializeField] private BoatshipsEncounterDirector director;
        [SerializeField] private BoatshipsSaveCoordinator saves;
        [SerializeField] private BoatshipsCharacter character;
        [SerializeField] private BoatshipsCampaignHUD hud;
        [SerializeField] private Transform ship;
        [SerializeField] private ShipArcadeController movement;
        [SerializeField] private WeaponGroupCombat weapons;
        [SerializeField] private ShipFlooding flooding;
        [SerializeField] private OceanWaves ocean;
        private BoatshipsWorldMapView view;
        private Rigidbody body;

        private WorldMapState state;
        private int loadedSeed = int.MinValue;
        private int cachedSeed = int.MinValue;
        private readonly List<ArchipelagoWorld.IslandSite> ports = new List<ArchipelagoWorld.IslandSite>();
        private readonly List<ArchipelagoWorld.IslandSite> islands = new List<ArchipelagoWorld.IslandSite>();
        private readonly List<string> battleIds = new List<string>();
        private readonly List<string> pendingPrizes = new List<string>();
        private string battlePartyId;
        private bool battleWon;
        private bool raidBattle;
        private Vector2Int raidCell;
        private ArchipelagoWorld.IslandSite localIsland;
        private bool hasLocalIsland;
        private bool mapPresentation;
        private bool presentationApplied;
        private readonly List<CameraState> cameras = new List<CameraState>();
        private float saveTimer;
        private float spawnTimer;
        private float messageUntil;
        private string welcomeMessage;
        private bool staleEncountersCleared;
        private readonly System.Random random = new System.Random();
        private bool OverlayOpen => hud != null && hud.BlockingOverlayOpen;

        private struct CameraState
        {
            public Camera Camera;
            public int Mask;
            public CameraClearFlags Flags;
            public Color Color;
            public bool PostProcessing;
            public bool HasCameraData;
        }

        public TravelMode Mode { get; private set; } = TravelMode.Map;
        public bool Live => state != null && character != null && character.HasCharacter && saves != null && saves.IsReady;
        public bool Paused { get; set; }
        public float TimeSpeed { get; set; } = 1f;
        public string Message { get; private set; } = "";
        public bool HasMessage => Time.unscaledTime < messageUntil && !string.IsNullOrEmpty(Message);
        public Vector2 Position => state != null ? state.position : Vector2.zero;
        public Vector2 Heading => state != null ? state.heading : Vector2.up;
        public bool HasTarget => state != null && (state.hasTarget || !string.IsNullOrEmpty(state.interceptId));
        public Vector2 Target
        {
            get
            {
                if (state == null) return Vector2.zero;
                MapParty chased = FindParty(state.interceptId);
                return chased != null ? chased.position : state.target;
            }
        }
        public IReadOnlyList<MapParty> Parties => state != null ? (IReadOnlyList<MapParty>)state.parties : Array.Empty<MapParty>();
        public bool OnJob => state != null && state.job != null && state.job.kind != MapJobKind.None;
        public bool Captain => character != null && character.OwnsShip && !OnJob;
        public bool CanCommand => Live && Mode == TravelMode.Map && Captain;
        public int Day => state != null ? Mathf.FloorToInt(state.hours / 24f) + 1 : 1;
        public int Hour => state != null ? Mathf.FloorToInt(state.hours % 24f) : 8;
        public float SightRadius => character != null ? character.SightRadius : 120f;
        public bool ShowAbandonShip => Mode != TravelMode.Map && Mode != TravelMode.Port && flooding != null && flooding.IsSinking;
        public BoatshipsCharacter Character => character;
        public PortEconomy Economy => economy;
        public ArchipelagoWorld World => world;

        public void Configure(ArchipelagoWorld map, PortEconomy account, PortDocking port, BoatshipsEncounterDirector encounters,
            BoatshipsSaveCoordinator checkpoints, BoatshipsCharacter captain, BoatshipsCampaignHUD campaignHud,
            Transform flagship, ShipArcadeController controller, WeaponGroupCombat guns, ShipFlooding flood, OceanWaves waves)
        {
            world = map; economy = account; docking = port; director = encounters; saves = checkpoints;
            character = captain; hud = campaignHud; ship = flagship; movement = controller; weapons = guns;
            flooding = flood; ocean = waves;
            if (director != null) director.PrizeTaken += OnPrizeTaken;
            if (director != null) director.CompanyShipLost += Notify;
            if (hud != null) hud.CompanyHandler = () => CompanyMenu(null);
        }

        public void BindView(BoatshipsWorldMapView mapView) => view = mapView;

        public void BindFirstPerson(BoatshipsFirstPerson firstPerson, BoatshipsTown portTown, BoatshipsCrewBattle crewFight)
        { fps = firstPerson; town = portTown; crewBattle = crewFight; }

        public void BindInventory(BoatshipsInventory items) => inventory = items;
        public void BindConquest(BoatshipsConquest wars) => conquest = wars;
        private BoatshipsConquest conquest;
        private Action portBattleWon;

        // ── Hooks for the realm layer (renown, sea lords, requests, treasure maps: see BoatshipsRealm) ──
        /// <summary>A battle against a map party was won; raised before the party is removed from the map.</summary>
        public event Action<MapParty> PartyDefeated;
        /// <summary>Any battle was won: the beaten party (or null), and whether it was a raid on a pirate haven.</summary>
        public event Action<MapParty, bool> BattleWon;
        /// <summary>Decides whether a party is hostile to the captain (true or false), or null for the usual rules.</summary>
        public Func<MapParty, bool?> HostilityOverride;
        /// <summary>The ships a party fields in battle, or null for its usual fleet.</summary>
        public Func<MapParty, List<EncounterKind>> FleetOverride;
        /// <summary>A party reached its destination. Return true if handled (it is then not sent on elsewhere).</summary>
        public Func<MapParty, ArchipelagoWorld.IslandSite, bool> ArrivalHandler;
        /// <summary>Extra options for a port's town menu and for an island's menu (site, options, back).</summary>
        public Action<ArchipelagoWorld.IslandSite, List<MapMenuOption>, Action> TownOptions, IslandOptions;
        /// <summary>Extra shipwright services for a captain with a ship (regional vessel commissions).</summary>
        public Action<ArchipelagoWorld.IslandSite, List<MapMenuOption>, Action> ShipwrightOptions;
        public IReadOnlyList<ArchipelagoWorld.IslandSite> PortSites => ports;
        public IReadOnlyList<ArchipelagoWorld.IslandSite> IslandSites => islands;
        public BoatshipsWorldMapView View => view;

        /// <summary>Puts a new party on the map off a site's coast, bound for a destination. Returns it, or null.</summary>
        public MapParty SpawnPartyAt(MapFaction faction, int tier, ArchipelagoWorld.IslandSite origin, Vector2Int destination, string name = null)
        {
            if (state == null) return null;
            float angle = (float)random.NextDouble() * Mathf.PI * 2f;
            Vector2 position = Coast(origin, origin.Center + new Vector2(Mathf.Sin(angle), Mathf.Cos(angle)) * 50f, 8f);
            var party = new MapParty
            {
                id = "party_" + state.serial++, name = name ?? BoatshipsNames.Ship(random), faction = faction,
                tier = Mathf.Clamp(tier, 1, 5), position = position, speed = SpeedOf(faction, tier), destination = destination
            };
            state.parties.Add(party);
            return party;
        }

        public MapParty Party(string id) => FindParty(id);
        public TravelMode CurrentMode => Mode;
        public bool HasParty(string id) => FindParty(id) != null;
        public void RemoveParty(string id) { MapParty party = FindParty(id); if (party != null) state.parties.Remove(party); }
        public float Hours => state != null ? state.hours : 0f;


        /// <summary>Sends a war fleet of a faction to besiege a city. Returns its party id.</summary>
        public string SpawnSiegeFleet(MapFaction faction, Vector2Int target, int tier)
        {
            if (state == null || !world.TryGetIsland(target, out ArchipelagoWorld.IslandSite city)) return null;
            ArchipelagoWorld.IslandSite origin = city;
            float best = float.MaxValue;
            int portFaction = BoatshipsConquest.PortFactionOf(faction);
            foreach (ArchipelagoWorld.IslandSite port in ports)
            {
                if (port.Cell == target || BoatshipsFactions.OfPort(port.Cell) != portFaction || (conquest != null && conquest.Owns(port.Cell))) continue;
                float d = (port.Center - city.Center).sqrMagnitude;
                if (d < best) { best = d; origin = port; }
            }
            Vector2 start = Coast(origin, city.Center, 10f);
            if (origin.Cell == city.Cell) start = Coast(city, city.Center + Vector2.up * 200f, 120f);
            var party = new MapParty
            {
                id = "party_" + state.serial++, name = BoatshipsNames.Ship(random), faction = faction,
                tier = Mathf.Clamp(tier, 2, 5), position = start, speed = SpeedOf(faction, tier) * 0.9f,
                destination = target, siegeFleet = true, siegeTarget = target
            };
            state.parties.Add(party);
            return party.id;
        }

        /// <summary>The ships a party fields in battle.</summary>
        public List<EncounterKind> FleetOf(MapFaction faction, int tier)
        {
            var kinds = new List<EncounterKind>();
            if (faction == MapFaction.Merchant) { kinds.Add(EncounterKind.Brig); if (tier >= 3) kinds.Add(EncounterKind.Brig); }
            else if (faction == MapFaction.Navy) { kinds.Add(EncounterKind.Patrol); if (tier >= 3) kinds.Add(EncounterKind.Patrol); }
            else { kinds.Add(tier <= 2 ? EncounterKind.Raider : EncounterKind.Brig); if (tier >= 3) kinds.Add(EncounterKind.Raider); }
            if (tier >= 5) kinds.Add(EncounterKind.Patrol);
            return kinds;
        }
        private BoatshipsInventory inventory;
        public BoatshipsInventory Inventory => inventory;

        /// <summary>Sea battles of the player's own ship are fought in first person on deck.</summary>
        public void BindShipBattle(BoatshipsShipBattle battle) => shipBattle = battle;
        private BoatshipsShipBattle shipBattle;
        public void BindIslandExpedition(BoatshipsIslandExpedition expedition) => islandExpedition = expedition;
        private BoatshipsIslandExpedition islandExpedition;

        public bool FirstPersonActive => fps != null && fps.Active;

        private BoatshipsFirstPerson fps;
        private BoatshipsTown town;
        private BoatshipsTown activeTown;
        private BoatshipsCrewBattle crewBattle;
        private ArchipelagoWorld.IslandSite townSite;
        private readonly List<Renderer> hiddenRenderers = new List<Renderer>();
        private readonly List<Collider> hiddenColliders = new List<Collider>();
        private bool flagshipHidden;


        private void Awake() { if (ship != null) body = ship.GetComponent<Rigidbody>(); }
        private void OnEnable() { BoatshipsSaveCoordinator.CheckpointCapturing += Save; }
        private void OnDisable() { BoatshipsSaveCoordinator.CheckpointCapturing -= Save; }

        // ───────────────────────────── Main loop ─────────────────────────────

        private void Update()
        {
            if (world == null || character == null || saves == null || view == null) return;
            if (body == null && ship != null) body = ship.GetComponent<Rigidbody>();
            CacheIslands();
            if (!character.HasCharacter || !saves.IsReady || economy.ActiveSeed != world.Seed)
            {
                if (Mode == TravelMode.Map) SetMapPresentation(true);
                return;
            }
            if (loadedSeed != world.Seed) Load();
            if (state == null) return;
            // The company fights only in the captain's own battles (not on the map, nor aboard an employer's ship).
            director.CompanyMayEngage = Captain && (Mode == TravelMode.Battle || Mode == TravelMode.Island);

            if (!staleEncountersCleared && director.IsReady)
            {
                // Waves left over from the old free-sailing mode would otherwise linger at sea.
                staleEncountersCleared = true;
                if (Mode == TravelMode.Map) director.DismissUnresolved();
            }
            if (welcomeMessage != null && !view.MenuOpen && !OverlayOpen)
            {
                string text = welcomeMessage;
                welcomeMessage = null;
                if (world.TryGetIsland(state.lastPort, out ArchipelagoWorld.IslandSite home)) TownMenu(home, text);
            }

            UpdateMode();
        }

        private void Simulate(float deltaTime)
        {
            float scaled = deltaTime * Mathf.Clamp(TimeSpeed, 0.25f, 4f);
            int dayBefore = Day;
            state.hours += scaled * HoursPerSecond;
            if (Day != dayBefore) DailyUpkeep();
            spawnTimer -= scaled;
            if (spawnTimer <= 0f) { spawnTimer = 6f; MaintainPopulation(false); }
            UpdateParties(scaled);
            if (view.MenuOpen || Mode != TravelMode.Map) return;
            MovePlayer(scaled);
            if (view.MenuOpen || Mode != TravelMode.Map) return;
            CheckContacts();
            saveTimer += deltaTime;
            if (saveTimer > 20f) { saveTimer = 0f; Save(); }
        }

        // ───────────────────────────── Persistence ─────────────────────────────

        private void Load()
        {
            loadedSeed = world.Seed;
            state = null;
            string path = SavePath(loadedSeed);
            if (BoatshipsSaveStore.Exists(path))
            {
                try
                {
                    WorldMapState loaded = JsonUtility.FromJson<WorldMapState>(BoatshipsSaveStore.Read(path));
                    if (loaded == null || loaded.version != 1) throw new InvalidDataException("Unsupported world map version.");
                    if (loaded.job == null) loaded.job = new MapJob();
                    if (loaded.parties == null) loaded.parties = new List<MapParty>();
                    if (loaded.raids == null) loaded.raids = new List<MapRaid>();
                    state = loaded;
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("Boatships world map state could not be loaded, starting at the home port: " + ex.Message, this);
                }
            }
            SwitchMode(TravelMode.Map);
            if (state == null) InitializeState();
            else
            {
                state.position = KeepOnWater(state.position);
                if (OnJob && FindParty(state.job.partyId) == null) state.job = new MapJob();
            }
            director.DismissUnresolved();
            SyncShipToParty();
            character.ApplyShipColors();
        }

        private void InitializeState()
        {
            state = new WorldMapState();
            ArchipelagoWorld.IslandSite home = ChooseHomePort();
            character.AssignHomePort(home.Cell);
            state.lastPort = home.Cell;
            state.position = Coast(home, home.Center + Vector2.down * 100f, 8f);
            state.heading = (home.Center - state.position).normalized;
            for (int i = 0; i < 14; i++) MaintainPopulation(true);
            Vector2Int cell = home.Cell;
            economy.TryCampaignChange(progress => { if (!progress.discovered.Contains(cell)) progress.discovered.Add(cell); });
            welcomeMessage = character.Name + " the " + CharacterBackgrounds.Get(character.Profile.background).Title +
                " — your story begins here, in " + BoatshipsNames.Island(home) + ". " +
                (character.OwnsShip ? "Your ship waits in the harbor. Click the sea or an island on the map to set a course." :
                "You have no ship. Find work aboard a vessel in the tavern, or book passage to another port.");
            Save();
        }

        private ArchipelagoWorld.IslandSite ChooseHomePort()
        {
            CharacterProfile profile = character.Profile;
            if (profile.homePortAssigned && world.TryGetIsland(profile.homePort, out ArchipelagoWorld.IslandSite saved) &&
                saved.Kind == IslandKind.PortSite) return saved;
            ArchipelagoWorld.IslandSite best = default;
            float bestScore = float.MaxValue;
            foreach (ArchipelagoWorld.IslandSite port in ports)
            {
                float score = HomePortScore(port, (int)profile.home);
                if (score >= bestScore) continue;
                bestScore = score; best = port;
            }
            return best;
        }

        public void Save()
        {
            if (state == null || world == null || loadedSeed != world.Seed || !BoatshipsSaveStore.Enabled) return;
            try { BoatshipsSaveStore.Write(SavePath(loadedSeed), JsonUtility.ToJson(state)); }
            catch (Exception ex) { Debug.LogWarning("Boatships world map save failed: " + ex.Message, this); }
        }

        private static string SavePath(int seed) =>
            Path.Combine(Application.persistentDataPath, "boatships_worldmap_v1_" + seed + ".json");

        private void CacheIslands()
        {
            if (cachedSeed == world.Seed && islands.Count > 0) return;
            cachedSeed = world.Seed;
            ports.Clear(); islands.Clear();
            foreach (ArchipelagoWorld.IslandSite site in world.Islands)
            {
                islands.Add(site);
                if (site.Kind == IslandKind.PortSite) ports.Add(site);
            }
            // Dictionary order is not guaranteed; keep jobs and spawns deterministic.
            Comparison<ArchipelagoWorld.IslandSite> order = (a, b) =>
                a.Cell.x != b.Cell.x ? a.Cell.x.CompareTo(b.Cell.x) : a.Cell.y.CompareTo(b.Cell.y);
            ports.Sort(order); islands.Sort(order);
        }

        // ───────────────────────────── Presentation ─────────────────────────────


        private void SyncShipToParty()
        {
            if (ship == null || state == null) return;
            Vector3 position = new Vector3(state.position.x, ship.position.y, state.position.y);
            Quaternion rotation = state.heading.sqrMagnitude > 0.001f ?
                Quaternion.Euler(0f, Mathf.Atan2(state.heading.x, state.heading.y) * Mathf.Rad2Deg, 0f) : ship.rotation;
            if (body != null) { body.position = position; body.rotation = rotation; }
            ship.SetPositionAndRotation(position, rotation);
        }

        private void PlaceShip(Vector2 point, Vector2 lookAt)
        {
            state.position = point;
            Vector2 forward = lookAt - point;
            if (forward.sqrMagnitude > 0.01f) state.heading = forward.normalized;
            float y = ocean != null ? ocean.SampleHeight(point.x, point.y, Time.time) + 0.55f : ship.position.y;
            Vector3 position = new Vector3(point.x, y, point.y);
            Quaternion rotation = Quaternion.Euler(0f, Mathf.Atan2(state.heading.x, state.heading.y) * Mathf.Rad2Deg, 0f);
            if (body != null) { body.position = position; body.rotation = rotation; }
            ship.SetPositionAndRotation(position, rotation);
        }

        public void Notify(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            Message = text;
            messageUntil = Time.unscaledTime + 6f;
        }

        // ───────────────────────────── Movement ─────────────────────────────

        private float PlayerSpeed
        {
            get
            {
                float speed = BaseSpeed * character.MapSpeedMultiplier * (1f + economy.Campaign.sailLevel * 0.1f) *
                    (inventory != null && inventory.Ready ? inventory.SpeedFactor : 1f);
                return state.starving ? speed * 0.6f : speed;
            }
        }

        private void MovePlayer(float deltaTime)
        {
            if (OnJob)
            {
                MapParty employer = FindParty(state.job.partyId);
                if (employer == null) { state.job = new MapJob(); return; }
                state.position = employer.position;
                state.heading = employer.heading;
                return;
            }
            if (!character.OwnsShip) return;
            Vector2 goal;
            if (!string.IsNullOrEmpty(state.interceptId))
            {
                MapParty chased = FindParty(state.interceptId);
                if (chased == null || !IsVisible(chased)) { state.interceptId = null; Notify("You lost sight of them."); return; }
                goal = chased.position;
            }
            else if (state.hasTarget) goal = state.target;
            else return;

            state.position = Step(state.position, goal, PlayerSpeed * deltaTime, out Vector2 heading);
            state.heading = heading;
            if (!string.IsNullOrEmpty(state.interceptId)) return;
            if (state.targetIsIsland && world.TryGetIsland(state.targetIsland, out ArchipelagoWorld.IslandSite site))
            {
                if (Vector2.Distance(state.position, site.Center) <= site.Radius * 0.78f + ArrivalMargin) Arrive(site, null);
            }
            else if (Vector2.Distance(state.position, goal) < 1.5f) state.hasTarget = false;
        }

        /// <summary>Moves toward a goal, sliding around island coastlines.</summary>
        private Vector2 Step(Vector2 position, Vector2 goal, float step, out Vector2 heading)
        {
            // With the continent in the way, make for the nearest strait first.
            goal = world.RouteGoal(position, goal);
            Vector2 toGoal = goal - position;
            float distance = toGoal.magnitude;
            heading = distance > 0.001f ? toGoal / distance : Vector2.up;
            if (distance < 0.001f || step <= 0f) return position;
            step = Mathf.Min(step, distance);
            foreach (float angle in StepAngles)
            {
                Vector2 direction = Rotate(heading, angle);
                Vector2 candidate = position + direction * step;
                if ((KeepOnWater(candidate) - candidate).sqrMagnitude < 0.0004f)
                {
                    heading = direction;
                    return candidate;
                }
            }
            return KeepOnWater(position + heading * step);
        }

        private static Vector2 Rotate(Vector2 v, float degrees)
        {
            float r = degrees * Mathf.Deg2Rad;
            float c = Mathf.Cos(r), s = Mathf.Sin(r);
            return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
        }

        private Vector2 KeepOnWater(Vector2 point)
        {
            Vector3 kept = world.KeepOnWater(new Vector3(point.x, 0f, point.y), 4f);
            return new Vector2(kept.x, kept.z);
        }

        private Vector2 Coast(ArchipelagoWorld.IslandSite site, Vector2 from, float extra)
        {
            if (world.IsGlobe && site.Mainland) return HarbourBerth(site, from, extra);
            Vector2 direction = from - site.Center;
            if (direction.sqrMagnitude < 0.01f) direction = Vector2.down;
            return KeepOnWater(site.Center + direction.normalized * (site.Radius * 0.78f + extra));
        }

        public bool AtIsland(out ArchipelagoWorld.IslandSite site)
        {
            site = default;
            if (state == null || !world.TryNearestIsland(new Vector3(state.position.x, 0f, state.position.y), out site)) return false;
            return Vector2.Distance(site.Center, state.position) <= site.Radius * 0.78f + ArrivalMargin + 3f;
        }

        private bool PlayerSafe() => !OnJob && AtIsland(out ArchipelagoWorld.IslandSite site) && site.Kind == IslandKind.PortSite;

        public bool IsVisible(MapParty party) =>
            party.employer || (party.position - state.position).sqrMagnitude <= SightRadius * SightRadius;

        // ───────────────────────────── Commands from the map ─────────────────────────────

        public void SetCourse(Vector2 point)
        {
            if (!RequireCommand()) return;
            state.hasTarget = true; state.targetIsIsland = false; state.interceptId = null;
            state.target = KeepOnWater(point);
        }

        public void SetCourse(ArchipelagoWorld.IslandSite site)
        {
            if (!RequireCommand()) return;
            if (AtIsland(out ArchipelagoWorld.IslandSite current) && current.Cell == site.Cell) { Arrive(site, null); return; }
            state.hasTarget = true; state.targetIsIsland = true; state.targetIsland = site.Cell; state.interceptId = null;
            state.target = Landfall(site);
        }

        public void Intercept(MapParty party)
        {
            if (!RequireCommand() || party == null || party.employer) return;
            state.interceptId = party.id; state.hasTarget = false;
        }

        public void StopTravel()
        {
            if (state == null) return;
            state.hasTarget = false; state.interceptId = null;
        }

        private bool RequireCommand()
        {
            if (CanCommand) return true;
            if (OnJob) Notify("You are crew aboard the " + state.job.ship + ". You will be paid when she makes port.");
            else if (character != null && !character.OwnsShip) Notify("You have no ship. Find work or book passage in a port town.");
            return false;
        }

        /// <summary>Opens the menu of the island the party is currently moored at.</summary>
        public void OpenCurrentIslandMenu()
        {
            if (Live && Mode == TravelMode.Map && !OnJob && AtIsland(out ArchipelagoWorld.IslandSite site)) Arrive(site, null);
        }

        public bool CanEnter(ArchipelagoWorld.IslandSite site) =>
            Live && !OnJob && AtIsland(out ArchipelagoWorld.IslandSite current) && current.Cell == site.Cell;

        public float TravelDays(Vector2 to, float speed) =>
            Vector2.Distance(state != null ? state.position : Vector2.zero, to) / Mathf.Max(1f, speed) * HoursPerSecond / 24f;

        public float PlayerTravelDays(Vector2 to) => TravelDays(to, PlayerSpeed);

        // ───────────────────────────── AI parties ─────────────────────────────

        private int CampaignTier() => Mathf.Clamp(1 + economy.Campaign.victories / 3, 1, 5);
        /// <summary>How dangerous the archipelago has grown (1–5), from the captain's victories.</summary>
        public int CampaignLevel => CampaignTier();

        private void MaintainPopulation(bool initial)
        {
            if (ports.Count == 0) return;
            ForgetDistantParties();
            int merchants = 0, navy = 0, pirates = 0;
            foreach (MapParty party in state.parties)
            {
                if (party.employer || !string.IsNullOrEmpty(party.lordId) || !string.IsNullOrEmpty(party.questId)) continue;
                if (party.faction == MapFaction.Merchant) merchants++;
                else if (party.faction == MapFaction.Navy) navy++;
                else pirates++;
            }
            int merchantTarget = Mathf.Clamp(ports.Count / 2 + 2, 3, 7);
            int navyTarget = Mathf.Clamp(ports.Count / 4 + 1, 2, 4);
            int pirateTarget = Mathf.Clamp(3 + CampaignTier() / 2, 3, 6);
            if (merchants < merchantTarget) SpawnParty(MapFaction.Merchant, initial);
            else if (pirates < pirateTarget) SpawnParty(MapFaction.Pirate, initial);
            else if (navy < navyTarget) SpawnParty(MapFaction.Navy, initial);
        }

        private void SpawnParty(MapFaction faction, bool initial)
        {
            for (int attempt = 0; attempt < 6; attempt++)
            {
                ArchipelagoWorld.IslandSite origin;
                if (faction == MapFaction.Pirate)
                {
                    List<ArchipelagoWorld.IslandSite> havens = islands.FindAll(site => site.Kind == IslandKind.PirateBaseSite && NearPlayer(site));
                    if (havens.Count == 0) havens = islands.FindAll(site => site.Kind != IslandKind.PortSite && NearPlayer(site));
                    if (havens.Count == 0) return;
                    origin = havens[random.Next(havens.Count)];
                }
                else
                {
                    // On the globe, ships put out only from harbours within reach of the flagship.
                    List<ArchipelagoWorld.IslandSite> near = world.IsGlobe ? ports.FindAll(NearPlayer) : ports;
                    List<ArchipelagoWorld.IslandSite> pool = faction == MapFaction.Navy ?
                        near.FindAll(site => BoatshipsFactions.OfPort(site.Cell) == 1) : near;
                    if (pool.Count == 0) pool = near;
                    if (pool.Count == 0) return;
                    origin = pool[random.Next(pool.Count)];
                }
                float angle = (float)random.NextDouble() * Mathf.PI * 2f;
                Vector2 position = Coast(origin, origin.Center + new Vector2(Mathf.Sin(angle), Mathf.Cos(angle)) * 50f, 8f);
                float minimum = faction == MapFaction.Pirate ? 160f : initial ? 30f : 110f;
                if ((position - state.position).sqrMagnitude < minimum * minimum) continue;
                int tier = faction == MapFaction.Merchant ? 1 + random.Next(2) :
                    faction == MapFaction.Navy ? 2 + random.Next(3) :
                    Mathf.Clamp(CampaignTier() + random.Next(-1, 2), 1, 5);
                MapParty party = new MapParty
                {
                    id = "party_" + state.serial++,
                    name = BoatshipsNames.Ship(random),
                    faction = faction,
                    tier = tier,
                    position = position,
                    speed = SpeedOf(faction, tier) * Mathf.Lerp(0.92f, 1.06f, (float)random.NextDouble()),
                    destination = origin.Cell
                };
                Retarget(party);
                state.parties.Add(party);
                return;
            }
        }

        private static float SpeedOf(MapFaction faction, int tier) =>
            faction == MapFaction.Merchant ? 15f : faction == MapFaction.Navy ? 19f : 15.5f + tier * 1.3f;

        private void Retarget(MapParty party)
        {
            if (party.faction == MapFaction.Pirate)
            {
                List<ArchipelagoWorld.IslandSite> nearby = islands.FindAll(site =>
                    site.Cell != party.destination && (site.Center - party.position).sqrMagnitude < 260f * 260f);
                if (nearby.Count == 0) nearby = world.IsGlobe ? islands.FindAll(site => WithinReach(site, party.position)) : islands;
                if (nearby.Count > 0) party.destination = nearby[random.Next(nearby.Count)].Cell;
                return;
            }
            if (ports.Count < 2 || RetargetWithinReach(party)) return;
            Vector2Int current = party.destination;
            for (int i = 0; i < 6 && party.destination == current; i++)
                party.destination = ports[random.Next(ports.Count)].Cell;
        }

        private bool HostileToPlayer(MapParty party)
        {
            if (party.employer || state == null) return false;
            // Pirates prey on merchant and navy ships; the Navy hunts pirate ships.
            if (OnJob) return state.job.employer == MapFaction.Pirate ?
                party.faction == MapFaction.Navy : party.faction == MapFaction.Pirate;
            if (!character.OwnsShip) return false;
            bool? decided = HostilityOverride?.Invoke(party);
            if (decided.HasValue) return decided.Value;
            if (conquest != null && conquest.AtWarWith(party.faction)) return true;
            return party.faction == MapFaction.Pirate ||
                (party.faction == MapFaction.Navy && economy.Campaign.navyReputation <= -20);
        }

        private void UpdateParties(float deltaTime)
        {
            bool playerSafe = PlayerSafe();
            for (int i = state.parties.Count - 1; i >= 0; i--)
            {
                if (i >= state.parties.Count) continue;
                MapParty party = state.parties[i];
                party.cooldown = Mathf.Max(0f, party.cooldown - deltaTime);
                party.chasing = false;
                Vector2 goal;
                if (!playerSafe && party.cooldown <= 0f && HostileToPlayer(party))
                {
                    float detect = (party.faction == MapFaction.Pirate ? 78f : 70f) * (OnJob ? 1f : character.PirateDeterrence);
                    party.chasing = (party.position - state.position).sqrMagnitude < detect * detect;
                }
                if (party.chasing) goal = state.position;
                else
                {
                    if (!world.TryGetIsland(party.destination, out ArchipelagoWorld.IslandSite destination))
                    { Retarget(party); continue; }
                    goal = Landfall(destination);
                    if (Vector2.Distance(party.position, destination.Center) <= destination.Radius * 0.78f + ArrivalMargin)
                    {
                        if (ArrivalHandler != null && ArrivalHandler(party, destination)) continue;
                        if (party.siegeFleet)
                        {
                            // Blockading one of the player's cities: stay put and report in.
                            if (conquest != null) conquest.OnSiegeFleetArrived(party);
                            continue;
                        }
                        if (party.employer) { CompleteJob(party, destination); return; }
                        Retarget(party);
                        continue;
                    }
                }
                float speed = party.speed * (party.chasing ? 1.04f : 1f);
                party.position = Step(party.position, goal, speed * deltaTime, out Vector2 heading);
                party.heading = heading;
            }
        }

        private void CheckContacts()
        {
            bool playerSafe = PlayerSafe();
            foreach (MapParty party in state.parties)
            {
                if (party.employer || (party.position - state.position).sqrMagnitude > ContactDistance * ContactDistance) continue;
                if (state.interceptId == party.id) { HailMenu(party); return; }
                if (playerSafe || party.cooldown > 0f || !HostileToPlayer(party)) continue;
                if (OnJob) CrewBattleMenu(party); else ThreatMenu(party);
                return;
            }
        }

        private MapParty FindParty(string id)
        {
            if (state == null || string.IsNullOrEmpty(id)) return null;
            foreach (MapParty party in state.parties) if (party.id == id) return party;
            return null;
        }

        public static string Describe(MapParty party)
        {
            string type = party.faction == MapFaction.Merchant ? "merchant cog" :
                party.faction == MapFaction.Navy ? "navy cutter" : party.tier <= 2 ? "pirate raider" : "pirate brigantine";
            if (!string.IsNullOrEmpty(party.lordId))
                type = party.faction == MapFaction.Merchant ? "League flagship" : party.faction == MapFaction.Navy ? "navy flagship" : "pirate flagship";
            string named = "the " + type + " '" + party.name + "'";
            return string.IsNullOrEmpty(party.captain) ? named : named + " under " + party.captain;
        }

        public static string FactionName(MapFaction faction) =>
            faction == MapFaction.Merchant ? "Merchant League" : faction == MapFaction.Navy ? "Royal Navy" : "Pirates";

        // ───────────────────────────── Upkeep ─────────────────────────────

        private void DailyUpkeep()
        {
            if (!Captain) { state.starving = false; return; }
            // Prisoners are kept on short rations.
            int need = 1 + economy.Crew.Count / 4 + (economy.Prisoners.Count + 5) / 6;
            EnforcePrisonerCapacity("had no room below deck and were put over the side in a longboat");
            bool fed = economy.ConsumeRations(need);
            if (!fed && !state.starving) Notify("Your crew is out of rations! The ship slows. Buy rations at a port store.");
            state.starving = !fed;
        }

        public void CharacterSheet(Action back)
        {
            if (!character.HasCharacter) return;
            CharacterProfile profile = character.Profile;
            CampaignProgress progress = economy.Campaign;
            string text = CharacterBackgrounds.Get(profile.background).Title + " from the " +
                BoatshipsFactions.Name(profile.home) + "\n" +
                (character.OwnsShip ? "Captain of your own sloop" : OnJob ? "Crew aboard the " + state.job.ship : "No ship") +
                "   •   Voyages worked: " + profile.voyagesWorked + "\n\n";
            for (int i = 0; i < CharacterProfile.SkillCount; i++)
            {
                CharacterSkill skill = (CharacterSkill)i;
                int level = character.Skill(skill);
                text += skill + "  " + level + (level >= BoatshipsCharacter.MaxSkill ? "  (master)" :
                    "   xp " + character.SkillXp(skill) + "/" + BoatshipsCharacter.XpForNextLevel(level)) + "\n";
            }
            text += "\nReputation — Merchant League " + progress.merchantReputation + ", Royal Navy " +
                progress.navyReputation + ", Free Ports " + progress.freePortReputation + "\nRenown " + progress.reputation +
                "   Victories " + progress.victories + "   Captures " + progress.captures;
            view.ShowMenu(character.Name, text, new List<MapMenuOption> { new MapMenuOption("Close", back) });
        }

        private static int Hash(int seed, int x, int y, int z)
        {
            unchecked
            {
                uint h = (uint)seed ^ 0x27D4EB2Du;
                h = (h ^ (uint)x) * 0x85EBCA6Bu;
                h = (h ^ (uint)y) * 0xC2B2AE35u;
                h = (h ^ (uint)z) * 0x9E3779B1u;
                h ^= h >> 15;
                return (int)(h & 0x7FFFFFFF);
            }
        }

        private void OnDestroy()
        {
            if (director != null) { director.PrizeTaken -= OnPrizeTaken; director.CompanyShipLost -= Notify; }
            if (presentationApplied && mapPresentation) SetMapPresentation(false);
        }
    }
}
