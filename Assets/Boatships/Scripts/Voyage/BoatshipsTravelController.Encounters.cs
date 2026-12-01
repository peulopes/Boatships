using System;
using System.Collections.Generic;
using UnityEngine;

namespace Boatships
{
    /// <summary>Meeting other parties at sea: threats, hails, and fights aboard an employer's ship.</summary>
    public sealed partial class BoatshipsTravelController
    {
        // ───────────────────────────── Encounters ─────────────────────────────

        private float EscapeChance(MapParty party)
        {
            float chance = 0.3f + character.Skill(CharacterSkill.Sailing) * 0.07f - (party.tier - 1) * 0.08f +
                (PlayerSpeed > party.speed ? 0.15f : 0f);
            return Mathf.Clamp(chance, 0.05f, 0.9f);
        }

        private string ShipSummary =>
            "Your ship: hull " + (docking.Hull != null && docking.Hull.TotalBlocks > 0 ?
                Mathf.RoundToInt(100f * docking.Hull.RemainingBlocks / docking.Hull.TotalBlocks) : 100) +
            "%   Crew " + economy.Crew.Count + "   Gold " + economy.Gold;

        private void ThreatMenu(MapParty party)
        {
            bool navy = party.faction == MapFaction.Navy;
            float chance = EscapeChance(party);
            int bribe = 35 * party.tier + 15;
            var options = new List<MapMenuOption>
            {
                new MapMenuOption("Engage them in battle", () => EnterBattle(party)),
                new MapMenuOption("Try to outrun them (" + Mathf.RoundToInt(chance * 100f) + "% chance)", () =>
                {
                    if (random.NextDouble() < chance)
                    {
                        party.cooldown = 20f;
                        Vector2 away = party.position - state.position;
                        party.position = KeepOnWater(party.position + (away.sqrMagnitude > 0.01f ? away.normalized : Vector2.up) * 12f);
                        string level = character.AddExperience(CharacterSkill.Sailing, 15);
                        Notify("You caught the wind and slipped away." + (level != null ? " " + level : ""));
                    }
                    else { Notify("They cut you off! Prepare for battle."); EnterBattle(party); }
                }),
                new MapMenuOption((navy ? "Surrender and pay a fine (" : "Pay them off (") + bribe + " gold)", () =>
                {
                    if (!economy.TryAdjustGold(-bribe)) { ThreatMenu(party); return; }
                    party.cooldown = 120f;
                    Notify(navy ? "The Navy takes your coin and lets you go — this time." : "The pirates count your gold and sheer off.");
                }, economy.Gold >= bribe)
            };
            view.ShowMenu(navy ? "The Navy has found you" : "Pirates!",
                Capitalize(Describe(party)) + " (tier " + party.tier + ") is bearing down on you" +
                (navy ? ", flying the Royal Navy ensign. They mean to arrest you." : ".") + "\n\n" + ShipSummary, options);
        }

        private void HailMenu(MapParty party)
        {
            state.interceptId = null;
            var options = new List<MapMenuOption>();
            string body;
            if (party.faction == MapFaction.Pirate)
            {
                body = "You have run down " + Describe(party) + " (tier " + party.tier + ").";
                options.Add(new MapMenuOption("Attack the pirates", () => EnterBattle(party)));
            }
            else if (party.faction == MapFaction.Merchant)
            {
                body = "You hail " + Describe(party) + ". Her crew eyes your guns nervously.";
                options.Add(new MapMenuOption("Attack them (Merchant League reputation -10)", () =>
                {
                    economy.TryCampaignChange(progress => progress.merchantReputation -= 10);
                    EnterBattle(party);
                }));
            }
            else
            {
                body = "You hail " + Describe(party) + ". The officers watch you through their spyglasses.";
                options.Add(new MapMenuOption("Attack them (Royal Navy reputation -15)", () =>
                {
                    economy.TryCampaignChange(progress => progress.navyReputation -= 15);
                    EnterBattle(party);
                }));
            }
            options.Add(new MapMenuOption("Leave them be", () => party.cooldown = 10f));
            view.ShowMenu(Capitalize(Describe(party)), body + "\n\n" + ShipSummary, options);
        }

        private void CrewBattleMenu(MapParty attacker)
        {
            MapParty employer = FindParty(state.job.partyId);
            if (employer == null) { state.job = new MapJob(); return; }
            bool passenger = state.job.kind == MapJobKind.Passage;
            view.ShowMenu("Attack on the " + employer.name + "!",
                Capitalize(Describe(attacker)) + " (tier " + attacker.tier + ") closes on " + Describe(employer) +
                ". The bosun hands out cutlasses" + (passenger ? " to passengers too." : ".") +
                "\n\nYour Fighting skill is " + character.Skill(CharacterSkill.Fighting) + ".",
                new List<MapMenuOption>
                {
                    new MapMenuOption("Fight alongside the crew (man the guns, repel boarders)", () => StartCrewBattle(attacker, employer)),
                    new MapMenuOption("Keep your head down", () => ResolveCrewBattle(attacker, employer, false))
                });
        }

        /// <summary>First-person fight aboard the employer's ship. Falls back to an auto-resolve if it cannot start.</summary>
        private void StartCrewBattle(MapParty attacker, MapParty employer)
        {
            if (crewBattle == null || fps == null) { ResolveCrewBattle(attacker, employer, true); return; }
            SwitchMode(TravelMode.CrewBattle);
            SetShipControls(false);
            PlaceShip(KeepOnWater(state.position), attacker.position);
            float heading = Mathf.Atan2(employer.heading.x, employer.heading.y) * Mathf.Rad2Deg;
            bool started = crewBattle.Begin(employer.name, employer.tier, heading, attacker.tier, BattleKinds(attacker),
                ship.position, (won, fought, summary) =>
                {
                    SwitchMode(TravelMode.Map);
                    ApplyCrewBattleOutcome(attacker, employer, won, fought, summary);
                });
            if (started) return;
            SwitchMode(TravelMode.Map);
            ResolveCrewBattle(attacker, employer, true);
        }

        private void ResolveCrewBattle(MapParty attacker, MapParty employer, bool fight)
        {
            float own = employer.tier + (fight ? 0.7f * character.CrewCombatPower : 0.15f);
            float enemy = attacker.tier * 1.05f;
            bool won = random.NextDouble() < Mathf.Clamp(own / (own + enemy), 0.1f, 0.9f);
            ApplyCrewBattleOutcome(attacker, employer, won, fight, null);
        }

        private void ApplyCrewBattleOutcome(MapParty attacker, MapParty employer, bool won, bool fight, string summary)
        {
            string opening = string.IsNullOrEmpty(summary) ? "" : summary + " ";
            if (won)
            {
                state.parties.Remove(attacker);
                string text = opening + "The attackers were driven off!";
                if (fight)
                {
                    int bonus = 15 + 10 * attacker.tier;
                    economy.TryAdjustGold(bonus);
                    string level = character.AddExperience(CharacterSkill.Fighting, 30);
                    text += " The captain pays you a " + bonus + " gold bonus for your courage." + (level != null ? " " + level : "");
                }
                else text += " You kept out of harm's way while the crew did the fighting.";
                Save();
                view.ShowMenu("Victory", text, new List<MapMenuOption> { new MapMenuOption("Continue the voyage", null) });
                return;
            }
            state.parties.Remove(employer);
            bool arrested = state.job.employer == MapFaction.Pirate && attacker.faction == MapFaction.Navy;
            state.job = new MapJob();
            int lost = economy.Gold / 2;
            if (lost > 0) economy.TryAdjustGold(-lost);
            string experience = fight ? character.AddExperience(CharacterSkill.Fighting, 15) : null;
            if (!world.TryNearestIslandOfKind(new Vector3(state.position.x, 0f, state.position.y), IslandKind.PortSite,
                out ArchipelagoWorld.IslandSite port)) port = default;
            state.position = Coast(port, state.position, 8f);
            state.lastPort = port.Cell;
            Save();
            string story = opening + (arrested ?
                "The Navy seized the ship. You were fined " + lost + " gold and released at " + BoatshipsNames.Island(port) + "." :
                "The " + employer.name + " was taken. The attackers emptied your pockets (" + lost +
                " gold) and put you ashore at " + BoatshipsNames.Island(port) + ".");
            view.ShowMenu("Defeat", story + (experience != null ? "\n" + experience : ""),
                new List<MapMenuOption> { new MapMenuOption("Continue", () => TownMenu(port, null)) });
        }

        private static string Capitalize(string text) =>
            string.IsNullOrEmpty(text) ? text : char.ToUpperInvariant(text[0]) + text.Substring(1);

        private static List<EncounterKind> BattleKinds(MapParty party)
        {
            var kinds = new List<EncounterKind>();
            if (party.faction == MapFaction.Merchant) kinds.Add(EncounterKind.Brig);
            else if (party.faction == MapFaction.Navy)
            {
                kinds.Add(EncounterKind.Patrol);
                if (party.tier >= 3) kinds.Add(EncounterKind.Patrol);
            }
            else
            {
                kinds.Add(party.tier <= 2 ? EncounterKind.Raider : EncounterKind.Brig);
                if (party.tier >= 3) kinds.Add(EncounterKind.Raider);
                if (party.tier >= 5) kinds.Add(EncounterKind.Raider);
            }
            return kinds;
        }
    }
}
