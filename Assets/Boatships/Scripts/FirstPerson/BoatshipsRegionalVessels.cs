using System;
using UnityEngine;

namespace Boatships
{
    /// <summary>Low-poly vessels typical of each continent region: a voyaging canoe in Polynesia, a dhow in Africa,
    /// a caravel in Iberia, a junk in China, a cargo bune in Japan, a frigate in Britain, a schooner in America,
    /// a longship in Scandinavia and a whaler among the ice at the North Pole.
    /// Built two ways: whole (moored in the region's harbour, see <see cref="Moor"/>), or as the rig and dressing
    /// stepped on a sailable voxel hull of that region's class (see <see cref="BuildRig"/>).
    /// Design space: +Z is the bow, the waterline is y = 0, metres.</summary>
    public static class BoatshipsRegionalVessels
    {
        private static readonly Color Timber = new Color(0.45f, 0.3f, 0.17f);
        private static readonly Color DarkTimber = new Color(0.28f, 0.18f, 0.1f);
        private static readonly Color PaleTimber = new Color(0.66f, 0.52f, 0.34f);
        private static readonly Color Canvas = new Color(0.93f, 0.9f, 0.8f);

        /// <summary>Where vessels lie along the shore either side of the pier (metres along the coast, out to sea).</summary>
        private static readonly Vector2[] Berths = { new Vector2(-7.5f, 2.5f), new Vector2(9f, 3f), new Vector2(-16f, 4f) };

        /// <summary>A design's hull size, used to fit its rig onto a voxel hull of any size.</summary>
        private readonly struct Design
        {
            public readonly float Length, Beam, DeckHeight;
            public Design(float length, float beam, float deckHeight) { Length = length; Beam = beam; DeckHeight = deckHeight; }
        }

        /// <summary>While building a rig for a voxel hull, the designs leave out their own box hulls.</summary>
        private static bool rigOnly;

        /// <summary>Moors a few of the region's vessels beside the pier, wherever the water is deep enough.</summary>
        /// <param name="ground">Ground height at a world point (negative under water).</param>
        public static void Moor(ContinentRegion region, Transform parent, Vector2 dock, Vector2 inland, Vector2 alongShore,
            Func<Vector2, float> ground)
        {
            if (region == ContinentRegion.None || parent == null) return;
            for (int i = 0; i < Berths.Length; i++)
            {
                Vector2 berth = dock + alongShore * Berths[i].x - inland * Berths[i].y;
                if (ground(berth) > -0.5f) continue; // too shallow: she would sit on the beach
                float heading = Mathf.Atan2(alongShore.x, alongShore.y) * Mathf.Rad2Deg + (i % 2 == 0 ? 0f : 180f);
                Transform vessel = new GameObject(ContinentLayout.Name(region) + " Vessel").transform;
                vessel.SetParent(parent, false);
                vessel.SetPositionAndRotation(new Vector3(berth.x, 0.05f, berth.y), Quaternion.Euler(0f, heading, 0f));
                Build(region, vessel, i);
            }
        }

        /// <summary>Steps a region's rig and dressing (masts, sails, castles, shields, outriggers…) on a voxel hull of
        /// that region's class, stretched to the hull's length and beam. <paramref name="mount"/> is the mast mount, a
        /// child of the hull; its main sail is named "Sail" so captain colours and the flag find it.</summary>
        /// <param name="sailCloth">Cloth for the main sail (the captain's colours), or null to keep the region's own.</param>
        public static void BuildRig(ContinentRegion region, Transform mount, HullDefinition hull, Material sailCloth)
        {
            if (region == ContinentRegion.None || mount == null || hull == null) return;
            Design design = DesignOf(region);
            float lengthScale = HullShape.HalfLength(hull) * 2f / design.Length;
            float beamScale = hull.Width * hull.BlockSize / design.Beam;
            Transform root = new GameObject("Regional Rig").transform;
            root.SetParent(mount, false);
            Vector3 step = mount.localPosition;
            root.localPosition = new Vector3(-step.x, HullShape.DeckY(hull) - step.y - design.DeckHeight * lengthScale, -step.z);
            root.localScale = new Vector3(beamScale, lengthScale, lengthScale);
            rigOnly = true;
            try { Build(region, root, 0); }
            finally { rigOnly = false; }
            if (sailCloth == null) return;
            foreach (Renderer part in root.GetComponentsInChildren<Renderer>())
                if (part.gameObject.name == "Sail") part.sharedMaterial = sailCloth;
        }

        /// <summary>Builds one vessel of the region under <paramref name="vessel"/>. <paramref name="variant"/> varies
        /// details between the boats of one harbour.</summary>
        public static void Build(ContinentRegion region, Transform vessel, int variant)
        {
            switch (region)
            {
                case ContinentRegion.Polynesia: VoyagingCanoe(vessel); break;
                case ContinentRegion.Africa: Dhow(vessel); break;
                case ContinentRegion.Iberia: Caravel(vessel); break;
                case ContinentRegion.China: Junk(vessel); break;
                case ContinentRegion.Japan: Bune(vessel); break;
                case ContinentRegion.Britain: Frigate(vessel); break;
                case ContinentRegion.America: Schooner(vessel); break;
                case ContinentRegion.Scandinavia: Longship(vessel, variant); break;
                case ContinentRegion.NorthPole: Whaler(vessel, variant); break;
            }
        }

        private static Design DesignOf(ContinentRegion region)
        {
            switch (region)
            {
                // The canoe's beam is its centre hull only, so its two outer hulls stand clear of a voxel hull as outriggers.
                case ContinentRegion.Polynesia: return new Design(7.6f, 1.2f, 0.45f);
                case ContinentRegion.Africa: return new Design(7f, 1.8f, 0.7f);
                case ContinentRegion.Iberia: return new Design(8f, 2.2f, 0.84f);
                case ContinentRegion.China: return new Design(8f, 2.4f, 0.8f);
                case ContinentRegion.Japan: return new Design(7.5f, 2f, 0.7f);
                case ContinentRegion.Britain: return new Design(10f, 2.6f, 1.05f);
                case ContinentRegion.America: return new Design(9f, 1.9f, 0.7f);
                case ContinentRegion.Scandinavia: return new Design(9f, 1.8f, 0.45f);
                default: return new Design(8f, 2.4f, 0.98f);
            }
        }

        // ───────────────────────────── Vessels ─────────────────────────────

        /// <summary>Two slender hulls joined by a deck platform, a small shelter and a crab-claw sail.</summary>
        private static void VoyagingCanoe(Transform v)
        {
            foreach (float x in new[] { -1.1f, 1.1f })
            {
                Box(v, "Outrigger Hull", new Vector3(x, 0.15f, 0f), new Vector3(0.45f, 0.5f, 6.6f), DarkTimber);
                Box(v, "Bow Tip", new Vector3(x, 0.5f, 3.4f), new Vector3(0.3f, 0.3f, 0.8f), DarkTimber, Quaternion.Euler(-30f, 0f, 0f));
                Box(v, "Stern Tip", new Vector3(x, 0.5f, -3.4f), new Vector3(0.3f, 0.3f, 0.8f), DarkTimber, Quaternion.Euler(30f, 0f, 0f));
            }
            Box(v, "Deck", new Vector3(0f, 0.45f, 0f), new Vector3(2.7f, 0.08f, 2.8f), PaleTimber);
            Box(v, "Shelter", new Vector3(0f, 0.8f, -0.6f), new Vector3(1f, 0.6f, 1.1f), new Color(0.72f, 0.6f, 0.36f));
            Box(v, "Thatch", new Vector3(0f, 1.15f, -0.6f), new Vector3(1.2f, 0.12f, 1.3f), new Color(0.6f, 0.48f, 0.25f));
            Mast(v, new Vector3(0f, 0.45f, 0.8f), 3.6f, DarkTimber);
            // The crab claw: two curving spars meeting low at the mast, the sail filling the V between them.
            Box(v, "Claw Spar", new Vector3(0f, 2.3f, 1.2f), new Vector3(0.06f, 3.6f, 0.06f), DarkTimber, Quaternion.Euler(18f, 0f, 0f));
            Box(v, "Claw Spar", new Vector3(0f, 2f, 0.1f), new Vector3(0.06f, 3.3f, 0.06f), DarkTimber, Quaternion.Euler(-22f, 0f, 0f));
            Box(v, "Sail", new Vector3(0f, 2.3f, 0.65f), new Vector3(0.03f, 2.8f, 1.5f), new Color(0.82f, 0.7f, 0.48f));
        }

        /// <summary>A raked single mast with a great triangular lateen sail; a raised stern.</summary>
        private static void Dhow(Transform v)
        {
            Hull(v, 1.8f, 1f, 7f, Timber, 1.3f);
            Box(v, "Stern Deck", new Vector3(0f, 0.85f, -2.9f), new Vector3(1.8f, 0.5f, 1.5f), DarkTimber);
            Box(v, "Mast", new Vector3(0f, 3f, 1.2f), new Vector3(0.12f, 5f, 0.12f), DarkTimber, Quaternion.Euler(-8f, 0f, 0f));
            Box(v, "Lateen Yard", new Vector3(0f, 3.6f, 0.9f), new Vector3(0.07f, 0.07f, 7f), DarkTimber, Quaternion.Euler(-32f, 0f, 0f));
            Box(v, "Sail", new Vector3(0f, 3f, 0.4f), new Vector3(0.03f, 2.6f, 4.6f), Canvas, Quaternion.Euler(-32f, 0f, 0f));
        }

        /// <summary>A high-sterned caravel: square sail with a red cross on the main, a lateen on the mizzen.</summary>
        private static void Caravel(Transform v)
        {
            Hull(v, 2.2f, 1.2f, 8f, Timber, 1.6f);
            Box(v, "Sterncastle", new Vector3(0f, 1.25f, -2.9f), new Vector3(2.2f, 1f, 2.3f), DarkTimber);
            Box(v, "Forecastle", new Vector3(0f, 1f, 3f), new Vector3(1.8f, 0.5f, 1.4f), DarkTimber);
            Mast(v, new Vector3(0f, 0.7f, 0.8f), 6f, DarkTimber);
            Transform sail = SquareSail(v, "Sail", new Vector3(0f, 4.2f, 0.85f), 3.2f, 3f, Canvas);
            Box(sail, "Cross", new Vector3(0f, 0f, 0f), new Vector3(0.18f, 0.85f, 1.6f), new Color(0.75f, 0.1f, 0.1f));
            Box(sail, "Cross", new Vector3(0f, 0.1f, 0f), new Vector3(0.75f, 0.16f, 1.6f), new Color(0.75f, 0.1f, 0.1f));
            Mast(v, new Vector3(0f, 1.75f, -2.6f), 4f, DarkTimber);
            Box(v, "Mizzen Lateen", new Vector3(0f, 3.8f, -2.7f), new Vector3(0.03f, 2f, 2.6f), Canvas, Quaternion.Euler(-30f, 0f, 0f));
        }

        /// <summary>A flat-bowed junk with a tall stern and three battened sails of red-brown matting.</summary>
        private static void Junk(Transform v)
        {
            HullBox(v, new Vector3(0f, 0.25f, 0f), new Vector3(2.4f, 1.1f, 8f), new Color(0.38f, 0.2f, 0.12f));
            Box(v, "Bow Transom", new Vector3(0f, 0.75f, 3.9f), new Vector3(2.2f, 0.9f, 0.3f), new Color(0.38f, 0.2f, 0.12f), Quaternion.Euler(20f, 0f, 0f));
            Box(v, "High Stern", new Vector3(0f, 1.3f, -3.3f), new Vector3(2.4f, 1.5f, 1.6f), new Color(0.55f, 0.15f, 0.1f));
            Box(v, "Stern Eye", new Vector3(0f, 1.5f, -4.12f), new Vector3(0.5f, 0.5f, 0.05f), new Color(0.9f, 0.75f, 0.3f));
            float[] masts = { 2.4f, 0.2f, -2f };
            float[] heights = { 4.5f, 6f, 4f };
            Color matting = new Color(0.62f, 0.28f, 0.16f);
            for (int i = 0; i < masts.Length; i++)
            {
                Mast(v, new Vector3(0f, 0.75f, masts[i]), heights[i], DarkTimber);
                Transform sail = SquareSail(v, i == 1 ? "Sail" : "Junk Sail", new Vector3(0f, 0.75f + heights[i] * 0.58f, masts[i] - 0.1f),
                    2.4f, heights[i] * 0.72f, matting);
                for (int b = -2; b <= 2; b++)
                    Box(sail, "Batten", new Vector3(0f, b * 0.2f, 0f), new Vector3(1.05f, 0.03f, 1.6f), DarkTimber);
            }
        }

        /// <summary>A light-timbered cargo ship with an upswept bow, a deckhouse and one broad striped square sail.</summary>
        private static void Bune(Transform v)
        {
            HullBox(v, new Vector3(0f, 0.2f, -0.3f), new Vector3(2f, 1f, 6.8f), PaleTimber);
            Box(v, "Swept Bow", new Vector3(0f, 0.85f, 3.4f), new Vector3(1.4f, 0.4f, 1.8f), PaleTimber, Quaternion.Euler(-28f, 0f, 0f));
            Box(v, "Deckhouse", new Vector3(0f, 1.05f, -2.4f), new Vector3(1.7f, 0.8f, 1.6f), new Color(0.5f, 0.38f, 0.25f));
            Box(v, "Roof", new Vector3(0f, 1.5f, -2.4f), new Vector3(1.9f, 0.1f, 1.8f), new Color(0.22f, 0.22f, 0.24f));
            Mast(v, new Vector3(0f, 0.7f, 0.4f), 6f, DarkTimber);
            Transform sail = SquareSail(v, "Sail", new Vector3(0f, 4f, 0.45f), 3.6f, 3.8f, Canvas);
            for (int s = -1; s <= 1; s++)
                Box(sail, "Stripe", new Vector3(s * 0.3f, 0f, 0f), new Vector3(0.05f, 1f, 1.6f), new Color(0.12f, 0.12f, 0.14f));
        }

        /// <summary>A dark-hulled three-masted frigate with a yellow gun stripe, gunports and stacked square sails.</summary>
        private static void Frigate(Transform v)
        {
            Hull(v, 2.6f, 1.5f, 10f, new Color(0.16f, 0.14f, 0.14f), 1.8f);
            Box(v, "Gun Stripe", new Vector3(0f, 0.8f, 0f), new Vector3(2.62f, 0.25f, 9.6f), new Color(0.85f, 0.7f, 0.25f));
            for (int i = 0; i < 6; i++)
                foreach (float side in new[] { -1f, 1f })
                    Box(v, "Gunport", new Vector3(side * 1.31f, 0.8f, -3.5f + i * 1.4f), new Vector3(0.04f, 0.18f, 0.3f), Color.black);
            Box(v, "Bowsprit", new Vector3(0f, 1.4f, 5.6f), new Vector3(0.1f, 0.1f, 3f), DarkTimber, Quaternion.Euler(-15f, 0f, 0f));
            float[] masts = { 2.8f, 0f, -2.8f };
            float[] heights = { 7.5f, 8.5f, 6.5f };
            for (int i = 0; i < masts.Length; i++)
            {
                Mast(v, new Vector3(0f, 0.9f, masts[i]), heights[i], DarkTimber);
                SquareSail(v, i == 1 ? "Sail" : "Course", new Vector3(0f, 0.9f + heights[i] * 0.45f, masts[i] + 0.05f), 3.4f, heights[i] * 0.3f, Canvas);
                SquareSail(v, "Topsail", new Vector3(0f, 0.9f + heights[i] * 0.8f, masts[i] + 0.05f), 2.6f, heights[i] * 0.22f, Canvas);
            }
            Box(v, "Ensign", new Vector3(0f, 2.4f, -5.2f), new Vector3(0.03f, 0.6f, 0.9f), new Color(0.7f, 0.1f, 0.12f));
        }

        /// <summary>A sleek two-masted schooner with raked masts, gaff sails and a long bowsprit.</summary>
        private static void Schooner(Transform v)
        {
            Hull(v, 1.9f, 1f, 9f, new Color(0.15f, 0.3f, 0.22f), 1.5f);
            Box(v, "Rail", new Vector3(0f, 0.72f, 0f), new Vector3(1.92f, 0.1f, 8.6f), new Color(0.92f, 0.92f, 0.88f));
            Box(v, "Bowsprit", new Vector3(0f, 1f, 5.5f), new Vector3(0.08f, 0.08f, 2.6f), PaleTimber, Quaternion.Euler(-10f, 0f, 0f));
            foreach (float z in new[] { 1.6f, -1.6f })
            {
                Box(v, "Raked Mast", new Vector3(0f, 4f, z), new Vector3(0.12f, 7f, 0.12f), PaleTimber, Quaternion.Euler(-6f, 0f, 0f));
                Box(v, z < 0f ? "Sail" : "Gaff Sail", new Vector3(0f, 3.6f, z - 1.4f), new Vector3(0.03f, 4.6f, 2.6f), Canvas);
            }
            Box(v, "Jib", new Vector3(0f, 3f, 4.2f), new Vector3(0.03f, 3.2f, 1.6f), Canvas, Quaternion.Euler(-28f, 0f, 0f));
        }

        /// <summary>A long, low clinker ship with curling prow and stern posts, a row of shields and a striped sail.</summary>
        private static void Longship(Transform v, int variant)
        {
            HullBox(v, new Vector3(0f, 0.15f, 0f), new Vector3(1.8f, 0.6f, 9f), DarkTimber);
            Box(v, "Strake", new Vector3(0f, 0.38f, 0f), new Vector3(1.85f, 0.12f, 8.8f), Timber);
            foreach (float end in new[] { 1f, -1f })
                for (int i = 0; i < 3; i++)
                    Box(v, end > 0f ? "Prow" : "Stern Post", new Vector3(0f, 0.55f + i * 0.4f, end * (4.6f + i * 0.25f - i * i * 0.12f)),
                        new Vector3(0.22f, 0.5f, 0.35f), DarkTimber, Quaternion.Euler(end * (-20f - i * 25f), 0f, 0f));
            Color[] paint = { new Color(0.75f, 0.12f, 0.1f), new Color(0.9f, 0.75f, 0.2f) };
            for (int i = 0; i < 7; i++)
                foreach (float side in new[] { -1f, 1f })
                {
                    GameObject shield = BoatshipsHumanoid.Part(PrimitiveType.Cylinder, "Shield", v,
                        new Vector3(side * 0.95f, 0.6f, -3f + i), new Vector3(0.6f, 0.03f, 0.6f), paint[(i + variant) % 2]);
                    shield.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                }
            Mast(v, new Vector3(0f, 0.4f, 0.3f), 5f, Timber);
            Transform sail = SquareSail(v, "Sail", new Vector3(0f, 3.4f, 0.35f), 3.4f, 2.6f, Canvas);
            for (int s = -1; s <= 1; s++)
                Box(sail, "Stripe", new Vector3(s * 0.33f, 0f, 0f), new Vector3(0.16f, 1f, 1.6f), new Color(0.72f, 0.12f, 0.1f));
        }

        /// <summary>A stout, ice-sheathed whaler with a whaleboat at her side, kayaks and ice floes about her.</summary>
        private static void Whaler(Transform v, int variant)
        {
            Hull(v, 2.4f, 1.4f, 8f, new Color(0.3f, 0.26f, 0.22f), 1.6f);
            Box(v, "Ice Sheathing", new Vector3(0f, 0.15f, 0f), new Vector3(2.45f, 0.35f, 7.8f), new Color(0.7f, 0.72f, 0.7f));
            Box(v, "Try-works", new Vector3(0f, 1.1f, 1.2f), new Vector3(1f, 0.5f, 0.9f), new Color(0.5f, 0.3f, 0.25f));
            foreach (float z in new[] { 1.8f, -1.6f })
            {
                Mast(v, new Vector3(0f, 0.9f, z), 6f, DarkTimber);
                SquareSail(v, z > 0f ? "Sail" : "Mizzen Sail", new Vector3(0f, 4f, z + 0.05f), 2.8f, 2.6f, new Color(0.75f, 0.74f, 0.7f));
            }
            Box(v, "Whaleboat", new Vector3(1.55f, 1.3f, -0.4f), new Vector3(0.5f, 0.3f, 3f), new Color(0.85f, 0.85f, 0.8f));
            // Kayaks and ice belong to the harbour scene, not to a ship at sea.
            if (rigOnly) return;
            Color skin = new Color(0.42f, 0.32f, 0.2f);
            Box(v, "Kayak", new Vector3(-2.6f, 0f, 1.5f), new Vector3(0.45f, 0.22f, 3.4f), skin, Quaternion.Euler(0f, 12f, 0f));
            if (variant == 0) Box(v, "Kayak", new Vector3(-3.4f, 0f, -1.8f), new Vector3(0.45f, 0.22f, 3.2f), skin, Quaternion.Euler(0f, -8f, 0f));
            Color ice = new Color(0.92f, 0.96f, 1f);
            BoatshipsHumanoid.Part(PrimitiveType.Cylinder, "Ice Floe", v, new Vector3(3.6f, 0f, 2.5f), new Vector3(2.2f, 0.12f, 1.6f), ice);
            BoatshipsHumanoid.Part(PrimitiveType.Cylinder, "Ice Floe", v, new Vector3(-4.2f, 0f, -4f), new Vector3(1.6f, 0.1f, 2.4f), ice);
        }

        // ───────────────────────────── Parts ─────────────────────────────

        /// <summary>A box hull with a pointed bow (a square turned edge-on); left out on a voxel hull.</summary>
        private static void Hull(Transform v, float beam, float depth, float length, Color color, float bowSize)
        {
            if (rigOnly) return;
            Box(v, "Hull", new Vector3(0f, depth * 0.2f, -bowSize * 0.25f), new Vector3(beam, depth, length - bowSize * 0.5f), color);
            Box(v, "Bow", new Vector3(0f, depth * 0.2f, length * 0.5f - bowSize * 0.75f), new Vector3(beam * 0.71f, depth, beam * 0.71f), color,
                Quaternion.Euler(0f, 45f, 0f));
        }

        /// <summary>A plain box hull; left out on a voxel hull.</summary>
        private static void HullBox(Transform v, Vector3 position, Vector3 scale, Color color)
        {
            if (!rigOnly) Box(v, "Hull", position, scale, color);
        }

        private static void Mast(Transform v, Vector3 foot, float height, Color color) =>
            Box(v, "Mast", foot + Vector3.up * (height * 0.5f), new Vector3(0.13f, height, 0.13f), color);

        /// <summary>A square sail hung athwartships (across the ship). Returns it, so decorations can be laid on it in its
        /// unit space (x, y in −0.5 … 0.5; a z scale above 1 shows on both faces of the cloth).</summary>
        private static Transform SquareSail(Transform v, string name, Vector3 centre, float width, float height, Color color)
        {
            Box(v, "Yard", centre + Vector3.up * (height * 0.5f), new Vector3(width + 0.3f, 0.08f, 0.08f), DarkTimber);
            GameObject sail = Box(v, name, centre + Vector3.forward * 0.08f, new Vector3(width, height, 0.04f), color);
            return sail.transform;
        }

        private static GameObject Box(Transform parent, string name, Vector3 position, Vector3 scale, Color color) =>
            BoatshipsHumanoid.Part(PrimitiveType.Cube, name, parent, position, scale, color);

        private static GameObject Box(Transform parent, string name, Vector3 position, Vector3 scale, Color color, Quaternion rotation)
        {
            GameObject part = Box(parent, name, position, scale, color);
            part.transform.localRotation = rotation;
            return part;
        }
    }
}
