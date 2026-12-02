using NUnit.Framework;
using UnityEngine;

namespace Boatships.Tests
{
    [Category("Unit")]
    public sealed class DryDockStatsTests
    {
        private const float k_Tolerance = 0.001f;

        /// <summary>A sound sloop-sized hull with two guns and no upgrades.</summary>
        private static DryDockShipState Sloop() => new DryDockShipState
        {
            TotalBlocks = 400, RemainingBlocks = 400, BlockSize = 0.25f, EquipmentMass = 300f,
            UpgradeSpeed = 1f, ClassSpeed = 1f, ClassTurn = 1f, GunDamage = 1f, HullStrength = 1f,
            Guns = 2, Hold = 40, Berths = 4
        };

        private static float ExpectedSpeed(DryDockShipState ship, float equipmentMass, float upgradeSpeed)
        {
            float volume = BoatshipsConstruction.HullVolume(ship.RemainingBlocks, ship.BlockSize);
            float mass = BoatshipsConstruction.ShipMass(volume, equipmentMass);
            return 100f * upgradeSpeed * BoatshipsConstruction.SpeedForLoad(BoatshipsConstruction.Load(mass, volume)) * ship.ClassSpeed;
        }

        private static DryDockPurse Purse(int gold, int wood, int iron, int cannons) => new DryDockPurse
        {
            Gold = gold, Wood = wood, Iron = iron, Cannons = cannons, WoodBundlePrice = 40, IronBundlePrice = 65, CannonPrice = 120
        };

        [Test]
        public void Stats_NoChange_ReadsTheShipAsSheIs()
        {
            DryDockShipState ship = Sloop();

            DryDockStats stats = BoatshipsDryDockStats.Stats(ship, default);

            Assert.AreEqual(ExpectedSpeed(ship, ship.EquipmentMass, 1f), stats.SpeedPercent, k_Tolerance);
            Assert.AreEqual(100f, stats.HandlingPercent, k_Tolerance);
            Assert.AreEqual(2, stats.Guns);
            Assert.AreEqual(2f, stats.Firepower, k_Tolerance);
            Assert.AreEqual(100f, stats.ConditionPercent, k_Tolerance);
            Assert.AreEqual(40, stats.Hold);
            Assert.AreEqual(4, stats.Berths);
        }

        [Test]
        public void Stats_GunAdded_AddsFirepowerAtTheCurrentGunnery()
        {
            DryDockShipState ship = Sloop();
            ship.GunDamage = 1.4f;

            DryDockStats stats = BoatshipsDryDockStats.Stats(ship, new DryDockChange { Guns = 1, Mass = 150f });

            Assert.AreEqual(3, stats.Guns);
            Assert.AreEqual(3f * 1.4f, stats.Firepower, k_Tolerance);
        }

        [Test]
        public void Stats_HeavyLoad_SailsSlowerButNeverStops()
        {
            DryDockShipState ship = Sloop();
            DryDockStats light = BoatshipsDryDockStats.Stats(ship, default);

            DryDockStats laden = BoatshipsDryDockStats.Stats(ship, new DryDockChange { Mass = 6000f });

            Assert.Less(laden.SpeedPercent, light.SpeedPercent);
            Assert.AreEqual(ExpectedSpeed(ship, ship.EquipmentMass + 6000f, 1f), laden.SpeedPercent, k_Tolerance);
            Assert.GreaterOrEqual(laden.SpeedPercent, 35f - k_Tolerance);
        }

        [Test]
        public void Stats_SailUpgrade_RaisesSpeedByOneStage()
        {
            DryDockShipState ship = Sloop();

            DryDockStats stats = BoatshipsDryDockStats.Stats(ship, new DryDockChange { SailLevels = 1 });

            Assert.AreEqual(ExpectedSpeed(ship, ship.EquipmentMass, 1f + BoatshipsCampaignJournal.SailSpeedPerLevel), stats.SpeedPercent, k_Tolerance);
        }

        [Test]
        public void Stats_HullAndGunUpgrades_AddOneStageEach()
        {
            DryDockShipState ship = Sloop();

            DryDockStats stats = BoatshipsDryDockStats.Stats(ship, new DryDockChange { HullLevels = 1, GunLevels = 1 });

            Assert.AreEqual(1f + BoatshipsCampaignJournal.HullStrengthPerLevel, stats.HullStrength, k_Tolerance);
            Assert.AreEqual(1f + BoatshipsCampaignJournal.CannonDamagePerLevel, stats.GunDamage, k_Tolerance);
        }

        [Test]
        public void Stats_Repair_RestoresConditionAndTheSpeedOfASoundHull()
        {
            DryDockShipState ship = Sloop();
            ship.RemainingBlocks = 300;
            DryDockShipState sound = Sloop();

            DryDockStats repaired = BoatshipsDryDockStats.Stats(ship, new DryDockChange { Repair = true });

            Assert.AreEqual(75f, BoatshipsDryDockStats.Stats(ship, default).ConditionPercent, k_Tolerance);
            Assert.AreEqual(100f, repaired.ConditionPercent, k_Tolerance);
            Assert.AreEqual(ExpectedSpeed(sound, sound.EquipmentMass, 1f), repaired.SpeedPercent, k_Tolerance);
        }

        [Test]
        public void Stats_CratesAndCabins_AddHoldAndBerths()
        {
            DryDockShipState ship = Sloop();

            DryDockStats stats = BoatshipsDryDockStats.Stats(ship, new DryDockChange { Crates = 1, Cabins = 1 });

            Assert.AreEqual(40 + BoatshipsDryDockStats.HoldPerCrate, stats.Hold);
            Assert.AreEqual(4 + BoatshipsDryDockStats.BerthsPerCabin + BoatshipsDryDockStats.BerthsPerCrate, stats.Berths);
        }

        [Test]
        public void Stats_MoreRemovedThanFitted_NeverGoesBelowZero()
        {
            DryDockShipState ship = Sloop();

            DryDockStats stats = BoatshipsDryDockStats.Stats(ship, new DryDockChange { Guns = -5, Crates = -5, Cabins = -5, Mass = -5000f });

            Assert.AreEqual(0, stats.Guns);
            Assert.AreEqual(0, stats.Hold);
            Assert.AreEqual(0, stats.Berths);
            Assert.AreEqual(ExpectedSpeed(ship, 0f, 1f), stats.SpeedPercent, k_Tolerance);
        }

        [Test]
        public void TopUpGold_HoldShort_BuysWholeBundlesAndSingleCannons()
        {
            // 6 wood short is two bundles of 5, 1 iron short is one bundle of 3, 2 cannons short are bought singly.
            int gold = BoatshipsDryDockStats.TopUpGold(new DryDockPrice(0, 8, 4, 3), Purse(0, 2, 3, 1));

            Assert.AreEqual(2 * 40 + 1 * 65 + 2 * 120, gold);
        }

        [Test]
        public void TopUpGold_HoldStocked_CostsNothing()
        {
            Assert.AreEqual(0, BoatshipsDryDockStats.TopUpGold(new DryDockPrice(50, 8, 4, 3), Purse(0, 8, 9, 3)));
        }

        [TestCase(205, true)]
        [TestCase(204, false)]
        public void Affordable_PriceAndTopUp_ComparedWithThePurse(int purseGold, bool expected)
        {
            // 100 gold, plus a bundle of wood (40) and of iron (65) the hold lacks: 205 in all.
            DryDockPrice price = new DryDockPrice(100, 3, 1, 0);

            Assert.AreEqual(205, BoatshipsDryDockStats.TotalGold(price, Purse(purseGold, 0, 0, 0)));
            Assert.AreEqual(expected, BoatshipsDryDockStats.Affordable(price, Purse(purseGold, 0, 0, 0)));
        }

        [Test]
        public void Nearest_PaletteColour_FindsItsOwnSwatch()
        {
            for (int i = 0; i < BoatshipsLivery.HullPaints.Length; i++)
                Assert.AreEqual(i, BoatshipsLivery.Nearest(BoatshipsLivery.HullPaints, BoatshipsLivery.HullPaints[i].Color),
                    BoatshipsLivery.HullPaints[i].Name);
        }
    }
}
