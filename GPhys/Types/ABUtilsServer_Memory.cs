// GPhys - Gorilla Physics
// Basically Garry's Mod in Gorilla Tag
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
        private static readonly string[] LocalDevelopmentBundles = { "camp_scenes", "bethemonster", "bethemonsterscenes" };

        public static async Task<(AssetBundle bundle, float estimatedSeconds)> LoadAssetBundleFromServerAsync(
            string url, ProgressCallback progressCallback = null, bool isMainBundle = false)
        {
            DeleteStaleDownloads();
            string configBundlePath = Path.Combine(Paths.ConfigPath, "gphysbundle.dat");
            string versionUrl = Plugin.Instance.buildType.bundleURL + "gphysversion.json";

            if (isMainBundle)
            {
                if (!Plugin.IsRunningProton())
                {
                    // I was desperate, ok?
                    if (File.Exists($"C:\\Users\\{Environment.UserName}\\GPhysUnity\\Assets\\StreamingAssets\\gphys"))
                    {
                        string mainPath = $"C:\\Users\\{Environment.UserName}\\GPhysUnity\\Assets\\StreamingAssets\\gphys";
                        AssetBundle localBundle = AssetBundle.LoadFromFile(mainPath);
                        progressCallback?.Invoke(1f, 0f);
                        Log.Info($"Loaded local gphys bundle from StreamingAssets, built " +
                            $"{File.GetLastWriteTime(mainPath):yyyy-MM-dd HH:mm}. Delete it to use the server bundle.");
                        return (localBundle, 0f);
                    }
                }

                // request to quantumleapstudios.org/gt_bundles/gphysversion.json
                // same version as ours? then there is nothing to download, lovely

                // maybe we already have it
                if (File.Exists(Path.Combine(Paths.ConfigPath, "gphysversion.json")) && File.Exists(configBundlePath))
                {
                    try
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
                                if (info != null && info.Version == Plugin.currentBundleInfo.Version)
                                {
                                    float startTime = Time.realtimeSinceStartup;
                                    AssetBundle bundle2 = AssetBundle.LoadFromFile(configBundlePath);
                                    float totalTime2 = Time.realtimeSinceStartup - startTime;
                                    progressCallback?.Invoke(1f, totalTime2);

                                    if (bundle2 != null)
                                    {
                                        Log.Info($"Loaded cached bundle from disk. Size: {new FileInfo(configBundlePath).Length} bytes");
                                        return (bundle2, totalTime2);
                                    }
                                    else
                                    {
                                        Log.Warn("Failed to load cached bundle, proceeding with download.");
                                    }
                                }
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        Log.Error($"Failed to load cached bundle: {ex.Message}. Proceeding with download.");
                    }
                }
            }
            else if (Array.Exists(LocalDevelopmentBundles, name => url == Plugin.Instance.buildType.bundleURL + name))
            {
                string name = url.Substring(Plugin.Instance.buildType.bundleURL.Length);
                if (!Plugin.IsRunningProton())
                {
                    string localPath = $"C:\\Users\\{Environment.UserName}\\GPhysUnity\\Assets\\StreamingAssets\\{name}";
                    if (File.Exists(localPath))
                    {
                        AssetBundle localBundle = AssetBundle.LoadFromFile(localPath);
                        progressCallback?.Invoke(1f, 0f);
                        Log.Info($"Loaded local {name} bundle from StreamingAssets, built " +
                            $"{File.GetLastWriteTime(localPath):yyyy-MM-dd HH:mm}. Delete it to use the server bundle.");
                        return (localBundle, 0f);
                    }
                }
            }
            if (isMainBundle)
                PlayerPrefs.SetInt("GPhys_FirstImpression_Entered", 0);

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

            // over a gig? fewer downloads at once or somebody's pc starts crying
            int adjustedMaxParallel = fileSize > 1_073_741_824 ? 6 : MaxParallelDownloads;

            Log.Info($"Starting download of {fileSize / (1024 * 1024)}MB bundle with {adjustedMaxParallel} parallel connections.");

            int totalChunks = (int)((fileSize + ChunkSize - 1) / ChunkSize);

            string tempFilePath = Path.Combine(Paths.ConfigPath, $"gphys-{Guid.NewGuid():N}.bundle.tmp");
            bool keepDownloadFile = false;
            long downloadedBytes = 0;
            object progressLock = new object();

            try
            {
                using (FileStream fileStream = new FileStream(tempFilePath, FileMode.CreateNew, FileAccess.Write, FileShare.ReadWrite))
                {
                    fileStream.SetLength(fileSize);

                    for (int i = 0; i < totalChunks; i += adjustedMaxParallel)
                    {
                        var tasks = new List<Task>();

                        for (int j = 0; j < adjustedMaxParallel && (i + j) < totalChunks; j++)
                        {
                            int chunkIndex = i + j;
                            long start = (long)chunkIndex * ChunkSize;
                            long end = Math.Min(fileSize - 1, start + ChunkSize - 1);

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
                                    if (data.Length != (end - start + 1))
                                        throw new Exception($"Chunk {chunkIndex} size mismatch: expected {end - start + 1}, got {data.Length}");

                                    using (FileStream threadFileStream = new FileStream(tempFilePath, FileMode.Open, FileAccess.Write, FileShare.ReadWrite))
                                    {
                                        threadFileStream.Seek(start, SeekOrigin.Begin);
                                        threadFileStream.Write(data, 0, data.Length);
                                        threadFileStream.Flush();
                                    }

                                    lock (progressLock)
                                    {
                                        downloadedBytes += data.Length;

                                        float progress = (float)downloadedBytes / fileSize;
                                        float elapsed = Time.realtimeSinceStartup - startTimeDownload;
                                        if (progress > 0.01f && elapsed > 0.5f)
                                            estimatedSeconds = (elapsed / progress) - elapsed;
                                        else
                                            estimatedSeconds = 0f;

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

                        if (fileSize > 1_073_741_824)
                        {
                            GC.Collect();
                            GC.WaitForPendingFinalizers();
                        }
                    }
                    // did we actually get all of it
                    if (downloadedBytes != fileSize)
                    {
                        Log.Error($"Downloaded bytes ({downloadedBytes}) do not match file size ({fileSize})");
                        progressCallback?.Invoke(1f, Time.realtimeSinceStartup - startTimeDownload);
                        return (null, Time.realtimeSinceStartup - startTimeDownload);
                    }
                }

                float totalTime = Time.realtimeSinceStartup - startTimeDownload;
                Log.Info($"Download complete. Size: {fileSize} bytes. Time: {totalTime} seconds.");

                if (isMainBundle)
                {
                    if (File.Exists(configBundlePath))
                        File.Delete(configBundlePath);
                    File.Move(tempFilePath, configBundlePath);
                }

                AssetBundle bundle = null;
                try
                {
                    string bundlePath = isMainBundle ? configBundlePath : tempFilePath;
                    bundle = AssetBundle.LoadFromFile(bundlePath);
                    Log.Info($"Trying to load AssetBundle from: {bundlePath}");
                    Log.Info($"File exists: {File.Exists(bundlePath)}");
                    if (File.Exists(bundlePath))
                        Log.Info($"File size: {new FileInfo(bundlePath).Length} bytes");
                }
                catch (Exception ex)
                {
                    Log.Error($"AssetBundle.LoadFromFile failed: {ex.Message}");
                }

                if (bundle == null)
                {
                    Log.Error("AssetBundle.LoadFromFile returned null.");
                    progressCallback?.Invoke(1f, totalTime);
                    return (null, totalTime);
                }

                if (!isMainBundle)
                {
                    keepDownloadFile = true;
                    var loaded = bundle;
                    Application.quitting += () =>
                    {
                        if (loaded) loaded.Unload(true);
                        DeleteDownloadFile(tempFilePath);
                    };
                }

                if (isMainBundle)
                {
                    // remember which version this was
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
                            string versionFilePath = Path.Combine(Paths.ConfigPath, "gphysversion.json");
                            string json = JsonConvert.SerializeObject(Plugin.currentBundleInfo, Formatting.Indented);
                            File.WriteAllText(versionFilePath, json);
                        }
                    }
                    catch (Exception ex)
                    {
                        Log.Error($"Failed to save version info: {ex.Message}");
                    }
                }

                progressCallback?.Invoke(1f, totalTime);
                return (bundle, totalTime);
            }
            catch (Exception ex)
            {
                Log.Error($"Bundle download failed: {ex.Message}");
                return (null, Time.realtimeSinceStartup - startTimeDownload);
            }
            finally
            {
                if (!keepDownloadFile)
                    DeleteDownloadFile(tempFilePath);
            }
        }

        private static bool staleDownloadsDeleted;

        private static void DeleteStaleDownloads()
        {
            if (staleDownloadsDeleted) return;
            staleDownloadsDeleted = true;
            try
            {
                foreach (string path in Directory.GetFiles(Paths.ConfigPath, "gphys-*.bundle.tmp"))
                    DeleteDownloadFile(path);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                Log.Warn($"Could not clean old bundle downloads: {ex.Message}");
            }
        }

        private static void DeleteDownloadFile(string path)
        {
            try
            {
                File.Delete(path);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                Log.Warn($"Could not delete bundle download '{path}': {ex.Message}");
            }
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
