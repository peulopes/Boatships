using System;
using UnityEngine;

namespace Boatships
{
    /// <summary>The ship's wheel, sails and anchors while the captain is on foot: W/S trim the sails (which stay set when
    /// nobody is at the wheel), A/D put the rudder over (it centres again when the wheel is let go), and Q lets go an
    /// anchor or weighs it. Let go with the helm hard over while she has way on, the anchor swings her round on the spot.</summary>
    public sealed class BoatshipsHelm
    {
        private const float SailChangePerSecond = 0.6f;
        private const float RudderPerSecond = 3f;
        private const float RudderCentringPerSecond = 1.5f;
        private const float BackingSail = -0.35f;
        /// <summary>How hard the snub of an anchor turn throws the people aboard (a stagger, not a fall).</summary>
        private const float AnchorTurnJolt = 0.35f;

        private ShipArcadeController movement;
        private BoatshipsAnchorGear gear;
        private VoxelHull hull;
        private float sail;
        private float rudder;
        private bool joltPending;

        /// <summary>Raised with a line for the captain when an anchor is let go, swings her, bites or is weighed.</summary>
        public event Action<string> Announced;

        /// <summary>Sail setting: <see cref="BackingSail"/> (backing) … 1 (full sail).</summary>
        public float Sail => sail;

        public string SailName =>
            sail <= -0.05f ? "backing" : sail < 0.05f ? "furled" : sail < 0.6f ? "half sail" : "full sail";

        /// <summary>The anchor's state for the status line, or "" while both anchors are stowed.</summary>
        public string AnchorStatus
        {
            get
            {
                if (movement == null) return "";
                BoatshipsAnchor anchor = movement.Anchor;
                switch (anchor.State)
                {
                    case AnchorState.Falling: return "Anchor: running out";
                    case AnchorState.Swinging: return "Anchor: swinging her round";
                    case AnchorState.Holding: return "At anchor — [Q] at the wheel weighs it";
                    case AnchorState.Weighing: return "Weighing anchor " + Mathf.RoundToInt(anchor.Progress * 100f) + "%";
                    default: return "";
                }
            }
        }

        /// <summary>True while an anchor holds her (or is being weighed): she will not sail until it is up.</summary>
        public bool AtAnchor => movement != null && (movement.Anchor.State == AnchorState.Holding || movement.Anchor.State == AnchorState.Weighing);

        /// <summary>Takes the ship over from the keyboard, keeping the way she already has, and hangs her anchors at the
        /// catheads of <paramref name="deck"/>.</summary>
        public void Take(ShipArcadeController shipMovement, DeckSpace deck)
        {
            if (movement != null) Release();
            movement = shipMovement;
            sail = movement != null ? Mathf.Clamp01(movement.CurrentSpeed / Mathf.Max(0.01f, movement.FullSpeed)) : 0f;
            rudder = 0f;
            joltPending = false;
            hull = deck != null ? deck.Hull : null;
            if (movement != null)
            {
                movement.Anchor.Stow();
                movement.Anchor.StateChanged += OnAnchorChanged;
                gear = BoatshipsAnchorGear.Create(deck, movement.Anchor);
            }
            Apply();
        }

        /// <summary>Furls the sails and centres the rudder: she drifts to a stop.</summary>
        public void Furl()
        {
            sail = 0f; rudder = 0f;
            Apply();
        }

        /// <summary>Lets go an anchor with the helm amidships, if none is down: she is brought up and rides where she lies.</summary>
        public void LetGoAnchor()
        {
            if (movement != null && !movement.Anchor.Down) movement.Anchor.LetGo(0f);
        }

        public void Steer(BoatshipsFirstPerson player, float deltaTime)
        {
            if (movement == null) return;
            if (player != null && player.AtHelm)
            {
                Vector2 input = player.HelmInput;
                sail = Mathf.Clamp(sail + input.y * SailChangePerSecond * deltaTime, BackingSail, 1f);
                rudder = Mathf.MoveTowards(rudder, input.x, RudderPerSecond * deltaTime);
                // The wheel being spun over counts as much as where the rudder has got to.
                if (player.HelmAnchorOrdered) WorkAnchor(Mathf.Abs(input.x) > 0.01f ? input.x : rudder);
            }
            else rudder = Mathf.MoveTowards(rudder, 0f, RudderCentringPerSecond * deltaTime);
            if (joltPending && player != null)
            {
                joltPending = false;
                if (hull != null && player.OnDeck(hull)) player.Jolt(movement.transform.forward, AnchorTurnJolt);
            }
            Apply();
        }

        /// <summary>Hands the ship back to the keyboard controls, her anchors weighed.</summary>
        public void Release()
        {
            if (movement != null)
            {
                movement.Anchor.StateChanged -= OnAnchorChanged;
                movement.Anchor.Stow();
                movement.ExternalControl = false; movement.ExternalThrottle = 0f; movement.ExternalRudder = 0f;
            }
            if (gear != null) UnityEngine.Object.Destroy(gear.gameObject);
            gear = null;
            movement = null;
            hull = null;
            joltPending = false;
        }

        /// <summary>[Q] at the wheel: lets go an anchor on the bow the helm is over to (or the starboard one with the helm
        /// amidships) or, once she is brought up, sets the crew to weigh it.</summary>
        private void WorkAnchor(float helmOver)
        {
            BoatshipsAnchor anchor = movement.Anchor;
            if (anchor.Weigh() || anchor.LetGo(helmOver)) return;
            Announced?.Invoke(anchor.State == AnchorState.Weighing ? "The crew are already heaving at the capstan."
                : "Wait for the anchor to bite before you weigh it.");
        }

        private void OnAnchorChanged(AnchorState state)
        {
            BoatshipsAnchor anchor = movement != null ? movement.Anchor : null;
            if (anchor == null) return;
            string line;
            switch (state)
            {
                case AnchorState.Falling:
                    line = anchor.SwingDirection < 0 ? "Let go the port anchor! Hold on!" :
                        anchor.SwingDirection > 0 ? "Let go the starboard anchor! Hold on!" : "Let go the anchor!";
                    break;
                case AnchorState.Swinging:
                    joltPending = true;
                    line = "The cable snubs taut and she skids round on her anchor!";
                    break;
                case AnchorState.Holding: line = "Brought up: she rides at anchor. [Q] at the wheel weighs it."; break;
                case AnchorState.Weighing: line = "Heave away! The crew man the capstan."; break;
                default: line = "Anchor's aweigh!"; break;
            }
            Announced?.Invoke(line);
        }

        private void Apply()
        {
            if (movement == null) return;
            movement.ExternalControl = true;
            movement.ExternalThrottle = sail;
            movement.ExternalRudder = rudder;
        }
    }
}
