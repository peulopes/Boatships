using UnityEngine;

namespace Boatships
{
    /// <summary>The globe's hand-placed shapes. Coordinates are map fractions: u runs west to east and v south to north,
    /// both 0–1 across the world (0.01 is about 82 m). Land shapes blend into each other; seas and straits are carved out
    /// afterwards, and straits keep their width because no coastline noise reaches them. Straits are at least 90 m wide,
    /// so the sea-lane grid always finds a way through.</summary>
    public sealed partial class GlobeGeography
    {
        private enum PieceRole : byte { Land, Sea, Strait }

        /// <summary>One authored shape: an ellipse (blob) or a tapered stroke, in map fractions.</summary>
        private readonly struct Shape
        {
            public readonly PieceRole Role;
            public readonly bool Stroke;
            public readonly float U1, V1, U2, V2, R1, R2, Angle;

            public Shape(PieceRole role, bool stroke, float u1, float v1, float u2, float v2, float r1, float r2, float angle)
            { Role = role; Stroke = stroke; U1 = u1; V1 = v1; U2 = u2; V2 = v2; R1 = r1; R2 = r2; Angle = angle; }
        }

        /// <summary>A shape in world metres, with the box beyond which it cannot change the stored distances.</summary>
        private readonly struct Piece
        {
            public readonly PieceRole Role;
            private readonly bool stroke;
            private readonly Vector2 a, b;
            public readonly float R1;
            private readonly float r2, cos, sin;
            private readonly float minX, minZ, maxX, maxZ;

            public Piece(Shape shape, float side)
            {
                Role = shape.Role;
                stroke = shape.Stroke;
                a = new Vector2((shape.U1 - 0.5f) * side, (shape.V1 - 0.5f) * side);
                R1 = shape.R1 * side;
                r2 = shape.R2 * side;
                float radians = shape.Angle * Mathf.Deg2Rad;
                cos = Mathf.Cos(radians); sin = Mathf.Sin(radians);
                if (stroke)
                {
                    b = new Vector2((shape.U2 - 0.5f) * side, (shape.V2 - 0.5f) * side);
                    float reach = Mathf.Max(R1, r2) + MaxOffshore;
                    minX = Mathf.Min(a.x, b.x) - reach; maxX = Mathf.Max(a.x, b.x) + reach;
                    minZ = Mathf.Min(a.y, b.y) - reach; maxZ = Mathf.Max(a.y, b.y) + reach;
                }
                else
                {
                    b = Vector2.zero;
                    float reach = Mathf.Max(R1, r2) + MaxOffshore;
                    minX = a.x - reach; maxX = a.x + reach;
                    minZ = a.y - reach; maxZ = a.y + reach;
                }
            }

            public bool Reaches(float x, float z) => x >= minX && x <= maxX && z >= minZ && z <= maxZ;

            /// <summary>Metres inside the shape (negative outside); exact for strokes, a close estimate for ellipses.</summary>
            public float Inland(float x, float z)
            {
                if (stroke)
                {
                    Vector2 pa = new Vector2(x - a.x, z - a.y), ba = b - a;
                    float t = Mathf.Clamp01(Vector2.Dot(pa, ba) / Mathf.Max(1e-4f, ba.sqrMagnitude));
                    return Mathf.Lerp(R1, r2, t) - (pa - ba * t).magnitude;
                }
                float dx = x - a.x, dz = z - a.y;
                float px = dx * cos + dz * sin, pz = -dx * sin + dz * cos;
                float k0 = Mathf.Sqrt(px * px / (R1 * R1) + pz * pz / (r2 * r2));
                if (k0 < 1e-4f) return Mathf.Min(R1, r2);
                float k1 = Mathf.Sqrt(px * px / (R1 * R1 * R1 * R1) + pz * pz / (r2 * r2 * r2 * r2));
                return -k0 * (k0 - 1f) / k1;
            }
        }

        private static Shape Land(float u, float v, float ru, float rv, float angle = 0f) =>
            new Shape(PieceRole.Land, false, u, v, 0f, 0f, ru, rv, angle);
        private static Shape Ridge(float u1, float v1, float u2, float v2, float r1, float r2 = -1f) =>
            new Shape(PieceRole.Land, true, u1, v1, u2, v2, r1, r2 < 0f ? r1 : r2, 0f);
        private static Shape Sea(float u, float v, float ru, float rv) =>
            new Shape(PieceRole.Sea, false, u, v, 0f, 0f, ru, rv, 0f);
        private static Shape Channel(float u1, float v1, float u2, float v2, float r) =>
            new Shape(PieceRole.Sea, true, u1, v1, u2, v2, r, r, 0f);
        private static Shape Strait(float u1, float v1, float u2, float v2, float r) =>
            new Shape(PieceRole.Strait, true, u1, v1, u2, v2, r, r, 0f);

        private static Piece[] CompilePieces(float side)
        {
            var pieces = new Piece[Shapes.Length];
            for (int i = 0; i < Shapes.Length; i++) pieces[i] = new Piece(Shapes[i], side);
            return pieces;
        }

        private static readonly Shape[] Shapes =
        {
            // ── The Arctic: an ice shelf across the top, islands below it and the Northwest Passage between.
            Ridge(-0.05f, 0.99f, 1.05f, 0.99f, 0.045f),
            Land(0.06f, 0.955f, 0.05f, 0.02f), Land(0.62f, 0.95f, 0.06f, 0.02f),
            Land(0.80f, 0.945f, 0.07f, 0.025f), Land(0.93f, 0.95f, 0.05f, 0.02f),
            Land(0.15f, 0.92f, 0.035f, 0.012f, 10f), Land(0.225f, 0.925f, 0.028f, 0.011f, -15f), Land(0.255f, 0.905f, 0.012f, 0.009f),
            Land(0.535f, 0.922f, 0.012f, 0.01f),                          // Svalbard
            Ridge(0.655f, 0.895f, 0.675f, 0.93f, 0.006f),                 // Novaya Zemlya
            // ── Greenland and Iceland.
            Land(0.335f, 0.885f, 0.042f, 0.055f), Ridge(0.33f, 0.83f, 0.345f, 0.94f, 0.03f),
            Land(0.405f, 0.845f, 0.02f, 0.012f),
            // ── North America.
            Land(0.17f, 0.75f, 0.10f, 0.11f), Land(0.16f, 0.86f, 0.10f, 0.035f),
            Ridge(0.025f, 0.865f, 0.11f, 0.86f, 0.035f),                  // Alaska
            Ridge(0.02f, 0.83f, 0.07f, 0.815f, 0.008f),                   // the Aleutian arm
            Land(0.245f, 0.79f, 0.035f, 0.035f),                          // Labrador
            Ridge(0.235f, 0.77f, 0.245f, 0.665f, 0.032f),                 // the eastern seaboard
            Land(0.29f, 0.765f, 0.011f, 0.009f),                          // Newfoundland
            Ridge(0.228f, 0.64f, 0.238f, 0.588f, 0.009f),                 // Florida
            Ridge(0.085f, 0.80f, 0.115f, 0.66f, 0.04f),                   // the Pacific coast
            Ridge(0.12f, 0.665f, 0.165f, 0.57f, 0.035f, 0.022f),          // Mexico
            Ridge(0.165f, 0.575f, 0.205f, 0.522f, 0.014f),                // Central America
            Ridge(0.205f, 0.522f, 0.235f, 0.497f, 0.009f),
            Land(0.19f, 0.562f, 0.011f, 0.011f),                          // Yucatán
            Sea(0.195f, 0.815f, 0.035f, 0.035f),                          // Hudson Bay
            Strait(0.215f, 0.835f, 0.275f, 0.862f, 0.008f),               // Hudson Strait
            Sea(0.19f, 0.61f, 0.028f, 0.024f),                            // Gulf of Mexico
            // ── The Caribbean.
            Ridge(0.215f, 0.562f, 0.262f, 0.553f, 0.0065f),               // Cuba
            Land(0.282f, 0.548f, 0.012f, 0.0065f), Land(0.302f, 0.545f, 0.005f, 0.003f),
            Strait(0.222f, 0.5715f, 0.25f, 0.5715f, 0.0055f),             // Florida Strait
            Strait(0.222f, 0.488f, 0.242f, 0.518f, 0.0065f),              // the Isthmus Channel, Atlantic to Pacific
            // ── South America.
            Ridge(0.25f, 0.468f, 0.315f, 0.462f, 0.022f),
            Ridge(0.245f, 0.455f, 0.236f, 0.39f, 0.022f),                 // the Andean coast
            Ridge(0.236f, 0.39f, 0.262f, 0.27f, 0.028f),
            Land(0.29f, 0.405f, 0.06f, 0.065f), Land(0.335f, 0.395f, 0.03f, 0.04f),
            Ridge(0.268f, 0.29f, 0.272f, 0.10f, 0.04f, 0.012f),           // the southern cone
            Land(0.29f, 0.22f, 0.025f, 0.05f), Land(0.318f, 0.13f, 0.008f, 0.006f),
            // ── Europe.
            Land(0.468f, 0.655f, 0.025f, 0.024f),                         // Iberia
            Land(0.495f, 0.70f, 0.026f, 0.028f),                          // France
            Land(0.54f, 0.715f, 0.04f, 0.03f), Land(0.61f, 0.755f, 0.07f, 0.07f),
            Ridge(0.525f, 0.732f, 0.555f, 0.744f, 0.013f),                // the Low Countries and German coast
            Ridge(0.538f, 0.745f, 0.538f, 0.768f, 0.0065f),               // Jutland
            Ridge(0.538f, 0.69f, 0.558f, 0.645f, 0.0085f),                // Italy
            Land(0.556f, 0.638f, 0.0065f, 0.005f), Land(0.528f, 0.655f, 0.005f, 0.009f),
            Ridge(0.562f, 0.70f, 0.578f, 0.648f, 0.013f),                 // the Balkans
            Land(0.598f, 0.627f, 0.01f, 0.0035f),                         // Crete
            Land(0.632f, 0.66f, 0.032f, 0.016f),                          // Anatolia
            Ridge(0.472f, 0.752f, 0.476f, 0.81f, 0.011f), Land(0.48f, 0.757f, 0.015f, 0.0105f), // Britain
            Land(0.436f, 0.768f, 0.009f, 0.012f),                         // Ireland
            Ridge(0.52f, 0.795f, 0.552f, 0.875f, 0.015f),                 // Norway
            Land(0.57f, 0.825f, 0.02f, 0.045f), Land(0.595f, 0.84f, 0.02f, 0.035f), Land(0.585f, 0.885f, 0.03f, 0.015f),
            Channel(0.47f, 0.62f, 0.54f, 0.618f, 0.009f),                 // the Mediterranean
            Channel(0.54f, 0.618f, 0.635f, 0.615f, 0.011f),
            Strait(0.43f, 0.626f, 0.478f, 0.623f, 0.0062f),               // Gibraltar
            Sea(0.597f, 0.652f, 0.007f, 0.012f),                          // the Aegean
            Strait(0.597f, 0.664f, 0.606f, 0.688f, 0.004f),               // the Bosporus
            Sea(0.625f, 0.692f, 0.025f, 0.011f),                          // the Black Sea
            Strait(0.45f, 0.737f, 0.51f, 0.737f, 0.006f),                 // the English Channel
            Sea(0.575f, 0.77f, 0.018f, 0.012f),                           // the Baltic
            Channel(0.592f, 0.78f, 0.6f, 0.85f, 0.008f),
            Strait(0.535f, 0.782f, 0.565f, 0.772f, 0.004f),               // the Danish straits
            // ── Africa and Arabia.
            Ridge(0.455f, 0.597f, 0.62f, 0.597f, 0.02f),
            Land(0.478f, 0.52f, 0.048f, 0.07f), Land(0.56f, 0.45f, 0.075f, 0.12f),
            Ridge(0.625f, 0.50f, 0.675f, 0.47f, 0.018f),                  // the Horn
            Ridge(0.622f, 0.43f, 0.605f, 0.22f, 0.038f),                  // the Swahili coast
            Land(0.567f, 0.25f, 0.045f, 0.08f),
            Ridge(0.565f, 0.23f, 0.553f, 0.155f, 0.03f, 0.012f),          // the Cape
            Sea(0.505f, 0.43f, 0.03f, 0.026f),                            // Gulf of Guinea
            Ridge(0.693f, 0.30f, 0.68f, 0.215f, 0.012f),                  // Madagascar
            Land(0.665f, 0.56f, 0.025f, 0.035f),                          // Arabia
            Strait(0.64f, 0.585f, 0.652f, 0.535f, 0.0055f),               // the Red Sea
            Strait(0.652f, 0.535f, 0.70f, 0.515f, 0.006f),                // Bab-el-Mandeb
            Land(0.715f, 0.635f, 0.035f, 0.035f),                         // Persia
            Strait(0.67f, 0.605f, 0.698f, 0.585f, 0.006f),                // the Persian Gulf
            // ── Asia.
            Ridge(0.735f, 0.60f, 0.738f, 0.45f, 0.026f, 0.008f),          // India
            Land(0.748f, 0.44f, 0.005f, 0.007f),                          // Ceylon
            Land(0.79f, 0.65f, 0.07f, 0.05f), Land(0.76f, 0.83f, 0.17f, 0.09f), Land(0.85f, 0.72f, 0.05f, 0.05f),
            Ridge(0.81f, 0.60f, 0.822f, 0.49f, 0.02f),                    // Indochina
            Ridge(0.822f, 0.49f, 0.826f, 0.425f, 0.0075f),                // the Malay peninsula
            Land(0.845f, 0.625f, 0.045f, 0.055f),                         // China
            Ridge(0.82f, 0.575f, 0.865f, 0.585f, 0.012f), Ridge(0.865f, 0.585f, 0.872f, 0.67f, 0.012f),
            Land(0.835f, 0.553f, 0.006f, 0.005f),                         // Hainan
            Land(0.895f, 0.598f, 0.005f, 0.011f),                         // Taiwan
            Land(0.88f, 0.73f, 0.045f, 0.035f),                           // Manchuria
            Ridge(0.905f, 0.692f, 0.906f, 0.648f, 0.0085f),               // Korea
            Sea(0.89f, 0.668f, 0.006f, 0.018f),                           // the Yellow Sea
            Ridge(0.955f, 0.84f, 0.968f, 0.785f, 0.011f),                 // Kamchatka
            // ── Japan.
            Land(0.934f, 0.632f, 0.0065f, 0.01f),                         // Kyushu
            Ridge(0.946f, 0.652f, 0.967f, 0.695f, 0.0085f), Ridge(0.967f, 0.695f, 0.971f, 0.73f, 0.007f), // Honshu
            Land(0.978f, 0.755f, 0.011f, 0.01f),                          // Hokkaido
            Strait(0.921f, 0.615f, 0.921f, 0.66f, 0.004f),                // the Korea Strait
            // ── The Indies.
            Ridge(0.783f, 0.455f, 0.82f, 0.395f, 0.0085f),                // Sumatra
            Strait(0.80f, 0.468f, 0.822f, 0.408f, 0.0045f),               // the Strait of Malacca
            Ridge(0.836f, 0.383f, 0.875f, 0.376f, 0.0055f),               // Java
            Land(0.866f, 0.43f, 0.018f, 0.019f),                          // Borneo
            Land(0.895f, 0.42f, 0.006f, 0.012f),                          // Sulawesi
            Ridge(0.90f, 0.50f, 0.905f, 0.468f, 0.0065f), Ridge(0.903f, 0.458f, 0.912f, 0.44f, 0.0055f), // the Philippines
            Ridge(0.915f, 0.39f, 0.975f, 0.372f, 0.012f, 0.009f),         // New Guinea
            // ── Polynesia: high islands across the southern ocean, and Aotearoa.
            Land(0.862f, 0.222f, 0.011f, 0.009f),                         // Raiatea
            Land(0.79f, 0.31f, 0.007f, 0.006f), Land(0.802f, 0.302f, 0.004f, 0.003f),
            Land(0.915f, 0.27f, 0.007f, 0.005f), Land(0.94f, 0.245f, 0.005f, 0.004f),
            Land(0.82f, 0.16f, 0.006f, 0.005f), Land(0.76f, 0.215f, 0.006f, 0.005f),
            Ridge(0.945f, 0.16f, 0.958f, 0.122f, 0.0075f), Ridge(0.938f, 0.11f, 0.915f, 0.068f, 0.009f),
        };

        /// <summary>A circle on the map with a weight (a chance, or how strongly a nation claims it).</summary>
        private readonly struct Zone
        {
            public readonly float U, V, Radius, Weight;
            public readonly ContinentRegion Region;

            public Zone(float u, float v, float radius, float weight, ContinentRegion region = ContinentRegion.None)
            { U = u; V = v; Radius = radius; Weight = weight; Region = region; }
        }

        /// <summary>Where island volcanoes are common, with the chance an island there is one.</summary>
        private static readonly Zone[] VolcanicZones =
        {
            new Zone(0.95f, 0.68f, 0.06f, 0.45f), new Zone(0.405f, 0.845f, 0.04f, 0.6f), new Zone(0.31f, 0.535f, 0.03f, 0.5f),
            new Zone(0.86f, 0.395f, 0.06f, 0.4f), new Zone(0.86f, 0.22f, 0.13f, 0.35f), new Zone(0.597f, 0.648f, 0.02f, 0.35f),
            new Zone(0.435f, 0.585f, 0.02f, 0.5f), new Zone(0.905f, 0.47f, 0.03f, 0.4f), new Zone(0.795f, 0.305f, 0.03f, 0.6f),
            new Zone(0.965f, 0.80f, 0.03f, 0.5f)
        };

        /// <summary>Where islands crowd together, with the chance a sea cell there holds one.</summary>
        private static readonly Zone[] Archipelagos =
        {
            new Zone(0.27f, 0.55f, 0.06f, 0.5f),   // the Caribbean
            new Zone(0.24f, 0.585f, 0.025f, 0.5f), // the Bahamas
            new Zone(0.597f, 0.645f, 0.02f, 0.6f), // the Aegean
            new Zone(0.40f, 0.67f, 0.025f, 0.45f), // the Azores
            new Zone(0.435f, 0.585f, 0.02f, 0.45f), new Zone(0.41f, 0.53f, 0.018f, 0.45f), // Canaries, Cape Verde
            new Zone(0.665f, 0.33f, 0.03f, 0.4f),  // Zanzibar and the Comoros
            new Zone(0.725f, 0.40f, 0.025f, 0.45f),// the Maldives
            new Zone(0.86f, 0.42f, 0.07f, 0.4f),   // the Indies
            new Zone(0.91f, 0.60f, 0.02f, 0.45f),  // the Ryukyus
            new Zone(0.86f, 0.22f, 0.12f, 0.38f),  // Polynesia
            new Zone(0.91f, 0.31f, 0.06f, 0.3f),
            new Zone(0.50f, 0.81f, 0.02f, 0.45f),  // the Norwegian skerries
            new Zone(0.46f, 0.80f, 0.02f, 0.45f),  // the Scottish isles
            new Zone(0.20f, 0.90f, 0.08f, 0.3f), new Zone(0.55f, 0.90f, 0.05f, 0.3f), // Arctic islands
            new Zone(0.065f, 0.78f, 0.03f, 0.4f),  // Haida Gwaii and the Pacific north-west
            new Zone(0.245f, 0.17f, 0.02f, 0.35f), // the Chilean fjords
            new Zone(0.50f, 0.635f, 0.03f, 0.3f),  // the western Mediterranean
            new Zone(0.575f, 0.785f, 0.02f, 0.4f)  // the Baltic
        };

        /// <summary>Each nation's home waters: ports inside are theirs, and ships there sail their vessels. Seas between
        /// the circles belong to whichever nation's circle is relatively nearest.</summary>
        private static readonly Zone[] Claims =
        {
            new Zone(0.86f, 0.21f, 0.12f, 1f, ContinentRegion.Polynesia), new Zone(0.94f, 0.12f, 0.05f, 1f, ContinentRegion.Polynesia),
            new Zone(0.79f, 0.30f, 0.04f, 1f, ContinentRegion.Polynesia),
            new Zone(0.64f, 0.33f, 0.07f, 1f, ContinentRegion.Africa), new Zone(0.67f, 0.43f, 0.05f, 1f, ContinentRegion.Africa),
            new Zone(0.67f, 0.25f, 0.04f, 1f, ContinentRegion.Africa),
            new Zone(0.45f, 0.65f, 0.05f, 1f, ContinentRegion.Iberia), new Zone(0.405f, 0.665f, 0.035f, 1f, ContinentRegion.Iberia),
            new Zone(0.435f, 0.59f, 0.03f, 1f, ContinentRegion.Iberia), new Zone(0.50f, 0.635f, 0.03f, 1f, ContinentRegion.Iberia),
            new Zone(0.87f, 0.585f, 0.055f, 1f, ContinentRegion.China), new Zone(0.84f, 0.535f, 0.04f, 1f, ContinentRegion.China),
            new Zone(0.885f, 0.64f, 0.03f, 1f, ContinentRegion.China),
            new Zone(0.945f, 0.665f, 0.05f, 1f, ContinentRegion.Japan), new Zone(0.91f, 0.60f, 0.03f, 1f, ContinentRegion.Japan),
            new Zone(0.975f, 0.745f, 0.03f, 1f, ContinentRegion.Japan),
            new Zone(0.48f, 0.765f, 0.045f, 1f, ContinentRegion.Britain), new Zone(0.455f, 0.80f, 0.025f, 1f, ContinentRegion.Britain),
            new Zone(0.217f, 0.39f, 0.07f, 1f, ContinentRegion.America), new Zone(0.07f, 0.78f, 0.05f, 1f, ContinentRegion.America),
            new Zone(0.27f, 0.55f, 0.05f, 1f, ContinentRegion.America),
            new Zone(0.51f, 0.80f, 0.045f, 1f, ContinentRegion.Scandinavia), new Zone(0.575f, 0.785f, 0.03f, 1f, ContinentRegion.Scandinavia),
            new Zone(0.405f, 0.845f, 0.025f, 1f, ContinentRegion.Scandinavia),
            new Zone(0.31f, 0.88f, 0.07f, 1f, ContinentRegion.NorthPole), new Zone(0.20f, 0.91f, 0.07f, 1f, ContinentRegion.NorthPole),
            new Zone(0.55f, 0.92f, 0.04f, 1f, ContinentRegion.NorthPole), new Zone(0.75f, 0.93f, 0.08f, 1f, ContinentRegion.NorthPole)
        };

        /// <summary>Where each nation's capital stands (map fractions) and which way its harbour faces (compass degrees).</summary>
        private static readonly (ContinentRegion Region, float U, float V, float Bearing)[] Capitals =
        {
            (ContinentRegion.Polynesia, 0.862f, 0.231f, 0f),
            (ContinentRegion.Africa, 0.650f, 0.335f, 90f),
            (ContinentRegion.Iberia, 0.445f, 0.650f, 270f),
            (ContinentRegion.China, 0.872f, 0.589f, 120f),
            (ContinentRegion.Japan, 0.952f, 0.648f, 160f),
            (ContinentRegion.Britain, 0.493f, 0.757f, 90f),
            (ContinentRegion.America, 0.217f, 0.400f, 270f),
            (ContinentRegion.Scandinavia, 0.508f, 0.806f, 270f),
            (ContinentRegion.NorthPole, 0.295f, 0.880f, 270f)
        };
    }
}
