using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Boatships
{
    /// <summary>How much of one good the player has recently bought (positive) or sold (negative) at one port.</summary>
    [Serializable]
    public sealed class MarketPressure
    {
        public int x;
        public int y;
        public string id;
        public float units;
        /// <summary>Campaign hour when <see cref="units"/> was last brought up to date.</summary>
        public float hours;
    }

    public sealed partial class BoatshipsInventory
    {
        // A pressure this small no longer moves any price by a whole gold piece.
        private const float ForgottenPressure = 0.5f;
        private const int BestMarketsShown = 3;

        /// <summary>The player's price edge from Trade skill: 1% per level, up to <see cref="BoatshipsTradeMarket.MaxTradeEdge"/>.</summary>
        public float TradeEdge => character != null
            ? Mathf.Clamp(character.Skill(CharacterSkill.Trade) * 0.01f, 0f, BoatshipsTradeMarket.MaxTradeEdge) : 0f;

        /// <summary>A port's market for one good right now, including the player's recent trading there.</summary>
        public MarketStall StallAt(ArchipelagoWorld.IslandSite port, ItemDef item) =>
            new MarketStall(item, BoatshipsTradeMarket.RestingValue(item, port, travel.Day), PressureAt(port.Cell, item.Id));

        /// <summary>Buys trade goods into the hold. Fails without changing anything if gold or hold space is short.</summary>
        public bool TryBuyCargo(ArchipelagoWorld.IslandSite port, string itemId, int count, out int paid)
        {
            paid = 0;
            ItemDef item = BoatshipsItems.Get(itemId);
            if (!Ready || item == null || item.Kind != ItemKind.TradeGood || count <= 0 || Free < count * item.Weight) return false;
            int cost = BoatshipsTradeMarket.QuoteBuy(StallAt(port, item), count, TradeEdge);
            if (!economy.TryAdjustGold(-cost)) return false;
            Add(state.cargo, item.Id, count);
            FindStack(state.cargo, item.Id).paid += cost;
            AddPressure(port.Cell, item, count);
            Save();
            paid = cost;
            return true;
        }

        /// <summary>Sells trade goods from the hold. <paramref name="profit"/> is the takings less what was paid for them.</summary>
        public bool TrySellCargo(ArchipelagoWorld.IslandSite port, string itemId, int count, out int earned, out int profit)
        {
            earned = 0; profit = 0;
            ItemDef item = BoatshipsItems.Get(itemId);
            ItemStack stack = Ready ? FindStack(state.cargo, itemId) : null;
            if (item == null || stack == null || count <= 0 || stack.count < count) return false;
            int takings = BoatshipsTradeMarket.QuoteSell(StallAt(port, item), count, TradeEdge);
            if (!economy.TryAdjustGold(takings)) return false;
            int basis = (int)((long)stack.paid * count / stack.count);
            stack.paid -= basis;
            Remove(state.cargo, item.Id, count);
            AddPressure(port.Cell, item, -count);
            if (character != null) character.AddExperience(CharacterSkill.Trade, Mathf.Clamp(takings / 40, 1, 20));
            Save();
            earned = takings;
            profit = takings - basis;
            return true;
        }

        // ───────────────────────────── Market memory ─────────────────────────────

        private float PressureAt(Vector2Int cell, string itemId)
        {
            MarketPressure entry = FindPressure(cell, itemId);
            return entry == null ? 0f : BoatshipsTradeMarket.Decay(entry.units, travel.Hours - entry.hours);
        }

        private void AddPressure(Vector2Int cell, ItemDef item, int units)
        {
            float now = travel.Hours;
            MarketPressure entry = FindPressure(cell, item.Id);
            if (entry == null)
            {
                entry = new MarketPressure { x = cell.x, y = cell.y, id = item.Id };
                state.market.Add(entry);
            }
            float limit = BoatshipsTradeMarket.PressureLimit(item);
            entry.units = Mathf.Clamp(BoatshipsTradeMarket.Decay(entry.units, now - entry.hours) + units, -limit, limit);
            entry.hours = now;
            ForgetSettledMarkets(now);
        }

        /// <summary>Drops ports whose prices have recovered, so the save does not grow with every market ever visited.</summary>
        private void ForgetSettledMarkets(float now)
        {
            for (int i = state.market.Count - 1; i >= 0; i--)
            {
                MarketPressure entry = state.market[i];
                if (Mathf.Abs(BoatshipsTradeMarket.Decay(entry.units, now - entry.hours)) < ForgottenPressure) state.market.RemoveAt(i);
            }
        }

        private MarketPressure FindPressure(Vector2Int cell, string itemId)
        {
            foreach (MarketPressure entry in state.market)
                if (entry.x == cell.x && entry.y == cell.y && entry.id == itemId) return entry;
            return null;
        }

        private static ItemStack FindStack(List<ItemStack> stacks, string itemId)
        {
            foreach (ItemStack stack in stacks) if (stack.id == itemId) return stack;
            return null;
        }

        // ───────────────────────────── Menus ─────────────────────────────

        /// <summary>Trade goods market of a port: buy what this region makes, sell it where it is wanted.</summary>
        public void MarketMenu(ArchipelagoWorld.IslandSite port, Action back, string message = null)
        {
            if (!Ready) return;
            TradeArea area = BoatshipsTradeMarket.AreaOf(port);
            float edge = TradeEdge;
            var options = new List<MapMenuOption>();
            foreach (ItemDef good in BoatshipsItems.OfKind(ItemKind.TradeGood))
            {
                ItemDef item = good;
                MarketStall stall = StallAt(port, item);
                options.Add(new MapMenuOption(item.Name + " — buy " + BoatshipsTradeMarket.UnitBuyPrice(stall, 0, edge) +
                    " / sell " + BoatshipsTradeMarket.UnitSellPrice(stall, 0, edge) + "  (hold " + Count(state.cargo, item.Id) + ")" +
                    MarketTag(area, stall), () => TradeMenu(port, item, back)));
            }
            options.Add(new MapMenuOption("Back", back));
            var body = new StringBuilder();
            if (message != null) body.Append(message).Append("\n\n");
            body.Append("A ").Append(BoatshipsFactions.Name(BoatshipsFactions.OfPort(port.Cell))).Append(" port in ")
                .Append(BoatshipsTradeMarket.AreaName(area)).Append(".\n")
                .Append("Made cheaply here: ").Append(Names(BoatshipsTradeMarket.Exports(area))).Append("\n")
                .Append("Wanted here: ").Append(Names(BoatshipsTradeMarket.Imports(area))).Append("\n\n")
                .Append("Gold ").Append(economy.Gold).Append("   Hold ").Append(Used).Append(" / ").Append(Capacity).Append("\n")
                .Append("Buy where a good is made and sell where it is wanted; the further apart, the better the price. " +
                    "Every lot you sell to one port makes its buyers pay less for the next, until the glut clears in a few days.");
            view.ShowMenu("Market of " + BoatshipsNames.Island(port), body.ToString(), options);
        }

        private void TradeMenu(ArchipelagoWorld.IslandSite port, ItemDef item, Action back, string message = null)
        {
            float edge = TradeEdge;
            MarketStall stall = StallAt(port, item);
            ItemStack stack = FindStack(state.cargo, item.Id);
            int held = stack != null ? stack.count : 0;
            int affordable = BoatshipsTradeMarket.MostAffordable(stall, economy.Gold, Free / Mathf.Max(1, item.Weight), edge);
            var options = new List<MapMenuOption>();
            foreach (int amount in new[] { 1, 5, 20 })
            {
                int n = amount;
                options.Add(new MapMenuOption("Buy " + n + " for " + BoatshipsTradeMarket.QuoteBuy(stall, n, edge) + " gold",
                    () => Buy(port, item, n, back), affordable >= n));
            }
            options.Add(new MapMenuOption("Buy as much as fits (" + affordable + " for " + BoatshipsTradeMarket.QuoteBuy(stall, affordable, edge) + " gold)",
                () => Buy(port, item, affordable, back), affordable > 0));
            foreach (int amount in new[] { 1, 5 })
            {
                int n = amount;
                options.Add(new MapMenuOption("Sell " + n + " for " + BoatshipsTradeMarket.QuoteSell(stall, n, edge) + " gold",
                    () => Sell(port, item, n, back), held >= n));
            }
            options.Add(new MapMenuOption("Sell all " + held + " for " + BoatshipsTradeMarket.QuoteSell(stall, held, edge) + " gold",
                () => Sell(port, item, held, back), held > 0));
            options.Add(new MapMenuOption("Back to the market", () => MarketMenu(port, back)));

            var body = new StringBuilder();
            if (message != null) body.Append(message).Append("\n\n");
            body.Append(item.Description).Append(item.Weight > 1 ? " Takes " + item.Weight + " hold space a unit." : "").Append("\n\n")
                .Append("Buy ").Append(BoatshipsTradeMarket.UnitBuyPrice(stall, 0, edge))
                .Append("   Sell ").Append(BoatshipsTradeMarket.UnitSellPrice(stall, 0, edge))
                .Append("   In your hold ").Append(held);
            if (held > 0 && stack.paid > 0) body.Append(" (paid about ").Append(Mathf.RoundToInt(stack.paid / (float)held)).Append(" each)");
            body.Append("\nMade cheaply in: ").Append(AreaNames(BoatshipsTradeMarket.Producers(item, BestMarketsShown)))
                .Append("\nBest prices in: ").Append(AreaNames(BoatshipsTradeMarket.BestMarkets(item, BestMarketsShown)))
                .Append("\nThe more you sell here, the less each unit fetches.")
                .Append("\nGold ").Append(economy.Gold).Append("   Free hold space ").Append(Free);
            view.ShowMenu(item.Name, body.ToString(), options);
        }

        private void Buy(ArchipelagoWorld.IslandSite port, ItemDef item, int count, Action back)
        {
            string message = TryBuyCargo(port, item.Id, count, out int paid)
                ? "Bought " + count + " " + item.Name + " for " + paid + " gold."
                : "You cannot afford or carry that.";
            TradeMenu(port, item, back, message);
        }

        private void Sell(ArchipelagoWorld.IslandSite port, ItemDef item, int count, Action back)
        {
            string message = TrySellCargo(port, item.Id, count, out int earned, out int profit)
                ? "Sold " + count + " " + item.Name + " for " + earned + " gold (" + (profit >= 0 ? "profit " : "loss ") + Mathf.Abs(profit) + ")."
                : "The sale fell through.";
            TradeMenu(port, item, back, message);
        }

        private static string MarketTag(TradeArea area, MarketStall stall)
        {
            float pressure = BoatshipsTradeMarket.PressureFactor(stall.Item, stall.Pressure);
            if (pressure < 0.9f) return "  <color=#FF7A6A>glutted by your sales</color>";
            if (pressure > 1.1f) return "  <color=#FFB36A>stocks run low</color>";
            float factor = BoatshipsTradeMarket.AreaFactor(area, stall.Item.Id);
            if (factor < 1f) return "  <color=#9EE29E>made here</color>";
            if (factor > 1f) return "  <color=#FFD36A>wanted here</color>";
            return "";
        }

        private static string Names(List<ItemDef> goods)
        {
            if (goods.Count == 0) return "nothing in particular";
            var names = new List<string>(goods.Count);
            foreach (ItemDef good in goods) names.Add(good.Name);
            return string.Join(", ", names);
        }

        private static string AreaNames(List<TradeArea> areas)
        {
            if (areas.Count == 0) return "nowhere in particular";
            var names = new List<string>(areas.Count);
            foreach (TradeArea area in areas) names.Add(BoatshipsTradeMarket.AreaName(area));
            return string.Join(", ", names);
        }
    }
}
