using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Boatships
{
    /// <summary>The globe on the world map. The world is far too large to paint in one frame, so an overview is painted a
    /// few rows a frame outward from the flagship, sharper tiles are painted wherever the map is zoomed in, and the
    /// captain's charts lay a fog over every stretch of sea the flagship has never seen.</summary>
    public sealed partial class BoatshipsWorldMapView
    {
        /// <summary>The first archipelago's scale (855 m of world across 1024 map units), kept for the globe.</summary>
        private const float MapUnitsPerMetre = 1024f / 855f;
        private const int OverviewSize = 1024;
        private const int TileTexels = 192;
        private const float TargetTileMetres = 512f;
        /// <summary>Tile textures kept: enough to cover a wide screen at the tiles' lowest zoom.</summary>
        private const int TileSlots = 32;
        /// <summary>Zoom from which the sharper tiles are shown over the overview.</summary>
        private const float TileZoom = 0.9f;
        private const float GlobeStartZoom = 1.6f;
        private const float LegacyStartZoom = 2.6f;
        /// <summary>Milliseconds a frame may spend painting the globe.</summary>
        private const double PaintBudget = 4.0;
        private const float OverviewApplyInterval = 0.3f;
        private const float FogApplyInterval = 0.25f;
        private static readonly Color32 ChartedWaters = new Color32(0, 0, 0, 0);

        private sealed class ChartTile
        {
            public RawImage Image;
            public Texture2D Texture;
            /// <summary>Which tile of the globe this slot holds (row * tiles per axis + column), or -1.</summary>
            public int Index = -1;
            public int RowsPainted;
            public int LastSeen = int.MinValue;
            public Vector2 Centre;
        }

        private BoatshipsCharts charts;
        private bool globeShown;
        private RectTransform tileLayer;
        private RawImage fogImage;
        private Texture2D overviewTexture;
        private Texture2D fogTexture;
        private readonly List<ChartTile> tiles = new List<ChartTile>();
        private int tilesPerAxis;
        private float tileMetres;
        private bool[] tileCharted;
        private int[] tileChartedVersion;
        private RectInt visibleTiles;
        private int visibleTilesVersion = int.MinValue;
        private int visibleFrame = -1;
        private int overviewStartRow;
        private int overviewStep;
        private bool overviewDirty;
        private float nextOverviewApply;
        private bool fogNeedsFull;
        private bool fogPending;
        private RectInt fogRect;
        private float nextFogApply;
        private readonly float[] rowHeights = new float[OverviewSize];
        private readonly IslandBiome[] rowBiomes = new IslandBiome[OverviewSize];
        private readonly float[] rowDepths = new float[OverviewSize];
        private readonly System.Diagnostics.Stopwatch paintClock = new System.Diagnostics.Stopwatch();

        /// <summary>Gives the map the captain's charts, whose fog hides the unexplored globe.</summary>
        public void BindCharts(BoatshipsCharts captainsCharts) => charts = captainsCharts;

        /// <summary>How far the map zooms out: the whole globe, or the first archipelago's usual limit.</summary>
        private float MinimumZoom => globeShown ? Mathf.Max(0.05f, viewport.rect.height * 0.9f / mapUnits) : 0.5f;

        private void BuildGlobeLayers()
        {
            tileLayer = Layer("Chart Tiles");
            tileLayer.gameObject.SetActive(false);
            fogImage = BoatshipsUI.Rect("Uncharted Waters", content, typeof(RawImage)).GetComponent<RawImage>();
            BoatshipsUI.Stretch(fogImage.rectTransform);
            fogImage.raycastTarget = false;
            fogImage.gameObject.SetActive(false);
        }

        /// <summary>Shows a globe world: sizes the map to it and starts painting from the flagship outward.</summary>
        private void BeginGlobeTerrain()
        {
            float half = world.HalfExtent;
            worldMin = new Vector2(-half, -half);
            worldSize = world.SideLength;
            mapUnits = worldSize * MapUnitsPerMetre;
            content.sizeDelta = new Vector2(mapUnits, mapUnits);
            globeShown = true;

            if (overviewTexture == null) overviewTexture = NewTexture("Boatships Globe Overview", OverviewSize);
            NativeArray<Color32> overview = overviewTexture.GetPixelData<Color32>(0);
            Color32 deep = GlobeColour(-1f, -1f, IslandBiome.Tropical, 600f, 1f, 0f, 0f);
            for (int i = 0; i < overview.Length; i++) overview[i] = deep;
            overviewTexture.Apply(false);
            terrain.texture = overviewTexture;
            overviewStartRow = Mathf.Clamp(Mathf.FloorToInt((travel.Position.y - worldMin.y) / worldSize * OverviewSize), 0, OverviewSize - 1);
            overviewStep = 0;
            overviewDirty = false;

            tilesPerAxis = Mathf.CeilToInt(worldSize / TargetTileMetres);
            tileMetres = worldSize / tilesPerAxis;
            tileCharted = new bool[tilesPerAxis * tilesPerAxis];
            tileChartedVersion = new int[tileCharted.Length];
            for (int i = 0; i < tileChartedVersion.Length; i++) tileChartedVersion[i] = int.MinValue;
            foreach (ChartTile tile in tiles)
            {
                tile.Index = -1;
                tile.LastSeen = int.MinValue;
                tile.Image.gameObject.SetActive(false);
            }
            visibleTilesVersion = int.MinValue;

            if (fogTexture == null) fogTexture = NewTexture("Boatships Uncharted Waters", BoatshipsCharts.Size);
            // Plain fog until the charts are read; the first update then draws them in full.
            NativeArray<Color32> fog = fogTexture.GetPixelData<Color32>(0);
            Color32 plain = Uncharted(0, 0);
            for (int i = 0; i < fog.Length; i++) fog[i] = plain;
            fogTexture.Apply(false);
            fogImage.texture = fogTexture;
            fogImage.gameObject.SetActive(charts != null);
            fogNeedsFull = true;
            fogPending = false;

            zoom = GlobeStartZoom;
            appliedZoom = -1f;
            focus = WorldToMap(travel.Position);
            markerDiscoveries = -1;
            follow = true;
        }

        /// <summary>Back to the first archipelago's map: its fixed size, no fog and no tiles.</summary>
        private void ShowLegacyMap()
        {
            if (globeShown) zoom = LegacyStartZoom;
            globeShown = false;
            mapUnits = LegacyMapUnits;
            content.sizeDelta = new Vector2(mapUnits, mapUnits);
            tileLayer.gameObject.SetActive(false);
            fogImage.gameObject.SetActive(false);
        }

        private void UpdateGlobeLayers()
        {
            if (!globeShown) return;
            UpdateFog();
            bool detailed = zoom >= TileZoom;
            if (tileLayer.gameObject.activeSelf != detailed) tileLayer.gameObject.SetActive(detailed);
            if (detailed) UpdateVisibleTiles();
            if (overviewStep >= OverviewSize * 2 && !(detailed && HasTileToPaint())) return;
            paintClock.Restart();
            if (detailed) PaintTiles();
            PaintOverview();
        }

        // ───────────────────────────── Fog of war ─────────────────────────────

        /// <summary>Copies newly charted waters into the fog, a few times a second at most.</summary>
        private void UpdateFog()
        {
            if (charts == null || !charts.Active) return;
            if (fogNeedsFull)
            {
                charts.TakeDirty(out _);
                fogNeedsFull = false;
                fogPending = true;
                fogRect = new RectInt(0, 0, BoatshipsCharts.Size, BoatshipsCharts.Size);
            }
            else if (charts.TakeDirty(out RectInt rect))
            {
                if (!fogPending) fogRect = rect;
                else
                {
                    int minX = Mathf.Min(fogRect.xMin, rect.xMin), minY = Mathf.Min(fogRect.yMin, rect.yMin);
                    fogRect = new RectInt(minX, minY, Mathf.Max(fogRect.xMax, rect.xMax) - minX, Mathf.Max(fogRect.yMax, rect.yMax) - minY);
                }
                fogPending = true;
            }
            if (!fogPending || Time.unscaledTime < nextFogApply) return;
            nextFogApply = Time.unscaledTime + FogApplyInterval;
            fogPending = false;
            NativeArray<Color32> fog = fogTexture.GetPixelData<Color32>(0);
            bool[] explored = charts.Explored;
            for (int y = fogRect.yMin; y < fogRect.yMax; y++)
            for (int x = fogRect.xMin; x < fogRect.xMax; x++)
            {
                int i = y * BoatshipsCharts.Size + x;
                fog[i] = explored[i] ? ChartedWaters : Uncharted(x, y);
            }
            fogTexture.Apply(false);
        }

        /// <summary>Uncharted waters: dark, faintly mottled slate, fully opaque so nothing shows through.</summary>
        private static Color32 Uncharted(int x, int y)
        {
            float mottle = Mathf.PerlinNoise(x * 0.07f + 13.1f, y * 0.07f + 5.7f);
            return new Color(0.06f + mottle * 0.04f, 0.085f + mottle * 0.045f, 0.11f + mottle * 0.05f, 1f);
        }

        // ───────────────────────────── Painting ─────────────────────────────

        /// <summary>Paints overview rows outward from the flagship's row (0, +1, −1, +2, −2 …) within the frame's budget.</summary>
        private void PaintOverview()
        {
            float step = worldSize / OverviewSize;
            while (overviewStep < OverviewSize * 2 && paintClock.Elapsed.TotalMilliseconds < PaintBudget)
            {
                int offset = overviewStep % 2 == 1 ? (overviewStep + 1) / 2 : -(overviewStep / 2);
                overviewStep++;
                int row = overviewStartRow + offset;
                if (row < 0 || row >= OverviewSize) continue;
                PaintRow(overviewTexture.GetPixelData<Color32>(0), row * OverviewSize, OverviewSize, worldMin.x, worldMin.y + (row + 0.5f) * step, step);
                overviewDirty = true;
            }
            bool finished = overviewStep >= OverviewSize * 2;
            if (!overviewDirty || (!finished && Time.unscaledTime < nextOverviewApply)) return;
            overviewDirty = false;
            nextOverviewApply = Time.unscaledTime + OverviewApplyInterval;
            overviewTexture.Apply(false);
        }

        /// <summary>Paints the unfinished visible tile nearest the middle of the view, then the next, within the budget.</summary>
        private void PaintTiles()
        {
            Vector2 middle = MapToWorld(focus);
            while (paintClock.Elapsed.TotalMilliseconds < PaintBudget)
            {
                ChartTile next = null;
                float nearest = float.MaxValue;
                foreach (ChartTile tile in tiles)
                {
                    if (tile.Index < 0 || tile.LastSeen != visibleFrame || tile.RowsPainted >= TileTexels) continue;
                    float distance = (tile.Centre - middle).sqrMagnitude;
                    if (distance >= nearest) continue;
                    nearest = distance; next = tile;
                }
                if (next == null) return;
                float step = tileMetres / TileTexels;
                Vector2 corner = next.Centre - Vector2.one * (tileMetres * 0.5f);
                NativeArray<Color32> pixels = next.Texture.GetPixelData<Color32>(0);
                while (next.RowsPainted < TileTexels && paintClock.Elapsed.TotalMilliseconds < PaintBudget)
                {
                    int row = next.RowsPainted++;
                    PaintRow(pixels, row * TileTexels, TileTexels, corner.x, corner.y + (row + 0.5f) * step, step);
                }
                if (next.RowsPainted < TileTexels) return;
                // A tile is only shown once it is whole, so the overview never gives way to half a picture.
                next.Texture.Apply(false);
                next.Image.gameObject.SetActive(true);
            }
        }

        private bool HasTileToPaint()
        {
            foreach (ChartTile tile in tiles)
                if (tile.Index >= 0 && tile.LastSeen == visibleFrame && tile.RowsPainted < TileTexels) return true;
            return false;
        }

        /// <summary>Samples one row of the globe and colours it, shading slopes from the west.</summary>
        private void PaintRow(NativeArray<Color32> pixels, int start, int count, float west, float z, float step)
        {
            for (int i = 0; i < count; i++)
                rowHeights[i] = world.SampleTerrain(west + (i + 0.5f) * step, z, out rowBiomes[i], out rowDepths[i]);
            for (int i = 0; i < count; i++)
                pixels[start + i] = GlobeColour(rowHeights[i], rowHeights[i > 0 ? i - 1 : 0], rowBiomes[i], rowDepths[i], step,
                    west + (i + 0.5f) * step, z);
        }

        /// <summary>Sea shaded by its distance from the shore; land by climate and height, from beach to snowy peaks.</summary>
        private static Color32 GlobeColour(float height, float westHeight, IslandBiome biome, float offshore, float step, float x, float z)
        {
            Color color;
            if (height < 0f)
            {
                float ripple = Mathf.PerlinNoise(x * 0.004f + 31.7f, z * 0.004f + 7.3f) * 0.035f;
                Color open = Color.Lerp(new Color(0.1f + ripple, 0.3f + ripple, 0.43f), new Color(0.06f + ripple, 0.2f + ripple, 0.32f),
                    Mathf.Clamp01(offshore / 500f));
                float shallow = 1f - Mathf.Clamp01(offshore / 70f);
                color = Color.Lerp(open, new Color(0.27f, 0.6f, 0.63f), shallow * shallow);
            }
            else
            {
                color = LandColour(height, biome) * Mathf.Clamp(1f + (westHeight - height) / step * 0.4f, 0.7f, 1.25f);
                if (height < 0.35f) color = Color.Lerp(color, new Color(0.95f, 0.92f, 0.8f), 0.35f);
            }
            color.a = 1f;
            return color;
        }

        private static Color LandColour(float height, IslandBiome biome)
        {
            bool beach = height < 1.45f, lowland = height < 8f, upland = height < 16f, rock = height < 24f;
            switch (biome)
            {
                case IslandBiome.Frozen:
                    return beach ? new Color(0.85f, 0.9f, 0.93f) : upland ? new Color(0.72f, 0.84f, 0.9f) :
                        rock ? new Color(0.62f, 0.68f, 0.72f) : new Color(0.95f, 0.97f, 1f);
                case IslandBiome.Volcanic:
                    return beach ? new Color(0.3f, 0.28f, 0.27f) : lowland ? new Color(0.38f, 0.2f, 0.15f) :
                        upland ? new Color(0.3f, 0.22f, 0.18f) : rock ? new Color(0.25f, 0.2f, 0.2f) : new Color(0.9f, 0.9f, 0.92f);
                case IslandBiome.Temperate:
                    return beach ? new Color(0.78f, 0.74f, 0.62f) : lowland ? new Color(0.36f, 0.52f, 0.27f) :
                        upland ? new Color(0.29f, 0.43f, 0.23f) : rock ? new Color(0.52f, 0.5f, 0.47f) : new Color(0.93f, 0.94f, 0.96f);
                default:
                    return beach ? new Color(0.87f, 0.8f, 0.58f) : lowland ? new Color(0.34f, 0.58f, 0.28f) :
                        upland ? new Color(0.25f, 0.47f, 0.22f) : rock ? new Color(0.52f, 0.5f, 0.47f) : new Color(0.93f, 0.94f, 0.96f);
            }
        }

        // ───────────────────────────── Tiles ─────────────────────────────

        /// <summary>Gives every charted tile in view a texture slot, when the view or the charts have changed.</summary>
        private void UpdateVisibleTiles()
        {
            Vector2 half = viewport.rect.size * (0.5f / zoom);
            Vector2 low = MapToWorld(focus - half), high = MapToWorld(focus + half);
            int minX = TileLine(low.x), maxX = TileLine(high.x), minY = TileLine(low.y), maxY = TileLine(high.y);
            var range = new RectInt(minX, minY, maxX - minX + 1, maxY - minY + 1);
            int version = charts != null ? charts.Version : 0;
            if (range.Equals(visibleTiles) && version == visibleTilesVersion) return;
            visibleTiles = range;
            visibleTilesVersion = version;
            visibleFrame = Time.frameCount;
            for (int y = minY; y <= maxY; y++)
            for (int x = minX; x <= maxX; x++)
            {
                int index = y * tilesPerAxis + x;
                if (!TileCharted(index, x, y, version)) continue;
                ChartTile tile = TileFor(index);
                if (tile == null) continue;
                tile.LastSeen = visibleFrame;
            }
            foreach (ChartTile tile in tiles)
            {
                bool shown = tile.Index >= 0 && tile.LastSeen == visibleFrame && tile.RowsPainted >= TileTexels;
                if (tile.Image.gameObject.activeSelf != shown) tile.Image.gameObject.SetActive(shown);
            }
        }

        /// <summary>The tile column (or row: the globe is square) holding a world coordinate.</summary>
        private int TileLine(float metres) => Mathf.Clamp(Mathf.FloorToInt((metres - worldMin.x) / tileMetres), 0, tilesPerAxis - 1);

        /// <summary>The slot holding a tile: its own, a new one, or the one out of sight longest (never one in view).</summary>
        private ChartTile TileFor(int index)
        {
            foreach (ChartTile tile in tiles) if (tile.Index == index) return tile;
            ChartTile slot = null;
            if (tiles.Count < TileSlots) slot = NewTile();
            else
                foreach (ChartTile tile in tiles)
                    if (tile.LastSeen != visibleFrame && (slot == null || tile.LastSeen < slot.LastSeen)) slot = tile;
            if (slot == null) return null;
            int column = index % tilesPerAxis, row = index / tilesPerAxis;
            slot.Index = index;
            slot.RowsPainted = 0;
            slot.Centre = worldMin + new Vector2((column + 0.5f) * tileMetres, (row + 0.5f) * tileMetres);
            RectTransform rect = slot.Image.rectTransform;
            rect.anchoredPosition = WorldToMap(slot.Centre);
            rect.sizeDelta = Vector2.one * WorldToMapLength(tileMetres);
            slot.Image.gameObject.SetActive(false);
            return slot;
        }

        private ChartTile NewTile()
        {
            RawImage image = BoatshipsUI.Rect("Chart Tile", tileLayer, typeof(RawImage)).GetComponent<RawImage>();
            image.raycastTarget = false;
            RectTransform rect = image.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            var tile = new ChartTile { Image = image, Texture = NewTexture("Boatships Chart Tile", TileTexels) };
            image.texture = tile.Texture;
            image.gameObject.SetActive(false);
            tiles.Add(tile);
            return tile;
        }

        /// <summary>True when any of a tile has been charted (no point painting what the fog hides). Cached per charts version.</summary>
        private bool TileCharted(int index, int column, int row, int version)
        {
            if (charts == null) return true;
            if (!charts.Active) return false;
            if (tileChartedVersion[index] == version) return tileCharted[index];
            tileChartedVersion[index] = version;
            bool[] explored = charts.Explored;
            float texel = charts.Texel;
            int size = BoatshipsCharts.Size;
            int x0 = Mathf.Clamp(Mathf.FloorToInt((worldMin.x + column * tileMetres - charts.Origin) / texel), 0, size - 1);
            int x1 = Mathf.Clamp(Mathf.FloorToInt((worldMin.x + (column + 1) * tileMetres - charts.Origin) / texel), 0, size - 1);
            int y0 = Mathf.Clamp(Mathf.FloorToInt((worldMin.y + row * tileMetres - charts.Origin) / texel), 0, size - 1);
            int y1 = Mathf.Clamp(Mathf.FloorToInt((worldMin.y + (row + 1) * tileMetres - charts.Origin) / texel), 0, size - 1);
            bool any = false;
            for (int y = y0; y <= y1 && !any; y++)
            for (int x = x0; x <= x1; x++)
                if (explored[y * size + x]) { any = true; break; }
            tileCharted[index] = any;
            return any;
        }

        private static Texture2D NewTexture(string name, int size) =>
            new Texture2D(size, size, TextureFormat.RGBA32, false) { name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };

        private void DestroyGlobeLayers()
        {
            if (overviewTexture != null) Destroy(overviewTexture);
            if (fogTexture != null) Destroy(fogTexture);
            foreach (ChartTile tile in tiles) if (tile.Texture != null) Destroy(tile.Texture);
            tiles.Clear();
        }
    }
}
