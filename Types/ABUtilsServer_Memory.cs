using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;

namespace GPhys.Types
{
    public static class ABUtilsServer_Memory
    {
        public delegate void ProgressCallback(float progress, float estimatedSeconds);

        private const int ChunkSize = 4 * 1024 * 1024;      
        private const int MaxParallelDownloads = 4;       

        public static async Task<(AssetBundle bundle, float estimatedSeconds)> LoadAssetBundleFromServerAsync(
            string url, ProgressCallback progressCallback = null)
        {
            if (string.IsNullOrEmpty(url))
            {
                progressCallback?.Invoke(0f, 0f);
                return (null, 0f);
            }

            float startTime = Time.realtimeSinceStartup;

            long fileSize = await GetFileSizeAsync(url);
            if (fileSize <= 0)
                throw new Exception("Could not determine file size for parallel download.");

            int totalChunks = Mathf.CeilToInt(fileSize / (float)ChunkSize);
            byte[] finalData = new byte[fileSize];
            long downloadedBytes = 0;

            for (int i = 0; i < totalChunks; i += MaxParallelDownloads)
            {
                var tasks = new List<Task>();

                for (int j = 0; j < MaxParallelDownloads && (i + j) < totalChunks; j++)
                {
                    int chunkIndex = i + j;
                    long start = chunkIndex * ChunkSize;
                    long end = Mathf.Min((int)fileSize - 1, (int)(start + ChunkSize - 1));

                    tasks.Add(Task.Run(async () =>
                    {
                        using (UnityWebRequest request = UnityWebRequest.Get(url))
                        {
                            request.SetRequestHeader("Range", $"bytes={start}-{end}");
                            request.downloadHandler = new DownloadHandlerBuffer();
                            await request.SendWebRequest();

                            if (request.result != UnityWebRequest.Result.Success)
                                throw new Exception($"Chunk {chunkIndex} failed: {request.error}");

                            byte[] data = request.downloadHandler.data;
                            Buffer.BlockCopy(data, 0, finalData, (int)start, data.Length);

                            lock (finalData)
                            {
                                downloadedBytes += data.Length;
                                progressCallback?.Invoke((float)downloadedBytes / fileSize,
                                    Time.realtimeSinceStartup - startTime);
                            }
                        }
                    }));
                }

                await Task.WhenAll(tasks);
            }

            float totalTime = Time.realtimeSinceStartup - startTime;

            AssetBundle bundle = AssetBundle.LoadFromMemory(finalData);

            if (bundle == null)
            {
                progressCallback?.Invoke(1f, totalTime);
                return (null, totalTime);
            }

            progressCallback?.Invoke(1f, totalTime);
            return (bundle, totalTime);
        }

        private static async Task<long> GetFileSizeAsync(string url)
        {
            using (UnityWebRequest headRequest = UnityWebRequest.Head(url))
            {
                await headRequest.SendWebRequest();
                if (headRequest.result != UnityWebRequest.Result.Success)
                    return -1;

                string lengthHeader = headRequest.GetResponseHeader("Content-Length");
                return long.TryParse(lengthHeader, out long size) ? size : -1;
            }
        }
    }
}
