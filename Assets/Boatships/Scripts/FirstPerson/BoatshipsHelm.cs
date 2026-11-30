using UnityEngine;

namespace Boatships
{
    /// <summary>The ship's wheel and sails while the captain is on foot: W/S trim the sails (which stay set when
    /// nobody is at the wheel), A/D put the rudder over (it centres again when the wheel is let go).</summary>
    public sealed class BoatshipsHelm
    {
        private const float SailChangePerSecond = 0.6f;
        private const float RudderPerSecond = 3f;
        private const float RudderCentringPerSecond = 1.5f;
        private const float BackingSail = -0.35f;

        private ShipArcadeController movement;
        private float sail;
        private float rudder;

        /// <summary>Sail setting: <see cref="BackingSail"/> (backing) … 1 (full sail).</summary>
        public float Sail => sail;

        public string SailName =>
            sail <= -0.05f ? "backing" : sail < 0.05f ? "furled" : sail < 0.6f ? "half sail" : "full sail";

        /// <summary>Takes the ship over from the keyboard, keeping the way she already has.</summary>
        public void Take(ShipArcadeController shipMovement, float topSpeed)
        {
            movement = shipMovement;
            sail = movement != null ? Mathf.Clamp01(movement.CurrentSpeed / Mathf.Max(0.1f, topSpeed)) : 0f;
            rudder = 0f;
            Apply();
        }

        /// <summary>Furls the sails and centres the rudder: she drifts to a stop.</summary>
        public void Furl()
        {
            sail = 0f; rudder = 0f;
            Apply();
        }

        public void Steer(BoatshipsFirstPerson player, float deltaTime)
        {
            if (movement == null) return;
            if (player != null && player.AtHelm)
            {
                Vector2 input = player.HelmInput;
                sail = Mathf.Clamp(sail + input.y * SailChangePerSecond * deltaTime, BackingSail, 1f);
                rudder = Mathf.MoveTowards(rudder, input.x, RudderPerSecond * deltaTime);
            }
            else rudder = Mathf.MoveTowards(rudder, 0f, RudderCentringPerSecond * deltaTime);
            Apply();
        }

        /// <summary>Hands the ship back to the keyboard controls.</summary>
        public void Release()
        {
            if (movement != null) { movement.ExternalControl = false; movement.ExternalThrottle = 0f; movement.ExternalRudder = 0f; }
            movement = null;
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
