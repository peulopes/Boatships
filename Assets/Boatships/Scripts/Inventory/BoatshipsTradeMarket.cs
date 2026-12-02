using System.Collections.Generic;
using UnityEngine;

namespace Boatships
{
    /// <summary>A trading area: a region of the continent, or one kind of open-sea island. Every port in an area
    /// shares its supply and demand.</summary>
    public enum TradeArea
    {
        TropicalIsles, VolcanicIsles, FrozenIsles,
        Polynesia, Africa, Iberia, China, Japan, Britain, America, Scandinavia, NorthPole
    }

    /// <summary>One good at one port's market on one day: its going rate and how much the player has recently
    /// bought there (positive pressure) or sold there (negative).</summary>
    public readonly struct MarketStall
    {
        public readonly ItemDef Item;
        /// <summary>Gold per unit when the player has not traded here lately.</summary>
        public readonly float RestingValue;
        public readonly float Pressure;

        public MarketStall(ItemDef item, float restingValue, float pressure)
        {
            Item = item; RestingValue = restingValue; Pressure = pressure;
        }
    }

    /// <summary>Trade-goods pricing. Each area makes some goods cheaply and pays well for others, so cargo bought
    /// where it is made sells for more where it is wanted, and longer voyages pay better. Ports in one area differ a
    /// little and prices drift from day to day. Buying drains a market and selling floods it, so one route cannot be
    /// worked forever. Pure functions, so the batch checks can prove that a round trip at one port never pays.</summary>
    public static class BoatshipsTradeMarket
    {
        /// <summary>The best price edge a master trader gets (Trade skill 10).</summary>
        public const float MaxTradeEdge = 0.1f;

        // Buy at value × (1.1 − edge), sell at value × (0.85 + edge). Even at the full edge the seller keeps a 5% margin.
        // That margin must stay above the price step of one unit of pressure (PressureSwing / MinimumDepth, ≤ 2.5% at the
        // lowest pressure factor), or buying and selling straight back at one port would pay.
        private const float BuyMarkup = 1.1f;
        private const float SellShare = 0.85f;
        // Trading one market depth's worth of a good moves its price by this fraction.
        private const float PressureSwing = 0.25f;
        private const int MinimumDepth = 20;
        private const float DepthGold = 1200f;
        private const float MinPressureFactor = 0.5f;
        private const float MaxPressureFactor = 1.6f;
        private const float PressureHalfLifeHours = 72f;
        private const float LocalSpread = 0.16f;
        private const float DailySwing = 0.08f;

        private const float Export = 0.6f, MildExport = 0.8f, MildImport = 1.25f, Import = 1.5f;

        public static readonly TradeArea[] Areas = (TradeArea[])System.Enum.GetValues(typeof(TradeArea));

        private static readonly Dictionary<string, float>[] Profiles = BuildProfiles();

        private static Dictionary<string, float>[] BuildProfiles()
        {
            var profiles = new Dictionary<string, float>[Areas.Length];
            for (int i = 0; i < profiles.Length; i++) profiles[i] = new Dictionary<string, float>();
            void Set(TradeArea area, float factor, params string[] goods) { foreach (string good in goods) profiles[(int)area][good] = factor; }

            Set(TradeArea.TropicalIsles, MildExport, "sugar", "rum");
            Set(TradeArea.TropicalIsles, MildImport, "cloth", "grain");
            Set(TradeArea.VolcanicIsles, MildExport, "tobacco", "spices");
            Set(TradeArea.VolcanicIsles, MildImport, "fish", "cloth");
            Set(TradeArea.FrozenIsles, MildExport, "fish", "furs");
            Set(TradeArea.FrozenIsles, MildImport, "rum", "grain");

            Set(TradeArea.Polynesia, Export, "sugar");
            Set(TradeArea.Polynesia, MildExport, "fish", "spices");
            Set(TradeArea.Polynesia, Import, "cloth", "wine");
            Set(TradeArea.Polynesia, MildImport, "grain");

            Set(TradeArea.Africa, Export, "spices");
            Set(TradeArea.Africa, MildExport, "sugar");
            Set(TradeArea.Africa, Import, "cloth", "grain", "fish");
            Set(TradeArea.Africa, MildImport, "wine");

            Set(TradeArea.Iberia, Export, "wine");
            Set(TradeArea.Iberia, MildExport, "grain", "cloth");
            Set(TradeArea.Iberia, Import, "silk", "spices");
            Set(TradeArea.Iberia, MildImport, "sugar", "tobacco", "furs");

            Set(TradeArea.China, Export, "silk", "tea");
            Set(TradeArea.China, Import, "furs", "tobacco");
            Set(TradeArea.China, MildImport, "spices", "whale_oil");

            Set(TradeArea.Japan, Export, "fish");
            Set(TradeArea.Japan, MildExport, "silk", "tea");
            Set(TradeArea.Japan, Import, "grain", "sugar");
            Set(TradeArea.Japan, MildImport, "wine");

            Set(TradeArea.Britain, Export, "cloth");
            Set(TradeArea.Britain, MildExport, "grain");
            Set(TradeArea.Britain, Import, "tea", "sugar", "whale_oil");
            Set(TradeArea.Britain, MildImport, "silk", "spices", "tobacco");

            Set(TradeArea.America, Export, "tobacco", "rum", "grain");
            Set(TradeArea.America, Import, "cloth");
            Set(TradeArea.America, MildImport, "wine", "tea");

            Set(TradeArea.Scandinavia, Export, "furs", "fish");
            Set(TradeArea.Scandinavia, Import, "grain", "wine");
            Set(TradeArea.Scandinavia, MildImport, "rum", "spices");

            Set(TradeArea.NorthPole, Export, "whale_oil");
            Set(TradeArea.NorthPole, MildExport, "furs", "fish");
            Set(TradeArea.NorthPole, Import, "rum", "grain");
            Set(TradeArea.NorthPole, MildImport, "tobacco", "cloth");
            return profiles;
        }

        // ───────────────────────────── Areas ─────────────────────────────

        public static TradeArea AreaOf(ArchipelagoWorld.IslandSite port)
        {
            // A nation's ports (its capital, and on the globe its towns and islands) trade as the nation does.
            if (port.Nation != ContinentRegion.None) return AreaOf(port.Nation);
            switch (port.Biome)
            {
                case IslandBiome.Volcanic: return TradeArea.VolcanicIsles;
                case IslandBiome.Frozen: return TradeArea.FrozenIsles;
                // Free cities on temperate coasts trade like the nation whose waters they lie in.
                case IslandBiome.Temperate: return port.Waters != ContinentRegion.None ? AreaOf(port.Waters) : TradeArea.TropicalIsles;
                default: return TradeArea.TropicalIsles;
            }
        }

        private static TradeArea AreaOf(ContinentRegion region) =>
            (TradeArea)((int)TradeArea.Polynesia + (int)region - (int)ContinentRegion.Polynesia);

        public static string AreaName(TradeArea area)
        {
            switch (area)
            {
                case TradeArea.TropicalIsles: return "the Tropical Isles";
                case TradeArea.VolcanicIsles: return "the Volcanic Isles";
                case TradeArea.FrozenIsles: return "the Frozen Isles";
                default: return ContinentLayout.Name((ContinentRegion)((int)area - (int)TradeArea.Polynesia + (int)ContinentRegion.Polynesia));
            }
        }

        /// <summary>How an area values a good: below 1 it makes plenty, above 1 it pays well for it.</summary>
        public static float AreaFactor(TradeArea area, string itemId) =>
            itemId != null && Profiles[(int)area].TryGetValue(itemId, out float factor) ? factor : 1f;

        /// <summary>Goods an area sells cheaply, cheapest first.</summary>
        public static List<ItemDef> Exports(TradeArea area) => Ranked(area, false);

        /// <summary>Goods an area pays well for, dearest first.</summary>
        public static List<ItemDef> Imports(TradeArea area) => Ranked(area, true);

        /// <summary>The areas that pay most for a good, best first.</summary>
        public static List<TradeArea> BestMarkets(ItemDef item, int count)
        {
            var markets = new List<TradeArea>();
            foreach (TradeArea area in Areas) if (AreaFactor(area, item.Id) > 1f) markets.Add(area);
            markets.Sort((a, b) => AreaFactor(b, item.Id).CompareTo(AreaFactor(a, item.Id)));
            if (markets.Count > count) markets.RemoveRange(count, markets.Count - count);
            return markets;
        }

        /// <summary>The areas where a good is made cheaply, cheapest first.</summary>
        public static List<TradeArea> Producers(ItemDef item, int count)
        {
            var producers = new List<TradeArea>();
            foreach (TradeArea area in Areas) if (AreaFactor(area, item.Id) < 1f) producers.Add(area);
            producers.Sort((a, b) => AreaFactor(a, item.Id).CompareTo(AreaFactor(b, item.Id)));
            if (producers.Count > count) producers.RemoveRange(count, producers.Count - count);
            return producers;
        }

        private static List<ItemDef> Ranked(TradeArea area, bool imports)
        {
            var goods = new List<ItemDef>();
            foreach (ItemDef item in BoatshipsItems.OfKind(ItemKind.TradeGood))
            {
                float factor = AreaFactor(area, item.Id);
                if (imports ? factor > 1f : factor < 1f) goods.Add(item);
            }
            goods.Sort((a, b) => imports ? AreaFactor(area, b.Id).CompareTo(AreaFactor(area, a.Id))
                : AreaFactor(area, a.Id).CompareTo(AreaFactor(area, b.Id)));
            return goods;
        }

        // ───────────────────────────── Prices ─────────────────────────────

        /// <summary>A good's going rate at a port on a day, before any trading by the player.</summary>
        public static float RestingValue(ItemDef item, ArchipelagoWorld.IslandSite port, int day)
        {
            uint hash = Hash(port.Cell.x, port.Cell.y, item.Id);
            float local = 1f - LocalSpread * 0.5f + (hash % 1000u) / 1000f * LocalSpread;
            float drift = 1f + Mathf.Sin(day * 0.7f + (hash >> 10) % 628u / 100f) * DailySwing;
            return item.Price * AreaFactor(AreaOf(port), item.Id) * local * drift;
        }

        /// <summary>How many units of a good a market absorbs before its price moves by a quarter. Cheap bulk goods
        /// trade in larger lots than precious ones.</summary>
        public static int Depth(ItemDef item) => Mathf.Max(MinimumDepth, Mathf.RoundToInt(DepthGold / Mathf.Max(1, item.Price)));

        public static float PressureFactor(ItemDef item, float pressure) =>
            Mathf.Clamp(1f + pressure / Depth(item) * PressureSwing, MinPressureFactor, MaxPressureFactor);

        /// <summary>Largest pressure worth remembering; beyond it the price is already at its limit.</summary>
        public static float PressureLimit(ItemDef item) => Depth(item) * (MaxPressureFactor - 1f) / PressureSwing;

        /// <summary>What is left of a market's pressure after some hours: half of it fades every three days.</summary>
        public static float Decay(float pressure, float hoursElapsed) =>
            hoursElapsed <= 0f ? pressure : pressure * Mathf.Pow(0.5f, hoursElapsed / PressureHalfLifeHours);

        /// <summary>Price of the next unit bought at the stall after <paramref name="unitsAlready"/> more have been bought.</summary>
        public static int UnitBuyPrice(MarketStall stall, int unitsAlready, float edge)
        {
            float value = stall.RestingValue * PressureFactor(stall.Item, stall.Pressure + unitsAlready);
            return Mathf.Max(1, Mathf.CeilToInt(value * (BuyMarkup - Mathf.Clamp(edge, 0f, MaxTradeEdge))));
        }

        /// <summary>Price paid for the next unit sold at the stall after <paramref name="unitsAlready"/> more have been sold.</summary>
        public static int UnitSellPrice(MarketStall stall, int unitsAlready, float edge)
        {
            float value = stall.RestingValue * PressureFactor(stall.Item, stall.Pressure - unitsAlready);
            return Mathf.Max(0, Mathf.FloorToInt(value * (SellShare + Mathf.Clamp(edge, 0f, MaxTradeEdge))));
        }

        /// <summary>Total cost of buying <paramref name="count"/> units, each one dearer than the last.</summary>
        public static int QuoteBuy(MarketStall stall, int count, float edge)
        {
            int total = 0;
            for (int i = 0; i < count; i++) total += UnitBuyPrice(stall, i, edge);
            return total;
        }

        /// <summary>Total paid for selling <paramref name="count"/> units, each one fetching less than the last.</summary>
        public static int QuoteSell(MarketStall stall, int count, float edge)
        {
            int total = 0;
            for (int i = 0; i < count; i++) total += UnitSellPrice(stall, i, edge);
            return total;
        }

        /// <summary>Most units that <paramref name="gold"/> buys, up to <paramref name="limit"/>.</summary>
        public static int MostAffordable(MarketStall stall, int gold, int limit, float edge)
        {
            int units = 0, spent = 0;
            while (units < limit)
            {
                int next = UnitBuyPrice(stall, units, edge);
                if (spent + next > gold) break;
                spent += next;
                units++;
            }
            return units;
        }

        private static uint Hash(int x, int y, string id)
        {
            unchecked
            {
                uint h = 2166136261u;
                foreach (char c in id) h = (h ^ c) * 16777619u;
                h = (h ^ (uint)x) * 0x85EBCA6Bu;
                h = (h ^ (uint)y) * 0xC2B2AE35u;
                h ^= h >> 13;
                return h;
            }
        }
    }
}
