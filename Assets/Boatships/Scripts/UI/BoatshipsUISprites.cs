using UnityEngine;

namespace Boatships
{
    /// <summary>The UI kit's low-poly art, drawn once into one small atlas so every themed image batches together:
    /// chamfered planks with flat bevel facets, brass trim rings (the panel ring has corner rivets), faceted gems,
    /// a hull and a pennant for the ship emblem, plus a faceted twilight-sea backdrop for the full-screen menus.
    /// Shapes are grey so an Image's colour tints them; their facets darken it, never brighten it.</summary>
    internal static class BoatshipsUISprites
    {
        private const int Cell = 68;   // 64 px of art and a 2 px transparent gutter, so bilinear sampling never bleeds
        private const int Art = 64;
        private const int Gutter = 2;
        private const int Columns = 4;
        private const int Rows = 2;
        private const float Bevel = 4f;
        private const float PlankChamfer = 8f;
        private const float PanelChamfer = 12f;
        private const float Diagonal = 0.70710678f;

        private static Texture2D atlas;
        private static Texture2D backdrop;
        private static Sprite plank, trim, panelTrim, circle, triangle, diamond, hull, pennant;

        private delegate void PixelShader(float x, float y, out float shade, out float alpha);

        /// <summary>A raised plank with cut corners (buttons, panels, fields). Slice it.</summary>
        public static Sprite Plank { get { Ensure(); return plank; } }
        /// <summary>A thin brass ring that follows the plank's outline (buttons). Slice it.</summary>
        public static Sprite Trim { get { Ensure(); return trim; } }
        /// <summary>A heavier ring with a rivet in each corner (panels and cards). Slice it.</summary>
        public static Sprite PanelTrim { get { Ensure(); return panelTrim; } }
        public static Sprite Circle { get { Ensure(); return circle; } }
        /// <summary>Upward-pointing ship arrow for map markers.</summary>
        public static Sprite Triangle { get { Ensure(); return triangle; } }
        /// <summary>A four-facet gem (stepper nodes, skill pips, island markers, slider knobs).</summary>
        public static Sprite Diamond { get { Ensure(); return diamond; } }
        public static Sprite Hull { get { Ensure(); return hull; } }
        /// <summary>A swallow-tailed flag.</summary>
        public static Sprite Pennant { get { Ensure(); return pennant; } }

        /// <summary>Faceted dusk sky over a dark sea, for the main menu and character creation.</summary>
        public static Texture2D Backdrop => backdrop != null ? backdrop : (backdrop = DrawBackdrop());

        /// <summary>True for sprites of this atlas (already themed, so restyling keeps their colour).</summary>
        public static bool IsKit(Sprite sprite) => sprite != null && atlas != null && sprite.texture == atlas;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCaches()
        {
            // With domain reload off, the last play session's (destroyed) textures would otherwise be reused.
            atlas = null; backdrop = null;
            plank = trim = panelTrim = circle = triangle = diamond = hull = pennant = null;
        }

        // ───────────────────────────── Atlas ─────────────────────────────

        private static void Ensure()
        {
            if (atlas != null) return;
            int width = Cell * Columns, height = Cell * Rows;
            atlas = new Texture2D(width, height, TextureFormat.RGBA32, false)
                { name = "Boatships UI Atlas", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var pixels = new Color32[width * height];
            Draw(pixels, 0, 0, PlankPixel);
            Draw(pixels, 1, 0, TrimPixel);
            Draw(pixels, 2, 0, PanelTrimPixel);
            Draw(pixels, 3, 0, CirclePixel);
            Draw(pixels, 0, 1, TrianglePixel);
            Draw(pixels, 1, 1, DiamondPixel);
            Draw(pixels, 2, 1, HullPixel);
            Draw(pixels, 3, 1, PennantPixel);
            atlas.SetPixels32(pixels);
            atlas.Apply(false, true);
            plank = Slice(0, 0, 12f);
            trim = Slice(1, 0, 12f);
            panelTrim = Slice(2, 0, 20f);
            circle = Slice(3, 0, 0f);
            triangle = Slice(0, 1, 0f);
            diamond = Slice(1, 1, 0f);
            hull = Slice(2, 1, 0f);
            pennant = Slice(3, 1, 0f);
        }

        private static void Draw(Color32[] pixels, int column, int row, PixelShader shader)
        {
            int stride = Cell * Columns;
            int originX = column * Cell + Gutter, originY = row * Cell + Gutter;
            for (int y = 0; y < Art; y++)
            for (int x = 0; x < Art; x++)
            {
                shader(x + 0.5f, y + 0.5f, out float shade, out float alpha);
                byte grey = (byte)(Mathf.Clamp01(shade) * 255f);
                pixels[(originY + y) * stride + originX + x] = new Color32(grey, grey, grey, (byte)(Mathf.Clamp01(alpha) * 255f));
            }
        }

        private static Sprite Slice(int column, int row, float border)
        {
            var rect = new Rect(column * Cell + Gutter, row * Cell + Gutter, Art, Art);
            Sprite sprite = Sprite.Create(atlas, rect, new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
                new Vector4(border, border, border, border));
            sprite.name = "Boatships UI " + column + "," + row;
            return sprite;
        }

        // ───────────────────────────── Shapes (x, y in 0..64, y up) ─────────────────────────────

        /// <summary>Distance inside a 64 px square with its corners cut at 45°; negative outside.</summary>
        private static float ChamferDistance(float x, float y, float chamfer)
        {
            float dx = Mathf.Abs(x - 32f), dy = Mathf.Abs(y - 32f);
            return Mathf.Min(32f - dx, Mathf.Min(32f - dy, (64f - chamfer - dx - dy) * Diagonal));
        }

        private static void PlankPixel(float x, float y, out float shade, out float alpha)
        {
            float top = 64f - y, bottom = y, side = Mathf.Min(x, 64f - x);
            float corner = (64f - PlankChamfer - Mathf.Abs(x - 32f) - Mathf.Abs(y - 32f)) * Diagonal;
            float edge = Mathf.Min(Mathf.Min(top, bottom), Mathf.Min(side, corner));
            alpha = edge + 0.5f;
            // Flat facets of a raised plank: lit top, shaded sides, dark underside, a slightly sunken face.
            if (edge >= Bevel) shade = 0.94f;
            else if (edge == corner) shade = y > 32f ? 0.9f : 0.7f;
            else if (edge == top) shade = 1f;
            else if (edge == bottom) shade = 0.62f;
            else shade = 0.8f;
        }

        private static void TrimPixel(float x, float y, out float shade, out float alpha)
        {
            float edge = ChamferDistance(x, y, PlankChamfer);
            const float thickness = 3f;
            alpha = Mathf.Min(edge + 0.5f, thickness - edge + 0.5f);
            shade = edge < 1f ? 0.45f : 1f;
        }

        private static void PanelTrimPixel(float x, float y, out float shade, out float alpha)
        {
            float edge = ChamferDistance(x, y, PanelChamfer);
            const float thickness = 4f;
            alpha = Mathf.Min(edge + 0.5f, thickness - edge + 0.5f);
            shade = edge < 1.2f ? 0.45f : 1f;
            // A rivet on each cut corner, folded so one test covers all four.
            float fx = Mathf.Min(x, 64f - x) - 7.4f, fy = Mathf.Min(y, 64f - y) - 7.4f;
            float rivet = 4.2f - (Mathf.Abs(fx) + Mathf.Abs(fy));
            if (rivet + 0.5f <= alpha) return;
            alpha = rivet + 0.5f;
            shade = rivet < 1.2f ? 0.45f : fx + fy > 0f ? 0.8f : 1f;
        }

        private static void CirclePixel(float x, float y, out float shade, out float alpha)
        {
            shade = 1f;
            alpha = 31.5f - new Vector2(x - 32f, y - 32f).magnitude + 0.5f;
        }

        private static void TrianglePixel(float x, float y, out float shade, out float alpha)
        {
            float u = x / Art, v = y / Art;
            float halfWidth = (1f - v) * 0.42f;
            float inside = Mathf.Min(halfWidth - Mathf.Abs(u - 0.5f), Mathf.Min(v - 0.06f, 0.96f - v));
            float notch = v < 0.3f ? Mathf.Abs(u - 0.5f) - (0.3f - v) * 0.9f : 1f;
            shade = 1f;
            alpha = Mathf.Min(inside, notch) * 40f;
        }

        private static void DiamondPixel(float x, float y, out float shade, out float alpha)
        {
            float dx = x - 32f, dy = y - 32f;
            float reach = Mathf.Abs(dx) + Mathf.Abs(dy);
            alpha = (30f - reach) * Diagonal + 0.5f;
            if (reach < 13f) shade = 0.96f;
            else if (dy >= 0f) shade = dx < 0f ? 1f : 0.84f;
            else shade = dx < 0f ? 0.78f : 0.64f;
        }

        private static void HullPixel(float x, float y, out float shade, out float alpha)
        {
            const float keel = 16f, rail = 46f;
            float halfWidth = Mathf.Lerp(18f, 31f, (y - keel) / (rail - keel));
            float edge = Mathf.Min(Mathf.Min(y - keel, rail - y), (halfWidth - Mathf.Abs(x - 32f)) * 0.92f);
            alpha = edge + 0.5f;
            shade = y > 40f ? 1f : y < 24f ? 0.62f : 0.8f;
        }

        private static void PennantPixel(float x, float y, out float shade, out float alpha)
        {
            float tail = x > 46f ? (Mathf.Abs(y - 32f) - (x - 46f)) * Diagonal : 64f;
            float edge = Mathf.Min(Mathf.Min(x - 4f, 60f - x), Mathf.Min(Mathf.Min(y - 18f, 46f - y), tail));
            alpha = edge + 0.5f;
            shade = y >= 32f ? 1f : 0.8f;
        }

        // ───────────────────────────── Backdrop ─────────────────────────────

        private static Texture2D DrawBackdrop()
        {
            const int width = 480, height = 270, columns = 12, rows = 7, horizonRow = 3;
            var random = new System.Random(1720);
            var points = new Vector2[columns + 1, rows + 1];
            float cellWidth = (float)width / columns, cellHeight = (float)height / rows;
            for (int j = 0; j <= rows; j++)
            for (int i = 0; i <= columns; i++)
            {
                Vector2 point = new Vector2(i * cellWidth, j * cellHeight);
                bool edgeX = i == 0 || i == columns, edgeY = j == 0 || j == rows || j == horizonRow;
                if (!edgeX) point.x += ((float)random.NextDouble() - 0.5f) * cellWidth * 0.7f;
                if (!edgeY) point.y += ((float)random.NextDouble() - 0.5f) * cellHeight * 0.7f;
                points[i, j] = point;
            }
            var pixels = new Color32[width * height];
            for (int j = 0; j < rows; j++)
            for (int i = 0; i < columns; i++)
            {
                Vector2 a = points[i, j], b = points[i + 1, j], c = points[i + 1, j + 1], d = points[i, j + 1];
                // Alternate the diagonal so the facets do not line up into stripes.
                if ((i + j) % 2 == 0) { Facet(pixels, width, height, a, b, c, random); Facet(pixels, width, height, a, c, d, random); }
                else { Facet(pixels, width, height, a, b, d, random); Facet(pixels, width, height, b, c, d, random); }
            }
            // High in the top-right corner, clear of the titles and panels the menus put over the backdrop.
            DrawMoon(pixels, width, height, new Vector2(width * 0.955f, height * 0.9f), 15f);
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
                { name = "Boatships Menu Backdrop", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        /// <summary>Fills one flat-shaded triangle with the sky or sea colour at its centre, slightly varied.</summary>
        private static void Facet(Color32[] pixels, int width, int height, Vector2 a, Vector2 b, Vector2 c, System.Random random)
        {
            Vector2 centre = (a + b + c) / 3f;
            Color color = SkyOrSea(centre.y / height) * (0.93f + (float)random.NextDouble() * 0.14f);
            color.a = 1f;
            Color32 fill = color;
            int minX = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x))));
            int maxX = Mathf.Min(width - 1, Mathf.CeilToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x))));
            int minY = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, Mathf.Min(b.y, c.y))));
            int maxY = Mathf.Min(height - 1, Mathf.CeilToInt(Mathf.Max(a.y, Mathf.Max(b.y, c.y))));
            float area = Cross(a, b, c);
            if (Mathf.Abs(area) < 0.001f) return;
            for (int y = minY; y <= maxY; y++)
            for (int x = minX; x <= maxX; x++)
            {
                var p = new Vector2(x + 0.5f, y + 0.5f);
                float w0 = Cross(b, c, p) / area, w1 = Cross(c, a, p) / area, w2 = Cross(a, b, p) / area;
                if (w0 < -0.001f || w1 < -0.001f || w2 < -0.001f) continue;
                pixels[y * width + x] = fill;
            }
        }

        private static float Cross(Vector2 a, Vector2 b, Vector2 p) => (b.x - a.x) * (p.y - a.y) - (b.y - a.y) * (p.x - a.x);

        /// <summary>Dark sea below the horizon, an amber dusk glow just above it, deep night at the top.</summary>
        private static Color SkyOrSea(float height)
        {
            const float horizon = 3f / 7f;
            if (height < horizon)
            {
                float depth = height / horizon;
                return Color.Lerp(new Color(0.02f, 0.07f, 0.09f), new Color(0.07f, 0.2f, 0.22f), depth * depth);
            }
            float sky = (height - horizon) / (1f - horizon);
            Color glow = new Color(0.5f, 0.3f, 0.17f), dusk = new Color(0.12f, 0.2f, 0.27f), night = new Color(0.04f, 0.08f, 0.13f);
            return sky < 0.25f ? Color.Lerp(glow, dusk, sky / 0.25f) : Color.Lerp(dusk, night, (sky - 0.25f) / 0.75f);
        }

        /// <summary>A ten-sided flat moon.</summary>
        private static void DrawMoon(Color32[] pixels, int width, int height, Vector2 centre, float radius)
        {
            const int sides = 10;
            Color32 light = new Color(0.93f, 0.87f, 0.7f), shade = new Color(0.82f, 0.75f, 0.58f);
            for (int y = Mathf.FloorToInt(centre.y - radius); y <= Mathf.CeilToInt(centre.y + radius); y++)
            for (int x = Mathf.FloorToInt(centre.x - radius); x <= Mathf.CeilToInt(centre.x + radius); x++)
            {
                if (x < 0 || y < 0 || x >= width || y >= height) continue;
                Vector2 offset = new Vector2(x + 0.5f - centre.x, y + 0.5f - centre.y);
                float angle = Mathf.Atan2(offset.y, offset.x);
                float sector = Mathf.PI * 2f / sides;
                float local = Mathf.Repeat(angle, sector) - sector * 0.5f;
                // A regular polygon's edge sits at radius * cos(half sector) / cos(local angle).
                float edge = radius * Mathf.Cos(sector * 0.5f) / Mathf.Cos(local);
                if (offset.magnitude > edge) continue;
                pixels[y * width + x] = offset.x + offset.y > 0f ? shade : light;
            }
        }
    }
}
