using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Boatships
{
    /// <summary>How a line of the dry dock's list reads: fitted, buyable, out of reach, or more than the purse holds.</summary>
    public enum DryDockTone { Normal, Owned, Locked, Short }

    /// <summary>One line of the dry dock's list.</summary>
    public struct DryDockRow
    {
        public string Title, Subtitle, Right;
        public DryDockIcon Icon;
        public bool HasSwatch;
        public Color Swatch;
        public DryDockTone Tone;
    }

    /// <summary>The details card under the list, for the highlighted line.</summary>
    public struct DryDockDetails
    {
        public string Name, Text, Price, Payment, Action;
        public DryDockTone Tone;
        public bool ActionEnabled;
    }

    /// <summary>The dry dock's screen, laid out like a racing game's garage in the voyage UI's tarred-oak and brass:
    /// the ship's name and the captain's purse along the top, the parts list and its details card on the left, the
    /// ship's stats with green and red previews on the right, and the categories along the bottom. It only shows
    /// what <see cref="BoatshipsDryDock"/> gives it and reports clicks as events.</summary>
    public sealed class BoatshipsDryDockUI : MonoBehaviour
    {
        public static readonly string[] CategoryNames = { "PAINT", "ARMAMENT", "FITTINGS", "UPGRADES", "SHIPWRIGHT" };
        private static readonly DryDockIcon[] CategoryIcons =
            { DryDockIcon.Brush, DryDockIcon.Cannon, DryDockIcon.Crate, DryDockIcon.Chevrons, DryDockIcon.Repair };
        private static readonly string[] StatNames = { "SPEED", "HANDLING", "FIREPOWER", "HULL", "CONDITION", "HOLD", "BERTHS" };

        private const int VisibleRows = 7;
        private const float RowHeight = 62f;
        /// <summary>The parts panel above its rows (heading) and below them (the gap and the details card).</summary>
        private const float ListTop = 92f, DetailsHeight = 290f;
        /// <summary>Row text widths: the name beside a price column, the name alone, and the price column.</summary>
        private const float TitleWidth = 286f, FullWidth = 440f, RightWidth = 150f;
        private const int StatCount = 7;
        private static readonly Color Gain = new Color(0.47f, 0.8f, 0.36f);
        private static readonly Color Loss = new Color(0.9f, 0.36f, 0.28f);
        private static readonly Color Shade = new Color(0.035f, 0.028f, 0.022f, 0.9f);
        private static readonly Color RowFill = new Color(1f, 1f, 1f, 0.035f);
        private static readonly Color BarBack = new Color(1f, 1f, 1f, 0.09f);

        private sealed class RowView
        {
            public RectTransform Rect;
            public Image Background, Marker;
            public RectTransform Icon;
            public Text Title, Subtitle, Right;
        }

        private sealed class StatView
        {
            public Text Value;
            public RectTransform Fill, GainBar, LossBar;
            public float Shown, ShownPreview, Target, TargetPreview;
            public float LastNow = float.NaN, LastPreview = float.NaN;
        }

        public event Action<int> RowClicked;
        public event Action<int> CategoryClicked;
        public event Action BackClicked;
        public event Action LeaveClicked;
        public event Action ActionClicked;
        public event Action<bool> ConfirmAnswered;

        private Canvas canvas;
        private Texture2D fadeTexture;
        private Sprite fade;
        private Text title, subtitle, gold, wood, iron, cannons, hint;
        private int shownGold = -1, shownWood = -1, shownIron = -1, shownCannons = -1;
        private Text crumb, crumbDetail, moreAbove, moreBelow;
        private Button back, leave;
        private RectTransform list, partsPanel;
        private CanvasGroup listGroup;
        private float listSlide = 1f;
        private readonly List<RowView> rows = new List<RowView>();
        private readonly List<DryDockRow> rowData = new List<DryDockRow>();
        private int selected, first;
        private Text detailName, detailText, detailPrice, detailPayment, actionLabel;
        private Button action;
        private readonly StatView[] stats = new StatView[StatCount];
        private readonly Image[] tabs = new Image[5];
        private readonly Text[] tabLabels = new Text[5];
        private readonly RectTransform[] tabIcons = new RectTransform[5];
        private RectTransform tabMarker;
        private float tabMarkerX, tabMarkerTarget;
        private int category = -1;
        private CanvasGroup toast;
        private Text toastText;
        private Image toastStripe;
        private float toastUntil;
        private GameObject confirm;
        private Text confirmTitle, confirmText;

        public bool Visible => canvas != null && canvas.enabled;
        public Canvas ScreenCanvas => canvas;
        public bool Confirming => confirm != null && confirm.activeSelf;
        public int VisibleRowCount => Mathf.Min(VisibleRows, rowData.Count);

        // ───────────────────────────── Building ─────────────────────────────

        public void Build(Transform parent)
        {
            canvas = BoatshipsUI.CreateCanvas("Boatships Dry Dock Screen", 9, parent);
            RectTransform safe = BoatshipsUI.SafeArea(canvas);
            MakeFadeSprite();
            Image top = BoatshipsUI.Image("Top Shade", canvas.transform, Color.black);
            top.sprite = fade; top.raycastTarget = false;
            BoatshipsUI.Anchor(top.rectTransform, 0f, 0.72f, 1f, 1f);
            Image bottom = BoatshipsUI.Image("Bottom Shade", canvas.transform, Color.black);
            bottom.sprite = fade; bottom.raycastTarget = false;
            BoatshipsUI.Anchor(bottom.rectTransform, 0f, 0f, 1f, 0.3f);
            bottom.rectTransform.localScale = new Vector3(1f, -1f, 1f);
            top.transform.SetAsFirstSibling(); bottom.transform.SetAsFirstSibling();
            BuildTopBar(safe);
            BuildList(safe);
            BuildStats(safe);
            BuildTabs(safe);
            BuildToast(safe);
            BuildConfirm(safe);
            canvas.enabled = false;
        }

        private void BuildTopBar(RectTransform safe)
        {
            title = BoatshipsUI.Label("", safe, 46);
            title.fontStyle = FontStyle.Bold;
            title.color = BoatshipsUI.Title;
            DropShadow(title);
            BoatshipsUI.Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(36f, -18f), new Vector2(900f, 58f));
            subtitle = BoatshipsUI.Label("", safe, 20);
            subtitle.color = BoatshipsUI.TextColor;
            DropShadow(subtitle);
            BoatshipsUI.Place(subtitle.rectTransform, new Vector2(0f, 1f), new Vector2(38f, -74f), new Vector2(900f, 28f));

            leave = BoatshipsUI.Button("LEAVE DOCK  [Tab]", safe, () => LeaveClicked?.Invoke(), 52f, 20);
            BoatshipsUI.Place((RectTransform)leave.transform, new Vector2(1f, 1f), new Vector2(-32f, -26f), new Vector2(250f, 52f));
            Image purse = BoatshipsUI.FramedPanel("Purse", safe, new Vector2(1f, 1f), new Vector2(-298f, -22f), new Vector2(560f, 60f));
            purse.color = Shade;
            purse.raycastTarget = false;
            RectTransform coin = BoatshipsUI.Image("Coin", purse.transform, BoatshipsUI.Accent).rectTransform;
            coin.GetComponent<Image>().sprite = BoatshipsUI.Circle;
            BoatshipsUI.Place(coin, new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(30f, 30f));
            Image inner = Bit(coin, Vector2.zero, new Vector2(18f, 18f), new Color(0.6f, 0.44f, 0.18f));
            inner.sprite = BoatshipsUI.Circle;
            gold = PurseText(purse.transform, 58f, 140f, 30, BoatshipsUI.Title);
            wood = PurseText(purse.transform, 208f, 110f, 20, BoatshipsUI.TextColor);
            iron = PurseText(purse.transform, 318f, 100f, 20, BoatshipsUI.TextColor);
            cannons = PurseText(purse.transform, 418f, 130f, 20, BoatshipsUI.TextColor);
        }

        private void BuildList(RectTransform safe)
        {
            Image panel = BoatshipsUI.FramedPanel("Parts", safe, new Vector2(0f, 1f), new Vector2(28f, -124f), new Vector2(560f, PanelHeight(VisibleRows)));
            panel.color = Shade;
            RectTransform box = panel.rectTransform;
            partsPanel = box;
            Image header = Bit(box, Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0.25f));
            BoatshipsUI.Anchor(header.rectTransform, 0f, 1f, 1f, 1f);
            header.rectTransform.pivot = new Vector2(0.5f, 1f);
            header.rectTransform.sizeDelta = new Vector2(0f, 74f);
            crumb = BoatshipsUI.Label("", box, 30);
            crumb.fontStyle = FontStyle.Bold;
            crumb.color = BoatshipsUI.Title;
            BoatshipsUI.Place(crumb.rectTransform, new Vector2(0f, 1f), new Vector2(24f, -8f), new Vector2(380f, 38f));
            crumbDetail = BoatshipsUI.Label("", box, 18);
            crumbDetail.color = BoatshipsUI.Accent;
            BoatshipsUI.Place(crumbDetail.rectTransform, new Vector2(0f, 1f), new Vector2(24f, -44f), new Vector2(380f, 24f));
            back = BoatshipsUI.Button("BACK  [Bksp]", box, () => BackClicked?.Invoke(), 40f, 17);
            BoatshipsUI.Place((RectTransform)back.transform, new Vector2(1f, 1f), new Vector2(-16f, -17f), new Vector2(140f, 40f));

            list = BoatshipsUI.Rect("List", box, typeof(CanvasGroup));
            BoatshipsUI.Place(list, new Vector2(0.5f, 1f), new Vector2(0f, -92f), new Vector2(528f, VisibleRows * RowHeight));
            listGroup = list.GetComponent<CanvasGroup>();
            for (int i = 0; i < VisibleRows; i++) rows.Add(MakeRow(list, i));
            moreAbove = BoatshipsUI.Label("▲ more", box, 15, TextAnchor.MiddleRight);
            moreAbove.color = BoatshipsUI.Muted;
            BoatshipsUI.Place(moreAbove.rectTransform, new Vector2(1f, 1f), new Vector2(-24f, -74f), new Vector2(120f, 18f));
            moreBelow = BoatshipsUI.Label("▼ more", box, 15, TextAnchor.MiddleRight);
            moreBelow.color = BoatshipsUI.Muted;
            BoatshipsUI.Place(moreBelow.rectTransform, new Vector2(1f, 1f), new Vector2(-24f, -92f - VisibleRows * RowHeight), new Vector2(120f, 18f));

            Image line = Bit(box, Vector2.zero, Vector2.zero, BoatshipsUI.Border);
            BoatshipsUI.Place(line.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 262f), new Vector2(512f, 2f));
            detailName = BoatshipsUI.Label("", box, 26);
            detailName.fontStyle = FontStyle.Bold;
            detailName.color = BoatshipsUI.Title;
            Fit(detailName, 18);
            BoatshipsUI.Place(detailName.rectTransform, new Vector2(0f, 0f), new Vector2(24f, 222f), new Vector2(512f, 34f));
            detailText = BoatshipsUI.Label("", box, 19, TextAnchor.UpperLeft);
            Fit(detailText, 14);
            BoatshipsUI.Place(detailText.rectTransform, new Vector2(0f, 0f), new Vector2(24f, 128f), new Vector2(512f, 92f));
            detailPrice = BoatshipsUI.Label("", box, 24);
            detailPrice.fontStyle = FontStyle.Bold;
            Fit(detailPrice, 16);
            BoatshipsUI.Place(detailPrice.rectTransform, new Vector2(0f, 0f), new Vector2(24f, 94f), new Vector2(512f, 32f));
            detailPayment = BoatshipsUI.Label("", box, 16);
            detailPayment.color = BoatshipsUI.Muted;
            Fit(detailPayment, 12);
            BoatshipsUI.Place(detailPayment.rectTransform, new Vector2(0f, 0f), new Vector2(24f, 72f), new Vector2(512f, 22f));
            action = BoatshipsUI.Button("", box, () => ActionClicked?.Invoke(), 54f, 22);
            BoatshipsUI.StyleButton(action, BoatshipsUI.Accent);
            actionLabel = action.GetComponentInChildren<Text>();
            actionLabel.color = BoatshipsUI.Ink;
            actionLabel.fontStyle = FontStyle.Bold;
            BoatshipsUI.Place((RectTransform)action.transform, new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(512f, 54f));
        }

        private RowView MakeRow(RectTransform parent, int index)
        {
            RectTransform rect = BoatshipsUI.Rect("Row " + index, parent, typeof(Image), typeof(Button));
            rect.anchorMin = new Vector2(0f, 1f); rect.anchorMax = new Vector2(1f, 1f); rect.pivot = new Vector2(0.5f, 1f);
            rect.sizeDelta = new Vector2(0f, RowHeight - 6f);
            rect.anchoredPosition = new Vector2(0f, -index * RowHeight);
            Image background = rect.GetComponent<Image>();
            background.color = RowFill;
            Button button = rect.GetComponent<Button>();
            button.transition = Selectable.Transition.None;
            Navigation navigation = button.navigation;
            navigation.mode = Navigation.Mode.None;
            button.navigation = navigation;
            int slot = index;
            button.onClick.AddListener(() => { BoatshipsUI.ClickSound?.Invoke(); RowClicked?.Invoke(first + slot); });
            Image marker = Bit(rect, Vector2.zero, Vector2.zero, BoatshipsUI.Accent);
            marker.rectTransform.anchorMin = Vector2.zero; marker.rectTransform.anchorMax = new Vector2(0f, 1f);
            marker.rectTransform.pivot = new Vector2(0f, 0.5f);
            marker.rectTransform.sizeDelta = new Vector2(6f, 0f);
            marker.rectTransform.anchoredPosition = Vector2.zero;
            RectTransform icon = BoatshipsUI.Rect("Icon", rect);
            BoatshipsUI.Place(icon, new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(40f, 40f));
            Text name = BoatshipsUI.Label("", rect, 22);
            Fit(name, 15);
            BoatshipsUI.Place(name.rectTransform, new Vector2(0f, 1f), new Vector2(72f, -4f), new Vector2(TitleWidth, 30f));
            Text sub = BoatshipsUI.Label("", rect, 16);
            Fit(sub, 12);
            sub.color = BoatshipsUI.Muted;
            BoatshipsUI.Place(sub.rectTransform, new Vector2(0f, 0f), new Vector2(72f, 4f), new Vector2(TitleWidth, 22f));
            Text right = BoatshipsUI.Label("", rect, 17, TextAnchor.MiddleRight);
            Fit(right, 12);
            BoatshipsUI.Place(right.rectTransform, new Vector2(1f, 0.5f), new Vector2(-14f, 0f), new Vector2(RightWidth, 46f));
            return new RowView { Rect = rect, Background = background, Marker = marker, Icon = icon, Title = name, Subtitle = sub, Right = right };
        }

        private void BuildStats(RectTransform safe)
        {
            Image panel = BoatshipsUI.FramedPanel("Stats", safe, new Vector2(1f, 1f), new Vector2(-28f, -124f), new Vector2(470f, 446f));
            panel.color = Shade;
            panel.raycastTarget = false;
            Text header = BoatshipsUI.Label("PERFORMANCE", panel.transform, 26);
            header.fontStyle = FontStyle.Bold;
            header.color = BoatshipsUI.Title;
            BoatshipsUI.Place(header.rectTransform, new Vector2(0f, 1f), new Vector2(22f, -12f), new Vector2(420f, 34f));
            for (int i = 0; i < stats.Length; i++)
            {
                float y = -62f - i * 54f;
                Text label = BoatshipsUI.Label(StatNames[i], panel.transform, 17);
                label.color = BoatshipsUI.Muted;
                BoatshipsUI.Place(label.rectTransform, new Vector2(0f, 1f), new Vector2(22f, y), new Vector2(200f, 22f));
                Text value = BoatshipsUI.Label("", panel.transform, 19, TextAnchor.MiddleRight);
                BoatshipsUI.Place(value.rectTransform, new Vector2(1f, 1f), new Vector2(-22f, y), new Vector2(260f, 22f));
                Image bar = BoatshipsUI.Image("Bar", panel.transform, BarBack);
                bar.raycastTarget = false;
                BoatshipsUI.Place(bar.rectTransform, new Vector2(0f, 1f), new Vector2(22f, y - 26f), new Vector2(426f, 12f));
                stats[i] = new StatView
                {
                    Value = value,
                    Fill = Segment(bar.rectTransform, BoatshipsUI.Accent),
                    GainBar = Segment(bar.rectTransform, Gain),
                    LossBar = Segment(bar.rectTransform, Loss)
                };
                for (int tick = 1; tick < 4; tick++) Notch(bar.rectTransform, tick * 0.25f);
            }
        }

        private void BuildTabs(RectTransform safe)
        {
            const float width = 228f, gap = 10f;
            float total = width * 5f + gap * 4f;
            RectTransform bar = BoatshipsUI.Rect("Categories", safe);
            BoatshipsUI.Place(bar, new Vector2(0.5f, 0f), new Vector2(0f, 46f), new Vector2(total, 82f));
            tabMarker = Bit(bar, Vector2.zero, Vector2.zero, BoatshipsUI.Title).rectTransform;
            tabMarker.anchorMin = tabMarker.anchorMax = new Vector2(0f, 0f);
            tabMarker.pivot = new Vector2(0.5f, 1f);
            tabMarker.sizeDelta = new Vector2(width - 40f, 4f);
            for (int i = 0; i < 5; i++)
            {
                int index = i;
                RectTransform tab = BoatshipsUI.Rect(CategoryNames[i], bar, typeof(Image), typeof(Button));
                BoatshipsUI.Place(tab, new Vector2(0f, 0.5f), new Vector2(i * (width + gap), 0f), new Vector2(width, 74f));
                Image fill = tab.GetComponent<Image>();
                fill.color = Shade;
                BoatshipsUI.Frame(tab.gameObject, 1f);
                Button button = tab.GetComponent<Button>();
                button.transition = Selectable.Transition.None;
                Navigation navigation = button.navigation;
                navigation.mode = Navigation.Mode.None;
                button.navigation = navigation;
                button.onClick.AddListener(() => { BoatshipsUI.ClickSound?.Invoke(); CategoryClicked?.Invoke(index); });
                RectTransform icon = BoatshipsUI.Rect("Icon", tab);
                BoatshipsUI.Place(icon, new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(40f, 40f));
                Text label = BoatshipsUI.Label(CategoryNames[i], tab, 21);
                label.fontStyle = FontStyle.Bold;
                BoatshipsUI.Place(label.rectTransform, new Vector2(0f, 0.5f), new Vector2(66f, 0f), new Vector2(width - 74f, 40f));
                tabs[i] = fill; tabLabels[i] = label; tabIcons[i] = icon;
                DrawIcon(icon, CategoryIcons[i], BoatshipsUI.TextColor);
            }
            for (int side = -1; side <= 1; side += 2)
            {
                RectTransform hintBox = BoatshipsUI.Image(side < 0 ? "Previous" : "Next", bar, Shade).rectTransform;
                BoatshipsUI.Place(hintBox, new Vector2(side < 0 ? 0f : 1f, 0.5f), new Vector2(side * 64f, 0f), new Vector2(52f, 52f));
                BoatshipsUI.Frame(hintBox.gameObject, 1f);
                Text key = BoatshipsUI.Label(side < 0 ? "A" : "D", hintBox, 22, TextAnchor.MiddleCenter);
                key.fontStyle = FontStyle.Bold;
                key.color = BoatshipsUI.Title;
                BoatshipsUI.Stretch(key.rectTransform);
                Image arrow = Bit(hintBox, new Vector2(side * 36f, 0f), new Vector2(16f, 14f), BoatshipsUI.Accent, side < 0 ? 90f : -90f);
                arrow.sprite = BoatshipsUI.Triangle;
            }
            Image strip = BoatshipsUI.Image("Hint Strip", canvas.transform, new Color(0f, 0f, 0f, 0.5f));
            strip.raycastTarget = false;
            BoatshipsUI.Anchor(strip.rectTransform, 0f, 0f, 1f, 0f);
            strip.rectTransform.pivot = new Vector2(0.5f, 0f);
            strip.rectTransform.sizeDelta = new Vector2(0f, 40f);
            strip.transform.SetSiblingIndex(2); // over the shades, under the screen
            hint = BoatshipsUI.Label("", safe, 17, TextAnchor.MiddleCenter);
            hint.color = BoatshipsUI.Muted;
            DropShadow(hint);
            BoatshipsUI.Place(hint.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 8f), new Vector2(1500f, 28f));
        }

        private void BuildToast(RectTransform safe)
        {
            Image panel = BoatshipsUI.FramedPanel("Message", safe, new Vector2(0.5f, 1f), new Vector2(0f, -122f), new Vector2(600f, 58f));
            panel.color = Shade;
            panel.raycastTarget = false;
            toast = panel.gameObject.AddComponent<CanvasGroup>();
            toast.alpha = 0f;
            toast.blocksRaycasts = false;
            toastStripe = Bit(panel.rectTransform, Vector2.zero, Vector2.zero, Gain);
            toastStripe.rectTransform.anchorMin = Vector2.zero; toastStripe.rectTransform.anchorMax = new Vector2(0f, 1f);
            toastStripe.rectTransform.pivot = new Vector2(0f, 0.5f);
            toastStripe.rectTransform.sizeDelta = new Vector2(8f, 0f);
            toastText = BoatshipsUI.Label("", panel.transform, 21, TextAnchor.MiddleCenter);
            BoatshipsUI.Stretch(toastText.rectTransform);
            toastText.rectTransform.offsetMin = new Vector2(24f, 2f);
            toastText.rectTransform.offsetMax = new Vector2(-16f, -2f);
        }

        private void BuildConfirm(RectTransform safe)
        {
            confirm = BoatshipsUI.Image("Confirm", safe, new Color(0f, 0f, 0f, 0.5f)).gameObject;
            BoatshipsUI.Stretch((RectTransform)confirm.transform);
            Image card = BoatshipsUI.FramedPanel("Card", confirm.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(680f, 280f));
            card.color = BoatshipsUI.Panel;
            confirmTitle = BoatshipsUI.Label("", card.transform, 30, TextAnchor.MiddleCenter);
            confirmTitle.fontStyle = FontStyle.Bold;
            confirmTitle.color = BoatshipsUI.Title;
            BoatshipsUI.Place(confirmTitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -22f), new Vector2(620f, 40f));
            confirmText = BoatshipsUI.Label("", card.transform, 20, TextAnchor.UpperCenter);
            BoatshipsUI.Place(confirmText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -72f), new Vector2(620f, 110f));
            Button yes = BoatshipsUI.Button("YES  [Enter]", card.transform, () => ConfirmAnswered?.Invoke(true), 54f, 21);
            BoatshipsUI.StyleButton(yes, BoatshipsUI.Accent);
            yes.GetComponentInChildren<Text>().color = BoatshipsUI.Ink;
            BoatshipsUI.Place((RectTransform)yes.transform, new Vector2(0.5f, 0f), new Vector2(-160f, 24f), new Vector2(290f, 54f));
            Button no = BoatshipsUI.Button("NO  [Bksp]", card.transform, () => ConfirmAnswered?.Invoke(false), 54f, 21);
            BoatshipsUI.Place((RectTransform)no.transform, new Vector2(0.5f, 0f), new Vector2(160f, 24f), new Vector2(290f, 54f));
            confirm.SetActive(false);
        }

        // ───────────────────────────── Showing ─────────────────────────────

        public void SetVisible(bool visible) { if (canvas != null && canvas.enabled != visible) canvas.enabled = visible; }

        /// <summary>Names the exit for the place the player will return to.</summary>
        public void SetLeaveLabel(string shoreLabel) =>
            BoatshipsUI.SetButton(leave, (shoreLabel ?? "Back to port") + "  [Tab]", true);

        public void SetTitle(string shipName, string place)
        {
            title.text = shipName;
            subtitle.text = place;
        }

        public void SetHint(string text) { if (hint.text != text) hint.text = text; }

        public void SetPurse(int goldCoins, int woodStore, int ironStore, int cannonStore)
        {
            if (goldCoins != shownGold) { shownGold = goldCoins; gold.text = goldCoins.ToString(); }
            if (woodStore != shownWood) { shownWood = woodStore; wood.text = "Wood " + woodStore; }
            if (ironStore != shownIron) { shownIron = ironStore; iron.text = "Iron " + ironStore; }
            if (cannonStore != shownCannons) { shownCannons = cannonStore; cannons.text = "Cannons " + cannonStore; }
        }

        public void SetCategory(int index)
        {
            if (index == category) return;
            bool initial = category < 0;
            category = index;
            for (int i = 0; i < tabs.Length; i++)
            {
                bool on = i == index;
                tabs[i].color = on ? BoatshipsUI.Accent : Shade;
                tabLabels[i].color = on ? BoatshipsUI.Ink : BoatshipsUI.TextColor;
                ClearIcon(tabIcons[i]);
                DrawIcon(tabIcons[i], CategoryIcons[i], on ? BoatshipsUI.Ink : BoatshipsUI.TextColor);
            }
            tabMarkerTarget = 114f + index * 238f;
            if (!initial) return;
            tabMarkerX = tabMarkerTarget;
            tabMarker.anchoredPosition = new Vector2(tabMarkerX, -2f);
        }

        /// <summary>Fills the list under a heading and a line of detail. A new list slides in; a refreshed one
        /// (<paramref name="slide"/> false) keeps its place.</summary>
        public void ShowList(string heading, string detail, bool canGoBack, List<DryDockRow> lines, int highlight, bool slide = true)
        {
            crumb.text = heading;
            crumbDetail.text = detail ?? "";
            back.gameObject.SetActive(canGoBack);
            rowData.Clear();
            rowData.AddRange(lines);
            if (slide) { first = 0; listSlide = 0f; }
            Select(highlight);
        }

        public void Select(int index)
        {
            selected = rowData.Count == 0 ? 0 : Mathf.Clamp(index, 0, rowData.Count - 1);
            first = Mathf.Clamp(first, 0, Mathf.Max(0, rowData.Count - VisibleRows));
            if (selected < first) first = selected;
            if (selected >= first + VisibleRows) first = selected - VisibleRows + 1;
            for (int i = 0; i < rows.Count; i++) Fill(rows[i], first + i);
            moreAbove.enabled = first > 0;
            moreBelow.enabled = first + VisibleRows < rowData.Count;
            // The panel fits the rows shown, so a short list has no hole above the details card.
            int shown = Mathf.Clamp(rowData.Count, 1, VisibleRows);
            partsPanel.sizeDelta = new Vector2(partsPanel.sizeDelta.x, PanelHeight(shown));
            moreBelow.rectTransform.anchoredPosition = new Vector2(-24f, -ListTop - shown * RowHeight);
        }

        public void ShowDetails(DryDockDetails details)
        {
            detailName.text = details.Name;
            detailText.text = details.Text;
            detailPrice.text = details.Price;
            detailPrice.color = details.Tone == DryDockTone.Short ? Loss : details.Tone == DryDockTone.Owned ? Gain :
                details.Tone == DryDockTone.Locked ? BoatshipsUI.Muted : BoatshipsUI.Title;
            detailPayment.text = details.Payment ?? "";
            actionLabel.text = details.Action;
            action.interactable = details.ActionEnabled;
            action.gameObject.SetActive(!string.IsNullOrEmpty(details.Action));
        }

        /// <summary>Shows the ship's stats, with the change a highlighted choice would make in green or red.</summary>
        public void ShowStats(DryDockStats now, DryDockStats preview, bool flooded)
        {
            SetStat(0, now.SpeedPercent, preview.SpeedPercent, BoatshipsDryDockStats.SpeedBar, "0", "%");
            SetStat(1, now.HandlingPercent, preview.HandlingPercent, BoatshipsDryDockStats.HandlingBar, "0", "%");
            SetFirepower(now, preview);
            SetStat(3, now.HullStrength, preview.HullStrength, BoatshipsDryDockStats.HullBar, "0.00", "", "×");
            SetStat(4, now.ConditionPercent, preview.ConditionPercent, 100f, "0", flooded && preview.ConditionPercent < 99.5f ? "% · leaking" : "%");
            SetStat(5, now.Hold, preview.Hold, BoatshipsDryDockStats.HoldBar, "0", "");
            SetStat(6, now.Berths, preview.Berths, BoatshipsDryDockStats.BerthsBar, "0", "");
        }

        public void Toast(string message, bool good)
        {
            if (string.IsNullOrEmpty(message)) return;
            toastText.text = message;
            toastStripe.color = good ? Gain : Loss;
            toast.alpha = 1f;
            toastUntil = Time.unscaledTime + 3.2f;
        }

        public void ShowConfirm(string question, string text)
        {
            confirmTitle.text = question;
            confirmText.text = text;
            confirm.SetActive(true);
            confirm.transform.SetAsLastSibling();
        }

        public void HideConfirm() { if (confirm != null) confirm.SetActive(false); }

        // ───────────────────────────── Frame ─────────────────────────────

        private void Update()
        {
            if (!Visible) return;
            float dt = Time.unscaledDeltaTime;
            if (listSlide < 1f)
            {
                listSlide = Mathf.Min(1f, listSlide + dt * 6f);
                float eased = 1f - (1f - listSlide) * (1f - listSlide);
                listGroup.alpha = eased;
                list.anchoredPosition = new Vector2(-36f * (1f - eased), -92f);
            }
            if (Mathf.Abs(tabMarkerX - tabMarkerTarget) > 0.1f)
            {
                tabMarkerX = Mathf.Lerp(tabMarkerX, tabMarkerTarget, 1f - Mathf.Exp(-14f * dt));
                tabMarker.anchoredPosition = new Vector2(tabMarkerX, -2f);
            }
            float k = 1f - Mathf.Exp(-10f * dt);
            foreach (StatView stat in stats)
            {
                if (Mathf.Abs(stat.Shown - stat.Target) < 0.0005f && Mathf.Abs(stat.ShownPreview - stat.TargetPreview) < 0.0005f) continue;
                stat.Shown = Mathf.Lerp(stat.Shown, stat.Target, k);
                stat.ShownPreview = Mathf.Lerp(stat.ShownPreview, stat.TargetPreview, k);
                LayoutBar(stat);
            }
            if (toast.alpha > 0f && Time.unscaledTime > toastUntil) toast.alpha = Mathf.Max(0f, toast.alpha - dt * 2.5f);
        }

        // ───────────────────────────── Helpers ─────────────────────────────

        private void Fill(RowView row, int index)
        {
            bool used = index < rowData.Count;
            row.Rect.gameObject.SetActive(used);
            if (!used) return;
            DryDockRow data = rowData[index];
            bool on = index == selected;
            row.Background.color = on ? new Color(BoatshipsUI.Selected.r, BoatshipsUI.Selected.g, BoatshipsUI.Selected.b, 0.92f) : RowFill;
            row.Marker.enabled = on;
            row.Title.text = data.Title;
            row.Title.color = data.Tone == DryDockTone.Locked && !on ? BoatshipsUI.Muted : on ? BoatshipsUI.Title : BoatshipsUI.TextColor;
            row.Subtitle.text = data.Subtitle ?? "";
            row.Subtitle.color = on ? BoatshipsUI.TextColor : BoatshipsUI.Muted;
            row.Right.text = data.Right ?? "";
            row.Right.color = data.Tone == DryDockTone.Owned ? Gain : data.Tone == DryDockTone.Short ? Loss :
                data.Tone == DryDockTone.Locked ? BoatshipsUI.Muted : on ? BoatshipsUI.Title : BoatshipsUI.Accent;
            // Without a price the names use the row's whole width; without a second line they sit in the middle.
            float width = string.IsNullOrEmpty(data.Right) ? FullWidth : TitleWidth;
            row.Title.rectTransform.sizeDelta = new Vector2(width, 30f);
            row.Subtitle.rectTransform.sizeDelta = new Vector2(width, 22f);
            row.Title.rectTransform.anchoredPosition = new Vector2(72f, string.IsNullOrEmpty(data.Subtitle) ? -(RowHeight - 6f - 30f) * 0.5f : -4f);
            ClearIcon(row.Icon);
            if (data.HasSwatch) Swatch(row.Icon, data.Swatch);
            else DrawIcon(row.Icon, data.Icon, on ? BoatshipsUI.Title : BoatshipsUI.TextColor);
        }

        private void SetFirepower(DryDockStats now, DryDockStats preview)
        {
            StatView stat = stats[2];
            float value = now.Firepower, next = preview.Firepower;
            stat.Target = Mathf.Clamp01(value / BoatshipsDryDockStats.FirepowerBar);
            stat.TargetPreview = Mathf.Clamp01(next / BoatshipsDryDockStats.FirepowerBar);
            if (Mathf.Approximately(stat.LastNow, value) && Mathf.Approximately(stat.LastPreview, next)) return;
            stat.LastNow = value; stat.LastPreview = next;
            string shown = now.Guns + (now.Guns == 1 ? " gun ×" : " guns ×") + now.GunDamage.ToString("0.0#");
            if (Mathf.Approximately(value, next)) { stat.Value.text = shown; stat.Value.color = BoatshipsUI.TextColor; return; }
            stat.Value.text = shown + "  →  " + preview.Guns + " ×" + preview.GunDamage.ToString("0.0#");
            stat.Value.color = next > value ? Gain : Loss;
        }

        private void SetStat(int index, float value, float next, float full, string format, string suffix, string prefix = "")
        {
            StatView stat = stats[index];
            stat.Target = Mathf.Clamp01(value / full);
            stat.TargetPreview = Mathf.Clamp01(next / full);
            if (Mathf.Approximately(stat.LastNow, value) && Mathf.Approximately(stat.LastPreview, next)) return;
            stat.LastNow = value; stat.LastPreview = next;
            string shown = prefix + value.ToString(format) + suffix;
            if (value.ToString(format) == next.ToString(format))
            {
                stat.Value.text = shown;
                stat.Value.color = BoatshipsUI.TextColor;
                return;
            }
            stat.Value.text = shown + "  →  " + prefix + next.ToString(format) + suffix;
            stat.Value.color = next > value ? Gain : Loss;
        }

        private static void LayoutBar(StatView stat)
        {
            float low = Mathf.Min(stat.Shown, stat.ShownPreview), high = Mathf.Max(stat.Shown, stat.ShownPreview);
            stat.Fill.anchorMax = new Vector2(low, 1f);
            bool gaining = stat.ShownPreview > stat.Shown;
            stat.GainBar.anchorMin = new Vector2(low, 0f);
            stat.GainBar.anchorMax = new Vector2(gaining ? high : low, 1f);
            stat.LossBar.anchorMin = new Vector2(low, 0f);
            stat.LossBar.anchorMax = new Vector2(gaining ? low : high, 1f);
        }

        private static float PanelHeight(int rows) => ListTop + rows * RowHeight + DetailsHeight;

        /// <summary>A thin dark mark across a stat bar at a quarter of its length.</summary>
        private static void Notch(RectTransform bar, float at)
        {
            Image image = BoatshipsUI.Image("Notch", bar, new Color(0f, 0f, 0f, 0.35f));
            image.raycastTarget = false;
            RectTransform rect = image.rectTransform;
            rect.anchorMin = new Vector2(at, 0f); rect.anchorMax = new Vector2(at, 1f);
            rect.sizeDelta = new Vector2(2f, 0f);
            rect.anchoredPosition = Vector2.zero;
        }

        private static RectTransform Segment(RectTransform bar, Color color)
        {
            Image image = BoatshipsUI.Image("Segment", bar, color);
            image.raycastTarget = false;
            RectTransform rect = image.rectTransform;
            rect.anchorMin = Vector2.zero; rect.anchorMax = new Vector2(0f, 1f);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        /// <summary>Shrinks a label's type (down to <paramref name="smallest"/>) until its text fits its box.</summary>
        private static void Fit(Text text, int smallest)
        {
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = smallest;
            text.resizeTextMaxSize = text.fontSize;
        }

        private static Text PurseText(Transform parent, float x, float width, int size, Color color)
        {
            Text text = BoatshipsUI.Label("", parent, size);
            text.color = color;
            text.fontStyle = size >= 26 ? FontStyle.Bold : FontStyle.Normal;
            BoatshipsUI.Place(text.rectTransform, new Vector2(0f, 0.5f), new Vector2(x, 0f), new Vector2(width, 40f));
            return text;
        }

        private static void DropShadow(Text text) => text.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(2f, -2f);

        private static void Swatch(RectTransform box, Color color)
        {
            Bit(box, Vector2.zero, new Vector2(36f, 36f), BoatshipsUI.Border).sprite = BoatshipsUI.Circle;
            Bit(box, Vector2.zero, new Vector2(31f, 31f), color).sprite = BoatshipsUI.Circle;
            Bit(box, new Vector2(-5f, 6f), new Vector2(9f, 6f), new Color(1f, 1f, 1f, 0.28f)).sprite = BoatshipsUI.Circle;
        }

        private static void ClearIcon(RectTransform box)
        {
            for (int i = box.childCount - 1; i >= 0; i--) Destroy(box.GetChild(i).gameObject);
        }

        /// <summary>Small flat icons in a 40×40 box, built like the ships themselves: from blocks. Sloped edges
        /// (sails, roofs) are stepped, which keeps the voxel look.</summary>
        private static void DrawIcon(RectTransform box, DryDockIcon icon, Color color)
        {
            Color faint = new Color(color.r, color.g, color.b, 0.45f);
            Color hole = new Color(0f, 0f, 0f, 0.6f);
            switch (icon)
            {
                case DryDockIcon.Hull:
                    Steps(box, new Vector2(0f, -8f), 34f, 14f, 3, color, 0.55f, 1f, false);
                    Bit(box, new Vector2(0f, 1f), new Vector2(34f, 3f), color);
                    break;
                case DryDockIcon.Ship:
                    Steps(box, new Vector2(0f, -12f), 34f, 10f, 2, color, 0.6f, 1f, false);
                    Bit(box, new Vector2(-2f, 2f), new Vector2(3f, 26f), color);
                    Steps(box, new Vector2(6f, 6f), 14f, 18f, 4, color, 1f, 0.25f, true);
                    break;
                case DryDockIcon.Sail:
                    Bit(box, new Vector2(-11f, 0f), new Vector2(3f, 36f), color);
                    Steps(box, new Vector2(1f, 0f), 22f, 30f, 5, color, 1f, 0.2f, true);
                    break;
                case DryDockIcon.Flag:
                    Bit(box, new Vector2(-10f, -1f), new Vector2(3f, 34f), color);
                    Bit(box, new Vector2(2f, 8f), new Vector2(20f, 13f), color);
                    Bit(box, new Vector2(5f, 8f), new Vector2(6f, 13f), new Color(0f, 0f, 0f, 0.3f));
                    break;
                case DryDockIcon.Cannon:
                    Bit(box, new Vector2(4f, 4f), new Vector2(30f, 9f), color, 14f);
                    Bit(box, new Vector2(-3f, -5f), new Vector2(18f, 6f), color);
                    Bit(box, new Vector2(-5f, -9f), new Vector2(13f, 13f), color).sprite = BoatshipsUI.Circle;
                    break;
                case DryDockIcon.Empty:
                    Bit(box, new Vector2(0f, 12f), new Vector2(26f, 3f), faint);
                    Bit(box, new Vector2(0f, -12f), new Vector2(26f, 3f), faint);
                    Bit(box, new Vector2(-12f, 0f), new Vector2(3f, 26f), faint);
                    Bit(box, new Vector2(12f, 0f), new Vector2(3f, 26f), faint);
                    break;
                case DryDockIcon.Crate:
                    Bit(box, Vector2.zero, new Vector2(28f, 28f), color);
                    Bit(box, Vector2.zero, new Vector2(36f, 3f), hole, 45f);
                    Bit(box, Vector2.zero, new Vector2(36f, 3f), hole, -45f);
                    break;
                case DryDockIcon.Plating:
                    Bit(box, Vector2.zero, new Vector2(30f, 24f), color);
                    for (int i = 0; i < 4; i++)
                        Bit(box, new Vector2(i % 2 == 0 ? -10f : 10f, i < 2 ? 7f : -7f), new Vector2(5f, 5f), hole).sprite = BoatshipsUI.Circle;
                    break;
                case DryDockIcon.Cabin:
                    Bit(box, new Vector2(0f, -7f), new Vector2(24f, 18f), color);
                    Steps(box, new Vector2(0f, 8f), 32f, 12f, 3, color, 1f, 0.3f, false);
                    Bit(box, new Vector2(0f, -11f), new Vector2(6f, 10f), hole);
                    break;
                case DryDockIcon.Timbers:
                    for (int i = -1; i <= 1; i++) Bit(box, new Vector2(i * 2f, i * 9f), new Vector2(30f, 6f), color);
                    break;
                case DryDockIcon.Gunnery:
                    Bit(box, new Vector2(0f, 3f), new Vector2(32f, 6f), color, 35f);
                    Bit(box, new Vector2(0f, 3f), new Vector2(32f, 6f), color, -35f);
                    Bit(box, new Vector2(0f, -12f), new Vector2(10f, 10f), color).sprite = BoatshipsUI.Circle;
                    break;
                case DryDockIcon.Rigging:
                case DryDockIcon.Mast:
                    Bit(box, Vector2.zero, new Vector2(3f, 36f), color);
                    Bit(box, new Vector2(0f, 11f), new Vector2(28f, 3f), color);
                    Bit(box, new Vector2(0f, -1f), new Vector2(22f, 3f), color);
                    Bit(box, new Vector2(-6f, 5f), new Vector2(9f, 9f), faint);
                    Bit(box, new Vector2(6f, 5f), new Vector2(9f, 9f), faint);
                    break;
                case DryDockIcon.Repair:
                    Bit(box, new Vector2(-3f, -4f), new Vector2(5f, 28f), color, -40f);
                    Bit(box, new Vector2(6f, 8f), new Vector2(20f, 9f), color, -40f);
                    break;
                case DryDockIcon.Brush:
                    Bit(box, new Vector2(-6f, -6f), new Vector2(5f, 24f), color, 35f);
                    Bit(box, new Vector2(5f, 8f), new Vector2(13f, 13f), color, 35f);
                    break;
                case DryDockIcon.Chevrons:
                    Tri(box, new Vector2(0f, 7f), new Vector2(24f, 14f), color, 0f);
                    Tri(box, new Vector2(0f, -7f), new Vector2(24f, 14f), faint, 0f);
                    break;
            }
        }

        /// <summary>A sloped shape drawn as stacked bars, <paramref name="bottom"/> and <paramref name="top"/> being the
        /// widths of its foot and head as fractions of <paramref name="width"/>: a hull (narrow below), a roof (narrow
        /// above), or a sail when <paramref name="leftAligned"/> (its luff straight up the mast).</summary>
        private static void Steps(RectTransform box, Vector2 centre, float width, float height, int count, Color color,
            float bottom, float top, bool leftAligned)
        {
            float bar = height / count;
            for (int i = 0; i < count; i++)
            {
                float w = Mathf.Max(bar, width * Mathf.Lerp(bottom, top, (i + 0.5f) / count));
                float y = centre.y - height * 0.5f + bar * (i + 0.5f);
                float x = leftAligned ? centre.x - width * 0.5f + w * 0.5f : centre.x;
                Bit(box, new Vector2(x, y), new Vector2(w, bar + 0.5f), color);
            }
        }

        private static void Tri(RectTransform box, Vector2 at, Vector2 size, Color color, float rotation) =>
            Bit(box, at, size, color, rotation).sprite = BoatshipsUI.Triangle;

        private static Image Bit(RectTransform parent, Vector2 at, Vector2 size, Color color, float rotation = 0f)
        {
            Image image = BoatshipsUI.Image("Bit", parent, color);
            image.raycastTarget = false;
            BoatshipsUI.Place(image.rectTransform, new Vector2(0.5f, 0.5f), at, size);
            if (rotation != 0f) image.rectTransform.localRotation = Quaternion.Euler(0f, 0f, rotation);
            return image;
        }

        private void MakeFadeSprite()
        {
            const int height = 32;
            fadeTexture = new Texture2D(1, height, TextureFormat.RGBA32, false)
                { name = "Dry Dock Shade", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var pixels = new Color32[height];
            for (int y = 0; y < height; y++) pixels[y] = new Color32(0, 0, 0, (byte)(Mathf.SmoothStep(0f, 1f, y / (height - 1f)) * 215f));
            fadeTexture.SetPixels32(pixels);
            fadeTexture.Apply(false, true);
            fade = Sprite.Create(fadeTexture, new Rect(0f, 0f, 1f, height), new Vector2(0.5f, 0.5f), 100f);
        }

        private void OnDestroy()
        {
            if (fade != null) Destroy(fade);
            if (fadeTexture != null) Destroy(fadeTexture);
        }
    }
}
