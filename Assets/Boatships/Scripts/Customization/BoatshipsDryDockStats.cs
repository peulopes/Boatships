using UnityEngine;

namespace Boatships
{
    /// <summary>What a dry dock job costs: gold, and stores from the hold (wood, iron, spare cannons).</summary>
    public struct DryDockPrice
    {
        public int Gold, Wood, Iron, Cannons;

        public DryDockPrice(int gold, int wood, int iron, int cannons)
        {
            Gold = gold; Wood = wood; Iron = iron; Cannons = cannons;
        }

        public bool IsFree => Gold <= 0 && Wood <= 0 && Iron <= 0 && Cannons <= 0;
    }

    /// <summary>The stores and purse a captain has, and what the harbour store charges for more.</summary>
    public struct DryDockPurse
    {
        public int Gold, Wood, Iron, Cannons;
        /// <summary>Store prices for a bundle of wood, a bundle of iron and one spare cannon.</summary>
        public int WoodBundlePrice, IronBundlePrice, CannonPrice;
    }

    /// <summary>A refit as the numbers see it: what it adds to (or takes from) the ship.</summary>
    public struct DryDockChange
    {
        /// <summary>Equipment mass added, in kilograms (negative when equipment comes off).</summary>
        public float Mass;
        public int Guns, Crates, Cabins;
        public int SailLevels, GunLevels, HullLevels;
        public bool Repair;

        public bool IsNone => Mathf.Approximately(Mass, 0f) && Guns == 0 && Crates == 0 && Cabins == 0 &&
            SailLevels == 0 && GunLevels == 0 && HullLevels == 0 && !Repair;
    }

    /// <summary>What the dry dock's numbers are worked out from, read off the flagship.</summary>
    public struct DryDockShipState
    {
        public int TotalBlocks, RemainingBlocks;
        public float BlockSize, EquipmentMass;
        /// <summary>The live multipliers: sail upgrades and skill, the vessel class, gunnery, hull upgrades.</summary>
        public float UpgradeSpeed, ClassSpeed, ClassTurn, GunDamage, HullStrength;
        public int Guns, Hold, Berths;
        public bool Flooded;
    }

    /// <summary>The flagship's numbers as the dry dock shows them. Each is a real effect in play: top speed and turning,
    /// guns and their damage, hull strength and condition, hold space, and berths for prisoners.</summary>
    public struct DryDockStats
    {
        public float SpeedPercent, HandlingPercent;
        public int Guns;
        public float GunDamage;
        public float HullStrength;
        public float ConditionPercent;
        public int Hold, Berths;

        public float Firepower => Guns * GunDamage;
    }

    /// <summary>The dry dock's arithmetic: a ship's stats before and after a refit, and what a job costs in gold
    /// when the hold lacks the stores for it. Plain C#, so it is covered by EditMode tests.</summary>
    public static class BoatshipsDryDockStats
    {
        public const int HoldPerCrate = 20, BerthsPerCabin = 3, BerthsPerCrate = 1;

        /// <summary>Upper ends of the stat bars: a fast clipper's top speed, a canoe's turning, six guns at full
        /// gunnery, fully upgraded hull timbers, a large hold and a well-berthed ship.</summary>
        public const float SpeedBar = 150f, HandlingBar = 130f, FirepowerBar = 8f, HoldBar = 200f, BerthsBar = 20f;
        public static float HullBar => 1f + BoatshipsCampaignJournal.MaxUpgradeLevel * BoatshipsCampaignJournal.HullStrengthPerLevel;

        /// <summary>The ship's stats once <paramref name="change"/> is made (pass <c>default</c> for as she is).</summary>
        public static DryDockStats Stats(DryDockShipState ship, DryDockChange change)
        {
            int blocks = change.Repair ? ship.TotalBlocks : ship.RemainingBlocks;
            float volume = BoatshipsConstruction.HullVolume(blocks, ship.BlockSize);
            float mass = BoatshipsConstruction.ShipMass(volume, Mathf.Max(0f, ship.EquipmentMass + change.Mass));
            float hullSpeed = BoatshipsConstruction.SpeedForLoad(BoatshipsConstruction.Load(mass, volume));
            float upgradeSpeed = ship.UpgradeSpeed + change.SailLevels * BoatshipsCampaignJournal.SailSpeedPerLevel;
            return new DryDockStats
            {
                SpeedPercent = 100f * upgradeSpeed * hullSpeed * ship.ClassSpeed,
                HandlingPercent = 100f * ship.ClassTurn,
                Guns = Mathf.Max(0, ship.Guns + change.Guns),
                GunDamage = ship.GunDamage + change.GunLevels * BoatshipsCampaignJournal.CannonDamagePerLevel,
                HullStrength = ship.HullStrength + change.HullLevels * BoatshipsCampaignJournal.HullStrengthPerLevel,
                ConditionPercent = ship.TotalBlocks > 0 ? 100f * blocks / ship.TotalBlocks : 100f,
                Hold = Mathf.Max(0, ship.Hold + change.Crates * HoldPerCrate),
                Berths = Mathf.Max(0, ship.Berths + change.Cabins * BerthsPerCabin + change.Crates * BerthsPerCrate)
            };
        }

        /// <summary>Gold the harbour store charges for the wood, iron and spare cannons the hold lacks for a job
        /// (wood and iron come in bundles).</summary>
        public static int TopUpGold(DryDockPrice price, DryDockPurse purse)
        {
            int wood = Mathf.Max(0, price.Wood - purse.Wood);
            int iron = Mathf.Max(0, price.Iron - purse.Iron);
            int cannons = Mathf.Max(0, price.Cannons - purse.Cannons);
            return Bundles(wood, PortEconomy.WoodBundle) * purse.WoodBundlePrice +
                Bundles(iron, PortEconomy.IronBundle) * purse.IronBundlePrice + cannons * purse.CannonPrice;
        }

        /// <summary>All the gold a job takes: its own price plus buying what the hold lacks.</summary>
        public static int TotalGold(DryDockPrice price, DryDockPurse purse) => Mathf.Max(0, price.Gold) + TopUpGold(price, purse);

        public static bool Affordable(DryDockPrice price, DryDockPurse purse) => TotalGold(price, purse) <= purse.Gold;

        private static int Bundles(int needed, int bundle) => needed <= 0 ? 0 : (needed + bundle - 1) / bundle;
    }
}
