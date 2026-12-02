using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Boatships
{
    /// <summary>Which shore finds have been taken, kept in its own save file like the realm's.</summary>
    [Serializable]
    public sealed class ShoreFindsState
    {
        public int version = 1;
        /// <summary>"x_y_index_cycle" for finds that come back, "x_y_kind_p" for those found once for good.</summary>
        public List<string> claimed = new List<string>();
    }

    /// <summary>Things to find and do ashore while exploring an island on foot: driftwood and flotsam on the beaches,
    /// forage inland, the odd castaway, old shrines on treasure isles, a guarded pirate cache on pirate havens, and
    /// the X of a treasure chart. Finds are props with hold-E interactions; most come back every few days.</summary>
    public sealed class BoatshipsShoreFinds : MonoBehaviour
    {
        private const float FindSpacing = 3f;
        private const float BeachLowest = 0.45f, BeachHighest = 1.4f;
        private const float InlandLowest = 1.5f, InlandHighest = 8f;
        /// <summary>Ground must not rise more than this over half a metre, so props stand on walkable land.</summary>
        private const float SteepestRise = 0.45f;
        private const float GuardLeash = 7f;
        private const int PlacementAttempts = 40;
        private static readonly string[] CastawayNames = { "Old Wren", "Silas Gull", "Mara Tide", "Jory Kemp", "Bess Rook", "Tam Shore" };
        private static readonly string[] CastawayRoles = { "Sailor", "Carpenter", "Gunner", "Fighter" };
        private static readonly string[] FlotsamCargo = { "fish", "fish", "grain", "rum", "cloth", "spices" };

        private sealed class Find
        {
            public ShoreFindKind Kind;
            public string Key;
            public bool Taken;
            public Vector3 Position;
            public GameObject Prop;
            public System.Random Random;
            public FpsInteractable Interaction;
        }

        private ArchipelagoWorld world;
        private PortEconomy economy;
        private BoatshipsInventory inventory;
        private BoatshipsRealm realm;
        private BoatshipsTravelController travel;
        private BoatshipsFirstPerson player;

        private ShoreFindsState state;
        private int loadedSeed = int.MinValue;
        private bool loadFailed;

        private ArchipelagoWorld.IslandSite island;
        private GameObject root;
        private readonly List<Find> finds = new List<Find>();
        private readonly List<ShoreFindKind> rolled = new List<ShoreFindKind>();
        private readonly List<Vector2> occupied = new List<Vector2>();
        private readonly List<BoatshipsGroundFighter> guards = new List<BoatshipsGroundFighter>();
        private bool setCombatMode;

        public bool Ready => state != null && world != null && loadedSeed == world.Seed;
        /// <summary>Finds still waiting on this island.</summary>
        public int Remaining
        {
            get { int count = 0; foreach (Find find in finds) if (!find.Taken) count++; return count; }
        }
        public bool GuardsAlive
        {
            get { foreach (BoatshipsGroundFighter guard in guards) if (guard != null && guard.Alive) return true; return false; }
        }

        public void Configure(ArchipelagoWorld map, PortEconomy account, BoatshipsInventory bag, BoatshipsRealm clan,
            BoatshipsTravelController controller, BoatshipsFirstPerson firstPerson)
        {
            world = map; economy = account; inventory = bag; realm = clan; travel = controller; player = firstPerson;
        }

        private void OnEnable() { BoatshipsSaveCoordinator.CheckpointCapturing += Save; }
        private void OnDisable() { BoatshipsSaveCoordinator.CheckpointCapturing -= Save; }
        private void OnDestroy() => Clear();

        private void Update()
        {
            if (world == null || !BoatshipsSaveStore.Enabled) return;
            if (loadedSeed != world.Seed) Load();
            if (state == null && !loadFailed) state = new ShoreFindsState();
        }

        // ───────────────────────────── Landing ─────────────────────────────

        /// <summary>Lays out this island's finds around the landing party. Call after the player is on the ground.</summary>
        public void Populate(ArchipelagoWorld.IslandSite site, Vector3 landing)
        {
            Clear();
            if (world == null || player == null) return;
            if (!Ready && world != null && loadedSeed != world.Seed) Load();
            if (state == null && !loadFailed) state = new ShoreFindsState();
            if (!Ready) return;
            island = site;
            root = new GameObject("Shore Finds");
            occupied.Add(new Vector2(landing.x, landing.z));
            int cycle = ShoreFindTable.Cycle(travel.Day);
            int baseSeed = Hash(world.Seed, site.Cell.x, site.Cell.y, cycle);
            ShoreFindTable.Roll(site.Kind, site.Biome, new System.Random(baseSeed), rolled);
            for (int i = 0; i < rolled.Count; i++)
            {
                ShoreFindKind kind = rolled[i];
                // Each find has its own dice, so taking one never moves the others.
                var random = new System.Random(Hash(baseSeed, i, (int)kind, 17));
                if (!TryPlace(ShoreFindTable.OnBeach(kind), random, out Vector2 spot)) continue;
                string key = ShoreFindTable.IsPermanent(kind)
                    ? site.Cell.x + "_" + site.Cell.y + "_" + kind + "_p"
                    : site.Cell.x + "_" + site.Cell.y + "_" + i + "_" + cycle;
                if (state.claimed.Contains(key)) continue;
                Spawn(new Find { Kind = kind, Key = key, Random = random, Position = OnGround(spot) });
            }
            if (realm != null && realm.HasChart(site.Cell))
            {
                var random = new System.Random(Hash(world.Seed, site.Cell.x, site.Cell.y, 991));
                if (TryPlace(false, random, out Vector2 spot)) SpawnChartedTreasure(OnGround(spot));
            }
            if (guards.Count > 0) { player.CombatMode = true; setCombatMode = true; }
        }

        /// <summary>Takes the finds away again (the party rows back, or leaves the island).</summary>
        public void Clear()
        {
            if (player != null)
            {
                foreach (Find find in finds) if (find.Interaction != null) player.RemoveInteractable(find.Interaction);
                if (setCombatMode) player.CombatMode = false;
            }
            setCombatMode = false;
            finds.Clear();
            guards.Clear();
            occupied.Clear();
            if (root != null) Destroy(root);
            root = null;
        }

        /// <summary>One line for the status bar: what is left to find here.</summary>
        public string Summary()
        {
            if (root == null) return "";
            if (GuardsAlive) return "Pirates guard a cache on this island!";
            int left = Remaining;
            return left == 0 ? "You have searched this island." : left + (left == 1 ? " thing" : " things") + " still to find ashore.";
        }

        // ───────────────────────────── Placement ─────────────────────────────

        private bool TryPlace(bool beach, System.Random random, out Vector2 spot)
        {
            float lowest = beach ? BeachLowest : InlandLowest, highest = beach ? BeachHighest : InlandHighest;
            for (int attempt = 0; attempt < PlacementAttempts; attempt++)
            {
                float angle = (float)random.NextDouble() * Mathf.PI * 2f;
                float distance = island.Radius * Mathf.Lerp(0.1f, 0.95f, (float)random.NextDouble());
                spot = island.Center + new Vector2(Mathf.Sin(angle), Mathf.Cos(angle)) * distance;
                float height = Ground(spot);
                if (height < lowest || height > highest || !Gentle(spot, height) || Crowded(spot)) continue;
                occupied.Add(spot);
                return true;
            }
            spot = Vector2.zero;
            return false;
        }

        private bool Gentle(Vector2 spot, float height) =>
            Mathf.Abs(Ground(spot + new Vector2(0.5f, 0f)) - height) < SteepestRise &&
            Mathf.Abs(Ground(spot + new Vector2(0f, 0.5f)) - height) < SteepestRise;

        private bool Crowded(Vector2 spot)
        {
            foreach (Vector2 other in occupied) if ((other - spot).sqrMagnitude < FindSpacing * FindSpacing) return true;
            return false;
        }

        private float Ground(Vector2 spot) => BoatshipsTown.Ground(island, world.Seed, spot);
        private Vector3 OnGround(Vector2 spot) => new Vector3(spot.x, Ground(spot), spot.y);

        // ───────────────────────────── Finds ─────────────────────────────

        private void Spawn(Find find)
        {
            find.Prop = new GameObject(find.Kind.ToString());
            find.Prop.transform.SetParent(root.transform, false);
            find.Prop.transform.SetPositionAndRotation(find.Position, Quaternion.Euler(0f, (float)find.Random.NextDouble() * 360f, 0f));
            string prompt;
            float hold;
            switch (find.Kind)
            {
                case ShoreFindKind.Driftwood: BuildDriftwood(find.Prop.transform); prompt = "Gather driftwood for planks"; hold = 1.5f; break;
                case ShoreFindKind.Flotsam: BuildCrate(find.Prop.transform); prompt = "Pry open the washed-up crate"; hold = 1.2f; break;
                case ShoreFindKind.Forage: BuildForage(find.Prop.transform); prompt = ShoreFindTable.ForagePrompt(island.Biome); hold = 1.8f; break;
                case ShoreFindKind.Castaway: BuildCastaway(find.Prop.transform, find.Random); prompt = "Talk to the castaway"; hold = 0f; break;
                case ShoreFindKind.Shrine: BuildShrine(find.Prop.transform); prompt = "Search the old shrine"; hold = 2.5f; break;
                default: BuildChest(find.Prop.transform); SpawnGuards(find.Position); prompt = "Break open the pirates' cache"; hold = 1.5f; break;
            }
            Find captured = find;
            find.Interaction = new FpsInteractable
            {
                Position = () => captured.Position,
                Prompt = prompt, Radius = 1.3f, HoldSeconds = hold,
                Available = () => !captured.Taken && (captured.Kind != ShoreFindKind.PirateCache || !GuardsAlive),
                Use = () => Take(captured)
            };
            player.AddInteractable(find.Interaction);
            finds.Add(find);
        }

        private void Take(Find find)
        {
            if (find.Taken) return;
            string message = Collect(find);
            if (message == null) return; // nothing could be taken (hold full, roster full): it stays for later
            find.Taken = true;
            if (find.Key != null) { state.claimed.Add(find.Key); Save(); }
            // The shrine's standing stones stay; everything else is carried off (or, for a castaway, walks to the boat).
            if (find.Prop != null && find.Kind != ShoreFindKind.Shrine) Destroy(find.Prop);
            player.MarkContributed();
            travel.Notify(message);
        }

        /// <summary>Hands out a find's reward and describes it; null if it cannot be taken now.</summary>
        private string Collect(Find find)
        {
            System.Random random = find.Random;
            switch (find.Kind)
            {
                case ShoreFindKind.Driftwood:
                {
                    int planks = Mathf.Min(ShoreFindTable.DriftwoodPlanks(random), HoldRoom());
                    if (planks <= 0) return Refuse("The hold is full: no room for driftwood.");
                    if (!economy.TryAddSupplies(planks, 0)) return null;
                    BoatshipsAudio.Play(Sfx.Hammer, find.Position, 0.5f);
                    return "Driftwood: +" + planks + " wood for patching holes.";
                }
                case ShoreFindKind.Forage:
                {
                    if (island.Biome == IslandBiome.Volcanic)
                    {
                        int bandages = 1 + random.Next(0, 2);
                        AddToBag("bandage", bandages);
                        return "Healing herbs, bound into " + bandages + " bandage" + (bandages > 1 ? "s" : "") + ".";
                    }
                    int rations = Mathf.Min(ShoreFindTable.ForagedRations(random), HoldRoom());
                    if (rations <= 0) return Refuse("The hold is full: no room for food.");
                    if (!economy.TryAddSupplies(0, rations)) return null;
                    return (island.Biome == IslandBiome.Frozen ? "Seabird eggs" : island.Biome == IslandBiome.Temperate ? "Berries and mushrooms" :
                        "Coconuts and fruit") + ": +" + rations + " rations.";
                }
                case ShoreFindKind.Flotsam: return OpenCrate(find);
                case ShoreFindKind.Castaway: return RescueCastaway(find);
                case ShoreFindKind.Shrine:
                {
                    int gold = 60 + random.Next(0, 90);
                    string item = random.NextDouble() < 0.5 ? "pearl" : "silver_cup";
                    economy.TryAdjustGold(gold);
                    AddToBag(item, 1);
                    BoatshipsAudio.Play(Sfx.Bell, find.Position, 0.6f);
                    return "Among offerings left by sailors long dead: " + gold + " gold and a " + ItemName(item) + ".";
                }
                case ShoreFindKind.PirateCache:
                {
                    int gold = ShoreFindTable.CacheGold(travel.CampaignLevel, random);
                    string item = random.NextDouble() < 0.2 ? "gold_idol" : random.NextDouble() < 0.5 ? "pearl" : "silver_cup";
                    economy.TryAdjustGold(gold);
                    AddToBag(item, 1);
                    BoatshipsAudio.Play(Sfx.Clang, find.Position, 0.8f);
                    return "The pirates' cache: " + gold + " gold and a " + ItemName(item) + "!";
                }
                default: return null;
            }
        }

        private string OpenCrate(Find find)
        {
            System.Random random = find.Random;
            BoatshipsAudio.Play(Sfx.Hammer, find.Position, 0.6f);
            double roll = random.NextDouble();
            if (roll < 0.35)
            {
                string good = FlotsamCargo[random.Next(FlotsamCargo.Length)];
                int count = Mathf.Min(1 + random.Next(0, 3), HoldRoom());
                if (count > 0 && inventory != null)
                {
                    inventory.AddCargo(good, count);
                    return "The crate holds " + count + " " + ItemName(good).ToLowerInvariant() + ", now in your hold.";
                }
            }
            else if (roll < 0.6)
            {
                bool grog = random.NextDouble() < 0.6;
                AddToBag(grog ? "grog" : "bandage", grog ? 2 : 1);
                return grog ? "Two bottles of grog, still corked." : "A surgeon's roll of bandages, barely damp.";
            }
            int gold = 25 + random.Next(0, 70);
            economy.TryAdjustGold(gold);
            return "A purse at the bottom of the crate: " + gold + " gold.";
        }

        private string RescueCastaway(Find find)
        {
            System.Random random = find.Random;
            string name = CastawayNames[random.Next(CastawayNames.Length)];
            string role = CastawayRoles[random.Next(CastawayRoles.Length)];
            int skill = 25 + random.Next(0, 31);
            if (!economy.TryAddCastaway("castaway_" + find.Key, name, role, skill))
                return Refuse(name + " would sail with you, but: " + economy.LastMessage);
            return name + ", marooned here for months, joins your crew as a " + role.ToLowerInvariant() + ".";
        }

        private void SpawnChartedTreasure(Vector3 position)
        {
            var find = new Find { Kind = ShoreFindKind.Shrine, Key = null, Position = position, Random = new System.Random() };
            find.Prop = new GameObject("Treasure X");
            find.Prop.transform.SetParent(root.transform, false);
            find.Prop.transform.position = position;
            Color mark = new Color(0.55f, 0.12f, 0.08f);
            foreach (float angle in new[] { 45f, -45f })
                BoatshipsHumanoid.Part(PrimitiveType.Cube, "X Stroke", find.Prop.transform, new Vector3(0f, 0.02f, 0f),
                    new Vector3(1.2f, 0.04f, 0.18f), mark).transform.localRotation = Quaternion.Euler(0f, angle, 0f);
            BoatshipsHumanoid.Part(PrimitiveType.Cube, "Spade", find.Prop.transform, new Vector3(0.8f, 0.5f, 0.2f),
                new Vector3(0.05f, 1f, 0.05f), new Color(0.42f, 0.28f, 0.14f)).transform.localRotation = Quaternion.Euler(0f, 0f, 15f);
            Find captured = find;
            find.Interaction = new FpsInteractable
            {
                Position = () => captured.Position,
                Prompt = "Dig where the chart's X falls", Radius = 1.4f, HoldSeconds = 4f,
                Available = () => !captured.Taken && realm != null && realm.HasChart(island.Cell),
                Use = () =>
                {
                    string loot = realm.DigTreasure(island);
                    if (loot == null) return;
                    captured.Taken = true;
                    BoatshipsAudio.Play(Sfx.Clang, captured.Position, 0.9f);
                    if (captured.Prop != null) BuildChest(captured.Prop.transform);
                    player.MarkContributed();
                    travel.Notify("Buried treasure! Six feet down your spade rings on iron: " + loot);
                }
            };
            player.AddInteractable(find.Interaction);
            finds.Add(find);
        }

        private void SpawnGuards(Vector3 cache)
        {
            int tier = travel.CampaignLevel;
            int count = ShoreFindTable.PirateGuards(tier);
            Vector2 post = new Vector2(cache.x, cache.z);
            for (int i = 0; i < count; i++)
            {
                Vector2 at = post + UnityEngine.Random.insideUnitCircle * 2f;
                BoatshipsGroundFighter guard = BoatshipsGroundFighter.Spawn("Pirate Guard", 1, island, world.Seed, at,
                    34f + tier * 8f, 5f + tier * 2f, new Color(0.7f, 0.15f, 0.12f), HumanoidHat.Bandana, new Color(0.3f, 0.05f, 0.05f), root.transform);
                guard.Guard(post, GuardLeash);
                guards.Add(guard);
            }
        }

        private void AddToBag(string id, int count)
        {
            if (inventory != null) inventory.AddToBag(id, count);
        }

        private int HoldRoom() => inventory != null && inventory.Ready ? inventory.Free : int.MaxValue;

        private string Refuse(string why)
        {
            travel.Notify(why);
            return null;
        }

        private static string ItemName(string id)
        {
            ItemDef item = BoatshipsItems.Get(id);
            return item != null ? item.Name.ToLowerInvariant() : id;
        }

        // ───────────────────────────── Props ─────────────────────────────

        private static void BuildDriftwood(Transform parent)
        {
            Color wood = new Color(0.55f, 0.5f, 0.42f);
            BoatshipsHumanoid.Part(PrimitiveType.Cylinder, "Log", parent, new Vector3(0f, 0.1f, 0f), new Vector3(0.18f, 0.7f, 0.18f), wood)
                .transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            BoatshipsHumanoid.Part(PrimitiveType.Cylinder, "Log", parent, new Vector3(0.2f, 0.08f, 0.15f), new Vector3(0.12f, 0.45f, 0.12f), wood * 0.9f)
                .transform.localRotation = Quaternion.Euler(90f, 50f, 0f);
        }

        private static void BuildCrate(Transform parent)
        {
            BoatshipsHumanoid.Part(PrimitiveType.Cube, "Crate", parent, new Vector3(0f, 0.25f, 0f), new Vector3(0.55f, 0.5f, 0.55f), new Color(0.5f, 0.36f, 0.2f))
                .transform.localRotation = Quaternion.Euler(8f, 0f, 5f);
            BoatshipsHumanoid.Part(PrimitiveType.Cube, "Band", parent, new Vector3(0f, 0.25f, 0f), new Vector3(0.57f, 0.07f, 0.57f), new Color(0.22f, 0.2f, 0.18f))
                .transform.localRotation = Quaternion.Euler(8f, 0f, 5f);
            BoatshipsHumanoid.Part(PrimitiveType.Cube, "Seaweed", parent, new Vector3(0.1f, 0.51f, 0f), new Vector3(0.3f, 0.02f, 0.12f), new Color(0.2f, 0.35f, 0.15f));
        }

        private void BuildForage(Transform parent)
        {
            switch (island.Biome)
            {
                case IslandBiome.Frozen:
                    BoatshipsHumanoid.Part(PrimitiveType.Cylinder, "Nest", parent, new Vector3(0f, 0.05f, 0f), new Vector3(0.6f, 0.05f, 0.6f), new Color(0.45f, 0.38f, 0.28f));
                    for (int i = 0; i < 3; i++)
                        BoatshipsHumanoid.Part(PrimitiveType.Sphere, "Egg", parent, new Vector3((i - 1) * 0.12f, 0.12f, (i % 2) * 0.08f),
                            new Vector3(0.1f, 0.13f, 0.1f), new Color(0.92f, 0.9f, 0.82f));
                    break;
                case IslandBiome.Volcanic:
                    for (int i = 0; i < 4; i++)
                        BoatshipsHumanoid.Part(PrimitiveType.Cube, "Herb", parent, new Vector3(Mathf.Sin(i * 1.6f) * 0.2f, 0.15f, Mathf.Cos(i * 1.6f) * 0.2f),
                            new Vector3(0.06f, 0.3f, 0.06f), new Color(0.35f, 0.6f, 0.3f));
                    break;
                case IslandBiome.Temperate:
                    BoatshipsHumanoid.Part(PrimitiveType.Sphere, "Bramble", parent, new Vector3(0f, 0.25f, 0f), new Vector3(0.7f, 0.5f, 0.7f), new Color(0.2f, 0.4f, 0.2f));
                    for (int i = 0; i < 5; i++)
                        BoatshipsHumanoid.Part(PrimitiveType.Sphere, "Berries", parent, new Vector3(Mathf.Sin(i * 1.3f) * 0.3f, 0.35f + (i % 2) * 0.1f, Mathf.Cos(i * 1.3f) * 0.3f),
                            new Vector3(0.08f, 0.08f, 0.08f), new Color(0.6f, 0.1f, 0.2f));
                    for (int i = 0; i < 2; i++)
                        BoatshipsHumanoid.Part(PrimitiveType.Cylinder, "Mushroom", parent, new Vector3(0.5f + i * 0.15f, 0.05f, -0.2f),
                            new Vector3(0.14f, 0.05f, 0.14f), new Color(0.75f, 0.6f, 0.45f));
                    break;
                default:
                    BoatshipsHumanoid.Part(PrimitiveType.Sphere, "Bush", parent, new Vector3(0f, 0.3f, 0f), new Vector3(0.8f, 0.6f, 0.8f), new Color(0.22f, 0.5f, 0.2f));
                    for (int i = 0; i < 3; i++)
                        BoatshipsHumanoid.Part(PrimitiveType.Sphere, "Coconut", parent, new Vector3(0.45f + i * 0.13f, 0.08f, (i - 1) * 0.12f),
                            new Vector3(0.16f, 0.16f, 0.16f), new Color(0.4f, 0.26f, 0.12f));
                    break;
            }
        }

        private static void BuildCastaway(Transform parent, System.Random random)
        {
            Transform figure = new GameObject("Castaway").transform;
            figure.SetParent(parent, false);
            BoatshipsHumanoid.Build(figure, new Color(0.75f, 0.7f, 0.55f), BoatshipsFirstPerson.HumanHeight, false,
                random.Next(0, int.MaxValue), HumanoidHat.StrawHat, new Color(0.8f, 0.7f, 0.4f));
            Transform fire = new GameObject("Signal Fire").transform;
            fire.SetParent(parent, false);
            fire.localPosition = new Vector3(0.9f, 0f, 0.4f);
            for (int i = 0; i < 3; i++)
                BoatshipsHumanoid.Part(PrimitiveType.Cylinder, "Firewood", fire, new Vector3(0f, 0.05f, 0f), new Vector3(0.06f, 0.25f, 0.06f), new Color(0.3f, 0.2f, 0.1f))
                    .transform.localRotation = Quaternion.Euler(90f, i * 60f, 0f);
            BoatshipsHumanoid.Part(PrimitiveType.Sphere, "Flame", fire, new Vector3(0f, 0.15f, 0f), new Vector3(0.18f, 0.25f, 0.18f), new Color(1f, 0.55f, 0.1f));
        }

        private static void BuildShrine(Transform parent)
        {
            Color stone = new Color(0.5f, 0.5f, 0.47f);
            for (int i = 0; i < 6; i++)
            {
                float angle = i * Mathf.PI / 3f;
                BoatshipsHumanoid.Part(PrimitiveType.Cube, "Standing Stone", parent, new Vector3(Mathf.Sin(angle) * 1.1f, 0.4f, Mathf.Cos(angle) * 1.1f),
                    new Vector3(0.25f, 0.8f, 0.2f), stone).transform.localRotation = Quaternion.Euler(0f, angle * Mathf.Rad2Deg, 0f);
            }
            BoatshipsHumanoid.Part(PrimitiveType.Cube, "Altar", parent, new Vector3(0f, 0.25f, 0f), new Vector3(0.5f, 0.5f, 0.5f), stone * 0.85f);
            BoatshipsHumanoid.Part(PrimitiveType.Sphere, "Offering", parent, new Vector3(0f, 0.58f, 0f), new Vector3(0.14f, 0.18f, 0.14f), new Color(0.85f, 0.7f, 0.25f));
        }

        private static void BuildChest(Transform parent)
        {
            BoatshipsHumanoid.Part(PrimitiveType.Cube, "Chest", parent, new Vector3(0f, 0.2f, 0f), new Vector3(0.6f, 0.38f, 0.4f), new Color(0.38f, 0.22f, 0.1f));
            BoatshipsHumanoid.Part(PrimitiveType.Cube, "Lid", parent, new Vector3(0f, 0.42f, 0f), new Vector3(0.62f, 0.1f, 0.42f), new Color(0.33f, 0.19f, 0.09f));
            BoatshipsHumanoid.Part(PrimitiveType.Cube, "Lock", parent, new Vector3(0f, 0.3f, 0.21f), new Vector3(0.08f, 0.1f, 0.03f), new Color(0.75f, 0.6f, 0.25f));
        }

        // ───────────────────────────── Persistence ─────────────────────────────

        private void Load()
        {
            loadedSeed = world.Seed;
            state = null;
            loadFailed = false;
            string path = SavePath(loadedSeed);
            if (!BoatshipsSaveStore.Exists(path)) return;
            try
            {
                ShoreFindsState loaded = JsonUtility.FromJson<ShoreFindsState>(BoatshipsSaveStore.Read(path));
                if (loaded == null || loaded.version != 1) throw new InvalidDataException("Unsupported shore finds version.");
                if (loaded.claimed == null) loaded.claimed = new List<string>();
                state = loaded;
            }
            catch (Exception ex)
            {
                loadFailed = true;
                Debug.LogWarning("Boatships shore finds could not be loaded: " + ex.Message, this);
            }
        }

        public void Save()
        {
            if (state == null || loadFailed || world == null || loadedSeed != world.Seed) return;
            ForgetRegrownClaims();
            try { BoatshipsSaveStore.Write(SavePath(loadedSeed), JsonUtility.ToJson(state)); }
            catch (Exception ex) { Debug.LogWarning("Boatships shore finds save failed: " + ex.Message, this); }
        }

        /// <summary>Claims from earlier regrowth periods no longer matter; dropping them keeps the file small.</summary>
        private void ForgetRegrownClaims()
        {
            if (travel == null) return;
            int cycle = ShoreFindTable.Cycle(travel.Day);
            state.claimed.RemoveAll(key =>
            {
                int split = key.LastIndexOf('_');
                return split >= 0 && int.TryParse(key.Substring(split + 1), out int claimedCycle) && claimedCycle < cycle;
            });
        }

        private static string SavePath(int seed) => Path.Combine(Application.persistentDataPath, "boatships_shore_v1_" + seed + ".json");

        private static int Hash(int a, int b, int c, int d)
        {
            unchecked
            {
                uint h = (uint)a ^ 0x9E3779B9u;
                h = (h ^ (uint)b) * 0x85EBCA6Bu;
                h = (h ^ (uint)c) * 0xC2B2AE35u;
                h = (h ^ (uint)d) * 0x27D4EB2Fu;
                h ^= h >> 16;
                return (int)(h & 0x7FFFFFFF);
            }
        }
    }
}
