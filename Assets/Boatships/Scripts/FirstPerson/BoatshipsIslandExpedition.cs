using UnityEngine;

namespace Boatships
{
    /// <summary>Exploring an island's coast in first person, as in a sea battle: the captain stands at the wheel
    /// and sails the ship in close, then rows ashore from the rail to walk the island, and rows back again.</summary>
    public sealed class BoatshipsIslandExpedition : MonoBehaviour
    {
        /// <summary>How far from the ship a beach may be and still be rowed to, in metres.</summary>
        private const float LandingReach = 30f;
        private const float LandingSearchStep = 1f;
        private const float LandingSearchSeconds = 0.5f;
        /// <summary>Ground lower than this is surf and shallows, not a beach to land on.</summary>
        private const float LowestLandingHeight = 0.3f;
        private const float KnockOutSeconds = 4f;

        private BoatshipsFirstPerson player;
        private BoatshipsTravelController travel;
        private BoatshipsShoreFinds finds;
        private readonly BoatshipsHelm helm = new BoatshipsHelm();

        private ShipCombatTarget ship;
        private ShipFlooding flooding;
        private ArchipelagoNavigationLimiter limiter;
        private DeckSpace deck;
        private Vector3 helmLocal;
        private GameObject wheel;
        private ArchipelagoWorld.IslandSite island;
        private bool landingInReach;
        private Vector3 landingPoint;
        private Vector3 shoreLanding;
        private float nextLandingSearch;
        private float nextStatus;

        public bool Active { get; private set; }
        public bool Ashore { get; private set; }

        public void Configure(BoatshipsFirstPerson firstPerson, BoatshipsTravelController controller, BoatshipsShoreFinds shoreFinds)
        {
            player = firstPerson; travel = controller; finds = shoreFinds;
            player.Downed += OnDowned;
            helm.Announced += Announce;
        }

        private void OnDestroy()
        {
            helm.Announced -= Announce;
            if (player != null) player.Downed -= OnDowned;
            if (limiter != null) limiter.Struck -= OnShoreStruck;
        }

        /// <summary>Puts the captain at the wheel of their ship off <paramref name="site"/>.</summary>
        public bool Begin(ShipCombatTarget ownShip, ShipArcadeController shipMovement, ArchipelagoWorld.IslandSite site)
        {
            if (Active || ownShip == null || player == null || player.Active) return false;
            ShipFlooding shipFlooding = ownShip.GetComponent<ShipFlooding>();
            if (shipFlooding != null && shipFlooding.IsSinking) return false;
            DeckSpace shipDeck = DeckSpace.Create(ownShip.Hull);
            if (shipDeck == null) return false;
            ship = ownShip; flooding = shipFlooding; deck = shipDeck; island = site;
            helmLocal = BoatshipsDeckProps.HelmLocal(deck);
            wheel = BoatshipsDeckProps.CreateWheel(deck, helmLocal);
            helm.Take(shipMovement, deck);
            limiter = ownShip.GetComponent<ArchipelagoNavigationLimiter>();
            if (limiter != null) limiter.Struck += OnShoreStruck;
            Active = true; Ashore = false;
            landingInReach = false; nextLandingSearch = 0f;
            BoardShip(helmLocal, true);
            travel.Notify("Off the coast of " + BoatshipsNames.Island(island) + ". Sail in close to a beach, then go ashore from the rail.");
            return true;
        }

        public void End()
        {
            if (!Active) return;
            Active = false; Ashore = false;
            if (finds != null) finds.Clear();
            helm.Release();
            if (limiter != null) limiter.Struck -= OnShoreStruck;
            limiter = null;
            if (wheel != null) Destroy(wheel);
            wheel = null;
            if (player != null && player.Active) player.End();
            ship = null; deck = null; flooding = null;
        }

        // ───────────────────────────── Aboard and ashore ─────────────────────────────

        private void BoardShip(Vector3 local, bool takeWheel)
        {
            Ashore = false;
            player.BeginDeck(deck.Hull, local, 0f);
            if (takeWheel) player.MountHelm(helmLocal);
            player.AddInteractable(new FpsInteractable
            {
                Position = () => deck != null && deck.Valid ? deck.ToWorld(helmLocal) : Vector3.zero,
                Prompt = "Take the wheel", Radius = 0.6f,
                Available = () => !Ashore && deck != null && player.OnDeck(deck.Hull),
                Use = () => player.MountHelm(helmLocal)
            });
            player.AddInteractable(new FpsInteractable
            {
                Position = () => deck != null && deck.Valid ? deck.ToWorld(RailToward(landingPoint)) : Vector3.zero,
                Prompt = "Lower the boat and row ashore", Radius = 0.8f,
                Available = () => !Ashore && landingInReach && deck != null && player.OnDeck(deck.Hull),
                Use = GoAshore
            });
            player.SetExit("Leave the island", travel.LeaveLocal); // one step up: the island's menu
        }

        private void GoAshore()
        {
            if (!landingInReach || deck == null) return;
            // The crew furl the sails and let go the anchor: she rides where she lies while her captain is ashore.
            helm.Furl();
            helm.LetGoAnchor();
            Ashore = true;
            shoreLanding = landingPoint;
            Vector2 inland = island.Center - new Vector2(shoreLanding.x, shoreLanding.z);
            float facing = inland.sqrMagnitude > 0.01f ? Mathf.Atan2(inland.x, inland.y) * Mathf.Rad2Deg : 0f;
            player.BeginGround(shoreLanding + Vector3.up * 0.05f, facing);
            player.AddInteractable(new FpsInteractable
            {
                Position = () => shoreLanding,
                Prompt = "Row back out to your ship", Radius = 1.5f,
                Available = () => Ashore,
                Use = RowBack
            });
            player.SetExit("Row back to your ship", RowBack); // one step back: the deck, not the open sea
            if (finds != null) finds.Populate(island, shoreLanding);
            BoatshipsAudio.Play(Sfx.Splash, shoreLanding, 0.5f);
            travel.Notify("You row ashore on " + BoatshipsNames.Island(island) + ". Search the beaches and the hills; the boat waits to take you back.");
        }

        private void RowBack()
        {
            if (deck == null || !deck.Valid) return;
            if (finds != null) finds.Clear();
            BoardShip(RailToward(shoreLanding), false);
            travel.Notify(helm.AtAnchor ? "Back aboard. She rides at anchor: take the wheel and [Q] weighs it to sail on."
                : "Back aboard. Take the wheel to sail on.");
        }

        /// <summary>Helm orders are news on deck; ashore, out of earshot, they would only bury what the captain finds.</summary>
        private void Announce(string line)
        {
            if (Active && !Ashore && travel != null) travel.Notify(line);
        }

        /// <summary>Running onto the coast or a rock throws the captain about on deck, as in a battle.</summary>
        private void OnShoreStruck(ShoreStrike strike)
        {
            if (!Active || Ashore || deck == null || !player.OnDeck(deck.Hull)) return;
            player.Jolt(strike.TowardObstacle, strike.Severity);
            if (strike.Severity >= 0.15f)
                travel.Notify(strike.Obstacle == ArchipelagoWorld.ShoreObstacle.Rock ? "We've struck the rocks! Check for leaks!" : "We've run aground! Back the sails!");
        }

        private void OnDowned()
        {
            if (!Active) return;
            if (!Ashore) { player.KnockOut(KnockOutSeconds, null); return; } // thrown down on deck by a crash
            // Beaten by the cache's guards: the crew drag the captain back to the boat on the beach.
            player.KnockOut(KnockOutSeconds, () =>
            {
                if (!Active || !Ashore) return;
                Vector2 inland = island.Center - new Vector2(shoreLanding.x, shoreLanding.z);
                player.TeleportGround(shoreLanding + Vector3.up * 0.05f, Mathf.Atan2(inland.x, inland.y) * Mathf.Rad2Deg);
                travel.Notify("You come to by the boat, your head ringing. The pirates still hold their cache.");
            });
        }

        // ───────────────────────────── Frame ─────────────────────────────

        private void Update()
        {
            if (!Active) return;
            if (ship == null || deck == null || !deck.Valid || !player.Active) { End(); return; }
            if (flooding != null && flooding.IsSinking) { End(); travel.Notify("Your ship is sinking!"); return; }
            helm.Steer(player, Time.deltaTime);
            if (!Ashore && Time.time >= nextLandingSearch)
            {
                nextLandingSearch = Time.time + LandingSearchSeconds;
                landingInReach = TryFindLanding(out landingPoint);
            }
            if (Time.time >= nextStatus) { nextStatus = Time.time + 0.25f; UpdateStatus(); }
        }

        private void UpdateStatus()
        {
            string place = BoatshipsNames.Island(island);
            string advice = Ashore ? "Ashore on " + place + ". " + (finds != null ? finds.Summary() + " " : "") +
                    "The boat on the beach takes you back to your ship."
                : landingInReach ? "A beach is in reach: go to the rail to row ashore."
                : player.AtHelm ? "Sail in close to " + place + ": W/S trim the sails, A/D steer, Q lets go the anchor. [E] lets go of the wheel."
                : "Off " + place + ". Take the wheel to sail closer.";
            string anchor = helm.AnchorStatus;
            string sails = Ashore ? "" : "Sails: " + helm.SailName + "   " + (anchor.Length > 0 ? anchor + "   " : "");
            player.SetStatus(sails + advice + (travel.HasMessage ? "\n" + travel.Message : ""));
        }

        /// <summary>Walks inland from the ship toward the island's centre and finds the first dry ground of the island.</summary>
        private bool TryFindLanding(out Vector3 point)
        {
            point = Vector3.zero;
            Vector3 from = ship.transform.position;
            Vector2 inland = island.Center - new Vector2(from.x, from.z);
            if (inland.sqrMagnitude < 0.01f) return false;
            Vector2 direction = inland.normalized;
            float limit = Mathf.Min(LandingReach, inland.magnitude);
            for (float distance = LandingSearchStep; distance <= limit; distance += LandingSearchStep)
            {
                Vector3 above = new Vector3(from.x + direction.x * distance, 80f, from.z + direction.y * distance);
                if (!Physics.Raycast(above, Vector3.down, out RaycastHit hit, 160f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    continue;
                if (hit.point.y < LowestLandingHeight || hit.collider.GetComponentInParent<ProceduralIslandChunk>() == null) continue;
                point = hit.point;
                return true;
            }
            return false;
        }

        /// <summary>The rail on the side of the ship facing a world point.</summary>
        private Vector3 RailToward(Vector3 world)
        {
            Vector3 local = deck.ToLocal(world);
            return deck.Rail(local.x >= 0f ? 1 : -1, Mathf.Clamp(local.z / Mathf.Max(0.01f, deck.HalfLength), -0.7f, 0.7f));
        }
    }
}
