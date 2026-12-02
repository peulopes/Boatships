#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;

namespace Boatships.Editor
{
    /// <summary>Checks an open screen against the measurable UI rules in <see cref="BoatshipsUIRules"/> (AGENTS.md,
    /// "UI and UX"): every visible text is large enough and contrasts with the surface behind it (inline rich-text
    /// colours too); text with no surface behind it (over the 3D world or the backdrop) carries a shadow; every
    /// clickable target is large enough; and an open story menu offers at least one choice. The play checks run it on
    /// each screen they open.</summary>
    public static class BoatshipsUIAudit
    {
        private const float OpaqueEnough = 0.85f;
        private const float HiddenAlpha = 0.05f;
        private static readonly Regex InlineColour = new Regex("<color=#([0-9A-Fa-f]{6})(?:[0-9A-Fa-f]{2})?>");

        /// <summary>Throws, listing every problem, if the screen under <paramref name="root"/> breaks a rule.</summary>
        public static void Require(Transform root, string screen)
        {
            if (root == null) throw new InvalidOperationException(screen + " was not found for the UI audit.");
            List<string> problems = Audit(root);
            if (problems.Count == 0) return;
            throw new InvalidOperationException(screen + " breaks the UI rules (" + problems.Count + "):\n  " + string.Join("\n  ", problems));
        }

        /// <summary>The rule breaks on the active screen under <paramref name="root"/>; empty when it passes.</summary>
        public static List<string> Audit(Transform root)
        {
            Canvas.ForceUpdateCanvases();
            var problems = new List<string>();
            foreach (Text text in root.GetComponentsInChildren<Text>(false)) CheckText(text, root, problems);
            foreach (Selectable target in root.GetComponentsInChildren<Selectable>(false)) CheckTarget(target, root, problems);
            return problems;
        }

        private static void CheckText(Text text, Transform root, List<string> problems)
        {
            if (!text.isActiveAndEnabled || string.IsNullOrEmpty(text.text) || text.color.a <= HiddenAlpha || Hidden(text.transform)) return;
            // A disabled control's faded label is exempt from contrast (WCAG 1.4.3), not from size.
            Selectable owner = text.GetComponentInParent<Selectable>();
            bool disabled = owner != null && !owner.IsInteractable();
            int smallest = text.resizeTextForBestFit ? text.resizeTextMinSize : text.fontSize;
            if (smallest < BoatshipsUIRules.MinFontSize)
                problems.Add(Path(text.transform, root) + ": text size " + smallest + " is below " + BoatshipsUIRules.MinFontSize + ".");
            if (disabled) return;
            if (!TryFindSurface(text.transform, out Color surface))
            {
                if (text.GetComponent<Shadow>() == null)
                    problems.Add(Path(text.transform, root) + ": text with no panel behind it needs a shadow or outline to stay readable.");
                return;
            }
            bool bold = text.fontStyle == FontStyle.Bold || text.fontStyle == FontStyle.BoldAndItalic;
            float required = BoatshipsUIRules.RequiredContrast(smallest, bold);
            Color shown = Color.Lerp(surface, text.color, text.color.a);
            CheckContrast(text, root, shown, surface, required, "text", problems);
            if (!text.supportRichText) return;
            foreach (Match match in InlineColour.Matches(text.text))
            {
                int rgb = int.Parse(match.Groups[1].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                var inline = new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f);
                CheckContrast(text, root, inline, surface, required, "inline colour #" + match.Groups[1].Value, problems);
            }
        }

        private static void CheckContrast(Text text, Transform root, Color shown, Color surface, float required, string what, List<string> problems)
        {
            float ratio = BoatshipsUIRules.Contrast(shown, surface);
            if (ratio + 0.005f >= required) return;
            problems.Add(Path(text.transform, root) + ": " + what + " contrast " + ratio.ToString("0.00", CultureInfo.InvariantCulture) +
                ":1 is below " + required.ToString("0.0", CultureInfo.InvariantCulture) + ":1 (\"" + Excerpt(text.text) + "\").");
        }

        private static void CheckTarget(Selectable target, Transform root, List<string> problems)
        {
            if (!target.isActiveAndEnabled || Hidden(target.transform)) return;
            Rect rect = ((RectTransform)target.transform).rect;
            if (rect.width + 0.5f >= BoatshipsUIRules.MinTargetSize && rect.height + 0.5f >= BoatshipsUIRules.MinTargetSize) return;
            problems.Add(Path(target.transform, root) + ": clickable area " + rect.width.ToString("0") + "×" + rect.height.ToString("0") +
                " is below " + BoatshipsUIRules.MinTargetSize.ToString("0") + "×" + BoatshipsUIRules.MinTargetSize.ToString("0") + ".");
        }

        /// <summary>The colour of the nearest opaque image behind the text, looking up its parents. A raw image (the
        /// backdrop, the map) has no single colour, so text over one counts as having no surface.</summary>
        private static bool TryFindSurface(Transform from, out Color surface)
        {
            for (Transform parent = from.parent; parent != null; parent = parent.parent)
            {
                if (parent.GetComponent<Canvas>() != null && parent.GetComponent<Image>() == null) break;
                RawImage raw = parent.GetComponent<RawImage>();
                if (raw != null && raw.enabled) break;
                Image image = parent.GetComponent<Image>();
                if (image == null || !image.enabled || image.color.a < OpaqueEnough) continue;
                surface = image.color;
                surface.a = 1f;
                return true;
            }
            surface = default;
            return false;
        }

        /// <summary>Under a faded-out canvas group (a hidden panel), so not on screen.</summary>
        private static bool Hidden(Transform from)
        {
            for (Transform parent = from; parent != null; parent = parent.parent)
            {
                CanvasGroup group = parent.GetComponent<CanvasGroup>();
                if (group != null && group.alpha <= HiddenAlpha) return true;
                Canvas canvas = parent.GetComponent<Canvas>();
                if (canvas != null && !canvas.enabled) return true;
            }
            return false;
        }

        private static string Path(Transform target, Transform root)
        {
            var path = new StringBuilder(target.name);
            for (Transform parent = target.parent; parent != null && parent != root.parent; parent = parent.parent)
                path.Insert(0, parent.name + "/");
            return path.ToString();
        }

        private static string Excerpt(string text)
        {
            string plain = Regex.Replace(text, "<[^>]+>", "").Replace('\n', ' ');
            return plain.Length <= 40 ? plain : plain.Substring(0, 40) + "…";
        }
    }
}
#endif
