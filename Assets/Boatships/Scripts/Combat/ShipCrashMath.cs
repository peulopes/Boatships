using UnityEngine;

namespace Boatships
{
    /// <summary>A ship's outline on the sea, seen from above: a rectangle around its hull, in world metres.</summary>
    public readonly struct ShipFootprint
    {
        public readonly Vector2 Center;
        /// <summary>Unit vector toward the bow.</summary>
        public readonly Vector2 Forward;
        public readonly float HalfWidth;
        public readonly float HalfLength;
        /// <summary>Where the helm is taking her, in metres per second.</summary>
        public readonly Vector2 Velocity;

        public ShipFootprint(Vector2 center, Vector2 forward, float halfWidth, float halfLength, Vector2 velocity)
        {
            Center = center;
            Forward = forward.sqrMagnitude > 1e-8f ? forward.normalized : Vector2.up;
            HalfWidth = Mathf.Max(0.01f, halfWidth);
            HalfLength = Mathf.Max(0.01f, halfLength);
            Velocity = velocity;
        }

        /// <summary>Unit vector toward starboard.</summary>
        public Vector2 Right => new Vector2(Forward.y, -Forward.x);
        /// <summary>Deck area, standing in for the ship's weight when two hulls push each other apart.</summary>
        public float Mass => HalfWidth * HalfLength * 4f;

        /// <summary>The point of this outline nearest to <paramref name="point"/> (the point itself when inside).</summary>
        public Vector2 ClosestPoint(Vector2 point)
        {
            Vector2 offset = point - Center;
            float along = Mathf.Clamp(Vector2.Dot(offset, Forward), -HalfLength, HalfLength);
            float across = Mathf.Clamp(Vector2.Dot(offset, Right), -HalfWidth, HalfWidth);
            return Center + Forward * along + Right * across;
        }

        /// <summary>Half the outline's length along <paramref name="axis"/>.</summary>
        public float Extent(Vector2 axis) =>
            HalfLength * Mathf.Abs(Vector2.Dot(Forward, axis)) + HalfWidth * Mathf.Abs(Vector2.Dot(Right, axis));
    }

    /// <summary>What happened when two hulls met: where, how hard, and who took the blow.</summary>
    public readonly struct ShipContact
    {
        /// <summary>Unit vector from the first ship toward the second.</summary>
        public readonly Vector2 Normal;
        /// <summary>How far the outlines overlap, in metres.</summary>
        public readonly float Depth;
        public readonly Vector2 Point;
        /// <summary>Speed at which the hulls were closing, in metres per second (0 when drifting apart).</summary>
        public readonly float ClosingSpeed;

        public ShipContact(Vector2 normal, float depth, Vector2 point, float closingSpeed)
        {
            Normal = normal; Depth = depth; Point = point; ClosingSpeed = closingSpeed;
        }
    }

    /// <summary>Collision rules between ships, kept free of scene objects so they can be tested in Edit Mode. Speeds are
    /// at the command view's arcade pace; first-person callers convert with <see cref="BoatshipsSeaPace.AtArcadePace"/>.</summary>
    public static class ShipCrashMath
    {
        /// <summary>Below this closing speed hulls only bump and grind; no planks break and nobody falls.</summary>
        public const float GentleBumpSpeed = 1.2f;
        /// <summary>At this closing speed (and above) a crash does its worst.</summary>
        public const float FullCrashSpeed = 7f;
        /// <summary>Hull damage the rammed ship takes in the worst crash, before her hull strength divides it.</summary>
        public const float FullCrashDamage = 130f;
        /// <summary>A reinforced stem: a ship striking with her bow takes this much less damage than one struck abeam.</summary>
        public const float BowProtection = 0.6f;

        /// <summary>Separating-axis test between two outlines. The normal points from <paramref name="first"/> to <paramref name="second"/>.</summary>
        public static bool TryContact(in ShipFootprint first, in ShipFootprint second, out ShipContact contact)
        {
            contact = default;
            Vector2 between = second.Center - first.Center;
            float smallestOverlap = float.PositiveInfinity;
            Vector2 bestAxis = Vector2.zero;
            for (int axisIndex = 0; axisIndex < 4; axisIndex++)
            {
                Vector2 axis = axisIndex == 0 ? first.Forward : axisIndex == 1 ? first.Right : axisIndex == 2 ? second.Forward : second.Right;
                float separation = Mathf.Abs(Vector2.Dot(between, axis));
                float overlap = first.Extent(axis) + second.Extent(axis) - separation;
                if (overlap <= 0f) return false;
                if (overlap >= smallestOverlap) continue;
                smallestOverlap = overlap;
                bestAxis = Vector2.Dot(between, axis) >= 0f ? axis : -axis;
            }
            // Where the hulls touch: halfway between each hull's point nearest the other ship's centre.
            Vector2 point = (first.ClosestPoint(second.Center) + second.ClosestPoint(first.Center)) * 0.5f;
            float closing = Mathf.Max(0f, Vector2.Dot(first.Velocity - second.Velocity, bestAxis));
            contact = new ShipContact(bestAxis, smallestOverlap, point, closing);
            return true;
        }

        /// <summary>Brushing along a beach or nosing into it under easy sail does no harm; only driving in faster does.</summary>
        public const float GentleGroundingSpeed = 2.5f;
        /// <summary>Running onto a coast is cushioned by sand and shallows; rocks hole a hull outright.</summary>
        public const float CoastDamageFactor = 1f;
        public const float RockDamageFactor = 1.5f;

        /// <summary>0 for running gently ashore, rising to 1 for driving onto land or rocks at full speed.</summary>
        public static float GroundingSeverity(float speedIntoShore) =>
            Mathf.Clamp01((speedIntoShore - GentleGroundingSpeed) / (FullCrashSpeed - GentleGroundingSpeed));

        /// <summary>Share of her speed a ship keeps after striking land, which does not give way at all.</summary>
        public static float SpeedKeptAground(float severity) => Mathf.Clamp01(0.3f - 0.3f * severity);

        /// <summary>0 for a gentle bump, rising to 1 for a full-speed crash.</summary>
        public static float Severity(float closingSpeed) =>
            Mathf.Clamp01((closingSpeed - GentleBumpSpeed) / (FullCrashSpeed - GentleBumpSpeed));

        /// <summary>How squarely a ship strikes with her bow along <paramref name="towardOther"/>: 1 dead ahead, 0 abeam or astern.</summary>
        public static float BowOn(in ShipFootprint ship, Vector2 towardOther) =>
            Mathf.Max(0f, Vector2.Dot(ship.Forward, towardOther.normalized));

        /// <summary>Hull damage one ship takes from a crash of this severity, given how bow-on she struck.</summary>
        public static float HullDamage(float severity, float bowOn) =>
            severity <= 0f ? 0f : FullCrashDamage * severity * severity * (1f - BowProtection * Mathf.Clamp01(bowOn));

        /// <summary>How far each ship moves so the outlines stop overlapping: the lighter ship gives way more.</summary>
        public static void Separation(in ShipFootprint first, in ShipFootprint second, in ShipContact contact,
            out Vector2 firstShove, out Vector2 secondShove)
        {
            float total = first.Mass + second.Mass;
            float firstShare = total > 0f ? second.Mass / total : 0.5f;
            firstShove = -contact.Normal * contact.Depth * firstShare;
            secondShove = contact.Normal * contact.Depth * (1f - firstShare);
        }

        /// <summary>Share of its speed a ship keeps after the crash: a heavy ship rammed by a light one hardly slows.</summary>
        public static float SpeedKept(float severity, float ownMass, float otherMass)
        {
            float weight = otherMass / Mathf.Max(0.01f, ownMass + otherMass);
            return Mathf.Clamp01(1f - (0.35f + 0.6f * severity) * weight * 2f);
        }
    }
}
