namespace Boatships
{
    /// <summary>Where a vessel class stands in its region's fleet. Smaller ships turn and gather way quicker and need fewer
    /// hands; larger ones carry more guns, crew and cargo but are slower to handle and dearer to build.</summary>
    public enum ShipSize { Small, Medium, Large }

    /// <summary>The rig and dressing a vessel class is built with (see <see cref="BoatshipsRegionalVessels"/>). Classic is the
    /// sloop's own rig. Not saved: classes are saved by id.</summary>
    public enum VesselDesign
    {
        Classic,
        Kobaya, Sekibune, Atakebune,
        WarJunk, LouChuan, BaoChuan,
        Caravela, Nau, Galeao,
        Brig, Frigate,
        WaaKaukahi, Pahi, Drua,
        CedarCanoe, Totora, BalsaRaft,
        Mtumbwi, Dau, Mtepe,
        Faering, Knarr, Drakkar,
        Uniaq, Langship,
        Schooner, Whaler
    }

    /// <summary>How a class sails compared with the classic sloop (1 = the sloop): top speed, turning and how quickly she
    /// gathers or loses way.</summary>
    public readonly struct ShipHandling
    {
        public readonly float Speed, Turning, Acceleration;

        public ShipHandling(float speed, float turning, float acceleration)
        {
            Speed = speed; Turning = turning; Acceleration = acceleration;
        }
    }

    /// <summary>What a class carries: guns down each side, deck slots for fittings, the hands needed to work her at full
    /// effect, the most sailors she has room for, and her hold space.</summary>
    public readonly struct ShipComplement
    {
        public readonly int GunsPerSide, FittingSlots, CrewNeeded, CrewRoom, Hold;

        public ShipComplement(int gunsPerSide, int fittingSlots, int crewNeeded, int crewRoom, int hold)
        {
            GunsPerSide = gunsPerSide; FittingSlots = fittingSlots; CrewNeeded = crewNeeded; CrewRoom = crewRoom; Hold = hold;
        }
    }

    /// <summary>One vessel class: a region's traditional ship as a sailable, destructible voxel hull, with her handling,
    /// armament, crew, hold and price. Legacy classes are the single regional classes of older saves: they still load and
    /// sail, but shipwrights no longer build them and new encounters never use them.</summary>
    public sealed class RegionalShipClass
    {
        /// <summary>Saved in encounter records; never rename.</summary>
        public readonly string Id;
        /// <summary>Saved in ship files as the hull id; never rename.</summary>
        public readonly string HullId;
        public readonly string VesselName;
        public readonly string Description;
        public readonly ContinentRegion Region;
        public readonly ShipSize Size;
        public readonly VesselDesign Design;
        public readonly HullProportions Hull;
        public readonly ShipHandling Handling;
        public readonly ShipComplement Complement;
        public readonly int Price;
        public readonly bool Legacy;

        public RegionalShipClass(string id, string hullId, string vesselName, ContinentRegion region, ShipSize size, VesselDesign design,
            HullProportions hull, ShipHandling handling, ShipComplement complement, int price, string description, bool legacy)
        {
            Id = id; HullId = hullId; VesselName = vesselName; Region = region; Size = size; Design = design;
            Hull = hull; Handling = handling; Complement = complement; Price = price; Description = description; Legacy = legacy;
        }

        public float Speed => Handling.Speed;
        public float Turning => Handling.Turning;
        public float Acceleration => Handling.Acceleration;
        public int GunsPerSide => Complement.GunsPerSide;
        public int FittingSlots => Complement.FittingSlots;
        public int CrewNeeded => Complement.CrewNeeded;
        public int CrewRoom => Complement.CrewRoom;
        public int Hold => Complement.Hold;

        public static string SizeName(ShipSize size) => size == ShipSize.Small ? "small" : size == ShipSize.Medium ? "medium" : "large";

        /// <summary>"an" before a name that starts with a vowel (an atakebune, an uniaq), otherwise "a".</summary>
        public string Article => "AEIOUaeiou".IndexOf(VesselName[0]) >= 0 ? "an" : "a";

        /// <summary>"2 guns a side · hold 90 · 8 hands to work her (room for 18)".</summary>
        public string Particulars =>
            GunsPerSide + (GunsPerSide == 1 ? " gun a side" : " guns a side") + " · hold " + Hold + " · " +
            CrewNeeded + (CrewNeeded == 1 ? " hand" : " hands") + " to work her (room for " + CrewRoom + ")";
    }
}
