using System;
using System.Collections.Generic;
using UnityEngine;

namespace Boatships
{
    /// <summary>The globe's places: each nation's capital on its home coast, a few more towns along every nation's shores,
    /// free cities between them, and islands scattered thickly through the archipelagos and thinly across open ocean.
    /// Ports inside a nation's home waters fly its flag; a few there, and all the others, are free cities.</summary>
    public sealed partial class GlobeGeography
    {
        /// <summary>Towns each nation holds besides its capital.</summary>
        private const int TownsPerNation = 3;
        private const int FreeTowns = 26;
        private const float TownSpacing = 320f;
        /// <summary>Chance that a port inside a nation's waters is a free city all the same.</summary>
        private const float FreeCityChance = 0.15f;

        /// <summary>The nation whose waters these are: the one whose home circle is relatively nearest.</summary>
        public ContinentRegion WatersAt(Vector2 world) => NearestClaim(world, out _);

        /// <summary>The nation claiming this spot, or None in open, unclaimed sea.</summary>
        public ContinentRegion ClaimAt(Vector2 world)
        {
            ContinentRegion region = NearestClaim(world, out float reach);
            return reach <= 1f ? region : ContinentRegion.None;
        }

        private ContinentRegion NearestClaim(Vector2 world, out float reach)
        {
            Vector2 map = ToMap(world);
            ContinentRegion best = ContinentRegion.None;
            reach = float.MaxValue;
            foreach (Zone claim in Claims)
            {
                float du = map.x - claim.U, dv = map.y - claim.V;
                float relative = Mathf.Sqrt(du * du + dv * dv) / claim.Radius;
                if (relative >= reach) continue;
                reach = relative; best = claim.Region;
            }
            return best;
        }

        /// <summary>Generates every place. <paramref name="openSea"/> says whether a point is on water connected to the
        /// world ocean (not a lake), so every harbour can be reached by sea.</summary>
        public void PlaceSites(Func<Vector2, bool> openSea, List<ArchipelagoWorld.IslandSite> result)
        {
            result.Clear();
            var used = new HashSet<Vector2Int>();
            var towns = new List<Vector2>();
            foreach (var capital in Capitals)
            {
                Vector2 target = FromMap(capital.U, capital.V);
                if (!FindHarbour(target, capital.Bearing, openSea, used, out Harbour harbour)) continue;
                result.Add(MainlandSite(harbour, capital.Region, capital.Region));
                used.Add(harbour.Cell); towns.Add(CellCentre(harbour.Cell));
            }
            PlaceTowns(openSea, used, towns, result);
            PlaceIslands(openSea, used, result);
        }

        private struct Harbour { public Vector2Int Cell; public float Bearing, Shore; }

        /// <summary>The coastal cell nearest the target whose harbour faces roughly the wanted way; failing that, any
        /// usable harbour further afield.</summary>
        private bool FindHarbour(Vector2 target, float bearing, Func<Vector2, bool> openSea, HashSet<Vector2Int> used, out Harbour best)
        {
            best = default;
            Vector2Int middle = new Vector2Int(Mathf.RoundToInt(target.x / CellSize), Mathf.RoundToInt(target.y / CellSize));
            for (int pass = 0; pass < 2; pass++)
            {
                int radius = pass == 0 ? 8 : 16;
                float tolerance = pass == 0 ? 70f : 180f;
                float bestScore = float.MaxValue;
                for (int z = middle.y - radius; z <= middle.y + radius; z++)
                for (int x = middle.x - radius; x <= middle.x + radius; x++)
                {
                    Vector2Int cell = new Vector2Int(x, z);
                    if (used.Contains(cell) || !TryHarbour(cell, openSea, out Harbour harbour)) continue;
                    float turn = Mathf.Abs(Mathf.DeltaAngle(harbour.Bearing, bearing));
                    if (turn > tolerance) continue;
                    float score = Vector2.Distance(CellCentre(cell), target) + turn * 2f;
                    if (score >= bestScore) continue;
                    bestScore = score; best = harbour;
                }
                if (bestScore < float.MaxValue) return true;
            }
            return false;
        }

        /// <summary>A cell can hold a harbour town when its centre stands a little inland, the shore below it faces open,
        /// connected water, and there is room either side of the pier.</summary>
        private bool TryHarbour(Vector2Int cell, Func<Vector2, bool> openSea, out Harbour harbour)
        {
            harbour = default;
            if (!IsLandCell(cell)) return false;
            Vector2 centre = CellCentre(cell);
            if (Mathf.Abs(centre.x) > HalfExtent - 160f || Mathf.Abs(centre.y) > HalfExtent - 160f) return false;
            float inland = Inland(centre.x, centre.y);
            if (inland < 9f || inland > 27f) return false;
            Vector2 slope = Gradient(centre.x, centre.y);
            if (slope.sqrMagnitude < 1e-6f) return false;
            Vector2 seaward = -slope.normalized;
            float shore = 0f;
            for (float d = 1f; d <= 40f; d += 1f)
                if (Inland(centre.x + seaward.x * d, centre.y + seaward.y * d) < 0f) { shore = d; break; }
            if (shore <= 0f) return false;
            for (float d = shore + 8f; d <= shore + 64f; d += 8f)
                if (Inland(centre.x + seaward.x * d, centre.y + seaward.y * d) > -10f) return false;
            Vector2 side = new Vector2(seaward.y, -seaward.x);
            Vector2 offPier = centre + seaward * (shore + 16f);
            if (Inland(offPier.x + side.x * 18f, offPier.y + side.y * 18f) > -4f ||
                Inland(offPier.x - side.x * 18f, offPier.y - side.y * 18f) > -4f) return false;
            if (!openSea(centre + seaward * (shore + 48f))) return false;
            harbour = new Harbour { Cell = cell, Bearing = Mathf.Repeat(Mathf.Atan2(seaward.x, seaward.y) * Mathf.Rad2Deg, 360f), Shore = shore };
            return true;
        }

        private ArchipelagoWorld.IslandSite MainlandSite(Harbour harbour, ContinentRegion capital, ContinentRegion owner)
        {
            Vector2 centre = CellCentre(harbour.Cell);
            return new ArchipelagoWorld.IslandSite
            {
                Cell = harbour.Cell,
                Center = centre,
                // The usual "radius × ShoreRadiusFactor" coastline falls on the real shore below the town.
                Radius = harbour.Shore / ArchipelagoWorld.ShoreRadiusFactor,
                Kind = IslandKind.PortSite,
                DetailSeed = (int)Hash(Seed + 71, harbour.Cell.x, harbour.Cell.y),
                Biome = BiomeAt(centre.x, centre.y),
                Region = capital,
                Owner = owner,
                Waters = owner != ContinentRegion.None ? owner : WatersAt(centre),
                HarbourBearing = harbour.Bearing,
                TerrainHalfSize = CellSize * 0.5f
            };
        }

        private void PlaceTowns(Func<Vector2, bool> openSea, HashSet<Vector2Int> used, List<Vector2> towns,
            List<ArchipelagoWorld.IslandSite> result)
        {
            var candidates = new List<(uint Order, Harbour Harbour)>();
            for (int z = LowerCell; z < LowerCell + CellsPerAxis; z++)
            for (int x = LowerCell; x < LowerCell + CellsPerAxis; x++)
            {
                Vector2Int cell = new Vector2Int(x, z);
                if (used.Contains(cell) || !TryHarbour(cell, openSea, out Harbour harbour)) continue;
                candidates.Add((Hash(Seed + 313, x, z), harbour));
            }
            candidates.Sort((a, b) => a.Order.CompareTo(b.Order));
            var held = new int[ContinentLayout.RegionCount + 1];
            int free = 0;
            foreach (var candidate in candidates)
            {
                Vector2 centre = CellCentre(candidate.Harbour.Cell);
                bool crowded = false;
                foreach (Vector2 town in towns)
                    if ((town - centre).sqrMagnitude < TownSpacing * TownSpacing) { crowded = true; break; }
                if (crowded) continue;
                ContinentRegion owner = ClaimAt(centre);
                if (owner != ContinentRegion.None && Unit(Hash(candidate.Order, 17u)) < FreeCityChance) owner = ContinentRegion.None;
                if (owner != ContinentRegion.None ? held[(int)owner] >= TownsPerNation : free >= FreeTowns) continue;
                if (owner != ContinentRegion.None) held[(int)owner]++; else free++;
                result.Add(MainlandSite(candidate.Harbour, ContinentRegion.None, owner));
                used.Add(candidate.Harbour.Cell); towns.Add(centre);
            }
        }

        private void PlaceIslands(Func<Vector2, bool> openSea, HashSet<Vector2Int> used, List<ArchipelagoWorld.IslandSite> result)
        {
            for (int z = LowerCell; z < LowerCell + CellsPerAxis; z++)
            for (int x = LowerCell; x < LowerCell + CellsPerAxis; x++)
            {
                Vector2Int cell = new Vector2Int(x, z);
                if (used.Contains(cell) || IsLandCell(cell)) continue;
                uint h = Hash(Seed, x, z);
                Vector2 centre = CellCentre(cell);
                if (Unit(Hash(h, 1u)) > Density(centre)) continue;
                float radius = CellSize * Mathf.Lerp(0.23f, 0.32f, Unit(Hash(h, 4u)));
                Vector2 jitter = new Vector2(Unit(Hash(h, 2u)) - 0.5f, Unit(Hash(h, 3u)) - 0.5f) * (CellSize * 0.22f);
                Vector2 point = centre + jitter;
                if (Mathf.Abs(point.x) > HalfExtent - radius - 24f || Mathf.Abs(point.y) > HalfExtent - radius - 24f) continue;
                if (Inland(point.x, point.y) > -(radius * 1.6f + 20f) || !openSea(point)) continue;
                bool clear = true;
                for (int i = 0; i < 8 && clear; i++)
                {
                    float a = i * Mathf.PI * 0.25f;
                    clear = Inland(point.x + Mathf.Sin(a) * radius * 1.05f, point.y + Mathf.Cos(a) * radius * 1.05f) < -6f;
                }
                if (!clear) continue;
                float roll = Unit(Hash(h, 5u));
                IslandKind kind = roll < 0.16f ? IslandKind.PortSite : roll < 0.29f ? IslandKind.PirateBaseSite :
                    roll < 0.41f ? IslandKind.TreasureSite : IslandKind.Deserted;
                ContinentRegion owner = kind == IslandKind.PortSite && Unit(Hash(h, 8u)) >= FreeCityChance ? ClaimAt(point) : ContinentRegion.None;
                result.Add(new ArchipelagoWorld.IslandSite
                {
                    Cell = cell,
                    Center = point,
                    Radius = radius,
                    Kind = kind,
                    DetailSeed = (int)Hash(Seed + 71, x, z),
                    Biome = IslandBiomeAt(point.x, point.y, Hash(h, 6u)),
                    Owner = owner,
                    Waters = WatersAt(point)
                });
            }
        }

        /// <summary>Chance that a sea cell holds an island: thick in the archipelagos, fair along coasts, thin in open ocean.</summary>
        private float Density(Vector2 world)
        {
            Vector2 map = ToMap(world);
            float chance = 0.03f;
            foreach (Zone zone in Archipelagos)
            {
                float du = map.x - zone.U, dv = map.y - zone.V;
                float fraction = (du * du + dv * dv) / (zone.Radius * zone.Radius);
                if (fraction < 1f) chance = Mathf.Max(chance, zone.Weight * (1f - fraction * 0.5f));
            }
            Sample(world.x, world.y, out float raw, out _);
            if (raw > -420f && raw < -70f) chance = Mathf.Max(chance, 0.14f);
            return chance;
        }

        // ───────────────────────────── Names ─────────────────────────────

        /// <summary>Each nation's capital.</summary>
        public static string CapitalName(ContinentRegion region)
        {
            switch (region)
            {
                case ContinentRegion.Polynesia: return "Raiatea";
                case ContinentRegion.Africa: return "Kilwa";
                case ContinentRegion.Iberia: return "Lisboa";
                case ContinentRegion.China: return "Quanzhou";
                case ContinentRegion.Japan: return "Sakai";
                case ContinentRegion.Britain: return "London";
                case ContinentRegion.America: return "Chan Chan";
                case ContinentRegion.Scandinavia: return "Bergen";
                case ContinentRegion.NorthPole: return "Thule";
                default: return "";
            }
        }

        /// <summary>A place's name in its nation's tongue (capitals by their own names), or null for free cities and
        /// unclaimed islands, which keep the sailors' names.</summary>
        public static string PlaceName(ArchipelagoWorld.IslandSite site)
        {
            if (site.OnContinent) return CapitalName(site.Region);
            if (site.Owner == ContinentRegion.None) return null;
            string[] front = NameFronts[(int)site.Owner], back = NameBacks[(int)site.Owner];
            uint h = (uint)site.DetailSeed;
            return front[h % (uint)front.Length] + back[(h / 37u) % (uint)back.Length];
        }

        private static readonly string[][] NameFronts =
        {
            new string[0],
            new[] { "Mo", "Ra", "Tu", "Ha", "Ma", "Ke", "Pa", "Va", "Ta", "Fa", "Hiva", "Nu", "Rapa", "Mana" },
            new[] { "Ki", "Mo", "La", "Ma", "Ze", "Pe", "Mvi", "Pa", "Mafi", "Ungu", "Sofa", "Gedi" },
            new[] { "Porto ", "Vila ", "Santa ", "São ", "Cabo ", "Ilha " },
            new[] { "Quan", "Zhang", "Fu", "Ming", "Hai", "Ning", "Xia", "Guang", "Wen", "Tai", "Dong", "Chao" },
            new[] { "Hira", "Naga", "Kago", "Shimo", "Tsu", "Mii", "Hako", "Sado", "Oki", "Iki", "Matsu", "Uwa" },
            new[] { "Ply", "Ports", "Fal", "Dart", "Wey", "Whit", "Scar", "Ber", "Lyme", "Brid", "Sand", "Brix" },
            new[] { "Hua", "Chin", "Pacha", "Tum", "Sipan", "Lam", "Ica", "Mochi", "Naz", "Kaal", "Skid", "Masset" },
            new[] { "Stav", "Ål", "Tøns", "Hede", "Kaup", "Trond", "Sogn", "Hlad", "Vík", "Bor", "Ribe", "Os" },
            new[] { "Qaq", "Ilu", "Uum", "Sis", "Nuu", "Kan", "Upe", "Ata", "Aap", "Igal" }
        };

        private static readonly string[][] NameBacks =
        {
            new string[0],
            new[] { "rea", "tahi", "kua", "nui", "lani", "roa", "pu", "iti", "vai", "moana", "hiti" },
            new[] { "lwa", "mbasa", "mu", "lindi", "nde", "ja", "wani", "nzi", "ba", "gamoyo" },
            new[] { "Alva", "Mira", "Lagos", "Faro", "Sintra", "Tavira", "Viana", "Belém", "Cascais", "Aveiro", "Sagres" },
            new[] { "zhou", "men", "kou", "ning", "an", "shan", "po", "tou", "jiang", "du" },
            new[] { "shima", "saki", "hama", "ura", "tsu", "jima", "date", "minato", "yama" },
            new[] { "mouth", "wick", "by", "haven", "ham", "stow", "port", "sea", "combe", "ness" },
            new[] { "chaco", "cha", "bes", "ca", "ra", "pa", "yo", "gate", "naa" },
            new[] { "anger", "esund", "berg", "by", "heim", "fjord", "vik", "nes", "havn" },
            new[] { "ortoq", "lissat", "mannaq", "imiut", "suaq", "gerlak", "rnavik", "llit" }
        };
    }
}
