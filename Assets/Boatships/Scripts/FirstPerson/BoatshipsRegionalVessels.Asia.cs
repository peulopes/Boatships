using UnityEngine;

namespace Boatships
{
    /// <summary>The vessels of Japan and China. Masts stand clear of the deck's fitting slots (stations 0.62, 0.4, -0.08
    /// and -0.42) and the helm (-0.72); castles keep aft of the helm or forward of the foredeck slot.</summary>
    public static partial class BoatshipsRegionalVessels
    {
        // ───────────────────────────── Japan ─────────────────────────────

        /// <summary>Kobaya: a small, quick war boat with a low wall of wooden shields along each side, oars, one sail of
        /// sewn cloth strips and a clan banner over her stern.</summary>
        private static void Kobaya(Yard k)
        {
            k.Loft(Pale, Pale, Dark);
            k.Band(0.86f, 1f, Lacquer);
            k.Posts(false);
            k.Screen(-0.72f, 0.66f, 0.26f, Wood, Black);
            k.Oars(3, -0.45f, 0.45f, 0.8f);
            Vector3 head = k.Mast(0.19f, k.L * 1.15f, 0.045f);
            k.Line(head, k.P(0.97f, k.Bulwark(0.97f)));
            Transform sail = k.Square("Sail", 0.19f, k.L * 0.32f, k.L * 1.05f, k.B * 1.7f, Cotton);
            k.Marks(sail, Ink, Seams(3));
            k.Banner(k.P(-0.84f, 0f, 0.3f * k.B), k.L * 0.65f, 0.16f, k.L * 0.36f, Dark, White);
        }

        /// <summary>Sekibune: a war galley boxed in by shield walls pierced for arquebuses, with a roofed turret (yagura)
        /// over her stern, banks of oars, nobori banners and one broad sail bearing her lord's crest.</summary>
        private static void Sekibune(Yard k)
        {
            k.Loft(Pale, Pale, Dark);
            k.Band(0.86f, 1f, Lacquer);
            k.Posts(false);
            k.Screen(-0.84f, 0.8f, 0.4f, Wood, Black);
            k.Box(k.P(0.8f, 0.18f), new Vector3(k.Rail(0.8f) * 2f, 0.4f, 0.04f), Wood);
            k.House(k.P(-0.88f, 0f), new Vector3(k.Rail(-0.88f) * 1.5f, 0.55f, 0.6f), Wood, Black, 0.22f);
            k.Oars(5, -0.6f, 0.6f, 1f);
            Vector3 head = k.Mast(0.19f, k.L * 1.15f, 0.06f);
            k.Line(head, k.P(0.97f, 0.4f));
            Transform sail = k.Square("Sail", 0.19f, k.L * 0.3f, k.L * 1.05f, k.B * 2.1f, Cotton);
            k.Marks(sail, Ink, Seams(5));
            k.Marks(sail, Ink, Mon);
            for (int i = 0; i < 4; i++)
            {
                float zc = Mathf.Lerp(-0.6f, 0.55f, i / 3f), side = i % 2 == 0 ? 1f : -1f;
                k.Banner(new Vector3(side * k.Rail(zc), k.Y + 0.4f, zc * k.L), k.L * 0.4f, 0.14f, k.L * 0.25f, Dark,
                    i % 2 == 0 ? White : Red);
            }
        }

        /// <summary>Atakebune: the great castle ship — a box hull walled in iron-plated planks pierced with gunports, a keep
        /// of three white storeys under black roofs over her stern, rows of oars and one great sail.</summary>
        private static void Atakebune(Yard k)
        {
            k.Loft(Black, Wood, Dark);
            k.Band(0.55f, 0.95f, Iron);
            k.Screen(-0.94f, 0.92f, 0.62f, Iron, Black);
            k.Box(k.P(0.93f, 0.3f), new Vector3(k.Rail(0.93f) * 2f, 0.62f, 0.06f), Iron);
            float width = k.Rail(-0.86f) * 1.6f;
            Vector3 floor = k.P(-0.86f, 0f);
            k.House(floor, new Vector3(width, 0.72f, 0.95f), White, Black, 0.32f, 0.14f);
            k.House(floor + Vector3.up * 0.95f, new Vector3(width * 0.72f, 0.55f, 0.72f), White, Black, 0.28f, 0.12f);
            k.House(floor + Vector3.up * 1.72f, new Vector3(width * 0.46f, 0.42f, 0.5f), White, Black, 0.26f, 0.1f);
            for (int end = -1; end <= 1; end += 2)
                k.Box(floor + new Vector3(0f, 2.42f, end * 0.3f), new Vector3(0.05f, 0.14f, 0.09f), Gold);
            k.Oars(7, -0.65f, 0.75f, 1.3f);
            Vector3 head = k.Mast(0.19f, k.L * 1.2f, 0.1f);
            k.Line(head, k.P(0.98f, 0.62f));
            Transform sail = k.Square("Sail", 0.19f, k.L * 0.3f, k.L * 1.1f, k.B * 2.2f, Cotton);
            k.Marks(sail, Ink, Seams(7));
            k.Marks(sail, Ink, Mon);
            for (int side = -1; side <= 1; side += 2)
                k.Banner(new Vector3(side * k.Rail(0.88f) * 0.8f, k.Y + 0.62f, 0.88f * k.L), k.L * 0.4f, 0.18f, k.L * 0.26f, Dark, White);
        }

        // ───────────────────────────── China ─────────────────────────────

        /// <summary>War junk: a small fighting junk — bluff bow with painted eyes, a raised stern deck, and two battened
        /// lug sails of red-brown matting, the foremast raked forward.</summary>
        private static void WarJunk(Yard k)
        {
            k.Loft(Lacquer, Wood, Dark);
            k.Band(0.82f, 0.97f, Black);
            k.Eyes(0.86f, 0.62f, k.D * 0.1f);
            k.Castle(-1f, -0.74f, 0f, k.D * 0.38f, Lacquer, Wood);
            k.Junk("Sail", 0.19f, k.L * 1.25f, k.L * 0.25f, k.L * 1.15f, k.L * 0.95f, Matting, 5, 0f, 0.07f);
            k.Junk("Fore Sail", 0.8f, k.L * 0.85f, k.L * 0.2f, k.L * 0.78f, k.L * 0.5f, Matting, 4, -6f, -0.07f);
            k.Streamer(k.P(-0.95f, k.D * 0.38f), k.L * 0.45f, Dark, Red);
        }

        /// <summary>Lou chuan: a tower ship — crenellated walls along her sides, a three-storey galleried tower over her
        /// stern and a smaller one at her bow, flags on the towers and one great battened sail.</summary>
        private static void LouChuan(Yard k)
        {
            k.Loft(Lacquer, Wood, Dark);
            k.Band(0.82f, 0.97f, Black);
            k.Eyes(0.86f, 0.6f, k.D * 0.09f);
            k.Screen(-0.72f, 0.7f, 0.32f, Lacquer, Black);
            for (int side = -1; side <= 1; side += 2)
                for (int i = 0; i < 9; i++)
                {
                    float zc = Mathf.Lerp(-0.68f, 0.66f, i / 8f);
                    k.Box(new Vector3(side * k.Rail(zc), k.Y + 0.38f, zc * k.L), new Vector3(0.05f, 0.12f, 0.14f), Lacquer);
                }
            float stern = k.Rail(-0.86f) * 1.7f;
            Vector3 floor = k.P(-0.86f, 0f);
            for (int s = 0; s < 3; s++)
            {
                float shrink = 1f - 0.14f * s;
                k.House(floor + Vector3.up * (s * 0.62f), new Vector3(stern * shrink, 0.5f, 0.85f * shrink), Red, Black, 0.22f);
            }
            float bow = k.Rail(0.82f) * 1.6f;
            Vector3 fore = k.P(0.82f, 0f);
            for (int s = 0; s < 2; s++)
                k.House(fore + Vector3.up * (s * 0.55f), new Vector3(bow * (1f - 0.18f * s), 0.45f, 0.65f * (1f - 0.18f * s)), Red, Black, 0.2f);
            k.Junk("Sail", 0.19f, k.L * 1.25f, k.L * 0.35f, k.L * 1.15f, k.L * 0.85f, Matting, 6);
            // Flags rise from the ridges of both towers.
            k.Banner(floor + new Vector3(0.2f, 1.9f, 0f), k.L * 0.35f, 0.22f, k.L * 0.2f, Dark, Red);
            k.Banner(fore + new Vector3(-0.15f, 1.12f, 0f), k.L * 0.3f, 0.2f, k.L * 0.18f, Dark, Blue);
        }

        /// <summary>Bao chuan: Zheng He's treasure ship — a vast junk with a towering stern and a pavilion upon it, eyes on her
        /// bluff bow and five masts of red battened sails, the foremast raked forward.</summary>
        private static void BaoChuan(Yard k)
        {
            k.Loft(Lacquer, Wood, Dark);
            k.Band(0.8f, 0.95f, Gold);
            k.Eyes(0.87f, 0.62f, k.D * 0.09f);
            k.Castle(-1f, -0.76f, 0f, k.D * 0.4f, Lacquer, Wood);
            k.House(k.P(-0.88f, k.D * 0.4f), new Vector3(k.Rail(-0.88f) * 1.5f, 0.5f, 0.6f), Red, Green, 0.25f);
            k.Castle(0.84f, 1f, 0f, k.D * 0.22f, Lacquer, Wood);
            float[] stations = { 0.86f, 0.51f, 0.19f, -0.25f, -0.58f };
            float[] tall = { 0.7f, 1.0f, 1.25f, 1.0f, 0.75f };
            for (int i = 0; i < stations.Length; i++)
                k.Junk(i == 2 ? "Sail" : "Junk Sail", stations[i], k.L * tall[i], k.L * 0.25f, k.L * tall[i] * 0.92f,
                    k.L * 0.42f * tall[i], RedMatting, 6, i == 0 ? -8f : 0f, i % 2 == 0 ? 0.07f : -0.07f);
            k.Streamer(k.P(-0.96f, k.D * 0.4f), k.L * 0.4f, Dark, Gold);
        }
    }
}
