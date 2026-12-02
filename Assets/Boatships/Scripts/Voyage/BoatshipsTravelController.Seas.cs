using System.Collections.Generic;
using UnityEngine;

namespace Boatships
{
    /// <summary>The seas at the globe's scale. The world is far too wide to keep every ship in it sailing, so ordinary
    /// ships live within reach of the flagship: they put out from harbours near her, sail on to ports near them, and are
    /// forgotten once far astern (lords, quest ships, employers and siege fleets sail on). Mainland harbours are reached
    /// through their harbour mouth, and a new captain starts in a capital of their home faction.
    /// The first archipelago keeps its old rules, random draws included.</summary>
    public sealed partial class BoatshipsTravelController
    {
        /// <summary>How far from the flagship ships are spawned, and from a port its jobs and ships are sent, on the globe.</summary>
        private const float GlobeReach = 1400f;
        /// <summary>Ordinary ships further than this from the flagship are dropped, to be replaced nearer her.</summary>
        private const float GlobeForgetDistance = 2000f;
        private readonly List<ArchipelagoWorld.IslandSite> reachable = new List<ArchipelagoWorld.IslandSite>();

        /// <summary>Always true on the first archipelago; on the globe, true when a site lies within reach of a point.</summary>
        private bool WithinReach(ArchipelagoWorld.IslandSite site, Vector2 from) =>
            !world.IsGlobe || (site.Center - from).sqrMagnitude <= GlobeReach * GlobeReach;

        private bool NearPlayer(ArchipelagoWorld.IslandSite site) => WithinReach(site, state.position);

        /// <summary>Where a ship steers for a site: a mainland town's harbour mouth, or the island itself.</summary>
        private Vector2 Landfall(ArchipelagoWorld.IslandSite site) => world.Approach(site);

        /// <summary>Drops ordinary ships that have fallen far behind the flagship on the globe.</summary>
        private void ForgetDistantParties()
        {
            if (!world.IsGlobe) return;
            float limit = GlobeForgetDistance * GlobeForgetDistance;
            for (int i = state.parties.Count - 1; i >= 0; i--)
            {
                MapParty party = state.parties[i];
                if (party.employer || party.siegeFleet || !string.IsNullOrEmpty(party.lordId) || !string.IsNullOrEmpty(party.questId) ||
                    party.id == state.interceptId) continue;
                if ((party.position - state.position).sqrMagnitude > limit) state.parties.RemoveAt(i);
            }
        }

        /// <summary>Sends a merchant or navy ship on to a port within reach of where she is (globe only; false elsewhere).</summary>
        private bool RetargetWithinReach(MapParty party)
        {
            if (!world.IsGlobe) return false;
            reachable.Clear();
            foreach (ArchipelagoWorld.IslandSite port in ports)
                if (port.Cell != party.destination && WithinReach(port, party.position)) reachable.Add(port);
            if (reachable.Count > 0) party.destination = reachable[random.Next(reachable.Count)].Cell;
            return true;
        }

        /// <summary>Where a job out of a port is bound: any other port on the first archipelago, one within reach on the globe.</summary>
        private ArchipelagoWorld.IslandSite JobDestination(ArchipelagoWorld.IslandSite port, System.Random rng)
        {
            ArchipelagoWorld.IslandSite destination = port;
            if (!world.IsGlobe)
            {
                for (int i = 0; i < 8 && destination.Cell == port.Cell; i++) destination = ports[rng.Next(ports.Count)];
                return destination;
            }
            reachable.Clear();
            foreach (ArchipelagoWorld.IslandSite other in ports)
                if (other.Cell != port.Cell && WithinReach(other, port.Center)) reachable.Add(other);
            return reachable.Count > 0 ? reachable[rng.Next(reachable.Count)] : port;
        }

        /// <summary>A berth off a mainland harbour: out along the harbour bearing (never across the land behind the town),
        /// drawn a little toward the side the ship comes from so ships do not stack.</summary>
        private Vector2 HarbourBerth(ArchipelagoWorld.IslandSite site, Vector2 from, float extra)
        {
            Vector2 outward = Landfall(site) - site.Center;
            outward = outward.sqrMagnitude > 0.01f ? outward.normalized : Vector2.down;
            var side = new Vector2(-outward.y, outward.x);
            Vector2 toward = from - site.Center;
            float lateral = toward.sqrMagnitude > 0.01f ? Vector2.Dot(toward.normalized, side) * 8f : 0f;
            return KeepOnWater(site.Center + outward * (site.Radius * 0.78f + extra) + side * lateral);
        }

        /// <summary>Lower is a better home port: the captain's faction first, then (on the globe) a capital, then the port
        /// nearest the middle of the world.</summary>
        private float HomePortScore(ArchipelagoWorld.IslandSite port, int homeFaction)
        {
            float score = port.Center.magnitude + (BoatshipsFactions.OfPort(port.Cell) == homeFaction ? 0f : 10000f);
            return world.IsGlobe && !port.OnContinent ? score + 5000f : score;
        }
    }
}
