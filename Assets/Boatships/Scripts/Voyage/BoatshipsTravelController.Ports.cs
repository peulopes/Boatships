using System;
using System.Collections.Generic;
using UnityEngine;

namespace Boatships
{
    /// <summary>Port arrival menus and the first-person town's services (tavern, store, shipwright, harbour master).</summary>
    public sealed partial class BoatshipsTravelController
    {
        /// <summary>Ends a conversation with someone in town: the player stays where they stand.</summary>
        private const string FarewellLabel = "Farewell";

        // ───────────────────────────── Arrival menus ─────────────────────────────

        private void Arrive(ArchipelagoWorld.IslandSite site, string prefix)
        {
            state.hasTarget = false; state.interceptId = null;
            if (site.Kind == IslandKind.PortSite) { state.lastPort = site.Cell; TownMenu(site, prefix); }
            else IslandMenu(site, prefix);
            Save();
        }

        private void TownMenu(ArchipelagoWorld.IslandSite site, string prefix)
        {
            if (conquest != null && conquest.OverrideTownMenu(site, prefix, () => TownMenu(site, null))) return;
            int faction = BoatshipsFactions.OfPort(site.Cell);
            string body = (string.IsNullOrEmpty(prefix) ? "" : prefix + "\n\n") +
                (conquest != null && conquest.Owns(site.Cell) ? "Your port, flying your colours (formerly " + BoatshipsFactions.Name(faction) + ").\n" :
                "A " + BoatshipsFactions.Name(faction) + " port. Your standing here: " +
                BoatshipsFactions.Reputation(economy.Campaign, faction) + ".\n") +
                "Gold " + economy.Gold + "   Rations " + economy.Rations + "   Crew " + economy.Crew.Count + "\n" +
                (character.OwnsShip ? "Your sloop is moored in the harbor." : "You have no ship of your own.");
            var options = new List<MapMenuOption>();
            if (fps != null && town != null)
                options.Add(new MapMenuOption("Walk into town (first person)", () => EnterTown(site)));
            if (character.OwnsShip)
                options.Add(new MapMenuOption("Go to the harbor (store, tavern, shipyard)", () => EnterPort(site)));
            else
            {
                options.Add(new MapMenuOption("Tavern: look for work aboard a ship", () => JobsMenu(site, () => TownMenu(site, null))));
                options.Add(new MapMenuOption("Docks: book passage to another port", () => PassageMenu(site, () => TownMenu(site, null))));
                int price = ShipPrice;
                options.Add(new MapMenuOption("Shipwright: buy a used sloop (" + price + " gold)",
                    () => BuyShip(site), economy.Gold >= price));
            }
            if (inventory != null && inventory.Ready)
                options.Add(new MapMenuOption("Market and armourer (trade goods, weapons, armour)", () => StoreMenu(site, () => TownMenu(site, null))));
            int taken = economy.CapturedShips().Count;
            if (taken > 0)
                options.Add(new MapMenuOption("Your company (" + taken + " ship" + (taken == 1 ? "" : "s") + "): captains and sales",
                    () => CompanyMenu(() => TownMenu(site, null))));
            if (economy.Prisoners.Count > 0)
                options.Add(new MapMenuOption("Prisoners (" + economy.Prisoners.Count + "): hand over for bounty, recruit or release",
                    () => PrisonersMenu(true, () => TownMenu(site, null))));
            if (conquest != null) conquest.AddTownOptions(site, options, () => TownMenu(site, null));
            TownOptions?.Invoke(site, options, () => TownMenu(site, null));
            options.Add(new MapMenuOption("Character", () => CharacterSheet(() => TownMenu(site, null))));
            if (inventory != null && inventory.Ready)
                options.Add(new MapMenuOption("Inventory and ship's hold", () => inventory.InventoryMenu(() => TownMenu(site, null))));
            options.Add(new MapMenuOption("Leave town", null));
            view.ShowMenu(BoatshipsNames.Island(site), body, options);
        }

        private void IslandMenu(ArchipelagoWorld.IslandSite site, string prefix)
        {
            string description;
            switch (site.Kind)
            {
                case IslandKind.PirateBaseSite: description = "A pirate haven. Smoke rises from hidden coves and black sails ride at anchor."; break;
                case IslandKind.TreasureSite: description = "Old charts mark this island. Rumour says treasure washed up along its shore."; break;
                default: description = "A quiet, uninhabited " + site.Biome.ToString().ToLowerInvariant() + " " +
                    ProceduralIslandChunk.ShapeName(site) + ". " + ProceduralIslandChunk.ShapeDescription(site); break;
            }
            var options = new List<MapMenuOption>();
            if (character.OwnsShip && !OnJob)
            {
                options.Add(new MapMenuOption("Sail in close and explore the coast", () => EnterIsland(site, false)));
                if (site.Kind == IslandKind.PirateBaseSite)
                {
                    bool recent = state.raids.Exists(raid => raid.cell == site.Cell && state.hours - raid.hour < RaidCooldownHours);
                    int tier = Mathf.Clamp(CampaignTier() + 1, 1, 5);
                    options.Add(new MapMenuOption(recent ? "The haven is still licking its wounds" :
                        "Raid the pirate haven (tier " + tier + ")", () => EnterIsland(site, true), !recent));
                }
            }
            IslandOptions?.Invoke(site, options, () => IslandMenu(site, null));
            options.Add(new MapMenuOption("Return to the map", null));
            view.ShowMenu(BoatshipsNames.Island(site), (string.IsNullOrEmpty(prefix) ? "" : prefix + "\n\n") + description, options);
        }

        // ───────────────────────────── First-person town ─────────────────────────────

        private void TownService(TownService service)
        {
            if (Mode != TravelMode.Town || leaveBuilding != null) return;
            switch (service)
            {
                case Boatships.TownService.Tavern: EnterTavern(); break;
                case Boatships.TownService.Store: EnterStore(); break;
                case Boatships.TownService.Shipwright: EnterShipwright(); break;
                case Boatships.TownService.Harbor: EnterHarbourOffice(); break;
                default: HarborMenu(townSite); break;
            }
        }

        private void TavernMenu(ArchipelagoWorld.IslandSite site, string message)
        {
            var options = new List<MapMenuOption>();
            string body = (message != null ? message + "\n\n" : "") + "Sailors swap stories over cheap rum. Gold " + economy.Gold + ".";
            if (character.OwnsShip)
            {
                body += "\nHire sailors for your crew (" + economy.Crew.Count + "/24).";
                for (int i = 0; i < 3; i++)
                {
                    int slot = i;
                    PortEconomy.CrewOffer offer = economy.GetOffer(site, i);
                    bool hired = economy.IsRecruited(offer.Id);
                    options.Add(new MapMenuOption(hired ? offer.Name + " — already in your crew" :
                        "Hire " + offer.Name + ", " + offer.Role + " (skill " + offer.Skill + ") — " + offer.Cost + " gold",
                        () => { economy.Recruit(site, slot); TavernMenu(site, economy.LastMessage); },
                        !hired && economy.Gold >= offer.Cost));
                }
            }
            else options.Add(new MapMenuOption("Look for work aboard a ship", () => JobsMenu(site, () => TavernMenu(site, null))));
            options.Add(new MapMenuOption(FarewellLabel, null));
            view.ShowMenu("Tavern", body, options);
        }

        /// <summary>The whole store as one menu (from the town menu, or where its interior cannot be walked).
        /// <paramref name="back"/> is the menu it was opened from; null when talking to the shopkeeper in person.</summary>
        private void StoreMenu(ArchipelagoWorld.IslandSite site, Action back)
        {
            var options = new List<MapMenuOption>();
            AddSupplyOptions(options, () => StoreMenu(site, back));
            if (inventory != null && inventory.Ready)
            {
                options.Add(new MapMenuOption("Market: trade goods", () => inventory.MarketMenu(site, () => StoreMenu(site, back))));
                options.Add(new MapMenuOption("Armourer: weapons, armour, bandages", () => inventory.ArmourerMenu(site, () => StoreMenu(site, back))));
            }
            options.Add(new MapMenuOption(back != null ? "Back" : FarewellLabel, back));
            view.ShowMenu("General Store", SuppliesSummary, options);
        }

        /// <summary>The shopkeeper's counter inside the store: ship's supplies only.</summary>
        private void SuppliesMenu(ArchipelagoWorld.IslandSite site)
        {
            var options = new List<MapMenuOption>();
            AddSupplyOptions(options, () => SuppliesMenu(site));
            options.Add(new MapMenuOption(FarewellLabel, null));
            view.ShowMenu("Shopkeeper", SuppliesSummary, options);
        }

        private void AddSupplyOptions(List<MapMenuOption> options, Action refresh)
        {
            string[] goods = { "5 wood", "3 iron", "5 rations", "1 spare cannon" };
            for (int i = 0; i < goods.Length; i++)
            {
                int slot = i;
                int price = economy.BuyPrice(i);
                options.Add(new MapMenuOption("Buy " + goods[i] + " — " + price + " gold",
                    () => { economy.Buy(slot); refresh(); }, economy.Gold >= price));
            }
        }

        private string SuppliesSummary => economy.LastMessage + "\n\nGold " + economy.Gold + "   Wood " + economy.Wood +
            "   Iron " + economy.Iron + "   Rations " + economy.Rations + "   Spare cannons " + economy.SpareCannons;

        /// <summary>The player is refitting the flagship in the dry dock, which takes the whole screen.</summary>
        public bool InShipyard => docking != null && docking.ViewingShipyard;

        /// <summary>Opens the dry dock, preserving the return path from a town building.</summary>
        private void OpenDryDock(ArchipelagoWorld.IslandSite site)
        {
            if (Mode == TravelMode.Port && docking.IsDocked) { docking.OpenShipyard(); return; }
            GoAboard(site, true);
        }

        /// <summary>Editor play-validation helper: the shipwright's "Take her into the dry dock" at the port the
        /// flagship is docked at.</summary>
        public bool OpenDryDockForTesting()
        {
            if (!Live || !docking.IsDocked) return false;
            OpenDryDock(docking.DockedPort);
            return InShipyard;
        }

        private void ShipwrightMenu(ArchipelagoWorld.IslandSite site, string message)
        {
            var options = new List<MapMenuOption>();
            string body = (message != null ? message + "\n\n" : "") + "Sawdust, tar and the ring of hammers.";
            if (!character.OwnsShip)
            {
                int price = ShipPrice;
                options.Add(new MapMenuOption("Buy a used sloop (" + price + " gold)", () => BuyShip(site), economy.Gold >= price));
            }
            else
            {
                int gold = economy.RepairGoldCost(docking.Hull, docking.Flooding);
                int wood = economy.RepairWoodCost(docking.Hull);
                options.Add(new MapMenuOption(gold == 0 ? "Your hull needs no repairs" : "Repair the hull — " + gold + " gold, " + wood + " wood",
                    () => { economy.RepairShip(docking.Hull, docking.Flooding); ShipwrightMenu(site, economy.LastMessage); },
                    gold > 0 && economy.Gold >= gold && economy.Wood >= wood));
                options.Add(new MapMenuOption("Take her into the dry dock (refit, arm and paint your ship)", () => OpenDryDock(site)));
                ShipwrightOptions?.Invoke(site, options, () => ShipwrightMenu(site, null));
                int taken = economy.CapturedShips().Count;
                options.Add(new MapMenuOption(taken > 0 ? "Your company's ships — appoint captains or sell (" + taken + ")" :
                    "Sell a ship (you have no captured ships)", () => CompanyMenu(() => ShipwrightMenu(site, null)), taken > 0));
            }
            options.Add(new MapMenuOption(FarewellLabel, null));
            view.ShowMenu("Shipwright", body, options);
        }

        private void HarborMenu(ArchipelagoWorld.IslandSite site)
        {
            var options = new List<MapMenuOption>();
            if (character.OwnsShip)
            {
                options.Add(new MapMenuOption("Board your ship and set sail", () => ReturnToMap(false)));
                if (economy.Prisoners.Count > 0)
                    options.Add(new MapMenuOption("Hand over or deal with your prisoners (" + economy.Prisoners.Count + ")",
                        () => PrisonersMenu(true, () => HarborMenu(site))));
                options.Add(new MapMenuOption("Harbour services aboard your ship (missions, repairs, shipyard)", () => GoAboard(site, false)));
            }
            else
            {
                options.Add(new MapMenuOption("Book passage to another port", () => PassageMenu(site, () => HarborMenu(site))));
                options.Add(new MapMenuOption("Leave town (back to the world map)", () => ReturnToMap(false)));
            }
            options.Add(new MapMenuOption(FarewellLabel, null));
            view.ShowMenu("Harbor Master", "Ships come and go with the tide. " +
                (character.OwnsShip ? "Your sloop is tied up at the pier." : "You have no ship of your own."), options);
        }
    }
}
