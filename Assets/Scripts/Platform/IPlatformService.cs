using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace Homm3.Platform
{
    public enum RuntimeBaseKind
    {
        PcDesktop,
        NativeMobileHarmony,
        WebGlMiniGame,
        ConsoleReserved
    }

    [Serializable]
    public struct PlatformAuthResult
    {
        public bool Ok;
        public string Channel;
        public string Platform;
        public string AuthCode;
        public string DisplayName;
    }

    /// <summary>
    /// Single decoupled platform contract across PC/Desktop, Native Mobile/HarmonyOS NEXT,
    /// WebGL/MiniGames (wx/tt/ks/qq/bili/alipay/Poki/Discord/YouTube/Telegram), and Console.
    /// Core gameplay & multiplayer sync MUST ONLY talk to this interface.
    /// </summary>
    public interface IPlatformService
    {
        RuntimeBaseKind RuntimeBase { get; }
        string PlatformId { get; }
        string ChannelId { get; }
        bool SupportsGamepadFocusNav { get; }
        bool HideRealMoneyIap { get; }
        bool RewardedAdDefaultAllowed { get; }

        void SignIn(Action<PlatformAuthResult> onComplete);
        void InviteFriendToRoom(string roomId, string shareCode);
        void RequestPurchase(string skuId, string orderId, long amountFen, Action<bool, string> onResult);
        void ShowVoluntaryRewardedAd(Action<bool> onResult);
        void SaveCloudSnapshot(string key, string jsonPayload);
        void ReportTelemetry(string eventName, string payloadJson);
    }

    public sealed class PcDesktopPlatformService : IPlatformService
    {
        public RuntimeBaseKind RuntimeBase => RuntimeBaseKind.PcDesktop;
        public string PlatformId => "pc";
        public string ChannelId => "steam";
        public bool SupportsGamepadFocusNav => true;
        public bool HideRealMoneyIap => false;
        public bool RewardedAdDefaultAllowed => false;

        public void SignIn(Action<PlatformAuthResult> onComplete)
        {
            // Sandbox / Steamworks session ticket handoff.
            var code = SystemInfo.deviceUniqueIdentifier;
            if (string.IsNullOrEmpty(code)) code = "pc_guest_001";
            onComplete?.Invoke(new PlatformAuthResult
            {
                Ok = true,
                Channel = ChannelId,
                Platform = PlatformId,
                AuthCode = code,
                DisplayName = "青云剑仙"
            });
        }

        public void InviteFriendToRoom(string roomId, string shareCode)
        {
            PlayerPrefs.SetString("last_invite_link", string.IsNullOrEmpty(shareCode) ? roomId : $"{roomId}#{shareCode}");
        }

        public void RequestPurchase(string skuId, string orderId, long amountFen, Action<bool, string> onResult)
        {
            onResult?.Invoke(true, "pc_sandbox_tx_" + orderId);
        }

        public void ShowVoluntaryRewardedAd(Action<bool> onResult) => onResult?.Invoke(false);
        public void SaveCloudSnapshot(string key, string jsonPayload) => PlayerPrefs.SetString("cloud_" + key, jsonPayload);
        public void ReportTelemetry(string eventName, string payloadJson) { }
    }

    public sealed class MobileHarmonyPlatformService : IPlatformService
    {
        public RuntimeBaseKind RuntimeBase => RuntimeBaseKind.NativeMobileHarmony;
        public string PlatformId => Application.platform == RuntimePlatform.IPhonePlayer ? "mobile" : "harmony";
        public string ChannelId => Application.platform == RuntimePlatform.IPhonePlayer ? "apple" : "taptap";
        public bool SupportsGamepadFocusNav => true;
        public bool HideRealMoneyIap => false;
        public bool RewardedAdDefaultAllowed => false;

        public void SignIn(Action<PlatformAuthResult> onComplete)
        {
            var code = SystemInfo.deviceUniqueIdentifier;
            if (string.IsNullOrEmpty(code)) code = "mob_guest_001";
            onComplete?.Invoke(new PlatformAuthResult
            {
                Ok = true,
                Channel = ChannelId,
                Platform = PlatformId,
                AuthCode = code,
                DisplayName = "蓬莱道友"
            });
        }

        public void InviteFriendToRoom(string roomId, string shareCode)
        {
            PlayerPrefs.SetString("last_invite_link", string.IsNullOrEmpty(shareCode) ? roomId : $"{roomId}#{shareCode}");
        }

        public void RequestPurchase(string skuId, string orderId, long amountFen, Action<bool, string> onResult)
        {
            onResult?.Invoke(true, "mobile_tx_" + orderId);
        }

        public void ShowVoluntaryRewardedAd(Action<bool> onResult) => onResult?.Invoke(true);
        public void SaveCloudSnapshot(string key, string jsonPayload) => PlayerPrefs.SetString("cloud_" + key, jsonPayload);
        public void ReportTelemetry(string eventName, string payloadJson) { }
    }

    public sealed class WebGlMiniGamePlatformService : IPlatformService
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")]
        private static extern string Homm3_DetectWebPlatform();
#endif
        private readonly string _detectedPlatform;

        public WebGlMiniGamePlatformService()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            _detectedPlatform = Homm3_DetectWebPlatform();
#else
            _detectedPlatform = "webgl";
#endif
            if (string.IsNullOrEmpty(_detectedPlatform)) _detectedPlatform = "webgl";
        }

        public RuntimeBaseKind RuntimeBase => RuntimeBaseKind.WebGlMiniGame;
        public string PlatformId => _detectedPlatform;
        public string ChannelId => _detectedPlatform == "minigame_cn_unlicensed" ? "wechat_minigame" : "webgl_guest";
        public bool SupportsGamepadFocusNav => true;
        public bool HideRealMoneyIap => _detectedPlatform == "minigame_cn_unlicensed";
        public bool RewardedAdDefaultAllowed => false;

        public void SignIn(Action<PlatformAuthResult> onComplete)
        {
            onComplete?.Invoke(new PlatformAuthResult
            {
                Ok = true,
                Channel = ChannelId,
                Platform = PlatformId,
                AuthCode = "web_" + UnityEngine.Random.Range(100000, 999999),
                DisplayName = "云游仙客"
            });
        }

        public void InviteFriendToRoom(string roomId, string shareCode) { }

        public void RequestPurchase(string skuId, string orderId, long amountFen, Action<bool, string> onResult)
        {
            if (HideRealMoneyIap)
            {
                onResult?.Invoke(false, "iap_hidden_on_unlicensed_minigame");
                return;
            }
            onResult?.Invoke(true, "web_tx_" + orderId);
        }

        public void ShowVoluntaryRewardedAd(Action<bool> onResult) => onResult?.Invoke(true);
        public void SaveCloudSnapshot(string key, string jsonPayload) => PlayerPrefs.SetString("cloud_" + key, jsonPayload);
        public void ReportTelemetry(string eventName, string payloadJson) { }
    }

    public static class PlatformServiceFactory
    {
        public static IPlatformService Create()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            return new WebGlMiniGamePlatformService();
#elif UNITY_ANDROID || UNITY_IOS
            return new MobileHarmonyPlatformService();
#else
            return new PcDesktopPlatformService();
#endif
        }
    }
}
