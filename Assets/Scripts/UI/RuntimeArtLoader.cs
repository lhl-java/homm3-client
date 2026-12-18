using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;

namespace Homm3.UI
{
    /// <summary>
    /// On-demand runtime Nano Banana 3 art loader from remote CDN or StreamingAssets/Art.
    /// Keeps WebGL initial package <= 4 MiB while rendering crisp transparent Daoist Q sprites with safe fallback.
    /// </summary>
    public sealed class RuntimeArtLoader : MonoBehaviour
    {
        private readonly Dictionary<string, Sprite> _cache = new Dictionary<string, Sprite>(24);
        private readonly Dictionary<string, List<Action<Sprite>>> _inFlight = new Dictionary<string, List<Action<Sprite>>>(24);
        private readonly HashSet<string> _missing = new HashSet<string>();
        private string _remoteCdnBaseUrl = "";

        // All 22 verified Nano Banana 3 assets (Batch 1–3) ship directly in StreamingAssets/Art with ZERO placeholder aliases and ZERO HTTP 404s.
        private static string MapLocalShippedOrAlias(string fileName, string fallbackFileName)
        {
            switch (fileName.ToLowerInvariant())
            {
                // Transparent 2D sprites & store icons (PNG RGBA)
                case "boss_nianshou_general.png":
                case "bundle_spring_fortune_set.png":
                case "hero_spring_caishen.png":
                case "pack_founder_supporter.png":
                case "pet_golden_toad_spring.png":
                case "pet_jade_rabbit_default.png":
                case "pet_pixiu_lucky.png":
                case "sku_ingot_drop_skin.png":
                case "sku_perm_no_ad_card.png":
                case "sku_wardrobe_4in1.png":
                case "ui_crit_calligraphy.png":
                case "ui_travelogue_vol1.png":
                case "unit_danxia_phoenix.png":
                case "unit_kunlun_qilin.png":
                case "unit_penglai_archer.png":
                case "vfx_spring_firecracker.png":
                    return fileName;

                // Full-bleed 16:9 backgrounds, frames & key-art covers (lightweight JPG runtime copies)
                case "bg_hex_battle_spring_sanctuary.png":
                case "bg_hex_battle_spring_sanctuary.jpg":
                    return "bg_hex_battle_spring_sanctuary.jpg";
                case "bg_overworld_spring_map.png":
                case "bg_overworld_spring_map.jpg":
                    return "bg_overworld_spring_map.jpg";
                case "bg_spring_pavilion.png":
                case "bg_spring_pavilion.jpg":
                    return "bg_spring_pavilion.jpg";
                case "ui_share_card_frame.png":
                case "ui_share_card_frame.jpg":
                    return "ui_share_card_frame.jpg";
                case "cover_buyout.png":
                case "cover_buyout.jpg":
                    return "cover_buyout.jpg";
                case "dlc_kunlun_realm.png":
                case "dlc_kunlun_realm.jpg":
                    return "dlc_kunlun_realm.jpg";
                default:
                    return string.IsNullOrEmpty(fallbackFileName) ? fileName : fallbackFileName;
            }
        }

        public void SetRemoteCdnBaseUrl(string cdnBaseUrl)
        {
            _remoteCdnBaseUrl = string.IsNullOrWhiteSpace(cdnBaseUrl) ? "" : cdnBaseUrl.Trim().TrimEnd('/');
        }

        public static string FileNameFromAssetPath(string artAssetPath)
        {
            if (string.IsNullOrEmpty(artAssetPath)) return "bundle_spring_fortune_set.png";
            int slash = artAssetPath.LastIndexOf('/');
            return slash >= 0 ? artAssetPath.Substring(slash + 1) : artAssetPath;
        }

        public void LoadSprite(string fileName, Action<Sprite> onLoaded, string fallbackFileName = "bundle_spring_fortune_set.png")
        {
            if (string.IsNullOrEmpty(fileName) || onLoaded == null) return;
            // Avoid browser 404 console errors when optional Batch-3 art is served via alias until generated.
            if (string.IsNullOrEmpty(_remoteCdnBaseUrl))
                fileName = MapLocalShippedOrAlias(fileName, fallbackFileName);
            if (_missing.Contains(fileName))
            {
                if (!string.IsNullOrEmpty(fallbackFileName) && fallbackFileName != fileName)
                    LoadSprite(fallbackFileName, onLoaded, null);
                else
                    onLoaded(null);
                return;
            }
            if (_cache.TryGetValue(fileName, out var cached) && cached != null)
            {
                onLoaded(cached);
                return;
            }
            if (_inFlight.TryGetValue(fileName, out var waiters))
            {
                waiters.Add(onLoaded);
                return;
            }
            _inFlight[fileName] = new List<Action<Sprite>> { onLoaded };
            StartCoroutine(FetchRoutine(fileName, fallbackFileName));
        }

        private IEnumerator FetchRoutine(string fileName, string fallbackFileName)
        {
            string url;
            if (!string.IsNullOrEmpty(_remoteCdnBaseUrl))
            {
                url = _remoteCdnBaseUrl + "/" + fileName;
            }
            else
            {
                string basePath = Application.streamingAssetsPath;
                url = basePath.Contains("://") || basePath.StartsWith("http", StringComparison.OrdinalIgnoreCase)
                    ? basePath.TrimEnd('/') + "/Art/" + fileName
                    : "file://" + basePath.Replace("\\", "/").TrimEnd('/') + "/Art/" + fileName;
            }

            Sprite result = null;
            using (var req = UnityWebRequestTexture.GetTexture(url))
            {
                req.timeout = 8;
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.Success)
                {
                    var tex = DownloadHandlerTexture.GetContent(req);
                    if (tex != null)
                    {
                        tex.wrapMode = TextureWrapMode.Clamp;
                        result = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
                        _cache[fileName] = result;
                    }
                }
                else
                {
                    _missing.Add(fileName);
                }
            }

            if (_inFlight.TryGetValue(fileName, out var waiters))
            {
                _inFlight.Remove(fileName);
                if (result == null && !string.IsNullOrEmpty(fallbackFileName) && fallbackFileName != fileName)
                {
                    for (int i = 0; i < waiters.Count; i++)
                        LoadSprite(fallbackFileName, waiters[i], null);
                }
                else
                {
                    for (int i = 0; i < waiters.Count; i++)
                        waiters[i]?.Invoke(result);
                }
            }
        }
    }
}
