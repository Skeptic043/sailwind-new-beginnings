using System.Collections;
using UnityEngine;

namespace NewBeginnings
{
    // Local-position slide-in transitions modeled on Sailwind's StartMenu
    // (FadeStartMenu vertical, FadeSlotsMenu horizontal, FadeIslandMenu depth).
    // Slide-in only so closing and state changes remain synchronous.
    internal sealed class MenuSlide : MonoBehaviour
    {
        internal enum Ease
        {
            ExponentialIn,
            ExponentialOut,
            ExponentialInOut
        }

        internal const float VerticalDistance = -0.8f;
        internal const float VerticalDuration = 0.30f;
        internal const float HorizontalDistance = 1.2f;
        internal const float HorizontalDuration = 0.30f;
        internal const float DepthDistance = 0.55f;
        internal const float DepthDuration = 0.20f;
        internal const float TabDistance = 0.45f;
        internal const float TabDuration = 0.20f;
        internal const float ReturnDistance = -0.35f;
        internal const float ReturnDuration = 0.25f;

        private bool restCaptured;
        private Vector3 restPosition;
        private bool autoPlayOnEnable;
        private Vector3 enableOffset;
        private float enableDuration;
        private Ease enableEase;
        private Coroutine running;
        private bool isAnimating;

        internal static void AttachVertical(GameObject target, float distance = VerticalDistance,
            float duration = VerticalDuration) =>
            Attach(target, new Vector3(0f, distance, 0f), duration, Ease.ExponentialInOut);

        internal static void AttachHorizontal(GameObject target, float distance = HorizontalDistance,
            float duration = HorizontalDuration) =>
            Attach(target, new Vector3(distance, 0f, 0f), duration, Ease.ExponentialInOut);

        internal static void AttachDepth(GameObject target, float frontSign, float distance = DepthDistance,
            float duration = DepthDuration) =>
            Attach(target, new Vector3(0f, 0f, frontSign * distance), duration, Ease.ExponentialIn);

        internal static void PlayVertical(GameObject target, float distance = ReturnDistance,
            float duration = ReturnDuration) =>
            Play(target, new Vector3(0f, distance, 0f), duration, Ease.ExponentialInOut);

        internal static void PlayHorizontal(GameObject target, float distance = HorizontalDistance,
            float duration = HorizontalDuration) =>
            Play(target, new Vector3(distance, 0f, 0f), duration, Ease.ExponentialInOut);

        internal static void PlayTab(GameObject target, int direction) =>
            Play(target, new Vector3(direction >= 0 ? TabDistance : -TabDistance, 0f, 0f),
                TabDuration, Ease.ExponentialOut);

        internal static void PlayTo(GameObject target, Vector3 targetRest, Vector3 offset,
            float duration, Ease ease)
        {
            if (target == null) return;
            var slide = GetOrAdd(target);
            slide.restPosition = targetRest;
            slide.restCaptured = true;
            if (!slide.isActiveAndEnabled || slide.HasActiveAncestorSlide())
            {
                slide.ResetToRest();
                return;
            }
            slide.Begin(offset, duration, ease);
        }

        internal static void StopAndSnap(GameObject target)
        {
            if (target == null) return;
            var slide = target.GetComponent<MenuSlide>();
            if (slide != null) slide.ResetToRest();
        }

        internal static bool IsAnimating(GameObject target)
        {
            if (target == null) return false;
            var slide = target.GetComponent<MenuSlide>();
            return slide != null && slide.isAnimating;
        }

        private static MenuSlide GetOrAdd(GameObject target)
        {
            var slide = target.GetComponent<MenuSlide>();
            if (slide == null) slide = target.AddComponent<MenuSlide>();
            slide.CaptureRest();
            return slide;
        }

        private static void Attach(GameObject target, Vector3 offset, float duration, Ease ease)
        {
            if (target == null) return;
            var slide = GetOrAdd(target);
            slide.autoPlayOnEnable = true;
            slide.enableOffset = offset;
            slide.enableDuration = duration;
            slide.enableEase = ease;
        }

        private static void Play(GameObject target, Vector3 offset, float duration, Ease ease)
        {
            if (target == null) return;
            var slide = GetOrAdd(target);
            if (!slide.isActiveAndEnabled || slide.HasActiveAncestorSlide())
            {
                slide.ResetToRest();
                return;
            }
            slide.Begin(offset, duration, ease);
        }

        private void CaptureRest()
        {
            if (restCaptured) return;
            restPosition = transform.localPosition;
            restCaptured = true;
        }

        private void OnEnable()
        {
            CaptureRest();
            if (!autoPlayOnEnable || HasActiveAncestorSlide()) return;
            Begin(enableOffset, enableDuration, enableEase);
        }

        private void OnDisable()
        {
            ResetToRest();
        }

        private bool HasActiveAncestorSlide()
        {
            for (var current = transform.parent; current != null; current = current.parent)
            {
                var slide = current.GetComponent<MenuSlide>();
                if (slide != null && slide.isAnimating) return true;
            }
            return false;
        }

        private void Begin(Vector3 offset, float duration, Ease ease)
        {
            if (running != null) StopCoroutine(running);
            isAnimating = true;
            transform.localPosition = restPosition + offset;
            running = StartCoroutine(Run(offset, duration, ease));
        }

        private void ResetToRest()
        {
            if (running != null)
            {
                StopCoroutine(running);
                running = null;
            }
            isAnimating = false;
            if (restCaptured) transform.localPosition = restPosition;
        }

        private IEnumerator Run(Vector3 offset, float duration, Ease ease)
        {
            var elapsed = 0f;
            while (duration > 0f && elapsed < duration)
            {
                yield return null;
                // Cap single-frame delta so a synchronous catalog load on open
                // does not consume the whole slide in its first frame.
                elapsed += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                transform.localPosition = SamplePosition(restPosition, offset, elapsed, duration, ease);
            }
            transform.localPosition = restPosition;
            isAnimating = false;
            running = null;
        }

        internal static Vector3 SamplePosition(Vector3 rest, Vector3 offset,
            float elapsed, float duration, Ease ease)
        {
            if (duration <= 0f || elapsed >= duration) return rest;
            var t = elapsed <= 0f ? 0f : elapsed / duration;
            return Vector3.LerpUnclamped(rest + offset, rest, EvaluateEase(ease, t));
        }

        internal static float EvaluateEase(Ease ease, float t)
        {
            if (t <= 0f) return 0f;
            if (t >= 1f) return 1f;
            switch (ease)
            {
                case Ease.ExponentialIn:
                    return Mathf.Pow(2f, 10f * (t - 1f));
                case Ease.ExponentialOut:
                    return 1f - Mathf.Pow(2f, -10f * t);
                case Ease.ExponentialInOut:
                    return t < 0.5f
                        ? 0.5f * Mathf.Pow(2f, 20f * t - 10f)
                        : 1f - 0.5f * Mathf.Pow(2f, -20f * t + 10f);
                default:
                    return t;
            }
        }
    }
}
