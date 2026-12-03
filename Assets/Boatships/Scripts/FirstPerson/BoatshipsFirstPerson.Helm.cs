using UnityEngine;
using UnityEngine.InputSystem;

namespace Boatships
{
    /// <summary>The captain at the ship's wheel: steering and sail input, and the order to let go or weigh an anchor.</summary>
    public sealed partial class BoatshipsFirstPerson
    {
        private const string HelmPrompt =
            "At the wheel  —  [A/D] steer   [W/S] raise or lower sail   [Q] anchor (with the helm hard over: anchor turn)   [E] let go";

        /// <summary>Standing at the ship's wheel: WASD steers the ship (read <see cref="HelmInput"/>).</summary>
        public bool AtHelm => atHelm;
        public Vector2 HelmInput { get; private set; }
        /// <summary>True for the one frame the captain at the wheel orders an anchor let go or weighed ([Q]).</summary>
        public bool HelmAnchorOrdered { get; private set; }

        /// <summary>Takes the wheel standing at <paramref name="standLocal"/> (deck space), facing the bow.</summary>
        public void MountHelm(Vector3 standLocal)
        {
            if (mode != Mode.Deck || deck == null) return;
            mounted = null;
            atHelm = true;
            deckLocal = deck.Constrain(standLocal, standLocal);
            yaw = 0f;
        }

        private void ReadHelm(bool input, Vector2 move)
        {
            HelmInput = atHelm ? move : Vector2.zero;
            Keyboard keyboard = Keyboard.current;
            HelmAnchorOrdered = atHelm && input && keyboard != null && keyboard.qKey.wasPressedThisFrame;
        }

        private void ClearHelmInput()
        {
            HelmInput = Vector2.zero;
            HelmAnchorOrdered = false;
        }
    }
}
