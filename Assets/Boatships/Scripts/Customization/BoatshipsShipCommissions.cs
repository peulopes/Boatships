using System;
using System.Collections.Generic;
using UnityEngine;

namespace Boatships
{
    /// <summary>A hull a port's shipwrights will build for the flagship: one of their region's vessel classes, or the
    /// classic sloop. The flagship goes in part-exchange, so the price is the class's list price less her trade-in.</summary>
    public readonly struct ShipCommissionOffer
    {
        public readonly RegionalShipClass Class;
        /// <summary>Gold the yard asks once the flagship is taken in part-exchange.</summary>
        public readonly int Price;
        /// <summary>What the yard allows for the flagship.</summary>
        public readonly int TradeIn;
        /// <summary>Sailors who would go ashore because the new hull has no room for them.</summary>
        public readonly int PaidOff;
        public readonly HullDefinition Hull;
        /// <summary>The flagship is already this class (nothing to build).</summary>
        public readonly bool Current;

        public ShipCommissionOffer(RegionalShipClass vessel, int price, int tradeIn, int paidOff, HullDefinition hull, bool current)
        {
            Class = vessel; Price = price; TradeIn = tradeIn; PaidOff = paidOff; Hull = hull; Current = current;
        }

        public string VesselName => Class.VesselName;
        public string Description => Class.Description;
        public int ListPrice => Class.Price;
        public string RegionName => ContinentLayout.Name(Class.Region);
    }

    /// <summary>The shipwrights of each nation's capital build its three vessel classes, small to large (its other ports the
    /// small and medium ones), and any shipwright can rebuild the flagship as a classic sloop. The flagship is taken in part-exchange (a sale at half
    /// her price, less for damage); equipment is carried across where it fits (see <see cref="ShipCustomization.RefitHull"/>),
    /// and sailors the new hull has no room for are paid off. Sets the crew room the flagship's class allows.</summary>
    public sealed class BoatshipsShipCommissions : MonoBehaviour
    {
        private BoatshipsTravelController travel;
        private PortEconomy economy;
        private Transform flagship;
        private VoxelHull hull;
        private ShipCustomization shipyard;
        private ShipArcadeController movement;
        private ShipFlooding flooding;
        private readonly List<ShipCommissionOffer> offers = new List<ShipCommissionOffer>();
        private readonly List<RegionalShipClass> fleet = new List<RegionalShipClass>();

        /// <summary>The flagship's vessel class (null only for a hull outside the classes).</summary>
        public RegionalShipClass FlagshipClass => hull != null ? BoatshipsRegionalHulls.ClassOf(hull.Definition) : null;

        public void Configure(BoatshipsTravelController controller, PortEconomy account, Transform ship)
        {
            travel = controller; economy = account; flagship = ship;
            hull = ship != null ? ship.GetComponentInChildren<VoxelHull>() : null;
            shipyard = ship != null ? ship.GetComponent<ShipCustomization>() : null;
            movement = ship != null ? ship.GetComponent<ShipArcadeController>() : null;
            flooding = ship != null ? ship.GetComponent<ShipFlooding>() : null;
            travel.ShipwrightOptions = AddOptions;
            PortEconomy.CrewRoomRule = FlagshipCrewRoom;
        }

        private void OnDestroy()
        {
            if (travel != null && travel.ShipwrightOptions == (Action<ArchipelagoWorld.IslandSite, List<MapMenuOption>, Action>)AddOptions)
                travel.ShipwrightOptions = null;
            if (PortEconomy.CrewRoomRule == (Func<int>)FlagshipCrewRoom) PortEconomy.CrewRoomRule = null;
        }

        private int FlagshipCrewRoom()
        {
            RegionalShipClass vessel = FlagshipClass;
            return vessel != null ? vessel.CrewRoom : int.MaxValue;
        }

        /// <summary>The hulls a port's shipwrights build: a nation's capital builds its three classes and the nation's other
        /// ports its small and medium ones (the one the flagship already is marked current); any yard builds the classic sloop.</summary>
        public void ListOffers(ArchipelagoWorld.IslandSite site, List<ShipCommissionOffer> result)
        {
            result.Clear();
            if (hull == null || shipyard == null || hull.Definition == null) return;
            BoatshipsRegionalHulls.Fleet(site.Nation, fleet);
            // Only a capital's yards are big enough to lay down a great ship.
            if (!site.OnContinent) fleet.RemoveAll(vessel => vessel.Size == ShipSize.Large);
            RegionalShipClass sloop = BoatshipsRegionalHulls.Find("sloop");
            if (!fleet.Contains(sloop)) fleet.Add(sloop);
            RegionalShipClass current = FlagshipClass;
            int tradeIn = BoatshipsRegionalHulls.TradeInValue(current, HullFraction);
            foreach (RegionalShipClass vessel in fleet)
            {
                bool owned = current == vessel;
                int paidOff = Mathf.Max(0, economy.Crew.Count - vessel.CrewRoom);
                result.Add(new ShipCommissionOffer(vessel, Mathf.Max(0, vessel.Price - tradeIn), tradeIn, paidOff,
                    BoatshipsRegionalHulls.Definition(vessel), owned));
            }
        }

        private float HullFraction => hull.TotalBlocks > 0 ? (float)hull.RemainingBlocks / hull.TotalBlocks : 1f;

        /// <summary>"Commission a pahi (1,000 gold, 300 off for your sloop)": what the yard builds and what it costs.</summary>
        public static string OfferText(ShipCommissionOffer offer, string currentName) =>
            "Commission " + offer.Class.Article + " " + offer.VesselName + " — " + offer.Class.Particulars + " (" + offer.Price + " gold" +
            (offer.TradeIn > 0 ? ", " + offer.TradeIn + " off for your " + currentName.ToLowerInvariant() : "") + ")" +
            (offer.PaidOff > 0 ? " — " + offer.PaidOff + " sailor(s) would be paid off for lack of room" : "");

        private void AddOptions(ArchipelagoWorld.IslandSite site, List<MapMenuOption> options, Action back)
        {
            ListOffers(site, offers);
            string currentName = BoatshipsDryDockShop.VesselName(hull != null ? hull.Definition : null);
            foreach (ShipCommissionOffer offer in offers)
            {
                if (offer.Current)
                {
                    options.Add(new MapMenuOption("Your flagship is already " + offer.Class.Article + " " + offer.VesselName + " of " + offer.RegionName, null, false));
                    continue;
                }
                ShipCommissionOffer order = offer;
                options.Add(new MapMenuOption(OfferText(offer, currentName), () => { Commission(order); back?.Invoke(); },
                    economy.Gold >= offer.Price));
            }
        }

        /// <summary>Rebuilds the flagship on a commissioned hull: a fresh, dry hull of the new class with her equipment
        /// carried across, her old hull sold in part-exchange. Returns false when nothing was built (already that class,
        /// or not enough gold).</summary>
        public bool Commission(ShipCommissionOffer offer)
        {
            if (offer.Current || offer.Class == null || offer.Hull == null || hull == null) return false;
            if (!economy.TryAdjustGold(-offer.Price)) { travel.Notify("You cannot afford the shipwright's price."); return false; }
            string oldName = BoatshipsDryDockShop.VesselName(hull.Definition);
            HullDefinition old = hull.Definition;
            int left = shipyard.RefitHull(offer.Hull);
            BoatshipsRegionalHulls.FitCollider(flagship != null ? flagship.GetComponent<BoxCollider>() : null, old, offer.Hull);
            if (flooding != null) flooding.RestoreFlooding(null);
            BoatshipsRegionalHulls.ApplySailing(movement, offer.Hull);
            int paidOff = economy.PayOffCrew(offer.Class.CrewRoom);
            BoatshipsCharacter captain = travel.Character;
            if (captain != null) captain.ApplyShipColors();
            BoatshipsShipSaveManager saves = FindAnyObjectByType<BoatshipsShipSaveManager>();
            if (saves != null) saves.SaveShip();
            travel.Notify("The shipwrights launch your new " + offer.VesselName + "!" +
                (offer.TradeIn > 0 ? " Your old " + oldName.ToLowerInvariant() + " fetched " + offer.TradeIn + " gold in part-exchange." : "") +
                (left > 0 ? " " + left + " fitting(s) would not fit her deck; paid-for ones went back to your stores." : "") +
                (paidOff > 0 ? " " + paidOff + " sailor(s) had no berth aboard and were paid off." : "") +
                " She needs " + offer.Class.CrewNeeded + " hands to sail at her best.");
            return true;
        }
    }
}
