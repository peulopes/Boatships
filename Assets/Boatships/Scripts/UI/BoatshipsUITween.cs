using UnityEngine;

namespace Boatships
{
    /// <summary>Short UI transitions (fade, slide, pop) played on unscaled time, because menus pause the game. Each
    /// plays once and then switches itself off, so a settled screen costs nothing per frame. A screen hidden mid-way
    /// snaps to its resting state.</summary>
    [DisallowMultipleComponent]
    public sealed class BoatshipsUITween : MonoBehaviour
    {
        /// <summary>Cards and small changes.</summary>
        public const float Quick = 0.18f;
        /// <summary>Whole pages and screens.</summary>
        public const float Standard = 0.3f;

        private CanvasGroup group;
        private RectTransform rect;
        private Vector2 restPosition;
        private Vector2 offsetFrom;
        private float alphaFrom = 1f;
        private float scaleFrom = 1f;
        private float duration = Quick;
        private float elapsed;
        private bool playing;

        /// <summary>Fades a card in while it grows from slightly smaller, as a menu opening.</summary>
        public static void Pop(Component target, float seconds = Quick) => For(target).Play(Vector2.zero, 0f, 0.94f, seconds);

        /// <summary>Fades content in while it slides from an offset (a page arriving from the side).</summary>
        public static void Slide(Component target, Vector2 from, float seconds = Standard) => For(target).Play(from, 0f, 1f, seconds);

        public static void FadeIn(Component target, float seconds = Standard) => For(target).Play(Vector2.zero, 0f, 1f, seconds);

        /// <summary>Scales up from smaller without fading (a choice being picked).</summary>
        public static void Bump(Component target, float seconds = Quick) => For(target).Play(Vector2.zero, 1f, 0.92f, seconds);

        private static BoatshipsUITween For(Component target)
        {
            BoatshipsUITween tween = target.GetComponent<BoatshipsUITween>();
            return tween != null ? tween : target.gameObject.AddComponent<BoatshipsUITween>();
        }

        private void Play(Vector2 from, float alpha, float scale, float seconds)
        {
            if (rect == null) rect = (RectTransform)transform;
            if (group == null && alpha < 1f)
            {
                group = GetComponent<CanvasGroup>();
                if (group == null) group = gameObject.AddComponent<CanvasGroup>();
            }
            // Mid-tween the rect is still offset: keep the resting place found when this tween began.
            if (!playing) restPosition = rect.anchoredPosition;
            offsetFrom = from; alphaFrom = alpha; scaleFrom = scale;
            duration = Mathf.Max(0.01f, seconds);
            elapsed = 0f;
            playing = true;
            enabled = true;
            Apply(0f);
        }

        private void Update()
        {
            if (!playing) { enabled = false; return; }
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float eased = 1f - (1f - t) * (1f - t) * (1f - t); // ease out: fast start, gentle landing
            Apply(eased);
            if (t < 1f) return;
            playing = false;
            enabled = false;
        }

        private void OnDisable()
        {
            if (!playing) return;
            playing = false;
            Apply(1f);
        }

        private void Apply(float progress)
        {
            if (group != null) group.alpha = Mathf.LerpUnclamped(alphaFrom, 1f, progress);
            float scale = Mathf.LerpUnclamped(scaleFrom, 1f, progress);
            rect.localScale = new Vector3(scale, scale, 1f);
            // Only slides move the rect, so pops and fades are safe on children of layout groups.
            if (offsetFrom != Vector2.zero) rect.anchoredPosition = restPosition + offsetFrom * (1f - progress);
        }
    }
}
