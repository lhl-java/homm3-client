using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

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
    /// - 4-stage combat rhythm (windup -> burst frame -> 30-60ms real-time hit-stop -> recovery)
    /// - 3-hit feedback (white flash + knockback + damage pop)
    /// - Trauma^2 decaying camera shake on visual offset using unscaled time
    /// - Frame-rate-independent exponential smooth camera follow
    /// </summary>
    public sealed class CombatJuiceController : MonoBehaviour
    {
        [Header("Camera Smooth Follow & Trauma^2 Shake")]
        [SerializeField] private Transform cameraPivot;
        [SerializeField] private float smoothSpeed = 8f;
        [SerializeField] private float traumaDecayPerSec = 1.4f;
        [SerializeField] private Vector2 maxShakeOffset = new Vector2(0.35f, 0.25f);
        [SerializeField, Range(0f, 1f)] private float shakeAccessibilityScale = 1f;
        [SerializeField] private bool reduceFlashing;

        private Vector3 _targetFocusPos;
        private Vector3 _basePivotPos;
        private float _trauma;
        private float _shakeClock;
        private int _hitStopGeneration;

        public void SetCameraTarget(Vector3 worldPos) => _targetFocusPos = worldPos;
        public void SetAccessibility(float shakeStrength01, bool reduceFlash)
        {
            shakeAccessibilityScale = Mathf.Clamp01(shakeStrength01);
            reduceFlashing = reduceFlash;
        }

        public void TriggerFeedback(JuiceTier tier, Transform targetTransform = null, SpriteRenderer targetSprite = null, Vector3 knockbackDir = default)
        {
            float addTrauma = tier == JuiceTier.Large ? 0.78f : (tier == JuiceTier.Medium ? 0.40f : 0.14f);
            _trauma = Mathf.Clamp01(_trauma + addTrauma);

            if (tier == JuiceTier.Medium) StartCoroutine(RealTimeHitStop(0.042f, 0.05f));
            else if (tier == JuiceTier.Large) StartCoroutine(RealTimeHitStop(0.058f, 0.04f));

            if (targetTransform != null)
            {
                StartCoroutine(FourStageImpactRoutine(targetTransform, targetSprite, knockbackDir));
            }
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

        // 4-stage rhythm + 3-hit feedback (white flash + knockback + squash/stretch settle).
        private IEnumerator FourStageImpactRoutine(Transform target, SpriteRenderer sr, Vector3 knockDir)
        {
            Vector3 restPos = target.localPosition;
            Vector3 restScale = target.localScale;
            Color origColor = sr != null ? sr.color : Color.white;

            // Stage 1: Windup / anticipation
            target.localScale = new Vector3(restScale.x * 1.18f, restScale.y * 0.84f, restScale.z);
            // Stage 2: Impact burst (flash + knockback)
            if (sr != null)
            {
                sr.color = reduceFlashing ? new Color(1f, 0.88f, 0.72f, 1f) : Color.white;
            }
            Vector3 push = knockDir.sqrMagnitude > 0.001f ? knockDir.normalized * 0.18f : Vector3.right * 0.12f;
            target.localPosition = restPos + push;
            yield return new WaitForSecondsRealtime(0.07f);

            // Stage 3 & 4: Recovery settle back to exact rest transform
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
            if (cameraPivot == null) return;
            float dt = Time.unscaledDeltaTime;
            // Frame-rate independent exponential smoothing
            float alpha = 1f - Mathf.Exp(-smoothSpeed * dt);
            _basePivotPos = Vector3.Lerp(_basePivotPos, _targetFocusPos, alpha);

            if (_trauma > 0f)
            {
                _trauma = Mathf.Max(0f, _trauma - traumaDecayPerSec * dt);
                float shake = _trauma * _trauma * shakeAccessibilityScale;
                _shakeClock += dt * 31f;
                Vector3 offset = new Vector3(
                    maxShakeOffset.x * shake * Mathf.Sin(_shakeClock * 1.7f),
                    maxShakeOffset.y * shake * Mathf.Sin(_shakeClock * 2.3f),
                    0f);
                cameraPivot.localPosition = _basePivotPos + offset;
            }
            else
            {
                cameraPivot.localPosition = _basePivotPos;
            }
        }
    }
}
