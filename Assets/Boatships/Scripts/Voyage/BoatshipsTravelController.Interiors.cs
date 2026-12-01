using System.Collections.Generic;
using UnityEngine;

namespace Boatships
{
    /// <summary>Walking a town in first person: its streets, and the buildings that can be entered (each built in its
    /// own scene by <see cref="BoatshipsInteriors"/> and filled from campaign data). The mode stays Town throughout;
    /// leaving the town closes any open interior.</summary>
    public sealed partial class BoatshipsTravelController
    {
        private const int RecruitsOffered = 3;
        private static readonly Color BarkeepShirt = new Color(0.85f, 0.82f, 0.74f);

        private BoatshipsInteriors interiors;
        // The street doors of the town being walked, put back when the player steps outside again.
        private readonly List<FpsInteractable> streetDoors = new List<FpsInteractable>();

        public void BindInteriors(BoatshipsInteriors rooms) => interiors = rooms;

        /// <summary>Editor play-validation helper: steps from the town's streets into its tavern.</summary>
        public bool VisitTavernForTesting()
        {
            if (Mode != TravelMode.Town) return false;
            EnterTavern();
            return interiors != null && interiors.IsOpen;
        }

        /// <summary>Puts the player on the town's streets, with its doors to use and Tab to leave.</summary>
        private void WalkStreets(Vector3 spawn, float facing)
        {
            fps.BeginGround(spawn, facing);
            foreach (FpsInteractable door in streetDoors) fps.AddInteractable(door);
            fps.SetExit("Leave town", () => ReturnToMap(false));
            fps.SetStatus(BoatshipsNames.Island(townSite));
        }

        /// <summary>Through the tavern door: the barkeep and this week's recruits are inside. Without the interior
        /// system the tavern is the usual menu.</summary>
        private void EnterTavern()
        {
            if (interiors == null || fps == null || activeTown == null) { TavernMenu(townSite, null); return; }
            Vector3 doorstep = fps.FeetPosition;
            InteriorLayout layout = interiors.OpenTavern(townSite, TavernPeople());
            layout.Exit.Use = () => LeaveInterior(doorstep);
            fps.BeginGround(layout.Spawn, layout.Facing);
            foreach (FpsInteractable item in layout.Interactables) fps.AddInteractable(item);
            fps.SetExit("Leave town", () => ReturnToMap(false));
            fps.SetStatus(BoatshipsNames.Island(townSite) + " — the tavern");
        }

        /// <summary>The barkeep (hiring, and work aboard other ships for a captain without one), then each sailor on
        /// offer here who has not yet signed on, if the player has a ship to sign them on to.</summary>
        private List<InteriorPerson> TavernPeople()
        {
            ArchipelagoWorld.IslandSite site = townSite;
            var people = new List<InteriorPerson>
            {
                new InteriorPerson { Prompt = "Talk to the barkeep", Shirt = BarkeepShirt, Hat = HumanoidHat.None, Use = () => TavernMenu(site, null) }
            };
            if (!character.OwnsShip) return people;
            for (int i = 0; i < RecruitsOffered; i++)
            {
                int slot = i;
                PortEconomy.CrewOffer offer = economy.GetOffer(site, slot);
                if (economy.IsRecruited(offer.Id)) continue;
                string offerId = offer.Id;
                people.Add(new InteriorPerson
                {
                    Prompt = "Talk to " + offer.Name + ", " + offer.Role.ToLowerInvariant(),
                    Shirt = Color.HSVToRGB(offer.Skill * 0.037f % 1f, 0.45f, 0.65f),
                    Use = () => RecruitMenu(site, slot),
                    Available = () => !economy.IsRecruited(offerId)
                });
            }
            return people;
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

        /// <summary>Back out onto the street at the door the player came in by, facing the square.</summary>
        private void LeaveInterior(Vector3 doorstep)
        {
            if (interiors != null) interiors.Close();
            Vector2 toPlaza = activeTown != null ? activeTown.Plaza - new Vector2(doorstep.x, doorstep.z) : Vector2.zero;
            float facing = toPlaza.sqrMagnitude > 0.01f ? Mathf.Atan2(toPlaza.x, toPlaza.y) * Mathf.Rad2Deg : 0f;
            WalkStreets(doorstep, facing);
        }
    }
}
