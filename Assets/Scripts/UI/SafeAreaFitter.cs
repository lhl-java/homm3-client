using System;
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
        private RectTransform _rt;
        private Rect _lastSafe;
        private Vector2Int _lastScreen;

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
            if (safe == _lastSafe && screen == _lastScreen) return;
            if (screen.x <= 0 || screen.y <= 0) return;
            _lastSafe = safe;
            _lastScreen = screen;

            Vector2 min = safe.position;
            Vector2 max = safe.position + safe.size;
            min.x /= screen.x;
            min.y /= screen.y;
            max.x /= screen.x;
            max.y /= screen.y;
            _rt.anchorMin = min;
            _rt.anchorMax = max;
        }
    }
}
