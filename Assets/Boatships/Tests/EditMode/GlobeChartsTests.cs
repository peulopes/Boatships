using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Boatships.Tests
{
    /// <summary>The globe's charts (fog of war) save format and the nations' map colours and names.</summary>
    public sealed class GlobeChartsTests
    {
        [Test]
        public void ChartsSurviveRunLengthEncoding()
        {
            var grid = new bool[64 * 64];
            for (int i = 0; i < grid.Length; i++) grid[i] = (i * 7 / 13 + i / 64) % 3 == 0;
            ChartsState state = JsonUtility.FromJson<ChartsState>(JsonUtility.ToJson(BoatshipsCharts.Encode(grid)));
            var restored = new bool[grid.Length];
            Assert.IsTrue(BoatshipsCharts.Decode(state, restored));
            CollectionAssert.AreEqual(grid, restored);
        }

        [Test]
        public void FullyChartedAndUnchartedGridsEncodeAsSingleRuns()
        {
            var blank = new bool[16 * 16];
            CollectionAssert.AreEqual(new[] { 256 }, BoatshipsCharts.Encode(blank).runs);
            var full = new bool[16 * 16];
            for (int i = 0; i < full.Length; i++) full[i] = true;
            // Runs alternate starting uncharted, so a fully charted grid opens with an empty uncharted run.
            CollectionAssert.AreEqual(new[] { 0, 256 }, BoatshipsCharts.Encode(full).runs);
        }

        [Test]
        public void ChartsThatDoNotFitTheGridAreRefusedAndLeaveItUntouched()
        {
            var grid = new bool[16 * 16];
            grid[5] = true;
            Assert.IsFalse(BoatshipsCharts.Decode(null, grid));
            Assert.IsFalse(BoatshipsCharts.Decode(new ChartsState { size = 8, runs = new[] { 64 } }, grid));
            Assert.IsFalse(BoatshipsCharts.Decode(new ChartsState { size = 16, runs = new[] { 100, 100 } }, grid));
            Assert.IsFalse(BoatshipsCharts.Decode(new ChartsState { size = 16, runs = new[] { 300, -44 } }, grid));
            Assert.IsFalse(BoatshipsCharts.Decode(new ChartsState { version = 2, size = 16, runs = new[] { 256 } }, grid));
            Assert.IsTrue(grid[5]);
        }

        [Test]
        public void EveryNationHasItsOwnMapColourAndName()
        {
            var colours = new HashSet<Color>();
            var names = new HashSet<string>();
            for (ContinentRegion region = ContinentRegion.Polynesia; region <= ContinentRegion.NorthPole; region++)
            {
                Assert.IsTrue(colours.Add(ContinentLayout.MapColour(region)), region + " shares its map colour.");
                Assert.IsTrue(names.Add(ContinentLayout.Demonym(region)), region + " shares its demonym.");
                Assert.IsFalse(string.IsNullOrEmpty(GlobeGeography.CapitalName(region)), region + " has no capital.");
            }
            Assert.IsFalse(colours.Contains(ContinentLayout.MapColour(ContinentRegion.None)), "Free cities look like a nation's.");
        }
    }
}
