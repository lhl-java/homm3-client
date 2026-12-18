using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace Homm3.Network
{
    /// <summary>
    /// HTTPS/CORS REST client for server-platform/game-ext and battle REST helpers (WebGL/Mobile/PC compatible).
    /// </summary>
    public sealed class PlatformHttpClient : MonoBehaviour
    {
        [SerializeField] private string baseUrl = "http://127.0.0.1:8080";
        [SerializeField] private string battleHttpBaseUrl = "http://127.0.0.1:8090";

        public string BaseUrl => baseUrl;
        public string SessionToken { get; private set; }
        public string PlayerId { get; private set; }

        public void SetBaseUrls(string platformUrl, string battleHttpUrl = null)
        {
            if (!string.IsNullOrEmpty(platformUrl)) baseUrl = platformUrl.TrimEnd('/');
            if (!string.IsNullOrEmpty(battleHttpUrl)) battleHttpBaseUrl = battleHttpUrl.TrimEnd('/');
        }

        public void Login(LoginRequestDto req, Action<LoginResponseDto, string> onDone)
        {
            StartCoroutine(PostJson(baseUrl + "/api/v1/auth/login", JsonUtility.ToJson(req), false, (json, err) =>
            {
                if (err != null) { onDone?.Invoke(null, err); return; }
                var parsed = JsonUtility.FromJson<LoginResponseDto>(json);
                if (parsed != null && parsed.ok)
                {
                    SessionToken = parsed.session_token;
                    PlayerId = parsed.player_id;
                }
                onDone?.Invoke(parsed, null);
            }));
        }

        public void FetchCatalog(string platform, Action<CatalogResponseDto, string> onDone)
        {
            StartCoroutine(GetJson(baseUrl + "/api/v1/store/catalog?platform=" + UnityWebRequest.EscapeURL(platform), false, (json, err) =>
            {
                if (err != null) { onDone?.Invoke(null, err); return; }
                onDone?.Invoke(JsonUtility.FromJson<CatalogResponseDto>(json), null);
            }));
        }

        public void FetchTravelogue(Action<TravelogueStateResponseDto, string> onDone)
        {
            StartCoroutine(GetJson(baseUrl + "/api/v1/travelogue/state", true, (json, err) =>
            {
                if (err != null) { onDone?.Invoke(null, err); return; }
                onDone?.Invoke(JsonUtility.FromJson<TravelogueStateResponseDto>(json), null);
            }));
        }

        public void ClaimTravelogue(string volumeId, int level, Action<bool, string> onDone)
        {
            string body = "{\"volume_id\":\"" + volumeId + "\",\"level\":" + level + "}";
            StartCoroutine(PostJson(baseUrl + "/api/v1/travelogue/claim", body, true, (json, err) => onDone?.Invoke(err == null, err ?? json)));
        }

        public void StartFreeTrial(string skuId, Action<bool, string> onDone)
        {
            string body = "{\"sku_id\":\"" + skuId + "\"}";
            StartCoroutine(PostJson(baseUrl + "/api/v1/store/trial/start", body, true, (json, err) => onDone?.Invoke(err == null, err ?? json)));
        }

        public void QuoteGapBundle(string bundleId, Action<BundleQuoteResponseDto, string> onDone)
        {
            string body = "{\"bundle_id\":\"" + bundleId + "\"}";
            StartCoroutine(PostJson(baseUrl + "/api/v1/store/bundles/quote", body, true, (json, err) =>
            {
                if (err != null) { onDone?.Invoke(null, err); return; }
                onDone?.Invoke(JsonUtility.FromJson<BundleQuoteResponseDto>(json), null);
            }));
        }

        public void CreatePveTemplate(PveTemplateCreateDto req, Action<PveTemplateResponseDto, string> onDone)
        {
            StartCoroutine(PostJson(baseUrl + "/api/v1/pve/templates", JsonUtility.ToJson(req), true, (json, err) =>
            {
                if (err != null) { onDone?.Invoke(null, err); return; }
                onDone?.Invoke(JsonUtility.FromJson<PveTemplateResponseDto>(json), null);
            }));
        }

        public void CreateRoom(string mode, string templateCode, Action<CreateRoomResponseDto, string> onDone)
        {
            string body = "{\"mode\":\"" + mode + "\",\"template_code\":\"" + (templateCode ?? "") + "\"}";
            StartCoroutine(PostJson(baseUrl + "/api/v1/rooms/create", body, true, (json, err) =>
            {
                if (err != null) { onDone?.Invoke(null, err); return; }
                onDone?.Invoke(JsonUtility.FromJson<CreateRoomResponseDto>(json), null);
            }));
        }

        public void JoinRoom(string roomId, Action<CreateRoomResponseDto, string> onDone)
        {
            string body = "{\"room_id\":\"" + roomId + "\"}";
            StartCoroutine(PostJson(baseUrl + "/api/v1/rooms/join", body, true, (json, err) =>
            {
                if (err != null) { onDone?.Invoke(null, err); return; }
                onDone?.Invoke(JsonUtility.FromJson<CreateRoomResponseDto>(json), null);
            }));
        }

        public void ListActiveBattleRooms(Action<BattleRoomListResponseDto, string> onDone)
        {
            StartCoroutine(GetJson(battleHttpBaseUrl + "/api/v1/battle/rooms", false, (json, err) =>
            {
                if (err != null) { onDone?.Invoke(null, err); return; }
                onDone?.Invoke(JsonUtility.FromJson<BattleRoomListResponseDto>(json), null);
            }));
        }

        public void QuickSaveRoom(string roomId, Action<bool, string> onDone)
        {
            StartCoroutine(PostJson(battleHttpBaseUrl + "/api/v1/battle/rooms/" + roomId + "/quicksave", "{}", false, (json, err) => onDone?.Invoke(err == null, err ?? json)));
        }

        public void ResumeRoom(string roomId, Action<bool, string> onDone)
        {
            StartCoroutine(PostJson(battleHttpBaseUrl + "/api/v1/battle/rooms/" + roomId + "/resume", "{}", false, (json, err) => onDone?.Invoke(err == null, err ?? json)));
        }

        private IEnumerator GetJson(string fullUrl, bool withAuth, Action<string, string> onDone)
        {
            using var req = UnityWebRequest.Get(fullUrl);
            req.timeout = 8;
            if (withAuth && !string.IsNullOrEmpty(SessionToken))
                req.SetRequestHeader("Authorization", "Bearer " + SessionToken);
            yield return req.SendWebRequest();
            if (req.result != UnityWebRequest.Result.Success)
                onDone?.Invoke(null, req.error + " " + req.downloadHandler.text);
            else
                onDone?.Invoke(req.downloadHandler.text, null);
        }

        private IEnumerator PostJson(string fullUrl, string jsonBody, bool withAuth, Action<string, string> onDone)
        {
            using var req = new UnityWebRequest(fullUrl, "POST");
            byte[] raw = Encoding.UTF8.GetBytes(jsonBody);
            req.uploadHandler = new UploadHandlerRaw(raw);
            req.downloadHandler = new DownloadHandlerBuffer();
            req.timeout = 8;
            req.SetRequestHeader("Content-Type", "application/json");
            if (withAuth && !string.IsNullOrEmpty(SessionToken))
                req.SetRequestHeader("Authorization", "Bearer " + SessionToken);
            yield return req.SendWebRequest();
            if (req.result != UnityWebRequest.Result.Success)
                onDone?.Invoke(null, req.error + " " + req.downloadHandler.text);
            else
                onDone?.Invoke(req.downloadHandler.text, null);
        }
    }
}
