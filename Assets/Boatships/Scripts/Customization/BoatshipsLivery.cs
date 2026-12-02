using UnityEngine;

namespace Boatships
{
    /// <summary>A flagship's colours: her sails, her flag and, once painted at a dry dock, her hull planking.</summary>
    public struct ShipLivery
    {
        public Color Sail;
        public Color Flag;
        /// <summary>False shows the bare timber she was built with.</summary>
        public bool HullPainted;
        public Color Hull;

        public ShipLivery(Color sail, Color flag, bool hullPainted, Color hull)
        {
            Sail = sail; Flag = flag; HullPainted = hullPainted; Hull = hull;
        }
    }

    /// <summary>A named colour in the paint shop.</summary>
    public readonly struct LiveryColor
    {
        public readonly string Name;
        public readonly Color Color;

        public LiveryColor(string name, Color color) { Name = name; Color = color; }
    }

    /// <summary>The dry dock's paint shop: period hull paints, sailcloths and flag dyes, and what each job costs.
    /// The sailcloths and dyes are also the colours offered when a captain is created.</summary>
    public static class BoatshipsLivery
    {
        public const int HullPaintPrice = 60, SailclothPrice = 40, FlagDyePrice = 15;

        /// <summary>The first entry strips the paint back to bare timber (its colour is only the swatch's).</summary>
        public static readonly LiveryColor[] HullPaints =
        {
            new LiveryColor("Bare timber", new Color(0.55f, 0.37f, 0.21f)),
            new LiveryColor("Pine tar black", new Color(0.13f, 0.12f, 0.11f)),
            new LiveryColor("Admiralty blue", new Color(0.15f, 0.22f, 0.38f)),
            new LiveryColor("Yellow ochre", new Color(0.8f, 0.6f, 0.24f)),
            new LiveryColor("Oxblood red", new Color(0.46f, 0.13f, 0.1f)),
            new LiveryColor("Sea green", new Color(0.2f, 0.4f, 0.33f)),
            new LiveryColor("Whitewash", new Color(0.86f, 0.84f, 0.78f)),
            new LiveryColor("Driftwood grey", new Color(0.46f, 0.45f, 0.43f))
        };

        public static readonly LiveryColor[] Sailcloths =
        {
            new LiveryColor("Natural canvas", new Color(0.95f, 0.9f, 0.72f)),
            new LiveryColor("Bleached white", new Color(0.97f, 0.97f, 0.97f)),
            new LiveryColor("Crimson", new Color(0.7f, 0.12f, 0.12f)),
            new LiveryColor("Navy", new Color(0.15f, 0.22f, 0.45f)),
            new LiveryColor("Raven black", new Color(0.14f, 0.14f, 0.15f)),
            new LiveryColor("Forest green", new Color(0.2f, 0.45f, 0.3f))
        };

        public static readonly LiveryColor[] FlagDyes =
        {
            new LiveryColor("Gold", new Color(0.95f, 0.75f, 0.2f)),
            new LiveryColor("Scarlet", new Color(0.85f, 0.15f, 0.15f)),
            new LiveryColor("Royal blue", new Color(0.2f, 0.42f, 0.95f)),
            new LiveryColor("Black", new Color(0.1f, 0.1f, 0.1f)),
            new LiveryColor("White", new Color(0.97f, 0.97f, 0.97f)),
            new LiveryColor("Purple", new Color(0.55f, 0.25f, 0.65f))
        };

        /// <summary>The colours of a palette, in order.</summary>
        public static Color[] Colors(LiveryColor[] palette)
        {
            var colors = new Color[palette.Length];
            for (int i = 0; i < palette.Length; i++) colors[i] = palette[i].Color;
            return colors;
        }

        /// <summary>Index of the palette colour nearest to <paramref name="color"/>, so a livery chosen before
        /// the palette existed still shows as one of its swatches.</summary>
        public static int Nearest(LiveryColor[] palette, Color color)
        {
            int best = 0;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < palette.Length; i++)
            {
                Color c = palette[i].Color;
                float distance = (c.r - color.r) * (c.r - color.r) + (c.g - color.g) * (c.g - color.g) + (c.b - color.b) * (c.b - color.b);
                if (distance >= bestDistance) continue;
                bestDistance = distance;
                best = i;
            }
            return best;
        }
    }
}
