using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace Homm3.Network
{
    /// <summary>
    /// HTTPS/CORS REST client for server-platform/game-ext using UnityWebRequest (WebGL/Mobile/PC compatible).
    /// </summary>
    public sealed class PlatformHttpClient : MonoBehaviour
    {
        [SerializeField] private string baseUrl = "http://127.0.0.1:8080";
        public string SessionToken { get; private set; }
        public string PlayerId { get; private set; }

        public void SetBaseUrl(string url)
        {
            if (!string.IsNullOrEmpty(url)) baseUrl = url.TrimEnd('/');
        }

        public void Login(LoginRequestDto req, Action<LoginResponseDto, string> onDone)
        {
            StartCoroutine(PostJson("/api/v1/auth/login", JsonUtility.ToJson(req), false, (json, err) =>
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
            StartCoroutine(GetJson("/api/v1/store/catalog?platform=" + UnityWebRequest.EscapeURL(platform), false, (json, err) =>
            {
                if (err != null) { onDone?.Invoke(null, err); return; }
                onDone?.Invoke(JsonUtility.FromJson<CatalogResponseDto>(json), null);
            }));
        }

        public void StartFreeTrial(string skuId, Action<bool, string> onDone)
        {
            string body = "{\"sku_id\":\"" + skuId + "\"}";
            StartCoroutine(PostJson("/api/v1/store/trial/start", body, true, (json, err) => onDone?.Invoke(err == null, err ?? json)));
        }

        public void QuoteGapBundle(string bundleId, Action<BundleQuoteResponseDto, string> onDone)
        {
            string body = "{\"bundle_id\":\"" + bundleId + "\"}";
            StartCoroutine(PostJson("/api/v1/store/bundles/quote", body, true, (json, err) =>
            {
                if (err != null) { onDone?.Invoke(null, err); return; }
                onDone?.Invoke(JsonUtility.FromJson<BundleQuoteResponseDto>(json), null);
            }));
        }

        public void CreatePveTemplate(PveTemplateCreateDto req, Action<PveTemplateResponseDto, string> onDone)
        {
            StartCoroutine(PostJson("/api/v1/pve/templates", JsonUtility.ToJson(req), true, (json, err) =>
            {
                if (err != null) { onDone?.Invoke(null, err); return; }
                onDone?.Invoke(JsonUtility.FromJson<PveTemplateResponseDto>(json), null);
            }));
        }

        public void CreateRoom(string mode, string templateCode, Action<CreateRoomResponseDto, string> onDone)
        {
            string body = "{\"mode\":\"" + mode + "\",\"template_code\":\"" + (templateCode ?? "") + "\"}";
            StartCoroutine(PostJson("/api/v1/rooms/create", body, true, (json, err) =>
            {
                if (err != null) { onDone?.Invoke(null, err); return; }
                onDone?.Invoke(JsonUtility.FromJson<CreateRoomResponseDto>(json), null);
            }));
        }

        private IEnumerator GetJson(string path, bool withAuth, Action<string, string> onDone)
        {
            using var req = UnityWebRequest.Get(baseUrl + path);
            req.timeout = 8;
            if (withAuth && !string.IsNullOrEmpty(SessionToken))
                req.SetRequestHeader("Authorization", "Bearer " + SessionToken);
            yield return req.SendWebRequest();
            if (req.result != UnityWebRequest.Result.Success)
                onDone?.Invoke(null, req.error + " " + req.downloadHandler.text);
            else
                onDone?.Invoke(req.downloadHandler.text, null);
        }

        private IEnumerator PostJson(string path, string jsonBody, bool withAuth, Action<string, string> onDone)
        {
            using var req = new UnityWebRequest(baseUrl + path, "POST");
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
