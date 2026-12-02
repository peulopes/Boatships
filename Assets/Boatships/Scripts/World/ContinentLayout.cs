using UnityEngine;

namespace Boatships
{
    /// <summary>The regions of the world, each with one city on the continent. Values are part of world
    /// generation and saved island data: append, never reorder.</summary>
    public enum ContinentRegion
    {
        None = 0, Polynesia = 1, Africa = 2, Iberia = 3, China = 4, Japan = 5,
        Britain = 6, America = 7, Scandinavia = 8, NorthPole = 9
    }

    /// <summary>The campaign world's continent: a long north–south landmass down the middle of the map, one region per
    /// cell row from Polynesia in the far south to the North Pole in the far north, each with its harbour city. Straits
    /// cut it into several shores so ships can cross between the eastern and western seas. Islands surround it.
    /// Pure functions of seed and position, so terrain, navigation and the world map always agree.</summary>
    public static class ContinentLayout
    {
        /// <summary>One row per region, so the campaign grid is nine cells on a side (rows −4 … 4).</summary>
        public const int CellsPerAxis = 9;
        public const int Column = 0;
        public const int RegionCount = 9;

        /// <summary>Where the continent is cut by open water, in cell rows (the boundary between two regions).</summary>
        private static readonly float[] StraitRows = { -3.5f, -2.5f, -0.5f, 0.5f, 1.5f };
        private const float StraitHalfWidth = 9f;
        private const float StraitShoulder = 20f;
        private const float NarrowestHalfWidth = 20f;
        private const float WidestHalfWidth = 30f;
        private const float SpineSwing = 9f;

        /// <summary>The region whose city stands in this cell of a continent world, or None.</summary>
        public static ContinentRegion RegionAt(Vector2Int cell)
        {
            if (cell.x != Column || Mathf.Abs(cell.y) > RegionCount / 2) return ContinentRegion.None;
            return (ContinentRegion)(cell.y + RegionCount / 2 + 1);
        }

        public static int Row(ContinentRegion region) => (int)region - RegionCount / 2 - 1;

        public static string Name(ContinentRegion region)
        {
            switch (region)
            {
                case ContinentRegion.Polynesia: return "Polynesia";
                case ContinentRegion.Africa: return "Africa";
                case ContinentRegion.Iberia: return "Iberia";
                case ContinentRegion.China: return "China";
                case ContinentRegion.Japan: return "Japan";
                case ContinentRegion.Britain: return "Britain";
                case ContinentRegion.America: return "America";
                case ContinentRegion.Scandinavia: return "Scandinavia";
                case ContinentRegion.NorthPole: return "North Pole";
                default: return "";
            }
        }

        /// <summary>The port faction (0 Merchant League, 1 Royal Navy, 2 Free Ports) that holds each city at the start.</summary>
        public static int Faction(ContinentRegion region)
        {
            switch (region)
            {
                case ContinentRegion.Africa: case ContinentRegion.China: case ContinentRegion.Scandinavia: return 0;
                case ContinentRegion.Iberia: case ContinentRegion.Japan: case ContinentRegion.Britain: return 1;
                default: return 2;
            }
        }

        /// <summary>Warm in the south, ice in the north; Japan's coast is volcanic.</summary>
        public static IslandBiome Biome(ContinentRegion region)
        {
            switch (region)
            {
                case ContinentRegion.Japan: return IslandBiome.Volcanic;
                case ContinentRegion.Scandinavia: case ContinentRegion.NorthPole: return IslandBiome.Frozen;
                default: return IslandBiome.Tropical;
            }
        }

        /// <summary>Islands share their latitude's climate: tropical seas in the south, pack ice in the north.</summary>
        public static IslandBiome IslandBiomeAt(int row, uint hash)
        {
            if (row >= 3) return IslandBiome.Frozen;
            if (row >= -1 && row <= 1 && hash % 10u < 4u) return IslandBiome.Volcanic;
            return IslandBiome.Tropical;
        }

        /// <summary>Cities alternate between the eastern and western shores, so both seas have harbours.</summary>
        public static float HarbourYaw(ContinentRegion region) => (int)region % 2 == 1 ? 90f : 270f;

        /// <summary>The nation's colour on the world map; gold (free cities) for None. Each also reads well on the dark sea.</summary>
        public static Color MapColour(ContinentRegion region)
        {
            switch (region)
            {
                case ContinentRegion.Polynesia: return new Color(0.2f, 0.8f, 0.75f);
                case ContinentRegion.Africa: return new Color(0.95f, 0.55f, 0.2f);
                case ContinentRegion.Iberia: return new Color(0.75f, 0.35f, 0.85f);
                case ContinentRegion.China: return new Color(0.35f, 0.75f, 0.3f);
                case ContinentRegion.Japan: return new Color(0.95f, 0.5f, 0.6f);
                case ContinentRegion.Britain: return new Color(0.35f, 0.5f, 1f);
                case ContinentRegion.America: return new Color(0.85f, 0.65f, 0.45f);
                case ContinentRegion.Scandinavia: return new Color(0.55f, 0.85f, 1f);
                case ContinentRegion.NorthPole: return new Color(0.92f, 0.95f, 1f);
                default: return new Color(1f, 0.8f, 0.25f);
            }
        }

        /// <summary>"Japanese", "Norse": the adjective for a nation's ports and people.</summary>
        public static string Demonym(ContinentRegion region)
        {
            switch (region)
            {
                case ContinentRegion.Polynesia: return "Polynesian";
                case ContinentRegion.Africa: return "Swahili";
                case ContinentRegion.Iberia: return "Iberian";
                case ContinentRegion.China: return "Chinese";
                case ContinentRegion.Japan: return "Japanese";
                case ContinentRegion.Britain: return "British";
                case ContinentRegion.America: return "American";
                case ContinentRegion.Scandinavia: return "Norse";
                case ContinentRegion.NorthPole: return "Arctic";
                default: return "Free";
            }
        }

        // ───────────────────────────── Shape ─────────────────────────────

        /// <summary>East–west position of the continent's middle at a latitude. It swings between cities but runs
        /// straight through every city's cell centre, so each city's two shores are the same distance away.</summary>
        public static float Spine(int seed, float z, float cellSize)
        {
            float wander = 0.5f + Mathf.PerlinNoise(z * 0.011f + seed * 0.00021f + 3.1f, 41.7f);
            return SpineSwing * wander * Mathf.Sin(Mathf.PI * z / Mathf.Max(1f, cellSize));
        }

        /// <summary>How far land reaches either side of the spine; negative in the straits (open water).</summary>
        public static float HalfWidth(int seed, float z, float cellSize)
        {
            float width = Mathf.Lerp(NarrowestHalfWidth, WidestHalfWidth, Mathf.PerlinNoise(z * 0.017f - seed * 0.00017f + 8.9f, 12.3f));
            float open = 1f;
            foreach (float row in StraitRows)
            {
                float distance = Mathf.Abs(z - row * cellSize);
                open = Mathf.Min(open, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(StraitHalfWidth, StraitHalfWidth + StraitShoulder, distance)));
            }
            return Mathf.Lerp(-12f, width, open);
        }

        /// <summary>Metres inland from the coast (negative out at sea).</summary>
        public static float Inland(int seed, float x, float z, float cellSize) =>
            HalfWidth(seed, z, cellSize) - Mathf.Abs(x - Spine(seed, z, cellSize));

        /// <summary>Ground height: a beach at the coast (just under water at the coastline itself), rising to hills
        /// and, in the cold north and volcanic Japan, to mountains.</summary>
        public static float Height(int seed, float x, float z, float cellSize, IslandBiome biome)
        {
            float inland = Inland(seed, x, z, cellSize);
            if (inland <= 0f) return Mathf.Max(-2.4f, -0.3f + inland * 0.3f);
            float noise = Mathf.PerlinNoise(x * 0.06f + seed * 0.00017f + 43.19f, z * 0.06f - seed * 0.00013f + 81.71f);
            float fine = Mathf.PerlinNoise(x * 0.15f + seed * 0.00011f + 17.3f, z * 0.15f - seed * 0.00019f + 5.9f);
            float inward = Mathf.Clamp01(inland / 22f);
            float h = -0.3f + 7.5f * Mathf.Pow(inward, 1.3f) + (noise - 0.5f) * 3f * inward + (fine - 0.5f) * 1.2f * inward;
            if (biome != IslandBiome.Tropical) h += 5f * Mathf.Pow(inward, 3f) * noise;
            return h;
        }

        // ───────────────────────────── Navigation ─────────────────────────────

        /// <summary>Moves a point that lies on the continent (or within <paramref name="clearance"/> of its coast)
        /// straight out to sea, east or west, whichever is nearer.</summary>
        public static Vector2 PushOut(int seed, Vector2 p, float cellSize, float clearance)
        {
            float halfWidth = HalfWidth(seed, p.y, cellSize);
            if (halfWidth + clearance <= 0f) return p;
            float spine = Spine(seed, p.y, cellSize);
            float offset = p.x - spine;
            float limit = halfWidth + clearance;
            if (Mathf.Abs(offset) >= limit) return p;
            return new Vector2(spine + (offset >= 0f ? 1f : -1f) * limit, p.y);
        }

        /// <summary>Where to sail first to get from <paramref name="from"/> to <paramref name="to"/>: the goal itself
        /// when the way is open, otherwise the mouth of the strait that makes the shortest passage.</summary>
        public static Vector2 RouteGoal(int seed, Vector2 from, Vector2 to, float cellSize)
        {
            float a = from.x - Spine(seed, from.y, cellSize);
            float b = to.x - Spine(seed, to.y, cellSize);
            if (a * b > 0f) return to; // same side of the continent
            float t = Mathf.Abs(a - b) > 1e-4f ? a / (a - b) : 0.5f;
            float crossing = Mathf.Lerp(from.y, to.y, Mathf.Clamp01(t));
            if (HalfWidth(seed, crossing, cellSize) <= 0f) return to; // the line already runs through a strait
            Vector2 best = to;
            float shortest = float.MaxValue;
            foreach (float row in StraitRows)
            {
                float z = row * cellSize;
                Vector2 mouth = new Vector2(Spine(seed, z, cellSize), z);
                float length = Vector2.Distance(from, mouth) + Vector2.Distance(mouth, to);
                if (length >= shortest) continue;
                shortest = length; best = mouth;
            }
            return best;
        }
    }
}
