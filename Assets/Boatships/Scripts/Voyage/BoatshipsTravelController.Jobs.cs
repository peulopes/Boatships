using System;
using System.Collections.Generic;
using UnityEngine;

namespace Boatships
{
    /// <summary>Work aboard AI ships, booked passage, and buying a first ship.</summary>
    public sealed partial class BoatshipsTravelController
    {
        // ───────────────────────────── Jobs and passage ─────────────────────────────

        public int ShipPrice => Mathf.RoundToInt(600f * (1f - character.Skill(CharacterSkill.Trade) * 0.03f));

        public List<JobOffer> JobOffers(ArchipelagoWorld.IslandSite port)
        {
            var offers = new List<JobOffer>();
            if (ports.Count < 2) return offers;
            int faction = BoatshipsFactions.OfPort(port.Cell);
            MapFaction[] employers = faction == 0 ? new[] { MapFaction.Merchant, MapFaction.Merchant, MapFaction.Navy } :
                faction == 1 ? new[] { MapFaction.Navy, MapFaction.Merchant, MapFaction.Navy } :
                new[] { MapFaction.Pirate, MapFaction.Merchant, MapFaction.Pirate };
            var rng = new System.Random(Hash(world.Seed, port.Cell.x, port.Cell.y, Day));
            int leadership = character.Skill(CharacterSkill.Leadership);
            foreach (MapFaction employer in employers)
            {
                ArchipelagoWorld.IslandSite destination = port;
                for (int i = 0; i < 8 && destination.Cell == port.Cell; i++) destination = ports[rng.Next(ports.Count)];
                if (destination.Cell == port.Cell) continue;
                int role = rng.Next(RoleNames.Length);
                CharacterSkill skill = RoleSkills[role];
                float distance = Vector2.Distance(port.Center, destination.Center);
                float multiplier = employer == MapFaction.Merchant ? 1f : employer == MapFaction.Navy ? 1.25f : 1.8f;
                offers.Add(new JobOffer
                {
                    Employer = employer,
                    Ship = BoatshipsNames.Ship(rng),
                    Role = RoleNames[role],
                    Skill = skill,
                    Destination = destination,
                    Pay = Mathf.RoundToInt((20f + distance * 0.12f) * multiplier *
                        (1f + character.Skill(skill) * 0.08f + leadership * 0.03f)),
                    Days = distance / SpeedOf(employer, 2) * HoursPerSecond / 24f,
                    Risk = employer == MapFaction.Merchant ? "low" : employer == MapFaction.Navy ? "moderate" : "high"
                });
            }
            return offers;
        }

        private void JobsMenu(ArchipelagoWorld.IslandSite port, Action back)
        {
            var options = new List<MapMenuOption>();
            foreach (JobOffer offer in JobOffers(port))
            {
                JobOffer chosen = offer;
                options.Add(new MapMenuOption(offer.Ship + " (" + FactionName(offer.Employer) + ") to " +
                    BoatshipsNames.Island(offer.Destination) + " — " + offer.Role + " — " + offer.Pay + " gold, risk " + offer.Risk,
                    () => AcceptJob(chosen, port, MapJobKind.Crew, 0)));
            }
            options.Add(new MapMenuOption("Back", back));
            view.ShowMenu("Tavern — Work aboard a ship",
                "Captains are looking for hands. You are paid when the ship reaches its destination, and the role's skill improves with the work. " +
                "If the ship is attacked, you will be asked to fight.\nNew postings appear every day.\n" +
                (options.Count == 1 ? "\nNo ships are hiring today." : ""), options);
        }

        public List<PassageOffer> PassageOffers(ArchipelagoWorld.IslandSite port)
        {
            var offers = new List<PassageOffer>();
            var others = ports.FindAll(site => site.Cell != port.Cell);
            others.Sort((a, b) => (a.Center - port.Center).sqrMagnitude.CompareTo((b.Center - port.Center).sqrMagnitude));
            float discount = 1f - character.Skill(CharacterSkill.Trade) * 0.04f;
            for (int i = 0; i < others.Count && i < 3; i++)
            {
                float distance = Vector2.Distance(port.Center, others[i].Center);
                offers.Add(new PassageOffer
                {
                    Destination = others[i],
                    Cost = Mathf.Max(5, Mathf.RoundToInt((8f + distance * 0.08f) * discount)),
                    Days = distance / SpeedOf(MapFaction.Merchant, 1) * HoursPerSecond / 24f
                });
            }
            return offers;
        }

        private void PassageMenu(ArchipelagoWorld.IslandSite port, Action back)
        {
            var options = new List<MapMenuOption>();
            foreach (PassageOffer offer in PassageOffers(port))
            {
                PassageOffer chosen = offer;
                options.Add(new MapMenuOption("To " + BoatshipsNames.Island(offer.Destination) + " — " + offer.Cost +
                    " gold (" + offer.Days.ToString("0.0") + " days)", () =>
                    {
                        if (!economy.TryAdjustGold(-chosen.Cost)) { Notify("You cannot afford the fare."); PassageMenu(port, back); return; }
                        var job = new JobOffer { Employer = MapFaction.Merchant, Ship = BoatshipsNames.Ship(random),
                            Role = "Passenger", Skill = CharacterSkill.Trade, Destination = chosen.Destination };
                        AcceptJob(job, port, MapJobKind.Passage, chosen.Cost);
                    }, economy.Gold >= offer.Cost));
            }
            options.Add(new MapMenuOption("Back", back));
            view.ShowMenu("Docks — Book passage", "Merchant ships take paying passengers. Your Trade skill lowers the fare.", options);
        }

        private void AcceptJob(JobOffer offer, ArchipelagoWorld.IslandSite origin, MapJobKind kind, int fare)
        {
            if (Mode == TravelMode.Town) ReturnToMap(false);
            MapParty employer = new MapParty
            {
                id = "party_" + state.serial++,
                name = offer.Ship,
                faction = offer.Employer,
                tier = offer.Employer == MapFaction.Merchant ? 1 : offer.Employer == MapFaction.Navy ? 3 : 2,
                speed = SpeedOf(offer.Employer, 2),
                destination = offer.Destination.Cell,
                position = Coast(origin, offer.Destination.Center, 8f),
                employer = true
            };
            state.parties.Add(employer);
            state.job = new MapJob
            {
                kind = kind, employer = offer.Employer, ship = offer.Ship, role = offer.Role, skill = offer.Skill,
                origin = origin.Cell, destination = offer.Destination.Cell, pay = kind == MapJobKind.Crew ? offer.Pay : 0,
                partyId = employer.id
            };
            state.position = employer.position;
            state.hasTarget = false; state.interceptId = null;
            Notify(kind == MapJobKind.Crew ?
                "You signed on as " + offer.Role.ToLowerInvariant() + " aboard the " + offer.Ship + ", bound for " +
                BoatshipsNames.Island(offer.Destination) + "." :
                "You paid " + fare + " gold for passage aboard the " + offer.Ship + ".");
            Save();
        }

        private void CompleteJob(MapParty employer, ArchipelagoWorld.IslandSite destination)
        {
            MapJob job = state.job;
            state.parties.Remove(employer);
            state.position = employer.position;
            state.job = new MapJob();
            string text;
            if (job.kind == MapJobKind.Crew)
            {
                economy.TryAdjustGold(job.pay);
                string level = character.AddExperience(job.skill, 45);
                character.CountVoyage();
                MapFaction worked = job.employer;
                economy.TryCampaignChange(progress =>
                {
                    if (worked == MapFaction.Merchant) progress.merchantReputation += 2;
                    else if (worked == MapFaction.Navy) progress.navyReputation += 3;
                    else { progress.navyReputation -= 4; progress.freePortReputation += 3; }
                });
                text = "The " + job.ship + " made port. You were paid " + job.pay + " gold for your work as " +
                    job.role.ToLowerInvariant() + "." + (level != null ? " " + level : "");
            }
            else text = "You stepped ashore from the " + job.ship + ".";
            Arrive(destination, text);
        }

        private void BuyShip(ArchipelagoWorld.IslandSite port)
        {
            int price = ShipPrice;
            bool walking = Mode == TravelMode.Town;
            if (character.OwnsShip || !economy.TryAdjustGold(-price))
            {
                if (walking) ShipwrightMenu(port, "The shipwright shakes his head."); else TownMenu(port, "The shipwright shakes his head.");
                return;
            }
            if (flooding != null) flooding.ResetShipForDemo();
            ShipCustomization fitting = ship != null ? ship.GetComponent<ShipCustomization>() : null;
            if (fitting != null) fitting.InstallStarterCannons(); // a new sloop comes with all four guns
            character.SetOwnsShip(true);
            character.ApplyShipColors();
            Save();
            const string bought = "You are now the captain of your own sloop! She is moored at the pier. Stock up on rations at the store before you sail.";
            if (walking) ShipwrightMenu(port, bought); else TownMenu(port, bought);
        }
    }
}
