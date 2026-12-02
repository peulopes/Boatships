using System.Collections.Generic;
using UnityEngine;

namespace Boatships
{
    /// <summary>Every vessel class in the world: three traditional ships for each region (small, medium and large), as
    /// sailable voxel hulls with their handling, guns, fitting slots, crew, hold and price. Hull definitions are made once
    /// at runtime and found again by their id, so ship saves and encounter records restore the right hull. The rig and
    /// dressing come from <see cref="BoatshipsRegionalVessels"/>. The British sloop is the classic starter sloop.</summary>
    public static class BoatshipsRegionalHulls
    {
        private const string ClassPrefix = "class_";
        private const string LegacyPrefix = "regional_";
        public const string SloopHullId = "starter_sloop";
        private const float BlockSize = 0.25f;

        /// <summary>How likely an encounter is to be a ship of the waters she sails in, rather than a stranger's.</summary>
        public const float HomeWatersChance = 0.7f;

        private static readonly RegionalShipClass[] Classes =
        {
            // ── Japan ──
            Class("kobaya", "Kobaya", ContinentRegion.Japan, ShipSize.Small, VesselDesign.Kobaya,
                Hull(7, 3, 17, 32f, HullForm.Ship), Sails(1.2f, 1.3f, 1.4f), Carries(1, 1, 3, 8, 40), 450,
                "A small, quick samurai war boat behind a wall of plank shields."),
            Class("sekibune", "Sekibune", ContinentRegion.Japan, ShipSize.Medium, VesselDesign.Sekibune,
                Hull(9, 4, 25, 42f, HullForm.Ship), Sails(1.1f, 1f, 1f), Carries(2, 2, 8, 18, 90), 1300,
                "A long, oared warship walled in loopholed shields from bow to stern."),
            Class("atakebune", "Atakebune", ContinentRegion.Japan, ShipSize.Large, VesselDesign.Atakebune,
                Hull(15, 6, 33, 60f, HullForm.Junk), Sails(0.75f, 0.62f, 0.5f), Carries(5, 4, 20, 40, 190), 3600,
                "A floating castle: an armoured box hull crowned with a tower keep."),

            // ── China ──
            Class("war_junk", "War Junk", ContinentRegion.China, ShipSize.Small, VesselDesign.WarJunk,
                Hull(9, 4, 19, 45f, HullForm.Junk), Sails(1.05f, 1.15f, 1.2f), Carries(2, 1, 4, 10, 60), 700,
                "Two battened sails, a high stern and painted eyes to find her way."),
            Class("lou_chuan", "Lou Chuan", ContinentRegion.China, ShipSize.Medium, VesselDesign.LouChuan,
                Hull(13, 6, 27, 55f, HullForm.Junk), Sails(0.85f, 0.82f, 0.75f), Carries(3, 3, 12, 24, 120), 2000,
                "A tower ship: three storeys of galleried decks for archers and gunners."),
            Class("bao_chuan", "Bao Chuan", ContinentRegion.China, ShipSize.Large, VesselDesign.BaoChuan,
                Hull(15, 7, 37, 62f, HullForm.Junk), Sails(0.9f, 0.6f, 0.5f), Carries(4, 4, 20, 44, 280), 4000,
                "A treasure ship of the great fleets: five masts of red sail and the deepest hold afloat."),

            // ── Iberia ──
            Class("caravela", "Caravela", ContinentRegion.Iberia, ShipSize.Small, VesselDesign.Caravela,
                Hull(9, 4, 21, 40f, HullForm.Ship), Sails(1.15f, 1.15f, 1.15f), Carries(1, 2, 4, 10, 70), 800,
                "A lateen-rigged explorer that points high into the wind."),
            Class("nau", "Nau", ContinentRegion.Iberia, ShipSize.Medium, VesselDesign.Nau,
                Hull(13, 6, 27, 52f, HullForm.Ship), Sails(0.95f, 0.85f, 0.8f), Carries(3, 3, 10, 24, 160), 2100,
                "A deep-bellied carrack with towering castles fore and aft."),
            Class("galeao", "Galeão", ContinentRegion.Iberia, ShipSize.Large, VesselDesign.Galeao,
                Hull(13, 7, 35, 60f, HullForm.Ship), Sails(0.95f, 0.7f, 0.6f), Carries(5, 4, 18, 38, 200), 3800,
                "A four-masted galleon: a long beakhead, a high stern and a battery of guns."),

            // ── Britain ──
            new RegionalShipClass("sloop", SloopHullId, "Sloop", ContinentRegion.Britain, ShipSize.Small, VesselDesign.Classic,
                Hull(9, 4, 19, 40f, HullForm.Ship), Sails(1f, 1f, 1f), Carries(2, 2, 2, 10, 66), 600,
                "The handy single-masted sloop, worked by a captain and a hand or two.", false),
            Class("brig", "Brig", ContinentRegion.Britain, ShipSize.Medium, VesselDesign.Brig,
                Hull(11, 5, 27, 50f, HullForm.Ship), Sails(1.05f, 0.9f, 0.85f), Carries(3, 3, 8, 20, 110), 1700,
                "Two square-rigged masts and a long gun deck: the navy's workhorse."),
            Class("frigate", "Frigate", ContinentRegion.Britain, ShipSize.Large, VesselDesign.Frigate,
                Hull(13, 6, 35, 62f, HullForm.Ship), Sails(1.05f, 0.72f, 0.62f), Carries(5, 4, 18, 36, 170), 3900,
                "Three masts and a full battery: fast for her size, and a warship through and through."),

            // ── Polynesia ──
            Class("waa_kaukahi", "Wa'a Kaukahi", ContinentRegion.Polynesia, ShipSize.Small, VesselDesign.WaaKaukahi,
                Hull(5, 3, 19, 26f, HullForm.DoubleEnded), Sails(1.3f, 1.35f, 1.5f), Carries(1, 1, 2, 6, 30), 300,
                "A single-hulled outrigger canoe under a crab-claw sail: light, quick and nimble."),
            Class("pahi", "Pahi", ContinentRegion.Polynesia, ShipSize.Medium, VesselDesign.Pahi,
                Hull(7, 3, 27, 32f, HullForm.DoubleEnded), Sails(1.3f, 1.05f, 1.1f), Carries(2, 2, 6, 16, 80), 1000,
                "A double-hulled voyaging canoe with carved, upswept sternposts."),
            Class("drua", "Drua", ContinentRegion.Polynesia, ShipSize.Large, VesselDesign.Drua,
                Hull(9, 4, 37, 40f, HullForm.DoubleEnded), Sails(1.25f, 0.78f, 0.7f), Carries(3, 3, 14, 32, 150), 2600,
                "A great Fijian double canoe: a deckhouse on her platform and a vast crab-claw sail."),

            // ── America ──
            Class("cedar_canoe", "Giant Cedar Canoe", ContinentRegion.America, ShipSize.Small, VesselDesign.CedarCanoe,
                Hull(5, 3, 23, 28f, HullForm.DoubleEnded), Sails(1.25f, 1.25f, 1.45f), Carries(1, 1, 3, 10, 35), 350,
                "A war canoe hewn from one red cedar, her high prow painted in black and red."),
            Class("totora", "Totora", ContinentRegion.America, ShipSize.Medium, VesselDesign.Totora,
                Hull(9, 3, 25, 30f, HullForm.DoubleEnded), Sails(1f, 0.95f, 0.95f), Carries(2, 2, 6, 16, 90), 950,
                "A great reed ship of bound totora bundles, under a mat sail on a bipod mast."),
            Class("balsa_raft", "Andean War Raft", ContinentRegion.America, ShipSize.Large, VesselDesign.BalsaRaft,
                Hull(15, 2, 29, 34f, HullForm.Raft), Sails(0.82f, 0.7f, 0.6f), Carries(4, 4, 14, 32, 200), 2400,
                "A broad sailing raft of balsa logs with a cabin, centreboards and a great cotton sail."),

            // ── Africa ──
            Class("mtumbwi", "Mtumbwi", ContinentRegion.Africa, ShipSize.Small, VesselDesign.Mtumbwi,
                Hull(5, 3, 17, 28f, HullForm.DoubleEnded), Sails(1.15f, 1.35f, 1.5f), Carries(1, 1, 2, 6, 30), 280,
                "A dugout canoe with a small square sail: cheap, nimble and easily worked."),
            Class("dau", "Dau", ContinentRegion.Africa, ShipSize.Medium, VesselDesign.Dau,
                Hull(9, 4, 25, 42f, HullForm.Ship), Sails(1.15f, 1f, 0.95f), Carries(2, 2, 7, 16, 110), 1200,
                "A dhow with a raked mast and a great lateen sail that points high into the wind."),
            Class("mtepe", "Mtepe", ContinentRegion.Africa, ShipSize.Large, VesselDesign.Mtepe,
                Hull(11, 5, 33, 48f, HullForm.DoubleEnded), Sails(1f, 0.75f, 0.65f), Carries(4, 3, 14, 30, 210), 2700,
                "A big sewn ship of the coast, under a tall square sail of woven matting."),

            // ── Scandinavia (the knarr also sails from the North Pole) ──
            Class("faering", "Faering", ContinentRegion.Scandinavia, ShipSize.Small, VesselDesign.Faering,
                Hull(5, 2, 15, 28f, HullForm.DoubleEnded), Sails(1.1f, 1.4f, 1.6f), Carries(1, 1, 2, 6, 25), 250,
                "A four-oared clinker boat: tiny, quick to turn and quicker to row."),
            Class("knarr", "Knarr", ContinentRegion.Scandinavia, ShipSize.Medium, VesselDesign.Knarr,
                Hull(11, 4, 25, 46f, HullForm.DoubleEnded), Sails(1f, 0.95f, 0.9f), Carries(2, 3, 6, 16, 120), 1300,
                "A broad, deep ocean trader with an open hold amidships."),
            Class("drakkar", "Drakkar", ContinentRegion.Scandinavia, ShipSize.Large, VesselDesign.Drakkar,
                Hull(9, 4, 37, 44f, HullForm.DoubleEnded), Sails(1.3f, 0.85f, 0.75f), Carries(4, 3, 16, 40, 170), 3000,
                "A dragon-prowed longship with a wall of shields and oars down her length."),

            // ── North Pole ──
            Class("uniaq", "Uniaq", ContinentRegion.NorthPole, ShipSize.Small, VesselDesign.Uniaq,
                Hull(7, 2, 19, 26f, HullForm.DoubleEnded), Sails(1.05f, 1.3f, 1.4f), Carries(1, 1, 3, 10, 45), 350,
                "An open skin boat of walrus hide over a driftwood frame, light enough to carry over the ice."),
            Class("langship", "Langship", ContinentRegion.NorthPole, ShipSize.Large, VesselDesign.Langship,
                Hull(9, 4, 33, 46f, HullForm.DoubleEnded), Sails(1.2f, 0.82f, 0.72f), Carries(3, 3, 14, 30, 150), 2300,
                "A plain-prowed northern longship, her bow sheathed against the ice."),

            // ── The single regional classes of older saves: they still sail, but no yard builds them ──
            Legacy(ContinentRegion.Polynesia, "Voyaging Canoe", VesselDesign.Pahi, Hull(7, 3, 21, 30f, HullForm.Ship),
                Sails(1.25f, 1.2f, 1.3f), Carries(1, 2, 3, 10, 50), 450),
            Legacy(ContinentRegion.Africa, "Dhow", VesselDesign.Dau, Hull(9, 4, 21, 40f, HullForm.Ship),
                Sails(1.1f, 1.1f, 1.1f), Carries(1, 2, 4, 12, 70), 700),
            Legacy(ContinentRegion.Iberia, "Caravel", VesselDesign.Caravela, Hull(11, 5, 23, 45f, HullForm.Ship),
                Sails(1f, 1f, 1f), Carries(2, 2, 6, 14, 90), 1100),
            Legacy(ContinentRegion.China, "Junk", VesselDesign.WarJunk, Hull(13, 5, 23, 55f, HullForm.Ship),
                Sails(0.95f, 0.9f, 0.9f), Carries(2, 2, 7, 16, 100), 1250),
            Legacy(ContinentRegion.Japan, "Bune", VesselDesign.Sekibune, Hull(11, 4, 21, 45f, HullForm.Ship),
                Sails(1f, 0.95f, 1f), Carries(2, 2, 5, 12, 80), 900),
            Legacy(ContinentRegion.Britain, "Frigate", VesselDesign.Frigate, Hull(13, 6, 27, 60f, HullForm.Ship),
                Sails(0.95f, 0.85f, 0.8f), Carries(3, 2, 10, 24, 120), 2200),
            Legacy(ContinentRegion.America, "Schooner", VesselDesign.Schooner, Hull(9, 4, 25, 40f, HullForm.Ship),
                Sails(1.2f, 1.1f, 1.1f), Carries(2, 2, 6, 14, 80), 1300),
            Legacy(ContinentRegion.Scandinavia, "Longship", VesselDesign.Drakkar, Hull(9, 3, 27, 35f, HullForm.Ship),
                Sails(1.15f, 1.2f, 1.2f), Carries(1, 2, 6, 16, 60), 800),
            Legacy(ContinentRegion.NorthPole, "Whaler", VesselDesign.Whaler, Hull(11, 5, 23, 65f, HullForm.Ship),
                Sails(0.9f, 0.85f, 0.85f), Carries(2, 2, 6, 14, 90), 1000),
        };

        /// <summary>Each region's fleet, small to large, by class id. The knarr sails from both Scandinavia and the North Pole.</summary>
        private static readonly Dictionary<ContinentRegion, string[]> Fleets = new Dictionary<ContinentRegion, string[]>
        {
            { ContinentRegion.Japan, new[] { "kobaya", "sekibune", "atakebune" } },
            { ContinentRegion.China, new[] { "war_junk", "lou_chuan", "bao_chuan" } },
            { ContinentRegion.Iberia, new[] { "caravela", "nau", "galeao" } },
            { ContinentRegion.Britain, new[] { "sloop", "brig", "frigate" } },
            { ContinentRegion.Polynesia, new[] { "waa_kaukahi", "pahi", "drua" } },
            { ContinentRegion.America, new[] { "cedar_canoe", "totora", "balsa_raft" } },
            { ContinentRegion.Africa, new[] { "mtumbwi", "dau", "mtepe" } },
            { ContinentRegion.Scandinavia, new[] { "faering", "knarr", "drakkar" } },
            { ContinentRegion.NorthPole, new[] { "uniaq", "knarr", "langship" } },
        };

        private static readonly ContinentRegion[] Regions =
        {
            ContinentRegion.Polynesia, ContinentRegion.Africa, ContinentRegion.Iberia, ContinentRegion.China, ContinentRegion.Japan,
            ContinentRegion.Britain, ContinentRegion.America, ContinentRegion.Scandinavia, ContinentRegion.NorthPole
        };

        private static readonly Dictionary<string, HullDefinition> Definitions = new Dictionary<string, HullDefinition>();
        /// <summary>Lookups built once from the fixed table above, so they stay valid across domain reloads.</summary>
        private static Dictionary<string, RegionalShipClass> byId, byHullId;
        private static Dictionary<ContinentRegion, RegionalShipClass> legacyByRegion;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Definitions.Clear();

        // ───────────────────────────── Lookups ─────────────────────────────

        /// <summary>Every class a shipwright builds and an encounter may sail (legacy classes left out).</summary>
        public static IEnumerable<RegionalShipClass> All
        {
            get { foreach (RegionalShipClass vessel in Classes) if (!vessel.Legacy) yield return vessel; }
        }

        /// <summary>The regions that have a fleet, south to north.</summary>
        public static IReadOnlyList<ContinentRegion> FleetRegions => Regions;

        /// <summary>The class with this id (legacy ones included), or null.</summary>
        public static RegionalShipClass Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            BuildIndex();
            return byId.TryGetValue(id, out RegionalShipClass vessel) ? vessel : null;
        }

        /// <summary>The class a hull was built as (the starter sloop asset is the British sloop), or null for any other hull.</summary>
        public static RegionalShipClass ClassOf(HullDefinition definition)
        {
            if (definition == null || string.IsNullOrEmpty(definition.HullId)) return null;
            BuildIndex();
            return byHullId.TryGetValue(definition.HullId, out RegionalShipClass vessel) ? vessel : null;
        }

        /// <summary>A region's three classes, small to large (empty for no region).</summary>
        public static void Fleet(ContinentRegion region, List<RegionalShipClass> result)
        {
            result.Clear();
            if (!Fleets.TryGetValue(region, out string[] ids)) return;
            foreach (string id in ids) result.Add(Find(id));
        }

        /// <summary>A region's class of one size, or null for no region.</summary>
        public static RegionalShipClass FleetClass(ContinentRegion region, ShipSize size) =>
            Fleets.TryGetValue(region, out string[] ids) ? Find(ids[(int)size]) : null;

        /// <summary>True when a class sails in a region's fleet (the knarr sails in two).</summary>
        public static bool InFleet(ContinentRegion region, RegionalShipClass vessel)
        {
            if (vessel == null || !Fleets.TryGetValue(region, out string[] ids)) return false;
            foreach (string id in ids) if (id == vessel.Id) return true;
            return false;
        }

        /// <summary>The single regional class an older save gave a region's ships, or null.</summary>
        public static RegionalShipClass LegacyClass(ContinentRegion region)
        {
            BuildIndex();
            return legacyByRegion.TryGetValue(region, out RegionalShipClass vessel) ? vessel : null;
        }

        /// <summary>The class an encounter sails: the one chosen for her, or for records from before tiered fleets the single
        /// class of her region (their saved damage only fits that hull). Null for a classic template sloop.</summary>
        public static RegionalShipClass ForEncounter(EncounterRecord record)
        {
            if (record == null) return null;
            return !string.IsNullOrEmpty(record.vesselClass) ? Find(record.vesselClass) : LegacyClass(record.region);
        }

        /// <summary>The hull of a class (made on first use; the sloop's matches the starter sloop asset).</summary>
        public static HullDefinition Definition(RegionalShipClass vessel)
        {
            if (vessel == null) return null;
            if (Definitions.TryGetValue(vessel.HullId, out HullDefinition existing) && existing != null) return existing;
            List<HullHardpoint> layout = vessel.HullId == SloopHullId ? HullDefinition.StarterSloopLayout()
                : vessel.Legacy ? LegacyLayout(vessel) : Layout(vessel);
            HullDefinition created = HullDefinition.CreateRuntime(vessel.HullId, vessel.VesselName, vessel.Hull, BlockSize, layout);
            Definitions[vessel.HullId] = created;
            return created;
        }

        /// <summary>The hull with this id (from a save), or null if the id is not a vessel class.</summary>
        public static HullDefinition FromHullId(string hullId)
        {
            if (string.IsNullOrEmpty(hullId)) return null;
            BuildIndex();
            return byHullId.TryGetValue(hullId, out RegionalShipClass vessel) ? Definition(vessel) : null;
        }

        private static void BuildIndex()
        {
            if (byId != null) return;
            var ids = new Dictionary<string, RegionalShipClass>();
            byHullId = new Dictionary<string, RegionalShipClass>();
            legacyByRegion = new Dictionary<ContinentRegion, RegionalShipClass>();
            foreach (RegionalShipClass vessel in Classes)
            {
                ids[vessel.Id] = vessel;
                byHullId[vessel.HullId] = vessel;
                if (vessel.Legacy) legacyByRegion[vessel.Region] = vessel;
            }
            byId = ids;
        }

        // ───────────────────────────── Encounters ─────────────────────────────

        /// <summary>The class an encounter in these waters sails. Most are ships of the waters' own region; the rest come from
        /// any other. Her kind decides her size: raiders are mostly small, brigs middling or large, men-o'-war large.</summary>
        public static RegionalShipClass ChooseForEncounter(ContinentRegion waters, EncounterKind kind, System.Random random)
        {
            if (waters == ContinentRegion.None || random == null) return null;
            ContinentRegion region = waters;
            if (random.NextDouble() >= HomeWatersChance)
            {
                int pick = random.Next(Regions.Length - 1);
                region = Regions[pick];
                if (region == waters) region = Regions[Regions.Length - 1];
            }
            return FleetClass(region, SizeFor(kind, random.NextDouble()));
        }

        /// <summary>The size of ship an encounter of this kind sails, from a roll in 0..1.</summary>
        public static ShipSize SizeFor(EncounterKind kind, double roll)
        {
            switch (kind)
            {
                case EncounterKind.Raider: return roll < 0.75 ? ShipSize.Small : ShipSize.Medium;
                case EncounterKind.Patrol: return roll < 0.35 ? ShipSize.Small : roll < 0.9 ? ShipSize.Medium : ShipSize.Large;
                case EncounterKind.Brig: return roll < 0.65 ? ShipSize.Medium : ShipSize.Large;
                default: return ShipSize.Large;
            }
        }

        // ───────────────────────────── Rules ─────────────────────────────

        /// <summary>How well a ship is worked with this many hands aboard (the captain counts): 1 with all the hands she
        /// needs, falling to half with nobody. Undermanned ships sail, turn, gather way and reload slower.</summary>
        public static float ManningFactor(int hands, int needed)
        {
            if (needed <= 0 || hands >= needed) return 1f;
            return 0.5f + 0.5f * Mathf.Clamp01((float)Mathf.Max(0, hands) / needed);
        }

        /// <summary>What a shipwright allows for a ship taken in part-exchange: half her price, less for a battered hull.</summary>
        public static int TradeInValue(RegionalShipClass vessel, float hullFraction)
        {
            if (vessel == null) return 0;
            float condition = 0.4f + 0.6f * Mathf.Clamp01(hullFraction);
            return Mathf.RoundToInt(vessel.Price * 0.5f * condition / 5f) * 5;
        }

        /// <summary>What a prize agent pays for a captured ship of a class before tier and condition.</summary>
        public static int PrizeBaseValue(RegionalShipClass vessel) => vessel == null ? 0 : Mathf.RoundToInt(vessel.Price * 0.35f);

        /// <summary>How high a hull rides: the sloop's float height, scaled to her depth.</summary>
        public static float FloatOffset(HullDefinition hull) => hull == null ? 0f : 0.55f * (HullShape.Depth(hull) - 1f);

        // ───────────────────────────── Layout ─────────────────────────────

        /// <summary>Where the upgrade slots stand along the deck (fraction of the half length), for one to four slots.</summary>
        private static readonly string[] FittingIds = { "upgrade_foredeck", "upgrade_forewaist", "upgrade_waist", "upgrade_afterdeck" };
        private static readonly float[] FittingStations = { 0.62f, 0.4f, -0.08f, -0.42f };
        private static readonly int[][] FittingsUsed = { new[] { 3 }, new[] { 0, 3 }, new[] { 0, 2, 3 }, new[] { 0, 1, 2, 3 } };

        /// <summary>Gun stations down each side, bow to stern, for one to five guns a side.</summary>
        private static readonly string[][] GunPlaces =
        {
            new[] { "mid" }, new[] { "fore", "aft" }, new[] { "fore", "mid", "aft" },
            new[] { "bow", "fore", "aft", "quarter" }, new[] { "bow", "fore", "mid", "aft", "quarter" }
        };
        private static readonly float[][] GunStations =
        {
            new[] { 0.05f }, new[] { 0.45f, -0.25f }, new[] { 0.48f, 0.1f, -0.28f },
            new[] { 0.55f, 0.22f, -0.12f, -0.45f }, new[] { 0.56f, 0.3f, 0.04f, -0.22f, -0.48f }
        };

        /// <summary>The fittings of a class: mast amidships, helm and rudder aft, her guns down both sides and her upgrade
        /// slots along the centreline. Slot ids match the sloop's where they can, so a refit keeps equipment in place.</summary>
        public static List<HullHardpoint> Layout(RegionalShipClass vessel)
        {
            float halfLength = vessel.Hull.Length * BlockSize * 0.5f;
            float deck = vessel.Hull.Height * BlockSize * 0.5f;
            List<HullHardpoint> layout = Rigging(halfLength, deck);
            foreach (int slot in FittingsUsed[Mathf.Clamp(vessel.FittingSlots, 1, FittingIds.Length) - 1])
                layout.Add(new HullHardpoint(FittingIds[slot], HullHardpointType.Upgrade, new Vector3(0f, deck, halfLength * FittingStations[slot])));
            int guns = Mathf.Clamp(vessel.GunsPerSide, 1, GunPlaces.Length) - 1;
            AddGuns(layout, vessel, GunPlaces[guns], GunStations[guns]);
            return layout;
        }

        /// <summary>The fittings legacy classes had, unchanged so their saved equipment finds its slots.</summary>
        private static List<HullHardpoint> LegacyLayout(RegionalShipClass vessel)
        {
            float halfLength = vessel.Hull.Length * BlockSize * 0.5f;
            float deck = vessel.Hull.Height * BlockSize * 0.5f;
            List<HullHardpoint> layout = Rigging(halfLength, deck);
            layout.Add(new HullHardpoint("upgrade_foredeck", HullHardpointType.Upgrade, new Vector3(0f, deck, halfLength * 0.67f)));
            layout.Add(new HullHardpoint("upgrade_afterdeck", HullHardpointType.Upgrade, new Vector3(0f, deck, -halfLength * 0.4f)));
            string[] places = { "fore", "aft", "mid" };
            float[] stations = { 0.48f, -0.23f, 0.12f };
            int guns = Mathf.Clamp(vessel.GunsPerSide, 1, places.Length);
            var usedPlaces = new string[guns];
            var usedStations = new float[guns];
            for (int i = 0; i < guns; i++) { usedPlaces[i] = places[i]; usedStations[i] = stations[i]; }
            AddGuns(layout, vessel, usedPlaces, usedStations);
            return layout;
        }

        private static List<HullHardpoint> Rigging(float halfLength, float deck) => new List<HullHardpoint>
        {
            new HullHardpoint("main_mast", HullHardpointType.Mast, new Vector3(0f, deck - 0.1f, halfLength * 0.19f)),
            new HullHardpoint("stern_rudder", HullHardpointType.Rudder, new Vector3(0f, -0.1f, -(halfLength - 0.075f))),
            new HullHardpoint("helm", HullHardpointType.Helm, new Vector3(0f, deck, -halfLength * 0.72f))
        };

        private static void AddGuns(List<HullHardpoint> layout, RegionalShipClass vessel, string[] places, float[] stations)
        {
            float halfLength = vessel.Hull.Length * BlockSize * 0.5f;
            float gunX = vessel.Hull.Width * BlockSize * 0.5f * 0.55f;
            float deck = vessel.Hull.Height * BlockSize * 0.5f;
            for (int i = 0; i < places.Length; i++)
            {
                float z = halfLength * stations[i];
                layout.Add(new HullHardpoint("cannon_port_" + places[i], HullHardpointType.Cannon, new Vector3(-gunX, deck, z), -90f));
                layout.Add(new HullHardpoint("cannon_starboard_" + places[i], HullHardpointType.Cannon, new Vector3(gunX, deck, z), 90f));
            }
        }

        // ───────────────────────────── Fitting a ship to her class ─────────────────────────────

        /// <summary>How much longer, wider and deeper (x beam, y depth, z length) one hull is than another.</summary>
        public static Vector3 Stretch(HullDefinition from, HullDefinition to) =>
            from == null || to == null ? Vector3.one : new Vector3(
                to.Width * to.BlockSize / (from.Width * from.BlockSize),
                to.Height * to.BlockSize / (from.Height * from.BlockSize),
                to.Length * to.BlockSize / (from.Length * from.BlockSize));

        /// <summary>Resizes a ship's coarse collision box from one hull to another.</summary>
        public static void FitCollider(BoxCollider box, HullDefinition from, HullDefinition to)
        {
            if (box == null) return;
            Vector3 stretch = Stretch(from, to);
            box.center = Vector3.Scale(box.center, stretch);
            box.size = Vector3.Scale(box.size, stretch);
        }

        /// <summary>Sets a ship's sailing to her hull's class: speed, turning, how quickly she gathers way, and how high
        /// she rides (any hull outside the classes sails like the sloop).</summary>
        public static void ApplySailing(ShipArcadeController movement, HullDefinition hull)
        {
            if (movement == null) return;
            RegionalShipClass vessel = ClassOf(hull);
            movement.ClassSpeedMultiplier = vessel != null ? vessel.Speed : 1f;
            movement.ClassTurnMultiplier = vessel != null ? vessel.Turning : 1f;
            movement.ClassAccelerationMultiplier = vessel != null ? vessel.Acceleration : 1f;
            movement.ClassFloatOffset = FloatOffset(hull);
        }

        /// <summary>The region whose waters a world position lies in: the continent region at that latitude.</summary>
        public static ContinentRegion RegionOfWaters(Vector3 position, float cellSize)
        {
            int row = Mathf.Clamp(Mathf.RoundToInt(position.z / Mathf.Max(1f, cellSize)), -ContinentLayout.RegionCount / 2, ContinentLayout.RegionCount / 2);
            return ContinentLayout.RegionAt(new Vector2Int(ContinentLayout.Column, row));
        }

        // ───────────────────────────── Table helpers ─────────────────────────────

        private static RegionalShipClass Class(string id, string name, ContinentRegion region, ShipSize size, VesselDesign design,
            HullProportions hull, ShipHandling handling, ShipComplement complement, int price, string description) =>
            new RegionalShipClass(id, ClassPrefix + id, name, region, size, design, hull, handling, complement, price, description, false);

        private static RegionalShipClass Legacy(ContinentRegion region, string name, VesselDesign design, HullProportions hull,
            ShipHandling handling, ShipComplement complement, int price)
        {
            string id = LegacyPrefix + region.ToString().ToLowerInvariant();
            return new RegionalShipClass(id, id, name, region, ShipSize.Medium, design, hull, handling, complement, price,
                "An older " + name.ToLowerInvariant() + " of " + ContinentLayout.Name(region) + ".", true);
        }

        private static HullProportions Hull(int width, int height, int length, float blockHealth, HullForm form) =>
            new HullProportions(width, height, length, blockHealth, form);

        private static ShipHandling Sails(float speed, float turning, float acceleration) => new ShipHandling(speed, turning, acceleration);

        private static ShipComplement Carries(int gunsPerSide, int fittingSlots, int crewNeeded, int crewRoom, int hold) =>
            new ShipComplement(gunsPerSide, fittingSlots, crewNeeded, crewRoom, hold);
    }
}
