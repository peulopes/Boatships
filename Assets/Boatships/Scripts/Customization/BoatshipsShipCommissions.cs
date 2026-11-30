using System;
using System.Collections.Generic;
using UnityEngine;

namespace Boatships
{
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

        private void AddOptions(ArchipelagoWorld.IslandSite site, List<MapMenuOption> options, Action back)
        {
            if (hull == null || shipyard == null || hull.Definition == null) return;
            ContinentRegion current = BoatshipsRegionalHulls.RegionOf(hull.Definition);
            if (site.OnContinent && BoatshipsRegionalHulls.TryGetClass(site.Region, out RegionalShipClass shipClass))
            {
                if (current == site.Region)
                    options.Add(new MapMenuOption("Your flagship is already a " + shipClass.VesselName.ToLowerInvariant() + " of " +
                        ContinentLayout.Name(site.Region), null, false));
                else
                    options.Add(new MapMenuOption("Commission a " + shipClass.VesselName.ToLowerInvariant() + " — " + shipClass.Description +
                        " (" + shipClass.Price + " gold, your old hull in part-exchange)",
                        () => { Commission(BoatshipsRegionalHulls.Definition(site.Region), shipClass.Price, shipClass.VesselName); back?.Invoke(); },
                        economy.Gold >= shipClass.Price));
            }
            if (current != ContinentRegion.None && sloop != null)
                options.Add(new MapMenuOption("Rebuild your flagship as a classic sloop (" + SloopRebuildPrice + " gold)",
                    () => { Commission(sloop, SloopRebuildPrice, "sloop"); back?.Invoke(); }, economy.Gold >= SloopRebuildPrice));
        }

        /// <summary>Rebuilds the flagship on a new hull: a fresh, dry hull of the new class with her equipment carried across.</summary>
        private void Commission(HullDefinition definition, int price, string vesselName)
        {
            if (definition == null || hull == null || hull.Definition == definition) return;
            if (!economy.TryAdjustGold(-price)) { travel.Notify("You cannot afford the shipwright's price."); return; }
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
        }
    }
}
