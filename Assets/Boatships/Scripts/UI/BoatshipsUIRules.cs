using UnityEngine;

namespace Boatships
{
    /// <summary>The measurable UI rules every screen must meet (AGENTS.md, "UI and UX"), shared by the UI kit, the
    /// editor's UI audit and the tests. Sizes are reference pixels at 1920×1080. Contrast follows WCAG 2.2 level AA.</summary>
    public static class BoatshipsUIRules
    {
        /// <summary>Smallest text, anywhere.</summary>
        public const int MinFontSize = 16;
        /// <summary>Smallest width and height of anything clickable.</summary>
        public const float MinTargetSize = 40f;
        /// <summary>Body text against the surface behind it.</summary>
        public const float MinContrast = 4.5f;
        /// <summary>Large text (see <see cref="LargeFontSize"/>) against the surface behind it.</summary>
        public const float MinLargeContrast = 3f;
        /// <summary>WCAG "large": 18 pt (24 px), or 14 pt (19 px) when bold.</summary>
        public const int LargeFontSize = 24;
        public const int LargeBoldFontSize = 19;
        /// <summary>Longest a UI transition may take, in seconds.</summary>
        public const float MaxTransitionSeconds = 0.4f;

        /// <summary>WCAG relative luminance of an sRGB colour (alpha ignored).</summary>
        public static float Luminance(Color color) =>
            0.2126f * Linear(color.r) + 0.7152f * Linear(color.g) + 0.0722f * Linear(color.b);

        /// <summary>WCAG contrast ratio of two opaque colours: 1 (none) to 21 (black on white).</summary>
        public static float Contrast(Color a, Color b)
        {
            float first = Luminance(a), second = Luminance(b);
            return (Mathf.Max(first, second) + 0.05f) / (Mathf.Min(first, second) + 0.05f);
        }

        /// <summary>The contrast a piece of text needs, from its size and weight.</summary>
        public static float RequiredContrast(int fontSize, bool bold) =>
            fontSize >= LargeFontSize || (bold && fontSize >= LargeBoldFontSize) ? MinLargeContrast : MinContrast;

        private static float Linear(float channel)
        {
            channel = Mathf.Clamp01(channel);
            return channel <= 0.04045f ? channel / 12.92f : Mathf.Pow((channel + 0.055f) / 1.055f, 2.4f);
        }
    }
}
