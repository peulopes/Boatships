using System;
using System.Collections.Generic;
using UnityEngine;

namespace Boatships
{
    /// <summary>A hull a port's shipwrights will build for the flagship: their region's vessel class, or the classic sloop again.</summary>
    public readonly struct ShipCommissionOffer
    {
        public readonly string VesselName;
        public readonly string Description;
        /// <summary>The region the class comes from, or null for the classic sloop.</summary>
        public readonly string RegionName;
        public readonly int Price;
        public readonly HullDefinition Hull;
        /// <summary>The flagship is already this class (nothing to build).</summary>
        public readonly bool Current;

        public ShipCommissionOffer(string vesselName, string description, string regionName, int price, HullDefinition hull, bool current)
        {
            VesselName = vesselName; Description = description; RegionName = regionName;
            Price = price; Hull = hull; Current = current;
        }
    }

    /// <summary>The shipwrights of the continent's cities build their region's vessel class: a captain can have their
    /// flagship rebuilt as a voyaging canoe, a dhow, a caravel, a junk, a bune, a frigate, a schooner, a longship or a
    /// whaler, and any shipwright can rebuild a regional vessel as a classic sloop again. Equipment is carried across
    /// where it fits (see <see cref="ShipCustomization.RefitHull"/>).</summary>
    public sealed class BoatshipsShipCommissions : MonoBehaviour
    {
        private const int SloopRebuildPrice = 300;

        private BoatshipsTravelController travel;
        private PortEconomy economy;
        private Transform flagship;
        private VoxelHull hull;
        private ShipCustomization shipyard;
        private ShipArcadeController movement;
        private ShipFlooding flooding;
        /// <summary>The classic sloop hull the flagship was built with (to rebuild a regional vessel as a sloop).</summary>
        private HullDefinition sloop;
        private readonly List<ShipCommissionOffer> offers = new List<ShipCommissionOffer>();

        public void Configure(BoatshipsTravelController controller, PortEconomy account, Transform ship)
        {
            travel = controller; economy = account; flagship = ship;
            hull = ship != null ? ship.GetComponentInChildren<VoxelHull>() : null;
            shipyard = ship != null ? ship.GetComponent<ShipCustomization>() : null;
            movement = ship != null ? ship.GetComponent<ShipArcadeController>() : null;
            flooding = ship != null ? ship.GetComponent<ShipFlooding>() : null;
            if (hull != null && BoatshipsRegionalHulls.RegionOf(hull.Definition) == ContinentRegion.None) sloop = hull.Definition;
            travel.ShipwrightOptions = AddOptions;
        }

        private void OnDestroy()
        {
            if (travel != null && travel.ShipwrightOptions == (Action<ArchipelagoWorld.IslandSite, List<MapMenuOption>, Action>)AddOptions)
                travel.ShipwrightOptions = null;
        }

        /// <summary>The hulls a port's shipwrights build: a continental city's own vessel class (marked current when the
        /// flagship already is one), and the classic sloop again for a regional vessel.</summary>
        public void ListOffers(ArchipelagoWorld.IslandSite site, List<ShipCommissionOffer> result)
        {
            result.Clear();
            if (hull == null || shipyard == null || hull.Definition == null) return;
            ContinentRegion current = BoatshipsRegionalHulls.RegionOf(hull.Definition);
            if (site.OnContinent && BoatshipsRegionalHulls.TryGetClass(site.Region, out RegionalShipClass shipClass))
                result.Add(new ShipCommissionOffer(shipClass.VesselName, shipClass.Description, ContinentLayout.Name(site.Region),
                    shipClass.Price, BoatshipsRegionalHulls.Definition(site.Region), current == site.Region));
            if (current != ContinentRegion.None && sloop != null)
                result.Add(new ShipCommissionOffer("Sloop", "The handy single-masted sloop she was first built as.", null,
                    SloopRebuildPrice, sloop, false));
        }

        private void AddOptions(ArchipelagoWorld.IslandSite site, List<MapMenuOption> options, Action back)
        {
            ListOffers(site, offers);
            foreach (ShipCommissionOffer offer in offers)
            {
                if (offer.Hull == sloop)
                    options.Add(new MapMenuOption("Rebuild your flagship as a classic sloop (" + offer.Price + " gold)",
                        () => { Commission(offer); back?.Invoke(); }, economy.Gold >= offer.Price));
                else if (offer.Current)
                    options.Add(new MapMenuOption("Your flagship is already a " + offer.VesselName.ToLowerInvariant() + " of " +
                        offer.RegionName, null, false));
                else
                    options.Add(new MapMenuOption("Commission a " + offer.VesselName.ToLowerInvariant() + " — " + offer.Description +
                        " (" + offer.Price + " gold, your old hull in part-exchange)",
                        () => { Commission(offer); back?.Invoke(); }, economy.Gold >= offer.Price));
            }
        }

        /// <summary>Rebuilds the flagship on a commissioned hull: a fresh, dry hull of the new class with her equipment
        /// carried across. Returns false when nothing was built (already that class, or not enough gold).</summary>
        public bool Commission(ShipCommissionOffer offer) =>
            !offer.Current && Commission(offer.Hull, offer.Price, offer.Hull == sloop ? "sloop" : offer.VesselName);

        private bool Commission(HullDefinition definition, int price, string vesselName)
        {
            if (definition == null || hull == null || hull.Definition == definition) return false;
            if (!economy.TryAdjustGold(-price)) { travel.Notify("You cannot afford the shipwright's price."); return false; }
            HullDefinition old = hull.Definition;
            int left = shipyard.RefitHull(definition);
            BoatshipsRegionalHulls.FitCollider(flagship != null ? flagship.GetComponent<BoxCollider>() : null, old, definition);
            if (flooding != null) flooding.RestoreFlooding(null);
            BoatshipsRegionalHulls.ApplySailing(movement, definition);
            BoatshipsCharacter captain = travel.Character;
            if (captain != null) captain.ApplyShipColors();
            BoatshipsShipSaveManager saves = FindAnyObjectByType<BoatshipsShipSaveManager>();
            if (saves != null) saves.SaveShip();
            travel.Notify("The shipwrights launch your new " + vesselName.ToLowerInvariant() + "!" +
                (left > 0 ? " " + left + " fitting(s) would not fit her deck; paid-for ones went back to your stores." : ""));
            return true;
        }
    }
}
