using System;
using System.Collections.Generic;
using UnityEngine;

namespace Boatships
{
    public enum DryDockCategory { Paint, Armament, Fittings, Upgrades, Shipwright }

    /// <summary>The small drawn icons of the dry dock's lists.</summary>
    public enum DryDockIcon { None, Hull, Sail, Flag, Cannon, Empty, Crate, Plating, Cabin, Timbers, Gunnery, Rigging, Repair, Ship, Mast, Brush, Chevrons }

    public enum DryDockOptionState { Available, Current, Locked }

    /// <summary>Where the dry dock's camera looks for a part of the ship: a point in the ship's own space, and the
    /// angle (yaw 0 looks from astern, 90 from the port side, 180 from ahead) and distance to see it from.</summary>
    public struct DryDockShot
    {
        public Vector3 Focus;
        public float Yaw, Pitch, Distance;
        /// <summary>The camera slowly circles the ship while the player browses (whole-ship shots).</summary>
        public bool Drift;

        public DryDockShot(Vector3 focus, float yaw, float pitch, float distance, bool drift)
        {
            Focus = focus; Yaw = yaw; Pitch = pitch; Distance = distance; Drift = drift;
        }
    }

    /// <summary>One choice for a part of the ship: a paint, a gun or an empty port, an upgrade stage, a job.</summary>
    public sealed class DryDockOption
    {
        public string Name = "";
        /// <summary>A short second line for the list (the upgrade stage); when empty the list shows the stat change.</summary>
        public string Subtitle = "";
        public string Description = "";
        public DryDockOptionState State;
        /// <summary>Shown instead of a price: FITTED, OWNED, or why the choice is locked.</summary>
        public string Tag = "";
        public DryDockPrice Price;
        public DryDockIcon Icon;
        public bool HasSwatch;
        public Color Swatch;
        /// <summary>Ask before doing it (dear or cannot be undone).</summary>
        public bool Confirm;
        public DryDockChange Change;
        /// <summary>Colours shown on the ship while this choice is highlighted.</summary>
        public bool HasLivery;
        public ShipLivery Livery;
        public Sfx Sound = Sfx.Bell;
        /// <summary>Does the job once the stores it needs are in the hold; false when it could not be done.</summary>
        public Func<bool> Apply;
    }

    /// <summary>A part of the ship the player picks first (a gun port, the sails, the hull timbers) and its choices.</summary>
    public sealed class DryDockGroup
    {
        public string Name = "";
        public string Summary = "";
        public DryDockIcon Icon;
        public bool HasSwatch;
        public Color Swatch;
        public DryDockShot Shot;
        public readonly List<DryDockOption> Options = new List<DryDockOption>();

        /// <summary>The choice that is fitted now, so the list opens on it.</summary>
        public int CurrentIndex
        {
            get
            {
                for (int i = Options.Count - 1; i >= 0; i--) if (Options[i].State == DryDockOptionState.Current) return i;
                return 0;
            }
        }
    }

    /// <summary>The systems the dry dock refits the flagship through.</summary>
    public sealed class DryDockServices
    {
        public PortEconomy Economy { get; set; }
        public PortDocking Docking { get; set; }
        public ShipCustomization Shipyard { get; set; }
        public VoxelHull Hull { get; set; }
        public ShipFlooding Flooding { get; set; }
        public ShipArcadeController Movement { get; set; }
        public WeaponGroupCombat Weapons { get; set; }
        public BoatshipsCampaignJournal Journal { get; set; }
        public BoatshipsInventory Inventory { get; set; }
        public BoatshipsCharacter Character { get; set; }
        public BoatshipsTravelController Travel { get; set; }
        public BoatshipsShipCommissions Commissions { get; set; }
    }

    /// <summary>The dry dock's catalogue and till: lists what can be done to the flagship in each category, with prices
    /// and the stats each choice would give, and does the job through the game's own systems (the shipyard, the port
    /// account, the campaign journal's upgrades, the shipwright's commissions, the captain's colours). When the hold
    /// lacks the wood, iron or spare cannons for a job, they are bought from the harbour store first.</summary>
    public sealed class BoatshipsDryDockShop
    {
        private static readonly string[][] StageNames =
        {
            new[] { "Stock planking", "Oak doubling", "Copper sheathing", "Iron knees" },
            new[] { "Stock guns", "Bored barrels", "Drilled gun crews", "Long guns" },
            new[] { "Stock rig", "Fresh canvas", "Racing cut", "Royal rig" }
        };
        private static readonly string[][] StageText =
        {
            new[] { "", "A second skin of oak over her planking.", "A copper-sheathed bottom, proof against worm and weed.",
                "Iron knees bracing every frame." },
            new[] { "", "Barrels bored true, so every ball flies straight.", "Gun crews drilled until they load in their sleep.",
                "Longer barrels that hit harder at every range." },
            new[] { "", "New canvas, cut and sewn in the yard.", "A racing cut that holds the wind closer.",
                "The tallest rig her masts will carry." }
        };
        private static readonly int[] UpgradeOrder =
            { BoatshipsCampaignJournal.HullUpgrade, BoatshipsCampaignJournal.CannonUpgrade, BoatshipsCampaignJournal.SailUpgrade };

        private readonly DryDockServices game;
        private readonly List<DryDockGroup> groups = new List<DryDockGroup>();
        private readonly List<HullHardpoint> slots = new List<HullHardpoint>();
        private readonly List<ShipCommissionOffer> offers = new List<ShipCommissionOffer>();
        private Bounds ship;

        public BoatshipsDryDockShop(DryDockServices services) { game = services; }

        public IReadOnlyList<DryDockGroup> Groups => groups;
        public DryDockCategory Category { get; private set; }
        public string LastMessage { get; private set; } = "";

        // ───────────────────────────── Money and stats ─────────────────────────────

        public DryDockPurse Purse
        {
            get
            {
                PortEconomy economy = game.Economy;
                return new DryDockPurse
                {
                    Gold = economy.Gold, Wood = economy.Wood, Iron = economy.Iron, Cannons = economy.SpareCannons,
                    WoodBundlePrice = economy.BuyPrice(PortEconomy.WoodSlot), IronBundlePrice = economy.BuyPrice(PortEconomy.IronSlot),
                    CannonPrice = economy.BuyPrice(PortEconomy.CannonSlot)
                };
            }
        }

        public DryDockStats Stats => BoatshipsDryDockStats.Stats(ReadShip(), default);

        /// <summary>The ship's stats once a choice is made (as she is, for a fitted or locked choice).</summary>
        public DryDockStats Preview(DryDockOption option) =>
            BoatshipsDryDockStats.Stats(ReadShip(), option != null && option.State == DryDockOptionState.Available ? option.Change : default);

        public bool Affordable(DryDockOption option) => option != null && BoatshipsDryDockStats.Affordable(option.Price, Purse);

        public bool Flooded => game.Flooding != null && (game.Flooding.FloodFraction > 0.001f || game.Flooding.IsSinking);

        private DryDockShipState ReadShip()
        {
            VoxelHull hull = game.Hull;
            ShipArcadeController movement = game.Movement;
            return new DryDockShipState
            {
                TotalBlocks = hull.TotalBlocks, RemainingBlocks = hull.RemainingBlocks, BlockSize = hull.Definition.BlockSize,
                EquipmentMass = game.Shipyard.EquipmentMass,
                UpgradeSpeed = movement != null ? movement.UpgradeSpeedMultiplier : 1f,
                ClassSpeed = movement != null ? movement.ClassSpeedMultiplier : 1f,
                ClassTurn = movement != null ? movement.ClassTurnMultiplier : 1f,
                GunDamage = game.Weapons != null ? game.Weapons.UpgradeDamageMultiplier : 1f,
                HullStrength = hull.HullHealthMultiplier,
                Guns = game.Shipyard.CountInstalled(HullHardpointType.Cannon),
                Hold = game.Inventory != null ? game.Inventory.Capacity : 0,
                Berths = game.Travel != null ? game.Travel.FlagshipPrisonerCapacity : 0,
                Flooded = Flooded
            };
        }

        /// <summary>"160 gold · 8 wood · 4 iron", or "Free".</summary>
        public static string PriceText(DryDockPrice price)
        {
            if (price.IsFree) return "Free";
            string text = "";
            if (price.Gold > 0) text = price.Gold + " gold";
            if (price.Wood > 0) text += (text.Length > 0 ? " · " : "") + price.Wood + " wood";
            if (price.Iron > 0) text += (text.Length > 0 ? " · " : "") + price.Iron + " iron";
            if (price.Cannons > 0) text += (text.Length > 0 ? " · " : "") + price.Cannons + (price.Cannons == 1 ? " cannon" : " cannons");
            return text;
        }

        /// <summary>What buying a choice would draw on: the hold's stores, or gold for what the hold lacks.</summary>
        public string PaymentText(DryDockOption option)
        {
            if (option == null || option.State != DryDockOptionState.Available || option.Price.IsFree) return "";
            DryDockPurse purse = Purse;
            int topUp = BoatshipsDryDockStats.TopUpGold(option.Price, purse);
            bool stores = option.Price.Wood > 0 || option.Price.Iron > 0 || option.Price.Cannons > 0;
            if (topUp > 0) return "The hold is short: the harbour store adds what is missing for " + topUp + " gold.";
            return stores ? "Taken from your hold's stores." : "";
        }

        // ───────────────────────────── Doing the job ─────────────────────────────

        /// <summary>Buys a choice: checks it is open and affordable, buys missing stores, then does the job.</summary>
        public bool Buy(DryDockOption option)
        {
            if (option == null || option.Apply == null) return false;
            if (option.State == DryDockOptionState.Current) { LastMessage = option.Name + " — already fitted."; return false; }
            if (option.State == DryDockOptionState.Locked) { LastMessage = option.Name + " — " + option.Tag.ToLowerInvariant() + "."; return false; }
            DryDockPurse purse = Purse;
            int gold = BoatshipsDryDockStats.TotalGold(option.Price, purse);
            if (gold > purse.Gold) { LastMessage = "Not enough gold: " + option.Name + " needs " + gold + " gold in all."; return false; }
            if (!BuyMissingStores(option.Price)) { LastMessage = game.Economy.LastMessage; return false; }
            LastMessage = "";
            bool done = option.Apply();
            if (string.IsNullOrEmpty(LastMessage)) LastMessage = done ? option.Name + " — done." : option.Name + " could not be done.";
            return done;
        }

        private bool BuyMissingStores(DryDockPrice price)
        {
            PortEconomy economy = game.Economy;
            while (economy.Wood < price.Wood) if (!economy.Buy(PortEconomy.WoodSlot)) return false;
            while (economy.Iron < price.Iron) if (!economy.Buy(PortEconomy.IronSlot)) return false;
            while (economy.SpareCannons < price.Cannons) if (!economy.Buy(PortEconomy.CannonSlot)) return false;
            return true;
        }

        private bool Report(bool done, string message)
        {
            LastMessage = message;
            return done;
        }

        /// <summary>The yard's own words when the job is done; the shipyard's reason when it is not.</summary>
        private bool Reported(bool done, string success) => Report(done, done ? success : game.Shipyard.Status);

        // ───────────────────────────── Catalogue ─────────────────────────────

        /// <summary>Lists a category's parts and choices for the ship as she is now. <paramref name="shipBounds"/> is the
        /// ship's extent in her own space, for framing the camera on her rig.</summary>
        public void Build(DryDockCategory category, Bounds shipBounds)
        {
            Category = category;
            ship = shipBounds;
            groups.Clear();
            if (game.Hull == null || game.Hull.Definition == null || game.Shipyard == null) return;
            switch (category)
            {
                case DryDockCategory.Paint: BuildPaint(); break;
                case DryDockCategory.Armament: BuildArmament(); break;
                case DryDockCategory.Fittings: BuildFittings(); break;
                case DryDockCategory.Upgrades: BuildUpgrades(); break;
                default: BuildShipwright(); break;
            }
        }

        /// <summary>The whole ship from her bow quarter.</summary>
        public DryDockShot HeroShot => new DryDockShot(new Vector3(0f, ship.center.y - ship.extents.y * 0.25f, ship.center.z),
            142f, 16f, WholeShipDistance, true);

        /// <summary>Far enough to see her from keel to masthead between the screen's panels.</summary>
        private float WholeShipDistance => Mathf.Clamp(ship.extents.magnitude * 2.6f, 5f, 15f);

        private void BuildPaint()
        {
            BoatshipsCharacter character = game.Character;
            if (character == null || !character.HasCharacter) return;
            ShipLivery livery = character.Livery;
            Vector3 mast = SlotPosition(HullHardpointType.Mast, Vector3.zero);

            DryDockGroup hull = AddGroup("Hull paint", DryDockIcon.Hull, HeroShot);
            int painted = livery.HullPainted ? Mathf.Max(1, BoatshipsLivery.Nearest(BoatshipsLivery.HullPaints, livery.Hull)) : 0;
            for (int i = 0; i < BoatshipsLivery.HullPaints.Length; i++)
            {
                ShipLivery choice = livery;
                choice.HullPainted = i > 0;
                choice.Hull = i > 0 ? BoatshipsLivery.HullPaints[i].Color : livery.Hull;
                AddPaint(hull, BoatshipsLivery.HullPaints[i], i == painted, choice, BoatshipsLivery.HullPaintPrice,
                    i == 0 ? "Scrape her back to the bare, oiled timber she was built with." : "Two coats over her planking, below the rail.");
            }

            float rigHeight = Mathf.Max(1f, ship.max.y - mast.y);
            DryDockGroup sails = AddGroup("Sailcloth", DryDockIcon.Sail,
                new DryDockShot(new Vector3(mast.x, mast.y + rigHeight * 0.45f, mast.z), 128f, 6f, Mathf.Clamp(rigHeight * 1.9f, 3f, 9f), true));
            int sail = BoatshipsLivery.Nearest(BoatshipsLivery.Sailcloths, livery.Sail);
            for (int i = 0; i < BoatshipsLivery.Sailcloths.Length; i++)
            {
                ShipLivery choice = livery;
                choice.Sail = BoatshipsLivery.Sailcloths[i].Color;
                AddPaint(sails, BoatshipsLivery.Sailcloths[i], i == sail, choice, BoatshipsLivery.SailclothPrice, "A new suit of sails in this cloth.");
            }

            DryDockGroup flag = AddGroup("Flag", DryDockIcon.Flag,
                new DryDockShot(new Vector3(mast.x, ship.max.y - 0.35f, mast.z - 0.2f), 150f, 4f, 2.6f, false));
            int dye = BoatshipsLivery.Nearest(BoatshipsLivery.FlagDyes, livery.Flag);
            for (int i = 0; i < BoatshipsLivery.FlagDyes.Length; i++)
            {
                ShipLivery choice = livery;
                choice.Flag = BoatshipsLivery.FlagDyes[i].Color;
                AddPaint(flag, BoatshipsLivery.FlagDyes[i], i == dye, choice, BoatshipsLivery.FlagDyePrice,
                    "Your colours at the masthead, and on the banners of every port you take.");
            }
            hull.Summary = BoatshipsLivery.HullPaints[painted].Name;
            sails.Summary = BoatshipsLivery.Sailcloths[sail].Name;
            flag.Summary = BoatshipsLivery.FlagDyes[dye].Name;
            hull.HasSwatch = sails.HasSwatch = flag.HasSwatch = true;
            hull.Swatch = BoatshipsLivery.HullPaints[painted].Color;
            sails.Swatch = BoatshipsLivery.Sailcloths[sail].Color;
            flag.Swatch = BoatshipsLivery.FlagDyes[dye].Color;
        }

        private void AddPaint(DryDockGroup group, LiveryColor paint, bool current, ShipLivery livery, int price, string description)
        {
            DryDockOption option = AddOption(group, paint.Name, description, DryDockIcon.None);
            option.HasSwatch = true;
            option.Swatch = paint.Color;
            option.HasLivery = true;
            option.Livery = livery;
            option.Sound = Sfx.Click;
            if (current) { Own(option, "PAINTED"); return; }
            option.Price = new DryDockPrice(price, 0, 0, 0);
            option.Apply = () =>
            {
                if (!game.Economy.TryAdjustGold(-price)) return Report(false, "The painters want " + price + " gold.");
                game.Character.SetLivery(livery);
                return Report(true, paint.Name + " it is. The painters get to work.");
            };
        }

        private void BuildArmament()
        {
            ShipCustomization shipyard = game.Shipyard;
            ShipEquipmentDefinition gun = shipyard.Cannon;
            if (gun == null) return;
            CollectSlots(HullHardpointType.Cannon);
            slots.Sort((a, b) => a.localPosition.x < 0f != b.localPosition.x < 0f ? (a.localPosition.x < 0f ? -1 : 1) :
                b.localPosition.z.CompareTo(a.localPosition.z));
            PortEconomy.EquipmentCost(gun.Kind, out int wood, out int iron, out int cannons);
            foreach (HullHardpoint slot in slots)
            {
                string id = slot.id;
                bool mounted = shipyard.InstalledAt(id) != null;
                bool deck = shipyard.SlotHasDeck(id);
                bool port = slot.localPosition.x < 0f;
                bool fore = slot.localPosition.z >= 0f;
                string station = GunName(slot);
                DryDockGroup group = AddGroup(station, mounted ? DryDockIcon.Cannon : DryDockIcon.Empty,
                    new DryDockShot(slot.localPosition + Vector3.up * 0.1f, port ? (fore ? 112f : 68f) : (fore ? -112f : -68f), 24f, 2.6f, false));
                group.Summary = mounted ? "Deck cannon" : deck ? "Open port" : "Deck shot away";

                bool refund = shipyard.RefundsOnRemoval(id);
                DryDockOption empty = AddOption(group, "Open port", mounted ? (refund ?
                    "Unship the gun and return it to the stores." :
                    "Unship the gun. She came with the ship, so she goes to the scrap heap.") :
                    "No gun stands at this port.", DryDockIcon.Empty);
                empty.Sound = Sfx.Clang;
                if (!mounted) Own(empty, "EMPTY");
                else
                {
                    empty.Confirm = !refund;
                    empty.Change = new DryDockChange { Guns = -1, Mass = -gun.Mass };
                    empty.Apply = () => Reported(shipyard.ClearSlot(id), "Gun unshipped from the " + station.ToLowerInvariant() +
                        (refund ? " and returned to the stores." : " and sent to the scrap heap."));
                }

                DryDockOption cannon = AddOption(group, "Deck cannon", "A long iron gun on a wooden truck carriage, run out through the port.",
                    DryDockIcon.Cannon);
                cannon.Sound = Sfx.CannonLoad;
                if (mounted) Own(cannon, "MOUNTED");
                else if (!deck) Lock(cannon, "REPAIR THE DECK");
                else
                {
                    cannon.Price = new DryDockPrice(0, wood, iron, cannons);
                    cannon.Change = new DryDockChange { Guns = 1, Mass = gun.Mass };
                    cannon.Apply = () => Reported(shipyard.FitSlot(id, gun), "Deck cannon mounted at the " + station.ToLowerInvariant() + ".");
                }
            }
        }

        private void BuildFittings()
        {
            ShipCustomization shipyard = game.Shipyard;
            CollectSlots(HullHardpointType.Upgrade);
            slots.Sort((a, b) => b.localPosition.z.CompareTo(a.localPosition.z));
            ShipEquipmentDefinition[] pieces = { shipyard.Storage, shipyard.Armor, shipyard.Cabin };
            for (int s = 0; s < slots.Count; s++)
            {
                HullHardpoint slot = slots[s];
                string id = slot.id;
                ShipEquipmentDefinition current = shipyard.InstalledAt(id);
                bool deck = shipyard.SlotHasDeck(id);
                DryDockGroup group = AddGroup(SlotName(slot, s), current != null ? IconOf(current.Kind) : DryDockIcon.Empty,
                    new DryDockShot(slot.localPosition + Vector3.up * 0.2f, slot.localPosition.z >= 0f ? 150f : 40f, 38f, 3.1f, false));
                group.Summary = current != null ? NameOf(current.Kind) : deck ? "Empty" : "Deck shot away";
                DryDockChange without = current != null ? Negate(EffectOf(current)) : default;
                bool refund = shipyard.RefundsOnRemoval(id);

                DryDockOption empty = AddOption(group, "Clear the slot", current == null ? "Nothing stands here." :
                    refund ? "Take it off and return it to the stores." : "Take it off. It came with the ship, so it is broken up.",
                    DryDockIcon.Empty);
                empty.Sound = Sfx.Clang;
                if (current == null) Own(empty, "EMPTY");
                else
                {
                    empty.Confirm = !refund;
                    empty.Change = without;
                    empty.Apply = () => Report(shipyard.ClearSlot(id), shipyard.Status);
                }

                foreach (ShipEquipmentDefinition piece in pieces)
                {
                    if (piece == null) continue;
                    ShipEquipmentDefinition fitted = piece;
                    DryDockOption option = AddOption(group, NameOf(piece.Kind), DescriptionOf(piece) +
                        (current != null && current != piece ? (refund ? " The " + NameOf(current.Kind).ToLowerInvariant() + " go back to the stores." :
                            " The " + NameOf(current.Kind).ToLowerInvariant() + " came with the ship and are broken up.") : ""), IconOf(piece.Kind));
                    option.Sound = piece.Kind == ShipEquipmentKind.Armor ? Sfx.Clang : Sfx.Hammer;
                    if (current == piece) { Own(option, "FITTED"); continue; }
                    if (!deck) { Lock(option, "REPAIR THE DECK"); continue; }
                    PortEconomy.EquipmentCost(piece.Kind, out int wood, out int iron, out int cannons);
                    option.Price = new DryDockPrice(0, wood, iron, cannons);
                    option.Change = Add(without, EffectOf(piece));
                    option.Confirm = current != null && !refund;
                    option.Apply = () => Report(shipyard.FitSlot(id, fitted), shipyard.Status);
                }
            }
        }

        private void BuildUpgrades()
        {
            BoatshipsCampaignJournal journal = game.Journal;
            if (journal == null) return;
            int reputation = game.Economy.Campaign.reputation;
            Vector3 mast = SlotPosition(HullHardpointType.Mast, Vector3.zero);
            float rigHeight = Mathf.Max(1f, ship.max.y - mast.y);
            foreach (int category in UpgradeOrder)
            {
                int level = Mathf.Clamp(journal.UpgradeLevel(category), 0, BoatshipsCampaignJournal.MaxUpgradeLevel);
                DryDockShot shot = category == BoatshipsCampaignJournal.SailUpgrade
                    ? new DryDockShot(new Vector3(mast.x, mast.y + rigHeight * 0.4f, mast.z), 120f, 8f, Mathf.Clamp(rigHeight * 2f, 3f, 9f), true)
                    : category == BoatshipsCampaignJournal.CannonUpgrade
                        ? new DryDockShot(SlotPosition(HullHardpointType.Cannon, Vector3.zero) + Vector3.up * 0.1f, 105f, 20f, 3.2f, false)
                        // Pitched to see her planking over the dock's coping rather than behind it.
                        : new DryDockShot(new Vector3(0f, ship.center.y - ship.extents.y * 0.4f, ship.center.z), 75f, 18f, WholeShipDistance * 0.85f, true);
                DryDockGroup group = AddGroup(category == BoatshipsCampaignJournal.HullUpgrade ? "Hull timbers" :
                    category == BoatshipsCampaignJournal.CannonUpgrade ? "Gunnery" : "Sails & rigging",
                    category == BoatshipsCampaignJournal.HullUpgrade ? DryDockIcon.Timbers :
                    category == BoatshipsCampaignJournal.CannonUpgrade ? DryDockIcon.Gunnery : DryDockIcon.Rigging, shot);
                group.Summary = level == 0 ? StageNames[category][0] : "Stage " + level + " · " + StageNames[category][level];
                for (int stage = 1; stage <= BoatshipsCampaignJournal.MaxUpgradeLevel; stage++)
                {
                    BoatshipsCampaignJournal.UpgradeCost(stage, out int gold, out int wood, out int iron, out int needed);
                    DryDockOption option = AddOption(group, StageNames[category][stage],
                        StageText[category][stage] + " " + EffectText(category), group.Icon);
                    option.Subtitle = "Stage " + stage + " · " + EffectText(category).TrimEnd('.');
                    option.Sound = category == BoatshipsCampaignJournal.CannonUpgrade ? Sfx.CannonLoad : Sfx.Hammer;
                    if (stage <= level) { Own(option, stage == level ? "FITTED" : "OWNED"); continue; }
                    if (stage > level + 1) { Lock(option, "STAGE " + (stage - 1) + " FIRST"); continue; }
                    if (reputation < needed) { Lock(option, needed + " RENOWN"); option.Description += " Needs " + needed + " reputation (you have " + reputation + ")."; continue; }
                    option.Price = new DryDockPrice(gold, wood, iron, 0);
                    option.Confirm = true;
                    option.Change = category == BoatshipsCampaignJournal.HullUpgrade ? new DryDockChange { HullLevels = 1 } :
                        category == BoatshipsCampaignJournal.CannonUpgrade ? new DryDockChange { GunLevels = 1 } : new DryDockChange { SailLevels = 1 };
                    int wanted = stage;
                    int upgrade = category;
                    option.Apply = () =>
                    {
                        journal.BuyUpgrade(upgrade);
                        return Report(journal.UpgradeLevel(upgrade) >= wanted, journal.UpgradeLevel(upgrade) >= wanted ?
                            StageNames[upgrade][wanted] + " fitted." : journal.Status);
                    };
                }
            }
        }

        private void BuildShipwright()
        {
            PortEconomy economy = game.Economy;
            VoxelHull hull = game.Hull;
            int gold = economy.RepairGoldCost(hull, game.Flooding);
            int wood = economy.RepairWoodCost(hull);
            float condition = hull.TotalBlocks > 0 ? 100f * hull.RemainingBlocks / hull.TotalBlocks : 100f;
            DryDockGroup repairs = AddGroup("Hull repairs", DryDockIcon.Repair,
                // High enough to look over the dock's coping at her side and bottom.
                new DryDockShot(new Vector3(0f, ship.center.y - ship.extents.y * 0.45f, ship.center.z), 70f, 22f, WholeShipDistance * 0.8f, true));
            repairs.Summary = gold == 0 ? "Sound and dry" : Mathf.RoundToInt(condition) + "% sound" + (Flooded ? " · taking water" : "");
            DryDockOption asIs = AddOption(repairs, gold == 0 ? "Sound and dry" : "Leave her as she is",
                gold == 0 ? "Not a sprung plank on her." : "Her damage stays as it is.", DryDockIcon.Hull);
            Own(asIs, "CURRENT");
            if (gold > 0 && game.Flooding != null)
            {
                DryDockOption repair = AddOption(repairs, "Full repair", "New planks for every one shot away, and the bilges pumped dry.",
                    DryDockIcon.Repair);
                repair.Sound = Sfx.Hammer;
                repair.Price = new DryDockPrice(gold, wood, 0, 0);
                repair.Change = new DryDockChange { Repair = true };
                repair.Apply = () => Report(economy.RepairShip(hull, game.Flooding), economy.LastMessage);
            }

            DryDockGroup hulls = AddGroup("New hull", DryDockIcon.Ship, HeroShot);
            hulls.Summary = VesselName(hull.Definition);
            DryDockOption own = AddOption(hulls, VesselName(hull.Definition) + " (yours)", "The ship you have.", DryDockIcon.Ship);
            Own(own, "CURRENT");
            offers.Clear();
            if (game.Commissions != null && game.Docking != null && game.Docking.IsDocked) game.Commissions.ListOffers(game.Docking.DockedPort, offers);
            foreach (ShipCommissionOffer offer in offers)
            {
                if (offer.Current) continue;
                ShipCommissionOffer order = offer;
                DryDockOption option = AddOption(hulls, (offer.RegionName != null ? "Commission " : "Rebuild as ") + offer.Class.Article + " " +
                    offer.VesselName.ToLowerInvariant(),
                    offer.Description + " Your old hull goes in part-exchange; her equipment is carried across where it fits.", DryDockIcon.Ship);
                option.Price = new DryDockPrice(offer.Price, 0, 0, 0);
                option.Confirm = true;
                option.Sound = Sfx.Bell;
                option.Apply = () => Report(game.Commissions.Commission(order),
                    game.Travel != null && game.Travel.HasMessage ? game.Travel.Message : "The shipwrights launch your new " + order.VesselName.ToLowerInvariant() + "!");
            }
            if (hulls.Options.Count == 1)
                Lock(AddOption(hulls, "Other vessel classes", "Only the shipwrights of the continent's great cities build new hulls: each builds her own region's vessel.",
                    DryDockIcon.Ship), "CITIES ONLY");

            AddRiggingRepairs();
        }

        /// <summary>A mast or rudder is only missing after something tore it away: offer to replace it.</summary>
        private void AddRiggingRepairs()
        {
            ShipCustomization shipyard = game.Shipyard;
            DryDockGroup rigging = null;
            foreach (HullHardpoint slot in game.Hull.Definition.Hardpoints)
            {
                if ((slot.type != HullHardpointType.Mast && slot.type != HullHardpointType.Rudder) || shipyard.InstalledAt(slot.id) != null) continue;
                ShipEquipmentDefinition part = slot.type == HullHardpointType.Mast ? shipyard.Mast : shipyard.Rudder;
                if (part == null) continue;
                if (rigging == null)
                {
                    rigging = AddGroup("Mast & rudder", DryDockIcon.Mast, HeroShot);
                    rigging.Summary = "Missing gear";
                }
                string id = slot.id;
                PortEconomy.EquipmentCost(part.Kind, out int wood, out int iron, out int cannons);
                DryDockOption option = AddOption(rigging, slot.type == HullHardpointType.Mast ? "Step a new mast" : "Hang a new rudder",
                    "She cannot sail properly without it.", DryDockIcon.Mast);
                option.Sound = Sfx.Hammer;
                option.Price = new DryDockPrice(0, wood, iron, cannons);
                option.Change = new DryDockChange { Mass = part.Mass };
                option.Apply = () => Report(shipyard.FitSlot(id, part), shipyard.Status);
            }
        }

        // ───────────────────────────── Helpers ─────────────────────────────

        private DryDockGroup AddGroup(string name, DryDockIcon icon, DryDockShot shot)
        {
            var group = new DryDockGroup { Name = name, Icon = icon, Shot = shot };
            groups.Add(group);
            return group;
        }

        private static DryDockOption AddOption(DryDockGroup group, string name, string description, DryDockIcon icon)
        {
            var option = new DryDockOption { Name = name, Description = description, Icon = icon };
            group.Options.Add(option);
            return option;
        }

        private static void Own(DryDockOption option, string tag) { option.State = DryDockOptionState.Current; option.Tag = tag; }
        private static void Lock(DryDockOption option, string tag) { option.State = DryDockOptionState.Locked; option.Tag = tag; }

        private void CollectSlots(HullHardpointType type)
        {
            slots.Clear();
            foreach (HullHardpoint slot in game.Hull.Definition.Hardpoints) if (slot.type == type) slots.Add(slot);
        }

        private Vector3 SlotPosition(HullHardpointType type, Vector3 fallback)
        {
            foreach (HullHardpoint slot in game.Hull.Definition.Hardpoints) if (slot.type == type) return slot.localPosition;
            return fallback;
        }

        private static string GunName(HullHardpoint slot)
        {
            string station = slot.id.EndsWith("_bow", StringComparison.Ordinal) ? "Bow" :
                slot.id.EndsWith("_fore", StringComparison.Ordinal) ? "Fore" :
                slot.id.EndsWith("_mid", StringComparison.Ordinal) ? "Waist" :
                slot.id.EndsWith("_aft", StringComparison.Ordinal) ? "Aft" :
                slot.id.EndsWith("_quarter", StringComparison.Ordinal) ? "Quarter" : slot.localPosition.z >= 0f ? "Fore" : "Aft";
            return station + " gun, " + (slot.localPosition.x < 0f ? "port side" : "starboard");
        }

        private static string SlotName(HullHardpoint slot, int index) =>
            slot.id.EndsWith("foredeck", StringComparison.Ordinal) ? "Foredeck" :
            slot.id.EndsWith("forewaist", StringComparison.Ordinal) ? "Fore waist" :
            slot.id.EndsWith("_waist", StringComparison.Ordinal) ? "Waist" :
            slot.id.EndsWith("afterdeck", StringComparison.Ordinal) ? "Afterdeck" : "Deck slot " + (index + 1);

        /// <summary>The flagship's vessel class as players know it ("Sloop", a region's kobaya or galleon).</summary>
        public static string VesselName(HullDefinition definition)
        {
            RegionalShipClass vessel = BoatshipsRegionalHulls.ClassOf(definition);
            return vessel != null ? vessel.VesselName : "Sloop";
        }

        private static string EffectText(int category) =>
            category == BoatshipsCampaignJournal.HullUpgrade ? "+" + Percent(BoatshipsCampaignJournal.HullStrengthPerLevel) + " hull strength." :
            category == BoatshipsCampaignJournal.CannonUpgrade ? "+" + Percent(BoatshipsCampaignJournal.CannonDamagePerLevel) + " cannon damage." :
            "+" + Percent(BoatshipsCampaignJournal.SailSpeedPerLevel) + " top speed.";

        private static string Percent(float step) => Mathf.RoundToInt(step * 100f) + "%";

        private static string NameOf(ShipEquipmentKind kind) =>
            kind == ShipEquipmentKind.Storage ? "Storage crates" : kind == ShipEquipmentKind.Armor ? "Iron plating" :
            kind == ShipEquipmentKind.Cabin ? "Deck cabin" : kind.ToString();

        private static DryDockIcon IconOf(ShipEquipmentKind kind) =>
            kind == ShipEquipmentKind.Storage ? DryDockIcon.Crate : kind == ShipEquipmentKind.Armor ? DryDockIcon.Plating :
            kind == ShipEquipmentKind.Cabin ? DryDockIcon.Cabin : DryDockIcon.None;

        private static string DescriptionOf(ShipEquipmentDefinition piece)
        {
            switch (piece.Kind)
            {
                case ShipEquipmentKind.Storage:
                    return "Lashed-down crates: +" + BoatshipsDryDockStats.HoldPerCrate + " hold space and a berth.";
                case ShipEquipmentKind.Armor:
                    return "Iron plates bolted over the deck. Heavy: " + Mathf.RoundToInt(piece.Mass) + " kg.";
                case ShipEquipmentKind.Cabin:
                    return "A small deckhouse: +" + BoatshipsDryDockStats.BerthsPerCabin + " berths for officers, guests or prisoners.";
                default:
                    return piece.DisplayName + ".";
            }
        }

        private static DryDockChange EffectOf(ShipEquipmentDefinition piece) => new DryDockChange
        {
            Mass = piece.Mass,
            Guns = piece.Kind == ShipEquipmentKind.Cannon ? 1 : 0,
            Crates = piece.Kind == ShipEquipmentKind.Storage ? 1 : 0,
            Cabins = piece.Kind == ShipEquipmentKind.Cabin ? 1 : 0
        };

        private static DryDockChange Negate(DryDockChange change) => new DryDockChange
        {
            Mass = -change.Mass, Guns = -change.Guns, Crates = -change.Crates, Cabins = -change.Cabins
        };

        private static DryDockChange Add(DryDockChange a, DryDockChange b) => new DryDockChange
        {
            Mass = a.Mass + b.Mass, Guns = a.Guns + b.Guns, Crates = a.Crates + b.Crates, Cabins = a.Cabins + b.Cabins
        };
    }
}
