using System.Collections.Generic;
using UnityEngine;

namespace Boatships
{
    /// <summary>What one region's ships are like to sail and fight.</summary>
    public readonly struct RegionalShipClass
    {
        public readonly ContinentRegion Region;
        public readonly string VesselName;
        public readonly int Width, Height, Length;
        public readonly float BlockHealth;
        public readonly float Speed, Turning;
        public readonly int GunsPerSide;
        public readonly int Price;
        public readonly string Description;

        public RegionalShipClass(ContinentRegion region, string vesselName, int width, int height, int length, float blockHealth,
            float speed, float turning, int gunsPerSide, int price, string description)
        {
            Region = region; VesselName = vesselName; Width = width; Height = height; Length = length;
            BlockHealth = blockHealth; Speed = speed; Turning = turning; GunsPerSide = gunsPerSide; Price = price;
            Description = description;
        }
    }

    /// <summary>The vessel class of each continent region, as a sailable hull: its voxel proportions, strength, speed,
    /// gun ports and price. Hull definitions are made once at runtime and found again by their id, so ship saves and
    /// encounter records restore the right hull. The rig and dressing come from <see cref="BoatshipsRegionalVessels"/>.</summary>
    public static class BoatshipsRegionalHulls
    {
        private const string IdPrefix = "regional_";
        private const float BlockSize = 0.25f;

        private static readonly RegionalShipClass[] Classes =
        {
            new RegionalShipClass(ContinentRegion.Polynesia, "Voyaging Canoe", 7, 3, 21, 30f, 1.25f, 1.2f, 1, 450,
                "Twin-hulled and light: the fastest thing afloat, and the frailest."),
            new RegionalShipClass(ContinentRegion.Africa, "Dhow", 9, 4, 21, 40f, 1.1f, 1.1f, 1, 700,
                "Her great lateen sail points high into the wind."),
            new RegionalShipClass(ContinentRegion.Iberia, "Caravel", 11, 5, 23, 45f, 1f, 1f, 2, 1100,
                "A handy ocean-going trader with a tall sterncastle."),
            new RegionalShipClass(ContinentRegion.China, "Junk", 13, 5, 23, 55f, 0.95f, 0.9f, 2, 1250,
                "Broad, stout and roomy under her battened sails."),
            new RegionalShipClass(ContinentRegion.Japan, "Bune", 11, 4, 21, 45f, 1f, 0.95f, 2, 900,
                "A sturdy coastal trader with one great square sail."),
            new RegionalShipClass(ContinentRegion.Britain, "Frigate", 13, 6, 27, 60f, 0.95f, 0.85f, 3, 2200,
                "Three masts and a gun deck: a warship through and through."),
            new RegionalShipClass(ContinentRegion.America, "Schooner", 9, 4, 25, 40f, 1.2f, 1.1f, 2, 1300,
                "Sleek and fore-and-aft rigged; she runs down anything."),
            new RegionalShipClass(ContinentRegion.Scandinavia, "Longship", 9, 3, 27, 35f, 1.15f, 1.2f, 1, 800,
                "Long, low and quick to turn, shields along her sides."),
            new RegionalShipClass(ContinentRegion.NorthPole, "Whaler", 11, 5, 23, 65f, 0.9f, 0.85f, 2, 1000,
                "Ice-sheathed oak: slow, but she shrugs off a broadside."),
        };

        private static readonly Dictionary<ContinentRegion, HullDefinition> Definitions = new Dictionary<ContinentRegion, HullDefinition>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Definitions.Clear();

        public static bool TryGetClass(ContinentRegion region, out RegionalShipClass shipClass)
        {
            foreach (RegionalShipClass candidate in Classes)
                if (candidate.Region == region) { shipClass = candidate; return true; }
            shipClass = default;
            return false;
        }

        /// <summary>The hull of a region's vessel class (made on first use), or null for no region.</summary>
        public static HullDefinition Definition(ContinentRegion region)
        {
            if (Definitions.TryGetValue(region, out HullDefinition existing) && existing != null) return existing;
            if (!TryGetClass(region, out RegionalShipClass shipClass)) return null;
            HullDefinition created = HullDefinition.CreateRuntime(IdPrefix + region.ToString().ToLowerInvariant(), shipClass.VesselName,
                shipClass.Width, shipClass.Height, shipClass.Length, BlockSize, shipClass.BlockHealth, Layout(shipClass));
            Definitions[region] = created;
            return created;
        }

        /// <summary>The region a hull belongs to, or None for the classic sloop (and any other asset hull).</summary>
        public static ContinentRegion RegionOf(HullDefinition definition)
        {
            if (definition == null || definition.HullId == null || !definition.HullId.StartsWith(IdPrefix)) return ContinentRegion.None;
            foreach (RegionalShipClass shipClass in Classes)
                if (definition.HullId == IdPrefix + shipClass.Region.ToString().ToLowerInvariant()) return shipClass.Region;
            return ContinentRegion.None;
        }

        /// <summary>The regional hull with this id (from a save), or null if the id is not a regional class.</summary>
        public static HullDefinition FromId(string hullId)
        {
            if (string.IsNullOrEmpty(hullId) || !hullId.StartsWith(IdPrefix)) return null;
            foreach (RegionalShipClass shipClass in Classes)
                if (hullId == IdPrefix + shipClass.Region.ToString().ToLowerInvariant()) return Definition(shipClass.Region);
            return null;
        }

        /// <summary>The fittings of a class, laid out like the sloop's but scaled to her length and beam: mast amidships,
        /// helm and rudder aft, gun ports down both sides and two upgrade slots. Slot ids match the sloop's where they can,
        /// so a refit keeps equipment in the same places.</summary>
        public static List<HullHardpoint> Layout(RegionalShipClass shipClass)
        {
            float halfLength = shipClass.Length * BlockSize * 0.5f;
            float halfWidth = shipClass.Width * BlockSize * 0.5f;
            float deck = shipClass.Height * BlockSize * 0.5f;
            var layout = new List<HullHardpoint>
            {
                new HullHardpoint("main_mast", HullHardpointType.Mast, new Vector3(0f, deck - 0.1f, halfLength * 0.19f)),
                new HullHardpoint("stern_rudder", HullHardpointType.Rudder, new Vector3(0f, -0.1f, -(halfLength - 0.075f))),
                new HullHardpoint("helm", HullHardpointType.Helm, new Vector3(0f, deck, -halfLength * 0.72f)),
                new HullHardpoint("upgrade_foredeck", HullHardpointType.Upgrade, new Vector3(0f, deck, halfLength * 0.67f)),
                new HullHardpoint("upgrade_afterdeck", HullHardpointType.Upgrade, new Vector3(0f, deck, -halfLength * 0.4f))
            };
            string[] places = { "fore", "aft", "mid" };
            float[] stations = { 0.48f, -0.23f, 0.12f };
            float gunX = halfWidth * 0.55f;
            for (int i = 0; i < Mathf.Clamp(shipClass.GunsPerSide, 1, places.Length); i++)
            {
                float z = halfLength * stations[i];
                layout.Add(new HullHardpoint("cannon_port_" + places[i], HullHardpointType.Cannon, new Vector3(-gunX, deck, z), -90f));
                layout.Add(new HullHardpoint("cannon_starboard_" + places[i], HullHardpointType.Cannon, new Vector3(gunX, deck, z), 90f));
            }
            return layout;
        }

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

        /// <summary>Sets a ship's sailing to her hull's class (the sloop and other asset hulls sail at 1×).</summary>
        public static void ApplySailing(ShipArcadeController movement, HullDefinition hull)
        {
            if (movement == null) return;
            bool regional = TryGetClass(RegionOf(hull), out RegionalShipClass shipClass);
            movement.ClassSpeedMultiplier = regional ? shipClass.Speed : 1f;
            movement.ClassTurnMultiplier = regional ? shipClass.Turning : 1f;
        }

        /// <summary>The region whose waters a world position lies in: the continent region at that latitude.</summary>
        public static ContinentRegion RegionOfWaters(Vector3 position, float cellSize)
        {
            int row = Mathf.Clamp(Mathf.RoundToInt(position.z / Mathf.Max(1f, cellSize)), -ContinentLayout.RegionCount / 2, ContinentLayout.RegionCount / 2);
            return ContinentLayout.RegionAt(new Vector2Int(ContinentLayout.Column, row));
        }
    }
}
