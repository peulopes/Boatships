using System;
using System.Collections.Generic;
using UnityEngine;

namespace Boatships
{
    /// <summary>Walking a town in first person: its streets, and the buildings that can be entered (each built in its
    /// own scene by <see cref="BoatshipsInteriors"/> and filled from campaign data, one person per service, as in
    /// Mount &amp; Blade). The mode stays Town throughout; leaving the town closes any open interior.</summary>
    public sealed partial class BoatshipsTravelController
    {
        private const int RecruitsOffered = 3;
        private static readonly Color BarkeepShirt = new Color(0.85f, 0.82f, 0.74f);
        private static readonly Color ShopkeeperShirt = new Color(0.36f, 0.46f, 0.38f);
        private static readonly Color MerchantShirt = new Color(0.55f, 0.25f, 0.42f);
        private static readonly Color ArmourerShirt = new Color(0.3f, 0.3f, 0.32f);
        private static readonly Color ShipwrightShirt = new Color(0.62f, 0.5f, 0.32f);
        private static readonly Color AgentShirt = new Color(0.2f, 0.24f, 0.4f);
        private static readonly Color HarbourMasterShirt = new Color(0.15f, 0.2f, 0.4f);
        private static readonly Color ClerkShirt = new Color(0.5f, 0.5f, 0.48f);
        private static readonly Color GuardShirt = new Color(0.55f, 0.14f, 0.12f);

        private BoatshipsInteriors interiors;
        // The street doors of the town being walked, put back when the player steps outside again.
        private readonly List<FpsInteractable> streetDoors = new List<FpsInteractable>();
        // Steps back out onto the street from the building the player is in; null on the street.
        private Action leaveBuilding;

        public void BindInteriors(BoatshipsInteriors rooms) => interiors = rooms;

        private bool CanEnterBuildings => interiors != null && fps != null && activeTown != null;

        /// <summary>Editor play-validation helper: uses a town door (tavern, store, shipwright) from the street.</summary>
        public bool VisitBuildingForTesting(Boatships.TownService service)
        {
            if (Mode != TravelMode.Town || leaveBuilding != null) return false;
            TownService(service);
            return interiors != null && interiors.IsOpen;
        }

        /// <summary>Editor play-validation helper: steps out of the building the player is in, back onto the street.</summary>
        public bool LeaveBuildingForTesting()
        {
            if (leaveBuilding == null) return false;
            leaveBuilding();
            return Mode == TravelMode.Town && (interiors == null || !interiors.IsOpen);
        }

        /// <summary>Puts the player on the town's streets, with its doors to use and Tab to leave.</summary>
        private void WalkStreets(Vector3 spawn, float facing)
        {
            leaveBuilding = null;
            fps.BeginGround(spawn, facing);
            foreach (FpsInteractable door in streetDoors) fps.AddInteractable(door);
            fps.SetExit("Leave town", () => ReturnToMap(false));
            fps.SetStatus(BoatshipsNames.Island(townSite));
        }

        /// <summary>Puts the player inside a building that has just been opened; its door leads back to where they came in.</summary>
        private void WalkInside(InteriorLayout layout, Vector3 doorstep, string building)
        {
            leaveBuilding = () => LeaveInterior(doorstep);
            layout.Exit.Use = leaveBuilding;
            fps.BeginGround(layout.Spawn, layout.Facing);
            foreach (FpsInteractable item in layout.Interactables) fps.AddInteractable(item);
            fps.SetExit("Leave town", () => ReturnToMap(false));
            fps.SetStatus(BoatshipsNames.Island(townSite) + " — " + building);
        }

        /// <summary>Back out onto the street at the door the player came in by, facing the square.</summary>
        private void LeaveInterior(Vector3 doorstep)
        {
            if (interiors != null) interiors.Close();
            Vector2 toPlaza = activeTown != null ? activeTown.Plaza - new Vector2(doorstep.x, doorstep.z) : Vector2.zero;
            float facing = toPlaza.sqrMagnitude > 0.01f ? Mathf.Atan2(toPlaza.x, toPlaza.y) * Mathf.Rad2Deg : 0f;
            WalkStreets(doorstep, facing);
        }

        // ───────────────────────────── The tavern ─────────────────────────────

        /// <summary>The barkeep (hiring, and work aboard other ships for a captain without one), and each sailor on
        /// offer here who has not yet signed on, if the player has a ship to sign them on to.</summary>
        private void EnterTavern()
        {
            if (!CanEnterBuildings) { TavernMenu(townSite, null); return; }
            ArchipelagoWorld.IslandSite site = townSite;
            var barkeep = new InteriorPerson { Prompt = "Talk to the barkeep", Shirt = BarkeepShirt, Hat = HumanoidHat.None, Use = () => TavernMenu(site, null) };
            Vector3 doorstep = fps.FeetPosition;
            WalkInside(interiors.OpenTavern(site, barkeep, Recruits(site)), doorstep, "the tavern");
        }

        private List<InteriorPerson> Recruits(ArchipelagoWorld.IslandSite site)
        {
            var recruits = new List<InteriorPerson>();
            if (!character.OwnsShip) return recruits;
            for (int i = 0; i < RecruitsOffered; i++)
            {
                int slot = i;
                PortEconomy.CrewOffer offer = economy.GetOffer(site, slot);
                if (economy.IsRecruited(offer.Id)) continue;
                string offerId = offer.Id;
                recruits.Add(new InteriorPerson
                {
                    Prompt = "Talk to " + offer.Name + ", " + offer.Role.ToLowerInvariant(),
                    Shirt = Color.HSVToRGB(offer.Skill * 0.037f % 1f, 0.45f, 0.65f),
                    Use = () => RecruitMenu(site, slot),
                    Available = () => !economy.IsRecruited(offerId)
                });
            }
            return recruits;
        }

        private void RecruitMenu(ArchipelagoWorld.IslandSite site, int slot)
        {
            PortEconomy.CrewOffer offer = economy.GetOffer(site, slot);
            string body = offer.Name + " is a " + offer.Role.ToLowerInvariant() + " (skill " + offer.Skill + ") looking for a berth.\n" +
                "Signing on costs " + offer.Cost + " gold, and a wage of " + offer.Wage + ". Gold " + economy.Gold + "   Crew " +
                economy.Crew.Count + "/" + PortEconomy.CrewLimit + ".";
            view.ShowMenu(offer.Name, body, new List<MapMenuOption>
            {
                new MapMenuOption("Hire " + offer.Name + " (" + offer.Cost + " gold)",
                    () => { economy.Recruit(site, slot); Notify(economy.LastMessage); }, economy.Gold >= offer.Cost),
                new MapMenuOption("Not now", null)
            });
        }

        // ───────────────────────────── The store ─────────────────────────────

        /// <summary>The shopkeeper sells ship's supplies; the merchant runs the trade-goods market and the armourer
        /// sells arms and buys treasure (both need the hold and bag to be loaded).</summary>
        private void EnterStore()
        {
            if (!CanEnterBuildings) { StoreMenu(townSite); return; }
            ArchipelagoWorld.IslandSite site = townSite;
            var shopkeeper = new InteriorPerson { Prompt = "Talk to the shopkeeper (ship's supplies)", Shirt = ShopkeeperShirt, Hat = HumanoidHat.None, Use = () => SuppliesMenu(site) };
            InteriorPerson merchant = null, armourer = null;
            if (inventory != null && inventory.Ready)
            {
                merchant = new InteriorPerson { Prompt = "Talk to the merchant (trade goods)", Shirt = MerchantShirt, Use = () => inventory.MarketMenu(site, null) };
                armourer = new InteriorPerson { Prompt = "Talk to the armourer (weapons and armour)", Shirt = ArmourerShirt, Hat = HumanoidHat.None, Use = () => inventory.ArmourerMenu(site, null) };
            }
            Vector3 doorstep = fps.FeetPosition;
            WalkInside(interiors.OpenStore(site, shopkeeper, merchant, armourer), doorstep, "the store");
        }

        // ───────────────────────────── The shipwright ─────────────────────────────

        /// <summary>The shipwright (repairs, the shipyard, commissions, or a first ship for sale); a captain also finds the
        /// prize agent, who deals in the company's ships.</summary>
        private void EnterShipwright()
        {
            if (!CanEnterBuildings) { ShipwrightMenu(townSite, null); return; }
            ArchipelagoWorld.IslandSite site = townSite;
            var shipwright = new InteriorPerson { Prompt = "Talk to the shipwright", Shirt = ShipwrightShirt, Hat = HumanoidHat.StrawHat, Use = () => ShipwrightMenu(site, null) };
            InteriorPerson agent = character.OwnsShip
                ? new InteriorPerson { Prompt = "Talk to the prize agent (your company's ships)", Shirt = AgentShirt, Hat = HumanoidHat.Tricorn, Use = () => CompanyMenu(null) }
                : null;
            Vector3 doorstep = fps.FeetPosition;
            WalkInside(interiors.OpenShipwright(site, shipwright, agent), doorstep, "the shipwright's");
        }

        // ───────────────────────────── The harbour office ─────────────────────────────

        /// <summary>The harbour master (setting sail, the harbour's services); the sergeant of the guard, who takes
        /// prisoners for their bounty while there are any; and, for a captain without a ship, the clerk who books passage.</summary>
        private void EnterHarbourOffice()
        {
            if (!CanEnterBuildings) { HarborMenu(townSite); return; }
            ArchipelagoWorld.IslandSite site = townSite;
            var harbourMaster = new InteriorPerson { Prompt = "Talk to the harbour master", Shirt = HarbourMasterShirt, Hat = HumanoidHat.Tricorn, Use = () => HarborMenu(site) };
            var sergeant = new InteriorPerson
            {
                Prompt = "Hand your prisoners to the sergeant of the guard", Shirt = GuardShirt, Hat = HumanoidHat.Tricorn,
                Use = () => PrisonersMenu(true, null), Available = () => economy.Prisoners.Count > 0
            };
            InteriorPerson clerk = character.OwnsShip ? null
                : new InteriorPerson { Prompt = "Talk to the shipping clerk (book passage)", Shirt = ClerkShirt, Hat = HumanoidHat.None, Use = () => PassageMenu(site, null) };
            Vector3 doorstep = fps.FeetPosition;
            WalkInside(interiors.OpenHarbourOffice(site, harbourMaster, clerk, sergeant), doorstep, "the harbour office");
        }
    }
}
