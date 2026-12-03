using System;
using System.Collections.Generic;
using UnityEngine;

namespace Boatships
{
    /// <summary>One crash, between two hulls or of a hull onto a coast or rock, as told to whoever looks after the people aboard.</summary>
    public sealed class ShipCrash
    {
        public ShipCombatTarget First;
        /// <summary>The other ship; null when <see cref="First"/> struck land or a rock.</summary>
        public ShipCombatTarget Second;
        /// <summary>What <see cref="First"/> struck when there is no second ship.</summary>
        public ArchipelagoWorld.ShoreObstacle Shore;
        public Vector3 Point;
        /// <summary>Flat unit vector from the first ship toward the second.</summary>
        public Vector3 Normal;
        /// <summary>0 for a gentle bump, 1 for a full-speed crash.</summary>
        public float Severity;
        /// <summary>How squarely each ship struck with her bow (1 = rammed dead ahead).</summary>
        public float FirstBowOn, SecondBowOn;

        public bool Involves(ShipCombatTarget ship) => ship != null && (ship == First || ship == Second);
        public ShipCombatTarget Other(ShipCombatTarget ship) => ship == First ? Second : First;
        public float BowOn(ShipCombatTarget ship) => ship == First ? FirstBowOn : SecondBowOn;
        /// <summary>Which way people aboard this ship are flung: toward the blow, as the hull is knocked out from under them.</summary>
        public Vector3 LurchFor(ShipCombatTarget ship) => ship == First ? Normal : -Normal;
    }

    /// <summary>Keeps the ships of a sea battle from sailing through each other. Hulls that meet are pushed apart;
    /// ones that meet at speed crash: planks splinter (most on the ship struck abeam), both lose way,
    /// and <see cref="Crashed"/> tells the battle so the people aboard can be thrown about.</summary>
    public sealed class BoatshipsShipCollisions : MonoBehaviour
    {
        /// <summary>Hulls taper at bow, stern and keel, so the outline is drawn a little inside the deck's box.</summary>
        private const float OutlineWidthFactor = 0.9f;
        private const float OutlineLengthFactor = 0.92f;
        /// <summary>Hulls must have been apart this long for touching again to count as a new crash, so a ship pressing
        /// against another under full sail grinds along her side instead of crashing over and over.</summary>
        private const float SeparatedSecondsForNewCrash = 0.4f;

        private sealed class Tracked
        {
            public ShipCombatTarget Ship;
            public IShipCrashBody Body;
            public Behaviour BodyBehaviour;
            public ShipFlooding Flooding;
            public ArchipelagoNavigationLimiter Limiter;
            public float HalfWidth, HalfLength;
        }

        private readonly List<Tracked> ships = new List<Tracked>();
        private readonly Dictionary<(ShipCombatTarget, ShipCombatTarget), float> lastTouched =
            new Dictionary<(ShipCombatTarget, ShipCombatTarget), float>();
        private readonly ShipCrash crash = new ShipCrash();

        /// <summary>Raised after a crash's hull damage is dealt. The same instance is reused: copy what you keep.</summary>
        public event Action<ShipCrash> Crashed;

        public void Track(ShipCombatTarget ship)
        {
            if (ship == null || ship.Hull == null || ships.Exists(t => t.Ship == ship)) return;
            IShipCrashBody body = ship.GetComponent<IShipCrashBody>();
            DeckSpace deck = DeckSpace.Create(ship.Hull);
            if (body == null || deck == null) return;
            var tracked = new Tracked
            {
                Ship = ship, Body = body, BodyBehaviour = body as Behaviour, Flooding = ship.GetComponent<ShipFlooding>(),
                Limiter = ship.GetComponent<ArchipelagoNavigationLimiter>(),
                HalfWidth = deck.HalfWidth * OutlineWidthFactor, HalfLength = deck.HalfLength * OutlineLengthFactor
            };
            if (tracked.Limiter != null) tracked.Limiter.Struck += OnShoreStruck;
            ships.Add(tracked);
        }

        public void Untrack(ShipCombatTarget ship)
        {
            for (int i = ships.Count - 1; i >= 0; i--)
            {
                if (ships[i].Ship != ship) continue;
                StopListening(ships[i]);
                ships.RemoveAt(i);
            }
        }

        public void Clear()
        {
            foreach (Tracked tracked in ships) StopListening(tracked);
            ships.Clear();
            lastTouched.Clear();
        }

        private void OnDestroy() => Clear();

        private void StopListening(Tracked tracked)
        {
            if (tracked.Limiter != null) tracked.Limiter.Struck -= OnShoreStruck;
        }

        /// <summary>A tracked ship ran onto a coast or rock: the battle hears of it like any other crash.</summary>
        private void OnShoreStruck(ShoreStrike strike)
        {
            crash.First = strike.Ship; crash.Second = null; crash.Shore = strike.Obstacle;
            crash.Point = strike.Point; crash.Normal = strike.TowardObstacle;
            crash.Severity = strike.Severity;
            crash.FirstBowOn = strike.BowOn; crash.SecondBowOn = 0f;
            Crashed?.Invoke(crash);
        }

        private void FixedUpdate()
        {
            for (int i = ships.Count - 1; i >= 0; i--)
            {
                if (ships[i].Ship != null && ships[i].Ship.Hull != null) continue;
                StopListening(ships[i]);
                ships.RemoveAt(i);
            }
            for (int i = 0; i < ships.Count; i++)
            {
                if (!Collides(ships[i])) continue;
                for (int j = i + 1; j < ships.Count; j++)
                    if (Collides(ships[j])) Resolve(ships[i], ships[j]);
            }
        }

        /// <summary>Sinking wrecks and ships whose mover is switched off (a prize under tow) are left out.</summary>
        private static bool Collides(Tracked tracked) =>
            tracked.Ship.gameObject.activeInHierarchy && tracked.Ship.RemainingVoxels > 0 &&
            (tracked.Flooding == null || !tracked.Flooding.IsSinking) &&
            (tracked.BodyBehaviour == null || tracked.BodyBehaviour.isActiveAndEnabled);

        private void Resolve(Tracked first, Tracked second)
        {
            ShipFootprint a = Footprint(first), b = Footprint(second);
            if (!ShipCrashMath.TryContact(a, b, out ShipContact contact)) return;

            float severity = ShipCrashMath.Severity(BoatshipsSeaPace.AtArcadePace(contact.ClosingSpeed));
            ShipCrashMath.Separation(a, b, contact, out Vector2 firstShove, out Vector2 secondShove);
            float firstKept = 1f, secondKept = 1f;
            bool crashes = FreshContact(first, second) && severity > 0f;
            if (crashes)
            {
                firstKept = ShipCrashMath.SpeedKept(severity, a.Mass, b.Mass);
                secondKept = ShipCrashMath.SpeedKept(severity, b.Mass, a.Mass);
            }
            first.Body.Shove(ToWorld(firstShove), firstKept);
            second.Body.Shove(ToWorld(secondShove), secondKept);
            if (crashes) Crash(first, second, a, b, contact, severity);
        }

        private void Crash(Tracked first, Tracked second, in ShipFootprint a, in ShipFootprint b, in ShipContact contact, float severity)
        {
            float firstBowOn = ShipCrashMath.BowOn(a, contact.Normal);
            float secondBowOn = ShipCrashMath.BowOn(b, -contact.Normal);
            float waterline = (first.Ship.transform.position.y + second.Ship.transform.position.y) * 0.5f;
            Vector3 point = new Vector3(contact.Point.x, waterline, contact.Point.y);
            float radius = 0.3f + 0.4f * severity;
            // A heavy ship hits harder than she is hit.
            float firstWeight = Mathf.Clamp(2f * b.Mass / (a.Mass + b.Mass), 0.5f, 1.5f);
            float secondWeight = Mathf.Clamp(2f * a.Mass / (a.Mass + b.Mass), 0.5f, 1.5f);
            first.Ship.ReceiveImpact(point, ShipCrashMath.HullDamage(severity, firstBowOn) * firstWeight, radius);
            second.Ship.ReceiveImpact(point, ShipCrashMath.HullDamage(severity, secondBowOn) * secondWeight, radius);
            BoatshipsAudio.Play(Sfx.HullHit, point, Mathf.Lerp(0.5f, 1f, severity));
            BoatshipsAudio.Play(Sfx.Splash, point, Mathf.Lerp(0.3f, 0.9f, severity));
            if (severity > 0.4f) BoatshipsAudio.Play(Sfx.Hammer, point, severity);

            crash.First = first.Ship; crash.Second = second.Ship; crash.Shore = ArchipelagoWorld.ShoreObstacle.None;
            crash.Point = point; crash.Normal = ToWorld(contact.Normal);
            crash.Severity = severity;
            crash.FirstBowOn = firstBowOn; crash.SecondBowOn = secondBowOn;
            Crashed?.Invoke(crash);
        }

        /// <summary>Records that the pair touches now; true if they had been apart long enough for this to be a new blow.</summary>
        private bool FreshContact(Tracked first, Tracked second)
        {
            // Pairs are always visited in list order, so (first, second) names the pair the same way each step.
            var key = (first.Ship, second.Ship);
            bool fresh = !lastTouched.TryGetValue(key, out float touchedAt) || Time.time - touchedAt > SeparatedSecondsForNewCrash;
            lastTouched[key] = Time.time;
            return fresh;
        }

        private static ShipFootprint Footprint(Tracked tracked)
        {
            Transform hull = tracked.Ship.Hull.transform;
            float scale = Mathf.Max(0.01f, hull.lossyScale.x);
            Vector3 center = hull.position, forward = hull.forward, velocity = tracked.Body.PlanarVelocity;
            return new ShipFootprint(new Vector2(center.x, center.z), new Vector2(forward.x, forward.z),
                tracked.HalfWidth * scale, tracked.HalfLength * scale, new Vector2(velocity.x, velocity.z));
        }

        private static Vector3 ToWorld(Vector2 flat) => new Vector3(flat.x, 0f, flat.y);
    }
}
