using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace GPhys.Types
{
    public static class ABUtilsServer_Memory
    {
        public delegate void ProgressCallback(float progress, float estimatedSeconds);

        public static async Task<(AssetBundle bundle, float estimatedSeconds)> LoadAssetBundleFromServerAsync(string url, ProgressCallback progressCallback = null)
        {
            if (string.IsNullOrEmpty(url))
            {
                Debug.LogError("[ABUtils] URL is null or empty.");
                progressCallback?.Invoke(0f, 0f);
                return (null, 0f);
            }

            Debug.Log($"[ABUtils] Downloading AssetBundle from: {url}");

            using (UnityWebRequest webRequest = UnityWebRequestAssetBundle.GetAssetBundle(url))
            {
                webRequest.timeout = 60;
                var operation = webRequest.SendWebRequest();

                float startTime = Time.realtimeSinceStartup;
                float estimatedTotalTime = 0f;

                while (!operation.isDone)
                {
                    float progress = webRequest.downloadProgress;
                    float elapsed = Time.realtimeSinceStartup - startTime;

                    if (progress > 0.01f)
                    {
                        estimatedTotalTime = elapsed / progress;
                        float remaining = Mathf.Max(estimatedTotalTime - elapsed, 0f);
                        Debug.Log($"[ABUtils] Download progress: {progress:P0} | Est. time left: {remaining:F1}s");
                        progressCallback?.Invoke(progress, remaining);
                    }
                    else
                    {
                        Debug.Log($"[ABUtils] Download progress: {progress:P0} | Estimating...");
                        progressCallback?.Invoke(progress, 0f);
                    }

                    await Task.Delay(50);
                }

                float totalTime = Time.realtimeSinceStartup - startTime;

                if (webRequest.result != UnityWebRequest.Result.Success)
                {
                    Debug.LogError($"[ABUtils] Web request error: {webRequest.error}");
                    Debug.LogError($"[ABUtils] Response code: {webRequest.responseCode}");
                    progressCallback?.Invoke(webRequest.downloadProgress, totalTime);
                    return (null, totalTime);
                }

                var downloadHandler = (DownloadHandlerAssetBundle)webRequest.downloadHandler;
                AssetBundle bundle = downloadHandler.assetBundle;

                if (bundle == null)
                {
                    Debug.LogError("[ABUtils] Loaded AssetBundle is null. File may be corrupted or invalid.");
                    progressCallback?.Invoke(webRequest.downloadProgress, totalTime);
                    return (null, totalTime);
                }

                Debug.Log($"[ABUtils] AssetBundle loaded successfully in {totalTime:F2}s.");
                progressCallback?.Invoke(1f, 0f);
                return (bundle, totalTime);
            }
        }
    }
}
