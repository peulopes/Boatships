using UnityEngine;

namespace Boatships
{
    /// <summary>The dry dock's show camera: it eases to the framing of whatever part of the ship is picked, swoops in
    /// when the dock opens, lets the player orbit and zoom, drifts slowly round the ship while she is shown whole, and
    /// keeps out of the dock's stone walls. Plain C#, driven by <see cref="BoatshipsDryDock"/>.</summary>
    public sealed class BoatshipsDryDockCamera
    {
        private const float Ease = 3.6f;
        private const float DriftSpeed = 4.5f;
        private const float DriftAfter = 5f;
        private const float MinZoom = 0.45f, MaxZoom = 2.2f;
        /// <summary>The farthest the camera goes from what it looks at, so it stays among the dock's scenery.</summary>
        private const float MaxDistance = 16f;

        private readonly Camera camera;
        private readonly Transform ship;
        private readonly BoatshipsDryDockStage stage;
        private DryDockShot shot;
        private Vector3 focus;
        private float yaw, pitch, distance;
        private float playerYaw, playerPitch, zoom = 1f, drift, idle;

        /// <summary><paramref name="shipSpace"/> is the stand-in the ship is drawn at; shots are given in her space.</summary>
        public BoatshipsDryDockCamera(Camera camera, Transform shipSpace, BoatshipsDryDockStage stage)
        {
            this.camera = camera; ship = shipSpace; this.stage = stage;
        }

        /// <summary>Eases to a new framing. The player's own orbit and zoom are kept unless <paramref name="reset"/>.</summary>
        public void Show(DryDockShot next, bool reset)
        {
            shot = next;
            if (!reset) return;
            playerYaw = playerPitch = drift = 0f;
            zoom = 1f;
        }

        /// <summary>Starts high and wide and swoops down onto the framing, as the dock opens.</summary>
        public void SwoopTo(DryDockShot next)
        {
            Show(next, true);
            focus = next.Focus + Vector3.up * 1.5f;
            yaw = next.Yaw + 75f; pitch = Mathf.Min(70f, next.Pitch + 32f); distance = Mathf.Min(next.Distance * 1.9f, MaxDistance);
            idle = 0f;
            Apply(0f);
        }

        /// <summary>Turns the view round the ship (degrees), as from a mouse drag or a stick.</summary>
        public void Orbit(float yawDegrees, float pitchDegrees)
        {
            playerYaw += yawDegrees;
            playerPitch = Mathf.Clamp(playerPitch + pitchDegrees, -12f - shot.Pitch, 72f - shot.Pitch);
            idle = 0f;
        }

        /// <summary>Moves in (factor below 1) or out.</summary>
        public void Zoom(float factor)
        {
            zoom = Mathf.Clamp(zoom * factor, MinZoom, MaxZoom);
            idle = 0f;
        }

        public void Tick(float deltaTime)
        {
            idle += deltaTime;
            if (shot.Drift && idle > DriftAfter) drift += DriftSpeed * deltaTime;
            float k = 1f - Mathf.Exp(-Ease * deltaTime);
            focus = Vector3.Lerp(focus, shot.Focus, k);
            yaw = Mathf.LerpAngle(yaw, shot.Yaw + playerYaw + drift, k);
            pitch = Mathf.Lerp(pitch, shot.Pitch + playerPitch, k);
            distance = Mathf.Lerp(distance, Mathf.Min(shot.Distance * zoom, MaxDistance), k);
            Apply(Time.unscaledTime);
        }

        private void Apply(float time)
        {
            if (camera == null || ship == null) return;
            Vector3 offset = Quaternion.Euler(pitch, yaw, 0f) * new Vector3(0f, 0f, -distance);
            // A slow hand-held sway, so the showroom never looks frozen.
            Vector3 sway = new Vector3(Mathf.Sin(time * 0.37f), Mathf.Sin(time * 0.53f + 1.3f), 0f) * 0.025f;
            Vector3 position = ship.TransformPoint(focus + offset + sway);
            if (stage != null) position = stage.KeepClear(position);
            Transform eye = camera.transform;
            eye.position = position;
            eye.rotation = Quaternion.LookRotation(ship.TransformPoint(focus) - position, Vector3.up);
        }
    }
}
