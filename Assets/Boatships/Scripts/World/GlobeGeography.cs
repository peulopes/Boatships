using System;
using UnityEngine;

namespace Boatships
{
    /// <summary>The globe world's land and climate, laid out like a stylised world map: the Americas in the west, Europe and
    /// Africa in the middle, China and Japan in the east, Polynesia in the southern ocean and ice across the top. Coasts come
    /// from hand-placed shapes, stored as distances to the coast in a coarse raster, plus seeded coastline noise. After
    /// construction everything is a pure function of position, so terrain, navigation and the world map always agree.</summary>
    public sealed partial class GlobeGeography
    {
        /// <summary>91 cells of 90 m: about 8.2 km a side, ten times the first archipelago across.</summary>
        public const int CellsPerAxis = 91;
        /// <summary>Spacing of the stored coast-distance samples, in metres.</summary>
        private const float RasterStep = 32f;
        private const float MaxInland = 900f;
        private const float MaxOffshore = 600f;
        /// <summary>Overlapping land shapes blend over this distance, so their seams read as one coast.</summary>
        private const float Blend = 60f;
        /// <summary>The furthest coastline noise can move a coast, in metres.</summary>
        public const float MaxCoastShift = 66f;
        /// <summary>Beyond this distance from the coast the noise has faded out entirely.</summary>
        private const float NoiseFade = MaxCoastShift + 40f;

        private readonly float[] distance;
        private readonly float[] roughness;
        private readonly int rasterCount;
        private readonly float rasterMin;
        private readonly float noiseX, noiseZ;
        private readonly bool[] landCells;

        public int Seed { get; }
        public float CellSize { get; }
        public float Side => CellsPerAxis * CellSize;
        public float HalfExtent => Side * 0.5f;

        /// <summary>The globe the current world was generated with (null for the first archipelago and test worlds).
        /// Island chunks and names read it, because they only see an island's own data.</summary>
        public static GlobeGeography Active { get; private set; }
        public static void Activate(GlobeGeography geography) => Active = geography;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Active = null;

        public GlobeGeography(int seed, float cellSize)
        {
            Seed = seed;
            CellSize = Mathf.Max(40f, cellSize);
            // Small, seed-derived noise offsets keep Perlin input precise (huge offsets quantise it).
            uint h = Hash((uint)seed, 0x51ED27u);
            noiseX = (h % 9973u) * 0.37f + 11.3f;
            noiseZ = ((h >> 12) % 9967u) * 0.41f + 29.7f;
            int half = Mathf.CeilToInt(HalfExtent / RasterStep);
            rasterMin = -half * RasterStep;
            rasterCount = half * 2 + 1;
            distance = new float[rasterCount * rasterCount];
            roughness = new float[distance.Length];
            BuildRaster();
            landCells = new bool[CellsPerAxis * CellsPerAxis];
            ClassifyCells();
        }

        // ───────────────────────────── Coast field ─────────────────────────────

        /// <summary>Metres inland from the coast (negative out at sea).</summary>
        public float Inland(float x, float z)
        {
            Sample(x, z, out float raw, out float rough);
            float reach = Mathf.Abs(raw);
            if (reach >= NoiseFade || rough <= 0f) return raw;
            float fade = reach <= MaxCoastShift ? 1f : 1f - Mathf.SmoothStep(0f, 1f, (reach - MaxCoastShift) / (NoiseFade - MaxCoastShift));
            return raw + CoastNoise(x, z) * rough * fade;
        }

        /// <summary>True when no land lies within <paramref name="clearance"/> of the point (cheap far from coasts).</summary>
        public bool ClearOfLand(float x, float z, float clearance)
        {
            Sample(x, z, out float raw, out _);
            if (raw < -(MaxCoastShift + clearance)) return true;
            return Inland(x, z) < -clearance;
        }

        /// <summary>Moves a point on land (or within <paramref name="clearance"/> of the coast) out to sea, down the slope
        /// of the coast field. Points already clear are returned unchanged.</summary>
        public Vector2 PushOut(Vector2 p, float clearance)
        {
            Sample(p.x, p.y, out float raw, out _);
            if (raw < -(MaxCoastShift + clearance)) return p;
            for (int i = 0; i < 6; i++)
            {
                float inland = Inland(p.x, p.y);
                if (inland < -clearance) return p;
                Vector2 slope = Gradient(p.x, p.y);
                float steep = slope.magnitude;
                if (steep < 1e-4f) slope = Vector2.down; else slope /= steep;
                // The field is close to a true distance, so one step usually lands just outside; later steps tidy up.
                p -= slope * ((inland + clearance) / Mathf.Max(0.35f, steep) + 0.05f);
            }
            return p;
        }

        /// <summary>Direction of steepest climb of the coast field (inland), unnormalised.</summary>
        public Vector2 Gradient(float x, float z)
        {
            const float e = 1.5f;
            return new Vector2(Inland(x + e, z) - Inland(x - e, z), Inland(x, z + e) - Inland(x, z - e)) / (2f * e);
        }

        private void Sample(float x, float z, out float raw, out float rough)
        {
            float fx = Mathf.Clamp((x - rasterMin) / RasterStep, 0f, rasterCount - 1.001f);
            float fz = Mathf.Clamp((z - rasterMin) / RasterStep, 0f, rasterCount - 1.001f);
            int ix = (int)fx, iz = (int)fz;
            float tx = fx - ix, tz = fz - iz;
            int i = iz * rasterCount + ix;
            raw = Mathf.Lerp(Mathf.Lerp(distance[i], distance[i + 1], tx),
                Mathf.Lerp(distance[i + rasterCount], distance[i + rasterCount + 1], tx), tz);
            rough = Mathf.Lerp(Mathf.Lerp(roughness[i], roughness[i + 1], tx),
                Mathf.Lerp(roughness[i + rasterCount], roughness[i + rasterCount + 1], tx), tz);
        }

        /// <summary>Bays and headlands: three octaves, about ±38 m before the fjord boost.</summary>
        private float CoastNoise(float x, float z) =>
            (Mathf.PerlinNoise(x * (1f / 420f) + noiseX, z * (1f / 420f) + noiseZ) - 0.5f) * 52f +
            (Mathf.PerlinNoise(x * (1f / 120f) + noiseZ, z * (1f / 120f) - noiseX) - 0.5f) * 18f +
            (Mathf.PerlinNoise(x * (1f / 36f) - noiseX, z * (1f / 36f) + noiseZ) - 0.5f) * 7f;

        // ───────────────────────────── Terrain ─────────────────────────────

        /// <summary>Ground height: the first archipelago's beach and coastal hills, then plains and mountain ranges inland.</summary>
        public float Height(float x, float z, IslandBiome biome)
        {
            float inland = Inland(x, z);
            if (inland <= 0f) return Mathf.Max(-2.4f, -0.3f + inland * 0.3f);
            float noise = Mathf.PerlinNoise(x * 0.06f + noiseX + 43.19f, z * 0.06f + noiseZ + 81.71f);
            float fine = Mathf.PerlinNoise(x * 0.15f + noiseZ + 17.3f, z * 0.15f + noiseX + 5.9f);
            float inward = Mathf.Clamp01(inland / 22f);
            float h = -0.3f + 7.5f * Mathf.Pow(inward, 1.3f) + (noise - 0.5f) * 3f * inward + (fine - 0.5f) * 1.2f * inward;
            if (biome != IslandBiome.Tropical) h += 5f * inward * inward * inward * noise;
            float upland = Mathf.SmoothStep(0f, 1f, (inland - 25f) / 235f);
            if (upland <= 0f) return h;
            float ranges = Mathf.PerlinNoise(x * 0.0007f + noiseZ + 3.3f, z * 0.0007f + noiseX + 9.1f);
            float ridge = 1f - Mathf.Abs(2f * Mathf.PerlinNoise(x * 0.0028f + noiseX + 61.7f, z * 0.0028f + noiseZ + 12.9f) - 1f);
            return h + upland * (3f + 20f * ridge * ridge * Mathf.SmoothStep(0f, 1f, (ranges - 0.35f) / 0.35f));
        }

        /// <summary>Climate by latitude: ice in the far north and south, a warm band either side of the equator (reaching
        /// further south among the Polynesian islands), temperate coasts between, and Iceland's volcanic ground.</summary>
        public IslandBiome BiomeAt(float x, float z)
        {
            float u = x / Side + 0.5f, v = z / Side + 0.5f;
            if (v > 0.86f || v < 0.07f) return IslandBiome.Frozen;
            if (Near(u, v, 0.405f, 0.845f, 0.03f)) return IslandBiome.Volcanic;
            float southernEdge = u > 0.74f ? 0.15f : 0.235f;
            return v >= southernEdge && v <= 0.625f ? IslandBiome.Tropical : IslandBiome.Temperate;
        }

        /// <summary>An island's climate: its latitude's, with volcanoes common in the volcanic arcs (Japan, Iceland, the
        /// Antilles, Indonesia, Polynesia...) and rare elsewhere.</summary>
        public IslandBiome IslandBiomeAt(float x, float z, uint hash)
        {
            IslandBiome biome = BiomeAt(x, z);
            if (biome == IslandBiome.Frozen) return biome;
            float u = x / Side + 0.5f, v = z / Side + 0.5f;
            float chance = 0.04f;
            foreach (Zone zone in VolcanicZones)
                if (Near(u, v, zone.U, zone.V, zone.Radius)) chance = Mathf.Max(chance, zone.Weight);
            return (hash % 1000u) < (uint)(chance * 1000f) ? IslandBiome.Volcanic : biome;
        }

        // ───────────────────────────── Cells ─────────────────────────────

        /// <summary>Cell coordinates run from −45 to 45 on each axis; cell (0, 0) is centred on the origin.</summary>
        public const int LowerCell = -CellsPerAxis / 2;

        public Vector2 CellCentre(Vector2Int cell) => new Vector2(cell.x * CellSize, cell.y * CellSize);

        public bool InWorld(Vector2Int cell) =>
            cell.x >= LowerCell && cell.x < LowerCell + CellsPerAxis && cell.y >= LowerCell && cell.y < LowerCell + CellsPerAxis;

        /// <summary>True when any land shows in this cell, so it needs a terrain chunk.</summary>
        public bool IsLandCell(Vector2Int cell) =>
            InWorld(cell) && landCells[(cell.y - LowerCell) * CellsPerAxis + (cell.x - LowerCell)];

        private void ClassifyCells()
        {
            float half = CellSize * 0.5f;
            float reach = MaxCoastShift + half * 1.5f + 12f;
            for (int cz = 0; cz < CellsPerAxis; cz++)
            for (int cx = 0; cx < CellsPerAxis; cx++)
            {
                Vector2 centre = CellCentre(new Vector2Int(cx + LowerCell, cz + LowerCell));
                Sample(centre.x, centre.y, out float raw, out _);
                if (raw < -reach) continue;
                bool land = false;
                // Below −10 m the sea floor is flat at its deepest, so a neighbouring chunk's edge meets open water.
                for (int sz = 0; sz <= 6 && !land; sz++)
                for (int sx = 0; sx <= 6 && !land; sx++)
                    land = Inland(centre.x - half + sx * (CellSize / 6f), centre.y - half + sz * (CellSize / 6f)) > -10f;
                landCells[cz * CellsPerAxis + cx] = land;
            }
        }

        // ───────────────────────────── Raster ─────────────────────────────

        private void BuildRaster()
        {
            Piece[] pieces = CompilePieces(Side);
            for (int iz = 0; iz < rasterCount; iz++)
            for (int ix = 0; ix < rasterCount; ix++)
            {
                float x = rasterMin + ix * RasterStep, z = rasterMin + iz * RasterStep;
                float land = -MaxOffshore;
                float calm = 1f;
                // Land shapes blend into one coast first; seas and straits are then carved out of it.
                foreach (Piece piece in pieces)
                {
                    if (piece.Role != PieceRole.Land || !piece.Reaches(x, z)) continue;
                    land = SmoothMax(land, piece.Inland(x, z), Blend);
                }
                foreach (Piece piece in pieces)
                {
                    if (piece.Role == PieceRole.Land || !piece.Reaches(x, z)) continue;
                    float sea = piece.Inland(x, z);
                    land = Mathf.Min(land, -sea);
                    // Straits stay open: no coastline noise in or near them.
                    if (piece.Role == PieceRole.Strait)
                        calm = Mathf.Min(calm, Mathf.SmoothStep(0f, 1f, -sea / (piece.R1 * 2.5f)));
                }
                float v = z / Side + 0.5f;
                // Ragged, fjorded coasts in the far north and south.
                float rugged = 1f + 0.5f * Mathf.SmoothStep(0f, 1f, (v - 0.74f) / 0.12f) + 0.4f * Mathf.SmoothStep(0f, 1f, (0.2f - v) / 0.1f);
                int i = iz * rasterCount + ix;
                distance[i] = Mathf.Clamp(land, -MaxOffshore, MaxInland);
                roughness[i] = calm * rugged;
            }
        }

        private static float SmoothMax(float a, float b, float k)
        {
            float h = Mathf.Clamp01(0.5f + 0.5f * (a - b) / k);
            return Mathf.Lerp(b, a, h) + k * h * (1f - h) * 0.5f;
        }

        // ───────────────────────────── Helpers ─────────────────────────────

        private static bool Near(float u, float v, float cu, float cv, float radius)
        {
            float du = u - cu, dv = v - cv;
            return du * du + dv * dv <= radius * radius;
        }

        /// <summary>Map coordinates (0–1 west to east, south to north) of a world position.</summary>
        public Vector2 ToMap(Vector2 world) => new Vector2(world.x / Side + 0.5f, world.y / Side + 0.5f);
        public Vector2 FromMap(float u, float v) => new Vector2((u - 0.5f) * Side, (v - 0.5f) * Side);

        internal static uint Hash(uint a, uint b)
        {
            unchecked
            {
                uint h = a * 0x9E3779B1u ^ (b + 0x7F4A7C15u);
                h ^= h >> 15; h *= 0x2C1B3C6Du;
                h ^= h >> 12; h *= 0x297A2D39u;
                h ^= h >> 15;
                return h;
            }
        }

        internal static uint Hash(int seed, int x, int z) =>
            Hash(Hash((uint)seed, (uint)x * 0x85EBCA6Bu), (uint)z * 0xC2B2AE35u);

        internal static float Unit(uint hash) => (hash & 0xFFFFFF) / 16777216f;
    }
}
