using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Boatships
{
    /// <summary>The charted waters of a globe world, saved with it: run lengths over the explored grid, row by row,
    /// alternating uncharted and charted (starting uncharted).</summary>
    [Serializable]
    public sealed class ChartsState
    {
        public int version = 1;
        public int size;
        public int[] runs = new int[0];
    }

    /// <summary>The captain's charts: fog of war over the globe. Everything begins uncharted except the waters around the
    /// home port; whatever comes within sight of the flagship is charted for good, and islands seen that way are added to
    /// the campaign's discoveries. The first archipelago (saves from before the globe) is charted from the start.</summary>
    [DisallowMultipleComponent]
    public sealed class BoatshipsCharts : MonoBehaviour
    {
        /// <summary>Explored grid cells per side: 16 m each across the globe.</summary>
        public const int Size = 512;
        /// <summary>How far around the home port the charts reach when a campaign begins.</summary>
        public const float StartingReach = 260f;
        private const float RevealInterval = 0.2f;

        private BoatshipsTravelController travel;
        private ArchipelagoWorld world;
        private bool[] explored;
        private int loadedSeed = int.MinValue;
        private int savedVersion = -1;
        private float nextReveal;
        private float origin;
        private float texel = 1f;
        private int dirtyMinX, dirtyMinY, dirtyMaxX = -1, dirtyMaxY = -1;
        private readonly List<ArchipelagoWorld.IslandSite> nearby = new List<ArchipelagoWorld.IslandSite>();
        private readonly List<Vector2Int> sighted = new List<Vector2Int>();

        /// <summary>True when this world has fog of war (a globe world, once its charts are loaded).</summary>
        public bool Active => explored != null;
        /// <summary>Changes whenever more of the world is charted (or the charts are reloaded).</summary>
        public int Version { get; private set; }
        /// <summary>World position of the south-west corner of the grid, and the side of one grid cell, in metres.</summary>
        public float Origin => origin;
        public float Texel => texel;
        /// <summary>The charted grid, row by row from the south (null when there is no fog).</summary>
        public bool[] Explored => explored;

        public void Configure(BoatshipsTravelController controller, ArchipelagoWorld map) { travel = controller; world = map; }

        private void OnEnable() => BoatshipsSaveCoordinator.CheckpointCapturing += Save;
        private void OnDisable() => BoatshipsSaveCoordinator.CheckpointCapturing -= Save;

        private void Update()
        {
            if (travel == null || world == null || !travel.Live) return;
            if (loadedSeed != world.Seed) Load();
            if (explored == null || Time.unscaledTime < nextReveal) return;
            nextReveal = Time.unscaledTime + RevealInterval;
            Reveal(travel.Position, travel.SightRadius);
            ChartIslands(travel.Position, travel.SightRadius);
        }

        /// <summary>True when a world point has been charted (always, when there is no fog).</summary>
        public bool IsExplored(Vector2 point)
        {
            if (explored == null) return true;
            int x = Mathf.FloorToInt((point.x - origin) / texel), y = Mathf.FloorToInt((point.y - origin) / texel);
            return x >= 0 && y >= 0 && x < Size && y < Size && explored[y * Size + x];
        }

        /// <summary>Charts every grid cell whose centre lies within <paramref name="radius"/> of a point.</summary>
        public void Reveal(Vector2 centre, float radius)
        {
            if (explored == null) return;
            int cx = Mathf.FloorToInt((centre.x - origin) / texel), cy = Mathf.FloorToInt((centre.y - origin) / texel);
            int reach = Mathf.CeilToInt(radius / texel) + 1;
            float limit = radius * radius;
            bool changed = false;
            for (int y = Mathf.Max(0, cy - reach); y <= Mathf.Min(Size - 1, cy + reach); y++)
            {
                float dz = origin + (y + 0.5f) * texel - centre.y;
                for (int x = Mathf.Max(0, cx - reach); x <= Mathf.Min(Size - 1, cx + reach); x++)
                {
                    int i = y * Size + x;
                    if (explored[i]) continue;
                    float dx = origin + (x + 0.5f) * texel - centre.x;
                    if (dx * dx + dz * dz > limit) continue;
                    explored[i] = true;
                    changed = true;
                    Dirty(x, y, x, y);
                }
            }
            if (changed) Version++;
        }

        /// <summary>The grid rectangle charted since the last call (for the map's fog), if any.</summary>
        public bool TakeDirty(out RectInt rect)
        {
            rect = default;
            if (dirtyMaxX < dirtyMinX) return false;
            rect = new RectInt(dirtyMinX, dirtyMinY, dirtyMaxX - dirtyMinX + 1, dirtyMaxY - dirtyMinY + 1);
            dirtyMaxX = dirtyMaxY = -1;
            dirtyMinX = dirtyMinY = 0;
            return true;
        }

        private void Dirty(int minX, int minY, int maxX, int maxY)
        {
            if (dirtyMaxX < dirtyMinX) { dirtyMinX = minX; dirtyMinY = minY; dirtyMaxX = maxX; dirtyMaxY = maxY; return; }
            dirtyMinX = Mathf.Min(dirtyMinX, minX); dirtyMinY = Mathf.Min(dirtyMinY, minY);
            dirtyMaxX = Mathf.Max(dirtyMaxX, maxX); dirtyMaxY = Mathf.Max(dirtyMaxY, maxY);
        }

        /// <summary>Islands and harbours that come within sight go into the campaign's discoveries, so the map names them.</summary>
        private void ChartIslands(Vector2 position, float sight)
        {
            List<Vector2Int> known = travel.Economy.Campaign.discovered;
            world.CollectSites(position, sight + 40f, nearby);
            sighted.Clear();
            foreach (ArchipelagoWorld.IslandSite site in nearby)
            {
                float reach = sight + site.Radius * 0.5f;
                if ((site.Center - position).sqrMagnitude > reach * reach || known.Contains(site.Cell)) continue;
                sighted.Add(site.Cell);
            }
            if (sighted.Count == 0) return;
            travel.Economy.TryCampaignChange(progress =>
            {
                foreach (Vector2Int cell in sighted) if (!progress.discovered.Contains(cell)) progress.discovered.Add(cell);
            });
        }

        // ───────────────────────────── Saving ─────────────────────────────

        /// <summary>The charts document of the world with this seed.</summary>
        public static string SavePath(int seed) => Path.Combine(Application.persistentDataPath, "boatships_charts_v1_" + seed + ".json");

        private void Load()
        {
            loadedSeed = world.Seed;
            explored = null;
            Version++;
            if (!world.IsGlobe) return;
            origin = -world.HalfExtent;
            texel = world.SideLength / Size;
            explored = new bool[Size * Size];
            bool restored = false;
            try
            {
                string path = SavePath(loadedSeed);
                if (BoatshipsSaveStore.Exists(path))
                    restored = Decode(JsonUtility.FromJson<ChartsState>(BoatshipsSaveStore.Read(path)), explored);
            }
            catch (Exception ex) { Debug.LogWarning("Boatships charts could not be read; starting fresh charts: " + ex.Message, this); }
            // A new campaign knows the waters around its home port.
            if (!restored) Reveal(travel.Position, StartingReach);
            Dirty(0, 0, Size - 1, Size - 1);
            savedVersion = restored ? Version : -1;
        }

        private void Save()
        {
            if (explored == null || world == null || loadedSeed != world.Seed || savedVersion == Version || !BoatshipsSaveStore.Enabled) return;
            try
            {
                BoatshipsSaveStore.Write(SavePath(loadedSeed), JsonUtility.ToJson(Encode(explored)));
                savedVersion = Version;
            }
            catch (Exception ex) { Debug.LogWarning("Boatships charts save failed: " + ex.Message, this); }
        }

        /// <summary>Run-length encodes a charted grid.</summary>
        public static ChartsState Encode(bool[] grid)
        {
            var runs = new List<int>();
            bool current = false;
            int length = 0;
            foreach (bool cell in grid)
            {
                if (cell == current) { length++; continue; }
                runs.Add(length);
                current = cell;
                length = 1;
            }
            runs.Add(length);
            return new ChartsState { size = Mathf.RoundToInt(Mathf.Sqrt(grid.Length)), runs = runs.ToArray() };
        }

        /// <summary>Restores a charted grid; false (grid untouched) when the document does not fit it.</summary>
        public static bool Decode(ChartsState state, bool[] grid)
        {
            if (state == null || state.version != 1 || state.runs == null || state.size * state.size != grid.Length) return false;
            long total = 0;
            foreach (int run in state.runs)
            {
                if (run < 0) return false;
                total += run;
            }
            if (total != grid.Length) return false;
            int i = 0;
            bool current = false;
            foreach (int run in state.runs)
            {
                for (int n = 0; n < run; n++) grid[i++] = current;
                current = !current;
            }
            return true;
        }
    }
}
