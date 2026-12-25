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

using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using GPhys.Abstracts;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace GPhys.Types.Maps
{
    internal sealed class MapCubemapBaker : MonoBehaviour
    {
        internal const int Resolution = 64;
        private const int ParallelCaptures = 4;
        private const int StaticLighting = -1;
        private static readonly Dictionary<int, MapCubemapBaker> owners = new();
        private static MapCubemapBaker capturing;
        private static string gameBuild;
        private readonly List<ReflectionProbe> probes = new();
        private readonly List<Texture> textures = new();
        private readonly List<GameObject> captureObjects = new();
        private Scene scene;
        private string mapKey;
        private int timeOfDay;
        private bool started, finished, warnedCache, preparedRoom;
        private bool nativeCaptureTimedOut;

        private sealed class CaptureJob
        {
            internal Texture Cube;
            internal bool Restored;
        }

        internal static void Install()
        {
            string steamBuild = CubemapCache.InstalledSteamBuild(Application.dataPath);
            gameBuild = steamBuild != null ? $"steam-{steamBuild}" : $"unity-{Application.buildGUID}";
            GMap.RoomReadyForReflections -= RoomReady;
            GMap.RoomReadyForReflections += RoomReady;
            for (int i = 0; i < SceneManager.sceneCount; i++) Schedule(SceneManager.GetSceneAt(i));
        }

        internal static void Uninstall()
        {
            GMap.RoomReadyForReflections -= RoomReady;
            foreach (var owner in new List<MapCubemapBaker>(owners.Values))
                if (owner) Destroy(owner.gameObject);
            owners.Clear();
        }

        private static void RoomReady(GMap map, Scene scene)
        {
            if (map.HasBakedCubemaps)
            {
                if (owners.TryGetValue(scene.handle, out var previous) && previous)
                    Destroy(previous.gameObject);
                return;
            }
            var baker = Schedule(scene);
            if (!baker) return;
            if (!baker.preparedRoom)
            {
                baker.preparedRoom = true;
                baker.mapKey = map.RoomSceneName;
                if (baker.started) baker.Restart();
            }
            if (!map._roomObjects.Contains(baker.gameObject)) map._roomObjects.Add(baker.gameObject);
        }

        internal static GameObject RootFor(Scene scene) =>
            owners.TryGetValue(scene.handle, out var owner) && owner ? owner.gameObject : null;

        internal static void ZoneChanged(Scene scene, string key)
        {
            if (!owners.TryGetValue(scene.handle, out var owner) || !owner || owner.mapKey == key) return;
            owner.mapKey = key;
            if (owner.started) owner.Restart();
        }

        internal static MapCubemapBaker Schedule(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded || LoadingRoom.IsLoadingScene(scene) ||
                SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return null;
            if (owners.TryGetValue(scene.handle, out var existing) && existing) return existing;
            var root = new GameObject("GPhys baked cubemaps");
            SceneManager.MoveGameObjectToScene(root, scene);
            var baker = root.AddComponent<MapCubemapBaker>();
            baker.scene = scene;
            baker.mapKey = string.IsNullOrEmpty(scene.path) ? scene.name : scene.path;
            if (scene.name == "GorillaTag") baker.mapKey = PathFinder.ActiveZoneKey() ?? baker.mapKey;
            owners[scene.handle] = baker;
            return baker;
        }

        private void Start()
        {
            started = true;
            timeOfDay = CurrentTimeOfDay();
            StartCoroutine(Bake());
        }

        private int CurrentTimeOfDay()
        {
            var manager = BetterDayNightManager.instance;
            return scene.name == "GorillaTag" && !preparedRoom && manager ? manager.currentTimeIndex : StaticLighting;
        }

        private void Update()
        {
            if (started && CurrentTimeOfDay() != timeOfDay) Restart();
        }

        private void OnEnable()
        {
            if (!started) return;
            if (CurrentTimeOfDay() != timeOfDay) Restart();
            else if (!finished) StartCoroutine(Bake());
        }

        private void Restart()
        {
            StopAllCoroutines();
            Clear();
            timeOfDay = CurrentTimeOfDay();
            finished = false;
            warnedCache = false;
            if (isActiveAndEnabled) StartCoroutine(Bake());
        }

        private void OnDisable()
        {
            StopAllCoroutines();
            if (!finished) Clear();
        }

        private void OnDestroy()
        {
            Clear();
            if (owners.TryGetValue(scene.handle, out var owner) && owner == this) owners.Remove(scene.handle);
        }

        private void Clear()
        {
            if (capturing == this) capturing = null;
            foreach (var holder in captureObjects)
                if (holder) { holder.SetActive(false); Destroy(holder); }
            captureObjects.Clear();
            foreach (var probe in probes)
                if (probe) { probe.gameObject.SetActive(false); Destroy(probe.gameObject); }
            foreach (var texture in textures) if (texture) Destroy(texture);
            probes.Clear();
            textures.Clear();
        }

        private IEnumerator Bake()
        {
            yield return null;
            while (LoadingRoom.IsPresenting) yield return null;
            if (scene == SceneManager.GetActiveScene() && RenderSettings.defaultReflectionMode == DefaultReflectionMode.Custom &&
                RenderSettings.customReflectionTexture) { finished = true; yield break; }

            var survey = new CubemapSites(scene);
            yield return survey.Inspect();
            if (survey.HasBuildData || survey.Layers == 0) { finished = true; yield break; }
            bool hdr = SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBHalf)
                && SystemInfo.SupportsTextureFormat(TextureFormat.RGBAHalf);
            ulong mapRevision = scene.name == "GorillaTag" && !preparedRoom ? 0 : survey.Signature;
            string directory = CubemapCache.DirectoryFor(mapKey, mapRevision, gameBuild, timeOfDay, hdr);
            string layoutDirectory = CubemapCache.DirectoryFor(mapKey, mapRevision, gameBuild, StaticLighting, hdr);
            string layoutPath = System.IO.Path.Combine(layoutDirectory, "layout.bin");
            var layoutRead = CubemapCache.Read(layoutPath, CubemapLayout.Minimum * CubemapCache.SiteBytes,
                CubemapLayout.Maximum * CubemapCache.SiteBytes);
            while (!layoutRead.IsCompleted) yield return null;
            CheckCacheError(layoutRead);
            var sites = layoutRead.Status == TaskStatus.RanToCompletion ? CubemapCache.DecodeLayout(layoutRead.Result) : null;
            if (sites == null)
            {
                yield return survey.Sample();
                sites = new List<CubemapLayout.Site>();
                yield return CubemapLayout.Plan(survey.Points, sites);
                if (sites.Count < CubemapLayout.Minimum)
                {
                    Log.Warn($"[Cubemaps] Could not place five distinct probes in {scene.name}.");
                    yield break;
                }
                var layoutWrite = CubemapCache.Write(layoutPath, CubemapCache.EncodeLayout(sites));
                while (!layoutWrite.IsCompleted) yield return null;
                CheckCacheError(layoutWrite);
            }

            int byteCount = CubemapCache.ByteCount(Resolution, hdr ? 8 : 4);
            int restored = 0;
            var workers = new Coroutine[ParallelCaptures];
            var jobs = new CaptureJob[ParallelCaptures];
            try
            {
                for (int first = 0; first < sites.Count; first += ParallelCaptures)
                {
                    while ((capturing && capturing != this) || LoadingRoom.IsPresenting) yield return null;
                    capturing = this;
                    int count = Math.Min(ParallelCaptures, sites.Count - first);
                    for (int i = 0; i < count; i++)
                    {
                        var job = jobs[i] = new CaptureJob();
                        workers[i] = StartCoroutine(BakeSite(job, sites[first + i].Position, survey.Layers, hdr, directory, byteCount));
                    }
                    for (int i = 0; i < count; i++) yield return workers[i];
                    capturing = null;
                    for (int i = 0; i < count; i++)
                    {
                        if (!jobs[i].Cube) yield break;
                        if (jobs[i].Restored) restored++;
                        AddProbe(sites[first + i], first + i, jobs[i].Cube);
                    }
                }
                for (int i = 0; i < probes.Count; i++)
                {
                    probes[i].gameObject.SetActive(true);
                    if ((i + 1) % 8 == 0) yield return null;
                }
                finished = true;
                Log.Info($"[Cubemaps] {scene.name}: {sites.Count} probes, {restored} loaded from cache.");
            }
            finally
            {
                if (!finished) Clear();
            }
        }

        private void AddProbe(CubemapLayout.Site site, int index, Texture cube)
        {
            var holder = new GameObject($"Reflection {index + 1}");
            holder.transform.SetParent(transform, false);
            holder.transform.position = site.Position;
            holder.SetActive(false);
            var probe = holder.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Custom;
            probe.customBakedTexture = cube;
            probe.size = site.Influence.size;
            probe.center = site.Influence.center - site.Position;
            probe.boxProjection = true;
            probe.blendDistance = 1f;
            probes.Add(probe);
        }

        private IEnumerator BakeSite(CaptureJob job, Vector3 point, int layers, bool hdr, string directory, int byteCount)
        {
            string path = CubemapCache.FileFor(directory, point, Resolution);
            var read = CubemapCache.Read(path, byteCount, byteCount);
            while (!read.IsCompleted) yield return null;
            CheckCacheError(read);
            if (read.Status == TaskStatus.RanToCompletion && read.Result?.Length == byteCount)
            {
                job.Cube = CubemapCache.Upload(read.Result, Resolution, hdr);
                textures.Add(job.Cube);
                job.Restored = true;
                yield break;
            }

            yield return Capture(job, point, layers, hdr);
            if (job.Cube && CurrentTimeOfDay() == timeOfDay)
                yield return Save((RenderTexture)job.Cube, hdr, path, byteCount);
        }

        private RenderTexture CreateTarget(bool hdr)
        {
            var target = new RenderTexture(Resolution, Resolution, 16, CubemapCache.PixelFormat(hdr))
            {
                name = "GPhys reflection cubemap", dimension = TextureDimension.Cube,
                useMipMap = true, autoGenerateMips = false, filterMode = FilterMode.Trilinear
            };
            textures.Add(target);
            return target;
        }

        private IEnumerator Capture(CaptureJob job, Vector3 point, int layers, bool hdr)
        {
            var target = CreateTarget(hdr);
            if (!target.Create()) { CaptureFailed(); yield break; }
            var captureObject = new GameObject("Cubemap capture");
            captureObjects.Add(captureObject);
            captureObject.transform.SetParent(transform, false);
            captureObject.transform.position = point;
            try
            {
                yield return RenderCapture(job, captureObject, target, layers, hdr);
            }
            finally
            {
                captureObjects.Remove(captureObject);
                if (captureObject) { captureObject.SetActive(false); Destroy(captureObject); }
            }
        }

        private IEnumerator RenderCapture(CaptureJob job, GameObject captureObject, RenderTexture target, int layers, bool hdr)
        {
            if (QualitySettings.realtimeReflectionProbes && !nativeCaptureTimedOut)
            {
                captureObject.SetActive(false);
                var captureProbe = captureObject.AddComponent<ReflectionProbe>();
                captureProbe.mode = ReflectionProbeMode.Realtime;
                captureProbe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
                captureProbe.timeSlicingMode = ReflectionProbeTimeSlicingMode.IndividualFaces;
                captureProbe.resolution = Resolution;
                captureProbe.hdr = hdr;
                captureProbe.cullingMask = layers;
                captureProbe.nearClipPlane = 0.1f;
                captureProbe.farClipPlane = 350f;
                captureProbe.size = Vector3.one * 0.01f;
                captureObject.SetActive(true);
                int renderId = captureProbe.RenderProbe(target);
                if (renderId >= 0)
                {
                    float deadline = Time.realtimeSinceStartup + 2f;
                    while (!captureProbe.IsFinishedRendering(renderId) && Time.realtimeSinceStartup < deadline)
                        yield return null;
                    if (captureProbe.IsFinishedRendering(renderId))
                    {
                        job.Cube = target;
                        yield break;
                    }
                    nativeCaptureTimedOut = true;
                    captureProbe.enabled = false;
                    textures.Remove(target);
                    Destroy(target);
                    target = CreateTarget(hdr);
                    if (!target.Create()) { CaptureFailed(); yield break; }
                }
                captureProbe.enabled = false;
            }

            var captureCamera = captureObject.AddComponent<Camera>();
            captureCamera.enabled = false;
            captureCamera.stereoTargetEye = StereoTargetEyeMask.None;
            captureCamera.allowHDR = hdr;
            captureCamera.allowMSAA = false;
            captureCamera.cullingMask = layers;
            captureCamera.clearFlags = CameraClearFlags.Skybox;
            captureCamera.backgroundColor = RenderSettings.ambientSkyColor;
            captureCamera.nearClipPlane = 0.1f;
            captureCamera.farClipPlane = 350f;
            for (int face = 0; face < 6; face++)
            {
                if (!captureCamera.RenderToCubemap(target, 1 << face)) { CaptureFailed(); yield break; }
                yield return null;
            }
            target.GenerateMips();
            job.Cube = target;
        }

        private void CaptureFailed()
        {
            Log.Warn($"[Cubemaps] Could not capture a cubemap in {scene.name}.");
        }

        private IEnumerator Save(RenderTexture cube, bool hdr, string path, int byteCount)
        {
            var data = new byte[byteCount];
            int offset = 0;
            if (SystemInfo.supportsAsyncGPUReadback)
            {
                for (int mip = 0; mip < cube.mipmapCount; mip++)
                {
                    var request = AsyncGPUReadback.Request(cube, mip);
                    while (!request.done) yield return null;
                    int side = Resolution >> mip;
                    int faceBytes = side * side * (hdr ? 8 : 4);
                    if (request.hasError || request.layerCount != 6 || request.layerDataSize != faceBytes) break;
                    for (int face = 0; face < 6; face++)
                    {
                        Unity.Collections.NativeArray<byte>.Copy(request.GetData<byte>(face), 0, data, offset, faceBytes);
                        offset += faceBytes;
                    }
                }
            }
            if (offset != byteCount && !ReadCubeSynchronously(cube, data)) yield break;
            var write = CubemapCache.Write(path, data);
            while (!write.IsCompleted) yield return null;
            CheckCacheError(write);
        }

        private bool ReadCubeSynchronously(RenderTexture cube, byte[] data)
        {
            if ((SystemInfo.copyTextureSupport & CopyTextureSupport.DifferentTypes) == 0)
            {
                WarnCache("The graphics device cannot copy cubemap faces for synchronous readback.");
                return false;
            }
            var previous = RenderTexture.active;
            int offset = 0;
            try
            {
                for (int mip = 0; mip < cube.mipmapCount; mip++)
                {
                    int side = Resolution >> mip;
                    var faceTarget = new RenderTexture(side, side, 0, cube.graphicsFormat);
                    Texture2D pixels = null;
                    try
                    {
                        if (!faceTarget.Create()) throw new InvalidOperationException("Could not create a readback texture.");
                        pixels = new Texture2D(side, side, cube.graphicsFormat, UnityEngine.Experimental.Rendering.TextureCreationFlags.None);
                        for (int face = 0; face < 6; face++)
                        {
                            Graphics.CopyTexture(cube, face, mip, faceTarget, 0, 0);
                            RenderTexture.active = faceTarget;
                            pixels.ReadPixels(new Rect(0, 0, side, side), 0, 0, false);
                            var bytes = pixels.GetRawTextureData<byte>();
                            Unity.Collections.NativeArray<byte>.Copy(bytes, 0, data, offset, bytes.Length);
                            offset += bytes.Length;
                        }
                    }
                    finally
                    {
                        RenderTexture.active = previous;
                        if (pixels) Destroy(pixels);
                        Destroy(faceTarget);
                    }
                }
                return offset == data.Length;
            }
            catch (Exception error)
            {
                WarnCache($"Could not read cubemap pixels: {error.Message}");
                return false;
            }
        }

        private void CheckCacheError(Task task)
        {
            if (task.Exception is { } error) WarnCache(error.GetBaseException().Message);
        }

        private void WarnCache(string message)
        {
            if (warnedCache) return;
            warnedCache = true;
            Log.Warn($"[Cubemaps] {scene.name} cache: {message}");
        }
    }
}
