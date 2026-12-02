using System;
using System.Collections.Generic;
using UnityEngine;

namespace Boatships
{
    /// <summary>The globe layout of the campaign world: continents and seas from <see cref="GlobeGeography"/>, harbour
    /// towns on their coasts, islands between, and sea lanes (<see cref="BoatshipsSeaRoutes"/>) around the land. Cells
    /// that hold coast or inland ground stream in as terrain chunks of their own.</summary>
    public sealed partial class ArchipelagoWorld
    {
        /// <summary>Kept off by the sea lanes: a node centre this close to land is not open water.</summary>
        private const float LaneClearance = 14f;

        private WorldLayout layout = WorldLayout.Legacy;
        private GlobeGeography geography;
        private BoatshipsSeaRoutes routes;
        private readonly List<IslandSite> placed = new List<IslandSite>();

        /// <summary>Which map this world was generated with (old saves keep the first archipelago).</summary>
        public WorldLayout Layout => layout;
        /// <summary>The globe's land and climate; null for the first archipelago.</summary>
        public GlobeGeography Geography => geography;
        /// <summary>The globe's sea lanes; null for the first archipelago.</summary>
        public BoatshipsSeaRoutes Routes => routes;
        public bool IsGlobe => HasContinent && layout == WorldLayout.Globe;

        private void OnDestroy() => ClearGlobe();

        private void ClearGlobe()
        {
            if (geography != null && GlobeGeography.Active == geography) GlobeGeography.Activate(null);
            if (BoatshipsFactions.PortRule == (Func<Vector2Int, int>)GlobePortFaction) BoatshipsFactions.PortRule = null;
            geography = null;
            routes = null;
        }

        private void GenerateGlobe()
        {
            cellsPerAxis = GlobeGeography.CellsPerAxis;
            geography = new GlobeGeography(seed, cellSize);
            GlobeGeography.Activate(geography);
            BoatshipsFactions.ContinentActive = false;
            BoatshipsFactions.PortRule = GlobePortFaction;
            GlobeGeography land = geography;
            routes = new BoatshipsSeaRoutes(geography.HalfExtent, (x, z) => land.ClearOfLand(x, z, LaneClearance));
            geography.PlaceSites(routes.IsOpenSea, placed);
            foreach (IslandSite site in placed)
            {
                sites[site.Cell] = site;
                if (!site.Mainland) routes.Block(site.Center, site.Radius * ShoreRadiusFactor + 6f);
            }
            placed.Clear();
            routes.LabelSeas();
            FillSiteGrid(GlobeGeography.LowerCell);
        }

        /// <summary>A port's faction on the globe: its nation's, or the Free Ports' for a free city.</summary>
        private int GlobePortFaction(Vector2Int cell)
        {
            if (!sites.TryGetValue(cell, out IslandSite site)) return Mathf.Abs(cell.x % 3 + cell.y % 3) % 3;
            ContinentRegion nation = site.Nation;
            return nation != ContinentRegion.None ? ContinentLayout.Faction(nation) : 2;
        }

        private bool HasChunk(Vector2Int cell) => sites.ContainsKey(cell) || (geography != null && geography.IsLandCell(cell));

        /// <summary>A stretch of coast or inland ground with no town: a terrain chunk filling its cell, its trees and rocks
        /// scattered over the whole cell.</summary>
        private bool TryLandChunk(Vector2Int cell, out IslandSite site)
        {
            site = default;
            if (geography == null || !geography.IsLandCell(cell)) return false;
            Vector2 centre = geography.CellCentre(cell);
            site = new IslandSite
            {
                Cell = cell,
                Center = centre,
                Radius = cellSize * 0.5f / 0.68f,
                Kind = IslandKind.Deserted,
                DetailSeed = StableHash(seed + 71, cell.x, cell.y),
                Biome = geography.BiomeAt(centre.x, centre.y),
                Waters = geography.WatersAt(centre),
                TerrainHalfSize = cellSize * 0.5f
            };
            return true;
        }

        private Vector2 ConstrainOnGlobe(Vector2 p, float clearance, bool rocks, ref ShoreObstacle struck)
        {
            Vector2 before = p;
            p = geography.PushOut(p, clearance);
            if (p != before) struck = ShoreObstacle.Coast;
            Vector2Int cell = PositionToCell(new Vector3(p.x, 0f, p.y));
            int rings = clearance < cellSize * 0.5f ? 1 : 2;
            for (int z = cell.y - rings - gridLower; z <= cell.y + rings - gridLower; z++)
            {
                if (z < 0 || z >= cellsPerAxis) continue;
                for (int x = cell.x - rings - gridLower; x <= cell.x + rings - gridLower; x++)
                {
                    if (x < 0 || x >= cellsPerAxis) continue;
                    int index = z * cellsPerAxis + x;
                    if (!siteGridUsed[index]) continue;
                    // Mainland towns stand on the coast the land field already keeps ships off.
                    if (!siteGrid[index].Mainland)
                    {
                        before = p;
                        p = PushOutOfCircle(p, siteGrid[index].Center, siteGrid[index].Radius * ShoreRadiusFactor + clearance);
                        if (p != before) struck = ShoreObstacle.Coast;
                    }
                    if (!rocks || siteRocks[index] == null) continue;
                    foreach (SeaRock rock in siteRocks[index])
                    {
                        before = p;
                        p = PushOutOfCircle(p, rock.Center, rock.Radius + clearance);
                        if (p != before) struck = ShoreObstacle.Rock;
                    }
                }
            }
            return p;
        }

        /// <summary>Nearest site (of a kind) searched ring by ring outward through the cells, stopping once no further
        /// ring could hold anything closer.</summary>
        private bool TryNearestByCells(Vector2 point, bool filter, IslandKind kind, out IslandSite best)
        {
            best = default;
            float bestDistance = float.MaxValue;
            Vector2Int centre = PositionToCell(new Vector3(point.x, 0f, point.y));
            for (int ring = 0; ring <= cellsPerAxis; ring++)
            {
                // A site in ring r is at least (r − 1) cells away: its centre strays at most 11% of a cell from the cell's.
                float nearest = (ring - 1) * cellSize;
                if (bestDistance < float.MaxValue && nearest > 0f && nearest * nearest > bestDistance) break;
                for (int dz = -ring; dz <= ring; dz++)
                {
                    int z = centre.y + dz - gridLower;
                    if (z < 0 || z >= cellsPerAxis) continue;
                    int step = dz == -ring || dz == ring ? 1 : Mathf.Max(1, ring * 2);
                    for (int dx = -ring; dx <= ring; dx += step)
                    {
                        int x = centre.x + dx - gridLower;
                        if (x < 0 || x >= cellsPerAxis) continue;
                        int index = z * cellsPerAxis + x;
                        if (!siteGridUsed[index]) continue;
                        IslandSite site = siteGrid[index];
                        if (filter && site.Kind != kind) continue;
                        float distance = (site.Center - point).sqrMagnitude;
                        if (distance >= bestDistance) continue;
                        bestDistance = distance; best = site;
                    }
                }
            }
            return bestDistance < float.MaxValue;
        }

        /// <summary>Every site whose centre lies within <paramref name="radius"/> of a point.</summary>
        public void CollectSites(Vector2 point, float radius, List<IslandSite> result)
        {
            result.Clear();
            Vector2Int centre = PositionToCell(new Vector3(point.x, 0f, point.y));
            int reach = Mathf.CeilToInt(radius / cellSize) + 1;
            for (int z = centre.y - reach - gridLower; z <= centre.y + reach - gridLower; z++)
            {
                if (z < 0 || z >= cellsPerAxis) continue;
                for (int x = centre.x - reach - gridLower; x <= centre.x + reach - gridLower; x++)
                {
                    if (x < 0 || x >= cellsPerAxis) continue;
                    int index = z * cellsPerAxis + x;
                    if (index < siteGridUsed.Length && siteGridUsed[index] &&
                        (siteGrid[index].Center - point).sqrMagnitude <= radius * radius) result.Add(siteGrid[index]);
                }
            }
        }

        /// <summary>The nation whose waters a world position lies in (on the first archipelago, the region at its latitude).</summary>
        public ContinentRegion RegionOfWaters(Vector3 position) =>
            geography != null ? geography.WatersAt(new Vector2(position.x, position.z)) :
            BoatshipsRegionalHulls.RegionOfWaters(position, cellSize);

        /// <summary>Where ships make for to reach a site: a mainland town's harbour mouth on the globe (its centre stands
        /// ashore), otherwise the site's centre.</summary>
        public Vector2 Approach(IslandSite site)
        {
            if (geography == null || !site.Mainland) return site.Center;
            float yaw = site.HarbourBearing * Mathf.Deg2Rad;
            return site.Center + new Vector2(Mathf.Sin(yaw), Mathf.Cos(yaw)) * (site.Radius * ShoreRadiusFactor + 8f);
        }

        /// <summary>Ground height at a world point for the map painter, and the climate there. <paramref name="seaDepth"/>
        /// is how far out to sea the point lies (0 on land), for shading the shallows.</summary>
        public float SampleTerrain(float x, float z, out IslandBiome biome, out float seaDepth)
        {
            biome = geography != null ? geography.BiomeAt(x, z) : IslandBiome.Tropical;
            float inland = geography != null ? geography.Inland(x, z) : -999f;
            seaDepth = Mathf.Max(0f, -inland);
            float best = geography != null ? geography.Height(x, z, biome) : -10f;
            Vector2Int cell = PositionToCell(new Vector3(x, 0f, z));
            for (int cz = cell.y - 1 - gridLower; cz <= cell.y + 1 - gridLower; cz++)
            {
                if (cz < 0 || cz >= cellsPerAxis) continue;
                for (int cx = cell.x - 1 - gridLower; cx <= cell.x + 1 - gridLower; cx++)
                {
                    if (cx < 0 || cx >= cellsPerAxis) continue;
                    int index = cz * cellsPerAxis + cx;
                    if (!siteGridUsed[index] || siteGrid[index].Mainland) continue;
                    IslandSite site = siteGrid[index];
                    float dx = x - site.Center.x, dz = z - site.Center.y;
                    float reach = site.Radius * 1.12f;
                    if (dx * dx + dz * dz > reach * reach) continue;
                    float h = ProceduralIslandChunk.Height(site, seed, dx, dz);
                    float offshore = Mathf.Max(0f, Mathf.Sqrt(dx * dx + dz * dz) - site.Radius * ShoreRadiusFactor);
                    seaDepth = Mathf.Min(seaDepth, offshore);
                    if (h <= best) continue;
                    best = h; biome = site.Biome;
                }
            }
            return best;
        }
    }
}
