using UnityEngine;

namespace Boatships
{
    /// <summary>The vessels of Iberia, Britain, Scandinavia and the Norse North, and the legacy schooner and whaler older
    /// saves still sail. Masts stand clear of the deck's fitting slots (stations 0.62, 0.4, -0.08 and -0.42) and the helm
    /// (-0.72); booms ride above head height over the helm.</summary>
    public static partial class BoatshipsRegionalVessels
    {
        // ───────────────────────────── Iberia ─────────────────────────────

        /// <summary>Caravela: the light caravel of the voyages of discovery, a small sterncastle and two lateen sails marked
        /// with the red cross of the Order of Christ.</summary>
        private static void Caravela(Yard k)
        {
            k.Loft(Wood, Pale, Dark);
            k.Band(0.86f, 0.97f, Dark);
            k.Posts(false);
            k.Castle(-1f, -0.76f, 0f, 0.36f, Wood, Pale);
            k.Lateen("Sail", 0.19f, k.L * 1.05f, k.L * 1.6f, Canvas, 34f, -4f, 0.07f);
            k.Cross(k.LastMiddle, k.L * 0.32f, Red);
            k.Lateen("Mizzen Sail", -0.58f, k.L * 0.8f, k.L * 1.05f, Canvas, 34f, -4f, -0.07f);
            k.Cross(k.LastMiddle, k.L * 0.22f, Red);
            k.Streamer(k.P(-0.97f, 0.36f), k.L * 0.45f, Dark, White);
        }

        /// <summary>Nau: the carrack — tall fore- and sterncastles, square sails on fore and main (the cross on her main
        /// course), a main topsail and a lateen on the mizzen.</summary>
        private static void Nau(Yard k)
        {
            k.Loft(Wood, Pale, Dark);
            k.Band(0.84f, 0.95f, Dark);
            k.Posts(false);
            k.Castle(-1f, -0.76f, 0f, 0.62f, Wood, Pale);
            k.Castle(-1f, -0.87f, 0.62f, 0.38f, Wood, Pale);
            k.Castle(0.72f, 1f, 0f, 0.5f, Wood, Pale, 0.88f);
            Vector3 bowsprit = k.P(1.35f, k.D * 0.75f);
            k.Rod(k.P(0.9f, 0.5f), bowsprit, 0.05f, Dark);
            Vector3 fore = k.Mast(0.51f, k.L * 1f, 0.06f);
            k.Shrouds(fore);
            k.Square("Fore Course", 0.51f, k.L * 0.32f, k.L * 0.88f, k.B * 1.5f, Canvas);
            Vector3 main = k.Mast(0.19f, k.L * 1.45f, 0.08f);
            k.Shrouds(main, 3);
            Transform course = k.Square("Sail", 0.19f, k.L * 0.3f, k.L * 0.98f, k.B * 1.9f, Canvas);
            k.Marks(course, Crimson, CrossOfChrist);
            k.Square("Main Topsail", 0.19f, k.L * 1.05f, k.L * 1.38f, k.B * 1.05f, Canvas);
            k.Lateen("Mizzen Sail", -0.58f, k.L * 0.95f, k.L * 0.95f, Canvas, 34f, 0f, -0.07f);
            k.Line(main, fore);
            k.Line(fore, bowsprit);
            k.Streamer(k.P(-0.95f, 1f), k.L * 0.4f, Dark, Red);
        }

        /// <summary>Galeão: the galleon — long and lower-built, a beakhead under her bowsprit with a spritsail, a tall
        /// sterncastle, square courses and topsails on fore and main, lateens on mizzen and bonaventure.</summary>
        private static void Galeao(Yard k)
        {
            k.Loft(Dark, Pale, Dark);
            k.Band(0.8f, 0.92f, Red);
            k.Band(0.66f, 0.7f, Gold);
            k.Ports(5, -0.5f, 0.55f, 0.72f, 0.12f);
            k.Posts(false);
            k.Castle(-1f, -0.78f, 0f, 0.7f, Dark, Pale);
            k.Castle(-1f, -0.88f, 0.7f, 0.45f, Dark, Pale);
            k.Castle(0.74f, 0.96f, 0f, 0.42f, Dark, Pale, 0.9f);
            Vector3 stem = k.Side(0f, 0.85f, 1f);
            k.Box(stem + new Vector3(0f, -0.05f, 0.35f), new Vector3(0.36f, 0.08f, 0.8f), Dark, Quaternion.Euler(-8f, 0f, 0f));
            k.Box(stem + new Vector3(0f, 0.06f, 0.78f), new Vector3(0.14f, 0.18f, 0.2f), Gold);
            Vector3 bowsprit = k.P(1.4f, k.D * 0.85f);
            k.Rod(k.P(0.92f, 0.42f), bowsprit, 0.06f, Dark);
            k.Square("Spritsail", 1.22f, 0.3f, 1f, k.B * 0.9f, Canvas);
            Vector3 fore = k.Mast(0.51f, k.L * 1.05f, 0.07f);
            k.Shrouds(fore);
            k.Square("Fore Course", 0.51f, k.L * 0.3f, k.L * 0.78f, k.B * 1.5f, Canvas);
            k.Square("Fore Topsail", 0.51f, k.L * 0.84f, k.L * 1f, k.B * 1f, Canvas);
            Vector3 main = k.Mast(0.19f, k.L * 1.3f, 0.09f);
            k.Shrouds(main, 3);
            Transform course = k.Square("Sail", 0.19f, k.L * 0.3f, k.L * 0.9f, k.B * 1.95f, Canvas);
            k.Marks(course, Crimson, CrossOfChrist);
            k.Square("Main Topsail", 0.19f, k.L * 0.96f, k.L * 1.24f, k.B * 1.2f, Canvas);
            k.Lateen("Mizzen Sail", -0.25f, k.L * 0.95f, k.L * 0.95f, Canvas, 34f, 0f, -0.07f);
            k.Lateen("Bonaventure Sail", -0.58f, k.L * 0.75f, k.L * 0.7f, Canvas, 34f, 0f, 0.07f);
            k.Line(main, fore);
            k.Line(fore, bowsprit);
            k.Streamer(k.P(-0.96f, 1.15f), k.L * 0.4f, Dark, Red);
        }

        // ───────────────────────────── Britain ─────────────────────────────

        /// <summary>Brig: two masts square-rigged with courses, topsails and topgallants, a gaff spanker on the main and
        /// jibs to the bowsprit; a black hull with a white gun stripe.</summary>
        private static void Brig(Yard k)
        {
            k.Loft(Black, Pale, Dark);
            k.Band(0.68f, 0.82f, White);
            k.Ports(4, -0.5f, 0.5f, 0.75f, 0.1f);
            k.Posts(false);
            Vector3 bowsprit = k.P(1.42f, k.D * 0.7f);
            k.Rod(k.P(0.92f, 0.3f), bowsprit, 0.045f, Dark);
            Vector3 fore = k.Mast(0.51f, k.L * 1.35f, 0.06f);
            k.Shrouds(fore);
            k.Square("Fore Course", 0.51f, k.L * 0.28f, k.L * 0.68f, k.B * 1.75f, Canvas);
            k.Square("Fore Topsail", 0.51f, k.L * 0.74f, k.L * 1.04f, k.B * 1.35f, Canvas);
            k.Square("Fore Topgallant", 0.51f, k.L * 1.09f, k.L * 1.28f, k.B * 0.9f, Canvas);
            Vector3 main = k.Mast(-0.25f, k.L * 1.42f, 0.065f);
            k.Shrouds(main, 3);
            k.Square("Sail", -0.25f, k.L * 0.3f, k.L * 0.72f, k.B * 1.85f, Canvas);
            k.Square("Main Topsail", -0.25f, k.L * 0.78f, k.L * 1.1f, k.B * 1.4f, Canvas);
            k.Square("Main Topgallant", -0.25f, k.L * 1.15f, k.L * 1.35f, k.B * 0.95f, Canvas);
            k.Gaff("Spanker", -0.25f, k.L * 0.3f, k.L * 0.62f, k.L * 0.8f, k.L * 0.62f, Canvas);
            k.Jib("Jib", fore, bowsprit, 0.45f, Canvas);
            k.Jib("Fore Staysail", fore - Vector3.up * 0.4f, Vector3.Lerp(k.P(0.95f, 0.3f), bowsprit, 0.35f), 0.4f, Canvas, 0.05f);
            k.Line(main, fore);
            k.Streamer(k.P(-0.97f, 0.2f), k.L * 0.35f, Dark, Red);
        }

        /// <summary>Frigate: three masts fully rigged with courses, topsails and topgallants, a spanker and jibs; a long
        /// black hull with a yellow gun stripe and a row of gunports.</summary>
        private static void Frigate(Yard k)
        {
            k.Loft(Black, Pale, Dark);
            k.Band(0.64f, 0.8f, Gold);
            k.Ports(6, -0.55f, 0.6f, 0.72f, 0.11f);
            k.Posts(false);
            Vector3 bowsprit = k.P(1.4f, k.D * 0.7f);
            k.Rod(k.P(0.92f, 0.35f), bowsprit, 0.055f, Dark);
            float[] stations = { 0.51f, 0.19f, -0.58f };
            float[] tall = { 1.3f, 1.42f, 1.1f };
            string[] masts = { "Fore", "Main", "Mizzen" };
            var heads = new Vector3[stations.Length];
            for (int i = 0; i < stations.Length; i++)
            {
                float zc = stations[i], h = k.L * tall[i], w = k.B * (i == 2 ? 1.4f : 1.85f);
                heads[i] = k.Mast(zc, h, i == 1 ? 0.085f : 0.07f);
                k.Shrouds(heads[i], 3);
                if (i < 2) k.Square(i == 1 ? "Sail" : "Fore Course", zc, h * 0.2f, h * 0.5f, w, Canvas);
                k.Square(masts[i] + " Topsail", zc, h * 0.55f, h * 0.78f, w * 0.78f, Canvas);
                k.Square(masts[i] + " Topgallant", zc, h * 0.82f, h * 0.95f, w * 0.52f, Canvas);
                k.Line(heads[i], i == 0 ? bowsprit : heads[i - 1]);
            }
            k.Gaff("Spanker", -0.58f, k.L * 0.22f, k.L * 0.55f, k.L * 0.72f, k.L * 0.42f, Canvas);
            k.Jib("Jib", heads[0], bowsprit, 0.5f, Canvas);
            k.Jib("Fore Staysail", heads[0] - Vector3.up * (k.L * 0.4f), Vector3.Lerp(k.P(0.95f, 0.35f), bowsprit, 0.3f), 0.45f, Canvas, 0.05f);
            k.Streamer(k.P(-0.98f, 0.15f), k.L * 0.35f, Dark, Red);
        }

        // ───────────────────────────── Scandinavia and the Norse North ─────────────────────────────

        /// <summary>Faering: a light, clinker-built, double-ended boat rowed by two pairs of oars, a pennant at her stern.</summary>
        private static void Faering(Yard k)
        {
            k.Loft(Wood, Pale, Dark);
            Clinker(k);
            k.Posts(true, 0.3f);
            Thwarts(k, 0.1f, Pale, -0.3f, 0.2f);
            k.Oars(2, -0.3f, 0.2f, 0.75f);
            k.Pennant(k.P(-0.82f, 0.05f), k.L * 0.6f, Wool);
        }

        /// <summary>Knarr: the broad, deep Norse trader — an open hold of cargo amidships (in harbour), a pair of oars fore
        /// and aft and one big square sail chequered red and white.</summary>
        private static void Knarr(Yard k)
        {
            k.Loft(Wood, Pale, Dark);
            Clinker(k);
            k.Posts(true, 0.26f);
            if (k.Whole)
            {
                k.Box(k.P(-0.08f, 0.15f, -0.3f), new Vector3(0.4f, 0.3f, 0.45f), Wood);
                k.Box(k.P(-0.2f, 0.12f, 0.3f), new Vector3(0.35f, 0.24f, 0.35f), Pale);
                k.M.Prism(k.P(0.02f, 0f, 0.3f), 0.14f, 0.14f, 0.36f, 8, Dark);
                k.M.Prism(k.P(-0.3f, 0f, -0.25f), 0.14f, 0.14f, 0.36f, 8, Dark);
            }
            k.Oars(1, 0.78f, 0.78f, 0.9f);
            k.Oars(1, -0.8f, -0.8f, 0.9f);
            Vector3 head = k.Mast(0.19f, k.L * 1.2f, 0.06f);
            k.Shrouds(head);
            k.Line(head, HullShape.StemHead(k.Hull));
            Transform sail = k.Square("Sail", 0.19f, k.L * 0.3f, k.L * 1.08f, k.B * 2.2f, Wool, true);
            k.Marks(sail, Crimson, Checks(4));
        }

        /// <summary>Drakkar: the dragon ship — long, low and fast, a carved dragon's head on her prow and a tail on her
        /// sternpost, painted shields along each side, a bank of oars and a striped square sail.</summary>
        private static void Drakkar(Yard k)
        {
            k.Loft(Dark, Pale, Dark);
            Clinker(k);
            k.Posts(true, 0.26f);
            DragonHead(k);
            k.Shields(-0.72f, 0.72f, 12, Red, Gold, 0.13f);
            k.Oars(8, -0.62f, 0.62f, 1.1f);
            Vector3 head = k.Mast(0.19f, k.L * 0.85f, 0.06f);
            k.Shrouds(head);
            k.Line(head, HullShape.StemHead(k.Hull));
            Transform sail = k.Square("Sail", 0.19f, k.L * 0.22f, k.L * 0.78f, k.B * 3.2f, Wool, true);
            k.Marks(sail, Crimson, Stripes(7));
        }

        /// <summary>A carved dragon's head rearing from the stem, and a curled tail on the sternpost.</summary>
        private static void DragonHead(Yard k)
        {
            Vector3 stem = HullShape.StemHead(k.Hull);
            float s = Mathf.Max(0.6f, k.D);
            Vector3 neck = stem + new Vector3(0f, 0.32f, 0.06f) * s, crown = neck + new Vector3(0f, 0.16f, 0.16f) * s;
            k.Rod(stem, neck, 0.06f * s, Dark);
            k.Rod(neck, crown, 0.055f * s, Dark);
            Quaternion look = Quaternion.Euler(10f, 0f, 0f);
            k.Box(crown + new Vector3(0f, 0.02f, 0.12f) * s, new Vector3(0.13f, 0.12f, 0.28f) * s, Dark, look);
            k.Box(crown + new Vector3(0f, -0.06f, 0.14f) * s, new Vector3(0.1f, 0.04f, 0.24f) * s, Red, look);
            for (int side = -1; side <= 1; side += 2)
            {
                k.Box(crown + new Vector3(side * 0.066f, 0.05f, 0.1f) * s, new Vector3(0.02f, 0.035f, 0.035f) * s, Gold);
                k.Box(crown + new Vector3(side * 0.04f, 0.1f, -0.02f) * s, new Vector3(0.025f, 0.12f, 0.03f) * s, Dark,
                    Quaternion.Euler(-35f, 0f, 0f));
            }
            Vector3 stern = HullShape.Surface(k.Hull, 0f, 1f, -1f) + new Vector3(0f, 0.26f, -0.08f) * k.D;
            Vector3 rise = stern + new Vector3(0f, 0.3f, -0.05f) * s, curl = rise + new Vector3(0f, 0.08f, 0.12f) * s;
            k.Rod(stern, rise, 0.05f * s, Dark);
            k.Rod(rise, curl, 0.04f * s, Dark);
        }

        /// <summary>Langship: a Greenland Norse longship fitted for the ice — a plain high stem with no dragon, iron plates
        /// along her bows, furs and casks lashed by the mast, oars, and a weathered, patched square sail.</summary>
        private static void Langship(Yard k)
        {
            k.Loft(Wood, Pale, Dark);
            Clinker(k);
            k.Band(0.25f, 0.6f, Iron, 0.55f, 0.97f, 0.02f);
            k.Posts(true, 0.26f);
            Vector3 stem = HullShape.StemHead(k.Hull);
            k.Rod(stem, stem + new Vector3(0f, 0.25f, 0.04f), 0.05f, Dark);
            k.M.Prism(k.P(0.06f, 0f, 0.3f), 0.12f, 0.12f, 0.3f, 8, Wood);
            k.M.Prism(k.P(0.06f, 0f, -0.3f), 0.12f, 0.12f, 0.3f, 8, Wood);
            k.Box(k.P(0.3f, 0.08f), new Vector3(0.4f, 0.16f, 0.3f), Hide);
            k.Oars(6, -0.6f, 0.6f, 1f);
            Vector3 head = k.Mast(0.19f, k.L * 0.85f, 0.06f);
            k.Shrouds(head);
            k.Line(head, stem);
            Transform sail = k.Square("Sail", 0.19f, k.L * 0.22f, k.L * 0.76f, k.B * 3f, Weathered, true);
            k.Marks(sail, new Color(0.56f, 0.52f, 0.46f), new Rect(-0.36f, 0.05f, 0.18f, 0.2f), new Rect(0.14f, -0.32f, 0.2f, 0.16f));
            if (!k.Whole) return;
            for (int i = 0; i < 3; i++)
            {
                float side = i == 1 ? -1f : 1f;
                k.M.Prism(new Vector3(side * (k.B + 1.1f + 0.4f * i), k.Water - 0.04f, (i - 1) * 1.6f), 0.55f + 0.15f * i,
                    0.5f + 0.15f * i, 0.1f, 7, Ice);
            }
        }

        // ───────────────────────────── Legacy designs ─────────────────────────────

        /// <summary>The schooner older American saves sail: two masts with gaff sails, a long bowsprit and a jib.</summary>
        private static void Schooner(Yard k)
        {
            k.Loft(Green, Pale, Dark);
            k.Band(0.86f, 0.97f, White);
            k.Posts(false);
            Vector3 bowsprit = k.P(1.45f, k.D * 0.55f);
            k.Rod(k.P(0.92f, 0.25f), bowsprit, 0.045f, Pale);
            Vector3 fore = k.Mast(0.51f, k.L * 1.4f, 0.055f, 0f, Pale);
            k.Shrouds(fore);
            k.Gaff("Fore Sail", 0.51f, k.L * 0.25f, k.L * 1f, k.L * 1.15f, k.L * 0.6f, Canvas, 0.05f);
            Vector3 main = k.Mast(-0.25f, k.L * 1.5f, 0.06f, 0f, Pale);
            k.Shrouds(main);
            k.Gaff("Sail", -0.25f, k.L * 0.25f, k.L * 1.05f, k.L * 1.25f, k.L * 0.68f, Canvas, -0.05f);
            k.Jib("Jib", fore, bowsprit, 0.4f, Canvas);
            k.Line(fore, main);
        }

        /// <summary>The whaler older North Pole saves sail: ice-sheathed, two square-rigged masts, the try-works amidships and
        /// a whaleboat on davits; kayaks and ice floes lie about her in harbour.</summary>
        private static void Whaler(Yard k)
        {
            k.Loft(Dark, Pale, Dark);
            k.Band(0.15f, 0.45f, Ice);
            k.Band(0.84f, 0.95f, White);
            k.Posts(false);
            k.House(k.P(0.3f, 0f), new Vector3(k.B * 0.8f, 0.4f, 0.6f), Lacquer, Iron, 0.04f);
            for (int i = 0; i < 2; i++)
            {
                float zc = i == 0 ? 0.51f : -0.25f;
                Vector3 head = k.Mast(zc, k.L * (i == 0 ? 1.3f : 1.35f), 0.06f);
                k.Shrouds(head);
                k.Square(i == 0 ? "Fore Course" : "Sail", zc, k.L * 0.3f, k.L * 0.78f, k.B * 1.8f, Weathered);
                k.Square(i == 0 ? "Fore Topsail" : "Main Topsail", zc, k.L * 0.84f, k.L * 1.18f, k.B * 1.3f, Weathered);
            }
            k.Box(new Vector3(k.B + 0.28f, k.Y + 0.55f, -0.15f * k.L), new Vector3(0.42f, 0.22f, k.L * 0.55f), White);
            foreach (float zc in new[] { 0.05f, -0.35f })
                k.Rod(new Vector3(k.Rail(zc) - 0.05f, k.Y, zc * k.L), new Vector3(k.B + 0.3f, k.Y + 0.85f, zc * k.L), 0.025f, Dark);
            if (!k.Whole) return;
            k.Box(new Vector3(-(k.B + 1f), k.Water + 0.05f, 0.4f * k.L), new Vector3(0.4f, 0.18f, 2.6f), Hide, Quaternion.Euler(0f, 12f, 0f));
            if (k.Variant == 0)
                k.Box(new Vector3(-(k.B + 1.8f), k.Water + 0.05f, -0.4f * k.L), new Vector3(0.4f, 0.18f, 2.4f), Hide, Quaternion.Euler(0f, -8f, 0f));
            k.M.Prism(new Vector3(k.B + 2.4f, k.Water - 0.04f, 0.6f * k.L), 1.1f, 1f, 0.1f, 7, Ice);
        }
    }
}
