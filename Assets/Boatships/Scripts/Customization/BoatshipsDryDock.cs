using System.Collections.Generic;
using UnityEngine;

namespace Boatships
{
    /// <summary>The dry dock, where the flagship is refitted. Every way into the shipyard (the harbour's Customize Ship,
    /// the campaign HUD's Open Shipyard, the shipwright's "Take her into the dry dock") opens the docking's shipyard
    /// view, and this shows it: the real ship stays moored while a live copy of her stands on keel blocks in a graving
    /// dock built far above the world, shipwrights at work around her, under a show camera, with a garage screen of
    /// categories, parts, prices and stats (<see cref="BoatshipsDryDockUI"/>). Purchases go through the game's own
    /// systems via <see cref="BoatshipsDryDockShop"/>; the dock keeps no state of its own.</summary>
    public sealed partial class BoatshipsDryDock : MonoBehaviour
    {
        /// <summary>Where the dock is built: far above the sea, and away from the interiors (built at y 1000).</summary>
        public static readonly Vector3 Origin = new Vector3(0f, 2000f, 0f);

        private const float RefreshInterval = 0.25f, ScanInterval = 1f;
        private static readonly string[] CategoryTitles = { "Paint", "Armament", "Fittings", "Upgrades", "Shipwright" };
        private static readonly string[] CategoryBlurbs =
        {
            "Hull paint, sailcloth and your colours",
            "A gun for every port",
            "Crates, plating and cabins on her decks",
            "The yard's improvements, stage by stage",
            "Repairs, missing gear and new hulls"
        };
        private static readonly string[] EmptyReasons =
        {
            "Your colours come with your captain: create one first.",
            "This hull has no gun ports.",
            "This hull has no deck slots for fittings.",
            "The yard's upgrade ledger is not kept in this port.",
            "The shipwrights have nothing to offer."
        };

        private DryDockServices game;
        private BoatshipsCampaignHUD hud;
        private BoatshipsWorldMapView view;
        private Canvas gameplayCanvas;
        private BoatshipsDryDockShop shop;
        private BoatshipsDryDockUI ui;
        private BoatshipsShipMirror mirror;
        private BoatshipsDryDockStage stage;
        private BoatshipsDryDockCamera show;
        private Camera eye;
        private AudioListener ears;
        private readonly List<Camera> disabledCameras = new List<Camera>();
        private readonly List<AudioListener> disabledListeners = new List<AudioListener>();
        private readonly List<DryDockRow> rows = new List<DryDockRow>();
        private bool subscribed, open, gameplayCanvasWasEnabled;
        private DryDockCategory category;
        /// <summary>True while choosing among one part's options; false while picking the part.</summary>
        private bool choosing;
        private int part, choice;
        /// <summary>Colours shown on the ship that are not (yet) the captain's.</summary>
        private bool previewing;
        private DryDockOption pending;
        private HullDefinition shownHull;
        private DryDockPurse listedPurse;
        private float nextRefresh, nextScan;

        public bool IsOpen => open;
        public DryDockCategory Category => category;
        public BoatshipsDryDockShop Shop => shop;
        public BoatshipsDryDockStage Stage => stage;
        public Camera ShowCamera => eye;
        public int MirroredParts => mirror != null ? mirror.PartCount : 0;

        /// <summary>Wires the dock to the game; called once by the voyage bootstrap.</summary>
        public void Configure(DryDockServices services, BoatshipsCampaignHUD campaignHud, BoatshipsWorldMapView mapView, Canvas gameplay)
        {
            Unsubscribe();
            game = services;
            hud = campaignHud; view = mapView; gameplayCanvas = gameplay;
            shop = new BoatshipsDryDockShop(services);
            mirror = new BoatshipsShipMirror(services.Hull);
            if (ui == null)
            {
                ui = gameObject.AddComponent<BoatshipsDryDockUI>();
                ui.Build(transform);
            }
            if (isActiveAndEnabled) Subscribe();
        }

        private void OnEnable() => Subscribe();

        private void OnDisable()
        {
            Unsubscribe();
            CloseDock();
        }

        private void Subscribe()
        {
            if (subscribed || game == null || ui == null) return;
            subscribed = true;
            if (game.Docking != null) game.Docking.ShipyardViewChanged += OnShipyardView;
            if (game.Travel != null) game.Travel.ModeChanged += OnModeChanged;
            ui.RowClicked += OnRowClicked;
            ui.CategoryClicked += OnCategoryClicked;
            ui.BackClicked += Back;
            ui.LeaveClicked += Leave;
            ui.ActionClicked += Activate;
            ui.ConfirmAnswered += Answer;
        }

        private void Unsubscribe()
        {
            if (!subscribed) return;
            subscribed = false;
            if (game.Docking != null) game.Docking.ShipyardViewChanged -= OnShipyardView;
            if (game.Travel != null) game.Travel.ModeChanged -= OnModeChanged;
            ui.RowClicked -= OnRowClicked;
            ui.CategoryClicked -= OnCategoryClicked;
            ui.BackClicked -= Back;
            ui.LeaveClicked -= Leave;
            ui.ActionClicked -= Activate;
            ui.ConfirmAnswered -= Answer;
        }

        private void OnShipyardView(bool viewing)
        {
            if (viewing) OpenDock();
            else CloseDock();
        }

        /// <summary>A safety net: leaving the port always undocks (which closes the dock), but never stay open elsewhere.</summary>
        private void OnModeChanged(TravelMode previous, TravelMode next)
        {
            if (open && next != TravelMode.Port) CloseDock();
        }

        // ───────────────────────────── Opening and closing ─────────────────────────────

        private void OpenDock()
        {
            if (open || game == null || game.Hull == null || game.Hull.Definition == null) return;
            EnsureStage();
            open = true;
            stage.gameObject.SetActive(true);
            mirror.Rescan();
            FitShip();
            TakeOverView();
            pending = null; previewing = false; choosing = false; part = 0; choice = 0;
            ui.HideConfirm();
            ui.SetVisible(true);
            ui.SetLeaveLabel(game.Travel != null ? game.Travel.ShipyardShoreLeaveLabel : null);
            ShowTitle();
            ShowCategory(category);
            show.SwoopTo(CurrentShot);
            nextRefresh = nextScan = 0f;
            BoatshipsAudio.Play2D(Sfx.Bell, 0.55f);
        }

        private void CloseDock()
        {
            if (!open) return;
            open = false;
            pending = null;
            dragging = false;
            ui.HideConfirm();
            ui.SetVisible(false);
            EndPreview();
            foreach (Camera other in disabledCameras) if (other != null) other.enabled = true;
            foreach (AudioListener other in disabledListeners) if (other != null) other.enabled = true;
            disabledCameras.Clear(); disabledListeners.Clear();
            if (eye != null) eye.enabled = false;
            if (ears != null) ears.enabled = false;
            if (gameplayCanvas != null) gameplayCanvas.enabled = gameplayCanvasWasEnabled;
            if (game.Docking != null) game.Docking.KeyboardShortcuts = true;
            if (stage != null) stage.gameObject.SetActive(false);
        }

        /// <summary>Return to the building or harbour from which the dry dock was opened.</summary>
        public void Leave()
        {
            if (!open) return;
            if (game.Travel != null && game.Travel.ShipyardShoreLeaveLabel != null)
            {
                game.Travel.GoAshore();
                return;
            }
            PortDocking docking = game.Docking;
            if (docking != null && docking.IsDocked && docking.ViewingShipyard) docking.ReturnToPort();
            CloseDock();
        }

        private void EnsureStage()
        {
            if (stage != null) return;
            stage = BoatshipsDryDockStage.Build(transform, Origin);
            var camera = new GameObject("Dry Dock Camera");
            camera.transform.SetParent(stage.transform, false);
            eye = camera.AddComponent<Camera>();
            eye.fieldOfView = 38f; eye.nearClipPlane = 0.05f; eye.farClipPlane = 900f;
            eye.enabled = false;
            ears = camera.AddComponent<AudioListener>();
            ears.enabled = false;
            show = new BoatshipsDryDockCamera(eye, stage.Cradle, stage);
            stage.gameObject.SetActive(false);
        }

        /// <summary>Our camera and ears replace the game's (as first person does); the gameplay canvas is hidden.</summary>
        private void TakeOverView()
        {
            Camera main = Camera.main;
            // The map view blanks the cameras (culling nothing, a plain fill); otherwise share the game's sky.
            if (main != null && main.cullingMask != 0) { eye.clearFlags = main.clearFlags; eye.backgroundColor = main.backgroundColor; }
            disabledCameras.Clear();
            foreach (Camera other in Camera.allCameras)
                if (other != eye && other.enabled) { other.enabled = false; disabledCameras.Add(other); }
            disabledListeners.Clear();
            foreach (AudioListener other in FindObjectsByType<AudioListener>())
                if (other != ears && other.enabled) { other.enabled = false; disabledListeners.Add(other); }
            eye.enabled = true; ears.enabled = true;
            if (gameplayCanvas != null) { gameplayCanvasWasEnabled = gameplayCanvas.enabled; gameplayCanvas.enabled = false; }
            if (game.Docking != null) game.Docking.KeyboardShortcuts = false;
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
        }

        private void FitShip()
        {
            shownHull = game.Hull.Definition;
            stage.FitShip(shownHull, mirror.LocalBounds);
        }

        // ───────────────────────────── Frame ─────────────────────────────

        private void Update()
        {
            if (!open) return;
            if (game.Hull == null) { Leave(); return; }
            bool overlay = hud != null && hud.BlockingOverlayOpen;
            bool menu = view != null && view.MenuOpen;
            // The campaign menus live on the gameplay canvas: show it only while one of them is open over the dock.
            if (gameplayCanvas != null && gameplayCanvas.enabled != overlay) gameplayCanvas.enabled = overlay;
            ui.SetVisible(!overlay && !menu);
            if (Cursor.lockState != CursorLockMode.None) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
            float now = Time.unscaledTime;
            if (now >= nextScan)
            {
                nextScan = now + ScanInterval;
                // Changed elsewhere (the hull page's block editing, damage, a new flag): show her as she is.
                if (mirror.RescanIfChanged()) ShipChanged();
            }
            if (now >= nextRefresh) { nextRefresh = now + RefreshInterval; RefreshNumbers(); }
            if (overlay || menu || BoatshipsDebugMenu.IsOpen || BoatshipsUI.Typing) { dragging = false; return; }
            ReadInput();
        }

        private void LateUpdate()
        {
            if (!open) return;
            show.Tick(Time.unscaledDeltaTime);
            DrawShip();
        }

        /// <summary>Draws the ship's copy on her blocks for the dock's camera, for the frame being rendered (or for a
        /// render outside the frame, such as a screenshot).</summary>
        public void DrawShip()
        {
            if (open) mirror.Draw(stage.Cradle.localToWorldMatrix, eye, stage.CullBounds);
        }

        private void ShipChanged()
        {
            bool newHull = game.Hull.Definition != shownHull;
            FitShip();
            Rebuild(newHull);
        }

        /// <summary>The purse and the stats with the highlighted choice's preview. The list is redrawn when the purse
        /// changed, so what can be afforded stays true.</summary>
        private void RefreshNumbers()
        {
            DryDockPurse purse = shop.Purse;
            ui.SetPurse(purse.Gold, purse.Wood, purse.Iron, purse.Cannons);
            if (purse.Gold != listedPurse.Gold || purse.Wood != listedPurse.Wood || purse.Iron != listedPurse.Iron ||
                purse.Cannons != listedPurse.Cannons)
            {
                if (choosing) ShowChoices(false);
                else ShowParts(false);
            }
            ShowStats();
        }

        private void ShowStats()
        {
            DryDockStats now = shop.Stats;
            ui.ShowStats(now, choosing ? shop.Preview(Highlighted) : now, shop.Flooded);
        }

        // ───────────────────────────── Lists ─────────────────────────────

        private DryDockGroup CurrentGroup => part < shop.Groups.Count ? shop.Groups[part] : null;

        private DryDockOption Highlighted
        {
            get
            {
                DryDockGroup group = CurrentGroup;
                return choosing && group != null && choice < group.Options.Count ? group.Options[choice] : null;
            }
        }

        private DryDockShot CurrentShot => CurrentGroup != null ? CurrentGroup.Shot : shop.HeroShot;

        /// <summary>Lists a category's parts, as the tabs along the bottom do.</summary>
        public void ShowCategory(DryDockCategory next)
        {
            EndPreview();
            category = next;
            choosing = false; part = 0; choice = 0;
            shop.Build(category, mirror.LocalBounds);
            ui.SetCategory((int)category);
            ShowParts(true);
            show?.Show(CurrentShot, true);
        }

        private void StepCategory(int direction)
        {
            int count = CategoryTitles.Length;
            ShowCategory((DryDockCategory)(((int)category + direction + count) % count));
            BoatshipsAudio.Play2D(Sfx.Click, 0.5f);
        }

        private void ShowParts(bool slide)
        {
            IReadOnlyList<DryDockGroup> groups = shop.Groups;
            listedPurse = shop.Purse;
            rows.Clear();
            if (groups.Count == 0)
                rows.Add(new DryDockRow { Title = "Nothing to refit here", Subtitle = "", Tone = DryDockTone.Locked });
            foreach (DryDockGroup group in groups)
                rows.Add(new DryDockRow { Title = group.Name, Subtitle = group.Summary, Icon = group.Icon, HasSwatch = group.HasSwatch,
                    Swatch = group.Swatch });
            part = Mathf.Clamp(part, 0, Mathf.Max(0, groups.Count - 1));
            int index = (int)category;
            ui.ShowList(CategoryTitles[index], CategoryBlurbs[index], false, rows, part, slide);
            ShowPartDetails();
            SetHint();
        }

        private void ShowPartDetails()
        {
            DryDockGroup group = CurrentGroup;
            if (group == null)
            {
                ui.ShowDetails(new DryDockDetails { Name = "", Text = EmptyReasons[(int)category], Tone = DryDockTone.Locked });
                ShowStats();
                return;
            }
            int choices = group.Options.Count;
            ui.ShowDetails(new DryDockDetails
            {
                Name = group.Name,
                Text = (string.IsNullOrEmpty(group.Summary) ? "" : "Now: " + group.Summary + ".\n") +
                    choices + (choices == 1 ? " choice" : " choices") + " in the yard's book.",
                Action = "CHOOSE", ActionEnabled = choices > 0
            });
            ShowStats();
        }

        /// <summary>Shows a part's choices, as Enter or a click on the part does.</summary>
        public void OpenPart(int index)
        {
            if (index < 0 || index >= shop.Groups.Count) return;
            part = index;
            choosing = true;
            choice = shop.Groups[part].CurrentIndex;
            ShowChoices(true);
            show.Show(CurrentShot, false);
            BoatshipsAudio.Play2D(Sfx.Click, 0.5f);
        }

        private void ShowChoices(bool slide)
        {
            DryDockGroup group = CurrentGroup;
            if (group == null) { choosing = false; ShowParts(slide); return; }
            listedPurse = shop.Purse;
            DryDockStats now = shop.Stats;
            rows.Clear();
            foreach (DryDockOption option in group.Options) rows.Add(RowFor(option, now));
            choice = Mathf.Clamp(choice, 0, Mathf.Max(0, group.Options.Count - 1));
            ui.ShowList(group.Name, CategoryTitles[(int)category] + "  ›  now: " + group.Summary, true, rows, choice, slide);
            ShowChoiceDetails();
            SetHint();
        }

        private DryDockRow RowFor(DryDockOption option, DryDockStats now)
        {
            var row = new DryDockRow
            {
                Title = option.Name, Icon = option.Icon, HasSwatch = option.HasSwatch, Swatch = option.Swatch,
                Subtitle = !string.IsNullOrEmpty(option.Subtitle) ? option.Subtitle : ChangeText(now, shop.Preview(option), option.Change.Mass)
            };
            switch (option.State)
            {
                case DryDockOptionState.Current: row.Right = option.Tag; row.Tone = DryDockTone.Owned; break;
                case DryDockOptionState.Locked: row.Right = option.Tag; row.Tone = DryDockTone.Locked; break;
                default:
                    row.Right = BoatshipsDryDockShop.PriceText(option.Price);
                    row.Tone = shop.Affordable(option) ? DryDockTone.Normal : DryDockTone.Short;
                    break;
            }
            return row;
        }

        private void ShowChoiceDetails()
        {
            DryDockOption option = Highlighted;
            if (option == null) return;
            var details = new DryDockDetails { Name = option.Name, Text = option.Description };
            switch (option.State)
            {
                case DryDockOptionState.Current:
                    details.Tone = DryDockTone.Owned;
                    details.Price = Capitalized(option.Tag);
                    details.Action = option.Tag;
                    break;
                case DryDockOptionState.Locked:
                    details.Tone = DryDockTone.Locked;
                    details.Price = "Locked: " + option.Tag.ToLowerInvariant();
                    details.Action = "LOCKED";
                    break;
                default:
                    bool affordable = shop.Affordable(option);
                    DryDockPurse purse = shop.Purse;
                    details.Tone = affordable ? DryDockTone.Normal : DryDockTone.Short;
                    details.Price = BoatshipsDryDockShop.PriceText(option.Price);
                    details.Payment = affordable ? shop.PaymentText(option) : "Not enough gold: " +
                        BoatshipsDryDockStats.TotalGold(option.Price, purse) + " needed in all, and you have " + purse.Gold + ".";
                    details.Action = ActionName(option);
                    details.ActionEnabled = affordable;
                    break;
            }
            ui.ShowDetails(details);
            Preview(option);
            ShowStats();
        }

        /// <summary>Moves the highlight in the list shown (wrapping round); a part's framing follows it, and a paint
        /// is shown on the ship while it is highlighted.</summary>
        public void Highlight(int index)
        {
            if (choosing)
            {
                DryDockGroup group = CurrentGroup;
                if (group == null || group.Options.Count == 0) return;
                choice = Wrap(index, group.Options.Count);
                ui.Select(choice);
                ShowChoiceDetails();
            }
            else
            {
                if (shop.Groups.Count == 0) return;
                part = Wrap(index, shop.Groups.Count);
                ui.Select(part);
                ShowPartDetails();
                show.Show(CurrentShot, true);
            }
            BoatshipsAudio.Play2D(Sfx.Click, 0.3f);
        }

        private void Step(int direction) => Highlight((choosing ? choice : part) + direction);

        /// <summary>Enter, A or the action button: opens the highlighted part, or buys the highlighted choice.</summary>
        private void Activate()
        {
            if (!open || ui.Confirming) return;
            if (!choosing) { OpenPart(part); return; }
            DryDockOption option = Highlighted;
            if (option == null) return;
            if (option.State == DryDockOptionState.Current) { ui.Toast(option.Name + ": " + option.Tag.ToLowerInvariant() + " already.", true); return; }
            if (option.State == DryDockOptionState.Locked) { ui.Toast(option.Name + ": " + option.Tag.ToLowerInvariant() + ".", false); return; }
            if (!shop.Affordable(option)) { ui.Toast("Not enough gold for " + option.Name + ".", false); return; }
            if (option.Confirm)
            {
                pending = option;
                ui.ShowConfirm(option.Name + "?", option.Description +
                    (option.Price.IsFree ? "" : "\n\nCost: " + BoatshipsDryDockShop.PriceText(option.Price) + "."));
                return;
            }
            Purchase(option);
        }

        private void Answer(bool yes)
        {
            DryDockOption option = pending;
            pending = null;
            ui.HideConfirm();
            if (yes && option != null) Purchase(option);
        }

        /// <summary>Does a choice now (no questions asked), then shows the ship and the lists as they have become.</summary>
        public bool Purchase(DryDockOption option)
        {
            if (!open || option == null) return false;
            HullDefinition before = game.Hull.Definition;
            bool done = shop.Buy(option);
            ui.Toast(shop.LastMessage, done);
            if (!done) return false;
            previewing = false; // a bought paint is the captain's own now
            BoatshipsAudio.Play2D(option.Sound, 0.8f);
            mirror.Rescan();
            FitShip();
            bool newHull = game.Hull.Definition != before;
            if (newHull) ShowTitle();
            Rebuild(newHull);
            return true;
        }

        private void Back()
        {
            if (!open) return;
            if (ui.Confirming) { Answer(false); return; }
            if (!choosing) { Leave(); return; }
            EndPreview();
            choosing = false;
            ShowParts(true);
            show.Show(CurrentShot, false);
            BoatshipsAudio.Play2D(Sfx.Click, 0.4f);
        }

        /// <summary>Lists the category again after a change, keeping the part (when it is still there) and the choice.</summary>
        private void Rebuild(bool newHull)
        {
            string partName = choosing && CurrentGroup != null ? CurrentGroup.Name : null;
            shop.Build(category, mirror.LocalBounds);
            if (newHull) { choosing = false; part = 0; }
            if (choosing)
            {
                IReadOnlyList<DryDockGroup> groups = shop.Groups;
                int found = part < groups.Count && groups[part].Name == partName ? part : -1;
                for (int i = 0; found < 0 && i < groups.Count; i++) if (groups[i].Name == partName) found = i;
                if (found < 0) choosing = false;
                else part = found;
            }
            if (choosing) ShowChoices(false);
            else ShowParts(false);
            show.Show(CurrentShot, newHull);
            ShowStats();
        }

        private void OnRowClicked(int index)
        {
            if (!open || ui.Confirming) return;
            if (!choosing) { OpenPart(index); return; }
            if (index == choice) Activate();
            else Highlight(index);
        }

        private void OnCategoryClicked(int index)
        {
            if (!open || ui.Confirming || index == (int)category) return;
            ShowCategory((DryDockCategory)index);
        }

        // ───────────────────────────── Paint preview ─────────────────────────────

        private void Preview(DryDockOption option)
        {
            BoatshipsCharacter character = game.Character;
            if (option == null || !option.HasLivery || character == null) { EndPreview(); return; }
            character.PreviewLivery(option.Livery);
            previewing = true;
        }

        private void EndPreview()
        {
            if (!previewing) return;
            previewing = false;
            if (game.Character != null) game.Character.ApplyShipColors();
        }

        // ───────────────────────────── Text ─────────────────────────────

        private void ShowTitle()
        {
            string vessel = BoatshipsDryDockShop.VesselName(game.Hull.Definition);
            BoatshipsCharacter captain = game.Character;
            string owner = captain != null && captain.HasCharacter ? "Captain " + captain.Name + "'s " + vessel.ToLowerInvariant() : "Your " + vessel.ToLowerInvariant();
            PortDocking docking = game.Docking;
            string place = docking != null && docking.IsDocked ? "Dry dock, " + BoatshipsNames.Island(docking.DockedPort) : "Dry dock";
            ui.SetTitle(vessel.ToUpperInvariant(), owner + "  ·  " + place);
        }

        private static string ActionName(DryDockOption option)
        {
            if (option.HasLivery) return "PAINT";
            if (option.Icon == DryDockIcon.Empty) return "CLEAR";
            if (option.Change.Repair) return "REPAIR";
            if (option.Icon == DryDockIcon.Ship) return "COMMISSION";
            return option.Price.Gold > 0 ? "BUY" : "FIT";
        }

        /// <summary>"+1 gun · −3% speed": what a choice changes, for its line in the list.</summary>
        /// <summary>The row's one-line effect; weight is named only when nothing else changes, so plating that is
        /// still within her load says what it costs her.</summary>
        private static string ChangeText(DryDockStats now, DryDockStats next, float mass)
        {
            string text = ChangeText(now, next);
            int kilograms = Mathf.RoundToInt(mass);
            if (text.Length > 0 || kilograms == 0) return text;
            return kilograms > 0 ? Signed(kilograms) + " kg · no speed lost" : Signed(kilograms) + " kg";
        }

        private static string ChangeText(DryDockStats now, DryDockStats next)
        {
            int guns = next.Guns - now.Guns;
            string text = guns == 0 ? "" : Signed(guns) + (guns == 1 || guns == -1 ? " gun" : " guns");
            text = Append(text, Mathf.RoundToInt(next.GunDamage * 100f) - Mathf.RoundToInt(now.GunDamage * 100f), "% damage");
            text = Append(text, Mathf.RoundToInt(next.HullStrength * 100f) - Mathf.RoundToInt(now.HullStrength * 100f), "% hull");
            text = Append(text, Mathf.RoundToInt(next.ConditionPercent) - Mathf.RoundToInt(now.ConditionPercent), "% condition");
            text = Append(text, next.Hold - now.Hold, " hold");
            int berths = next.Berths - now.Berths;
            text = Append(text, berths, berths == 1 || berths == -1 ? " berth" : " berths");
            return Append(text, Mathf.RoundToInt(next.SpeedPercent) - Mathf.RoundToInt(now.SpeedPercent), "% speed");
        }

        private static string Append(string text, int change, string unit) =>
            change == 0 ? text : (text.Length > 0 ? text + " · " : "") + Signed(change) + unit;

        private static string Signed(int value) => value > 0 ? "+" + value : "−" + -value;

        private static string Capitalized(string tag) =>
            string.IsNullOrEmpty(tag) ? "" : tag.Substring(0, 1) + tag.Substring(1).ToLowerInvariant();

        private static int Wrap(int index, int count) => count <= 0 ? 0 : (index % count + count) % count;
    }
}
