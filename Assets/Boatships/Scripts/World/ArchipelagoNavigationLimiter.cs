using System;
using UnityEngine;

namespace Boatships
{
    /// <summary>A ship striking a coast or a sea rock, as told to whoever looks after the people aboard.</summary>
    public readonly struct ShoreStrike
    {
        public readonly ShipCombatTarget Ship;
        public readonly ArchipelagoWorld.ShoreObstacle Obstacle;
        public readonly Vector3 Point;
        /// <summary>Flat unit vector from the ship toward what she struck.</summary>
        public readonly Vector3 TowardObstacle;
        public readonly float Severity;
        public readonly float BowOn;

        public ShoreStrike(ShipCombatTarget ship, ArchipelagoWorld.ShoreObstacle obstacle, Vector3 point,
            Vector3 towardObstacle, float severity, float bowOn)
        {
            Ship = ship; Obstacle = obstacle; Point = point; TowardObstacle = towardObstacle; Severity = severity; BowOn = bowOn;
        }
    }

    /// <summary>Keeps a ship within the finite world and off coastlines and sea rocks.
    /// Runs after the existing kinematic arcade movement controller. A ship driven onto land or rocks at speed
    /// crashes: her hull is holed (rocks are worse than a beach), she loses her way, and <see cref="Struck"/> is raised.</summary>
    [DefaultExecutionOrder(300)]
    [RequireComponent(typeof(Rigidbody))]
    public sealed class ArchipelagoNavigationLimiter : MonoBehaviour
    {
        /// <summary>Contact must have broken off this long for touching again to count as a new crash,
        /// so a ship pressed against a coast grinds along it instead of crashing over and over.</summary>
        private const float SeparatedSecondsForNewCrash = 0.4f;

        [SerializeField] private ArchipelagoWorld world;
        [SerializeField, Min(0f)] private float clearance = 3.2f;
        private Rigidbody body;
        private ShipCombatTarget ship;
        private IShipCrashBody crashBody;
        private Behaviour crashBodyBehaviour;
        private float lastTouchedAt = float.NegativeInfinity;

        /// <summary>Raised after a crash's hull damage is dealt.</summary>
        public event Action<ShoreStrike> Struck;

        public void Configure(ArchipelagoWorld generatedWorld) { world = generatedWorld; }

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            ship = GetComponent<ShipCombatTarget>();
            crashBody = GetComponent<IShipCrashBody>();
            crashBodyBehaviour = crashBody as Behaviour;
        }

        private void FixedUpdate()
        {
            if (world == null || body == null) return;
            Vector3 current = body.position;
            Vector3 constrained = world.KeepShipOnWater(current, clearance, out ArchipelagoWorld.ShoreObstacle struck);
            Vector3 push = constrained - current;
            if (push.sqrMagnitude <= 0.0001f) return;
            body.position = constrained;
            if (struck == ArchipelagoWorld.ShoreObstacle.None) return; // the edge of the world, not land
            push.y = 0f;
            if (push.sqrMagnitude > 1e-8f) StrikeShore(struck, constrained, -push.normalized);
        }

        private void StrikeShore(ArchipelagoWorld.ShoreObstacle obstacle, Vector3 position, Vector3 towardObstacle)
        {
            bool fresh = Time.time - lastTouchedAt > SeparatedSecondsForNewCrash;
            lastTouchedAt = Time.time;
            // A ship whose mover is switched off (a prize under tow) has no way on her of her own.
            if (!fresh || ship == null || crashBody == null || ship.RemainingVoxels <= 0) return;
            if (crashBodyBehaviour != null && !crashBodyBehaviour.isActiveAndEnabled) return;
            float severity = ShipCrashMath.GroundingSeverity(BoatshipsSeaPace.AtArcadePace(Vector3.Dot(crashBody.PlanarVelocity, towardObstacle)));
            if (severity <= 0f) return;

            Vector3 forward = transform.forward;
            forward.y = 0f;
            float bowOn = forward.sqrMagnitude > 1e-6f ? Mathf.Max(0f, Vector3.Dot(forward.normalized, towardObstacle)) : 0f;
            float factor = obstacle == ArchipelagoWorld.ShoreObstacle.Rock ? ShipCrashMath.RockDamageFactor : ShipCrashMath.CoastDamageFactor;
            // Aimed past the hull toward the land, the impact lands on the planks that met it.
            Vector3 point = position + towardObstacle * clearance;
            ship.ReceiveImpact(point, ShipCrashMath.HullDamage(severity, bowOn) * factor, 0.3f + 0.45f * severity);
            crashBody.Shove(Vector3.zero, ShipCrashMath.SpeedKeptAground(severity));
            BoatshipsAudio.Play(Sfx.HullHit, point, Mathf.Lerp(0.5f, 1f, severity));
            BoatshipsAudio.Play(Sfx.Splash, point, Mathf.Lerp(0.4f, 1f, severity));
            if (severity > 0.4f) BoatshipsAudio.Play(Sfx.Hammer, point, severity);
            Struck?.Invoke(new ShoreStrike(ship, obstacle, point, towardObstacle, severity, bowOn));
        }
    }
}
