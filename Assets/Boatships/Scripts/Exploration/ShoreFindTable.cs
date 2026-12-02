using System.Collections.Generic;
using UnityEngine;

namespace Boatships
{
    /// <summary>Things a landing party can find on an island. Values are saved inside claim keys: append, never reorder.</summary>
    public enum ShoreFindKind { Driftwood, Flotsam, Forage, Castaway, Shrine, PirateCache }

    /// <summary>Which finds an island offers, and how much they are worth. Free of scene objects for Edit Mode tests.</summary>
    public static class ShoreFindTable
    {
        /// <summary>Driftwood washes up, fruit ripens and castaways drift ashore again after this many days.</summary>
        public const int RegrowDays = 6;
        public const float CastawayChance = 0.3f;
        public const float FlotsamChance = 0.6f;

        /// <summary>Which regrowth period a campaign day falls in; finds claimed in an earlier period are back.</summary>
        public static int Cycle(int day) => Mathf.Max(0, day - 1) / RegrowDays;

        /// <summary>Found once and gone for good (the others come back each period).</summary>
        public static bool IsPermanent(ShoreFindKind kind) => kind == ShoreFindKind.Shrine;

        /// <summary>Lies on the beach where the tide leaves it, rather than inland.</summary>
        public static bool OnBeach(ShoreFindKind kind) => kind == ShoreFindKind.Driftwood || kind == ShoreFindKind.Flotsam;

        /// <summary>The finds of one island for one regrowth period, in a fixed order (their index names them in saves).</summary>
        public static void Roll(IslandKind island, IslandBiome biome, System.Random random, List<ShoreFindKind> result)
        {
            result.Clear();
            int driftwood = 1 + random.Next(0, 3);
            for (int i = 0; i < driftwood; i++) result.Add(ShoreFindKind.Driftwood);
            int flotsam = (random.NextDouble() < FlotsamChance ? 1 : 0) + (island == IslandKind.TreasureSite ? 1 : 0);
            for (int i = 0; i < flotsam; i++) result.Add(ShoreFindKind.Flotsam);
            // Little grows on a volcano's ash slopes.
            int forage = biome == IslandBiome.Volcanic ? random.Next(0, 2) : 1 + random.Next(0, 2);
            for (int i = 0; i < forage; i++) result.Add(ShoreFindKind.Forage);
            if (island == IslandKind.Deserted && random.NextDouble() < CastawayChance) result.Add(ShoreFindKind.Castaway);
            if (island == IslandKind.TreasureSite) result.Add(ShoreFindKind.Shrine);
            if (island == IslandKind.PirateBaseSite) result.Add(ShoreFindKind.PirateCache);
        }

        public static int DriftwoodPlanks(System.Random random) => 2 + random.Next(0, 3);
        public static int ForagedRations(System.Random random) => 3 + random.Next(0, 4);
        public static int PirateGuards(int tier) => 2 + Mathf.Clamp(tier, 1, 5) / 2;
        public static int CacheGold(int tier, System.Random random) => 120 + random.Next(0, 140) + Mathf.Clamp(tier, 1, 5) * 30;

        /// <summary>What foraging means on each kind of island, for prompts.</summary>
        public static string ForagePrompt(IslandBiome biome)
        {
            switch (biome)
            {
                case IslandBiome.Frozen: return "Collect seabird eggs";
                case IslandBiome.Volcanic: return "Gather healing herbs";
                case IslandBiome.Temperate: return "Gather berries and mushrooms";
                default: return "Gather coconuts and fruit";
            }
        }
    }
}
