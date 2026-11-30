using NUnit.Framework;
using UnityEngine;

namespace Boatships.Tests
{
    public sealed class RegionalHullsTests
    {
        private static readonly ContinentRegion[] Regions =
        {
            ContinentRegion.Polynesia, ContinentRegion.Africa, ContinentRegion.Iberia, ContinentRegion.China, ContinentRegion.Japan,
            ContinentRegion.Britain, ContinentRegion.America, ContinentRegion.Scandinavia, ContinentRegion.NorthPole
        };

        [Test]
        public void EveryRegionHasASailableClassThatIsFoundAgainByItsId()
        {
            foreach (ContinentRegion region in Regions)
            {
                HullDefinition hull = BoatshipsRegionalHulls.Definition(region);
                Assert.IsNotNull(hull, region.ToString());
                Assert.AreSame(hull, BoatshipsRegionalHulls.Definition(region), "made once");
                Assert.AreEqual(region, BoatshipsRegionalHulls.RegionOf(hull));
                Assert.AreSame(hull, BoatshipsRegionalHulls.FromId(hull.HullId));
            }
            Assert.IsNull(BoatshipsRegionalHulls.Definition(ContinentRegion.None));
            Assert.IsNull(BoatshipsRegionalHulls.FromId("starter_sloop"));
        }

        [Test]
        public void EveryClassHasMastRudderHelmAndGunPortsStandingOnItsDeck()
        {
            foreach (ContinentRegion region in Regions)
            {
                HullDefinition hull = BoatshipsRegionalHulls.Definition(region);
                Assert.IsTrue(BoatshipsRegionalHulls.TryGetClass(region, out RegionalShipClass shipClass));
                Assert.AreEqual(1, hull.CountSlots(HullHardpointType.Mast));
                Assert.AreEqual(1, hull.CountSlots(HullHardpointType.Rudder));
                Assert.AreEqual(1, hull.CountSlots(HullHardpointType.Helm));
                Assert.AreEqual(shipClass.GunsPerSide * 2, hull.CountSlots(HullHardpointType.Cannon));
                foreach (HullHardpoint slot in hull.Hardpoints)
                {
                    if (!slot.OnDeck) continue;
                    int x = Mathf.RoundToInt(slot.localPosition.x / hull.BlockSize + (hull.Width - 1) * 0.5f);
                    int z = Mathf.RoundToInt(slot.localPosition.z / hull.BlockSize + (hull.Length - 1) * 0.5f);
                    Assert.IsTrue(hull.IsDeckCell(x, z), region + " " + slot.id + " is off the deck");
                }
            }
        }

        [Test]
        public void ShipsTakeTheClassOfTheWatersTheySailIn()
        {
            Assert.AreEqual(ContinentRegion.Polynesia, BoatshipsRegionalHulls.RegionOfWaters(new Vector3(200f, 0f, -360f), 90f));
            Assert.AreEqual(ContinentRegion.Japan, BoatshipsRegionalHulls.RegionOfWaters(new Vector3(-150f, 0f, 20f), 90f));
            Assert.AreEqual(ContinentRegion.NorthPole, BoatshipsRegionalHulls.RegionOfWaters(new Vector3(0f, 0f, 900f), 90f));
        }

        [Test]
        public void StretchComparesHullSizes()
        {
            HullDefinition frigate = BoatshipsRegionalHulls.Definition(ContinentRegion.Britain);
            HullDefinition longship = BoatshipsRegionalHulls.Definition(ContinentRegion.Scandinavia);
            Vector3 stretch = BoatshipsRegionalHulls.Stretch(longship, frigate);
            Assert.AreEqual(13f / 9f, stretch.x, 1e-4f);
            Assert.AreEqual(2f, stretch.y, 1e-4f);
            Assert.AreEqual(1f, stretch.z, 1e-4f);
        }
    }
}
