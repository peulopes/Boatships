using NUnit.Framework;
using UnityEngine;

namespace Boatships.Tests
{
    public sealed class ContinentLayoutTests
    {
        private const int Seed = 847291;
        private const float Cell = 90f;

        [Test]
        public void RegionsRunFromPolynesiaInTheSouthToTheNorthPoleInTheNorth()
        {
            ContinentRegion[] southToNorth =
            {
                ContinentRegion.Polynesia, ContinentRegion.Africa, ContinentRegion.Iberia, ContinentRegion.China, ContinentRegion.Japan,
                ContinentRegion.Britain, ContinentRegion.America, ContinentRegion.Scandinavia, ContinentRegion.NorthPole
            };
            for (int i = 0; i < southToNorth.Length; i++)
            {
                Assert.AreEqual(southToNorth[i], ContinentLayout.RegionAt(new Vector2Int(ContinentLayout.Column, i - 4)));
                Assert.AreEqual(i - 4, ContinentLayout.Row(southToNorth[i]));
            }
            Assert.AreEqual(ContinentRegion.None, ContinentLayout.RegionAt(new Vector2Int(1, 0)));
            Assert.AreEqual(ContinentRegion.None, ContinentLayout.RegionAt(new Vector2Int(0, 5)));
        }

        [Test]
        public void EachFactionHoldsThreeCities()
        {
            int[] count = new int[3];
            for (int row = -4; row <= 4; row++)
                count[ContinentLayout.Faction(ContinentLayout.RegionAt(new Vector2Int(0, row)))]++;
            CollectionAssert.AreEqual(new[] { 3, 3, 3 }, count);
        }

        [Test]
        public void TheSpineRunsThroughEveryCityCentreSoBothShoresAreEquallyFar()
        {
            for (int row = -4; row <= 4; row++)
                Assert.AreEqual(0f, ContinentLayout.Spine(Seed, row * Cell, Cell), 1e-3f);
        }

        [Test]
        public void CitiesStandOnLandAndTheStraitsAreOpenWater()
        {
            for (int row = -4; row <= 4; row++)
            {
                float halfWidth = ContinentLayout.HalfWidth(Seed, row * Cell, Cell);
                Assert.That(halfWidth, Is.InRange(19.9f, 30.1f), "row " + row);
                Assert.Greater(ContinentLayout.Height(Seed, 0f, row * Cell, Cell, IslandBiome.Tropical), 0f);
            }
            foreach (float strait in new[] { -3.5f, -2.5f, -0.5f, 0.5f, 1.5f })
            {
                Assert.Less(ContinentLayout.HalfWidth(Seed, strait * Cell, Cell), 0f);
                Assert.Less(ContinentLayout.Height(Seed, 0f, strait * Cell, Cell, IslandBiome.Tropical), 0f);
            }
            Assert.Less(ContinentLayout.Height(Seed, 60f, 0f, Cell, IslandBiome.Tropical), 0f);
        }

        [Test]
        public void ShipsArePushedOffTheContinentToTheNearerSea()
        {
            float clearance = 3f;
            float halfWidth = ContinentLayout.HalfWidth(Seed, 0f, Cell);
            Vector2 pushed = ContinentLayout.PushOut(Seed, new Vector2(5f, 0f), Cell, clearance);
            Assert.AreEqual(halfWidth + clearance, pushed.x, 1e-3f);
            Vector2 west = ContinentLayout.PushOut(Seed, new Vector2(-5f, 0f), Cell, clearance);
            Assert.AreEqual(-(halfWidth + clearance), west.x, 1e-3f);
            Vector2 atSea = new Vector2(70f, 0f);
            Assert.AreEqual(atSea, ContinentLayout.PushOut(Seed, atSea, Cell, clearance));
        }

        [Test]
        public void CrossingTheContinentGoesByWayOfAStrait()
        {
            Vector2 east = new Vector2(60f, -1.5f * Cell + 10f), west = new Vector2(-60f, -1.5f * Cell - 10f);
            Vector2 waypoint = ContinentLayout.RouteGoal(Seed, east, west, Cell);
            Assert.AreNotEqual(west, waypoint);
            Assert.Less(ContinentLayout.HalfWidth(Seed, waypoint.y, Cell), 0f, "the waypoint lies in a strait");
            Vector2 alsoEast = new Vector2(70f, 2f * Cell);
            Assert.AreEqual(alsoEast, ContinentLayout.RouteGoal(Seed, east, alsoEast, Cell));
        }

        [Test]
        public void HarboursAlternateBetweenTheEasternAndWesternShores()
        {
            Assert.AreNotEqual(ContinentLayout.HarbourYaw(ContinentRegion.Polynesia), ContinentLayout.HarbourYaw(ContinentRegion.Africa));
            Assert.AreEqual(ContinentLayout.HarbourYaw(ContinentRegion.Polynesia), ContinentLayout.HarbourYaw(ContinentRegion.Iberia));
        }
    }
}
