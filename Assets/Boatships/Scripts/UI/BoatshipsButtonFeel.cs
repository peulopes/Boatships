using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Boatships
{
    /// <summary>How a themed button answers the pointer: it lifts a little and its brass trim glows on hover, sinks
    /// when pressed, and its label fades when it cannot be used (so the disabled state is not shown by colour alone).
    /// Added to every button by <see cref="BoatshipsUI.StyleButton"/>.</summary>
    [DisallowMultipleComponent]
    public sealed class BoatshipsButtonFeel : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        private const float HoverScale = 1.035f;
        private const float PressScale = 0.965f;
        // Reaches the hover size in about 70 ms: quick enough to feel direct, slow enough to read as motion.
        private const float ScaleChangePerSecond = 0.5f;
        private const float DisabledLabelAlpha = 0.5f;
        private static readonly Color HoverTrim = new Color(1f, 0.88f, 0.56f, 1f);
        private static readonly Color DisabledTrim = new Color(0.5f, 0.4f, 0.24f, 1f);
        private static readonly List<Text> labelBuffer = new List<Text>();

        private Button button;
        private Image trim;
        private bool hovered;
        private bool pressed;
        private bool shownInteractable = true;
        private bool stateShown;
        private float scale = 1f;

        private void Awake()
        {
            button = GetComponent<Button>();
            trim = BoatshipsUI.TrimOf(this);
        }

        private void OnDisable()
        {
            hovered = pressed = false;
            scale = 1f;
            transform.localScale = Vector3.one;
        }

        public void OnPointerEnter(PointerEventData eventData) => hovered = true;
        public void OnPointerExit(PointerEventData eventData) { hovered = false; pressed = false; }
        public void OnPointerDown(PointerEventData eventData) { if (eventData.button == PointerEventData.InputButton.Left) pressed = true; }
        public void OnPointerUp(PointerEventData eventData) => pressed = false;

        private void Update()
        {
            // Code sets Button.interactable directly in many places and uGUI raises no event for it, so the one bool
            // is compared here; the label and trim are only touched when it actually changes.
            bool interactable = button != null && button.IsInteractable();
            if (interactable != shownInteractable || !stateShown) ShowInteractable(interactable);
            float target = !interactable ? 1f : pressed ? PressScale : hovered ? HoverScale : 1f;
            if (Mathf.Approximately(scale, target)) return;
            scale = Mathf.MoveTowards(scale, target, ScaleChangePerSecond * Time.unscaledDeltaTime);
            transform.localScale = new Vector3(scale, scale, 1f);
            if (trim != null && interactable) trim.color = hovered ? HoverTrim : BoatshipsUI.Border;
        }

        private void ShowInteractable(bool interactable)
        {
            shownInteractable = interactable;
            stateShown = true;
            if (trim != null) trim.color = interactable ? BoatshipsUI.Border : DisabledTrim;
            BoatshipsUI.CollectTexts(this, labelBuffer);
            foreach (Text label in labelBuffer)
            {
                Color color = label.color;
                color.a = interactable ? 1f : DisabledLabelAlpha;
                label.color = color;
            }
            labelBuffer.Clear();
        }
    }
}
