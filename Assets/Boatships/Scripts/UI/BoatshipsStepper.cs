using System;
using UnityEngine;
using UnityEngine.UI;

namespace Boatships
{
    /// <summary>The row of numbered steps across the top of a multi-step flow, as in Mount &amp; Blade's character
    /// creation. Finished steps are brass, the current one is sea-teal and gently pulses, steps already seen are wood
    /// and later ones stay dark. Any step already reached can be clicked to return to it.</summary>
    public sealed class BoatshipsStepper
    {
        private const float NodeSize = 58f;
        private const float PulseSpeed = 3.2f;
        private const float PulseAmount = 0.06f;
        private static readonly Color LinkDark = new Color(0f, 0f, 0f, 0.45f);
        private static readonly Color FutureFill = new Color(0.12f, 0.09f, 0.07f, 0.92f);

        private readonly Button[] nodes;
        private readonly Image[] gems;
        private readonly Text[] numbers;
        private readonly Text[] labels;
        private readonly Image[] links;
        private int current = -1;

        /// <summary>Builds the row across <paramref name="parent"/>; <paramref name="visit"/> receives a clicked step.</summary>
        public BoatshipsStepper(RectTransform parent, string[] stepNames, Action<int> visit)
        {
            int count = stepNames.Length;
            nodes = new Button[count]; gems = new Image[count]; numbers = new Text[count]; labels = new Text[count];
            links = new Image[Mathf.Max(0, count - 1)];
            for (int i = 0; i < links.Length; i++)
            {
                Image link = BoatshipsUI.Image("Link " + (i + 1), parent, LinkDark);
                link.raycastTarget = false;
                link.rectTransform.anchorMin = new Vector2(Position(i, count), 0.62f);
                link.rectTransform.anchorMax = new Vector2(Position(i + 1, count), 0.62f);
                link.rectTransform.offsetMin = new Vector2(NodeSize * 0.55f, -2f);
                link.rectTransform.offsetMax = new Vector2(-NodeSize * 0.55f, 2f);
                links[i] = link;
            }
            for (int i = 0; i < count; i++)
            {
                int step = i;
                RectTransform node = BoatshipsUI.Rect("Step " + (i + 1), parent, typeof(Image), typeof(Button));
                node.anchorMin = node.anchorMax = new Vector2(Position(i, count), 0.62f);
                node.sizeDelta = new Vector2(NodeSize, NodeSize);
                gems[i] = node.GetComponent<Image>();
                gems[i].sprite = BoatshipsUI.Diamond;
                nodes[i] = node.GetComponent<Button>();
                nodes[i].targetGraphic = gems[i];
                nodes[i].onClick.AddListener(() => { BoatshipsUI.ClickSound?.Invoke(); visit?.Invoke(step); });
                Navigation navigation = nodes[i].navigation;
                navigation.mode = Navigation.Mode.None;
                nodes[i].navigation = navigation;
                // Show() colours every state itself; the current step is not clickable but must not look greyed out.
                ColorBlock colors = nodes[i].colors;
                colors.normalColor = colors.selectedColor = colors.disabledColor = Color.white;
                colors.highlightedColor = new Color(1.2f, 1.15f, 1.05f, 1f);
                colors.pressedColor = new Color(0.82f, 0.8f, 0.78f, 1f);
                nodes[i].colors = colors;
                numbers[i] = BoatshipsUI.Label((i + 1).ToString(), node, 22, TextAnchor.MiddleCenter);
                numbers[i].font = BoatshipsUI.HeadingFont;
                BoatshipsUI.Stretch(numbers[i].rectTransform);
                labels[i] = BoatshipsUI.Heading(stepNames[i], parent, 20, TextAnchor.UpperCenter);
                labels[i].rectTransform.anchorMin = labels[i].rectTransform.anchorMax = new Vector2(Position(i, count), 0.62f);
                labels[i].rectTransform.pivot = new Vector2(0.5f, 1f);
                labels[i].rectTransform.sizeDelta = new Vector2(220f, 30f);
                labels[i].rectTransform.anchoredPosition = new Vector2(0f, -NodeSize * 0.5f - 6f);
            }
        }

        /// <summary>Colours each step for the current one and the furthest reached.</summary>
        public void Show(int currentStep, int furthestStep)
        {
            current = currentStep;
            for (int i = 0; i < nodes.Length; i++)
            {
                bool reachable = i <= furthestStep;
                Color fill = i == currentStep ? BoatshipsUI.Selected : i < currentStep ? BoatshipsUI.Accent :
                    reachable ? BoatshipsUI.ButtonColor : FutureFill;
                gems[i].color = fill;
                numbers[i].color = i < currentStep ? BoatshipsUI.Ink : reachable ? BoatshipsUI.TextColor : BoatshipsUI.Muted;
                // Colour and the pulse mark the current step; switching to bold would make the dynamic font
                // rebuild its atlas on every step change.
                labels[i].color = i == currentStep ? BoatshipsUI.Title : reachable ? BoatshipsUI.TextColor : BoatshipsUI.Muted;
                nodes[i].interactable = reachable && i != currentStep;
                if (i != currentStep) nodes[i].transform.localScale = Vector3.one;
            }
            for (int i = 0; i < links.Length; i++) links[i].color = i < currentStep ? BoatshipsUI.Border : LinkDark;
        }

        /// <summary>Pulses the current step. Call each frame while the flow is open, with unscaled time.</summary>
        public void Animate(float unscaledTime)
        {
            if (current < 0 || current >= nodes.Length) return;
            float scale = 1f + Mathf.Sin(unscaledTime * PulseSpeed) * PulseAmount;
            nodes[current].transform.localScale = new Vector3(scale, scale, 1f);
        }

        private static float Position(int index, int count) => (index + 0.5f) / count;
    }
}
