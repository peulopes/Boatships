using UnityEngine;
using UnityEngine.UI;

namespace Boatships
{
    /// <summary>Covers the 3D view when the player leaves the world map for a local place (harbour, town, coast or
    /// battle) until the islands around the destination have finished building, then fades it in. The destination
    /// itself is built during the change of place; its neighbours follow one per frame and would otherwise stutter
    /// and pop into view. Listens to <see cref="BoatshipsTravelController.ModeChanged"/>.</summary>
    public sealed class BoatshipsTransitionCurtain : MonoBehaviour
    {
        // Above the 3D view but below the voyage HUD (5), first-person HUD (8), world map (20) and menus (30):
        // it hides the world, never the interface.
        private const int SortingOrder = 4;
        // One slow frame (an island being built) must not swallow the fade in a single step.
        private const float LongestFadeStep = 1f / 30f;

        [SerializeField, Tooltip("Shortest time the view stays covered, so even a quick arrival reads as a clean cut.")]
        private float minimumCoverSeconds = 0.15f;
        [SerializeField, Tooltip("Longest the view stays covered while islands are still building, in case streaming stalls.")]
        private float maximumCoverSeconds = 2.5f;
        [SerializeField, Tooltip("How long the curtain takes to fade away once the islands are built.")]
        private float fadeSeconds = 0.35f;

        private BoatshipsTravelController travel;
        private ArchipelagoWorld world;
        private Canvas canvas;
        private Image cover;
        private float coveredAt;
        private float opacity;

        /// <summary>True while any part of the curtain is showing.</summary>
        public bool Covering => canvas != null && canvas.enabled;

        public void Configure(BoatshipsTravelController controller, ArchipelagoWorld map)
        {
            travel = controller; world = map;
            canvas = BoatshipsUI.CreateCanvas("Boatships Transition Curtain", SortingOrder, transform);
            canvas.GetComponent<GraphicRaycaster>().enabled = false;
            cover = BoatshipsUI.Image("Curtain", canvas.transform, BoatshipsUI.Background);
            BoatshipsUI.Stretch(cover.rectTransform);
            cover.raycastTarget = false;
            canvas.enabled = false;
            enabled = false;
            travel.ModeChanged += OnModeChanged;
        }

        private void OnDestroy() { if (travel != null) travel.ModeChanged -= OnModeChanged; }

        private void OnModeChanged(TravelMode previous, TravelMode next)
        {
            if (previous != TravelMode.Map || next == TravelMode.Map) return;
            coveredAt = Time.unscaledTime;
            SetOpacity(1f);
            canvas.enabled = true;
            enabled = true;
        }

        private void Update()
        {
            if (opacity >= 1f && !ReadyToLift()) return;
            SetOpacity(opacity - Mathf.Min(Time.unscaledDeltaTime, LongestFadeStep) / Mathf.Max(0.01f, fadeSeconds));
            if (opacity > 0f) return;
            canvas.enabled = false;
            enabled = false;
        }

        private bool ReadyToLift()
        {
            float covered = Time.unscaledTime - coveredAt;
            if (covered >= maximumCoverSeconds) return true;
            return covered >= minimumCoverSeconds && (world == null || world.StreamingSettled);
        }

        private void SetOpacity(float value)
        {
            opacity = Mathf.Clamp01(value);
            Color color = cover.color;
            color.a = opacity;
            cover.color = color;
        }
    }
}
