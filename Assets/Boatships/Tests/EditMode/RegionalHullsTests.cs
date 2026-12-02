using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Boatships.Tests
{
    public sealed class RegionalHullsTests
    {
        [Test]
        public void EveryRegionSailsThreeClassesFromSmallToLarge()
        {
            var fleet = new List<RegionalShipClass>();
            Assert.AreEqual(9, BoatshipsRegionalHulls.FleetRegions.Count);
            foreach (ContinentRegion region in BoatshipsRegionalHulls.FleetRegions)
            {
                BoatshipsRegionalHulls.Fleet(region, fleet);
                Assert.AreEqual(3, fleet.Count, region.ToString());
                for (int i = 0; i < fleet.Count; i++)
                {
                    Assert.IsNotNull(fleet[i], region + " " + i);
                    Assert.AreEqual((ShipSize)i, fleet[i].Size, fleet[i].Id);
                    Assert.IsTrue(BoatshipsRegionalHulls.InFleet(region, fleet[i]), fleet[i].Id);
                    Assert.AreSame(fleet[i], BoatshipsRegionalHulls.FleetClass(region, (ShipSize)i));
                }
                for (int i = 1; i < fleet.Count; i++)
                {
                    RegionalShipClass smaller = fleet[i - 1], larger = fleet[i];
                    string pair = smaller.Id + " → " + larger.Id + ": ";
                    Assert.Less(larger.Turning, smaller.Turning, pair + "turning");
                    Assert.Less(larger.Acceleration, smaller.Acceleration, pair + "acceleration");
                    Assert.Greater(larger.GunsPerSide, smaller.GunsPerSide, pair + "guns");
                    Assert.Greater(larger.CrewNeeded, smaller.CrewNeeded, pair + "hands needed");
                    Assert.Greater(larger.CrewRoom, smaller.CrewRoom, pair + "crew room");
                    Assert.Greater(larger.Hold, smaller.Hold, pair + "hold");
                    Assert.Greater(larger.Price, smaller.Price, pair + "price");
                    Assert.Greater(Toughness(larger), Toughness(smaller), pair + "hull strength");
                }
            }
        }

        [Test]
        public void EveryClassIsFoundAgainByItsIdAndHull()
        {
            int count = 0;
            foreach (RegionalShipClass vessel in BoatshipsRegionalHulls.All)
            {
                count++;
                HullDefinition hull = BoatshipsRegionalHulls.Definition(vessel);
                Assert.IsNotNull(hull, vessel.Id);
                Assert.AreSame(hull, BoatshipsRegionalHulls.Definition(vessel), "made once");
                Assert.AreSame(vessel, BoatshipsRegionalHulls.Find(vessel.Id));
                Assert.AreSame(vessel, BoatshipsRegionalHulls.ClassOf(hull));
                Assert.AreSame(hull, BoatshipsRegionalHulls.FromHullId(vessel.HullId));
                Assert.IsFalse(vessel.Legacy, vessel.Id);
            }
            Assert.AreEqual(26, count, "nine regions of three, one knarr shared by two");
            Assert.AreEqual(BoatshipsRegionalHulls.SloopHullId, BoatshipsRegionalHulls.Find("sloop").HullId);
            Assert.AreSame(BoatshipsRegionalHulls.FleetClass(ContinentRegion.Scandinavia, ShipSize.Medium),
                BoatshipsRegionalHulls.FleetClass(ContinentRegion.NorthPole, ShipSize.Medium), "one knarr");
            Assert.IsNull(BoatshipsRegionalHulls.Find("no_such_ship"));
            Assert.IsNull(BoatshipsRegionalHulls.FromHullId("no_such_hull"));
            Assert.IsNull(BoatshipsRegionalHulls.FleetClass(ContinentRegion.None, ShipSize.Small));
        }

        [Test]
        public void OlderSavesKeepTheirRegionsSingleClass()
        {
            foreach (ContinentRegion region in BoatshipsRegionalHulls.FleetRegions)
            {
                RegionalShipClass legacy = BoatshipsRegionalHulls.LegacyClass(region);
                Assert.IsNotNull(legacy, region.ToString());
                Assert.IsTrue(legacy.Legacy);
                Assert.AreEqual("regional_" + region.ToString().ToLowerInvariant(), legacy.HullId);
                HullDefinition hull = BoatshipsRegionalHulls.FromHullId(legacy.HullId);
                Assert.IsNotNull(hull, legacy.HullId);
                Assert.AreSame(legacy, BoatshipsRegionalHulls.ClassOf(hull));
                var record = new EncounterRecord { region = region, regionChosen = true };
                Assert.AreSame(legacy, record.VesselClass, "a record saved before tiered fleets");
            }
            Assert.IsNull(new EncounterRecord().VesselClass, "a classic template sloop");
        }

        [Test]
        public void EveryClassHasItsMastRudderHelmGunsAndFittingsOnItsDeck()
        {
            foreach (RegionalShipClass vessel in BoatshipsRegionalHulls.All)
            {
                HullDefinition hull = BoatshipsRegionalHulls.Definition(vessel);
                Assert.AreEqual(1, hull.CountSlots(HullHardpointType.Mast), vessel.Id);
                Assert.AreEqual(1, hull.CountSlots(HullHardpointType.Rudder), vessel.Id);
                Assert.AreEqual(1, hull.CountSlots(HullHardpointType.Helm), vessel.Id);
                Assert.AreEqual(vessel.GunsPerSide * 2, hull.CountSlots(HullHardpointType.Cannon), vessel.Id);
                Assert.AreEqual(vessel.FittingSlots, hull.CountSlots(HullHardpointType.Upgrade), vessel.Id);
                foreach (HullHardpoint slot in hull.Hardpoints)
                {
                    if (!slot.OnDeck) continue;
                    int x = Mathf.RoundToInt(slot.localPosition.x / hull.BlockSize + (hull.Width - 1) * 0.5f);
                    int z = Mathf.RoundToInt(slot.localPosition.z / hull.BlockSize + (hull.Length - 1) * 0.5f);
                    Assert.IsTrue(hull.IsDeckCell(x, z), vessel.Id + " " + slot.id + " is off the deck");
                }
            }
        }

        [Test]
        public void EncountersMostlySailTheirOwnWatersShipsSizedByKind()
        {
            var random = new System.Random(1234);
            const int Trials = 2000;
            int home = 0;
            for (int i = 0; i < Trials; i++)
            {
                RegionalShipClass vessel = BoatshipsRegionalHulls.ChooseForEncounter(ContinentRegion.Japan, EncounterKind.Patrol, random);
                Assert.IsNotNull(vessel);
                if (BoatshipsRegionalHulls.InFleet(ContinentRegion.Japan, vessel)) home++;
            }
            Assert.Greater(home, Trials * 0.62f, "most ships come from their own waters");
            Assert.Less(home, Trials * 0.78f, "some come from other regions");
            Assert.AreEqual(ShipSize.Large, BoatshipsRegionalHulls.SizeFor(EncounterKind.ManOfWar, 0.0));
            Assert.AreEqual(ShipSize.Small, BoatshipsRegionalHulls.SizeFor(EncounterKind.Raider, 0.1));
            Assert.AreNotEqual(ShipSize.Large, BoatshipsRegionalHulls.SizeFor(EncounterKind.Raider, 0.99));
            Assert.AreNotEqual(ShipSize.Small, BoatshipsRegionalHulls.SizeFor(EncounterKind.Brig, 0.0));
            Assert.IsNull(BoatshipsRegionalHulls.ChooseForEncounter(ContinentRegion.None, EncounterKind.Patrol, random));
        }

        [Test]
        public void UndermannedShipsSailWorseAndBatteredOnesFetchLess()
        {
            Assert.AreEqual(1f, BoatshipsRegionalHulls.ManningFactor(8, 8));
            Assert.AreEqual(1f, BoatshipsRegionalHulls.ManningFactor(12, 8), "extra hands do not help");
            Assert.AreEqual(0.75f, BoatshipsRegionalHulls.ManningFactor(4, 8), 1e-5f);
            Assert.AreEqual(0.5f, BoatshipsRegionalHulls.ManningFactor(0, 8), 1e-5f);
            RegionalShipClass frigate = BoatshipsRegionalHulls.Find("frigate");
            Assert.AreEqual(frigate.Price / 2, BoatshipsRegionalHulls.TradeInValue(frigate, 1f));
            Assert.Less(BoatshipsRegionalHulls.TradeInValue(frigate, 0.3f), BoatshipsRegionalHulls.TradeInValue(frigate, 1f));
            Assert.AreEqual(0, BoatshipsRegionalHulls.TradeInValue(null, 1f));
            Assert.Less(BoatshipsRegionalHulls.PrizeBaseValue(frigate), BoatshipsRegionalHulls.TradeInValue(frigate, 1f));
        }

        [Test]
        public void DeeperHullsRideHigherAndRaftsLower()
        {
            Assert.AreEqual(0f, BoatshipsRegionalHulls.FloatOffset(BoatshipsRegionalHulls.Definition(BoatshipsRegionalHulls.Find("sloop"))), 1e-5f);
            Assert.Greater(BoatshipsRegionalHulls.FloatOffset(BoatshipsRegionalHulls.Definition(BoatshipsRegionalHulls.Find("bao_chuan"))), 0f);
            Assert.Less(BoatshipsRegionalHulls.FloatOffset(BoatshipsRegionalHulls.Definition(BoatshipsRegionalHulls.Find("balsa_raft"))), 0f);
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
            HullDefinition frigate = BoatshipsRegionalHulls.Definition(BoatshipsRegionalHulls.LegacyClass(ContinentRegion.Britain));
            HullDefinition longship = BoatshipsRegionalHulls.Definition(BoatshipsRegionalHulls.LegacyClass(ContinentRegion.Scandinavia));
            Vector3 stretch = BoatshipsRegionalHulls.Stretch(longship, frigate);
            Assert.AreEqual(13f / 9f, stretch.x, 1e-4f);
            Assert.AreEqual(2f, stretch.y, 1e-4f);
            Assert.AreEqual(1f, stretch.z, 1e-4f);
        }

        /// <summary>How much shot a hull takes: its blocks times their health.</summary>
        private static float Toughness(RegionalShipClass vessel)
        {
            HullDefinition hull = BoatshipsRegionalHulls.Definition(vessel);
            int blocks = 0;
            for (int x = 0; x < hull.Width; x++)
                for (int y = 0; y < hull.Height; y++)
                    for (int z = 0; z < hull.Length; z++)
                        if (hull.ContainsBlock(x, y, z)) blocks++;
            return blocks * hull.BlockHealth;
        }
    }
}
