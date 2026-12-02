#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Boatships.Editor
{
    /// <summary>Regression checks for the globe world: deterministic land, nine capitals on reachable coasts, islands
    /// clear of the mainland, nations and free cities, sea lanes that round continents instead of crossing them, the
    /// layout each saved world keeps, and the charts' save format. Logs generation and routing times.</summary>
    public static class BoatshipsGlobeChecks
    {
        private static readonly int[] Seeds = { 1234, 98765, 424242 };
        /// <summary>The campaign world's cell size.</summary>
        private const float CellSize = 90f;
        /// <summary>The sea lanes' clearance from land, as the campaign world builds them.</summary>
        private const float LaneClearance = 14f;
        private const float HarbourMouth = 8f;

        private sealed class Globe
        {
            public GlobeGeography Land;
            public BoatshipsSeaRoutes Routes;
            public readonly List<ArchipelagoWorld.IslandSite> Sites = new List<ArchipelagoWorld.IslandSite>();
            public double GenerationMilliseconds;
        }

        [MenuItem("Tools/Boatships/Run Globe Regression Checks")]
        public static void RunGlobeChecks()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Exit Play Mode to run globe checks.");
            var report = new StringBuilder();
            foreach (int seed in Seeds) CheckWorld(Generate(seed), report);
            CheckDeterminism(Seeds[0]);
            CheckLayoutsAndCharts();
            Debug.Log("Boatships globe regression checks passed." + report);
        }

        /// <summary>Builds a globe the way the campaign world does (land, sea lanes, places, islands closed to the lanes).</summary>
        private static Globe Generate(int seed)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var globe = new Globe { Land = new GlobeGeography(seed, CellSize) };
            GlobeGeography land = globe.Land;
            globe.Routes = new BoatshipsSeaRoutes(land.HalfExtent, (x, z) => land.ClearOfLand(x, z, LaneClearance)) { FieldsPerFrame = int.MaxValue };
            land.PlaceSites(globe.Routes.IsOpenSea, globe.Sites);
            foreach (ArchipelagoWorld.IslandSite site in globe.Sites)
                if (!site.Mainland) globe.Routes.Block(site.Center, site.Radius * ArchipelagoWorld.ShoreRadiusFactor + 6f);
            globe.Routes.LabelSeas();
            globe.GenerationMilliseconds = clock.Elapsed.TotalMilliseconds;
            return globe;
        }

        private static void CheckWorld(Globe globe, StringBuilder report)
        {
            int seed = globe.Land.Seed;
            var capitals = new Dictionary<ContinentRegion, ArchipelagoWorld.IslandSite>();
            int ports = 0, nationPorts = 0, freeCities = 0, islands = 0;
            foreach (ArchipelagoWorld.IslandSite site in globe.Sites)
            {
                if (site.OnContinent)
                {
                    Require(!capitals.ContainsKey(site.Region), "Seed " + seed + ": two capitals for " + site.Region + ".");
                    capitals[site.Region] = site;
                }
                if (site.Kind == IslandKind.PortSite)
                {
                    ports++;
                    if (site.Nation == ContinentRegion.None) freeCities++;
                    else if (!site.OnContinent) nationPorts++;
                }
                if (site.Mainland) CheckHarbour(globe, site);
                else
                {
                    islands++;
                    Require(globe.Land.Inland(site.Center.x, site.Center.y) < -site.Radius,
                        "Seed " + seed + ": island " + site.Cell + " stands on or against the mainland.");
                }
            }
            for (ContinentRegion region = ContinentRegion.Polynesia; region <= ContinentRegion.NorthPole; region++)
                Require(capitals.ContainsKey(region), "Seed " + seed + ": " + region + " has no capital.");
            Require(nationPorts >= 20, "Seed " + seed + ": only " + nationPorts + " ports belong to a nation besides the capitals.");
            Require(freeCities >= 5, "Seed " + seed + ": only " + freeCities + " free cities.");

            Vector2 lisboa = Mouth(capitals[ContinentRegion.Iberia]);
            foreach (ArchipelagoWorld.IslandSite capital in capitals.Values)
                Require(globe.Routes.SameSea(lisboa, Mouth(capital)), "Seed " + seed + ": " + GlobeGeography.CapitalName(capital.Region) +
                    " cannot be reached by sea from Lisboa.");
            double routing = SailAround(globe, lisboa, Mouth(capitals[ContinentRegion.Africa]), "Lisboa", "Kilwa");
            routing += SailAround(globe, Mouth(capitals[ContinentRegion.Britain]), Mouth(capitals[ContinentRegion.Japan]), "London", "Sakai");

            report.Append("\n  Seed ").Append(seed).Append(": ").Append(globe.Sites.Count).Append(" places (").Append(islands)
                .Append(" islands, ").Append(ports).Append(" ports: ").Append(nationPorts).Append(" national, ").Append(freeCities)
                .Append(" free cities), generated in ").Append(globe.GenerationMilliseconds.ToString("0")).Append(" ms; two long voyages routed in ")
                .Append(routing.ToString("0")).Append(" ms.");
        }

        /// <summary>A mainland town stands a little inland, and its harbour mouth is open sea.</summary>
        private static void CheckHarbour(Globe globe, ArchipelagoWorld.IslandSite site)
        {
            float inland = globe.Land.Inland(site.Center.x, site.Center.y);
            Require(inland > 0f && inland < 30f, "Seed " + globe.Land.Seed + ": the town at " + site.Cell + " is not on the coast (" + inland.ToString("0") + " m inland).");
            Vector2 mouth = Mouth(site);
            Require(globe.Land.Inland(mouth.x, mouth.y) < 0f, "Seed " + globe.Land.Seed + ": the harbour at " + site.Cell + " opens onto land.");
        }

        /// <summary>The water off a town's pier, where ships steer for it (as <see cref="ArchipelagoWorld.Approach"/>).</summary>
        private static Vector2 Mouth(ArchipelagoWorld.IslandSite site)
        {
            float yaw = site.HarbourBearing * Mathf.Deg2Rad;
            return site.Center + new Vector2(Mathf.Sin(yaw), Mathf.Cos(yaw)) * (site.Radius * ArchipelagoWorld.ShoreRadiusFactor + HarbourMouth);
        }

        /// <summary>Sails a ship along the sea lanes and fails if she never arrives or cuts across a continent.</summary>
        private static double SailAround(Globe globe, Vector2 from, Vector2 to, string fromName, string toName)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            Vector2 position = from;
            float deepest = float.MinValue;
            int steps = 0;
            for (; steps < 4000 && (to - position).sqrMagnitude > 30f * 30f; steps++)
            {
                position = Vector2.MoveTowards(position, globe.Routes.RouteGoal(position, to), 20f);
                deepest = Mathf.Max(deepest, globe.Land.Inland(position.x, position.y));
            }
            string voyage = "Seed " + globe.Land.Seed + ": the voyage from " + fromName + " to " + toName;
            Require((to - position).sqrMagnitude <= 30f * 30f, voyage + " never arrived.");
            Require(deepest < 40f, voyage + " crossed land (" + deepest.ToString("0") + " m inland).");
            return clock.Elapsed.TotalMilliseconds;
        }

        private static void CheckDeterminism(int seed)
        {
            Globe first = Generate(seed), second = Generate(seed);
            Require(first.Sites.Count == second.Sites.Count, "Seed " + seed + " placed a different number of places the second time.");
            for (int i = 0; i < first.Sites.Count; i++)
                Require(first.Sites[i].Cell == second.Sites[i].Cell && first.Sites[i].Center == second.Sites[i].Center &&
                    first.Sites[i].Kind == second.Sites[i].Kind && first.Sites[i].Owner == second.Sites[i].Owner,
                    "Seed " + seed + " placed " + first.Sites[i].Cell + " differently the second time.");
            for (int i = 0; i < 64; i++)
            {
                float x = (i * 977 % 8000) - 4000f, z = (i * 613 % 8000) - 4000f;
                Require(Mathf.Approximately(first.Land.Inland(x, z), second.Land.Inland(x, z)), "Seed " + seed + "'s coastline is not deterministic.");
            }
        }

        /// <summary>Old saves keep the first archipelago, new worlds get the globe, and the charts survive a checkpoint.</summary>
        private static void CheckLayoutsAndCharts()
        {
            string directory = Path.GetFullPath("Temp/BoatshipsGlobeChecks/" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                BoatshipsSaveStore.Initialize(0, directory);
                Require(BoatshipsWorldLayout.Resolve(1111, true) == WorldLayout.Globe, "A new world did not get the globe.");
                Require(BoatshipsWorldLayout.Resolve(1111, false) == WorldLayout.Globe, "A new world forgot it was a globe.");
                File.WriteAllText(Path.Combine(directory, "boatships_port_seed_2222.json"), "{\"gold\":100}");
                Require(BoatshipsWorldLayout.Resolve(2222, false) == WorldLayout.Legacy, "A world saved before the globe lost its archipelago.");
                Require(BoatshipsWorldLayout.Resolve(2222, false) == WorldLayout.Legacy, "An old world did not keep its archipelago.");

                var grid = new bool[BoatshipsCharts.Size * BoatshipsCharts.Size];
                for (int i = 0; i < grid.Length; i++) grid[i] = (i / 7 + i / BoatshipsCharts.Size) % 5 == 0;
                string charts = Path.Combine(directory, "boatships_charts_v1_1111.json");
                BoatshipsSaveStore.Write(charts, JsonUtility.ToJson(BoatshipsCharts.Encode(grid)));
                Require(BoatshipsSaveStore.Commit(), "The checkpoint with the charts was not committed.");
                BoatshipsSaveStore.Initialize(0, directory);
                Require(BoatshipsWorldLayout.Resolve(1111, false) == WorldLayout.Globe, "The globe was not remembered across a checkpoint.");
                var restored = new bool[grid.Length];
                Require(BoatshipsCharts.Decode(JsonUtility.FromJson<ChartsState>(BoatshipsSaveStore.Read(charts)), restored),
                    "Saved charts could not be read back.");
                for (int i = 0; i < grid.Length; i++) Require(restored[i] == grid[i], "Saved charts came back different.");
            }
            finally { BoatshipsSaveStore.Shutdown(); }
        }

        private static void Require(bool condition, string message)
        { if (!condition) throw new InvalidOperationException(message); }
    }
}
#endif
