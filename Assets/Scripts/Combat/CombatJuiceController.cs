using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Homm3.Combat
{
    public enum JuiceTier { Small, Medium, Large }

    /// <summary>
    /// Generic zero-GC object pool for floating damage numbers, hex highlights, and hit VFX.
    /// </summary>
    public sealed class ObjectPool<T> where T : Component
    {
        private readonly Func<T> _factory;
        private readonly Stack<T> _idle = new Stack<T>(32);

        public ObjectPool(Func<T> factory, int prewarm = 8)
        {
            _factory = factory;
            for (int i = 0; i < prewarm; i++)
            {
                var inst = _factory();
                inst.gameObject.SetActive(false);
                _idle.Push(inst);
            }
        }

        public T Rent()
        {
            var inst = _idle.Count > 0 ? _idle.Pop() : _factory();
            inst.gameObject.SetActive(true);
            return inst;
        }

        public void Return(T inst)
        {
            if (inst == null) return;
            inst.gameObject.SetActive(false);
            _idle.Push(inst);
        }
    }

    /// <summary>
    /// Implements GameDev Skills Dim 4 & 5:
    /// - 4-stage combat rhythm (windup -> burst frame -> 42-58ms real-time hit-stop -> eased recovery)
    /// - 3-hit feedback (white flash w/ WCAG reduce-flash toggle + directional knockback + squash/stretch)
    /// - Trauma^2 decaying battlefield shake on UGUI RectTransform or Camera pivot using unscaled time
    /// - Frame-rate-independent exponential smooth camera follow
    /// </summary>
    public sealed class CombatJuiceController : MonoBehaviour
    {
        [Header("Camera / UI Smooth Follow & Trauma^2 Shake")]
        [SerializeField] private Transform cameraPivot;
        [SerializeField] private RectTransform uiShakePivot;
        [SerializeField] private float smoothSpeed = 8f;
        [SerializeField] private float traumaDecayPerSec = 1.6f;
        [SerializeField] private Vector2 maxShakeOffset = new Vector2(0.35f, 0.25f);
        [SerializeField] private Vector2 maxUiShakePixels = new Vector2(18f, 12f);
        [SerializeField, Range(0f, 1f)] private float shakeAccessibilityScale = 1f;
        [SerializeField] private bool reduceFlashing;

        private Vector3 _targetFocusPos;
        private Vector3 _basePivotPos;
        private Vector2 _baseUiAnchorPos;
        private float _trauma;
        private float _shakeClock;
        private int _hitStopGeneration;
        private readonly Dictionary<RectTransform, Coroutine> _activeImpactRoutines = new Dictionary<RectTransform, Coroutine>(8);

        public float ShakeStrength => shakeAccessibilityScale;
        public bool ReduceFlashing => reduceFlashing;

        public void SetCameraTarget(Vector3 worldPos) => _targetFocusPos = worldPos;

        public void SetUiShakePivot(RectTransform pivot)
        {
            uiShakePivot = pivot;
            if (uiShakePivot != null) _baseUiAnchorPos = uiShakePivot.anchoredPosition;
        }

        public void SetAccessibility(float shakeStrength01, bool reduceFlash)
        {
            shakeAccessibilityScale = Mathf.Clamp01(shakeStrength01);
            reduceFlashing = reduceFlash;
        }

        public void TriggerFeedback(JuiceTier tier, Transform targetTransform = null, SpriteRenderer targetSprite = null, Vector3 knockbackDir = default)
        {
            ApplyTraumaAndHitStop(tier);
            if (targetTransform != null)
            {
                StartCoroutine(FourStageImpactRoutine(targetTransform, targetSprite, knockbackDir));
            }
        }

        /// <summary>
        /// UGUI-native 4-stage combat impact feedback: windup squash -> white/warm flash + knockback + hit-stop -> ease-out rest snap.
        /// </summary>
        public void TriggerUiImpact(JuiceTier tier, RectTransform targetRt = null, Graphic targetGraphic = null, Vector2 knockbackPx = default)
        {
            ApplyTraumaAndHitStop(tier);
            if (targetRt == null) return;
            if (_activeImpactRoutines.TryGetValue(targetRt, out var existing) && existing != null)
            {
                StopCoroutine(existing);
                targetRt.anchoredPosition = Vector2.zero;
                targetRt.localScale = Vector3.one;
                if (targetGraphic != null) targetGraphic.color = Color.white;
            }
            _activeImpactRoutines[targetRt] = StartCoroutine(FourStageUiImpactRoutine(targetRt, targetGraphic, knockbackPx, tier == JuiceTier.Large));
        }

        private void ApplyTraumaAndHitStop(JuiceTier tier)
        {
            float addTrauma = tier == JuiceTier.Large ? 0.78f : (tier == JuiceTier.Medium ? 0.42f : 0.16f);
            _trauma = Mathf.Clamp01(_trauma + addTrauma);

            if (tier == JuiceTier.Medium) StartCoroutine(RealTimeHitStop(0.042f, 0.08f));
            else if (tier == JuiceTier.Large) StartCoroutine(RealTimeHitStop(0.058f, 0.05f));
        }

        // Overlapping-safe hit-stop using WaitForSecondsRealtime so Time.timeScale always restores to 1.0.
        private IEnumerator RealTimeHitStop(float durationSec, float slowScale)
        {
            int myGen = ++_hitStopGeneration;
            Time.timeScale = slowScale;
            yield return new WaitForSecondsRealtime(durationSec);
            if (myGen == _hitStopGeneration)
            {
                Time.timeScale = 1f;
            }
        }

        private IEnumerator FourStageUiImpactRoutine(RectTransform rt, Graphic graphic, Vector2 knockPx, bool isCrit)
        {
            Vector2 restPos = Vector2.zero;
            Vector3 restScale = Vector3.one;
            Color origColor = graphic != null ? graphic.color : Color.white;
            Vector2 push = knockPx.sqrMagnitude > 1f ? knockPx : new Vector2(isCrit ? 18f : 11f, isCrit ? 6f : 3f);

            // Stage 1: Windup squash
            rt.localScale = new Vector3(1.22f, 0.80f, 1f);
            yield return new WaitForSecondsRealtime(0.025f);

            // Stage 2: Impact burst (WCAG-safe flash/tint + knockback stretch)
            if (rt != null)
            {
                rt.localScale = isCrit ? new Vector3(0.84f, 1.24f, 1f) : new Vector3(0.90f, 1.15f, 1f);
                rt.anchoredPosition = restPos + push;
            }
            if (graphic != null)
            {
                graphic.color = reduceFlashing
                    ? new Color(1f, 0.86f, 0.68f, 1f)
                    : (isCrit ? new Color(1f, 0.96f, 0.62f, 1f) : new Color(1f, 0.82f, 0.82f, 1f));
            }
            yield return new WaitForSecondsRealtime(isCrit ? 0.085f : 0.06f);

            // Stage 3 & 4: Ease-out recovery back to exact rest transform
            if (graphic != null) graphic.color = origColor;
            Vector3 burstScale = rt != null ? rt.localScale : restScale;
            float t = 0f;
            const float recoverSec = 0.16f;
            while (t < recoverSec && rt != null)
            {
                t += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(t / recoverSec);
                float easeOut = 1f - (1f - u) * (1f - u);
                rt.anchoredPosition = Vector2.Lerp(restPos + push, restPos, easeOut);
                rt.localScale = Vector3.Lerp(burstScale, restScale, easeOut);
                yield return null;
            }
            if (rt != null)
            {
                rt.anchoredPosition = restPos;
                rt.localScale = restScale;
                _activeImpactRoutines.Remove(rt);
            }
        }

        // World-space 4-stage rhythm + 3-hit feedback (white flash + knockback + squash/stretch settle).
        private IEnumerator FourStageImpactRoutine(Transform target, SpriteRenderer sr, Vector3 knockDir)
        {
            Vector3 restPos = target.localPosition;
            Vector3 restScale = target.localScale;
            Color origColor = sr != null ? sr.color : Color.white;

            target.localScale = new Vector3(restScale.x * 1.18f, restScale.y * 0.84f, restScale.z);
            if (sr != null)
            {
                sr.color = reduceFlashing ? new Color(1f, 0.88f, 0.72f, 1f) : Color.white;
            }
            Vector3 push = knockDir.sqrMagnitude > 0.001f ? knockDir.normalized * 0.18f : Vector3.right * 0.12f;
            target.localPosition = restPos + push;
            yield return new WaitForSecondsRealtime(0.07f);

            if (sr != null) sr.color = origColor;
            float t = 0f;
            const float recoverSec = 0.14f;
            while (t < recoverSec)
            {
                t += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(t / recoverSec);
                float easeOut = 1f - (1f - u) * (1f - u);
                if (target != null)
                {
                    target.localPosition = Vector3.Lerp(restPos + push, restPos, easeOut);
                    target.localScale = Vector3.Lerp(new Vector3(restScale.x * 1.18f, restScale.y * 0.84f, restScale.z), restScale, easeOut);
                }
                yield return null;
            }
            if (target != null)
            {
                target.localPosition = restPos;
                target.localScale = restScale;
            }
        }

        private void LateUpdate()
        {
            float dt = Time.unscaledDeltaTime;
            float shake = 0f;
            if (_trauma > 0f)
            {
                _trauma = Mathf.Max(0f, _trauma - traumaDecayPerSec * dt);
                shake = _trauma * _trauma * shakeAccessibilityScale;
                _shakeClock += dt * 31f;
            }

            if (uiShakePivot != null)
            {
                if (shake > 0.0001f)
                {
                    uiShakePivot.anchoredPosition = _baseUiAnchorPos + new Vector2(
                        maxUiShakePixels.x * shake * Mathf.Sin(_shakeClock * 1.7f),
                        maxUiShakePixels.y * shake * Mathf.Sin(_shakeClock * 2.3f));
                }
                else
                {
                    uiShakePivot.anchoredPosition = _baseUiAnchorPos;
                }
            }

            if (cameraPivot != null)
            {
                float alpha = 1f - Mathf.Exp(-smoothSpeed * dt);
                _basePivotPos = Vector3.Lerp(_basePivotPos, _targetFocusPos, alpha);
                if (shake > 0.0001f)
                {
                    cameraPivot.localPosition = _basePivotPos + new Vector3(
                        maxShakeOffset.x * shake * Mathf.Sin(_shakeClock * 1.7f),
                        maxShakeOffset.y * shake * Mathf.Sin(_shakeClock * 2.3f),
                        0f);
                }
                else
                {
                    cameraPivot.localPosition = _basePivotPos;
                }
            }
        }
    }
}
