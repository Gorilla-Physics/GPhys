// GPhys - Gorilla Physics
// The experience Gorilla Tag was meant to be
//
// Copyright (C) 2024-2026  Rhosyn Celyn
// Lambda Reclamation / GPhys Team
// https://github.com/Gorilla-Physics
//
// This file is part of GPhys and is licensed under the GPhys License.
//
// You must provide full credit to "Rhosyn Celyn" and the "Lambda Reclamation / GPhys Team"
// wherever this code or assets are used, distributed, or modified.
//
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND.
// See the GPhys License for details.

using BepInEx;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace GPhys.Types
{
    public static class ABUtilsServer_Memory
    {
        public delegate void ProgressCallback(float progress, float estimatedSeconds);

        private const int ChunkSize = 4 * 1024 * 1024;
        private const int MaxParallelDownloads = 12; // may cause stress on some systems, but those "some systems" probably cant run gphys anyway so who cares?

        public static async Task<(AssetBundle bundle, float estimatedSeconds)> LoadAssetBundleFromServerAsync(
            string url, ProgressCallback progressCallback = null, bool isMainBundle = false)
        {
            string configBundlePath = Path.Combine(Paths.ConfigPath, "gphysbundle.dat");
            string versionUrl = Plugin.Instance.buildType.bundleURL + "gphysversion.json";

            if (isMainBundle)
            {
                // I was desperate, ok?
                if (File.Exists($"C:\\Users\\{Environment.UserName}\\GTAG mod URP\\Assets\\StreamingAssets\\gphys"))
                {
                    AssetBundle localBundle = AssetBundle.LoadFromFile($"C:\\Users\\{Environment.UserName}\\GTAG mod URP\\Assets\\StreamingAssets\\gphys");
                    progressCallback?.Invoke(1f, 0f);
                    Debug.Log("Loaded local gphys bundle from StreamingAssets.");
                    return (localBundle, 0f);
                }

                // request to quantumleapstudios.org/gt_bundles/gphysversion.json
                // if the version is equal to the current version, then dont redownload

                // check if the bepinex/config/gphysversion.json file exists
                if (File.Exists(Path.Combine(Paths.ConfigPath, "gphysversion.json")))
                {
                    Plugin.currentBundleInfo = JsonConvert.DeserializeObject<AssetBundleInfo>(
                        File.ReadAllText(Path.Combine(Paths.ConfigPath, "gphysversion.json")));
                    using (UnityWebRequest versionRequest = UnityWebRequest.Get(versionUrl))
                    {
                        await versionRequest.SendWebRequest();
                        if (versionRequest.result == UnityWebRequest.Result.Success)
                        {
                            string jsonResponse = versionRequest.downloadHandler.text;
                            AssetBundleInfo info = JsonConvert.DeserializeObject<AssetBundleInfo>(jsonResponse);
                            if (info != null && info.Version == Plugin.currentBundleInfo.Version
                                && File.Exists(configBundlePath))
                            {
                                // Load bundle from disk
                                float startTime = Time.realtimeSinceStartup;
                                byte[] diskData = File.ReadAllBytes(configBundlePath);
                                AssetBundle bundle2 = AssetBundle.LoadFromMemory(diskData);
                                float totalTime2 = Time.realtimeSinceStartup - startTime;
                                progressCallback?.Invoke(1f, totalTime2);
                                return (bundle2, totalTime2);
                            }
                        }
                    }
                }
                else
                {
                    Debug.LogWarning("gphysversion.json not found in config path.");
                    // proceed to download the bundle
                }
            }
            else if (url == Plugin.Instance.buildType.bundleURL + "camp_scenes")
            {
                if (File.Exists($"C:\\Users\\{Environment.UserName}\\GTAG mod URP\\Assets\\StreamingAssets\\camp_scenes"))
                {
                    AssetBundle localBundle = AssetBundle.LoadFromFile($"C:\\Users\\{Environment.UserName}\\GTAG mod URP\\Assets\\StreamingAssets\\camp_scenes");
                    progressCallback?.Invoke(1f, 0f);
                    Debug.Log("Loaded local gphys bundle from StreamingAssets.");
                    return (localBundle, 0f);
                }
            }
            // this file is from a unity build, so it should always exist and be the latest version

            if (string.IsNullOrEmpty(url))
            {
                progressCallback?.Invoke(0f, 0f);
                return (null, 0f);
            }

            float startTimeDownload = Time.realtimeSinceStartup;
            float lastProgress = 0f;
            float lastUpdateTime = startTimeDownload;
            float estimatedSeconds = 0f;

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
                                float progress = (float)downloadedBytes / fileSize;
                                float elapsed = Time.realtimeSinceStartup - startTimeDownload;
                                // Estimate total time based on current speed
                                if (progress > 0.01f && elapsed > 0.5f)
                                {
                                    estimatedSeconds = (elapsed / progress) - elapsed;
                                }
                                else
                                {
                                    estimatedSeconds = 0f;
                                }
                                // Only update if progress changed or every 0.2s
                                if (progress != lastProgress || Time.realtimeSinceStartup - lastUpdateTime > 0.2f)
                                {
                                    progressCallback?.Invoke(progress, estimatedSeconds);
                                    lastProgress = progress;
                                    lastUpdateTime = Time.realtimeSinceStartup;
                                }
                            }
                        }
                    }));
                }

                await Task.WhenAll(tasks);
            }

            float totalTime = Time.realtimeSinceStartup - startTimeDownload;

            // Save bundle to disk
            if (isMainBundle)
            {
                try
                {
                    File.WriteAllBytes(configBundlePath, finalData);
                }
                catch (Exception ex)
                {
                    Debug.LogError($"Failed to write gphysbundle.dat: {ex.Message}");
                }
            }

            AssetBundle bundle = AssetBundle.LoadFromMemory(finalData);

            if (bundle == null)
            {
                progressCallback?.Invoke(1f, totalTime);
                return (null, totalTime);
            }

            if (isMainBundle)
            {
                // save the version file to bepinex/config/gphysversion.json
                try
                {
                    // send a request to quantumleapstudios.org/gt_bundles/gphysversion.json again to get the latest version
                    try
                    {
                        using (UnityWebRequest versionRequest = UnityWebRequest.Get(versionUrl))
                        {
                            var operation = versionRequest.SendWebRequest();
                            var tcs = new TaskCompletionSource<string>();

                            operation.completed += _ =>
                            {
                                if (versionRequest.result == UnityWebRequest.Result.Success)
                                {
                                    tcs.SetResult(versionRequest.downloadHandler.text);
                                }
                                else
                                {
                                    tcs.SetException(new Exception($"Failed to fetch version info: {versionRequest.error}"));
                                }
                            };

                            Plugin.currentBundleInfo = JsonConvert.DeserializeObject<AssetBundleInfo>(await tcs.Task);
                        }
                    }
                    catch (Exception ex)
                    {
                        Debug.LogError($"Failed to write gphysversion.json: {ex.Message}");
                    }
                    string versionFilePath = Path.Combine(Paths.ConfigPath, "gphysversion.json");
                    string json = JsonConvert.SerializeObject(Plugin.currentBundleInfo, Formatting.Indented);
                    File.WriteAllText(versionFilePath, json);
                }
                catch (Exception ex)
                {
                    Debug.LogError($"Failed to write gphysversion.json: {ex.Message}");
                }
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

        [JsonObject]
        public class AssetBundleInfo
        {
            [JsonProperty("version")]
            public int Version { get; set; }
        }

        // json example:
        /*
        {
            "version": 1
        }
        */
    }
}
