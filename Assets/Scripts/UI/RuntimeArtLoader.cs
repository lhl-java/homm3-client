using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;

namespace Homm3.UI
{
    /// <summary>
    /// On-demand runtime Nano Banana 3 art loader from StreamingAssets/Art (or remote CDN).
    /// Keeps WebGL.data.br tiny (<= 1.37 MiB) while rendering crisp transparent Daoist Q sprites live.
    /// </summary>
    public sealed class RuntimeArtLoader : MonoBehaviour
    {
        private readonly Dictionary<string, Sprite> _cache = new Dictionary<string, Sprite>(16);
        private readonly Dictionary<string, List<Action<Sprite>>> _inFlight = new Dictionary<string, List<Action<Sprite>>>(16);

        public void LoadSprite(string fileName, Action<Sprite> onLoaded)
        {
            if (string.IsNullOrEmpty(fileName) || onLoaded == null) return;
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
            StartCoroutine(FetchRoutine(fileName));
        }

        private IEnumerator FetchRoutine(string fileName)
        {
            string basePath = Application.streamingAssetsPath;
            string url = basePath.Contains("://") || basePath.StartsWith("http", StringComparison.OrdinalIgnoreCase)
                ? basePath.TrimEnd('/') + "/Art/" + fileName
                : "file://" + basePath.Replace("\\", "/").TrimEnd('/') + "/Art/" + fileName;

            Sprite result = null;
            using (var req = UnityWebRequestTexture.GetTexture(url))
            {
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
            }

            if (_inFlight.TryGetValue(fileName, out var waiters))
            {
                _inFlight.Remove(fileName);
                for (int i = 0; i < waiters.Count; i++)
                {
                    waiters[i]?.Invoke(result);
                }
            }
        }
    }
}
