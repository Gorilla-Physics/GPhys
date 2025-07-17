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
                progressCallback?.Invoke(0f, 0f);
                return (null, 0f);
            }

            using (UnityWebRequest webRequest = UnityWebRequestAssetBundle.GetAssetBundle(url))
            {
                webRequest.timeout = 60;
                var operation = webRequest.SendWebRequest();

                float startTime = Time.realtimeSinceStartup;

                while (!operation.isDone)
                {
                    float progress = webRequest.downloadProgress;
                    float elapsed = Time.realtimeSinceStartup - startTime;

                    progressCallback?.Invoke(progress, 0f);

                    await Task.Delay(50);
                }

                float totalTime = Time.realtimeSinceStartup - startTime;

                if (webRequest.result != UnityWebRequest.Result.Success)
                {
                    progressCallback?.Invoke(webRequest.downloadProgress, totalTime);
                    return (null, totalTime);
                }

                var downloadHandler = (DownloadHandlerAssetBundle)webRequest.downloadHandler;
                AssetBundle bundle = downloadHandler.assetBundle;

                if (bundle == null)
                {
                    progressCallback?.Invoke(webRequest.downloadProgress, totalTime);
                    return (null, totalTime);
                }

                progressCallback?.Invoke(1f, 0f);
                return (bundle, totalTime);
            }
        }
    }
}
