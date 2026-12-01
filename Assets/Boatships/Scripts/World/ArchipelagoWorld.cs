using System;
using System.Collections.Generic;
using UnityEngine;

namespace Boatships
{
    public enum IslandKind { Deserted, PortSite, PirateBaseSite, TreasureSite }
    public enum IslandBiome { Tropical, Volcanic, Frozen }

    /// <summary>Seeded finite archipelago. Generated chunks are disposable views;
    /// island locations and kinds are deterministic from seed + cell coordinates.
    /// No changes to the existing OceanWaves or Ship controllers are required.</summary>
    [DisallowMultipleComponent]
    public sealed class ArchipelagoWorld : MonoBehaviour
    {
        [Serializable]
        public struct IslandSite
        {
            public Vector2Int Cell;
            public Vector2 Center;
            public float Radius;
            public IslandKind Kind;
            public int DetailSeed;
            public IslandBiome Biome;
            /// <summary>For a city on the continent, the region it represents (None for an island).</summary>
            public ContinentRegion Region;
            /// <summary>Half the side of the terrain square built for this site; 0 means its radius. Continent cells
            /// fill their whole cell, so neighbouring rows join into one coast.</summary>
            public float TerrainHalfSize;

            public bool OnContinent => Region != ContinentRegion.None;
        }

        /// <summary>A rock standing in open water off an island's coast, seen from above.</summary>
        public struct SeaRock
        {
            public Vector2 Center;
            public float Radius;
        }

        /// <summary>What a ship was kept from sailing into.</summary>
        public enum ShoreObstacle { None, Coast, Rock }

        /// <summary>Ships keep out of a circle this fraction of an island's radius (plus their clearance): its coastline.</summary>
        public const float ShoreRadiusFactor = 0.78f;

        [Header("World (fixed number of cells)")]
        [SerializeField] private int seed = 847291;
        [SerializeField, Range(4, 16)] private int cellsPerAxis = 8;
        [SerializeField, Min(40f)] private float cellSize = 90f;
        [SerializeField, Range(1, 3)] private int streamingRadius = 1;
        [SerializeField, Range(12, 48)] private int terrainResolution = 28;
        [SerializeField] private Transform player;

        [Header("Island Materials")]
        [SerializeField] private Material sand;
        [SerializeField] private Material grass;
        [SerializeField] private Material rock;
        [SerializeField] private Material bark;
        [SerializeField] private Material leaves;
        [SerializeField] private Material stone;
        [SerializeField] private Material portMarker;
        [SerializeField] private Material pirateMarker;
        [SerializeField] private Material treasureMarker;

        private readonly Dictionary<Vector2Int, IslandSite> sites = new Dictionary<Vector2Int, IslandSite>();
        private readonly Dictionary<Vector2Int, GameObject> activeChunks = new Dictionary<Vector2Int, GameObject>();
        private readonly List<Vector2Int> stale = new List<Vector2Int>();
        // Flat cell → island lookup for shore checks (much cheaper than hashing nine Vector2Int keys).
        private IslandSite[] siteGrid = new IslandSite[0];
        private bool[] siteGridUsed = new bool[0];
        // Sea rocks per island, same layout as siteGrid; filled when the island is first built.
        private SeaRock[][] siteRocks = new SeaRock[0][];
        private int gridLower;
        // Islands that left the streaming area stay built but hidden for a while, so sailing back and forth
        // over a cell edge does not rebuild their terrain, collider and harbour town every time.
        private readonly Dictionary<Vector2Int, GameObject> cachedChunks = new Dictionary<Vector2Int, GameObject>();
        private readonly List<Vector2Int> cacheOrder = new List<Vector2Int>();
        private const int MaxCachedChunks = 8;
        private readonly List<Vector2Int> pendingBuilds = new List<Vector2Int>();
        private Vector2Int lastCell = new Vector2Int(int.MinValue, int.MinValue);
        private bool started;
        private bool suspended;

        /// <summary>While suspended (e.g. on the world map) no islands stream in and the loaded ones are hidden,
        /// so their towns, forts and townsfolk stop updating.</summary>
        public bool Suspended
        {
            get => suspended;
            set
            {
                if (suspended == value) return;
                suspended = value;
                foreach (GameObject chunk in activeChunks.Values) if (chunk != null) chunk.SetActive(!value);
                if (!value && started) UpdateLoadedChunks();
            }
        }
        [Tooltip("Campaign world: a continent of regional cities down the middle, islands around it, climate by latitude.")]
        [SerializeField] private bool campaignBiomes;
        public void EnableCampaignBiomes() => campaignBiomes = true;
        /// <summary>True when this world has the continent (every campaign world does).</summary>
        public bool HasContinent => campaignBiomes;

        /// <summary>Where a ship should steer next on its way to <paramref name="goal"/>: through a strait when the
        /// continent stands between them, otherwise straight for the goal.</summary>
        public Vector2 RouteGoal(Vector2 from, Vector2 goal) =>
            HasContinent ? ContinentLayout.RouteGoal(seed, from, goal, cellSize) : goal;

        public int Seed => seed;
        public void UseSeed(int newSeed)
        {
            if (started) Regenerate(newSeed);
            else seed = newSeed;
        }
        public int LoadedChunkCount => activeChunks.Count;
        /// <summary>True when no island in the streaming area is still waiting to be built (always true while suspended).</summary>
        public bool StreamingSettled => suspended || pendingBuilds.Count == 0;
        public int IslandCount => sites.Count;
        public float SideLength => cellsPerAxis * cellSize;
        public float HalfExtent => SideLength * 0.5f;
        public Transform Player => player;
        public float CellSize => cellSize;
        public int CellsPerAxis => cellsPerAxis;
        public IEnumerable<IslandSite> Islands => sites.Values;

        public bool TryGetIsland(Vector2Int cell, out IslandSite site) =>
            sites.TryGetValue(cell, out site);

        public bool TryNearestOtherIsland(IslandSite origin, bool requirePort, out IslandSite best)
        {
            best = default;
            float shortest = float.PositiveInfinity;
            foreach (IslandSite site in sites.Values)
            {
                if (site.Cell == origin.Cell || (site.Kind == IslandKind.PortSite) != requirePort)
                    continue;
                float distance = (site.Center - origin.Center).sqrMagnitude;
                if (distance >= shortest) continue;
                shortest = distance;
                best = site;
            }
            return shortest < float.PositiveInfinity;
        }

        public void Configure(Transform follow, Material sandMat, Material grassMat,
            Material rockMat, Material barkMat, Material leafMat, Material stoneMat,
            Material portMat, Material pirateMat, Material treasureMat)
        {
            player = follow;
            sand = sandMat;
            grass = grassMat;
            rock = rockMat;
            bark = barkMat;
            leaves = leafMat;
            stone = stoneMat;
            portMarker = portMat;
            pirateMarker = pirateMat;
            treasureMarker = treasureMat;
        }

        private void Start()
        {
            started = true;
            Regenerate(seed);
        }

        public void Regenerate(int newSeed)
        {
            seed = newSeed;
            foreach (GameObject chunk in activeChunks.Values)
                if (chunk != null) Destroy(chunk);
            foreach (GameObject chunk in cachedChunks.Values)
                if (chunk != null) Destroy(chunk);
            activeChunks.Clear();
            cachedChunks.Clear();
            cacheOrder.Clear();
            pendingBuilds.Clear();
            sites.Clear();
            stale.Clear();
            lastCell = new Vector2Int(int.MinValue, int.MinValue);
            // One cell row per continent region (the scene's grid size is for the prototype worlds).
            if (HasContinent) cellsPerAxis = ContinentLayout.CellsPerAxis;
            BoatshipsFactions.ContinentActive = HasContinent;
            int lower = -cellsPerAxis / 2;
            int upper = lower + cellsPerAxis;
            for (int z = lower; z < upper; z++)
            for (int x = lower; x < upper; x++)
            {
                Vector2Int cell = new Vector2Int(x, z);
                if (HasContinent && x == ContinentLayout.Column) { AddContinentCity(cell); continue; }
                // Safe starting cell; at least one island is guaranteed immediately north.
                if (!HasContinent && x == 0 && z == 0) continue;
                System.Random rng = new System.Random(StableHash(seed, x, z));
                bool guaranteed = !HasContinent && x == 0 && z == 1;
                if (!guaranteed && rng.NextDouble() > 0.72) continue;
                float jitterX = ((float)rng.NextDouble() - 0.5f) * cellSize * 0.22f;
                float jitterZ = ((float)rng.NextDouble() - 0.5f) * cellSize * 0.22f;
                float radius = cellSize * Mathf.Lerp(0.23f, 0.32f, (float)rng.NextDouble());
                double kindRoll = rng.NextDouble();
                IslandKind kind = guaranteed || kindRoll < 0.16 ? IslandKind.PortSite :
                    kindRoll < 0.29 ? IslandKind.PirateBaseSite :
                    kindRoll < 0.41 ? IslandKind.TreasureSite : IslandKind.Deserted;
                sites.Add(cell, new IslandSite
                {
                    Cell = cell,
                    Center = new Vector2(x * cellSize + jitterX, z * cellSize + jitterZ),
                    Radius = radius,
                    Kind = kind,
                    DetailSeed = StableHash(seed + 71, x, z),
                    Biome = HasContinent ? ContinentLayout.IslandBiomeAt(z, (uint)StableHash(seed + 91, x, z)) : IslandBiome.Tropical
                });
            }
            gridLower = lower;
            siteGrid = new IslandSite[cellsPerAxis * cellsPerAxis];
            siteGridUsed = new bool[siteGrid.Length];
            siteRocks = new SeaRock[siteGrid.Length][];
            foreach (IslandSite site in sites.Values)
            {
                int index = (site.Cell.y - lower) * cellsPerAxis + (site.Cell.x - lower);
                siteGrid[index] = site;
                siteGridUsed[index] = true;
            }
            if (started) UpdateLoadedChunks();
        }

        /// <summary>A region's harbour city on the continent: a port whose terrain fills the whole cell. Its radius is set
        /// so the usual "radius × ShoreRadiusFactor" coastline falls on the continent's shore at the city.</summary>
        private void AddContinentCity(Vector2Int cell)
        {
            ContinentRegion region = ContinentLayout.RegionAt(cell);
            if (region == ContinentRegion.None) return;
            float z = cell.y * cellSize;
            float shore = Mathf.Max(8f, ContinentLayout.HalfWidth(seed, z, cellSize));
            sites.Add(cell, new IslandSite
            {
                Cell = cell,
                Center = new Vector2(cell.x * cellSize, z),
                Radius = shore / ShoreRadiusFactor,
                Kind = IslandKind.PortSite,
                DetailSeed = StableHash(seed + 71, cell.x, cell.y),
                Biome = ContinentLayout.Biome(region),
                Region = region,
                TerrainHalfSize = cellSize * 0.5f
            });
        }

        private void Update()
        {
            if (player == null || suspended) return;
            Vector2Int cell = PositionToCell(player.position);
            if (cell != lastCell) UpdateLoadedChunks();
            // Building an island (terrain, collider, harbour town) is the heaviest thing the game does;
            // spread several of them over consecutive frames.
            if (pendingBuilds.Count > 0)
            {
                Vector2Int next = pendingBuilds[0];
                pendingBuilds.RemoveAt(0);
                if (!activeChunks.ContainsKey(next) && InRange(next, lastCell, streamingRadius)) BuildChunk(next);
            }
        }

        private static bool InRange(Vector2Int c, Vector2Int centre, int radius) =>
            Mathf.Abs(c.x - centre.x) <= radius && Mathf.Abs(c.y - centre.y) <= radius;

        private void UpdateLoadedChunks()
        {
            Vector2Int cell = player != null ? PositionToCell(player.position) : Vector2Int.zero;
            lastCell = cell;
            stale.Clear();
            // Islands leaving the area are hidden and cached rather than destroyed: crossing back costs a SetActive.
            foreach (var entry in activeChunks)
                if (!InRange(entry.Key, cell, streamingRadius)) stale.Add(entry.Key);
            foreach (Vector2Int c in stale)
            {
                GameObject removed = activeChunks[c];
                activeChunks.Remove(c);
                if (removed == null) continue;
                removed.SetActive(false);
                cachedChunks[c] = removed;
                cacheOrder.Remove(c);
                cacheOrder.Add(c);
            }
            while (cacheOrder.Count > MaxCachedChunks)
            {
                Vector2Int oldest = cacheOrder[0];
                cacheOrder.RemoveAt(0);
                if (cachedChunks.TryGetValue(oldest, out GameObject evicted) && evicted != null) Destroy(evicted);
                cachedChunks.Remove(oldest);
            }
            pendingBuilds.Clear();
            for (int z = cell.y - streamingRadius; z <= cell.y + streamingRadius; z++)
            for (int x = cell.x - streamingRadius; x <= cell.x + streamingRadius; x++)
            {
                Vector2Int c = new Vector2Int(x, z);
                if (activeChunks.ContainsKey(c) || !sites.ContainsKey(c)) continue;
                if (cachedChunks.TryGetValue(c, out GameObject cached) && cached != null)
                {
                    cachedChunks.Remove(c);
                    cacheOrder.Remove(c);
                    cached.SetActive(!suspended);
                    activeChunks.Add(c, cached);
                    continue;
                }
                // The island the player is at (e.g. just moored at its pier) is needed at once;
                // the others follow one per frame.
                if (c == cell || NearIsland(c)) BuildChunk(c);
                else pendingBuilds.Add(c);
            }
        }

        private bool NearIsland(Vector2Int c)
        {
            if (player == null || !sites.TryGetValue(c, out IslandSite island)) return false;
            float reach = island.Radius + 40f;
            return (new Vector2(player.position.x, player.position.z) - island.Center).sqrMagnitude < reach * reach;
        }

        private void BuildChunk(Vector2Int c)
        {
            if (!sites.TryGetValue(c, out IslandSite island)) return;
            GameObject go = new GameObject($"Island_{c.x}_{c.y}_{island.Kind}");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(island.Center.x, 0f, island.Center.y);
            ProceduralIslandChunk chunk = go.AddComponent<ProceduralIslandChunk>();
            chunk.Build(island, terrainResolution, seed, sand, grass, rock,
                bark, leaves, stone, portMarker, pirateMarker, treasureMarker);
            RecordSeaRocks(c, chunk.SeaRocks);
            if (suspended) go.SetActive(false);
            activeChunks.Add(c, go);
        }

        public bool TryNearestIsland(Vector3 position, out IslandSite best)
        {
            best = default(IslandSite);
            float shortest = float.MaxValue;
            bool found = false;
            foreach (IslandSite site in sites.Values)
            {
                float squared = (site.Center - new Vector2(position.x, position.z)).sqrMagnitude;
                if (squared >= shortest) continue;
                best = site;
                shortest = squared;
                found = true;
            }
            return found;
        }

        /// <summary>Find the nearest generated island of a specific type, including unloaded islands.
        /// The list is seed-based logical world state; no GameObject/chunk needs to be active.</summary>
        public bool TryNearestIslandOfKind(Vector3 position, IslandKind kind, out IslandSite best)
        {
            best = default(IslandSite);
            float shortest = float.MaxValue;
            bool found = false;
            Vector2 point = new Vector2(position.x, position.z);
            foreach (IslandSite site in sites.Values)
            {
                if (site.Kind != kind) continue;
                float distance = (site.Center - point).sqrMagnitude;
                if (distance >= shortest) continue;
                shortest = distance;
                best = site;
                found = true;
            }
            return found;
        }

        /// <summary>Rocks depend on the island's detail generation, so they are known once its chunk has been built
        /// (always the case near the player, where ships sail in the 3D view).</summary>
        private void RecordSeaRocks(Vector2Int cell, IReadOnlyList<SeaRock> rocks)
        {
            int index = (cell.y - gridLower) * cellsPerAxis + (cell.x - gridLower);
            if (index < 0 || index >= siteRocks.Length) return;
            var copy = new SeaRock[rocks.Count];
            for (int i = 0; i < copy.Length; i++) copy[i] = rocks[i];
            siteRocks[index] = copy;
        }

        /// <summary>Used only as a lightweight shore-avoidance approximation for kinematic ships.
        /// Map parties and placements use this; it ignores sea rocks.</summary>
        public Vector3 KeepOnWater(Vector3 position, float clearance) => Constrain(position, clearance, false, out _);

        /// <summary>Keeps a sailing ship off the coasts and off the sea rocks, and reports what it was kept from.</summary>
        public Vector3 KeepShipOnWater(Vector3 position, float clearance, out ShoreObstacle struck) =>
            Constrain(position, clearance, true, out struck);

        private Vector3 Constrain(Vector3 position, float clearance, bool rocks, out ShoreObstacle struck)
        {
            struck = ShoreObstacle.None;
            float edge = HalfExtent - clearance;
            position.x = Mathf.Clamp(position.x, -edge, edge);
            position.z = Mathf.Clamp(position.z, -edge, edge);
            Vector2 p = new Vector2(position.x, position.z);
            if (clearance < cellSize * 0.5f && siteGrid.Length == cellsPerAxis * cellsPerAxis)
            {
                // An island (centre jittered by at most 11% of a cell, radius at most 32%) can only reach points in
                // its own and the neighbouring cells, so only those nine cells need checking. Called many times a
                // frame by map parties and escorts.
                Vector2Int cell = PositionToCell(new Vector3(p.x, 0f, p.y));
                for (int z = cell.y - 1 - gridLower; z <= cell.y + 1 - gridLower; z++)
                {
                    if (z < 0 || z >= cellsPerAxis) continue;
                    for (int x = cell.x - 1 - gridLower; x <= cell.x + 1 - gridLower; x++)
                    {
                        if (x < 0 || x >= cellsPerAxis) continue;
                        int index = z * cellsPerAxis + x;
                        if (index >= siteGridUsed.Length || !siteGridUsed[index]) continue;
                        Vector2 before = p;
                        p = PushOut(p, siteGrid[index], clearance);
                        if (p != before) struck = ShoreObstacle.Coast;
                        if (!rocks || siteRocks[index] == null) continue;
                        foreach (SeaRock rock in siteRocks[index])
                        {
                            before = p;
                            p = PushOutOfCircle(p, rock.Center, rock.Radius + clearance);
                            if (p != before) struck = ShoreObstacle.Rock;
                        }
                    }
                }
            }
            else foreach (IslandSite island in sites.Values)
            {
                Vector2 before = p;
                p = PushOut(p, island, clearance);
                if (p != before) struck = ShoreObstacle.Coast;
            }
            position.x = Mathf.Clamp(p.x, -edge, edge);
            position.z = Mathf.Clamp(p.y, -edge, edge);
            return position;
        }

        private Vector2 PushOut(Vector2 p, IslandSite island, float clearance) =>
            island.OnContinent
                ? ContinentLayout.PushOut(seed, p, cellSize, clearance)
                : PushOutOfCircle(p, island.Center, island.Radius * ShoreRadiusFactor + clearance);

        /// <summary>Moves a point inside a circle straight out to its edge; points outside are returned unchanged.</summary>
        public static Vector2 PushOutOfCircle(Vector2 p, Vector2 center, float radius)
        {
            Vector2 difference = p - center;
            if (difference.sqrMagnitude >= radius * radius) return p;
            Vector2 direction = difference.sqrMagnitude < 0.0001f ? Vector2.down : difference.normalized;
            return center + direction * radius;
        }

        private Vector2Int PositionToCell(Vector3 worldPosition)
        {
            return new Vector2Int(
                Mathf.FloorToInt((worldPosition.x + cellSize * 0.5f) / cellSize),
                Mathf.FloorToInt((worldPosition.z + cellSize * 0.5f) / cellSize));
        }

        private static int StableHash(int baseSeed, int x, int z)
        {
            // Do not use string.GetHashCode / UnityEngine.Random: these are not
            // suitable for reproducible world generation between sessions.
            unchecked
            {
                uint h = (uint)baseSeed ^ 0x9E3779B9u;
                h = (h ^ (uint)x) * 0x85EBCA6Bu;
                h = (h ^ (uint)z) * 0xC2B2AE35u;
                h ^= h >> 16;
                return (int)h;
            }
        }
    }
}
