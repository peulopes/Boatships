using UnityEngine;

namespace Boatships
{
    /// <summary>The canoes, rafts and sewn ships of Polynesia, the Americas, East Africa and the Arctic. Twin hulls and
    /// outriggers lie to port, so the flagship's starboard side and deck stay as the shipyard fits them.</summary>
    public static partial class BoatshipsRegionalVessels
    {
        // ───────────────────────────── Polynesia ─────────────────────────────

        /// <summary>Wa'a kaukahi: the Hawaiian single-hulled canoe, a float (ama) to port on two curved booms (iako) and a
        /// crab-claw sail of woven pandanus.</summary>
        private static void WaaKaukahi(Yard k)
        {
            k.Loft(Dark, Wood, Dark);
            k.Posts(true, 0.12f);
            Outrigger(k, k.B + 1.1f, 0.62f, 0.09f);
            Thwarts(k, 0.08f, Wood, -0.4f, 0.45f);
            k.CrabClaw("Sail", 0.19f, k.L * 1.05f, MatSail, 20f, 32f);
        }

        /// <summary>Pahi: the Tahitian voyaging canoe — two hulls side by side joined by a lashed deck with a thatched shelter,
        /// and two tall crab-claw sails, one on each hull.</summary>
        private static void Pahi(Yard k)
        {
            k.Loft(Dark, Wood, Dark);
            k.Posts(true, 0.2f);
            float gap = k.B * 2f + 1.2f;
            k.Shell(new Vector3(-gap, 0f, 0f), 1f, Dark, Wood, Dark);
            Platform(k, gap, 1f, 0.45f);
            k.Shelter(new Vector3(-gap * 0.5f, k.Y + 0.08f, -0.1f * k.L), new Vector3(1f, 0.55f, 1.2f), Dark, Straw, 0.3f);
            k.CrabClaw("Sail", 0.51f, k.L * 0.95f, MatSail, 18f, 26f);
            k.CrabClaw("Aft Sail", -0.25f, k.L * 0.8f, MatSail, 20f, 26f, -gap);
        }

        /// <summary>Drua: the great Fijian canoe — a long hull with a smaller one to port, a wide deck with a thatched
        /// deckhouse between them, a steering oar and a huge sail slung from a raked mast.</summary>
        private static void Drua(Yard k)
        {
            k.Loft(Dark, Wood, Dark);
            k.Posts(true, 0.2f);
            const float Small = 0.72f;
            float gap = k.B * (1f + Small) + 1.3f;
            k.Shell(new Vector3(-gap, -0.15f * k.D * (1f - Small), 0f), Small, Dark, Wood, Dark);
            Platform(k, gap, Small, 0.5f);
            k.House(new Vector3(-gap * 0.5f, k.Y + 0.09f, -0.05f * k.L), new Vector3(1f, 0.6f, 1.6f), Straw, Straw, 0.4f);
            k.Rod(k.P(-0.9f, 0.3f), new Vector3(0.2f, k.Water - 0.3f, -k.L * 1.15f), 0.04f, Wood);
            k.CrabClaw("Sail", 0.19f, k.L * 1.2f, MatSail, 34f, 30f);
        }

        /// <summary>An outrigger float (ama) to port, joined to the hull by two curved booms (iako), its nose turned up.</summary>
        private static void Outrigger(Yard k, float reach, float length, float radius)
        {
            float x = -reach, y = k.Water + radius * 0.6f;
            var fore = new Vector3(x, y, length * k.L);
            var aft = new Vector3(x, y, -length * k.L);
            k.M.Rod(aft, fore, radius, radius, 6, Dark);
            k.M.Rod(fore, fore + new Vector3(0f, radius * 1.5f, radius * 3f), radius, radius * 0.4f, 6, Dark);
            foreach (float zc in new[] { 0.32f, -0.3f })
            {
                var inboard = new Vector3(-(k.Rail(zc) - 0.1f), k.Y + 0.06f, zc * k.L);
                var elbow = new Vector3(x + 0.15f, k.Y + 0.1f, zc * k.L);
                k.Rod(inboard, elbow, 0.035f, Wood);
                k.Rod(elbow, new Vector3(x, y + radius, zc * k.L), 0.03f, Wood);
            }
        }

        /// <summary>The deck lashed between a canoe and her second hull to port, on crossbeams spanning both.</summary>
        private static void Platform(Yard k, float gap, float twinScale, float halfLength)
        {
            float inner = k.B, outer = gap - k.B * twinScale;
            k.Box(new Vector3(-(inner + outer) * 0.5f, k.Y + 0.05f, 0f), new Vector3(outer - inner, 0.05f, halfLength * 2f * k.L), Pale);
            for (int i = 0; i < 4; i++)
            {
                float z = Mathf.Lerp(-halfLength, halfLength, i / 3f) * k.L;
                k.Rod(new Vector3(k.B - 0.05f, k.Y + 0.08f, z), new Vector3(-gap - k.B * twinScale + 0.05f, k.Y + 0.08f, z), 0.035f, Wood);
            }
        }

        // ───────────────────────────── The Americas ─────────────────────────────

        /// <summary>Giant cedar canoe: a dugout of the Northwest Coast carved from one red cedar — a high, projecting prow and
        /// a lower stern piece in black with red formline, thwarts, paddles and a pennant.</summary>
        private static void CedarCanoe(Yard k)
        {
            k.Loft(Black, Lacquer, Black);
            Vector3 bow = k.Side(0f, 1f, 1f), stern = k.Side(0f, 1f, -1f);
            k.Box(bow + new Vector3(0f, 0.12f, 0.22f), new Vector3(0.07f, 0.16f, 0.62f), Black, Quaternion.Euler(-24f, 0f, 0f));
            k.Box(bow + new Vector3(0f, 0.2f, 0.36f), new Vector3(0.08f, 0.05f, 0.22f), Red, Quaternion.Euler(-24f, 0f, 0f));
            k.Box(stern + new Vector3(0f, 0.12f, -0.12f), new Vector3(0.07f, 0.2f, 0.35f), Black, Quaternion.Euler(30f, 0f, 0f));
            k.Eyes(0.78f, 0.78f, 0.07f, Red, Black);
            Thwarts(k, 0.1f, Wood, -0.5f, -0.15f, 0.2f, 0.5f);
            k.Oars(4, -0.5f, 0.5f, 0.5f, Wood);
            k.Pennant(k.P(-0.8f, 0.1f), k.L * 0.55f, Cotton);
        }

        /// <summary>Totora: a reed boat of Lake Titicaca — fat bundles of totora reed lashed along her sides and curling up
        /// into tall horns at bow and stern, a bipod mast and a sail of woven reed.</summary>
        private static void Totora(Yard k)
        {
            k.Loft(Straw, Straw, Straw);
            const int Segments = 10;
            for (int side = -1; side <= 1; side += 2)
                for (int i = 0; i < Segments; i++)
                {
                    float za = Mathf.Lerp(-0.86f, 0.86f, (float)i / Segments), zb = Mathf.Lerp(-0.86f, 0.86f, (i + 1f) / Segments);
                    var a = new Vector3(side * (k.Rail(za) - 0.08f), k.Y + 0.08f, za * k.L);
                    var b = new Vector3(side * (k.Rail(zb) - 0.08f), k.Y + 0.08f, zb * k.L);
                    k.Rod(a, b, 0.14f, Straw);
                    Lashing(k, a, Vector3.forward, 0.15f);
                }
            for (int end = -1; end <= 1; end += 2)
            {
                Vector3 p0 = k.P(end * 0.84f, 0.05f), p1 = k.P(end * 0.97f, 0.35f), p2 = k.P(end * 1.01f, 0.75f), p3 = k.P(end * 0.97f, 0.98f);
                k.M.Rod(p0, p1, 0.17f, 0.13f, 6, Straw);
                k.M.Rod(p1, p2, 0.13f, 0.09f, 6, Straw);
                k.M.Rod(p2, p3, 0.09f, 0.05f, 6, Straw);
                Lashing(k, p1, (p2 - p0).normalized, 0.14f);
                Lashing(k, p2, (p3 - p1).normalized, 0.1f);
            }
            Vector3 apex = k.P(0.19f, k.L * 0.85f);
            for (int side = -1; side <= 1; side += 2)
                k.Rod(new Vector3(side * (k.Rail(0.19f) - 0.15f), k.Y, 0.19f * k.L), apex, 0.04f, Wood);
            Transform sail = k.Square("Sail", 0.19f, k.L * 0.25f, k.L * 0.8f, k.B * 1.7f, MatSail, true);
            k.Marks(sail, new Color(0.62f, 0.5f, 0.3f), Bands(5));
        }

        /// <summary>A ring of cord around a bundle of reeds.</summary>
        private static void Lashing(Yard k, Vector3 at, Vector3 along, float radius) =>
            k.M.Prism(at - along * 0.015f, Quaternion.FromToRotation(Vector3.up, along), radius, radius, 0.03f, 6, Rope);

        /// <summary>Andean war raft: the great balsa sailing raft — logs lashed side by side, the middle ones longest, an open
        /// cane shelter under thatch, a bipod mast with a square cotton sail, and guara boards thrust down to steer.</summary>
        private static void BalsaRaft(Yard k)
        {
            k.Loft(Pale, Pale, Pale);
            const int Logs = 9;
            for (int i = 0; i < Logs; i++)
            {
                float x = Mathf.Lerp(-k.B * 0.92f, k.B * 0.92f, i / (Logs - 1f));
                float reach = 1f - 0.18f * Mathf.Abs(i - (Logs - 1) * 0.5f) / ((Logs - 1) * 0.5f);
                k.M.Rod(new Vector3(x, k.Y + 0.05f, -k.L * 0.96f), new Vector3(x, k.Y + 0.05f, k.L * (0.9f * reach + 0.08f)), 0.1f, 0.1f, 6, Pale);
            }
            foreach (float zc in new[] { -0.6f, 0f, 0.6f })
                k.Box(k.P(zc, 0.12f), new Vector3(k.B * 1.95f, 0.03f, 0.05f), Rope);
            k.Shelter(k.P(-0.3f, 0.12f), new Vector3(k.B, 0.65f, 1.2f), Wood, Straw, 0.35f);
            Vector3 apex = k.P(0.19f, k.L);
            for (int side = -1; side <= 1; side += 2)
                k.Rod(new Vector3(side * k.B * 0.6f, k.Y + 0.1f, 0.19f * k.L), apex, 0.05f, Wood);
            Transform sail = k.Square("Sail", 0.19f, k.L * 0.3f, k.L * 0.95f, k.B * 1.6f, Cotton, true);
            k.Marks(sail, Crimson, new Rect(-0.5f, -0.5f, 1f, 0.08f), new Rect(-0.5f, 0.42f, 1f, 0.08f));
            k.Marks(sail, new Color(0.18f, 0.3f, 0.55f), new Rect(-0.09f, -0.09f, 0.18f, 0.18f));
            foreach (float zc in new[] { 0.82f, -0.86f })
                for (int side = -1; side <= 1; side += 2)
                    k.Box(new Vector3(side * 0.25f, k.Water - 0.2f, zc * k.L), new Vector3(0.03f, 0.9f, 0.32f), Pale);
        }

        // ───────────────────────────── East Africa ─────────────────────────────

        /// <summary>Mtumbwi: a Swahili dugout hollowed from one trunk — low and narrow, a small square mat sail on a short mast,
        /// and paddles.</summary>
        private static void Mtumbwi(Yard k)
        {
            k.Loft(Wood, Pale, Dark);
            k.Posts(true, 0.1f);
            Thwarts(k, 0.08f, Pale, -0.4f, 0.55f);
            Vector3 head = k.Mast(0.19f, k.L * 0.95f, 0.035f);
            k.Line(head, k.Side(0f, 1f, 1f));
            k.Line(head, k.Side(0f, 1f, -1f));
            Transform sail = k.Square("Sail", 0.19f, k.L * 0.25f, k.L * 0.85f, k.B * 2.2f, MatSail, true);
            k.Marks(sail, new Color(0.62f, 0.5f, 0.3f), Bands(4));
            k.Oars(2, -0.45f, 0.4f, 0.45f, Wood);
        }

        /// <summary>Dau: the dhow — a forward-raked mast carrying one great lateen sail, a long overhanging bow, and a raised
        /// poop with a carved and painted transom.</summary>
        private static void Dau(Yard k)
        {
            k.Loft(Wood, Pale, Dark);
            k.Band(0.88f, 0.98f, White);
            k.Posts(false, 0.3f);
            k.Castle(-1f, -0.76f, 0f, 0.42f, Wood, Pale);
            if (k.Whole)
            {
                Vector3 transom = k.Side(0f, 0.85f, -1f) + new Vector3(0f, 0.22f, -0.04f);
                k.Box(transom, new Vector3(k.Rail(-1f) * 1.6f, 0.4f, 0.04f), Blue);
                k.Box(transom + new Vector3(0f, 0f, -0.02f), new Vector3(k.Rail(-1f) * 1.1f, 0.06f, 0.02f), Gold);
            }
            k.Lateen("Sail", 0.19f, k.L * 0.9f, k.L * 1.9f, Canvas, 35f, -8f);
            k.Streamer(k.P(-0.95f, 0.42f), k.L * 0.4f, Dark, Red);
        }

        /// <summary>Mtepe: the sewn ship of the Swahili coast — planks stitched with coir, a long beaked stem with a painted
        /// eye and streamers, a small stern shelter and a tall square sail of palm matting.</summary>
        private static void Mtepe(Yard k)
        {
            k.Loft(Wood, Pale, Dark);
            k.Posts(true, 0.2f);
            if (k.Whole)
                foreach (float t in new[] { 0.35f, 0.6f, 0.85f })
                    for (int side = -1; side <= 1; side += 2)
                        for (int i = 0; i < 14; i++)
                        {
                            float zc = Mathf.Lerp(-0.85f, 0.85f, i / 13f);
                            k.Box(k.Side(side, t, zc) + HullShape.SurfaceNormal(k.Hull, side, t, zc) * 0.014f, new Vector3(0.02f, 0.04f, 0.02f), Rope);
                        }
            Vector3 stem = HullShape.StemHead(k.Hull);
            k.Box(stem + new Vector3(0f, 0.04f, 0.32f), new Vector3(0.1f, 0.12f, 0.75f), Dark, Quaternion.Euler(-12f, 0f, 0f));
            for (int side = -1; side <= 1; side += 2)
            {
                Quaternion face = Quaternion.Euler(0f, 0f, -90f * side);
                k.M.Prism(stem + new Vector3(side * 0.05f, 0.1f, 0.42f), face, 0.05f, 0.05f, 0.012f, 8, White);
                k.M.Prism(stem + new Vector3(side * 0.06f, 0.1f, 0.42f), face, 0.025f, 0.025f, 0.008f, 8, Black);
            }
            k.Streamer(stem + new Vector3(0f, 0.05f, 0.6f), 0.45f, Dark, Red);
            k.Shelter(k.P(-0.86f, 0f), new Vector3(1f, 0.5f, 0.6f), Wood, Straw, 0.25f);
            Vector3 head = k.Mast(0.19f, k.L * 1.15f, 0.07f);
            k.Shrouds(head);
            Transform sail = k.Square("Sail", 0.19f, k.L * 0.22f, k.L * 1.08f, k.B * 1.6f, MatSail, true);
            k.Marks(sail, new Color(0.6f, 0.48f, 0.3f), Bands(7));
        }

        // ───────────────────────────── The Arctic ─────────────────────────────

        /// <summary>Uniaq: the Inuit umiak — an open boat of seal hide stretched over a driftwood frame, broad and light, with
        /// a gunwale and ribs showing, thwarts, oars and a pennant.</summary>
        private static void Uniaq(Yard k)
        {
            k.Loft(Hide, Pale, Hide);
            Gunwale(k, 0.04f, 0.03f, Dark);
            if (k.Whole)
                for (int i = 0; i < 9; i++)
                {
                    float zc = Mathf.Lerp(-0.8f, 0.8f, i / 8f);
                    for (int side = -1; side <= 1; side += 2)
                    {
                        Vector3 lift = HullShape.SurfaceNormal(k.Hull, side, 0.55f, zc) * 0.012f;
                        k.M.Beam(k.Side(side, 0.12f, zc) + lift, k.Side(side, 1f, zc) + lift, 0.03f, 0.012f, Pale);
                    }
                }
            Thwarts(k, 0.08f, Pale, -0.45f, 0f, 0.45f);
            k.Oars(3, -0.45f, 0.45f, 0.6f);
            k.Pennant(k.P(-0.85f, 0.05f), k.L * 0.55f, Wool);
        }
    }
}
