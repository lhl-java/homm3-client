using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace Homm3.UI
{
    /// <summary>
    /// Event-driven HUD bus so UI reacts only when state actually changes (zero per-frame polling).
    /// </summary>
#if UNITY_7000_0_OR_NEWER
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
#endif
    public static partial class HudEventBus
    {
        public static event Action<string> OnStatusChanged;
        public static event Action<int, int, int> OnBattleHudChanged; // round, matchGold, feverStreak
        public static event Action<string> OnBossBarkChanged;

        public static void EmitStatus(string text) => OnStatusChanged?.Invoke(text);
        public static void EmitBattleHud(int round, int gold, int fever) => OnBattleHudChanged?.Invoke(round, gold, fever);
        public static void EmitBossBark(string bark) => OnBossBarkChanged?.Invoke(bark);
    }

    /// <summary>
    /// Insets critical HUD to Screen.safeArea (mobile notches, foldables, MiniGame capsules).
    /// Recomputes only when screen rect changes.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class SafeAreaFitter : MonoBehaviour
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")]
        private static extern float Homm3_GetCapsuleRightMarginRatio();
#endif
        private RectTransform _rt;
        private Rect _lastSafe;
        private Vector2Int _lastScreen;
        private float _lastCapsuleRatio = -1f;

        public static float CapsuleRightMarginRatio
        {
            get
            {
#if UNITY_WEBGL && !UNITY_EDITOR
                try { return Mathf.Clamp(Homm3_GetCapsuleRightMarginRatio(), 0f, 0.32f); }
                catch { return 0f; }
#else
                return 0f;
#endif
            }
        }

        private void Awake()
        {
            _rt = GetComponent<RectTransform>();
            ApplyIfChanged();
        }

        private void Update() => ApplyIfChanged();

        private void ApplyIfChanged()
        {
            var safe = Screen.safeArea;
            var screen = new Vector2Int(Screen.width, Screen.height);
            float cap = CapsuleRightMarginRatio;
            if (safe == _lastSafe && screen == _lastScreen && Mathf.Abs(cap - _lastCapsuleRatio) < 0.001f) return;
            if (screen.x <= 0 || screen.y <= 0) return;
            _lastSafe = safe;
            _lastScreen = screen;
            _lastCapsuleRatio = cap;

            Vector2 min = safe.position;
            Vector2 max = safe.position + safe.size;
            min.x /= screen.x;
            min.y /= screen.y;
            max.x = Mathf.Min(max.x / screen.x, 1f - cap);
            max.y /= screen.y;
            _rt.anchorMin = min;
            _rt.anchorMax = max;
        }
    }
}
