using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Boatships
{
    /// <summary>The game's UI kit: a pirate look in flat low-poly. Panels are tarred planks with cut corners and brass
    /// trim, story text sits on parchment, chosen options glow sea-teal and main actions are brass. Every screen builds
    /// from these colours, fonts, sprites and factories; the rules for using them are in AGENTS.md (UI and UX).</summary>
    internal static class BoatshipsUI
    {
        public const int MinFontSize = BoatshipsUIRules.MinFontSize;
        public const float MinTargetHeight = BoatshipsUIRules.MinTargetSize;
        private const string TrimName = "Trim";

        private static Font font;
        private static Font headingFont;
        private static readonly string[] HeadingFontNames =
            { "Georgia", "Palatino Linotype", "Book Antiqua", "Constantia", "Cambria", "Noto Serif", "Droid Serif", "Times New Roman" };

        // Night sea, tarred wood, brass and parchment. Text colours keep 4.5:1 contrast on the surfaces they are used on.
        public static readonly Color Background = new Color(0.035f, 0.09f, 0.11f, 1f);
        /// <summary>Full-screen shade behind a modal card.</summary>
        public static readonly Color Dim = new Color(0.02f, 0.035f, 0.045f, 0.76f);
        public static readonly Color Panel = new Color(0.16f, 0.105f, 0.07f, 0.97f);
        public static readonly Color PanelLight = new Color(0.23f, 0.155f, 0.1f, 0.95f);
        public static readonly Color ButtonColor = new Color(0.36f, 0.23f, 0.13f);
        /// <summary>The chosen option or open tab.</summary>
        public static readonly Color Selected = new Color(0.1f, 0.36f, 0.38f);
        /// <summary>The main action of a screen (with <see cref="Ink"/> text).</summary>
        public static readonly Color Accent = new Color(0.85f, 0.63f, 0.24f);
        public static readonly Color Danger = new Color(0.62f, 0.15f, 0.12f);
        public static readonly Color Border = new Color(0.8f, 0.6f, 0.27f, 1f);
        public static readonly Color Ink = new Color(0.13f, 0.08f, 0.04f);
        public static readonly Color Title = new Color(0.98f, 0.84f, 0.5f);
        public static readonly Color TextColor = new Color(0.95f, 0.9f, 0.78f);
        public static readonly Color Muted = new Color(0.78f, 0.69f, 0.54f);
        /// <summary>Story text surfaces (with <see cref="Ink"/> text).</summary>
        public static readonly Color Parchment = new Color(0.91f, 0.84f, 0.68f, 1f);
        /// <summary>Muted ink on parchment.</summary>
        public static readonly Color FadedInk = new Color(0.36f, 0.25f, 0.14f);
        /// <summary>Rich-text warning colour that stays readable on parchment.</summary>
        public const string WarningOnParchmentHex = "#9C2A22";

        /// <summary>Optional click feedback (wired to the mobile presentation's click sound).</summary>
        public static Action ClickSound;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            // Domain reload may be off: forget the last play session's fonts and its click handler.
            font = null; headingFont = null; ClickSound = null;
        }

        /// <summary>Body text.</summary>
        public static Font Font => font != null ? font : (font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));

        /// <summary>A serif face for titles and buttons, taken from the fonts the device has; the body font if it has none.</summary>
        public static Font HeadingFont => headingFont != null ? headingFont : (headingFont = LoadHeadingFont());

        private static Font LoadHeadingFont()
        {
            try
            {
                string[] installed = Font.GetOSInstalledFontNames();
                foreach (string wanted in HeadingFontNames)
                    if (Array.IndexOf(installed, wanted) >= 0) return Font.CreateDynamicFontFromOSFont(wanted, 32);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("Boatships could not list the system fonts; headings use the body font. " + ex.Message);
            }
            return Font;
        }

        // ───────────────────────────── Canvases and layout ─────────────────────────────

        public static Canvas CreateCanvas(string name, int sortingOrder, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster));
            if (parent != null) go.transform.SetParent(parent, false);
            Canvas canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            CanvasScaler scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            return canvas;
        }

        public static RectTransform SafeArea(Canvas canvas)
        {
            RectTransform safe = Rect("Safe Area", canvas.transform);
            safe.gameObject.AddComponent<BoatshipsSafeArea>();
            Stretch(safe);
            return safe;
        }

        public static RectTransform Rect(string name, Transform parent, params Type[] components)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            foreach (Type component in components) go.AddComponent(component);
            return go.GetComponent<RectTransform>();
        }

        public static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        public static void Anchor(RectTransform rect, float xMin, float yMin, float xMax, float yMax)
        {
            rect.anchorMin = new Vector2(xMin, yMin); rect.anchorMax = new Vector2(xMax, yMax);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        /// <summary>Anchors and pivots a rect at the same normalized point, then offsets and sizes it.</summary>
        public static void Place(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = anchor;
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
        }

        public static VerticalLayoutGroup Column(RectTransform rect, float spacing, int padding)
        {
            VerticalLayoutGroup column = rect.gameObject.AddComponent<VerticalLayoutGroup>();
            column.spacing = spacing;
            column.padding = new RectOffset(padding, padding, padding, padding);
            column.childControlHeight = true; column.childControlWidth = true;
            column.childForceExpandHeight = false; column.childForceExpandWidth = true;
            return column;
        }

        /// <summary>A horizontal row of exactly the given height. It never grows into a column's leftover space (its
        /// children stretch to its height, which would otherwise make the row flexible), and its own maximum stops
        /// uGUI 2.6 from clamping it to a child it does not size (such as a row of fixed-size icons).</summary>
        public static HorizontalLayoutGroup Row(Transform parent, float height, float spacing)
        {
            RectTransform rect = Rect("Row", parent, typeof(LayoutElement));
            LayoutElement size = rect.GetComponent<LayoutElement>();
            size.preferredHeight = height;
            size.maxHeight = height;
            size.flexibleHeight = 0f;
            HorizontalLayoutGroup row = rect.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.spacing = spacing;
            row.childControlHeight = true; row.childControlWidth = true;
            row.childForceExpandHeight = true; row.childForceExpandWidth = true;
            return row;
        }

        // ───────────────────────────── Images and panels ─────────────────────────────

        public static Image Image(string name, Transform parent, Color color)
        {
            Image image = Rect(name, parent, typeof(Image)).GetComponent<Image>();
            image.color = color;
            return image;
        }

        /// <summary>Gives an image the cut-corner plank shape (if it has no sprite of its own) and a brass trim.
        /// <paramref name="width"/> 2 or more is a panel (heavier trim with corner rivets); less is a button.</summary>
        public static void Frame(GameObject target, float width)
        {
            Image face = target.GetComponent<Image>();
            if (face != null && face.sprite == null) UsePlank(face);
            AddTrim(target, width >= 2f ? BoatshipsUISprites.PanelTrim : BoatshipsUISprites.Trim, Border);
        }

        /// <summary>A framed dark panel anchored at a screen corner/edge, sized in reference (1920x1080) units.</summary>
        public static Image FramedPanel(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size)
        {
            Image image = Image(name, parent, Panel);
            Frame(image.gameObject, 2f);
            Place(image.rectTransform, anchor, position, size);
            return image;
        }

        /// <summary>A parchment sheet for story text: write on it in <see cref="Ink"/>.</summary>
        public static Image ParchmentPanel(string name, Transform parent)
        {
            Image sheet = Image(name, parent, Parchment);
            UsePlank(sheet);
            AddTrim(sheet.gameObject, BoatshipsUISprites.Trim, new Color(0.5f, 0.34f, 0.17f));
            return sheet;
        }

        /// <summary>The faceted twilight-sea backdrop, stretched over a full-screen parent.</summary>
        public static RawImage Backdrop(Transform parent)
        {
            RawImage backdrop = Rect("Backdrop", parent, typeof(RawImage)).GetComponent<RawImage>();
            backdrop.texture = BoatshipsUISprites.Backdrop;
            backdrop.raycastTarget = false;
            Stretch(backdrop.rectTransform);
            backdrop.transform.SetAsFirstSibling();
            return backdrop;
        }

        /// <summary>A brass rule with a gem in the middle, used under titles. Lives in a vertical layout.</summary>
        public static RectTransform Divider(Transform parent, float width = 360f)
        {
            RectTransform divider = Rect("Divider", parent, typeof(LayoutElement));
            divider.GetComponent<LayoutElement>().preferredHeight = 16f;
            Image line = Image("Line", divider, Border);
            line.raycastTarget = false;
            line.rectTransform.anchorMin = new Vector2(0.5f, 0.5f); line.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            line.rectTransform.sizeDelta = new Vector2(width, 2f);
            Image gem = Image("Gem", divider, Border);
            gem.sprite = BoatshipsUISprites.Diamond; gem.raycastTarget = false;
            gem.rectTransform.anchorMin = gem.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            gem.rectTransform.sizeDelta = new Vector2(16f, 16f);
            return divider;
        }

        /// <summary>A small low-poly sloop (hull, mast, sail, flag) in the given colours, centred in its parent.</summary>
        public static RectTransform ShipEmblem(Transform parent, Vector2 size, Color sail, Color flag, out Image sailImage, out Image flagImage)
        {
            RectTransform emblem = Rect("Ship Emblem", parent);
            emblem.anchorMin = emblem.anchorMax = new Vector2(0.5f, 0.5f);
            emblem.sizeDelta = size;
            Part(emblem, "Mast", null, new Color(0.3f, 0.19f, 0.1f), 0.485f, 0.3f, 0.515f, 0.97f);
            sailImage = Part(emblem, "Sail", BoatshipsUISprites.Plank, sail, 0.25f, 0.4f, 0.75f, 0.85f);
            flagImage = Part(emblem, "Flag", BoatshipsUISprites.Pennant, flag, 0.51f, 0.84f, 0.75f, 1f);
            Part(emblem, "Hull", BoatshipsUISprites.Hull, new Color(0.36f, 0.22f, 0.12f), 0.02f, 0f, 0.98f, 0.45f);
            return emblem;
        }

        private static Image Part(RectTransform parent, string name, Sprite sprite, Color color, float xMin, float yMin, float xMax, float yMax)
        {
            Image part = Image(name, parent, color);
            part.sprite = sprite;
            if (sprite == BoatshipsUISprites.Plank) part.type = UnityEngine.UI.Image.Type.Sliced;
            part.raycastTarget = false;
            Anchor(part.rectTransform, xMin, yMin, xMax, yMax);
            return part;
        }

        private static void UsePlank(Image image)
        {
            image.sprite = BoatshipsUISprites.Plank;
            image.type = UnityEngine.UI.Image.Type.Sliced;
        }

        private static void AddTrim(GameObject target, Sprite sprite, Color color)
        {
            Transform existing = target.transform.Find(TrimName);
            Image trim = existing != null ? existing.GetComponent<Image>() : null;
            if (trim == null)
            {
                trim = Image(TrimName, target.transform, color);
                trim.raycastTarget = false;
                Stretch(trim.rectTransform);
                // Decoration only: layout groups on the target must not treat it as content.
                trim.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            }
            trim.color = color;
            trim.sprite = sprite;
            trim.type = UnityEngine.UI.Image.Type.Sliced;
            trim.transform.SetAsFirstSibling();
        }

        /// <summary>The trim ring of a framed image or styled button, or null.</summary>
        public static Image TrimOf(Component target)
        {
            Transform trim = target != null ? target.transform.Find(TrimName) : null;
            return trim != null ? trim.GetComponent<Image>() : null;
        }

        // ───────────────────────────── Text ─────────────────────────────

        public static Text Label(string text, Transform parent, int size, TextAnchor alignment = TextAnchor.MiddleLeft)
        {
            Text label = Rect("Label", parent, typeof(Text)).GetComponent<Text>();
            label.font = Font; label.fontSize = Mathf.Max(size, MinFontSize); label.color = TextColor;
            label.text = text; label.alignment = alignment; label.raycastTarget = false;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            return label;
        }

        public static Text FixedLabel(string text, Transform parent, int size, float height, TextAnchor alignment = TextAnchor.MiddleLeft)
        {
            Text label = Label(text, parent, size, alignment);
            label.gameObject.AddComponent<LayoutElement>().preferredHeight = height;
            return label;
        }

        /// <summary>A gold serif title with a dark drop shadow, readable over panels and the 3D world alike.</summary>
        public static Text Heading(string text, Transform parent, int size, TextAnchor alignment = TextAnchor.MiddleCenter)
        {
            Text heading = Label(text, parent, size, alignment);
            heading.font = HeadingFont;
            heading.color = Title;
            Shadow shadow = heading.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.6f);
            shadow.effectDistance = new Vector2(2f, -2f);
            return heading;
        }

        // ───────────────────────────── Buttons ─────────────────────────────

        public static Button Button(string title, Transform parent, Action action, float height = 58f, int size = 22)
        {
            RectTransform rect = Rect(title, parent, typeof(Image), typeof(Button), typeof(LayoutElement));
            rect.GetComponent<LayoutElement>().preferredHeight = Mathf.Max(height, MinTargetHeight);
            Image image = rect.GetComponent<Image>();
            image.color = ButtonColor;
            Button button = rect.GetComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(() => { ClickSound?.Invoke(); action?.Invoke(); });
            Text label = Label(title, rect, size, TextAnchor.MiddleCenter);
            Stretch(label.rectTransform);
            label.rectTransform.offsetMin = new Vector2(10f, 2f);
            label.rectTransform.offsetMax = new Vector2(-10f, -2f);
            StyleButton(button);
            return button;
        }

        /// <summary>Plank face, brass trim, serif label, hover/press feedback and a muted disabled state, applied to
        /// every button (scene-built ones included). A button already styled keeps its colour unless one is given.</summary>
        public static void StyleButton(Button button, Color? fill = null)
        {
            if (button == null) return;
            Image image = button.targetGraphic as Image;
            if (image == null) image = button.GetComponent<Image>();
            if (image != null)
            {
                if (!BoatshipsUISprites.IsKit(image.sprite))
                {
                    if (image.sprite == null) UsePlank(image);
                    image.color = ButtonColor;
                }
                if (fill.HasValue) image.color = fill.Value;
                AddTrim(image.gameObject, BoatshipsUISprites.Trim, Border);
            }
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            // Mild tints: hover is shown mostly by the trim and a small lift, so text contrast holds in every state.
            colors.highlightedColor = new Color(1.15f, 1.12f, 1.06f, 1f);
            colors.selectedColor = Color.white;
            colors.pressedColor = new Color(0.82f, 0.8f, 0.78f, 1f);
            colors.disabledColor = new Color(0.62f, 0.62f, 0.62f, 0.7f);
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.08f;
            button.colors = colors;
            Navigation navigation = button.navigation;
            navigation.mode = Navigation.Mode.None; // Keyboard keys are hotkeys, not menu navigation.
            button.navigation = navigation;
            foreach (Text text in button.GetComponentsInChildren<Text>(true))
            {
                if (text.color == Color.white) text.color = TextColor;
                if (text.font == null || text.font == Font) text.font = HeadingFont;
                // Serif faces run wider: shrink long labels rather than cut them off.
                text.resizeTextForBestFit = true;
                text.resizeTextMaxSize = Mathf.Max(text.fontSize, MinFontSize);
                text.resizeTextMinSize = Mathf.Max(MinFontSize, text.fontSize - 6);
            }
            if (button.GetComponent<BoatshipsButtonFeel>() == null) button.gameObject.AddComponent<BoatshipsButtonFeel>();
        }

        public static void SetButton(Button button, string title, bool interactable)
        {
            if (button == null) return;
            Text label = button.GetComponentInChildren<Text>(true);
            if (label != null) label.text = title;
            button.interactable = interactable;
        }

        /// <summary>True while a text field has keyboard focus, so hotkeys must not fire.</summary>
        public static bool Typing
        {
            get
            {
                UnityEngine.EventSystems.EventSystem events = UnityEngine.EventSystems.EventSystem.current;
                GameObject selected = events != null ? events.currentSelectedGameObject : null;
                InputField field = selected != null ? selected.GetComponent<InputField>() : null;
                return field != null && field.isFocused;
            }
        }

        // ───────────────────────────── Sprites ─────────────────────────────

        public static Sprite Circle => BoatshipsUISprites.Circle;

        /// <summary>Upward-pointing ship arrow.</summary>
        public static Sprite Triangle => BoatshipsUISprites.Triangle;

        public static Sprite Diamond => BoatshipsUISprites.Diamond;

        /// <summary>Fills a reusable list with the texts under a component, without allocating.</summary>
        public static void CollectTexts(Component root, List<Text> into)
        {
            into.Clear();
            root.GetComponentsInChildren(true, into);
        }
    }

    /// <summary>Keeps a full-screen RectTransform inside the device safe area.</summary>
    public sealed class BoatshipsSafeArea : MonoBehaviour
    {
        private Rect applied;
        private Vector2 screen;

        private void Update()
        {
            if (applied == Screen.safeArea && screen == new Vector2(Screen.width, Screen.height)) return;
            applied = Screen.safeArea;
            screen = new Vector2(Screen.width, Screen.height);
            if (Screen.width <= 0 || Screen.height <= 0) return;
            RectTransform rect = (RectTransform)transform;
            rect.anchorMin = new Vector2(applied.xMin / Screen.width, applied.yMin / Screen.height);
            rect.anchorMax = new Vector2(applied.xMax / Screen.width, applied.yMax / Screen.height);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
    }
}
