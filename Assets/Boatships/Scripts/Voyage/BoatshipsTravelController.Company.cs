using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Boatships
{
    /// <summary>Battle orders for the company's ships (they fight alongside the flagship; see BoatshipsEncounterDirector).</summary>
    public sealed partial class BoatshipsTravelController
    {
        private void CycleCompanyOrders()
        {
            CompanyOrders next = (CompanyOrders)(((int)director.Orders + 1) % 3);
            if (director.SetOrders(next)) Notify("Company orders: " + BoatshipsEncounterDirector.DescribeOrders(next) + ".");
            else Notify("The orders could not be signalled.");
        }

        /// <summary>O in battle signals the next order to the company: engage → cripple → hold back.</summary>
        private void HandleCompanyOrdersKey()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null || !keyboard.oKey.wasPressedThisFrame) return;
            if (BoatshipsUI.Typing || BoatshipsDebugMenu.IsOpen || view.MenuOpen || OverlayOpen) return;
            if (economy.CompanySize == 0) { Notify("You have no company ships to signal. Give a captured ship a captain first."); return; }
            CycleCompanyOrders();
        }

        // ───────────────────────────── Prizes and the company ─────────────────────────────

        private void OnPrizeTaken(EncounterRecord record)
        {
            if (record == null || pendingPrizes.Contains(record.id)) return;
            pendingPrizes.Add(record.id);
            string experience = character != null ? character.AddExperience(CharacterSkill.Leadership, 15) : null;
            bool fighting = battleIds.Count > 0 && director.RemainingHostiles(battleIds) > 0;
            Notify("Prize taken! Not one of her crew is left standing — " + record.DisplayName + " is yours." +
                (fighting ? " Give her orders once the battle is over." : "") + (experience != null ? " " + experience : ""));
        }

        private EncounterRecord FindCaptured(string id) =>
            economy.Campaign.encounters.Find(item => item.id == id && item.captured && !item.sold);

        private static string Percent(float fraction) => Mathf.RoundToInt(Mathf.Clamp01(fraction) * 100f) + "%";

        /// <summary>Orders for a freshly taken ship: put a captain aboard, sell her, or decide later.</summary>
        private void PrizeMenu(string id)
        {
            EncounterRecord prize = FindCaptured(id);
            if (prize == null) return;
            int value = prize.PrizeValue;
            string body = "The last of her crew has fallen and " + prize.DisplayName + " is yours, still afloat with " +
                Percent(prize.hullFraction) + " of her hull intact.\n\n" +
                "Appoint one of your sailors as her captain and she sails in your company, or sell her to a prize agent for " +
                value + " gold.\n\nGold " + economy.Gold + "   Company ships " + economy.CompanySize;
            view.ShowMenu("Prize Taken", body, new List<MapMenuOption>
            {
                new MapMenuOption("Take her into your company — appoint a captain", () => CaptainMenu(id, () => PrizeMenu(id)),
                    HasCaptainCandidates()),
                new MapMenuOption("Sell her — " + value + " gold", () => SellShip(id, null)),
                new MapMenuOption("Decide later (a prize crew sails her in your wake)", null)
            });
        }

        private bool HasCaptainCandidates()
        {
            foreach (PortEconomy.CrewMember member in economy.Crew) if (economy.CanCaptain(member)) return true;
            return false;
        }

        /// <summary>Choose which sailor leaves the flagship's crew to command the ship.</summary>
        private void CaptainMenu(string id, Action back)
        {
            EncounterRecord vessel = FindCaptured(id);
            if (vessel == null) return;
            var candidates = new List<PortEconomy.CrewMember>();
            foreach (PortEconomy.CrewMember member in economy.Crew) if (economy.CanCaptain(member)) candidates.Add(member);
            candidates.Sort((a, b) => b.skill.CompareTo(a.skill));
            var options = new List<MapMenuOption>();
            for (int i = 0; i < candidates.Count && i < 8; i++)
            {
                PortEconomy.CrewMember member = candidates[i];
                string key = member.offerKey;
                options.Add(new MapMenuOption(member.displayName + ", " + member.role + " (skill " + member.skill + ")", () =>
                {
                    bool appointed = economy.AppointCaptain(id, key);
                    Notify(economy.LastMessage);
                    if (!appointed) CaptainMenu(id, back);
                }));
            }
            options.Add(new MapMenuOption("Back", back));
            string current = vessel.InCompany ? "She is commanded by Captain " + vessel.captainName + ", who will rejoin your crew if replaced.\n\n" : "";
            view.ShowMenu("Appoint a Captain", current + "Who will command " + vessel.DisplayName + "? The sailor you choose leaves " +
                "your flagship's crew to take her helm. Your crew: " + economy.Crew.Count + ".", options);
        }

        private void SellShip(string id, Action after)
        {
            if (director.SellCaptured(id, out int price))
            {
                Notify(economy.LastMessage);
                EnforcePrisonerCapacity("held aboard her went with the sale");
                after?.Invoke();
            }
            else Notify("The sale fell through. " + economy.LastMessage);
        }

        /// <summary>Every ship taken in battle: captains, condition and value, with orders for each.</summary>
        public void CompanyMenu(Action back)
        {
            if (!Live) return;
            List<EncounterRecord> ships = economy.CapturedShips();
            var body = new System.Text.StringBuilder();
            body.Append("Your flagship and ").Append(ships.Count == 0 ? "no other ships." : ships.Count + " more:");
            foreach (EncounterRecord vessel in ships)
            {
                body.Append("\n• ").Append(Capitalize(vessel.DisplayName)).Append(" — ")
                    .Append(vessel.InCompany ? "Captain " + vessel.captainName + " (skill " + vessel.captainSkill + ")" : "prize crew, awaiting orders")
                    .Append(", hull ").Append(Percent(vessel.hullFraction)).Append(", worth ").Append(vessel.PrizeValue).Append(" gold");
            }
            if (ships.Count == 0) body.Append("\n\nTake an enemy intact by killing her entire crew in a boarding action, then give her a captain.");
            var options = new List<MapMenuOption>();
            foreach (EncounterRecord vessel in ships)
            {
                string id = vessel.id;
                options.Add(new MapMenuOption("Orders for " + vessel.DisplayName, () => ShipOrdersMenu(id, back)));
            }
            body.Append("\n\nBattle orders: ").Append(BoatshipsEncounterDirector.DescribeOrders(director.Orders))
                .Append(". Ships with a captain fight alongside you; prizes without one only follow.");
            body.Append("\n\nPrisoners ").Append(economy.Prisoners.Count).Append("/").Append(PrisonerCapacityNow());
            options.Add(new MapMenuOption("Change battle orders (now: " + director.Orders + ")", () =>
            {
                CycleCompanyOrders();
                CompanyMenu(back);
            }));
            options.Add(new MapMenuOption("Prisoners (" + economy.Prisoners.Count + ")", () => PrisonersMenu(false, () => CompanyMenu(back)),
                economy.Prisoners.Count > 0));
            options.Add(new MapMenuOption(back != null ? "Back" : "Close", back));
            view.ShowMenu("Your Company", body.ToString(), options);
        }

        private void ShipOrdersMenu(string id, Action back)
        {
            EncounterRecord vessel = FindCaptured(id);
            if (vessel == null) { CompanyMenu(back); return; }
            Action again = () => ShipOrdersMenu(id, back);
            int value = vessel.PrizeValue;
            view.ShowMenu(Capitalize(vessel.DisplayName),
                (vessel.InCompany ? "Commanded by Captain " + vessel.captainName + ", " + vessel.captainRole + " (skill " + vessel.captainSkill + ")."
                    : "Sailed by a prize crew. She needs a captain to join your company.") +
                "\nHull " + Percent(vessel.hullFraction) + ". A buyer would pay " + value + " gold.",
                new List<MapMenuOption>
                {
                    new MapMenuOption(vessel.InCompany ? "Replace her captain" : "Appoint a captain", () => CaptainMenu(id, again),
                        HasCaptainCandidates()),
                    new MapMenuOption("Sell her — " + value + " gold" + (vessel.InCompany ? " (her captain rejoins your crew)" : ""),
                        () => SellShip(id, () => CompanyMenu(back))),
                    new MapMenuOption("Back", () => CompanyMenu(back))
                });
        }
    }
}
