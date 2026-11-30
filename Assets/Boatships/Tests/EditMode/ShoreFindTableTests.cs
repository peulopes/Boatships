using System.Collections.Generic;
using NUnit.Framework;

namespace Boatships.Tests
{
    public sealed class ShoreFindTableTests
    {
        private static List<ShoreFindKind> Roll(IslandKind island, IslandBiome biome, int seed)
        {
            var result = new List<ShoreFindKind>();
            ShoreFindTable.Roll(island, biome, new System.Random(seed), result);
            return result;
        }

        [Test]
        public void EveryIslandHasDriftwoodOnItsBeaches()
        {
            for (int seed = 0; seed < 50; seed++)
                Assert.Contains(ShoreFindKind.Driftwood, Roll(IslandKind.Deserted, IslandBiome.Tropical, seed));
        }

        [Test]
        public void ShrinesAreOnlyOnTreasureIslesAndCachesOnlyOnPirateHavens()
        {
            for (int seed = 0; seed < 50; seed++)
            {
                List<ShoreFindKind> deserted = Roll(IslandKind.Deserted, IslandBiome.Frozen, seed);
                Assert.IsFalse(deserted.Contains(ShoreFindKind.Shrine));
                Assert.IsFalse(deserted.Contains(ShoreFindKind.PirateCache));
                Assert.Contains(ShoreFindKind.Shrine, Roll(IslandKind.TreasureSite, IslandBiome.Tropical, seed));
                Assert.Contains(ShoreFindKind.PirateCache, Roll(IslandKind.PirateBaseSite, IslandBiome.Volcanic, seed));
                Assert.IsFalse(Roll(IslandKind.PirateBaseSite, IslandBiome.Tropical, seed).Contains(ShoreFindKind.Castaway));
            }
        }

        [Test]
        public void TheSameIslandAndPeriodAlwaysRollsTheSameFinds()
        {
            CollectionAssert.AreEqual(Roll(IslandKind.TreasureSite, IslandBiome.Frozen, 1234), Roll(IslandKind.TreasureSite, IslandBiome.Frozen, 1234));
        }

        [Test]
        public void FindsComeBackEveryRegrowthPeriod()
        {
            Assert.AreEqual(0, ShoreFindTable.Cycle(1));
            Assert.AreEqual(0, ShoreFindTable.Cycle(ShoreFindTable.RegrowDays));
            Assert.AreEqual(1, ShoreFindTable.Cycle(ShoreFindTable.RegrowDays + 1));
            Assert.IsTrue(ShoreFindTable.IsPermanent(ShoreFindKind.Shrine));
            Assert.IsFalse(ShoreFindTable.IsPermanent(ShoreFindKind.Driftwood));
        }

        [Test]
        public void TougherSeasMeanMoreGuardsAndARicherCache()
        {
            Assert.GreaterOrEqual(ShoreFindTable.PirateGuards(5), ShoreFindTable.PirateGuards(1));
            Assert.Greater(ShoreFindTable.CacheGold(5, new System.Random(7)), ShoreFindTable.CacheGold(1, new System.Random(7)));
        }
    }
}
