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
                webRequest.timeout = 300;      

                float startTime = Time.realtimeSinceStartup;
                var operation = webRequest.SendWebRequest();

                float lastProgress = 0f;
                int delayMs = 5;       

                while (!operation.isDone)
                {
                    float progress = webRequest.downloadProgress;
                    if (progressCallback != null && progress > lastProgress)
                    {
                        progressCallback(progress, 0f);
                        lastProgress = progress;
                    }
                    await Task.Delay(delayMs).ConfigureAwait(false);
                }

                float totalTime = Time.realtimeSinceStartup - startTime;

                if (webRequest.result != UnityWebRequest.Result.Success)
                {
                    progressCallback?.Invoke(webRequest.downloadProgress, totalTime);
                    return (null, totalTime);
                }

                var downloadHandler = webRequest.downloadHandler as DownloadHandlerAssetBundle;
                AssetBundle bundle = downloadHandler?.assetBundle;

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
