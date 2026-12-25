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
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using HarmonyLib;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Video;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

namespace GPhys.Types.Filmmaker
{
    public struct FilmCandidate
    {
        public GameObject root;
        public FilmTrackKind kind;
        public string label;
        public string sourceKey;
        public string[] forceActive;
    }

    public enum FilmGib { Explode, RipInHalf, Head, LeftArm, RightArm }

    public struct FilmSpecialSet
    {
        public string key;
        public string label;
    }

    public struct FilmSpawnable
    {
        public string key;
        public string label;
        public string category;
    }

    public struct FilmBundleSound
    {
        public string group;
        public string name;
        public string path;
        public AssetBundle bundle;
        public AudioClip clip;
    }

    public interface IFilmPostFx : IDisposable
    {
        bool Supported { get; }
        void Apply(FilmEffects effects, float t, FilmCameraData camera, bool active);
    }

    public interface IFilmHost
    {
        bool IsDesktop { get; }
        bool IsVR { get; }
        bool RecordGestureHeld { get; }
        void SetEditorShowing(bool showing);
        string DataRoot { get; }
        string SceneName { get; }
        Camera SourceCamera { get; }
        void CollectCandidates(List<FilmCandidate> candidates);
        bool IsExcluded(Transform transform);
        void CollectVoices(List<FilmVoiceSource> voices);
        bool IsVoiceSpeaker(AudioSource source);
        void OnRecordingStarted();
        bool TryClassify(Transform found, out FilmCandidate candidate);
        bool RendererShown(Renderer renderer);
        void CollectExcludedRoots(List<Transform> roots);
        GameObject ResolvePrefab(string sourceKey);
        void ListSpawnables(List<FilmSpawnable> spawnables);
        void SetWorldFrozen(bool frozen);
        void SetGameInputBlocked(bool blocked);
        void ConfigureFilmCamera(Camera camera, bool postProcessing);
        IFilmPostFx CreatePostFx();
        void RenderCamera(Camera camera, RenderTexture target);
        void Notify(string message);
        void ListBundleSounds(List<FilmBundleSound> sounds);
        AudioClip LoadBundleSound(FilmBundleSound sound);
        string BaseMapTitle { get; }
        string MapsUnavailableReason { get; }
        void ListMaps(List<FilmMapInfo> maps, Scene baseScene);
        FilmMapHandle CreateMap(string id);
        void SetBaseEnvironmentVisible(bool visible);
        bool TryGetPlayerPose(out Vector3 position, out Quaternion rotation);
        void MovePlayer(Vector3 position, Quaternion rotation);
        string GibUnavailableReason { get; }
        bool GibPlayer(GameObject player, FilmGib gib, out string error);
        void EndGibs();
        void ListSpecialSets(List<FilmSpecialSet> sets);
        bool TryGetSpecialSetSource(string key, out FilmCandidate source, out string error);
        void PreparePuppet(FilmPuppetData data, GameObject root);
        void PosePuppet(FilmPuppetData data, GameObject root, float t);
        string[] PuppetSwitches(FilmPuppetData data);
        AudioClip PuppetSwitchSound(FilmPuppetData data, string switchName, string cue);
    }

    public class FilmDefaultHost : IFilmHost
    {
        private float frozenTimeScale = 1f;
        private bool frozen;
        public readonly List<string> Notifications = new List<string>();
        public string DataRootOverride;

        public virtual bool IsDesktop => true;
        public virtual bool IsVR => false;
        public virtual bool RecordGestureHeld => false;
        public virtual void SetEditorShowing(bool showing) { }

        public virtual string DataRoot
        {
            get
            {
                if (!string.IsNullOrEmpty(DataRootOverride)) return DataRootOverride;
                string documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                if (string.IsNullOrEmpty(documents)) documents = Application.persistentDataPath;
                return Path.Combine(documents, "GPhys Filmmaker");
            }
        }

        public virtual string SceneName => SceneManager.GetActiveScene().name;
        public virtual Camera SourceCamera => Camera.main;

        public virtual void CollectCandidates(List<FilmCandidate> candidates) { }

        public readonly List<Transform> ExtraExcludedRoots = new List<Transform>();

        public virtual void CollectVoices(List<FilmVoiceSource> voices) { }
        public virtual bool IsVoiceSpeaker(AudioSource source) => false;
        public virtual void OnRecordingStarted() { }

        public virtual bool TryClassify(Transform found, out FilmCandidate candidate)
        {
            candidate = default;
            return false;
        }

        public virtual bool RendererShown(Renderer renderer) => FilmRecorder.Shown(renderer);

        public virtual bool IsExcluded(Transform transform)
        {
            foreach (var root in ExtraExcludedRoots)
                if (IsUnder(transform, root)) return true;
            return false;
        }

        public virtual void CollectExcludedRoots(List<Transform> roots)
        {
            foreach (var root in ExtraExcludedRoots)
                if (root != null) roots.Add(root);
        }

        public virtual GameObject ResolvePrefab(string sourceKey)
        {
            if (string.IsNullOrEmpty(sourceKey)) return null;
            GameObject sceneMatch = null;
            foreach (var go in Resources.FindObjectsOfTypeAll<GameObject>())
            {
                if (go == null || go.transform.parent != null || FilmTemplates.CleanName(go.name) != sourceKey) continue;
                if (!go.scene.IsValid()) return go;
                if (sceneMatch == null && go.hideFlags == HideFlags.None) sceneMatch = go;
            }
            return sceneMatch;
        }

        public virtual void ListSpawnables(List<FilmSpawnable> spawnables) { }

        public virtual void SetWorldFrozen(bool value)
        {
            if (frozen == value) return;
            frozen = value;
            if (value)
            {
                frozenTimeScale = Time.timeScale;
                Time.timeScale = 0f;
            }
            else
            {
                Time.timeScale = frozenTimeScale <= 0f ? 1f : frozenTimeScale;
            }
        }

        public virtual void SetGameInputBlocked(bool blocked)
        {
            Cursor.lockState = blocked ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = blocked;
        }

        public virtual void ConfigureFilmCamera(Camera camera, bool postProcessing)
        {
            var source = SourceCamera;
            if (source == null || source == camera) return;
            camera.cullingMask = source.cullingMask;
            camera.stereoTargetEye = StereoTargetEyeMask.None;
            camera.clearFlags = source.clearFlags;
            camera.backgroundColor = source.backgroundColor;
            camera.allowHDR = source.allowHDR;
        }

        public virtual IFilmPostFx CreatePostFx() => null;

        private static readonly string[] AudioExtensions = { ".wav", ".mp3", ".ogg", ".aif", ".aiff", ".flac", ".it", ".xm", ".mod", ".s3m" };

        public static bool IsAudioAsset(string path)
        {
            foreach (string ext in AudioExtensions)
                if (path.EndsWith(ext, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        protected virtual string BundleLabel(AssetBundle bundle) => bundle.name;

        public virtual void ListBundleSounds(List<FilmBundleSound> sounds)
        {
            var named = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var bundle in AssetBundle.GetAllLoadedAssetBundles())
            {
                if (bundle == null || bundle.isStreamedSceneAssetBundle) continue;
                string[] names;
                try { names = bundle.GetAllAssetNames(); }
                catch (Exception) { continue; }
                string label = BundleLabel(bundle);
                foreach (string path in names)
                {
                    if (!IsAudioAsset(path)) continue;
                    string name = System.IO.Path.GetFileNameWithoutExtension(path);
                    named.Add(name);
                    sounds.Add(new FilmBundleSound { group = label, name = name, path = path, bundle = bundle });
                }
            }
            foreach (var clip in Resources.FindObjectsOfTypeAll<AudioClip>())
            {
                if (clip == null || string.IsNullOrEmpty(clip.name) || clip.length <= 0f || !named.Add(clip.name)) continue;
                sounds.Add(new FilmBundleSound { group = "Other loaded sounds", name = clip.name, clip = clip });
            }
        }

        public virtual AudioClip LoadBundleSound(FilmBundleSound sound)
        {
            if (sound.clip != null) return sound.clip;
            if (sound.bundle == null || string.IsNullOrEmpty(sound.path)) return null;
            try { return sound.bundle.LoadAsset<AudioClip>(sound.path); }
            catch (Exception) { return null; }
        }

        public const string ScenePrefix = "scene:";
        public readonly List<GameObject> BaseEnvironment = new List<GameObject>();
        private readonly Dictionary<GameObject, bool> baseStates = new Dictionary<GameObject, bool>();
        private bool baseHidden;

        public virtual string BaseMapTitle => "Main scene";
        public virtual string MapsUnavailableReason => null;
        protected virtual string BuildSceneGroup => "Scenes";

        public virtual void ListMaps(List<FilmMapInfo> maps, Scene baseScene)
        {
            int count = SceneManager.sceneCountInBuildSettings;
            for (int i = 0; i < count; i++)
            {
                string path = SceneUtility.GetScenePathByBuildIndex(i);
                if (string.IsNullOrEmpty(path) || baseScene.IsValid() && string.Equals(baseScene.path, path, StringComparison.OrdinalIgnoreCase)) continue;
                if (!IncludeBuildScene(path)) continue;
                maps.Add(new FilmMapInfo { id = ScenePrefix + path, title = FilmSceneMapHandle.TitleFromPath(path), group = BuildSceneGroup });
            }
        }

        protected virtual bool IncludeBuildScene(string path) => true;

        public virtual FilmMapHandle CreateMap(string id)
        {
            if (id == null || !id.StartsWith(ScenePrefix, StringComparison.Ordinal)) return null;
            string path = id.Substring(ScenePrefix.Length);
            if (SceneUtility.GetBuildIndexByScenePath(path) < 0) return null;
            return new FilmSceneMapHandle(path, FilmSceneMapHandle.TitleFromPath(path));
        }

        public virtual void SetBaseEnvironmentVisible(bool visible)
        {
            if (visible == !baseHidden) return;
            baseHidden = !visible;
            if (!visible)
            {
                baseStates.Clear();
                foreach (var go in BaseEnvironment)
                {
                    if (go == null || baseStates.ContainsKey(go)) continue;
                    baseStates[go] = go.activeSelf;
                    go.SetActive(false);
                }
            }
            else
            {
                foreach (var pair in baseStates)
                    if (pair.Key != null) pair.Key.SetActive(pair.Value);
                baseStates.Clear();
            }
        }

        public virtual bool TryGetPlayerPose(out Vector3 position, out Quaternion rotation)
        {
            position = default;
            rotation = Quaternion.identity;
            return false;
        }

        public virtual void MovePlayer(Vector3 position, Quaternion rotation) { }

        public virtual string GibUnavailableReason => "Gibbing players needs GPhys.";

        public virtual bool GibPlayer(GameObject player, FilmGib gib, out string error)
        {
            error = GibUnavailableReason;
            return false;
        }

        public virtual void EndGibs() { }

        public virtual void ListSpecialSets(List<FilmSpecialSet> sets) { }

        public virtual bool TryGetSpecialSetSource(string key, out FilmCandidate source, out string error)
        {
            source = default;
            error = "Unknown model " + key + ".";
            return false;
        }

        public virtual void PreparePuppet(FilmPuppetData data, GameObject root) { }
        public virtual void PosePuppet(FilmPuppetData data, GameObject root, float t) { }
        public virtual string[] PuppetSwitches(FilmPuppetData data) => Array.Empty<string>();
        public virtual AudioClip PuppetSwitchSound(FilmPuppetData data, string switchName, string cue) => null;

        public virtual void RenderCamera(Camera camera, RenderTexture target)
        {
            var previous = camera.targetTexture;
            camera.targetTexture = target;
            camera.Render();
            camera.targetTexture = previous;
        }

        public virtual void Notify(string message)
        {
            Notifications.Add(message);
            Log.Info("[GPhys Filmmaker] " + message);
        }

        protected static bool IsUnder(Transform transform, Transform root)
        {
            if (root == null) return false;
            for (var t = transform; t != null; t = t.parent)
                if (t == root) return true;
            return false;
        }

        public static void DestroyObject(Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Object.Destroy(obj);
            else Object.DestroyImmediate(obj);
        }
    }

    public sealed class FilmTake
    {
        public FilmRecording recording;
        public readonly Dictionary<int, GameObject> templates = new Dictionary<int, GameObject>();

        public void DestroyTemplates()
        {
            foreach (var template in templates.Values) FilmTemplates.DestroyTemplate(template);
            templates.Clear();
        }
    }

    public sealed class FilmRecorder
    {
        private readonly MaterialPropertyBlock eyeBlock = new MaterialPropertyBlock();
        private const float PositionEpsilon = 0.0001f;
        private const float RotationDotEpsilon = 0.9999995f;
        private const float ScaleEpsilon = 0.0001f;
        private const int MaxLinePoints = 256;
        private const int MaxSubtreeForGenericRoot = 600;
        private const double ScanBudgetMs = 4.0;
        private const int AdoptVisitBudget = 4000;

        public static readonly string[] ProfileNames =
        {
            "start.collect", "start.template", "start.forced", "start.nodes", "start.components",
            "scan.host", "scan.find", "adopt", "capture.nodes", "capture.renderers", "capture.other", "audio", "voices", "strip",
            "template.instantiate", "template.visuals", "template.blocks"
        };
        public static readonly double[] Profile = new double[17];
        internal static long Stamp() => System.Diagnostics.Stopwatch.GetTimestamp();
        internal static void Spent(int slot, long since) =>
            Profile[slot] += (System.Diagnostics.Stopwatch.GetTimestamp() - since) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;

        public static string ProfileSummary()
        {
            var parts = new List<string>();
            for (int i = 0; i < Profile.Length; i++) if (Profile[i] >= 0.05) parts.Add($"{ProfileNames[i]} {Profile[i]:0.0}");
            return string.Join(", ", parts);
        }
        private const double StripBudgetMs = 3.0;

        private sealed class TrackState
        {
            public FilmTrackData data;
            public GameObject root;
            public Transform[] nodes;
            public Transform[] recordedParents;
            public Vector3[] lastPos;
            public Quaternion[] lastRot;
            public Vector3[] lastScale;
            public bool[] lastActive;
            public bool[] forced;
            public GameObject[] objects;
            public int checkedCount = -1;
            public bool[] outside;
            public Renderer[] renderers;
            public bool[] lastEnabled;
            public Material[] lastMaterial;
            public float[][] lastBlend;
            public Light[] lights;
            public FilmLightEvent[] lastLight;
            public ParticleSystem[] particles;
            public FilmParticleState[] lastParticle;
            public float[] lastParticleTime;
            public LineRenderer[] lines;
            public Vector3[][] lastLine;
            public Camera camera;
            public float lastFov;
            public bool ended;
            public int hierarchyCount = -1;
            public bool adopted;
            public bool[] nodeShown;
            public int[] rendererNode, lightNode, particleNode, lineNode;
            public bool failed;
            public SkinnedMeshRenderer[] skinned;
            public Mesh[] lastMesh;
            public bool meshSwapped;
            public string[] forceActive;
            public List<FilmSurfaceCapture> surfaces;
        }

        private sealed class Prewarmed
        {
            public GameObject template;
            public int hierarchyCount;
            public string label;
        }

        private static readonly Dictionary<GameObject, Prewarmed> PrewarmCache = new Dictionary<GameObject, Prewarmed>();
        private static readonly List<FilmCandidate> PrewarmQueue = new List<FilmCandidate>();
        private static bool prewarmCollected;

        private const int PrewarmMinNodes = 64;

        public static void Prewarm(IFilmHost host, FilmRecordSettings settings)
        {
            if (!prewarmCollected)
            {
                prewarmCollected = true;
                PrewarmQueue.Clear();
                try { host.CollectCandidates(PrewarmQueue); }
                catch (Exception) { PrewarmQueue.Clear(); }
                PrewarmQueue.Sort((a, b) => (b.kind == FilmTrackKind.Player).CompareTo(a.kind == FilmTrackKind.Player));
            }
            FilmTemplates.StripSome(2.0);
            while (PrewarmQueue.Count > 0)
            {
                var candidate = PrewarmQueue[0];
                PrewarmQueue.RemoveAt(0);
                var root = candidate.root;
                if (root == null || PrewarmCache.ContainsKey(root) || !root.activeInHierarchy) continue;
                int count = root.transform.hierarchyCount;
                if (count < PrewarmMinNodes) continue;
                try
                {
                    if (host.IsExcluded(root.transform)) continue;
                    var template = FilmTemplates.CreateTemplate(root, candidate.label, true);
                    PrewarmCache[root] = new Prewarmed { template = template, hierarchyCount = count, label = candidate.label };
                }
                catch (Exception e)
                {
                    Log.Warn("[GPhys Filmmaker] Could not prepare " + root.name + " ahead of the take: " + e.Message);
                }
                return;
            }
        }

        public static void DiscardPrewarm()
        {
            foreach (var entry in PrewarmCache.Values) FilmTemplates.DestroyTemplate(entry.template);
            PrewarmCache.Clear();
            PrewarmQueue.Clear();
            prewarmCollected = false;
        }

        private static GameObject TakePrewarmed(GameObject root, string label)
        {
            if (!PrewarmCache.TryGetValue(root, out var entry)) return null;
            PrewarmCache.Remove(root);
            if (entry.template != null && entry.hierarchyCount == root.transform.hierarchyCount)
            {
                entry.template.name = string.IsNullOrEmpty(label) ? FilmTemplates.CleanName(root.name) : label;
                return entry.template;
            }
            FilmTemplates.DestroyTemplate(entry.template);
            return null;
        }

        private readonly IFilmHost host;
        private readonly FilmRecordSettings settings;
        private readonly List<TrackState> active = new List<TrackState>();
        private readonly Dictionary<Transform, (TrackState state, int node)> coverage = new Dictionary<Transform, (TrackState, int)>();
        private readonly HashSet<int> preexisting = new HashSet<int>();
        private readonly HashSet<int> rejectedRoots = new HashSet<int>();
        private readonly List<FilmCandidate> candidates = new List<FilmCandidate>();
        private readonly List<Transform> nodeBuffer = new List<Transform>();
        private readonly List<int> parentBuffer = new List<int>();
        private readonly List<Transform> scanBuffer = new List<Transform>();
        private readonly List<Material> materialBuffer = new List<Material>();
        private readonly Vector3[] lineBuffer = new Vector3[MaxLinePoints];
        private readonly List<Transform> excludedRoots = new List<Transform>();
        private readonly List<Transform> hostExcludedRoots = new List<Transform>();
        private readonly HashSet<Transform> blockedAncestors = new HashSet<Transform>();
        private readonly HashSet<Transform> claimedAncestors = new HashSet<Transform>();
        private readonly HashSet<Transform> genericMisses = new HashSet<Transform>();
        private readonly List<Transform> adoptBuffer = new List<Transform>();
        private readonly Stack<Transform> subtreeStack = new Stack<Transform>();
        private readonly System.Diagnostics.Stopwatch scanClock = new System.Diagnostics.Stopwatch();
        private bool scanBudgeted, scanDeferred;
        private int scanCount, adoptCursor;
        private FilmTake take;
        private double startTime;
        private double lastSample = double.NegativeInfinity;
        private double lastScan = double.NegativeInfinity;
        private int nextTrackId = 1;

        public bool IsRecording { get; private set; }
        public FilmRecording Recording => take?.recording;
        public int ActiveTrackCount => active.Count;
        public int TotalTrackCount => take?.recording.tracks.Count ?? 0;
        public float Elapsed { get; private set; }
        public int CandidatesSeen { get; private set; }
        public int RejectedCount => rejectedRoots.Count;
        public int DeferredStarts { get; private set; }
        public double WorstTickMs { get; private set; }
        public double TotalTickMs { get; private set; }
        public int TickCount { get; private set; }
        public FilmAudioRecorder Audio { get; private set; }
        public FilmVoiceCapture Voices { get; private set; }
        public Func<double> Clock = () => Time.realtimeSinceStartupAsDouble;
        public Func<GameObject, bool> Filter;

        public FilmRecorder(IFilmHost host, FilmRecordSettings settings)
        {
            this.host = host;
            this.settings = settings ?? new FilmRecordSettings();
        }

        public void Exclude(Transform root)
        {
            if (root != null && !excludedRoots.Contains(root)) excludedRoots.Add(root);
        }

        public void Begin(double now, string name)
        {
            if (IsRecording) throw new InvalidOperationException("Already recording.");
            take = new FilmTake
            {
                recording = new FilmRecording
                {
                    name = name,
                    sampleRate = settings.sampleRate,
                    sceneName = host.SceneName ?? "",
                    created = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)
                }
            };
            active.Clear();
            coverage.Clear();
            rejectedRoots.Clear();
            preexisting.Clear();
            claimedAncestors.Clear();
            genericMisses.Clear();
            nextTrackId = 1;
            scanCount = 0;
            adoptCursor = 0;
            CandidatesSeen = 0;
            DeferredStarts = 0;
            WorstTickMs = TotalTickMs = 0;
            TickCount = 0;
            foreach (var light in Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None)) preexisting.Add(light.gameObject.GetInstanceID());
            foreach (var ps in Object.FindObjectsByType<ParticleSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None)) preexisting.Add(ps.gameObject.GetInstanceID());
            Array.Clear(Profile, 0, Profile.Length);
            try { host.OnRecordingStarted(); }
            catch (Exception e) { Log.Warn("[GPhys Filmmaker] " + e.Message); }
            startTime = now;
            lastSample = double.NegativeInfinity;
            lastScan = double.NegativeInfinity;
            Elapsed = 0f;
            IsRecording = true;
            if (settings.recordAudioEvents)
            {
                Audio = new FilmAudioRecorder(take.recording, ResolveAudioBinding, IsExcludedTransform, Clock);
                Audio.IsVoice = host.IsVoiceSpeaker;
                Audio.Begin(now);
            }
            if (settings.recordMicrophone || settings.recordVoices)
            {
                Voices = new FilmVoiceCapture(host, settings.recordVoices, settings.recordMicrophone);
                Voices.Begin(now);
            }
            if (settings.recordPovCamera && host.SourceCamera != null) StartCameraTrack(host.SourceCamera, "Player View");
            Tick(now, true);
        }

        public void Tick(double now, bool force = false)
        {
            if (!IsRecording) return;
            Elapsed = (float)(now - startTime);
            double interval = 1.0 / Mathf.Max(1f, settings.sampleRate);
            if (!force && now - lastSample < interval * 0.98) return;
            long started = System.Diagnostics.Stopwatch.GetTimestamp();
            long p = Stamp();
            Audio?.Poll(now);
            Spent(11, p);
            p = Stamp();
            Voices?.Poll(now);
            Spent(12, p);
            if (force || scanDeferred || now - lastScan >= settings.scanInterval)
            {
                lastScan = now;
                Scan();
            }
            else
            {
                p = Stamp();
                AdoptChangedHierarchies();
                Spent(7, p);
            }
            lastSample = now;
            Capture(Elapsed);
            double ms = (System.Diagnostics.Stopwatch.GetTimestamp() - started) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
            p = Stamp();
            if (!force) FilmTemplates.StripSome(Math.Max(0.5, StripBudgetMs - ms));
            Spent(13, p);
            TotalTickMs += ms;
            TickCount++;
            if (scanCount > 1 && ms > WorstTickMs) WorstTickMs = ms;
        }

        public string Summary()
        {
            if (take == null) return "";
            var kinds = new SortedDictionary<string, int>();
            foreach (var track in take.recording.tracks)
            {
                string key = track.kind.ToString();
                kinds[key] = kinds.TryGetValue(key, out int n) ? n + 1 : 1;
            }
            var parts = new List<string>();
            foreach (var pair in kinds) parts.Add(pair.Key + " " + pair.Value);
            return $"{take.recording.tracks.Count} tracks ({string.Join(", ", parts)}), {take.recording.FrameCount} frames in {Elapsed:0.0}s, " +
                $"{CandidatesSeen} host candidates, {RejectedCount} excluded roots, {DeferredStarts} deferred starts, " +
                $"avg {(TickCount > 0 ? TotalTickMs / TickCount : 0):0.00} ms / worst {WorstTickMs:0.0} ms per sample";
        }

        public FilmTake End(double now)
        {
            if (!IsRecording) return null;
            try { Tick(now, true); }
            catch (Exception e) { Log.Error("[GPhys Filmmaker] Last sample of the take failed: " + e); }
            IsRecording = false;
            try { Audio?.End(now); }
            catch (Exception e) { Log.Error("[GPhys Filmmaker] Finishing the take's sounds failed: " + e); }
            if (Voices != null)
            {
                try
                {
                    int voiced = Voices.End(now, take.recording, ResolveAudioBinding);
                    if (voiced > 0) Log.Info($"[GPhys Filmmaker] {take.recording.name}: {voiced} stretches of voice recorded.");
                }
                catch (Exception e) { Log.Error("[GPhys Filmmaker] Finishing the take's voices failed: " + e); }
                Voices = null;
            }
            DiscardPrewarm();
            foreach (var template in take.templates.Values)
            {
                try { FilmTemplates.FinishStrip(template); }
                catch (Exception e) { Log.Warn("[GPhys Filmmaker] Could not finish a template: " + e.Message); }
            }
            int frames = take.recording.FrameCount;
            foreach (var state in active) EndTrack(state, frames, FilmTrackEnd.RecordingStopped);
            active.Clear();
            coverage.Clear();
            foreach (var track in take.recording.tracks) track.structureHash = FilmTrackData.ComputeStructureHash(track.nodes);
            Log.Info("[GPhys Filmmaker] " + take.recording.name + ": " + Summary() + ". Time spent (ms): " + ProfileSummary());
            var finished = take;
            take = null;
            Audio = null;
            return finished;
        }

        public void Cancel()
        {
            if (!IsRecording) return;
            IsRecording = false;
            try { Audio?.End(0); } catch (Exception swallowed) { Log.Chatty($"FilmRecorder.Cancel shrugged off {swallowed.GetType().Name}: {swallowed.Message}"); }
            Audio = null;
            try { Voices?.Cancel(); } catch (Exception swallowed) { Log.Chatty($"FilmRecorder.Cancel shrugged off {swallowed.GetType().Name}: {swallowed.Message}"); }
            Voices = null;
            DiscardPrewarm();
            take?.DestroyTemplates();
            take = null;
            active.Clear();
            coverage.Clear();
        }

        private bool IsExcludedTransform(Transform t)
        {
            for (int i = 0; i < excludedRoots.Count; i++)
            {
                var root = excludedRoots[i];
                if (root == null) continue;
                for (var p = t; p != null; p = p.parent)
                    if (p == root) return true;
            }
            return host.IsExcluded(t);
        }

        private void RefreshBlockedAncestors()
        {
            blockedAncestors.Clear();
            hostExcludedRoots.Clear();
            try { host.CollectExcludedRoots(hostExcludedRoots); }
            catch (Exception e) { Log.Warn("[GPhys Filmmaker] Host exclusion scan failed: " + e.Message); }
            foreach (var root in excludedRoots) AddAncestors(blockedAncestors, root, true);
            foreach (var root in hostExcludedRoots) AddAncestors(blockedAncestors, root, true);
        }

        private static void AddAncestors(HashSet<Transform> set, Transform t, bool includeSelf)
        {
            if (t == null) return;
            for (var p = includeSelf ? t : t.parent; p != null; p = p.parent)
                if (!set.Add(p) && p != t) break;
        }

        private void Scan()
        {
            if (active.Count + 1 >= settings.maxTracks) return;
            scanCount++;
            scanBudgeted = scanCount > 1;
            scanDeferred = false;
            scanClock.Restart();
            if (scanCount % 60 == 1) genericMisses.Clear();
            RefreshBlockedAncestors();
            candidates.Clear();
            long p = Stamp();
            try
            {
                host.CollectCandidates(candidates);
            }
            catch (Exception e)
            {
                Log.Warn("[GPhys Filmmaker] Host candidate scan failed: " + e.Message);
            }
            Spent(5, p);
            scanClock.Restart();
            CandidatesSeen = Mathf.Max(CandidatesSeen, candidates.Count);
            foreach (var candidate in candidates)
            {
                if (candidate.root == null) continue;
                if (!AllowKind(candidate.kind)) continue;
                if (candidate.kind == FilmTrackKind.Ragdoll && coverage.TryGetValue(candidate.root.transform, out var previous)
                    && previous.state.data.kind == FilmTrackKind.Npc && previous.node != 0 &&
                    (!previous.state.root || !candidate.root.transform.IsChildOf(previous.state.root.transform)))
                {
                    EndTrack(previous.state, take.recording.FrameCount, FilmTrackEnd.Destroyed);
                    active.Remove(previous.state);
                }
                TryStartTrack(candidate.root, candidate.kind, candidate.label, candidate.sourceKey, -1, candidate.forceActive);
            }
            p = Stamp();
            bool all = scanCount == 1;
            int turn = scanCount % 2 == 1 ? 0 : 1 + (scanCount / 2) % 5;
            if (settings.recordProps && (all || turn == 0))
                foreach (var body in Object.FindObjectsByType<Rigidbody>(FindObjectsSortMode.None)) TryGeneric(body.transform, FilmTrackKind.Prop);
            if (settings.recordEffects && (all || turn == 1 || turn == 3))
                foreach (var ps in Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None))
                    if (!preexisting.Contains(ps.gameObject.GetInstanceID())) TryGeneric(ps.transform, FilmTrackKind.Effect);
            if (settings.recordProps && (all || turn == 2))
                foreach (var animator in Object.FindObjectsByType<Animator>(FindObjectsSortMode.None)) TryGeneric(animator.transform, FilmTrackKind.Generic);
            if (settings.recordProps && (all || turn == 4))
                foreach (var skinned in Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None)) TryGeneric(skinned.transform, FilmTrackKind.Generic);
            if (settings.recordEffects && (all || turn == 5))
            {
                foreach (var light in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                    if (!preexisting.Contains(light.gameObject.GetInstanceID())) TryGeneric(light.transform, FilmTrackKind.Light);
                foreach (var line in Object.FindObjectsByType<LineRenderer>(FindObjectsSortMode.None)) TryGeneric(line.transform, FilmTrackKind.Effect);
                foreach (var trail in Object.FindObjectsByType<TrailRenderer>(FindObjectsSortMode.None)) TryGeneric(trail.transform, FilmTrackKind.Effect);
            }
            Spent(6, p);
            p = Stamp();
            AdoptNewChildren();
            Spent(7, p);
        }

        private bool OverBudget => scanBudgeted && scanClock.Elapsed.TotalMilliseconds > ScanBudgetMs;

        private bool AllowKind(FilmTrackKind kind)
        {
            switch (kind)
            {
                case FilmTrackKind.Player: return settings.recordPlayers;
                case FilmTrackKind.Npc:
                case FilmTrackKind.Ragdoll: return settings.recordNpcs;
                case FilmTrackKind.Effect:
                case FilmTrackKind.Light:
                case FilmTrackKind.Decal: return settings.recordEffects;
                default: return settings.recordProps || settings.recordNpcs;
            }
        }

        private void TryGeneric(Transform t, FilmTrackKind kind)
        {
            if (t == null || coverage.ContainsKey(t) || genericMisses.Contains(t)) return;
            FilmCandidate known;
            bool classified;
            try { classified = host.TryClassify(t, out known); }
            catch (Exception) { classified = false; known = default; }
            if (classified && known.root != null)
            {
                if (coverage.ContainsKey(known.root.transform)) return;
                if (!AllowKind(known.kind) || !TryStartTrack(known.root, known.kind, known.label, known.sourceKey, -1, known.forceActive))
                    if (!scanDeferred) genericMisses.Add(t);
                return;
            }
            var root = GenericRoot(t);
            if (root == null)
            {
                genericMisses.Add(t);
                return;
            }
            TryStartTrack(root.gameObject, kind, null, null);
        }

        private Transform GenericRoot(Transform t)
        {
            scanBuffer.Clear();
            scanBuffer.Add(t);
            for (var p = t.parent; p != null; p = p.parent)
            {
                if (coverage.ContainsKey(p)) return null;
                if (IsContainer(p)) break;
                scanBuffer.Add(p);
            }
            for (int i = scanBuffer.Count - 1; i >= 0; i--)
            {
                var candidate = scanBuffer[i];
                if (IsExcludedTransform(candidate)) return null;
                if (blockedAncestors.Contains(candidate) || claimedAncestors.Contains(candidate)) continue;
                if (SubtreeSize(candidate, MaxSubtreeForGenericRoot + 1) <= MaxSubtreeForGenericRoot) return candidate;
            }
            return null;
        }

        private static bool IsContainer(Transform t)
        {
            if (t.childCount < 4) return false;
            return t.GetComponents<Component>().Length == 1;
        }

        private int SubtreeSize(Transform root, int cap)
        {
            int count = 0;
            subtreeStack.Clear();
            subtreeStack.Push(root);
            while (subtreeStack.Count > 0 && count < cap)
            {
                var t = subtreeStack.Pop();
                count++;
                for (int c = 0; c < t.childCount; c++) subtreeStack.Push(t.GetChild(c));
            }
            subtreeStack.Clear();
            return count;
        }

        private void AdoptNewChildren()
        {
            int visited = 0;
            int total = active.Count;
            for (int n = 0; n < total && visited < AdoptVisitBudget; n++)
            {
                if (adoptCursor >= active.Count) adoptCursor = 0;
                var state = active[adoptCursor++];
                if (state.adopted && state.root != null && state.root.transform.hierarchyCount == state.hierarchyCount) continue;
                if (!AdoptFrom(state, ref visited))
                {
                    scanDeferred = true;
                    return;
                }
            }
        }

        private void AdoptChangedHierarchies()
        {
            if (active.Count + 1 >= settings.maxTracks) return;
            scanBudgeted = true;
            scanClock.Restart();
            int visited = 0;
            for (int i = 0; i < active.Count; i++)
            {
                var state = active[i];
                if (state.root == null || state.camera != null || state.ended) continue;
                if (state.root.transform.hierarchyCount == state.hierarchyCount) continue;
                if (!AdoptFrom(state, ref visited) || OverBudget || visited > AdoptVisitBudget) return;
            }
        }

        private bool AdoptFrom(TrackState state, ref int visited)
        {
            if (state.root == null || state.camera != null) return true;
            int count = state.root.transform.hierarchyCount;
            state.root.GetComponentsInChildren(true, scanBuffer);
            visited += scanBuffer.Count;
            if (scanBuffer.Count <= state.nodes.Length)
            {
                state.hierarchyCount = count;
                state.adopted = true;
                return true;
            }
            adoptBuffer.Clear();
            foreach (var t in scanBuffer)
            {
                if (t == null || coverage.ContainsKey(t)) continue;
                if (t.parent != null && !coverage.ContainsKey(t.parent)) continue;
                adoptBuffer.Add(t);
            }
            foreach (var t in adoptBuffer)
            {
                if (active.Count + 1 >= settings.maxTracks || OverBudget) return false;
                var kind = t.GetComponentInChildren<ParticleSystem>(true) != null ? FilmTrackKind.Effect :
                    t.GetComponent<MeshFilter>() != null && t.name.Contains("Decal") ? FilmTrackKind.Decal : FilmTrackKind.Generic;
                TryStartTrack(t.gameObject, kind, null, null, state.data.id);
            }
            state.hierarchyCount = count;
            state.adopted = true;
            return true;
        }

        private bool TryStartTrack(GameObject root, FilmTrackKind kind, string label, string sourceKey, int parentTrack = -1, string[] forceActive = null)
        {
            if (root == null || coverage.ContainsKey(root.transform)) return false;
            int rootId = root.GetInstanceID();
            if (rejectedRoots.Contains(rootId)) return false;
            if (IsExcludedTransform(root.transform) || (Filter != null && !Filter(root)))
            {
                rejectedRoots.Add(rootId);
                return false;
            }
            if (settings.maxRadius > 0f && host.SourceCamera != null &&
                (root.transform.position - host.SourceCamera.transform.position).sqrMagnitude > settings.maxRadius * settings.maxRadius)
                return false;
            if (active.Count + 1 >= settings.maxTracks) return false;
            for (var p = root.transform.parent; p != null; p = p.parent)
                if (coverage.ContainsKey(p) && parentTrack < 0) return false;
            if (OverBudget && kind != FilmTrackKind.Ragdoll)
            {
                scanDeferred = true;
                DeferredStarts++;
                return false;
            }
            StartTrack(root, kind, label, sourceKey, parentTrack, forceActive);
            AddAncestors(claimedAncestors, root.transform, false);
            return true;
        }

        private void StartTrack(GameObject root, FilmTrackKind kind, string label, string sourceKey, int parentTrack, string[] forceActive = null)
        {
            long p = Stamp();
            FilmTemplates.CollectNodes(root.transform, nodeBuffer, parentBuffer);
            Spent(0, p);
            p = Stamp();
            var template = TakePrewarmed(root, label) ?? FilmTemplates.CreateTemplate(root, label, true);
            Spent(1, p);
            p = Stamp();
            var forced = new bool[nodeBuffer.Count];
            if (forceActive != null && forceActive.Length > 0)
            {
                for (int i = 1; i < nodeBuffer.Count; i++)
                {
                    if (parentBuffer[i] != 0 || Array.IndexOf(forceActive, nodeBuffer[i].name) < 0) continue;
                    forced[i] = true;
                    var copy = FilmTemplates.SamePlace(root.transform, nodeBuffer[i], template.transform);
                    if (copy != null) copy.gameObject.SetActive(true);
                }
            }
            Spent(2, p);
            p = Stamp();
            int frame = take.recording.FrameCount;
            var data = new FilmTrackData
            {
                id = nextTrackId++,
                kind = kind,
                label = string.IsNullOrEmpty(label) ? FilmTemplates.CleanName(root.name) : label,
                sourceKey = string.IsNullOrEmpty(sourceKey) ? FilmTemplates.CleanName(root.name) : sourceKey,
                startFrame = frame,
                endFrame = frame,
                parentTrack = parentTrack
            };
            int count = nodeBuffer.Count;
            var ends = FilmTemplates.ComputeSubtreeEnds(parentBuffer);
            var state = new TrackState
            {
                data = data,
                root = root,
                nodes = nodeBuffer.ToArray(),
                recordedParents = new Transform[count],
                lastPos = new Vector3[count],
                lastRot = new Quaternion[count],
                lastScale = new Vector3[count],
                lastActive = new bool[count],
                forced = forced,
                hierarchyCount = root.transform.hierarchyCount,
                objects = new GameObject[count],
                outside = new bool[count],
                nodeShown = new bool[count]
            };
            for (int i = 0; i < count; i++) state.objects[i] = nodeBuffer[i].gameObject;
            for (int i = 0; i < count; i++)
            {
                var t = nodeBuffer[i];
                int parent = parentBuffer[i];
                state.recordedParents[i] = parent >= 0 ? nodeBuffer[parent] : null;
                ReadPose(state, i, out var pos, out var rot, out var scale);
                bool isActive = forced[i] || (i == 0 ? t.gameObject.activeInHierarchy : t.gameObject.activeSelf);
                state.lastPos[i] = pos;
                state.lastRot[i] = rot;
                state.lastScale[i] = scale;
                state.lastActive[i] = isActive;
                data.nodes.Add(new FilmNodeData
                {
                    name = t.name, parent = parent, subtreeEnd = ends[i], layer = t.gameObject.layer,
                    restPos = pos, restRot = rot, restScale = scale, restActive = isActive
                });
                coverage[t] = (state, i);
            }

            Spent(3, p);
            p = Stamp();
            var renderers = new List<(int node, Renderer r)>();
            var lights = new List<(int node, Light l)>();
            var particles = new List<(int node, ParticleSystem p)>();
            var lines = new List<(int node, LineRenderer l)>();
            FilmTemplates.GatherComponents(state.nodes, renderers, lights, particles, lines);
            state.renderers = new Renderer[renderers.Count];
            state.rendererNode = new int[renderers.Count];
            for (int i = 0; i < renderers.Count; i++) state.rendererNode[i] = renderers[i].node;
            state.lightNode = new int[lights.Count];
            for (int i = 0; i < lights.Count; i++) state.lightNode[i] = lights[i].node;
            state.particleNode = new int[particles.Count];
            for (int i = 0; i < particles.Count; i++) state.particleNode[i] = particles[i].node;
            state.lineNode = new int[lines.Count];
            for (int i = 0; i < lines.Count; i++) state.lineNode[i] = lines[i].node;
            state.lastEnabled = new bool[renderers.Count];
            state.lastMaterial = new Material[renderers.Count];
            state.lastBlend = new float[renderers.Count][];
            state.forceActive = forceActive;
            for (int i = 0; i < renderers.Count; i++)
            {
                if (!(renderers[i].r is SkinnedMeshRenderer sk)) continue;
                state.skinned ??= new SkinnedMeshRenderer[renderers.Count];
                state.lastMesh ??= new Mesh[renderers.Count];
                state.skinned[i] = sk;
                state.lastMesh[i] = sk.sharedMesh;
            }
            for (int i = 0; i < renderers.Count; i++)
            {
                var r = renderers[i].r;
                state.renderers[i] = r;
                bool shown = IsShown(r);
                state.lastEnabled[i] = shown;
                state.lastMaterial[i] = r.sharedMaterial;
                var record = new FilmRendererData { node = renderers[i].node, kind = FilmTemplates.KindOf(r), restEnabled = shown, restMaterials = Palette(r) };
                if (r is SkinnedMeshRenderer skinned && skinned.sharedMesh != null && skinned.sharedMesh.blendShapeCount > 0)
                {
                    int n = skinned.sharedMesh.blendShapeCount;
                    var weights = new float[n];
                    for (int b = 0; b < n; b++) weights[b] = skinned.GetBlendShapeWeight(b);
                    state.lastBlend[i] = (float[])weights.Clone();
                    record.restBlendShapes = weights;
                }
                data.renderers.Add(record);
                if (r.GetComponent<FilmDynamicSurface>() is FilmDynamicSurface surface)
                {
                    var surfaceRecord = new FilmSurfaceRecord { renderer = i, textureProperty = surface.textureProperty };
                    data.surfaces.Add(surfaceRecord);
                    (state.surfaces ??= new List<FilmSurfaceCapture>()).Add(new FilmSurfaceCapture
                        { Record = surfaceRecord, Renderer = r, Options = surface });
                }
            }
            state.lights = new Light[lights.Count];
            state.lastLight = new FilmLightEvent[lights.Count];
            for (int i = 0; i < lights.Count; i++)
            {
                state.lights[i] = lights[i].l;
                var rest = ReadLight(lights[i].l, 0);
                state.lastLight[i] = rest;
                data.lights.Add(new FilmLightRecord { node = lights[i].node, rest = rest });
            }
            state.particles = new ParticleSystem[particles.Count];
            state.lastParticle = new FilmParticleState[particles.Count];
            state.lastParticleTime = new float[particles.Count];
            for (int i = 0; i < particles.Count; i++)
            {
                var ps = particles[i].p;
                state.particles[i] = ps;
                var st = ReadParticle(ps);
                state.lastParticle[i] = st;
                state.lastParticleTime[i] = ps.time;
                bool topLevel = true;
                for (var up = ps.transform.parent; up != null && coverage.TryGetValue(up, out var owner) && owner.state == state; up = up.parent)
                    if (up.GetComponent<ParticleSystem>() != null) { topLevel = false; break; }
                data.particles.Add(new FilmParticleRecord { node = particles[i].node, seed = ps.randomSeed, topLevel = topLevel, restState = st });
            }
            state.lines = new LineRenderer[lines.Count];
            state.lastLine = new Vector3[lines.Count][];
            for (int i = 0; i < lines.Count; i++)
            {
                var line = lines[i].l;
                state.lines[i] = line;
                var points = ReadLine(line);
                state.lastLine[i] = points;
                data.lines.Add(new FilmLineRecord { node = lines[i].node, worldSpace = line.useWorldSpace, restPoints = points });
            }
            take.recording.tracks.Add(data);
            take.templates[data.id] = template;
            active.Add(state);
            Spent(4, p);
        }

        private void StartCameraTrack(Camera camera, string label)
        {
            int frame = take.recording.FrameCount;
            var t = camera.transform;
            var data = new FilmTrackData
            {
                id = nextTrackId++, kind = FilmTrackKind.Camera, label = label, sourceKey = "camera",
                startFrame = frame, endFrame = frame, fov = new List<FilmFloatEvent>()
            };
            data.nodes.Add(new FilmNodeData { name = t.name, parent = -1, subtreeEnd = 1, restPos = t.position, restRot = t.rotation, restScale = Vector3.one });
            var state = new TrackState
            {
                data = data, root = camera.gameObject, camera = camera, nodes = new[] { t }, recordedParents = new Transform[1],
                lastPos = new[] { t.position }, lastRot = new[] { t.rotation }, lastScale = new[] { Vector3.one }, lastActive = new[] { true },
                renderers = Array.Empty<Renderer>(), lastEnabled = Array.Empty<bool>(), lastMaterial = Array.Empty<Material>(), lastBlend = Array.Empty<float[]>(),
                lights = Array.Empty<Light>(), lastLight = Array.Empty<FilmLightEvent>(), particles = Array.Empty<ParticleSystem>(),
                lastParticle = Array.Empty<FilmParticleState>(), lastParticleTime = Array.Empty<float>(), lines = Array.Empty<LineRenderer>(),
                lastLine = Array.Empty<Vector3[]>(), lastFov = -1f
            };
            take.recording.tracks.Add(data);
            active.Add(state);
        }

        public static bool Shown(Renderer r) => r.enabled && !r.forceRenderingOff;

        private bool IsShown(Renderer r)
        {
            try { return host.RendererShown(r); }
            catch (Exception) { return Shown(r); }
        }

        private int[] Palette(Renderer r)
        {
            materialBuffer.Clear();
            r.GetSharedMaterials(materialBuffer);
            var palette = new int[materialBuffer.Count];
            for (int i = 0; i < palette.Length; i++) palette[i] = take.recording.IndexOfMaterial(materialBuffer[i]);
            return palette;
        }

        private void Capture(float time)
        {
            var recording = take.recording;
            int frame = recording.FrameCount;
            recording.frameTimes.Add(time);
            for (int s = active.Count - 1; s >= 0; s--)
            {
                var state = active[s];
                if (state.root == null)
                {
                    EndTrack(state, frame, FilmTrackEnd.Destroyed);
                    active.RemoveAt(s);
                    continue;
                }
                long p = Stamp();
                try { SampleTrack(state, frame - state.data.startFrame); }
                catch (Exception e)
                {
                    if (!state.failed) Log.Warn($"[GPhys Filmmaker] Stopped recording {state.data.label}: {e.Message}");
                    state.failed = true;
                    EndTrack(state, frame, FilmTrackEnd.Destroyed);
                    active.RemoveAt(s);
                    Spent(8, p);
                    continue;
                }
                Spent(8, p);
                state.data.endFrame = frame + 1;
                if (state.meshSwapped) (splits ??= new List<TrackState>()).Add(state);
            }
            if (splits != null)
            {
                foreach (var state in splits) Split(state, frame + 1);
                splits.Clear();
            }
        }

        private List<TrackState> splits;

        internal void RecordPlayerGib(GameObject player, bool changedMesh, List<FilmCandidate> pieces)
        {
            if (!IsRecording || !settings.recordPlayers) return;
            bool budgeted = scanBudgeted;
            scanBudgeted = false;
            try
            {
                if (changedMesh && coverage.TryGetValue(player.transform, out var track) && track.state.root == player)
                    Split(track.state, take.recording.FrameCount);
                foreach (var piece in pieces)
                    TryStartTrack(piece.root, piece.kind, piece.label, piece.sourceKey);
            }
            finally { scanBudgeted = budgeted; }
        }

        private void Split(TrackState state, int frame)
        {
            if (state.ended || state.root == null) return;
            var root = state.root;
            var data = state.data;
            for (int s = active.Count - 1; s >= 0; s--)
            {
                var other = active[s];
                if (other != state && (other.root == null || !other.root.transform.IsChildOf(root.transform))) continue;
                EndTrack(other, frame, FilmTrackEnd.Disabled);
                active.RemoveAt(s);
            }
            try
            {
                StartTrack(root, data.kind, data.label, data.sourceKey, data.parentTrack, state.forceActive);
                AddAncestors(claimedAncestors, root.transform, false);
                Splits++;
            }
            catch (Exception e)
            {
                Log.Warn("[GPhys Filmmaker] Could not restart " + data.label + " after its mesh changed: " + e.Message);
            }
        }

        public int Splits { get; private set; }

        private void SampleTrack(TrackState state, int lf)
        {
            var data = state.data;
            int count = state.nodes.Length;
            var rootTransform = state.root.transform;
            int hierarchy = rootTransform.hierarchyCount;
            bool checkAll = state.objects == null || hierarchy != state.checkedCount;
            if (checkAll) state.checkedCount = hierarchy;
            for (int i = 0; i < count; i++)
            {
                var node = data.nodes[i];
                var t = state.nodes[i];
                bool check = checkAll || state.outside == null || state.outside[i];
                if (check ? t == null : ReferenceEquals(t, null))
                {
                    if (node.lostFrame < 0) node.lostFrame = lf;
                    AppendHeld(node, state, i, lf);
                    if (state.nodeShown != null) state.nodeShown[i] = false;
                    continue;
                }
                if (checkAll && state.outside != null && i > 0) state.outside[i] = !t.IsChildOf(rootTransform);
                var go = state.objects != null ? state.objects[i] : t.gameObject;
                bool isActive = (state.forced != null && state.forced[i]) || (i == 0 ? go.activeInHierarchy : go.activeSelf);
                if (isActive != state.lastActive[i])
                {
                    (node.active ??= new List<FilmBoolEvent>()).Add(new FilmBoolEvent(lf, isActive));
                    state.lastActive[i] = isActive;
                }
                if (!isActive && i > 0)
                {
                    int end = Mathf.Min(count, Mathf.Max(i + 1, node.subtreeEnd));
                    bool anyOutside = false;
                    if (state.outside != null)
                        for (int j = i + 1; j < end && !anyOutside; j++) anyOutside = state.outside[j];
                    if (!anyOutside)
                    {
                        for (int j = i; j < end; j++) AppendHeld(data.nodes[j], state, j, lf);
                        if (state.nodeShown != null) Array.Clear(state.nodeShown, i, end - i);
                        i = end - 1;
                        continue;
                    }
                    AppendHeld(node, state, i, lf);
                    if (state.nodeShown != null) state.nodeShown[i] = false;
                    continue;
                }
                if (state.nodeShown != null) state.nodeShown[i] = isActive;
                ReadPose(state, i, out var pos, out var rot, out var scale);
                StorePose(node, state, i, lf, pos, rot, scale);
            }
            var shownNodes = state.nodeShown;
            if (state.surfaces != null) foreach (var surface in state.surfaces) surface.Sample(lf);

            for (int i = 0; i < state.renderers.Length; i++)
            {
                if (shownNodes != null && !shownNodes[state.rendererNode[i]]) continue;
                var r = state.renderers[i];
                if (r == null) continue;
                var record = data.renderers[i];
                if (state.skinned != null)
                {
                    var sk = state.skinned[i];
                    if (!ReferenceEquals(sk, null) && !ReferenceEquals(sk.sharedMesh, state.lastMesh[i]))
                    {
                        state.lastMesh[i] = sk.sharedMesh;
                        state.meshSwapped = true;
                    }
                }
                bool enabled = IsShown(r);
                if (enabled != state.lastEnabled[i])
                {
                    (record.enabled ??= new List<FilmBoolEvent>()).Add(new FilmBoolEvent(lf, enabled));
                    state.lastEnabled[i] = enabled;
                }
                var material = r.sharedMaterial;
                if (material != state.lastMaterial[i])
                {
                    state.lastMaterial[i] = material;
                    (record.materials ??= new List<FilmMaterialEvent>()).Add(new FilmMaterialEvent { frame = lf, palette = Palette(r) });
                }
                FilmEyeEvent.Capture(r, eyeBlock, record, lf);
                var blend = state.lastBlend[i];
                if (blend != null && r is SkinnedMeshRenderer skinned)
                {
                    for (int b = 0; b < blend.Length; b++)
                    {
                        float w = skinned.GetBlendShapeWeight(b);
                        if (Mathf.Abs(w - blend[b]) < 0.05f) continue;
                        blend[b] = w;
                        (record.blendShapes ??= new List<FilmBlendEvent>()).Add(new FilmBlendEvent { frame = lf, index = b, weight = w });
                    }
                }
            }

            for (int i = 0; i < state.lights.Length; i++)
            {
                var light = state.lights[i];
                if (light == null) continue;
                if (shownNodes != null && !shownNodes[state.lightNode[i]] && !state.lastLight[i].enabled) continue;
                var now = ReadLight(light, lf);
                var last = state.lastLight[i];
                if (now.enabled == last.enabled && Mathf.Abs(now.intensity - last.intensity) < 0.01f && Mathf.Abs(now.range - last.range) < 0.01f &&
                    Mathf.Abs(now.spotAngle - last.spotAngle) < 0.1f && ColorClose(now.color, last.color)) continue;
                state.lastLight[i] = now;
                (data.lights[i].events ??= new List<FilmLightEvent>()).Add(now);
            }

            for (int i = 0; i < state.particles.Length; i++)
            {
                if (shownNodes != null && !shownNodes[state.particleNode[i]] && state.lastParticle[i] == FilmParticleState.Stopped) continue;
                var ps = state.particles[i];
                if (ps == null) continue;
                var st = ReadParticle(ps);
                float psTime = ps.time;
                bool restarted = st == FilmParticleState.Playing && state.lastParticle[i] == FilmParticleState.Playing &&
                    !ps.main.loop && psTime + 0.05f < state.lastParticleTime[i];
                state.lastParticleTime[i] = psTime;
                if (st == state.lastParticle[i] && !restarted) continue;
                state.lastParticle[i] = st;
                (data.particles[i].events ??= new List<FilmParticleEvent>()).Add(new FilmParticleEvent { frame = lf, state = st });
            }

            for (int i = 0; i < state.lines.Length; i++)
            {
                if (shownNodes != null && !shownNodes[state.lineNode[i]]) continue;
                var line = state.lines[i];
                if (line == null) continue;
                int n = Mathf.Min(MaxLinePoints, Mathf.Min(line.positionCount, line.GetPositions(lineBuffer)));
                var last = state.lastLine[i];
                bool same = last.Length == n;
                for (int p = 0; same && p < n; p++)
                    if ((lineBuffer[p] - last[p]).sqrMagnitude > 1e-6f) same = false;
                if (same) continue;
                var points = new Vector3[n];
                Array.Copy(lineBuffer, points, n);
                state.lastLine[i] = points;
                (data.lines[i].events ??= new List<FilmLineEvent>()).Add(new FilmLineEvent { frame = lf, points = points });
            }

            if (state.camera != null)
            {
                float fov = state.camera.fieldOfView;
                if (Mathf.Abs(fov - state.lastFov) > 0.01f)
                {
                    state.lastFov = fov;
                    data.fov.Add(new FilmFloatEvent(lf, fov));
                }
            }
        }

        private static void ReadPose(TrackState state, int i, out Vector3 pos, out Quaternion rot, out Vector3 scale)
        {
            var t = state.nodes[i];
            if (i == 0 || state.camera != null)
            {
                pos = t.position;
                rot = t.rotation;
                scale = t.lossyScale;
                return;
            }
            var parent = state.recordedParents[i];
            if (parent == null || t.parent == parent)
            {
                pos = t.localPosition;
                rot = t.localRotation;
                scale = t.localScale;
                return;
            }
            pos = parent.InverseTransformPoint(t.position);
            rot = Quaternion.Inverse(parent.rotation) * t.rotation;
            var ps = parent.lossyScale;
            var ls = t.lossyScale;
            scale = new Vector3(SafeDiv(ls.x, ps.x), SafeDiv(ls.y, ps.y), SafeDiv(ls.z, ps.z));
        }

        private static float SafeDiv(float a, float b) => Mathf.Abs(b) < 1e-6f ? a : a / b;

        private static void StorePose(FilmNodeData node, TrackState state, int i, int lf, Vector3 pos, Quaternion rot, Vector3 scale)
        {
            if (node.pos != null || (pos - state.lastPos[i]).sqrMagnitude > PositionEpsilon * PositionEpsilon)
            {
                if (node.pos == null) node.pos = Backfill3(state.lastPos[i], lf);
                node.pos.Add(pos.x); node.pos.Add(pos.y); node.pos.Add(pos.z);
                state.lastPos[i] = pos;
            }
            if (node.rot != null || Mathf.Abs(Quaternion.Dot(rot, state.lastRot[i])) < RotationDotEpsilon)
            {
                if (node.rot == null)
                {
                    node.rot = new List<short>((lf + 64) * 4);
                    for (int f = 0; f < lf; f++) FilmNodeData.PackRotation(node.rot, state.lastRot[i]);
                }
                FilmNodeData.PackRotation(node.rot, rot);
                state.lastRot[i] = rot;
            }
            if (node.scale != null || (scale - state.lastScale[i]).sqrMagnitude > ScaleEpsilon * ScaleEpsilon)
            {
                if (node.scale == null) node.scale = Backfill3(state.lastScale[i], lf);
                node.scale.Add(scale.x); node.scale.Add(scale.y); node.scale.Add(scale.z);
                state.lastScale[i] = scale;
            }
        }

        private static void AppendHeld(FilmNodeData node, TrackState state, int i, int lf)
        {
            if (node.pos != null) { var p = state.lastPos[i]; node.pos.Add(p.x); node.pos.Add(p.y); node.pos.Add(p.z); }
            if (node.rot != null) FilmNodeData.PackRotation(node.rot, state.lastRot[i]);
            if (node.scale != null) { var s = state.lastScale[i]; node.scale.Add(s.x); node.scale.Add(s.y); node.scale.Add(s.z); }
        }

        private static List<float> Backfill3(Vector3 value, int frames)
        {
            var list = new List<float>((frames + 64) * 3);
            for (int f = 0; f < frames; f++) { list.Add(value.x); list.Add(value.y); list.Add(value.z); }
            return list;
        }

        private static FilmLightEvent ReadLight(Light light, int frame) => new FilmLightEvent
        {
            frame = frame,
            enabled = light.enabled && light.gameObject.activeInHierarchy,
            intensity = light.intensity,
            range = light.range,
            spotAngle = light.spotAngle,
            color = light.color
        };

        private static FilmParticleState ReadParticle(ParticleSystem ps)
        {
            if (ps.isEmitting) return FilmParticleState.Playing;
            if (ps.isPlaying || ps.particleCount > 0) return FilmParticleState.StoppedEmitting;
            return FilmParticleState.Stopped;
        }

        private Vector3[] ReadLine(LineRenderer line)
        {
            int n = Mathf.Min(MaxLinePoints, line.positionCount);
            n = Mathf.Min(n, line.GetPositions(lineBuffer));
            var points = new Vector3[n];
            Array.Copy(lineBuffer, points, n);
            return points;
        }

        private static bool ColorClose(Color a, Color b) =>
            Mathf.Abs(a.r - b.r) < 0.01f && Mathf.Abs(a.g - b.g) < 0.01f && Mathf.Abs(a.b - b.b) < 0.01f && Mathf.Abs(a.a - b.a) < 0.01f;

        private void EndTrack(TrackState state, int frame, FilmTrackEnd reason)
        {
            if (state.ended) return;
            state.ended = true;
            state.data.endFrame = Mathf.Max(state.data.startFrame, frame);
            state.data.endReason = reason;
            foreach (var t in state.nodes)
                if (t != null && coverage.TryGetValue(t, out var owner) && owner.state == state) coverage.Remove(t);
            var stale = new List<Transform>();
            foreach (var pair in coverage)
                if (pair.Value.state == state) stale.Add(pair.Key);
            foreach (var key in stale) coverage.Remove(key);
        }

        private bool ResolveAudioBinding(Transform t, out int track, out int node)
        {
            for (var p = t; p != null; p = p.parent)
            {
                if (!coverage.TryGetValue(p, out var owner)) continue;
                track = owner.state.data.id;
                node = owner.node;
                return true;
            }
            track = node = -1;
            return false;
        }
    }

    public static class FilmPose
    {
        public static bool TrackVisible(FilmRecording recording, FilmTrackData track, float t, out int lf0, out int lf1, out float alpha)
        {
            recording.Locate(t, out int f0, out int f1, out alpha);
            lf0 = f0 - track.startFrame;
            lf1 = f1 - track.startFrame;
            int count = track.FrameCount;
            if (count <= 0 || f0 < track.startFrame || f0 >= track.endFrame)
            {
                lf0 = Mathf.Clamp(lf0, 0, Mathf.Max(0, count - 1));
                lf1 = lf0;
                return false;
            }
            if (lf1 >= count) { lf1 = count - 1; alpha = 0f; }
            if (track.nodes.Count > 0 && !track.nodes[0].ActiveAt(lf0)) return false;
            return true;
        }

        public static void Local(FilmNodeData node, int lf0, int lf1, float alpha, out Vector3 pos, out Quaternion rot, out Vector3 scale)
        {
            if (lf0 == lf1 || alpha <= 0f)
            {
                pos = node.GetPos(lf0);
                rot = node.GetRot(lf0);
                scale = node.GetScale(lf0);
                return;
            }
            pos = Vector3.LerpUnclamped(node.GetPos(lf0), node.GetPos(lf1), alpha);
            rot = Quaternion.Slerp(node.GetRot(lf0), node.GetRot(lf1), alpha);
            scale = Vector3.LerpUnclamped(node.GetScale(lf0), node.GetScale(lf1), alpha);
        }

        public static bool World(FilmRecording recording, FilmTrackData track, int node, float t, out Vector3 pos, out Quaternion rot)
        {
            pos = Vector3.zero;
            rot = Quaternion.identity;
            if (track == null || node < 0 || node >= track.nodes.Count) return false;
            bool visible = TrackVisible(recording, track, t, out int lf0, out int lf1, out float alpha);
            var matrix = Matrix4x4.identity;
            for (int i = node; i >= 0; i = track.nodes[i].parent)
            {
                Local(track.nodes[i], lf0, lf1, alpha, out var p, out var r, out var s);
                matrix = Matrix4x4.TRS(p, r, s) * matrix;
            }
            pos = matrix.GetColumn(3);
            var forward = matrix.GetColumn(2);
            var up = matrix.GetColumn(1);
            if (((Vector3)forward).sqrMagnitude > 1e-10f && ((Vector3)up).sqrMagnitude > 1e-10f) rot = Quaternion.LookRotation(forward, up);
            return visible;
        }

        public static float CameraFov(FilmTrackData track, int lf, float fallback = 60f)
        {
            if (track.fov == null || track.fov.Count == 0) return fallback;
            int i = FilmEvents.LastAtOrBefore(track.fov, lf, e => e.frame);
            return i < 0 ? track.fov[0].value : track.fov[i].value;
        }
    }

    public sealed class FilmPlayback
    {
        private readonly MaterialPropertyBlock eyeBlock = new MaterialPropertyBlock();
        private sealed class ClipBinding
        {
            public FilmRecordingClip clip;
            public FilmLoadedRecording loaded;
            public readonly Dictionary<int, FilmPuppet> puppets = new Dictionary<int, FilmPuppet>();
        }

        private sealed class PuppetBinding
        {
            public FilmPuppetData data;
            public FilmPuppet puppet;
            public Vector3[] fromPos;
            public Quaternion[] fromRot;
            public Vector3[] fromScale;
            public bool tinted;
        }

        private readonly FilmLibrary library;
        private readonly Dictionary<string, ClipBinding> clips = new Dictionary<string, ClipBinding>();
        private readonly Dictionary<string, PuppetBinding> puppets = new Dictionary<string, PuppetBinding>();
        private readonly Dictionary<(string, int, int), FilmBoneChannel> boneLookup = new Dictionary<(string, int, int), FilmBoneChannel>();
        private readonly List<string> stale = new List<string>();
        private GameObject root;
        private float lastTime = float.NaN;

        public Transform Root
        {
            get
            {
                if (root == null)
                {
                    root = new GameObject("GPhys Filmmaker Puppets") { hideFlags = HideFlags.DontSave };
                    if (Application.isPlaying) Object.DontDestroyOnLoad(root);
                }
                return root.transform;
            }
        }

        public int PuppetCount
        {
            get
            {
                int n = puppets.Count;
                foreach (var binding in clips.Values) n += binding.puppets.Count;
                return n;
            }
        }

        public int VisiblePuppetCount
        {
            get
            {
                int n = 0;
                foreach (var binding in clips.Values)
                    foreach (var puppet in binding.puppets.Values)
                        if (puppet.visible) n++;
                foreach (var binding in puppets.Values)
                    if (binding.puppet != null && binding.puppet.visible) n++;
                return n;
            }
        }

        public FilmPlayback(FilmLibrary library)
        {
            this.library = library;
        }

        public IFilmHost Host { get; set; }

        public void Sync(FilmProject project)
        {
            stale.Clear();
            foreach (var pair in clips)
            {
                var clip = project.FindClip(pair.Key);
                if (clip == null || clip.recordingId != pair.Value.loaded?.recording.id || library.Get(clip.recordingId) != pair.Value.loaded) stale.Add(pair.Key);
            }
            foreach (string id in stale) RemoveClip(id);

            foreach (var clip in project.clips)
            {
                if (clips.ContainsKey(clip.id)) { clips[clip.id].clip = clip; continue; }
                var loaded = library.Get(clip.recordingId);
                if (loaded == null) continue;
                var binding = new ClipBinding { clip = clip, loaded = loaded };
                foreach (var track in loaded.recording.tracks)
                {
                    if (track.kind == FilmTrackKind.Camera) continue;
                    if (!loaded.templates.TryGetValue(track.id, out var template) || template == null) continue;
                    var puppet = FilmPuppet.Create(template, track, Root, clip.id);
                    puppet.root.SetActive(false);
                    puppet.visible = false;
                    binding.puppets[track.id] = puppet;
                }
                clips[clip.id] = binding;
            }

            stale.Clear();
            foreach (var pair in puppets)
                if (project.FindPuppet(pair.Key) == null || pair.Value.puppet == null || pair.Value.puppet.root == null) stale.Add(pair.Key);
            foreach (string id in stale)
            {
                puppets[id].puppet?.Destroy();
                puppets.Remove(id);
            }
            foreach (var data in project.puppets)
            {
                if (puppets.TryGetValue(data.id, out var existing)) { existing.data = data; continue; }
                var template = library.GetPuppetTemplate(data.id);
                if (template == null) continue;
                var puppet = FilmPuppet.Create(template, null, Root, data.id);
                for (int i = 0; i < puppet.nodes.Length; i++)
                {
                    var t = puppet.nodes[i];
                    if (t == null) continue;
                    puppet.basePos[i] = t.localPosition;
                    puppet.baseRot[i] = t.localRotation;
                    puppet.baseScale[i] = t.localScale;
                }
                try { Host?.PreparePuppet(data, puppet.root); }
                catch (Exception e) { Log.Warn("[GPhys Filmmaker] Could not prepare " + data.name + ": " + e.Message); }
                puppet.root.SetActive(false);
                puppet.visible = false;
                puppets[data.id] = new PuppetBinding { data = data, puppet = puppet };
            }
            lastTime = float.NaN;
        }

        private void RemoveClip(string id)
        {
            if (!clips.TryGetValue(id, out var binding)) return;
            foreach (var puppet in binding.puppets.Values) puppet.Destroy();
            clips.Remove(id);
        }

        public void Clear()
        {
            foreach (var binding in clips.Values)
                foreach (var puppet in binding.puppets.Values) puppet.Destroy();
            clips.Clear();
            foreach (var binding in puppets.Values) binding.puppet?.Destroy();
            puppets.Clear();
            lastTime = float.NaN;
        }

        public void Destroy()
        {
            Clear();
            if (root != null) FilmDefaultHost.DestroyObject(root);
            root = null;
        }

        public void SetAllVisible(bool visible)
        {
            if (root != null) root.SetActive(visible);
        }

        public void Evaluate(FilmProject project, float t)
        {
            boneLookup.Clear();
            foreach (var bone in project.bones) boneLookup[(bone.ownerId, bone.trackId, bone.node)] = bone;
            bool sequential = !float.IsNaN(lastTime) && t >= lastTime && t - lastTime < 0.5f;
            foreach (var binding in clips.Values) EvaluateClip(binding, t, sequential);
            foreach (var binding in puppets.Values) EvaluatePuppet(binding, t);
            lastTime = t;
        }

        private void EvaluateClip(ClipBinding binding, float movieTime, bool sequential)
        {
            var clip = binding.clip;
            var recording = binding.loaded.recording;
            float recTime = 0f;
            bool inClip = clip.visible && clip.ToRecordingTime(movieTime, recording.Duration, out recTime);
            foreach (var pair in binding.puppets)
            {
                var puppet = pair.Value;
                var track = puppet.track;
                if (!inClip || clip.hiddenTracks.Contains(track.id))
                {
                    puppet.SetVisible(false);
                    continue;
                }
                bool visible = FilmPose.TrackVisible(recording, track, recTime, out int lf0, out int lf1, out float alpha);
                puppet.SetVisible(visible);
                if (!visible) continue;
                PoseRecorded(puppet, binding.loaded, clip.id, recTime, movieTime, lf0, lf1, alpha, sequential);
            }
        }

        private void PoseRecorded(FilmPuppet puppet, FilmLoadedRecording loaded, string ownerId, float recTime, float movieTime,
            int lf0, int lf1, float alpha, bool sequential)
        {
            var track = puppet.track;
            var recording = loaded.recording;
            int count = Mathf.Min(track.nodes.Count, puppet.nodes.Length);
            for (int i = 0; i < count; i++)
            {
                var node = track.nodes[i];
                var t = puppet.nodes[i];
                if (t == null) continue;
                bool active = i == 0 || node.ActiveAt(lf0);
                if (puppet.nodeActive[i] != active)
                {
                    puppet.nodeActive[i] = active;
                    if (i > 0) t.gameObject.SetActive(active);
                }
                if (!active)
                {
                    i = Mathf.Max(i, node.subtreeEnd - 1);
                    continue;
                }
                FilmPose.Local(node, lf0, lf1, alpha, out var pos, out var rot, out var scale);
                if (boneLookup.TryGetValue((ownerId, track.id, i), out var layer)) ApplyLayer(layer, movieTime, ref pos, ref rot, ref scale);
                if (i == 0)
                {
                    t.SetPositionAndRotation(pos, rot);
                    t.localScale = scale;
                }
                else
                {
                    t.localPosition = pos;
                    t.localRotation = rot;
                    t.localScale = scale;
                }
            }

            for (int i = 0; i < puppet.renderers.Length; i++)
            {
                var r = puppet.renderers[i];
                if (r == null) continue;
                var record = track.renderers[i];
                bool enabled = FilmEvents.BoolAt(record.enabled, lf0, record.restEnabled);
                if (r.enabled != enabled) r.enabled = enabled;
                int materialIndex = record.materials != null && record.materials.Count > 0
                    ? FilmEvents.LastAtOrBefore(record.materials, lf0, e => e.frame) : -1;
                if (materialIndex + 1 != puppet.materialEventIndex[i])
                {
                    puppet.materialEventIndex[i] = materialIndex + 1;
                    ApplyPalette(r, recording, materialIndex < 0 ? record.restMaterials : record.materials[materialIndex].palette);
                }
                if (record.eyes != null)
                {
                    int eye = FilmEvents.LastAtOrBefore(record.eyes, lf0, e => e.frame);
                    if (eye >= 0) record.eyes[eye].Apply(r, eyeBlock);
                    else default(FilmEyeEvent).Apply(r, eyeBlock);
                }
                if (record.restBlendShapes != null && r is SkinnedMeshRenderer skinned)
                {
                    int n = Mathf.Min(record.restBlendShapes.Length, skinned.sharedMesh != null ? skinned.sharedMesh.blendShapeCount : 0);
                    var events = record.blendShapes;
                    int next = puppet.blendEventIndex[i] - 1;
                    if (next < 0 || (next > 0 && events[next - 1].frame > lf0))
                    {
                        for (int b = 0; b < n; b++) skinned.SetBlendShapeWeight(b, record.restBlendShapes[b]);
                        next = 0;
                    }
                    while (events != null && next < events.Count && events[next].frame <= lf0)
                    {
                        var change = events[next++];
                        if ((uint)change.index < (uint)n) skinned.SetBlendShapeWeight(change.index, change.weight);
                    }
                    puppet.blendEventIndex[i] = next + 1;
                }
            }

            if (puppet.surfacePlayback != null) foreach (var surface in puppet.surfacePlayback) surface?.Apply(lf0);

            for (int i = 0; i < puppet.lights.Length; i++)
            {
                var light = puppet.lights[i];
                if (light == null) continue;
                var e = track.lights[i].At(lf0);
                light.enabled = e.enabled;
                light.intensity = e.intensity;
                light.range = e.range;
                light.spotAngle = e.spotAngle;
                light.color = e.color;
            }

            for (int i = 0; i < puppet.lines.Length; i++)
            {
                var line = puppet.lines[i];
                if (line == null) continue;
                var record = track.lines[i];
                var points = record.restPoints;
                if (record.events != null && record.events.Count > 0)
                {
                    int index = FilmEvents.LastAtOrBefore(record.events, lf0, e => e.frame);
                    if (index >= 0) points = record.events[index].points;
                }
                if (line.positionCount != points.Length) line.positionCount = points.Length;
                line.SetPositions(points);
            }

            for (int i = 0; i < puppet.particles.Length; i++)
            {
                var ps = puppet.particles[i];
                var record = track.particles[i];
                if (ps == null || !record.topLevel) continue;
                SimulateParticles(puppet, i, ps, record, recording, track, lf0, recTime, sequential);
            }
        }

        private static void ApplyLayer(FilmBoneChannel layer, float t, ref Vector3 pos, ref Quaternion rot, ref Vector3 scale)
        {
            if (layer.additive)
            {
                pos += layer.position.Evaluate(t);
                rot = rot * layer.rotation.Evaluate(t);
                scale = Vector3.Scale(scale, layer.scale.Evaluate(t));
                return;
            }
            pos = layer.position.Evaluate(t);
            rot = layer.rotation.Evaluate(t);
            scale = layer.scale.Evaluate(t);
        }

        private static readonly List<Material> PaletteBuffer = new List<Material>();

        private static void ApplyPalette(Renderer renderer, FilmRecording recording, int[] palette)
        {
            if (palette == null || palette.Length == 0) return;
            PaletteBuffer.Clear();
            renderer.GetSharedMaterials(PaletteBuffer);
            bool changed = false;
            for (int i = 0; i < palette.Length && i < PaletteBuffer.Count; i++)
            {
                int index = palette[i];
                if (index < 0 || index >= recording.materials.Count) continue;
                var material = recording.materials[index];
                if (material == null || PaletteBuffer[i] == material) continue;
                PaletteBuffer[i] = material;
                changed = true;
            }
            if (changed) renderer.sharedMaterials = PaletteBuffer.ToArray();
        }

        private const float MaxParticleRestartSeconds = 30f;

        private static void SimulateParticles(FilmPuppet puppet, int i, ParticleSystem ps, FilmParticleRecord record, FilmRecording recording,
            FilmTrackData track, int lf0, float recTime, bool sequential)
        {
            int startFrame = -1, stopFrame = -1;
            var state = record.restState;
            if (record.events != null && record.events.Count > 0)
            {
                int index = FilmEvents.LastAtOrBefore(record.events, lf0, e => e.frame);
                if (index >= 0)
                {
                    state = record.events[index].state;
                    for (int j = index; j >= 0; j--)
                    {
                        var e = record.events[j];
                        if (e.state == FilmParticleState.StoppedEmitting && stopFrame < 0) stopFrame = e.frame;
                        if (e.state == FilmParticleState.Playing) { startFrame = e.frame; break; }
                        if (e.state == FilmParticleState.Stopped) break;
                    }
                }
            }
            if (state == FilmParticleState.Stopped || (startFrame < 0 && record.restState == FilmParticleState.Stopped))
            {
                if (puppet.particleSimTime[i] != -2f)
                {
                    ps.Simulate(0f, true, true, false);
                    ps.Clear(true);
                    puppet.particleSimTime[i] = -2f;
                }
                return;
            }
            if (startFrame < 0) startFrame = 0;
            float startTime = FrameTime(recording, track.startFrame + startFrame);
            float stopTime = stopFrame >= 0 ? FrameTime(recording, track.startFrame + stopFrame) : float.PositiveInfinity;
            float desired = Mathf.Max(0f, recTime - startTime);
            float current = puppet.particleSimTime[i];
            bool canStep = sequential && puppet.particleStartFrame[i] == startFrame && current >= 0f && desired >= current && desired - current < 0.5f;
            if (canStep)
            {
                float stopAt = stopTime - startTime;
                if (current < stopAt && desired >= stopAt)
                {
                    ps.Simulate(stopAt - current, true, false, false);
                    ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                    ps.Simulate(desired - stopAt, true, false, false);
                }
                else if (desired > current)
                {
                    ps.Simulate(desired - current, true, false, false);
                }
            }
            else
            {
                float span = Mathf.Min(desired, MaxParticleRestartSeconds);
                float stopAt = stopTime - startTime - (desired - span);
                if (stopAt < span)
                {
                    ps.Simulate(Mathf.Max(0f, stopAt), true, true, false);
                    ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                    ps.Simulate(span - Mathf.Max(0f, stopAt), true, false, false);
                }
                else
                {
                    ps.Simulate(span, true, true, false);
                }
            }
            puppet.particleStartFrame[i] = startFrame;
            puppet.particleSimTime[i] = desired;
        }

        private static float FrameTime(FilmRecording recording, int frame)
        {
            if (recording.frameTimes.Count == 0) return 0f;
            return recording.frameTimes[Mathf.Clamp(frame, 0, recording.frameTimes.Count - 1)];
        }

        private void EvaluatePuppet(PuppetBinding binding, float t)
        {
            var data = binding.data;
            var puppet = binding.puppet;
            if (puppet == null || puppet.root == null) return;
            bool visible = data.visible && t >= data.visibleFrom && (data.visibleTo < 0f || t <= data.visibleTo);
            puppet.SetVisible(visible);
            if (!visible) return;
            var rootT = puppet.root.transform;
            int count = puppet.nodes.Length;

            ResetToBase(puppet);
            if (FilmMotionLibrary.Active(data, t, out var current, out var previous))
            {
                var target = FilmMotionLibrary.Target(puppet.root, data.sourceKey);
                float from = 0f;
                if (previous != null)
                {
                    EnsureBuffers(binding, count);
                    Sample(data, previous, target, t);
                    for (int i = 1; i < count; i++)
                    {
                        var node = puppet.nodes[i];
                        if (node == null) continue;
                        binding.fromPos[i] = node.localPosition;
                        binding.fromRot[i] = node.localRotation;
                        binding.fromScale[i] = node.localScale;
                    }
                    from = Mathf.Clamp01(previous.weight);
                    ResetToBase(puppet);
                }
                Sample(data, current, target, t);
                float w = Mathf.Clamp01(current.weight) * (current.blendIn > 0f ? Mathf.Clamp01((t - current.start) / current.blendIn) : 1f);
                for (int i = 1; i < count; i++)
                {
                    var node = puppet.nodes[i];
                    if (node == null) continue;
                    var basePos = puppet.basePos[i];
                    var baseRot = puppet.baseRot[i];
                    var baseScale = puppet.baseScale[i];
                    if (previous != null)
                    {
                        basePos = Vector3.Lerp(basePos, binding.fromPos[i], from);
                        baseRot = Quaternion.Slerp(baseRot, binding.fromRot[i], from);
                        baseScale = Vector3.Lerp(baseScale, binding.fromScale[i], from);
                    }
                    if (w < 1f)
                    {
                        node.localPosition = Vector3.Lerp(basePos, node.localPosition, w);
                        node.localRotation = Quaternion.Slerp(baseRot, node.localRotation, w);
                        node.localScale = Vector3.Lerp(baseScale, node.localScale, w);
                    }
                }
            }

            rootT.SetPositionAndRotation(data.rootPosition.Evaluate(t), data.rootRotation.Evaluate(t));
            rootT.localScale = Vector3.one * Mathf.Max(0.001f, data.rootScale.Evaluate(t));
            for (int i = 1; i < count; i++)
            {
                var node = puppet.nodes[i];
                if (node == null || !boneLookup.TryGetValue((data.id, -1, i), out var layer)) continue;
                var pos = node.localPosition;
                var rot = node.localRotation;
                var scale = node.localScale;
                ApplyLayer(layer, t, ref pos, ref rot, ref scale);
                node.localPosition = pos;
                node.localRotation = rot;
                node.localScale = scale;
            }
            ApplyTint(binding, data.tint != null ? data.tint.Evaluate(t) : Color.white);
            if (Host != null)
            {
                try { Host.PosePuppet(data, puppet.root, t); }
                catch (Exception e)
                {
                    if (!poseWarned) Log.Warn("[GPhys Filmmaker] Posing " + data.name + " failed: " + e.Message);
                    poseWarned = true;
                }
            }
        }

        private bool poseWarned;

        private static void ResetToBase(FilmPuppet puppet)
        {
            for (int i = 1; i < puppet.nodes.Length; i++)
            {
                var node = puppet.nodes[i];
                if (node == null) continue;
                node.localPosition = puppet.basePos[i];
                node.localRotation = puppet.baseRot[i];
                node.localScale = puppet.baseScale[i];
            }
        }

        private static void EnsureBuffers(PuppetBinding binding, int count)
        {
            if (binding.fromPos != null && binding.fromPos.Length == count) return;
            binding.fromPos = new Vector3[count];
            binding.fromRot = new Quaternion[count];
            binding.fromScale = new Vector3[count];
        }

        private static void Sample(FilmPuppetData data, FilmMotionClip motion, GameObject target, float t)
        {
            var clip = FilmMotionLibrary.Find(data.sourceKey, motion.clipName);
            if (clip == null || target == null) return;
            clip.SampleAnimation(target, motion.ClipTime(t, clip.length));
        }

        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static MaterialPropertyBlock tintBlock;

        private static void ApplyTint(PuppetBinding binding, Color tint)
        {
            bool white = Mathf.Approximately(tint.r, 1f) && Mathf.Approximately(tint.g, 1f) && Mathf.Approximately(tint.b, 1f) && Mathf.Approximately(tint.a, 1f);
            if (white && !binding.tinted) return;
            tintBlock ??= new MaterialPropertyBlock();
            foreach (var r in binding.puppet.renderers)
            {
                if (r == null) continue;
                if (white)
                {
                    r.SetPropertyBlock(null);
                    continue;
                }
                var material = r.sharedMaterial;
                Color own = Color.white;
                if (material != null)
                {
                    if (material.HasProperty(BaseColorId)) own = material.GetColor(BaseColorId);
                    else if (material.HasProperty(ColorId)) own = material.GetColor(ColorId);
                }
                tintBlock.Clear();
                tintBlock.SetColor(BaseColorId, own * tint);
                tintBlock.SetColor(ColorId, own * tint);
                r.SetPropertyBlock(tintBlock);
            }
            binding.tinted = !white;
        }

        public bool TryGetTint(string puppetId, out Color tint)
        {
            tint = Color.white;
            if (!puppets.TryGetValue(puppetId, out var binding) || binding.puppet == null) return false;
            foreach (var r in binding.puppet.renderers)
            {
                if (r == null || !r.HasPropertyBlock()) continue;
                var block = new MaterialPropertyBlock();
                r.GetPropertyBlock(block);
                tint = block.GetColor(BaseColorId);
                return true;
            }
            return binding.tinted;
        }

        public FilmPuppet FindPuppet(string ownerId, int trackId)
        {
            if (clips.TryGetValue(ownerId, out var binding))
                return binding.puppets.TryGetValue(trackId, out var puppet) ? puppet : null;
            if (puppets.TryGetValue(ownerId, out var custom)) return custom.puppet;
            return null;
        }

        public IEnumerable<FilmPuppet> AllPuppets()
        {
            foreach (var binding in clips.Values)
                foreach (var puppet in binding.puppets.Values) yield return puppet;
            foreach (var binding in puppets.Values)
                if (binding.puppet != null) yield return binding.puppet;
        }

        public bool TryGetAttachment(FilmProject project, FilmAttachment attach, float movieTime, out Vector3 pos, out Quaternion rot)
        {
            pos = Vector3.zero;
            rot = Quaternion.identity;
            if (attach == null || !attach.IsSet) return false;
            var puppet = FindPuppet(attach.ownerId, attach.trackId);
            if (puppet != null && puppet.root != null)
            {
                int node = Mathf.Clamp(attach.node, 0, puppet.nodes.Length - 1);
                var t = puppet.nodes.Length > 0 ? puppet.nodes[node] : null;
                if (t == null) return false;
                pos = t.position;
                rot = t.rotation;
                return puppet.visible;
            }
            var clip = project.FindClip(attach.ownerId);
            var loaded = clip == null ? null : library.Get(clip.recordingId);
            var track = loaded?.recording.FindTrack(attach.trackId);
            if (track == null) return false;
            clip.ToRecordingTime(movieTime, loaded.recording.Duration, out float recTime);
            return FilmPose.World(loaded.recording, track, Mathf.Max(0, attach.node), recTime, out pos, out rot);
        }

        public bool TryGetRecordedFov(FilmProject project, FilmAttachment attach, float movieTime, out float fov)
        {
            fov = 60f;
            var clip = attach != null && attach.IsSet ? project.FindClip(attach.ownerId) : null;
            var loaded = clip == null ? null : library.Get(clip.recordingId);
            var track = loaded?.recording.FindTrack(attach.trackId);
            if (track == null || track.kind != FilmTrackKind.Camera) return false;
            clip.ToRecordingTime(movieTime, loaded.recording.Duration, out float recTime);
            FilmPose.TrackVisible(loaded.recording, track, recTime, out int lf0, out _, out _);
            fov = FilmPose.CameraFov(track, lf0);
            return true;
        }
    }

    public sealed class FilmClipCapture : MonoBehaviour
    {
        public string Name { get; private set; }
        public float Length { get; private set; }
        public float Progress => Length <= 0f || rate <= 0 || channels <= 0 ? 0f : Mathf.Clamp01(written / (float)channels / rate / Length);

        private AudioSource source;
        private FilmWavWriter writer;
        private string path;
        private Action<bool> done;
        private readonly object gate = new object();
        private readonly List<float> pending = new List<float>();
        private float[] drain = new float[0];
        private int channels;
        private int rate;
        private long written;
        private float startedAt;
        private bool finished;

        public static FilmClipCapture Start(MonoBehaviour owner, AudioClip clip, string name, string path, Action<bool> done)
        {
            var go = new GameObject("Filmmaker sound import") { hideFlags = HideFlags.HideAndDontSave };
            if (Application.isPlaying) DontDestroyOnLoad(go);
            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.clip = clip;
            source.loop = false;
            source.spatialBlend = 0f;
            source.volume = 1f;
            source.pitch = 1f;
            source.priority = 0;
            source.bypassEffects = false;
            source.bypassListenerEffects = true;
            source.bypassReverbZones = true;
            source.ignoreListenerPause = true;
            source.ignoreListenerVolume = true;
            var capture = go.AddComponent<FilmClipCapture>();
            capture.source = source;
            capture.Name = name;
            capture.Length = clip.length;
            capture.path = path;
            capture.done = done;
            capture.rate = AudioSettings.outputSampleRate;
            capture.startedAt = Time.unscaledTime;
            source.Play();
            return capture;
        }

        private void OnAudioFilterRead(float[] data, int channelCount)
        {
            lock (gate)
            {
                if (channels == 0) channels = channelCount;
                pending.AddRange(data);
            }
            Array.Clear(data, 0, data.Length);
        }

        private void Update()
        {
            if (finished) return;
            Drain();
            bool ended = source == null || !source.isPlaying && Time.unscaledTime - startedAt > 0.25f;
            bool timedOut = Time.unscaledTime - startedAt > Length * 1.5f + 10f;
            if (ended || timedOut) Finish(written > 0 && !timedOut);
        }

        private void Drain()
        {
            int count;
            lock (gate)
            {
                count = pending.Count;
                if (count == 0) return;
                if (drain.Length < count) drain = new float[count];
                pending.CopyTo(0, drain, 0, count);
                pending.Clear();
            }
            if (writer == null) writer = new FilmWavWriter(path, rate, Mathf.Max(1, channels));
            writer.Write(drain, count);
            written += count;
        }

        public void Cancel()
        {
            if (finished) return;
            finished = true;
            writer?.Dispose();
            writer = null;
            try { if (System.IO.File.Exists(path)) System.IO.File.Delete(path); }
            catch (Exception swallowed) { Log.Chatty($"FilmClipCapture.Cancel shrugged off {swallowed.GetType().Name}: {swallowed.Message}"); }
            Destroy(gameObject);
            done?.Invoke(false);
        }

        private void Finish(bool ok)
        {
            finished = true;
            if (source != null) source.Stop();
            Drain();
            writer?.Dispose();
            writer = null;
            Destroy(gameObject);
            done?.Invoke(ok);
        }

        private void OnDestroy()
        {
            if (finished) return;
            finished = true;
            writer?.Dispose();
            done?.Invoke(false);
        }
    }

    public delegate bool FilmAudioBinder(Transform transform, out int track, out int node);

    public sealed class FilmAudioRecorder
    {
        public static FilmAudioRecorder Current { get; private set; }

        private const float MaxEmbeddedClipSeconds = 240f;
        private const long MaxEmbeddedSamples = 64L * 1024 * 1024;

        private sealed class SourceState
        {
            public bool playing;
            public AudioClip clip;
            public float time;
            public FilmAudioEvent ev;
            public double patchedAt = double.NegativeInfinity;
            public double oneShotUntil = double.NegativeInfinity;
            public int lastPatchFrame = -1;
            public AudioClip lastPatchClip;
            public bool lastPatchOneShot;
        }

        private readonly FilmRecording recording;
        private readonly FilmAudioBinder binder;
        private readonly Func<Transform, bool> excluded;
        private readonly Func<double> clock;
        private readonly Dictionary<AudioSource, SourceState> sources = new Dictionary<AudioSource, SourceState>();
        private readonly Dictionary<AudioClip, FilmAudioClipInfo> clipInfos = new Dictionary<AudioClip, FilmAudioClipInfo>();
        private readonly List<AudioSource> removed = new List<AudioSource>();
        private double start;
        private double lastRescan = double.NegativeInfinity;

        public int EventCount => recording.audioEvents.Count;

        public Func<AudioSource, bool> IsVoice;

        public FilmAudioRecorder(FilmRecording recording, FilmAudioBinder binder, Func<Transform, bool> excluded, Func<double> clock)
        {
            this.recording = recording;
            this.binder = binder;
            this.excluded = excluded;
            this.clock = clock ?? (() => Time.realtimeSinceStartupAsDouble);
        }

        public void Begin(double now)
        {
            start = now;
            Current = this;
            Rescan(now, true);
        }

        public static int IdleSlice = 96;
        private int idleCursor;

        public void Poll(double now)
        {
            double rescan = FilmAudioPatches.Applied ? 1.5 : 0.5;
            if (now - lastRescan > rescan) Rescan(now, false);
            removed.Clear();
            int count = sources.Count;
            int from = count == 0 ? 0 : idleCursor % count;
            int index = 0;
            foreach (var pair in sources)
            {
                var source = pair.Key;
                var state = pair.Value;
                int offset = index - from;
                if (offset < 0) offset += count;
                index++;
                if (!state.playing && now - state.patchedAt > 0.5 && offset >= IdleSlice) continue;
                if (source == null)
                {
                    if (state.ev != null && state.ev.loop && state.ev.stopTime < 0f) state.ev.stopTime = (float)(now - start);
                    removed.Add(source);
                    continue;
                }
                Observe(source, state, now, false);
            }
            idleCursor = count == 0 ? 0 : (from + IdleSlice) % count;
            foreach (var source in removed) sources.Remove(source);
        }

        public void End(double now)
        {
            if (Current == this) Current = null;
            foreach (var pair in sources)
            {
                var ev = pair.Value.ev;
                if (ev != null && pair.Value.playing && ev.stopTime < 0f && (ev.loop || pair.Key == null || pair.Key.isPlaying))
                    ev.stopTime = (float)(now - start);
            }
            sources.Clear();
            foreach (var pair in clipInfos) TryReadSamples(pair.Key, pair.Value);
        }

        private void Rescan(double now, bool initial)
        {
            lastRescan = now;
            foreach (var source in Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None))
            {
                if (sources.ContainsKey(source) || excluded(source.transform) || (IsVoice != null && IsVoice(source))) continue;
                var state = new SourceState();
                sources[source] = state;
                Observe(source, state, now, initial);
            }
        }

        private void Observe(AudioSource source, SourceState state, double now, bool initial)
        {
            bool playing = source.isPlaying;
            var clip = source.clip;
            float time = clip != null ? source.time : 0f;
            bool restarted = playing && state.playing && clip == state.clip && !source.loop && time + 0.1f < state.time;
            if (playing && (!state.playing || clip != state.clip || restarted))
            {
                bool justPatched = now - state.patchedAt < 0.3;
                bool oneShotNoise = time < 0.001f && now < state.oneShotUntil && clip == state.clip;
                if (clip != null && !justPatched && !oneShotNoise)
                {
                    float pitch = Mathf.Max(0.01f, Mathf.Abs(source.pitch));
                    float startAt = (float)(now - start) - time / pitch;
                    float offset = 0f;
                    if (startAt < 0f)
                    {
                        offset = -startAt * pitch;
                        startAt = 0f;
                    }
                    state.ev = AddEvent(source, clip, startAt, offset, 1f, false);
                }
            }
            else if (!playing && state.playing && state.ev != null && state.ev.stopTime < 0f)
            {
                state.ev.stopTime = (float)(now - start);
            }
            state.playing = playing;
            state.clip = clip;
            state.time = time;
        }

        public void OnPlay(AudioSource source, AudioClip clip, bool oneShot, float volumeScale, double delay = 0)
        {
            if (source == null || clip == null || excluded(source.transform) || (IsVoice != null && IsVoice(source))) return;
            double now = clock();
            if (!sources.TryGetValue(source, out var state))
            {
                state = new SourceState();
                sources[source] = state;
            }
            int frame = Time.frameCount;
            if (state.lastPatchFrame == frame && state.lastPatchClip == clip && state.lastPatchOneShot == oneShot) return;
            state.lastPatchFrame = frame;
            state.lastPatchClip = clip;
            state.lastPatchOneShot = oneShot;
            float t = (float)(now - start + delay);
            if (t < 0f) t = 0f;
            var ev = AddEvent(source, clip, t, 0f, volumeScale, oneShot);
            state.patchedAt = now;
            if (oneShot)
            {
                state.oneShotUntil = now + clip.length / Mathf.Max(0.01f, Mathf.Abs(source.pitch));
            }
            else
            {
                state.ev = ev;
                state.playing = true;
                state.clip = clip;
                state.time = 0f;
            }
        }

        private FilmAudioEvent AddEvent(AudioSource source, AudioClip clip, float time, float offset, float volumeScale, bool oneShot)
        {
            var info = InfoFor(clip);
            var ev = new FilmAudioEvent
            {
                time = time,
                clip = info.key,
                clipOffset = offset,
                volume = source.volume * volumeScale,
                pitch = source.pitch,
                spatialBlend = source.spatialBlend,
                panStereo = source.panStereo,
                minDistance = source.minDistance,
                maxDistance = source.maxDistance,
                rolloff = source.rolloffMode,
                loop = !oneShot && source.loop,
                position = source.transform.position
            };
            if (binder != null && binder(source.transform, out int track, out int node))
            {
                ev.track = track;
                ev.node = node;
            }
            recording.audioEvents.Add(ev);
            return ev;
        }

        private FilmAudioClipInfo InfoFor(AudioClip clip)
        {
            if (clipInfos.TryGetValue(clip, out var info)) return info;
            string key = FilmAudioClipInfo.KeyFor(clip);
            info = recording.FindClip(key);
            if (info == null)
            {
                info = new FilmAudioClipInfo { key = key, name = clip.name, frequency = clip.frequency, channels = clip.channels, samples = clip.samples, clip = clip };
                recording.audioClips.Add(info);
            }
            info.clip = clip;
            clipInfos[clip] = info;
            return info;
        }

        public static bool TryReadSamples(AudioClip clip, FilmAudioClipInfo info)
        {
            if (info.data != null) return true;
            if (clip == null || clip.length > MaxEmbeddedClipSeconds || (long)clip.samples * clip.channels > MaxEmbeddedSamples) return false;
            if (clip.loadType != AudioClipLoadType.DecompressOnLoad) return false;
            if (clip.loadState != AudioDataLoadState.Loaded && !clip.LoadAudioData()) return false;
            if (clip.loadState != AudioDataLoadState.Loaded) return false;
            try
            {
                var data = new float[clip.samples * clip.channels];
                if (!clip.GetData(data, 0)) return false;
                info.data = data;
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }
    }

    public sealed class FilmListenerCapture : MonoBehaviour
    {
        private readonly ConcurrentQueue<float[]> pending = new ConcurrentQueue<float[]>();
        private FilmWavWriter writer;
        private volatile bool capturing;
        private int channels;

        public int SampleRate { get; private set; }
        public string Path { get; private set; }
        public long FramesWritten => writer?.Frames ?? 0;

        public static FilmListenerCapture Attach(AudioListener listener, string path)
        {
            if (listener == null) return null;
            var capture = listener.gameObject.AddComponent<FilmListenerCapture>();
            capture.Begin(path);
            return capture;
        }

        private void Begin(string path)
        {
            Path = path;
            SampleRate = AudioSettings.outputSampleRate;
            channels = AudioSettings.speakerMode == AudioSpeakerMode.Mono ? 1 : 2;
            writer = new FilmWavWriter(path, SampleRate, 2);
            capturing = true;
        }

        private void OnAudioFilterRead(float[] data, int channelCount)
        {
            if (!capturing) return;
            int frames = data.Length / channelCount;
            var copy = new float[frames * 2];
            for (int f = 0; f < frames; f++)
            {
                float l = data[f * channelCount];
                float r = channelCount > 1 ? data[f * channelCount + 1] : l;
                copy[f * 2] = l;
                copy[f * 2 + 1] = r;
            }
            pending.Enqueue(copy);
        }

        private void Update() => Flush();

        public void Flush()
        {
            if (writer == null) return;
            while (pending.TryDequeue(out var block)) writer.Write(block, block.Length);
        }

        public string Stop()
        {
            capturing = false;
            Flush();
            writer?.Dispose();
            writer = null;
            Destroy(this);
            return Path;
        }

        private void OnDestroy()
        {
            capturing = false;
            writer?.Dispose();
            writer = null;
        }
    }

    public sealed class FilmWavWriter : IDisposable
    {
        private readonly FileStream stream;
        private readonly BinaryWriter writer;
        private readonly int channels;
        private byte[] scratch = new byte[8192];

        public long Frames { get; private set; }
        public int SampleRate { get; }

        public FilmWavWriter(string path, int sampleRate, int channels)
        {
            string directory = System.IO.Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
            SampleRate = sampleRate;
            this.channels = channels;
            stream = new FileStream(path, FileMode.Create, FileAccess.ReadWrite, FileShare.Read);
            writer = new BinaryWriter(stream);
            writer.Write(Encoding.ASCII.GetBytes("RIFF"));
            writer.Write(0);
            writer.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
            writer.Write(16);
            writer.Write((short)1);
            writer.Write((short)channels);
            writer.Write(sampleRate);
            writer.Write(sampleRate * channels * 2);
            writer.Write((short)(channels * 2));
            writer.Write((short)16);
            writer.Write(Encoding.ASCII.GetBytes("data"));
            writer.Write(0);
        }

        public void Write(float[] interleaved, int count)
        {
            if (scratch.Length < count * 2) scratch = new byte[count * 2];
            for (int i = 0; i < count; i++)
            {
                float v = interleaved[i];
                if (float.IsNaN(v)) v = 0f;
                short s = (short)Mathf.Clamp(Mathf.RoundToInt(v * 32767f), -32768, 32767);
                scratch[i * 2] = (byte)s;
                scratch[i * 2 + 1] = (byte)(s >> 8);
            }
            writer.Write(scratch, 0, count * 2);
            Frames += count / channels;
        }

        public void Dispose()
        {
            if (!stream.CanWrite) return;
            writer.Flush();
            long dataBytes = stream.Length - 44;
            stream.Position = 4;
            writer.Write((int)Math.Min(int.MaxValue, dataBytes + 36));
            stream.Position = 40;
            writer.Write((int)Math.Min(int.MaxValue, dataBytes));
            writer.Flush();
            stream.Dispose();
        }
    }

    public sealed class FilmWavData
    {
        public int sampleRate;
        public int channels;
        public float[] samples = Array.Empty<float>();
        public int Frames => channels <= 0 ? 0 : samples.Length / channels;
        public float Length => sampleRate <= 0 ? 0f : Frames / (float)sampleRate;

        public static FilmWavData Load(string path)
        {
            using var stream = File.OpenRead(path);
            using var r = new BinaryReader(stream);
            if (Encoding.ASCII.GetString(r.ReadBytes(4)) != "RIFF") throw new InvalidDataException("Not a WAV file.");
            r.ReadInt32();
            if (Encoding.ASCII.GetString(r.ReadBytes(4)) != "WAVE") throw new InvalidDataException("Not a WAV file.");
            int format = 0, channels = 0, rate = 0, bits = 0;
            while (stream.Position + 8 <= stream.Length)
            {
                string id = Encoding.ASCII.GetString(r.ReadBytes(4));
                long size = r.ReadUInt32();
                long next = stream.Position + size + (size & 1);
                if (id == "fmt ")
                {
                    format = r.ReadInt16();
                    channels = r.ReadInt16();
                    rate = r.ReadInt32();
                    r.ReadInt32();
                    r.ReadInt16();
                    bits = r.ReadInt16();
                    if (format == unchecked((short)0xFFFE) && size >= 40)
                    {
                        r.ReadInt16(); r.ReadInt16(); r.ReadInt32();
                        format = r.ReadInt16();
                    }
                }
                else if (id == "data")
                {
                    if (channels <= 0 || rate <= 0) throw new InvalidDataException("WAV data before format.");
                    if (size == 0 || size > stream.Length - stream.Position) size = stream.Length - stream.Position;
                    int bytesPer = bits / 8;
                    if (bytesPer <= 0) throw new InvalidDataException("Unsupported WAV bit depth.");
                    long count = size / bytesPer;
                    var data = new float[count];
                    var bytes = r.ReadBytes((int)(count * bytesPer));
                    for (long i = 0; i < count; i++)
                    {
                        int o = (int)(i * bytesPer);
                        if (format == 3 && bits == 32) data[i] = BitConverter.ToSingle(bytes, o);
                        else if (bits == 16) data[i] = (short)(bytes[o] | (bytes[o + 1] << 8)) / 32768f;
                        else if (bits == 24) data[i] = ((bytes[o] << 8 | bytes[o + 1] << 16 | bytes[o + 2] << 24) >> 8) / 8388608f;
                        else if (bits == 32) data[i] = BitConverter.ToInt32(bytes, o) / 2147483648f;
                        else if (bits == 8) data[i] = (bytes[o] - 128) / 128f;
                        else throw new InvalidDataException("Unsupported WAV bit depth " + bits);
                    }
                    return new FilmWavData { sampleRate = rate, channels = channels, samples = data };
                }
                stream.Position = Math.Min(stream.Length, next);
            }
            throw new InvalidDataException("WAV file has no data chunk.");
        }

        public AudioClip ToClip(string name)
        {
            var clip = AudioClip.Create(name, Math.Max(1, Frames), Math.Max(1, channels), Math.Max(1, sampleRate), false);
            if (samples.Length > 0) clip.SetData(samples, 0);
            return clip;
        }

        public float Sample(double seconds, int channel)
        {
            double position = seconds * sampleRate;
            if (position < 0) return 0f;
            long i = (long)position;
            if (i + 1 >= Frames) return 0f;
            float frac = (float)(position - i);
            int c = channels == 1 ? 0 : Math.Min(channel, channels - 1);
            float a = samples[i * channels + c], b = samples[(i + 1) * channels + c];
            return a + (b - a) * frac;
        }
    }

    public static class FilmAudioPatches
    {
        public const string HarmonyId = "gphys.filmmaker.audio";
        private static Harmony harmony;

        public static bool Applied { get; private set; }
        public static int PatchedMethods { get; private set; }

        public static void Apply()
        {
            if (Applied) return;
            Applied = true;
            try
            {
                harmony = new Harmony(HarmonyId);
            }
            catch (Exception e)
            {
                Log.Warn("[GPhys Filmmaker] Harmony unavailable, one-shot sounds will not be recorded: " + e.Message);
                return;
            }
            var type = typeof(AudioSource);
            TryPatch(type.GetMethod(nameof(AudioSource.Play), BindingFlags.Public | BindingFlags.Instance, null, Type.EmptyTypes, null), nameof(PlayPrefix));
            TryPatch(type.GetMethod(nameof(AudioSource.Play), BindingFlags.Public | BindingFlags.Instance, null, new[] { typeof(ulong) }, null), nameof(PlayPrefix));
            TryPatch(type.GetMethod(nameof(AudioSource.PlayDelayed), BindingFlags.Public | BindingFlags.Instance, null, new[] { typeof(float) }, null), nameof(PlayDelayedPrefix));
            TryPatch(type.GetMethod(nameof(AudioSource.PlayOneShot), BindingFlags.Public | BindingFlags.Instance, null, new[] { typeof(AudioClip) }, null), nameof(OneShotPrefix));
            TryPatch(type.GetMethod(nameof(AudioSource.PlayOneShot), BindingFlags.Public | BindingFlags.Instance, null, new[] { typeof(AudioClip), typeof(float) }, null), nameof(OneShotScaledPrefix));
        }

        public static void Remove()
        {
            if (harmony == null) return;
            harmony.UnpatchSelf();
            Applied = false;
            PatchedMethods = 0;
        }

        private static void TryPatch(MethodInfo target, string prefix)
        {
            if (target == null) return;
            if ((target.GetMethodImplementationFlags() & MethodImplAttributes.InternalCall) != 0) return;
            try
            {
                harmony.Patch(target, new HarmonyMethod(typeof(FilmAudioPatches).GetMethod(prefix, BindingFlags.NonPublic | BindingFlags.Static)));
                PatchedMethods++;
            }
            catch (Exception e)
            {
                Log.Warn($"[GPhys Filmmaker] Could not patch {target}: {e.Message}");
            }
        }

        private static void PlayPrefix(AudioSource __instance)
        {
            var recorder = FilmAudioRecorder.Current;
            if (recorder == null || __instance == null) return;
            try { recorder.OnPlay(__instance, __instance.clip, false, 1f); }
            catch (Exception swallowed) { Log.Chatty($"FilmAudioPatches.PlayPrefix shrugged off {swallowed.GetType().Name}: {swallowed.Message}"); }
        }

        private static void PlayDelayedPrefix(AudioSource __instance, float delay)
        {
            var recorder = FilmAudioRecorder.Current;
            if (recorder == null || __instance == null) return;
            try { recorder.OnPlay(__instance, __instance.clip, false, 1f, delay); }
            catch (Exception swallowed) { Log.Chatty($"FilmAudioPatches.PlayDelayedPrefix shrugged off {swallowed.GetType().Name}: {swallowed.Message}"); }
        }

        private static void OneShotPrefix(AudioSource __instance, AudioClip clip)
        {
            var recorder = FilmAudioRecorder.Current;
            if (recorder == null || __instance == null) return;
            try { recorder.OnPlay(__instance, clip, true, 1f); }
            catch (Exception swallowed) { Log.Chatty($"FilmAudioPatches.OneShotPrefix shrugged off {swallowed.GetType().Name}: {swallowed.Message}"); }
        }

        private static void OneShotScaledPrefix(AudioSource __instance, AudioClip clip, float volumeScale)
        {
            var recorder = FilmAudioRecorder.Current;
            if (recorder == null || __instance == null) return;
            try { recorder.OnPlay(__instance, clip, true, volumeScale); }
            catch (Exception swallowed) { Log.Chatty($"FilmAudioPatches.OneShotScaledPrefix shrugged off {swallowed.GetType().Name}: {swallowed.Message}"); }
        }
    }

    public sealed class FilmVoiceSource
    {
        public string id = "";
        public string label = "";
        public bool local;
        public AudioSource speaker;
        public Transform anchor;
        public IFilmMicrophone microphone;
        public AudioSource settingsFrom;
    }

    public interface IFilmMicrophone
    {
        bool Start(out int frequency, out string error);
        void Read(List<float> into);
        void Stop();
    }

    public sealed class FilmUnityMicrophone : IFilmMicrophone
    {
        private readonly string device;
        private readonly Func<bool> mayEnd;
        private AudioClip clip;
        private bool owned;
        private int lastPosition;
        private float[] buffer = new float[4096];

        public FilmUnityMicrophone(string device, AudioClip existing = null, Func<bool> mayEnd = null)
        {
            this.device = string.IsNullOrEmpty(device) ? null : device;
            clip = existing;
            this.mayEnd = mayEnd;
        }

        public bool Start(out int frequency, out string error)
        {
            frequency = 0;
            error = null;
            try
            {
                if (clip == null || !UnityEngine.Microphone.IsRecording(device))
                {
                    if (UnityEngine.Microphone.devices.Length == 0)
                    {
                        error = "No microphone found.";
                        return false;
                    }
                    UnityEngine.Microphone.GetDeviceCaps(device, out int min, out int max);
                    int rate = max == 0 ? 48000 : Mathf.Clamp(48000, Mathf.Max(1, min), max);
                    clip = UnityEngine.Microphone.Start(device, true, 2, rate);
                    if (clip == null)
                    {
                        error = "The microphone did not start.";
                        return false;
                    }
                    owned = true;
                }
                frequency = clip.frequency;
                lastPosition = UnityEngine.Microphone.GetPosition(device);
                return true;
            }
            catch (Exception e)
            {
                error = e.Message;
                return false;
            }
        }

        public void Read(List<float> into)
        {
            if (clip == null) return;
            int position = UnityEngine.Microphone.GetPosition(device);
            if (position == lastPosition || position < 0) return;
            int length = clip.samples;
            int frames = position > lastPosition ? position - lastPosition : length - lastPosition + position;
            int channels = Mathf.Max(1, clip.channels);
            if (buffer.Length != frames * channels) buffer = new float[frames * channels];
            var data = buffer;
            if (clip.GetData(data, lastPosition))
            {
                for (int f = 0; f < frames; f++)
                {
                    float sum = 0f;
                    for (int c = 0; c < channels; c++) sum += data[f * channels + c];
                    into.Add(sum / channels);
                }
            }
            lastPosition = position;
        }

        public void Stop()
        {
            if (owned)
            {
                try
                {
                    if (mayEnd == null || mayEnd()) UnityEngine.Microphone.End(device);
                }
                catch (Exception swallowed) { Log.Chatty($"FilmUnityMicrophone.Stop shrugged off {swallowed.GetType().Name}: {swallowed.Message}"); }
            }
            owned = false;
            clip = null;
        }
    }

    public sealed class FilmVoiceTap : MonoBehaviour
    {
        public readonly ConcurrentQueue<(double time, float[] mono)> Blocks = new ConcurrentQueue<(double, float[])>();
        public volatile bool On;

        private void OnAudioFilterRead(float[] data, int channels)
        {
            if (!On || channels <= 0) return;
            double time = AudioSettings.dspTime;
            int frames = data.Length / channels;
            var mono = new float[frames];
            for (int f = 0; f < frames; f++)
            {
                float sum = 0f;
                for (int c = 0; c < channels; c++) sum += data[f * channels + c];
                mono[f] = sum / channels;
            }
            Blocks.Enqueue((time, mono));
        }
    }

    public sealed class FilmVoiceCapture
    {
        public const string LocalPrefix = "voice:local:";
        public const float MinVoiceDistance = 4f, MaxVoiceDistance = 60f;
        public const string RemotePrefix = "voice:remote:";

        public static float SilenceSeconds = 1.2f;
        public static float SilencePeak = 0.004f;
        private const float PrerollSeconds = 0.25f;
        private const float TailSeconds = 0.3f;
        private const int BlockSamples = 256;

        private sealed class Segment
        {
            public double start;
            public readonly List<float> samples = new List<float>();
        }

        private sealed class Voice
        {
            public FilmVoiceSource source;
            public int frequency;
            public FilmVoiceTap tap;
            public bool tapAdded;
            public readonly List<Segment> done = new List<Segment>();
            public Segment open;
            public int quiet;
            public double nextTime = double.NaN;
            public readonly List<float> preroll = new List<float>();
            public readonly List<float> scratch = new List<float>();
            public double micTime;
            public bool failed;
            public float volume = 1f, spatialBlend = 1f, minDistance = MinVoiceDistance, maxDistance = MaxVoiceDistance;
            public AudioRolloffMode rolloff = AudioRolloffMode.Linear;
        }

        private readonly IFilmHost host;
        private readonly bool remote, microphone;
        private readonly Dictionary<string, Voice> voices = new Dictionary<string, Voice>();
        private readonly List<FilmVoiceSource> found = new List<FilmVoiceSource>();
        private double start, dspOffset, lastScan = double.NegativeInfinity;

        public string LastError { get; private set; }
        public int VoiceCount => voices.Count;

        public FilmVoiceCapture(IFilmHost host, bool remote, bool microphone)
        {
            this.host = host;
            this.remote = remote;
            this.microphone = microphone;
        }

        public static bool IsVoiceKey(string key) => key != null && key.StartsWith("voice:", StringComparison.Ordinal);
        public static bool IsLocalVoiceKey(string key) => key != null && key.StartsWith(LocalPrefix, StringComparison.Ordinal);

        public void Begin(double now)
        {
            start = now;
            dspOffset = now - AudioSettings.dspTime;
            Scan(now);
        }

        private void Scan(double now)
        {
            lastScan = now;
            found.Clear();
            try { host.CollectVoices(found); }
            catch (Exception e)
            {
                LastError = e.Message;
                return;
            }
            foreach (var source in found)
            {
                if (source == null || string.IsNullOrEmpty(source.id) || voices.ContainsKey(source.id)) continue;
                if (source.local ? !microphone || source.microphone == null : !remote || source.speaker == null) continue;
                var voice = new Voice { source = source };
                voices[source.id] = voice;
                CopySettings(voice, source.settingsFrom != null ? source.settingsFrom : source.speaker);
                if (source.local)
                {
                    if (!source.microphone.Start(out voice.frequency, out string error) || voice.frequency <= 0)
                    {
                        voice.failed = true;
                        LastError = "Microphone: " + error;
                        Log.Info("[GPhys Filmmaker] Not recording your voice: " + error);
                        continue;
                    }
                    voice.micTime = now;
                }
                else
                {
                    voice.frequency = AudioSettings.outputSampleRate;
                    voice.tap = source.speaker.GetComponent<FilmVoiceTap>();
                    if (voice.tap == null)
                    {
                        voice.tap = source.speaker.gameObject.AddComponent<FilmVoiceTap>();
                        voice.tapAdded = true;
                    }
                    while (voice.tap.Blocks.TryDequeue(out _)) { }
                    voice.tap.On = true;
                }
            }
        }

        private static void CopySettings(Voice voice, AudioSource from)
        {
            if (from == null) return;
            voice.volume = Mathf.Max(0.5f, from.volume);
            voice.spatialBlend = from.spatialBlend;
            voice.minDistance = Mathf.Max(MinVoiceDistance, from.minDistance);
            voice.maxDistance = Mathf.Max(MaxVoiceDistance, from.maxDistance);
            voice.rolloff = from.rolloffMode == AudioRolloffMode.Custom ? AudioRolloffMode.Linear : from.rolloffMode;
        }

        public void Poll(double now)
        {
            if (now - lastScan > 1.0) Scan(now);
            foreach (var voice in voices.Values)
            {
                if (voice.failed) continue;
                if (voice.source.local)
                {
                    voice.scratch.Clear();
                    try { voice.source.microphone.Read(voice.scratch); }
                    catch (Exception e)
                    {
                        voice.failed = true;
                        LastError = "Microphone: " + e.Message;
                        continue;
                    }
                    if (voice.scratch.Count == 0) continue;
                    Feed(voice, voice.micTime, voice.scratch, 0, voice.scratch.Count);
                    voice.micTime += voice.scratch.Count / (double)voice.frequency;
                    if (Math.Abs(voice.micTime - now) > 0.5) voice.micTime = now;
                }
                else
                {
                    if (voice.tap == null) continue;
                    bool muted = voice.source.speaker == null || voice.source.speaker.mute;
                    while (voice.tap.Blocks.TryDequeue(out var block))
                    {
                        if (muted) continue;
                        voice.scratch.Clear();
                        voice.scratch.AddRange(block.mono);
                        Feed(voice, block.time + dspOffset, voice.scratch, 0, voice.scratch.Count);
                    }
                }
            }
        }

        private void Feed(Voice voice, double time, List<float> samples, int offset, int count)
        {
            int rate = voice.frequency;
            if (voice.open != null && !double.IsNaN(voice.nextTime))
            {
                double gap = time - voice.nextTime;
                if (gap > SilenceSeconds) Close(voice);
                else if (gap * rate > 1.0)
                {
                    int pad = (int)(gap * rate);
                    for (int i = 0; i < pad; i++) voice.open.samples.Add(0f);
                    voice.quiet += pad;
                }
            }
            if (voice.open == null && !double.IsNaN(voice.nextTime) && time - voice.nextTime > 0.05) voice.preroll.Clear();
            int prerollMax = (int)(PrerollSeconds * rate);
            int silenceMax = (int)(SilenceSeconds * rate);
            for (int b = 0; b < count; b += BlockSamples)
            {
                int n = Math.Min(BlockSamples, count - b);
                float peak = 0f;
                for (int i = 0; i < n; i++)
                {
                    float v = Math.Abs(samples[offset + b + i]);
                    if (v > peak) peak = v;
                }
                bool loud = peak >= SilencePeak;
                if (voice.open == null)
                {
                    if (loud)
                    {
                        double blockTime = time + b / (double)rate;
                        voice.open = new Segment { start = blockTime - voice.preroll.Count / (double)rate };
                        voice.open.samples.AddRange(voice.preroll);
                        voice.preroll.Clear();
                        voice.quiet = 0;
                    }
                    else
                    {
                        for (int i = 0; i < n; i++) voice.preroll.Add(samples[offset + b + i]);
                        if (voice.preroll.Count > prerollMax) voice.preroll.RemoveRange(0, voice.preroll.Count - prerollMax);
                        continue;
                    }
                }
                for (int i = 0; i < n; i++) voice.open.samples.Add(samples[offset + b + i]);
                voice.quiet = loud ? 0 : voice.quiet + n;
                if (voice.quiet >= silenceMax) Close(voice);
            }
            voice.nextTime = time + count / (double)rate;
        }

        private static void Close(Voice voice)
        {
            var segment = voice.open;
            voice.open = null;
            if (segment == null) return;
            int tail = (int)(TailSeconds * voice.frequency);
            int trim = Math.Min(segment.samples.Count, Math.Max(0, voice.quiet - tail));
            if (trim > 0) segment.samples.RemoveRange(segment.samples.Count - trim, trim);
            voice.quiet = 0;
            if (segment.samples.Count > 0) voice.done.Add(segment);
        }

        public int End(double now, FilmRecording recording, FilmAudioBinder binder)
        {
            Poll(now);
            int added = 0;
            foreach (var voice in voices.Values)
            {
                Close(voice);
                Release(voice);
                int index = 0;
                foreach (var segment in voice.done)
                {
                    float[] data = segment.samples.ToArray();
                    double time = segment.start - start;
                    if (time < 0)
                    {
                        int skip = (int)Math.Min(data.Length, -time * voice.frequency);
                        if (skip >= data.Length) continue;
                        if (skip > 0) data = data.AsSpan(skip).ToArray();
                        time = 0;
                    }
                    string who = string.IsNullOrEmpty(voice.source.label) ? (voice.source.local ? "You" : "Player") : voice.source.label;
                    var info = new FilmAudioClipInfo
                    {
                        key = (voice.source.local ? LocalPrefix : RemotePrefix) + voice.source.id + ":" + index + "#" + Guid.NewGuid().ToString("N").Substring(0, 8),
                        name = who + " voice " + (index + 1),
                        frequency = voice.frequency,
                        channels = 1,
                        samples = data.Length,
                        data = data
                    };
                    recording.audioClips.Add(info);
                    var anchor = voice.source.anchor != null ? voice.source.anchor : voice.source.speaker != null ? voice.source.speaker.transform : null;
                    var ev = new FilmAudioEvent
                    {
                        time = (float)time,
                        clip = info.key,
                        volume = voice.volume,
                        pitch = 1f,
                        spatialBlend = voice.spatialBlend,
                        minDistance = voice.minDistance,
                        maxDistance = voice.maxDistance,
                        rolloff = voice.rolloff,
                        position = anchor != null ? anchor.position : Vector3.zero
                    };
                    if (anchor != null && binder != null && binder(anchor, out int track, out int node))
                    {
                        ev.track = track;
                        ev.node = node;
                    }
                    recording.audioEvents.Add(ev);
                    index++;
                    added++;
                }
            }
            recording.audioEvents.Sort((a, b) => a.time.CompareTo(b.time));
            voices.Clear();
            return added;
        }

        public void Cancel()
        {
            foreach (var voice in voices.Values) Release(voice);
            voices.Clear();
        }

        private static void Release(Voice voice)
        {
            if (voice.source.local)
            {
                if (!voice.failed)
                {
                    try { voice.source.microphone?.Stop(); }
                    catch (Exception swallowed) { Log.Chatty($"FilmVoiceCapture.Release shrugged off {swallowed.GetType().Name}: {swallowed.Message}"); }
                }
                voice.failed = true;
                return;
            }
            if (voice.tap == null) return;
            voice.tap.On = false;
            if (voice.tapAdded) Object.Destroy(voice.tap);
            voice.tap = null;
        }
    }

    public sealed class FilmRenderResult
    {
        public string path = "";
        public int frames;
        public int width;
        public int height;
        public float fps;
        public TimeSpan elapsed;
        public long bytes;
        public bool hasAudio;
        public RenderTexture thumbnail;

        public float Duration => fps > 0f ? frames / fps : 0f;
        public bool IsSequence => path.Contains("%0");
        public string Folder => Path.GetDirectoryName(path) ?? "";

        public void Release()
        {
            if (thumbnail != null)
            {
                thumbnail.Release();
                Object.Destroy(thumbnail);
                thumbnail = null;
            }
        }
    }

    public sealed class FilmVideoPreview : IDisposable
    {
        public enum PreviewState { Loading, Playing, Paused, Still, Failed }

        private readonly GameObject host;
        private readonly VideoPlayer player;
        private readonly Texture fallback;
        private Texture2D still;
        private bool prepared;
        private bool started;
        private bool wantPlaying = true;
        private float preparedAt;

        public PreviewState State { get; private set; } = PreviewState.Loading;
        public string Error { get; private set; } = "";
        public string Path { get; }
        public double Length { get; private set; }
        public bool Muted { get; private set; }
        public static float PrerollSeconds = 0.35f;

        public double Time => player != null && prepared ? player.time : 0d;
        public float Fraction => Length > 0 ? Mathf.Clamp01((float)(Time / Length)) : 0f;
        public bool CanPlay => player != null && (State == PreviewState.Playing || State == PreviewState.Paused);

        public Texture Texture
        {
            get
            {
                if ((State == PreviewState.Playing || State == PreviewState.Paused) && player != null && player.texture != null) return player.texture;
                return still != null ? still : fallback;
            }
        }

        public FilmVideoPreview(string path, Texture fallback)
        {
            Path = path ?? "";
            this.fallback = fallback;
            if (Path.Contains("%0"))
            {
                LoadSequenceStill();
                return;
            }
            if (!File.Exists(Path))
            {
                Fail("The movie file is missing.");
                return;
            }
            if (!FilmYouTube.IsUploadable(Path))
            {
                State = PreviewState.Still;
                return;
            }
            host = new GameObject("Filmmaker preview") { hideFlags = HideFlags.HideAndDontSave };
            if (Application.isPlaying) Object.DontDestroyOnLoad(host);
            player = host.AddComponent<VideoPlayer>();
            player.playOnAwake = false;
            player.source = VideoSource.Url;
            player.url = new Uri(System.IO.Path.GetFullPath(Path)).AbsoluteUri;
            player.renderMode = VideoRenderMode.APIOnly;
            player.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;
            player.waitForFirstFrame = true;
            player.skipOnDrop = true;
            player.isLooping = true;
            player.audioOutputMode = VideoAudioOutputMode.Direct;
            player.prepareCompleted += OnPrepared;
            player.errorReceived += OnError;
            player.Prepare();
        }

        private void OnPrepared(VideoPlayer source)
        {
            prepared = true;
            preparedAt = UnityEngine.Time.unscaledTime;
            Length = source.length;
            for (ushort i = 0; i < source.audioTrackCount; i++) source.SetDirectAudioMute(i, Muted);
            source.Pause();
        }

        private void OnError(VideoPlayer source, string message)
        {
            Fail("This movie can't be previewed here (" + message + "). Open it in a video player instead.");
        }

        private void Fail(string message)
        {
            Error = message;
            State = PreviewState.Failed;
            if (player != null) player.Stop();
        }

        public void Update()
        {
            if (player == null || State == PreviewState.Failed || !prepared) return;
            if (!started)
            {
                float waited = UnityEngine.Time.unscaledTime - preparedAt;
                if ((player.texture == null || waited < PrerollSeconds) && waited < 2f) return;
                started = true;
                if (wantPlaying) Play();
                else State = PreviewState.Paused;
            }
        }

        public void Play()
        {
            wantPlaying = true;
            if (!started || player == null || State == PreviewState.Failed) return;
            player.Play();
            State = PreviewState.Playing;
        }

        public void Pause()
        {
            wantPlaying = false;
            if (!started || player == null || State == PreviewState.Failed) return;
            player.Pause();
            State = PreviewState.Paused;
        }

        public void TogglePlay()
        {
            if (State == PreviewState.Playing || State == PreviewState.Loading && wantPlaying) Pause();
            else Play();
        }

        public void Seek(float fraction)
        {
            if (!prepared || player == null || Length <= 0) return;
            player.time = Mathf.Clamp01(fraction) * Length;
        }

        public void SetMuted(bool muted)
        {
            Muted = muted;
            if (player == null || !prepared) return;
            for (ushort i = 0; i < player.audioTrackCount; i++) player.SetDirectAudioMute(i, muted);
        }

        private void LoadSequenceStill()
        {
            State = PreviewState.Still;
            try
            {
                string first = string.Format(System.Globalization.CultureInfo.InvariantCulture,
                    Path.Replace("%05d", "{0:00000}").Replace("%04d", "{0:0000}"), 0);
                if (!File.Exists(first))
                    first = string.Format(System.Globalization.CultureInfo.InvariantCulture, Path.Replace("%05d", "{0:00000}").Replace("%04d", "{0:0000}"), 1);
                if (!File.Exists(first)) return;
                still = new Texture2D(2, 2, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
                if (!still.LoadImage(File.ReadAllBytes(first)))
                {
                    Object.Destroy(still);
                    still = null;
                }
            }
            catch (Exception) { still = null; }
        }

        public void Dispose()
        {
            if (player != null)
            {
                player.prepareCompleted -= OnPrepared;
                player.errorReceived -= OnError;
                player.Stop();
            }
            if (host != null) Object.Destroy(host);
            if (still != null) Object.Destroy(still);
            still = null;
        }
    }

    public static class FilmExportPresets
    {
        public const string Mp4H264 = "mp4-h264";
        public const string Mp4H265 = "mp4-h265";
        public const string WebmVp9 = "webm-vp9";
        public const string MovProRes = "mov-prores";
        public const string MkvLossless = "mkv-lossless";
        public const string Gif = "gif";
        public const string PngSequence = "png-sequence";

        public static readonly string[] All = { Mp4H264, Mp4H265, WebmVp9, MovProRes, MkvLossless, Gif, PngSequence };

        public static string Label(string preset)
        {
            switch (preset)
            {
                case Mp4H264: return "MP4 (H.264)";
                case Mp4H265: return "MP4 (H.265/HEVC)";
                case WebmVp9: return "WebM (VP9)";
                case MovProRes: return "MOV (ProRes 422 HQ)";
                case MkvLossless: return "MKV (FFV1 lossless)";
                case Gif: return "Animated GIF";
                case PngSequence: return "PNG image sequence";
                default: return preset;
            }
        }

        public static string Extension(string preset)
        {
            switch (preset)
            {
                case Mp4H265:
                case Mp4H264: return ".mp4";
                case WebmVp9: return ".webm";
                case MovProRes: return ".mov";
                case MkvLossless: return ".mkv";
                case Gif: return ".gif";
                default: return "";
            }
        }

        public static bool SupportsAudio(string preset) => preset != Gif && preset != PngSequence;
    }

    public static class FilmFfmpeg
    {
        private static readonly Dictionary<string, HashSet<string>> EncoderCache = new Dictionary<string, HashSet<string>>();
        public const string DownloadPage = "https://ffmpeg.org/download.html";

        private static string ExeName => Application.platform == RuntimePlatform.WindowsPlayer || Application.platform == RuntimePlatform.WindowsEditor ? "ffmpeg.exe" : "ffmpeg";

        public static string Find(string configured, string dataRoot, string pluginFolder = null)
        {
            var candidates = new List<string>();
            void AddDir(string dir)
            {
                if (string.IsNullOrEmpty(dir)) return;
                candidates.Add(Path.Combine(dir, ExeName));
                candidates.Add(Path.Combine(dir, "bin", ExeName));
            }
            if (!string.IsNullOrWhiteSpace(configured))
            {
                if (File.Exists(configured)) return configured;
                AddDir(configured);
            }
            if (!string.IsNullOrEmpty(dataRoot)) AddDir(Path.Combine(dataRoot, "ffmpeg"));
            AddDir(pluginFolder);
            if (!string.IsNullOrEmpty(pluginFolder)) AddDir(Path.Combine(pluginFolder, "ffmpeg"));
            string path = Environment.GetEnvironmentVariable("PATH") ?? "";
            foreach (string dir in path.Split(Path.PathSeparator))
            {
                if (string.IsNullOrWhiteSpace(dir)) continue;
                try { candidates.Add(Path.Combine(dir.Trim().Trim('"'), ExeName)); } catch (ArgumentException swallowed) { Log.Chatty($"FilmFfmpeg.Find shrugged off {swallowed.GetType().Name}: {swallowed.Message}"); }
            }
            string programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            if (!string.IsNullOrEmpty(programFiles)) AddDir(Path.Combine(programFiles, "ffmpeg"));
            AddDir(@"C:\ffmpeg");
            candidates.Add("/usr/bin/ffmpeg");
            candidates.Add("/usr/local/bin/ffmpeg");
            candidates.Add("/opt/homebrew/bin/ffmpeg");
            foreach (string candidate in candidates)
            {
                try { if (File.Exists(candidate)) return candidate; }
                catch (Exception swallowed) { Log.Chatty($"FilmFfmpeg.Find shrugged off {swallowed.GetType().Name}: {swallowed.Message}"); }
            }
            return null;
        }

        public static HashSet<string> Encoders(string ffmpeg)
        {
            if (string.IsNullOrEmpty(ffmpeg)) return new HashSet<string>();
            lock (EncoderCache)
            {
                if (EncoderCache.TryGetValue(ffmpeg, out var cached)) return cached;
            }
            var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                string output = Run(ffmpeg, "-hide_banner -encoders", 15000);
                foreach (string line in output.Split('\n'))
                {
                    var trimmed = line.Trim();
                    if (trimmed.Length < 8 || trimmed[0] == '-' || !"VAS".Contains(trimmed[0])) continue;
                    var parts = trimmed.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    if (parts.Length >= 2 && parts[0].Length == 6) result.Add(parts[1]);
                }
            }
            catch (Exception e)
            {
                Log.Warn("[GPhys Filmmaker] Could not list FFmpeg encoders: " + e.Message);
            }
            lock (EncoderCache) EncoderCache[ffmpeg] = result;
            return result;
        }

        public static string Version(string ffmpeg)
        {
            try
            {
                string output = Run(ffmpeg, "-hide_banner -version", 10000);
                int end = output.IndexOf('\n');
                return (end > 0 ? output.Substring(0, end) : output).Trim();
            }
            catch (Exception e)
            {
                return "unavailable (" + e.Message + ")";
            }
        }

        public static string Run(string ffmpeg, string arguments, int timeoutMs)
        {
            var info = new ProcessStartInfo(ffmpeg, arguments)
            {
                UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true
            };
            using var process = Process.Start(info) ?? throw new InvalidOperationException("FFmpeg did not start.");
            var stderr = new StringBuilder();
            process.ErrorDataReceived += (_, e) => { if (e.Data != null) lock (stderr) stderr.AppendLine(e.Data); };
            process.BeginErrorReadLine();
            string stdout = process.StandardOutput.ReadToEnd();
            if (!process.WaitForExit(timeoutMs))
            {
                try { process.Kill(); } catch (Exception swallowed) { Log.Chatty($"FilmFfmpeg.Run shrugged off {swallowed.GetType().Name}: {swallowed.Message}"); }
                throw new TimeoutException("FFmpeg timed out.");
            }
            process.WaitForExit();
            lock (stderr) return stdout + stderr;
        }

        public static string Quote(string path) => "\"" + path.Replace("\"", "\\\"") + "\"";

        public static bool VideoCodec(FilmRenderSettings settings, HashSet<string> encoders, out string codec, out string error)
        {
            error = null;
            int q = Mathf.Clamp(settings.quality, 0, 51);
            string speed = string.IsNullOrEmpty(settings.encoderSpeed) ? "slow" : settings.encoderSpeed;
            bool Has(string name) => encoders.Count == 0 || encoders.Contains(name);
            switch (settings.preset)
            {
                case FilmExportPresets.Mp4H264:
                    if (settings.hardwareEncoder && encoders.Contains("h264_nvenc")) codec = $"-c:v h264_nvenc -preset p6 -rc vbr -cq {q} -b:v 0 -pix_fmt yuv420p";
                    else if (settings.hardwareEncoder && encoders.Contains("h264_amf")) codec = $"-c:v h264_amf -quality quality -rc cqp -qp_i {q} -qp_p {q} -pix_fmt yuv420p";
                    else if (settings.hardwareEncoder && encoders.Contains("h264_qsv")) codec = $"-c:v h264_qsv -global_quality {q} -pix_fmt nv12";
                    else if (Has("libx264")) codec = $"-c:v libx264 -preset {speed} -crf {q} -pix_fmt yuv420p";
                    else { codec = null; error = "This FFmpeg build has no H.264 encoder."; return false; }
                    codec += " -movflags +faststart";
                    return true;
                case FilmExportPresets.Mp4H265:
                    if (settings.hardwareEncoder && encoders.Contains("hevc_nvenc")) codec = $"-c:v hevc_nvenc -preset p6 -rc vbr -cq {q} -b:v 0 -pix_fmt yuv420p -tag:v hvc1";
                    else if (settings.hardwareEncoder && encoders.Contains("hevc_amf")) codec = $"-c:v hevc_amf -quality quality -rc cqp -qp_i {q} -qp_p {q} -pix_fmt yuv420p -tag:v hvc1";
                    else if (encoders.Contains("libx265") || encoders.Count == 0) codec = $"-c:v libx265 -preset {speed} -crf {q} -pix_fmt yuv420p -tag:v hvc1";
                    else if (encoders.Contains("hevc_nvenc")) codec = $"-c:v hevc_nvenc -preset p6 -rc vbr -cq {q} -b:v 0 -pix_fmt yuv420p -tag:v hvc1";
                    else if (encoders.Contains("hevc_amf")) codec = $"-c:v hevc_amf -quality quality -rc cqp -qp_i {q} -qp_p {q} -pix_fmt yuv420p -tag:v hvc1";
                    else if (encoders.Contains("hevc_qsv")) codec = $"-c:v hevc_qsv -global_quality {q} -pix_fmt nv12 -tag:v hvc1";
                    else { codec = null; error = "This FFmpeg build has no H.265 encoder; use H.264 or install a full FFmpeg build."; return false; }
                    codec += " -movflags +faststart";
                    return true;
                case FilmExportPresets.WebmVp9:
                    if (!Has("libvpx-vp9")) { codec = null; error = "This FFmpeg build has no VP9 encoder."; return false; }
                    codec = $"-c:v libvpx-vp9 -crf {Mathf.Clamp(q + 13, 4, 63)} -b:v 0 -row-mt 1 -deadline good -cpu-used 2 -pix_fmt yuv420p";
                    return true;
                case FilmExportPresets.MovProRes:
                    if (!Has("prores_ks")) { codec = null; error = "This FFmpeg build has no ProRes encoder."; return false; }
                    codec = "-c:v prores_ks -profile:v 3 -pix_fmt yuv422p10le -vendor apl0";
                    return true;
                case FilmExportPresets.MkvLossless:
                    if (!Has("ffv1")) { codec = null; error = "This FFmpeg build has no FFV1 encoder."; return false; }
                    codec = "-c:v ffv1 -level 3 -pix_fmt bgr0";
                    return true;
                case FilmExportPresets.Gif:
                    codec = "";
                    return true;
                case FilmExportPresets.PngSequence:
                    codec = "-c:v png -pix_fmt rgba";
                    return true;
                default:
                    codec = null;
                    error = "Unknown export preset " + settings.preset;
                    return false;
            }
        }

        public static string AudioCodec(string preset, HashSet<string> encoders, int bitrate)
        {
            switch (preset)
            {
                case FilmExportPresets.WebmVp9:
                    return encoders.Contains("libopus") || encoders.Count == 0 ? $"-c:a libopus -b:a {Mathf.Min(bitrate, 256)}k" : $"-c:a libvorbis -q:a 6";
                case FilmExportPresets.MovProRes: return "-c:a pcm_s16le";
                case FilmExportPresets.MkvLossless: return "-c:a flac";
                default: return $"-c:a aac -b:a {bitrate}k";
            }
        }

        public static bool BuildArguments(FilmRenderSettings settings, HashSet<string> encoders, int inputWidth, int inputHeight,
            string audioPath, string outputPath, out string arguments, out string error)
        {
            arguments = null;
            if (!VideoCodec(settings, encoders, out string codec, out error)) return false;
            string fps = settings.fps.ToString("0.###", CultureInfo.InvariantCulture);
            var filters = new List<string> { "vflip" };
            if (inputWidth != settings.width || inputHeight != settings.height)
                filters.Add($"scale={settings.width}:{settings.height}:flags=lanczos");
            var args = new StringBuilder("-hide_banner -loglevel warning -y ");
            args.Append($"-f rawvideo -pix_fmt rgba -s {inputWidth}x{inputHeight} -framerate {fps} -i - ");
            bool audio = !string.IsNullOrEmpty(audioPath) && FilmExportPresets.SupportsAudio(settings.preset);
            if (audio) args.Append($"-i {Quote(audioPath)} ");
            if (settings.preset == FilmExportPresets.Gif)
            {
                string chain = string.Join(",", filters);
                args.Append($"-filter_complex \"[0:v]{chain},split[a][b];[a]palettegen=stats_mode=diff[p];[b][p]paletteuse=dither=bayer:bayer_scale=4\" ");
            }
            else
            {
                args.Append($"-vf {string.Join(",", filters)} ");
                args.Append(codec).Append(' ');
            }
            if (audio)
            {
                args.Append("-map 0:v:0 -map 1:a:0 ");
                args.Append(AudioCodec(settings.preset, encoders, settings.audioBitrate)).Append(" -shortest ");
            }
            if (settings.preset == FilmExportPresets.PngSequence) args.Append("-f image2 -start_number 0 ");
            args.Append(Quote(outputPath));
            arguments = args.ToString();
            return true;
        }
    }

    public static class FilmAudioMixer
    {
        public delegate void ListenerAt(float movieTime, out Vector3 position, out Quaternion rotation);

        public sealed class Result
        {
            public bool hasAudio;
            public FilmAudioMode usedMode;
            public int eventsMixed;
            public int eventsMissingSamples;
            public int soundsMixed;
            public float peak;
        }

        private const int Block = 1024;

        public static FilmAudioMode ChooseMode(FilmProject project, FilmLibrary library)
        {
            var mode = project.render.audio;
            if (mode != FilmAudioMode.Auto) return mode;
            bool anyEvents = false, anyMissing = false, anyMix = false;
            foreach (var clip in project.clips)
            {
                var loaded = library.Get(clip.recordingId);
                if (loaded == null) continue;
                if (!string.IsNullOrEmpty(loaded.recording.liveMixPath) && File.Exists(loaded.recording.liveMixPath)) anyMix = true;
                foreach (var e in loaded.recording.audioEvents)
                {
                    anyEvents = true;
                    if (loaded.recording.FindClip(e.clip)?.data == null) anyMissing = true;
                }
            }
            if (anyMissing && anyMix) return FilmAudioMode.LiveMix;
            return anyEvents || !anyMix ? FilmAudioMode.SceneRemix : FilmAudioMode.LiveMix;
        }

        public static Result Render(FilmProject project, FilmLibrary library, string projectFolder, float start, float end, int sampleRate,
            ListenerAt listener, string outputPath)
        {
            var result = new Result { usedMode = ChooseMode(project, library) };
            if (result.usedMode == FilmAudioMode.Off || end <= start) return result;
            foreach (var loaded in library.Recordings)
                foreach (var info in loaded.recording.audioClips) FilmAudioRecorder.TryReadSamples(info.clip, info);

            var voices = new List<Voice>();
            foreach (var clip in project.clips)
            {
                if (clip.muted) continue;
                var loaded = library.Get(clip.recordingId);
                if (loaded == null) continue;
                var recording = loaded.recording;
                float clipEnd = clip.End(recording.Duration);
                float speed = Mathf.Max(0.01f, clip.speed);
                bool liveMix = result.usedMode == FilmAudioMode.LiveMix;
                if (liveMix && !string.IsNullOrEmpty(recording.liveMixPath) && File.Exists(recording.liveMixPath))
                {
                    FilmWavData wav = null;
                    try { wav = FilmWavData.Load(recording.liveMixPath); }
                    catch (Exception e) { Log.Warn("[GPhys Filmmaker] Live mix unreadable: " + e.Message); }
                    if (wav != null)
                        voices.Add(new Voice { wav = wav, movieStart = clip.start, movieEnd = clipEnd, sourceStart = clip.trimIn, rate = speed, volume = clip.volume, spatialBlend = 0f });
                }
                foreach (var e in recording.audioEvents)
                {
                    if (liveMix && !FilmVoiceCapture.IsLocalVoiceKey(e.clip)) continue;
                    var info = recording.FindClip(e.clip);
                    if (info?.data == null || info.channels <= 0 || info.frequency <= 0)
                    {
                        result.eventsMissingSamples++;
                        continue;
                    }
                    float movieStart = clip.start + (e.time - clip.trimIn) / speed;
                    float pitch = Mathf.Max(0.01f, Mathf.Abs(e.pitch)) * speed;
                    float naturalEnd = e.loop ? float.PositiveInfinity : movieStart + Mathf.Max(0f, info.Length - e.clipOffset) / pitch;
                    float stopEnd = e.stopTime >= 0f ? clip.start + (e.stopTime - clip.trimIn) / speed : float.PositiveInfinity;
                    float voiceStart = Mathf.Max(movieStart, clip.start);
                    float voiceEnd = Mathf.Min(naturalEnd, Mathf.Min(stopEnd, clipEnd));
                    if (voiceEnd <= start || voiceStart >= end || voiceEnd <= voiceStart) continue;
                    voices.Add(new Voice
                    {
                        info = info, ev = e, recording = recording, clip = clip, movieStart = movieStart, movieEnd = voiceEnd, clipStartGate = voiceStart,
                        rate = pitch, volume = e.volume * clip.volume, spatialBlend = e.spatialBlend, sourceStart = e.clipOffset
                    });
                    result.eventsMixed++;
                }
            }
            foreach (var sound in project.sounds)
            {
                if (sound.muted) continue;
                string file = FilmProjectStore.ResolveSound(projectFolder, sound);
                if (!File.Exists(file)) continue;
                FilmWavData wav;
                try { wav = FilmWavData.Load(file); }
                catch (Exception e) { Log.Warn($"[GPhys Filmmaker] Sound {sound.name} unreadable: {e.Message}"); continue; }
                float sourceEnd = sound.trimOut < 0f ? wav.Length : Mathf.Min(sound.trimOut, wav.Length);
                float length = Mathf.Max(0f, sourceEnd - sound.trimIn);
                voices.Add(new Voice
                {
                    wav = wav, sound = sound, movieStart = sound.start, movieEnd = sound.loop ? float.PositiveInfinity : sound.start + length,
                    sourceStart = sound.trimIn, rate = 1f, volume = sound.volume, loopLength = sound.loop ? length : 0f
                });
                result.soundsMixed++;
            }
            if (voices.Count == 0) return result;

            long totalFrames = (long)Math.Ceiling((end - start) * sampleRate);
            var buffer = new float[Block * 2];
            using var writer = new FilmWavWriter(outputPath, sampleRate, 2);
            for (long frame0 = 0; frame0 < totalFrames; frame0 += Block)
            {
                int frames = (int)Math.Min(Block, totalFrames - frame0);
                Array.Clear(buffer, 0, buffer.Length);
                float t0 = start + frame0 / (float)sampleRate;
                float t1 = start + (frame0 + frames) / (float)sampleRate;
                listener(t0, out var lp0, out var lr0);
                listener(t1, out var lp1, out var lr1);
                foreach (var voice in voices)
                {
                    if (voice.movieEnd <= t0 || voice.movieStart >= t1) continue;
                    Gains(voice, t0, lp0, lr0, out float gl0, out float gr0);
                    Gains(voice, t1, lp1, lr1, out float gl1, out float gr1);
                    for (int i = 0; i < frames; i++)
                    {
                        float t = start + (frame0 + i) / (float)sampleRate;
                        if (t < voice.movieStart || t >= voice.movieEnd || t < voice.clipStartGate) continue;
                        float k = i / (float)frames;
                        float gl = gl0 + (gl1 - gl0) * k, gr = gr0 + (gr1 - gr0) * k;
                        if (voice.sound != null) Fade(voice.sound, t, ref gl, ref gr);
                        voice.Sample((t - voice.movieStart) * voice.rate + voice.sourceStart, out float l, out float r);
                        buffer[i * 2] += l * gl;
                        buffer[i * 2 + 1] += r * gr;
                    }
                }
                for (int i = 0; i < frames * 2; i++)
                {
                    float v = buffer[i];
                    float a = Mathf.Abs(v);
                    if (a > result.peak) result.peak = a;
                    if (a > 0.9f) buffer[i] = Mathf.Sign(v) * (0.9f + 0.1f * (float)Math.Tanh((a - 0.9f) / 0.1f));
                }
                writer.Write(buffer, frames * 2);
            }
            result.hasAudio = true;
            return result;
        }

        private static void Fade(FilmSoundClip sound, float t, ref float gl, ref float gr)
        {
            float k = 1f;
            if (sound.fadeIn > 0f) k = Mathf.Min(k, (t - sound.start) / sound.fadeIn);
            if (sound.fadeOut > 0f && !sound.loop)
            {
                float end = sound.start + Mathf.Max(0f, (sound.trimOut < 0f ? sound.sourceLength : sound.trimOut) - sound.trimIn);
                if (end > sound.start) k = Mathf.Min(k, (end - t) / sound.fadeOut);
            }
            k = Mathf.Clamp01(k);
            gl *= k;
            gr *= k;
        }

        private static void Gains(Voice voice, float t, Vector3 listenerPos, Quaternion listenerRot, out float left, out float right)
        {
            float volume = voice.volume;
            float pan2D = voice.ev?.panStereo ?? 0f;
            float l2 = Mathf.Cos((pan2D + 1f) * Mathf.PI * 0.25f) * Mathf.Sqrt(2f);
            float r2 = Mathf.Sin((pan2D + 1f) * Mathf.PI * 0.25f) * Mathf.Sqrt(2f);
            if (voice.ev == null || voice.spatialBlend <= 0.001f)
            {
                left = volume * Mathf.Min(1f, l2);
                right = volume * Mathf.Min(1f, r2);
                return;
            }
            var e = voice.ev;
            var position = e.position;
            if (e.track >= 0)
            {
                var track = voice.recording.FindTrack(e.track);
                if (track != null)
                {
                    voice.clip.ToRecordingTime(t, voice.recording.Duration, out float recTime);
                    FilmPose.World(voice.recording, track, Mathf.Max(0, e.node), recTime, out position, out _);
                }
            }
            var offset = position - listenerPos;
            float distance = offset.magnitude;
            float attenuation;
            float min = Mathf.Max(0.01f, e.minDistance), max = Mathf.Max(min + 0.01f, e.maxDistance);
            if (e.rolloff == AudioRolloffMode.Linear) attenuation = Mathf.Clamp01(1f - (distance - min) / (max - min));
            else attenuation = distance <= min ? 1f : min / Mathf.Min(distance, max);
            var local = Quaternion.Inverse(listenerRot) * offset;
            float pan = distance > 1e-4f ? Mathf.Clamp(local.x / distance, -1f, 1f) : 0f;
            float l3 = Mathf.Cos((pan + 1f) * Mathf.PI * 0.25f) * Mathf.Sqrt(2f);
            float r3 = Mathf.Sin((pan + 1f) * Mathf.PI * 0.25f) * Mathf.Sqrt(2f);
            float blend = Mathf.Clamp01(voice.spatialBlend);
            left = volume * Mathf.Lerp(Mathf.Min(1f, l2), attenuation * Mathf.Min(1.2f, l3), blend);
            right = volume * Mathf.Lerp(Mathf.Min(1f, r2), attenuation * Mathf.Min(1.2f, r3), blend);
        }

        private sealed class Voice
        {
            public FilmAudioClipInfo info;
            public FilmAudioEvent ev;
            public FilmRecording recording;
            public FilmRecordingClip clip;
            public FilmWavData wav;
            public FilmSoundClip sound;
            public float movieStart;
            public float movieEnd;
            public float clipStartGate = float.NegativeInfinity;
            public float sourceStart;
            public float rate = 1f;
            public float volume = 1f;
            public float spatialBlend;
            public float loopLength;

            public void Sample(double seconds, out float left, out float right)
            {
                if (wav != null)
                {
                    if (loopLength > 0f) seconds = sourceStart + Mod(seconds - sourceStart, loopLength);
                    left = wav.Sample(seconds, 0);
                    right = wav.Sample(seconds, 1);
                    return;
                }
                int channels = info.channels;
                long frames = info.data.Length / channels;
                double position = seconds * info.frequency;
                if (ev.loop && frames > 0) position = Mod(position, frames);
                long i = (long)position;
                if (position < 0 || i + 1 >= frames)
                {
                    left = right = 0f;
                    return;
                }
                float frac = (float)(position - i);
                int rc = channels > 1 ? 1 : 0;
                float l0 = info.data[i * channels], l1 = info.data[(i + 1) * channels];
                float r0 = info.data[i * channels + rc], r1 = info.data[(i + 1) * channels + rc];
                left = l0 + (l1 - l0) * frac;
                right = r0 + (r1 - r0) * frac;
            }

            private static double Mod(double a, double b) => b <= 0 ? a : a - b * Math.Floor(a / b);
        }
    }

    public sealed class FilmExportRequest
    {
        public FilmProject project;
        public FilmLibrary library;
        public FilmPlayback playback;
        public FilmScene scene;
        public IFilmHost host;
        public string projectFolder;
        public string ffmpegPath;
        public string outputPath;
        public FilmViewMode viewMode = FilmViewMode.Scene;
        public string cameraId;
        public FilmMapLoader maps;
    }

    public sealed class FilmExportJob : IDisposable
    {
        private readonly FilmExportRequest request;
        private readonly FilmRenderSettings settings;
        private readonly List<string> log = new List<string>();
        private RenderTexture target;
        private Texture2D readback;
        private Process process;
        private Thread writerThread;
        private BlockingCollection<byte[]> queue;
        private readonly ConcurrentBag<byte[]> pool = new ConcurrentBag<byte[]>();
        private int[] accumulator;
        private string audioPath;
        private int frame;
        private int frameCount;
        private int width;
        private int height;
        private float start;
        private volatile string writerError;
        private readonly Stopwatch clock = new Stopwatch();
        private bool internalPng;

        public bool Started { get; private set; }
        public bool Done { get; private set; }
        public bool Failed { get; private set; }
        public bool Cancelled { get; private set; }
        public string Error { get; private set; }
        public string OutputPath { get; private set; }
        public string Arguments { get; private set; }
        public int FramesRendered => frame;
        public int FrameCount => frameCount;
        public float Progress => frameCount == 0 ? 0f : frame / (float)frameCount;
        public FilmAudioMixer.Result Audio { get; private set; }
        public IReadOnlyList<string> Log { get { lock (log) return log.ToArray(); } }
        public TimeSpan Elapsed => clock.Elapsed;
        public string WaitingForMap { get; private set; }
        private RenderTexture thumbnail;

        public RenderTexture TakeThumbnail()
        {
            var taken = thumbnail;
            thumbnail = null;
            return taken;
        }

        public string Status
        {
            get
            {
                if (Failed) return "Failed: " + Error;
                if (Cancelled) return "Cancelled";
                if (Done) return "Finished: " + OutputPath;
                if (!Started) return "Preparing";
                if (WaitingForMap != null) return "Loading map " + WaitingForMap + " (frame " + frame + "/" + frameCount + ")";
                double fps = clock.Elapsed.TotalSeconds > 0 ? frame / clock.Elapsed.TotalSeconds : 0;
                return $"Rendering frame {frame}/{frameCount} ({fps:0.0} fps)";
            }
        }

        public FilmExportJob(FilmExportRequest request)
        {
            this.request = request;
            settings = request.project.render;
        }

        public const int MinRenderSize = 64;

        public bool Begin()
        {
            try
            {
                BeginInternal();
                Started = true;
                clock.Start();
                return true;
            }
            catch (Exception e)
            {
                Fail(e.Message);
                return false;
            }
        }

        private void BeginInternal()
        {
            var project = request.project;
            start = Mathf.Max(0f, settings.rangeStart);
            float end = settings.rangeEnd > start ? settings.rangeEnd : Mathf.Max(project.duration, 0.1f);
            frameCount = Mathf.Max(1, Mathf.RoundToInt((end - start) * settings.fps));
            if (settings.width < MinRenderSize || settings.height < MinRenderSize || settings.width > 8192 || settings.height > 8192)
                throw new InvalidOperationException($"Render size {settings.width}x{settings.height} is not usable; pick a preset or a size between {MinRenderSize} and 8192.");
            int ss = Mathf.Clamp(settings.supersample, 1, 4);
            width = settings.width * ss;
            height = settings.height * ss;
            if ((long)width * height > 8192L * 8192L) throw new InvalidOperationException("Render size is too large; lower the supersampling.");

            string extension = FilmExportPresets.Extension(settings.preset);
            string folder = !string.IsNullOrEmpty(settings.outputFolder) ? settings.outputFolder :
                !string.IsNullOrEmpty(request.projectFolder) ? Path.Combine(request.projectFolder, "renders") :
                Path.Combine(request.host.DataRoot, "Renders");
            Directory.CreateDirectory(folder);
            string name = FilmProjectStore.SafeName(string.IsNullOrEmpty(settings.fileName) ? project.name : settings.fileName);
            if (!string.IsNullOrEmpty(request.outputPath)) OutputPath = request.outputPath;
            else if (settings.preset == FilmExportPresets.PngSequence)
            {
                string sequence = Path.Combine(folder, name + "_" + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture));
                Directory.CreateDirectory(sequence);
                OutputPath = Path.Combine(sequence, name + "_%05d.png");
            }
            else OutputPath = Path.Combine(folder, name + "_" + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + extension);
            Directory.CreateDirectory(Path.GetDirectoryName(OutputPath));

            if (settings.audio != FilmAudioMode.Off && (FilmExportPresets.SupportsAudio(settings.preset) || settings.preset == FilmExportPresets.PngSequence))
            {
                audioPath = settings.preset == FilmExportPresets.PngSequence
                    ? Path.Combine(Path.GetDirectoryName(OutputPath), name + "_audio.wav")
                    : Path.Combine(Path.GetTempPath(), "gphys-film-audio-" + Guid.NewGuid().ToString("N") + ".wav");
                Audio = FilmAudioMixer.Render(project, request.library, request.projectFolder, start, start + frameCount / settings.fps,
                    Mathf.Clamp(settings.audioSampleRate, 8000, 192000), ListenerAt, audioPath);
                if (!Audio.hasAudio)
                {
                    TryDelete(audioPath);
                    audioPath = null;
                }
                AddLog($"Audio: {Audio.usedMode}, {Audio.eventsMixed} sounds, {Audio.soundsMixed} clips, {Audio.eventsMissingSamples} without samples, peak {Audio.peak:0.00}");
            }

            target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
            {
                name = "Filmmaker export", antiAliasing = Mathf.Max(1, QualitySettings.antiAliasing)
            };
            target.Create();
            readback = new Texture2D(width, height, TextureFormat.RGBA32, false);
            if (settings.motionBlurSamples > 1) accumulator = new int[width * height * 4];

            if (string.IsNullOrEmpty(request.ffmpegPath))
            {
                if (settings.preset != FilmExportPresets.PngSequence)
                    throw new InvalidOperationException("FFmpeg was not found. Set its path in Render settings, or put ffmpeg.exe in " +
                        Path.Combine(request.host.DataRoot, "ffmpeg") + ".");
                internalPng = true;
                AddLog("FFmpeg not found; writing PNG frames directly.");
                return;
            }
            var encoders = FilmFfmpeg.Encoders(request.ffmpegPath);
            if (!FilmFfmpeg.BuildArguments(settings, encoders, width, height, audioPath, OutputPath, out string arguments, out string error))
                throw new InvalidOperationException(error);
            Arguments = arguments;
            AddLog("ffmpeg " + arguments);
            var info = new ProcessStartInfo(request.ffmpegPath, arguments)
            {
                UseShellExecute = false, RedirectStandardInput = true, RedirectStandardError = true, RedirectStandardOutput = true, CreateNoWindow = true
            };
            process = Process.Start(info) ?? throw new InvalidOperationException("FFmpeg did not start.");
            process.ErrorDataReceived += (_, e) => { if (!string.IsNullOrEmpty(e.Data)) AddLog(e.Data); };
            process.OutputDataReceived += (_, e) => { if (!string.IsNullOrEmpty(e.Data)) AddLog(e.Data); };
            process.BeginErrorReadLine();
            process.BeginOutputReadLine();
            queue = new BlockingCollection<byte[]>(6);
            var stdin = process.StandardInput.BaseStream;
            writerThread = new Thread(() =>
            {
                try
                {
                    foreach (var buffer in queue.GetConsumingEnumerable())
                    {
                        stdin.Write(buffer, 0, buffer.Length);
                        pool.Add(buffer);
                    }
                    stdin.Flush();
                }
                catch (Exception e)
                {
                    writerError = e.Message;
                }
                finally
                {
                    try { stdin.Close(); } catch (Exception swallowed) { GPhys.Log.Chatty($"FilmExportJob.lambda shrugged off {swallowed.GetType().Name}: {swallowed.Message}"); }
                }
            }) { IsBackground = true, Name = "GPhys Filmmaker FFmpeg writer" };
            writerThread.Start();
        }

        private void ListenerAt(float t, out Vector3 position, out Quaternion rotation)
        {
            var pose = ResolvePose(t, true);
            position = pose.position;
            rotation = pose.rotation;
        }

        private FilmCameraPose ResolvePose(float t, bool _) => request.scene.ResolveCamera(request.project, t, request.viewMode, request.cameraId);

        public bool Step()
        {
            if (!Started || Done || Failed || Cancelled) return false;
            try
            {
                if (writerError != null) throw new IOException("FFmpeg stopped accepting frames: " + writerError + LastLogLine());
                if (process != null && process.HasExited) throw new IOException($"FFmpeg exited early (code {process.ExitCode})." + LastLogLine());
                var maps = request.maps;
                if (maps != null)
                {
                    float t = start + frame / settings.fps;
                    string mapId = request.project.MapAt(t);
                    if (!maps.Apply(request.project, t))
                    {
                        string error = maps.ErrorFor(mapId);
                        if (error != null) throw new InvalidOperationException("The map " + maps.TitleOf(mapId) + " could not load: " + error);
                        WaitingForMap = maps.TitleOf(mapId);
                        return true;
                    }
                    WaitingForMap = null;
                }
                RenderFrame(frame);
                frame++;
                if (frame >= frameCount) Finish();
                return !Done && !Failed;
            }
            catch (Exception e)
            {
                Fail(e.Message);
                return false;
            }
        }

        private string LastLogLine()
        {
            lock (log) return log.Count > 0 ? " " + log[log.Count - 1] : "";
        }

        private void RenderFrame(int index)
        {
            var project = request.project;
            float t = start + index / settings.fps;
            int samples = Mathf.Max(1, settings.motionBlurSamples);
            float shutter = Mathf.Clamp(settings.shutterAngle, 0f, 360f) / 360f / settings.fps;
            if (samples > 1) Array.Clear(accumulator, 0, accumulator.Length);
            byte[] pixels = null;
            for (int s = 0; s < samples; s++)
            {
                float st = samples > 1 ? t + ((s + 0.5f) / samples - 0.5f) * shutter : t;
                request.playback.Evaluate(project, st);
                var pose = ResolvePose(st, false);
                request.scene.Apply(project, st, pose);
                var camera = request.scene.Camera;
                float previousAspect = camera.aspect;
                var previousRect = camera.rect;
                camera.rect = new Rect(0, 0, 1, 1);
                camera.aspect = width / (float)height;
                request.host.RenderCamera(camera, target);
                camera.rect = previousRect;
                camera.aspect = previousAspect;
                camera.ResetAspect();
                var active = RenderTexture.active;
                RenderTexture.active = target;
                if (settings.includeOverlays) FilmOverlay.DrawGL(project, st, width, height);
                readback.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
                RenderTexture.active = active;
                if (s == 0 && index == frameCount / 2) KeepThumbnail();
                var raw = readback.GetRawTextureData<byte>();
                if (samples == 1)
                {
                    pixels = Rent(raw.Length);
                    raw.CopyTo(pixels);
                }
                else
                {
                    for (int i = 0; i < accumulator.Length; i++) accumulator[i] += raw[i];
                }
            }
            if (samples > 1)
            {
                pixels = Rent(accumulator.Length);
                int half = samples / 2;
                for (int i = 0; i < accumulator.Length; i++) pixels[i] = (byte)((accumulator[i] + half) / samples);
            }
            Submit(index, pixels);
        }

        private byte[] Rent(int length)
        {
            while (pool.TryTake(out var buffer))
                if (buffer.Length == length) return buffer;
            return new byte[length];
        }

        private void Submit(int index, byte[] pixels)
        {
            if (internalPng)
            {
                var image = new Texture2D(width, height, TextureFormat.RGBA32, false);
                image.LoadRawTextureData(pixels);
                image.Apply(false);
                string file = OutputPath.Replace("%05d", index.ToString("00000", CultureInfo.InvariantCulture));
                File.WriteAllBytes(file, image.EncodeToPNG());
                FilmDefaultHost.DestroyObject(image);
                pool.Add(pixels);
                return;
            }
            if (!queue.TryAdd(pixels, 30000)) throw new TimeoutException("FFmpeg is not keeping up (no frame accepted for 30s)." + LastLogLine());
        }

        private void Finish()
        {
            if (process != null)
            {
                queue.CompleteAdding();
                writerThread.Join();
                if (!process.WaitForExit(600000))
                {
                    try { process.Kill(); } catch (Exception swallowed) { GPhys.Log.Chatty($"FilmExportJob.Finish shrugged off {swallowed.GetType().Name}: {swallowed.Message}"); }
                    throw new TimeoutException("FFmpeg did not finish encoding.");
                }
                process.WaitForExit();
                if (writerError != null) throw new IOException("Writing frames failed: " + writerError + LastLogLine());
                if (process.ExitCode != 0) throw new IOException($"FFmpeg failed (code {process.ExitCode})." + LastLogLine());
                process.Dispose();
                process = null;
            }
            if (settings.preset != FilmExportPresets.PngSequence && (!File.Exists(OutputPath) || new FileInfo(OutputPath).Length == 0))
                throw new IOException("FFmpeg reported success but wrote no file.");
            if (settings.preset != FilmExportPresets.PngSequence) TryDelete(audioPath);
            Done = true;
            clock.Stop();
            Release();
            AddLog($"Rendered {frameCount} frames in {clock.Elapsed.TotalSeconds:0.0}s to {OutputPath}");
        }

        public void Cancel()
        {
            if (Done || Failed) return;
            Cancelled = true;
            Abort();
            if (settings.preset != FilmExportPresets.PngSequence) TryDelete(OutputPath);
        }

        private void Fail(string message)
        {
            Failed = true;
            Error = message;
            AddLog("Error: " + message);
            Abort();
        }

        private void KeepThumbnail()
        {
            if (thumbnail == null)
            {
                int w = Mathf.Min(640, width);
                int h = Mathf.Max(1, Mathf.RoundToInt(w * height / (float)width));
                thumbnail = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "Filmmaker render thumbnail" };
                thumbnail.Create();
            }
            Graphics.Blit(target, thumbnail);
        }

        private void Abort()
        {
            try
            {
                queue?.CompleteAdding();
                if (process != null && !process.HasExited)
                {
                    try { process.Kill(); } catch (Exception swallowed) { GPhys.Log.Chatty($"FilmExportJob.Abort shrugged off {swallowed.GetType().Name}: {swallowed.Message}"); }
                }
                writerThread?.Join(5000);
                process?.Dispose();
            }
            catch (Exception swallowed) { GPhys.Log.Chatty($"FilmExportJob.Abort shrugged off {swallowed.GetType().Name}: {swallowed.Message}"); }
            process = null;
            clock.Stop();
            if (settings.preset != FilmExportPresets.PngSequence) TryDelete(audioPath);
            Release();
            if (thumbnail != null)
            {
                thumbnail.Release();
                FilmDefaultHost.DestroyObject(thumbnail);
                thumbnail = null;
            }
        }

        private void Release()
        {
            if (target != null)
            {
                target.Release();
                FilmDefaultHost.DestroyObject(target);
                target = null;
            }
            if (readback != null) FilmDefaultHost.DestroyObject(readback);
            readback = null;
            accumulator = null;
        }

        private void AddLog(string line)
        {
            lock (log)
            {
                log.Add(line);
                if (log.Count > 400) log.RemoveAt(0);
            }
        }

        private static void TryDelete(string path)
        {
            if (string.IsNullOrEmpty(path)) return;
            try { if (File.Exists(path)) File.Delete(path); } catch (Exception swallowed) { GPhys.Log.Chatty($"FilmExportJob.TryDelete shrugged off {swallowed.GetType().Name}: {swallowed.Message}"); }
        }

        public void Dispose()
        {
            if (!Done && !Failed && !Cancelled && Started) Cancel();
            Release();
        }

        public static string RenderStill(FilmExportRequest request, float t, string path)
        {
            var settings = request.project.render;
            int w = settings.width * Mathf.Clamp(settings.supersample, 1, 4), h = settings.height * Mathf.Clamp(settings.supersample, 1, 4);
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            try
            {
                request.playback.Evaluate(request.project, t);
                request.scene.Apply(request.project, t, request.scene.ResolveCamera(request.project, t, request.viewMode, request.cameraId));
                var camera = request.scene.Camera;
                var rect = camera.rect;
                camera.rect = new Rect(0, 0, 1, 1);
                camera.aspect = w / (float)h;
                request.host.RenderCamera(camera, rt);
                camera.rect = rect;
                camera.ResetAspect();
                var active = RenderTexture.active;
                RenderTexture.active = rt;
                if (settings.includeOverlays) FilmOverlay.DrawGL(request.project, t, w, h);
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
                tex.Apply(false);
                RenderTexture.active = active;
                if (w != settings.width || h != settings.height)
                {
                    var small = RenderTexture.GetTemporary(settings.width, settings.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                    Graphics.Blit(tex, small);
                    RenderTexture.active = small;
                    var shrunk = new Texture2D(settings.width, settings.height, TextureFormat.RGBA32, false);
                    shrunk.ReadPixels(new Rect(0, 0, settings.width, settings.height), 0, 0, false);
                    shrunk.Apply(false);
                    RenderTexture.active = active;
                    RenderTexture.ReleaseTemporary(small);
                    FilmDefaultHost.DestroyObject(tex);
                    tex = shrunk;
                }
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllBytes(path, tex.EncodeToPNG());
                return path;
            }
            finally
            {
                rt.Release();
                FilmDefaultHost.DestroyObject(rt);
                FilmDefaultHost.DestroyObject(tex);
            }
        }
    }

    public static class FilmSecureStore
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct DataBlob
        {
            public int cbData;
            public IntPtr pbData;
        }

        private const int UiForbidden = 0x1;

        [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool CryptProtectData(ref DataBlob dataIn, string description, IntPtr entropy, IntPtr reserved,
            IntPtr prompt, int flags, ref DataBlob dataOut);

        [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool CryptUnprotectData(ref DataBlob dataIn, IntPtr description, IntPtr entropy, IntPtr reserved,
            IntPtr prompt, int flags, ref DataBlob dataOut);

        [DllImport("kernel32.dll")]
        private static extern IntPtr LocalFree(IntPtr memory);

        public static bool Supported => Application.platform == RuntimePlatform.WindowsPlayer || Application.platform == RuntimePlatform.WindowsEditor;

        public static byte[] Protect(byte[] data) => Run(data, true);
        public static byte[] Unprotect(byte[] data) => Run(data, false);

        private static byte[] Run(byte[] data, bool protect)
        {
            if (!Supported) throw new PlatformNotSupportedException("Saving a login needs Windows.");
            var input = new DataBlob { cbData = data.Length, pbData = Marshal.AllocHGlobal(Math.Max(1, data.Length)) };
            var output = new DataBlob();
            try
            {
                Marshal.Copy(data, 0, input.pbData, data.Length);
                bool ok = protect
                    ? CryptProtectData(ref input, "GPhys Filmmaker", IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, UiForbidden, ref output)
                    : CryptUnprotectData(ref input, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, UiForbidden, ref output);
                if (!ok) throw new CryptographicException("Windows could not " + (protect ? "encrypt" : "decrypt") + " the saved login (error " + Marshal.GetLastWin32Error() + ").");
                var result = new byte[output.cbData];
                Marshal.Copy(output.pbData, result, 0, output.cbData);
                return result;
            }
            finally
            {
                Marshal.FreeHGlobal(input.pbData);
                if (output.pbData != IntPtr.Zero) LocalFree(output.pbData);
            }
        }
    }

    public enum FilmUploadState { Idle, SigningIn, Uploading, Done, Failed, Cancelled }

    public sealed class FilmYouTube : IDisposable
    {
        public static string AuthEndpoint = "https://accounts.google.com/o/oauth2/v2/auth";
        public static string TokenEndpoint = "https://oauth2.googleapis.com/token";
        public static string RevokeEndpoint = "https://oauth2.googleapis.com/revoke";
        public static string UploadEndpoint = "https://www.googleapis.com/upload/youtube/v3/videos";
        public static Action<string> OpenBrowser = Application.OpenURL;
        public static int ChunkSize = 8 * 1024 * 1024;
        public static float RetryDelaySeconds = 1f;
        public static TimeSpan SignInTimeout = TimeSpan.FromMinutes(5);
        public const string Scope = "https://www.googleapis.com/auth/youtube.upload";
        public const int MaxRetries = 6;

        private static readonly HttpClient Http = CreateClient();
        private readonly string accountPath;
        private readonly object gate = new object();
        private string refreshToken = "";
        private string accessToken = "";
        private DateTime accessExpires;
        private CancellationTokenSource cancel;
        private bool finishedPending;

        public const string BuiltInClientId = "";
        public const string BuiltInClientSecret = "";
        public static string DefaultClientId = BuiltInClientId;
        public static string DefaultClientSecret = BuiltInClientSecret;

        public string ClientId = "";
        public string ClientSecret = "";
        private string tokenClientId = "", tokenClientSecret = "";
        public string AccountLabel { get; private set; } = "";

        public FilmUploadState State { get; private set; } = FilmUploadState.Idle;
        public string Status { get; private set; } = "";
        public float Progress { get; private set; }
        public long BytesSent { get; private set; }
        public long BytesTotal { get; private set; }
        public string VideoId { get; private set; } = "";
        public string UploadedPath { get; private set; } = "";
        public string Error { get; private set; } = "";
        public int Retries { get; private set; }
        public string LastSignInUrl { get; private set; } = "";

        public bool SignedIn => !string.IsNullOrEmpty(refreshToken);
        public bool Working => State == FilmUploadState.SigningIn || State == FilmUploadState.Uploading;
        public bool HasClient => !string.IsNullOrEmpty(ActiveClientId);
        public bool UsingOwnClient => !string.IsNullOrEmpty(ClientId);
        public string ActiveClientId => !string.IsNullOrEmpty(ClientId) ? ClientId : DefaultClientId ?? "";
        private string ActiveClientSecret => !string.IsNullOrEmpty(ClientId) ? ClientSecret ?? "" : DefaultClientSecret ?? "";
        public string VideoUrl => string.IsNullOrEmpty(VideoId) ? "" : "https://youtu.be/" + VideoId;
        public string StudioUrl => string.IsNullOrEmpty(VideoId) ? "" : "https://studio.youtube.com/video/" + VideoId + "/edit";
        public string AccountPath => accountPath;

        public FilmYouTube(string dataRoot)
        {
            accountPath = Path.Combine(dataRoot, "youtube-account.bin");
            LoadBuiltInClient(Path.Combine(dataRoot, "youtube-client.json"));
            Load();
        }

        private static HttpClient CreateClient()
        {
            var handler = new HttpClientHandler { AllowAutoRedirect = false };
            var client = new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan };
            client.DefaultRequestHeaders.ExpectContinue = false;
            client.DefaultRequestHeaders.UserAgent.ParseAdd("GPhysFilmmaker/1.0");
            return client;
        }

        private static void LoadBuiltInClient(string path)
        {
            try
            {
                if (!File.Exists(path)) return;
                var json = JObject.Parse(File.ReadAllText(path));
                string id = ((string)json["clientId"] ?? "").Trim();
                if (string.IsNullOrEmpty(id)) return;
                DefaultClientId = id;
                DefaultClientSecret = ((string)json["clientSecret"] ?? "").Trim();
            }
            catch (Exception e)
            {
                Log.Warn("[GPhys Filmmaker] Could not read " + path + ": " + e.Message);
            }
        }

        public void Load()
        {
            try
            {
                if (!File.Exists(accountPath)) return;
                var json = JObject.Parse(Encoding.UTF8.GetString(FilmSecureStore.Unprotect(File.ReadAllBytes(accountPath))));
                ClientId = (string)json["clientId"] ?? "";
                ClientSecret = (string)json["clientSecret"] ?? "";
                refreshToken = (string)json["refreshToken"] ?? "";
                AccountLabel = (string)json["label"] ?? "";
                tokenClientId = (string)json["tokenClientId"] ?? ClientId;
                tokenClientSecret = (string)json["tokenClientSecret"] ?? ClientSecret;
            }
            catch (Exception e)
            {
                Status = "The saved YouTube login could not be read: " + e.Message;
            }
        }

        public void Save()
        {
            try
            {
                var json = new JObject
                {
                    ["clientId"] = ClientId ?? "", ["clientSecret"] = ClientSecret ?? "",
                    ["refreshToken"] = refreshToken ?? "", ["label"] = AccountLabel ?? "",
                    ["tokenClientId"] = tokenClientId ?? "", ["tokenClientSecret"] = tokenClientSecret ?? ""
                };
                Directory.CreateDirectory(Path.GetDirectoryName(accountPath));
                File.WriteAllBytes(accountPath, FilmSecureStore.Protect(Encoding.UTF8.GetBytes(json.ToString())));
            }
            catch (Exception e)
            {
                Status = "Could not save the YouTube login: " + e.Message;
            }
        }

        public void SignOut()
        {
            string token = refreshToken;
            refreshToken = accessToken = "";
            AccountLabel = "";
            accessExpires = default;
            Save();
            Status = "Signed out of YouTube.";
            if (string.IsNullOrEmpty(token)) return;
            Task.Run(async () =>
            {
                try
                {
                    using (var content = new FormUrlEncodedContent(new[] { new KeyValuePair<string, string>("token", token) }))
                        (await Http.PostAsync(RevokeEndpoint, content).ConfigureAwait(false)).Dispose();
                }
                catch (Exception swallowed) { Log.Chatty($"FilmYouTube.lambda shrugged off {swallowed.GetType().Name}: {swallowed.Message}"); }
            });
        }

        public bool SignIn()
        {
            if (Working) return false;
            if (!HasClient)
            {
                Fail("Google sign-in is not set up in this copy of GPhys yet. Under Advanced you can use your own Google client.");
                return false;
            }
            string clientId = ActiveClientId, clientSecret = ActiveClientSecret;
            TcpListener listener;
            try
            {
                listener = new TcpListener(IPAddress.Loopback, 0);
                listener.Start();
            }
            catch (Exception e)
            {
                Fail("Could not listen for Google's answer: " + e.Message);
                return false;
            }
            int port = ((IPEndPoint)listener.LocalEndpoint).Port;
            string redirect = "http://127.0.0.1:" + port + "/";
            string verifier = RandomToken(48);
            string challenge = Base64Url(SHA256.Create().ComputeHash(Encoding.ASCII.GetBytes(verifier)));
            string state = RandomToken(24);
            LastSignInUrl = AuthEndpoint + (AuthEndpoint.Contains("?") ? "&" : "?") + Query(new Dictionary<string, string>
            {
                ["client_id"] = clientId, ["redirect_uri"] = redirect, ["response_type"] = "code", ["scope"] = Scope,
                ["code_challenge"] = challenge, ["code_challenge_method"] = "S256", ["state"] = state,
                ["access_type"] = "offline", ["prompt"] = "consent"
            });
            Begin(FilmUploadState.SigningIn, "Waiting for you to allow access in your browser...");
            var token = cancel.Token;
            Task.Run(() => SignInAsync(listener, redirect, verifier, state, clientId, clientSecret, token));
            try { OpenBrowser?.Invoke(LastSignInUrl); }
            catch (Exception e) { Status = "Open this page to sign in: " + LastSignInUrl + " (" + e.Message + ")"; }
            return true;
        }

        private async Task SignInAsync(TcpListener listener, string redirect, string verifier, string state, string clientId, string clientSecret,
            CancellationToken token)
        {
            try
            {
                string code;
                using (token.Register(() => { try { listener.Stop(); } catch (Exception swallowed) { Log.Chatty($"FilmYouTube.lambda shrugged off {swallowed.GetType().Name}: {swallowed.Message}"); } }))
                using (var timeout = new CancellationTokenSource(SignInTimeout))
                using (timeout.Token.Register(() => { try { listener.Stop(); } catch (Exception swallowed) { Log.Chatty($"FilmYouTube.lambda shrugged off {swallowed.GetType().Name}: {swallowed.Message}"); } }))
                {
                    code = await WaitForCode(listener, state, token, timeout.Token).ConfigureAwait(false);
                }
                Status = "Finishing sign in...";
                var form = new Dictionary<string, string>
                {
                    ["code"] = code, ["client_id"] = clientId, ["code_verifier"] = verifier,
                    ["grant_type"] = "authorization_code", ["redirect_uri"] = redirect
                };
                if (!string.IsNullOrEmpty(clientSecret)) form["client_secret"] = clientSecret;
                var json = await PostForm(TokenEndpoint, form, token).ConfigureAwait(false);
                string refresh = (string)json["refresh_token"];
                if (string.IsNullOrEmpty(refresh)) throw new InvalidOperationException("Google did not grant offline access; try signing in again.");
                refreshToken = refresh;
                tokenClientId = clientId;
                tokenClientSecret = clientSecret;
                TakeAccessToken(json);
                AccountLabel = "Signed in " + DateTime.Now.ToString("yyyy-MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture);
                Save();
                Finish(FilmUploadState.Idle, "Signed in to YouTube.");
            }
            catch (Exception e)
            {
                if (token.IsCancellationRequested) Finish(FilmUploadState.Cancelled, "Sign in cancelled.");
                else Fail(e is ObjectDisposedException || e is SocketException ? "Sign in timed out." : e.Message);
            }
            finally
            {
                try { listener.Stop(); } catch (Exception swallowed) { Log.Chatty($"FilmYouTube.SignInAsync shrugged off {swallowed.GetType().Name}: {swallowed.Message}"); }
            }
        }

        private static async Task<string> WaitForCode(TcpListener listener, string state, CancellationToken token, CancellationToken timeout)
        {
            while (true)
            {
                token.ThrowIfCancellationRequested();
                if (timeout.IsCancellationRequested) throw new TimeoutException("Sign in timed out.");
                using (var client = await listener.AcceptTcpClientAsync().ConfigureAwait(false))
                using (var stream = client.GetStream())
                {
                    stream.ReadTimeout = 10000;
                    string head = ReadHead(stream);
                    string target = head.Split(new[] { "\r\n" }, StringSplitOptions.None)[0].Split(' ').Skip(1).FirstOrDefault() ?? "/";
                    int q = target.IndexOf('?');
                    var query = ParseQuery(q >= 0 ? target.Substring(q + 1) : "");
                    if (!query.ContainsKey("code") && !query.ContainsKey("error"))
                    {
                        Respond(stream, "404 Not Found", "Not here.");
                        continue;
                    }
                    if (!query.TryGetValue("state", out var returned) || returned != state)
                    {
                        Respond(stream, "400 Bad Request", "This sign-in answer does not belong to the Filmmaker's request.");
                        continue;
                    }
                    if (query.TryGetValue("error", out var error))
                    {
                        Respond(stream, "200 OK", "Sign in was cancelled. You can close this tab.");
                        throw new InvalidOperationException(error == "access_denied" ? "You did not allow access." : "Google said: " + error);
                    }
                    Respond(stream, "200 OK", "Signed in. You can close this tab and go back to the GPhys Filmmaker.");
                    return query["code"];
                }
            }
        }

        private static string ReadHead(Stream stream)
        {
            var bytes = new List<byte>(1024);
            int b;
            while (bytes.Count < 16384 && (b = stream.ReadByte()) >= 0)
            {
                bytes.Add((byte)b);
                int n = bytes.Count;
                if (n >= 4 && bytes[n - 4] == '\r' && bytes[n - 3] == '\n' && bytes[n - 2] == '\r' && bytes[n - 1] == '\n') break;
            }
            return Encoding.ASCII.GetString(bytes.ToArray());
        }

        private static void Respond(Stream stream, string status, string message)
        {
            string body = "<!DOCTYPE html><html><head><meta charset=\"utf-8\"><title>GPhys Filmmaker</title></head>" +
                "<body style=\"font-family:sans-serif;background:#1e1f24;color:#e8e8ea;padding:40px\"><h2>GPhys Filmmaker</h2><p>" +
                WebUtility.HtmlEncode(message) + "</p></body></html>";
            var payload = Encoding.UTF8.GetBytes(body);
            var head = Encoding.ASCII.GetBytes("HTTP/1.1 " + status + "\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: " +
                payload.Length + "\r\nConnection: close\r\n\r\n");
            try
            {
                stream.Write(head, 0, head.Length);
                stream.Write(payload, 0, payload.Length);
                stream.Flush();
            }
            catch (Exception swallowed) { Log.Chatty($"FilmYouTube.Respond shrugged off {swallowed.GetType().Name}: {swallowed.Message}"); }
        }

        private void TakeAccessToken(JObject json)
        {
            accessToken = (string)json["access_token"] ?? "";
            double seconds = json["expires_in"] != null ? (double)json["expires_in"] : 3600;
            accessExpires = DateTime.UtcNow.AddSeconds(Math.Max(30, seconds - 60));
        }

        private async Task<string> AccessToken(CancellationToken token, bool force = false)
        {
            if (!force && !string.IsNullOrEmpty(accessToken) && DateTime.UtcNow < accessExpires) return accessToken;
            if (!SignedIn) throw new InvalidOperationException("Sign in to YouTube first.");
            var form = new Dictionary<string, string>
            {
                ["refresh_token"] = refreshToken, ["client_id"] = string.IsNullOrEmpty(tokenClientId) ? ActiveClientId : tokenClientId,
                ["grant_type"] = "refresh_token"
            };
            string secret = string.IsNullOrEmpty(tokenClientId) ? ActiveClientSecret : tokenClientSecret;
            if (!string.IsNullOrEmpty(secret)) form["client_secret"] = secret;
            JObject json;
            try { json = await PostForm(TokenEndpoint, form, token).ConfigureAwait(false); }
            catch (HttpFailure e) when (e.Code == 400 || e.Code == 401)
            {
                refreshToken = "";
                Save();
                throw new InvalidOperationException("YouTube access was withdrawn or expired. Sign in again.");
            }
            TakeAccessToken(json);
            return accessToken;
        }

        public bool Upload(string path, FilmYouTubeSettings settings, string fallbackTitle)
        {
            if (Working) return false;
            if (!SignedIn) { Fail("Sign in to YouTube first."); return false; }
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) { Fail("There is no movie file to upload. Export one first."); return false; }
            if (!IsUploadable(path)) { Fail("YouTube needs a video file; " + Path.GetExtension(path) + " can't be uploaded."); return false; }
            string title = string.IsNullOrWhiteSpace(settings.title) ? fallbackTitle : settings.title;
            title = (string.IsNullOrWhiteSpace(title) ? Path.GetFileNameWithoutExtension(path) : title).Trim();
            title = Clean(title, 100);
            var metadata = new JObject
            {
                ["snippet"] = new JObject
                {
                    ["title"] = title,
                    ["description"] = Clean(settings.description ?? "", 5000),
                    ["tags"] = new JArray(Tags(settings.tags).Cast<object>().ToArray()),
                    ["categoryId"] = string.IsNullOrEmpty(settings.categoryId) ? "20" : settings.categoryId
                },
                ["status"] = new JObject
                {
                    ["privacyStatus"] = settings.privacy == "public" || settings.privacy == "unlisted" ? settings.privacy : "private",
                    ["selfDeclaredMadeForKids"] = false
                }
            };
            VideoId = "";
            UploadedPath = path;
            Retries = 0;
            Begin(FilmUploadState.Uploading, "Starting upload...");
            var token = cancel.Token;
            Task.Run(() => UploadAsync(path, metadata, token));
            return true;
        }

        public static bool IsUploadable(string path)
        {
            switch (Path.GetExtension(path ?? "").ToLowerInvariant())
            {
                case ".mp4": case ".mov": case ".webm": case ".mkv": case ".avi": case ".m4v": case ".wmv": case ".flv": case ".mpg": case ".mpeg":
                    return true;
                default:
                    return false;
            }
        }

        private static string ContentType(string path)
        {
            switch (Path.GetExtension(path).ToLowerInvariant())
            {
                case ".mp4": case ".m4v": return "video/mp4";
                case ".mov": return "video/quicktime";
                case ".webm": return "video/webm";
                case ".mkv": return "video/x-matroska";
                case ".avi": return "video/x-msvideo";
                default: return "video/*";
            }
        }

        private static string Clean(string text, int max)
        {
            text = text.Replace("<", "‹").Replace(">", "›");
            return text.Length > max ? text.Substring(0, max) : text;
        }

        public static List<string> Tags(string tags)
        {
            var list = new List<string>();
            int total = 0;
            foreach (string raw in (tags ?? "").Split(','))
            {
                string tag = Clean(raw.Trim(), 100);
                if (tag.Length == 0 || list.Contains(tag)) continue;
                if (total + tag.Length > 450) break;
                total += tag.Length;
                list.Add(tag);
            }
            return list;
        }

        private async Task UploadAsync(string path, JObject metadata, CancellationToken token)
        {
            try
            {
                long total = new FileInfo(path).Length;
                BytesTotal = total;
                BytesSent = 0;
                Uri session = await StartSession(path, total, metadata, token).ConfigureAwait(false);
                int chunk = Math.Max(256 * 1024, ChunkSize / (256 * 1024) * (256 * 1024));
                var buffer = new byte[(int)Math.Min(chunk, Math.Max(1, total))];
                long offset = 0;
                int failures = 0;
                using (var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    while (true)
                    {
                        token.ThrowIfCancellationRequested();
                        string id = null;
                        try
                        {
                            if (offset < total)
                            {
                                int length = (int)Math.Min(buffer.Length, total - offset);
                                file.Position = offset;
                                int read = 0;
                                while (read < length)
                                {
                                    int n = file.Read(buffer, read, length - read);
                                    if (n <= 0) throw new IOException("The movie file got shorter while uploading.");
                                    read += n;
                                }
                                Status = $"Uploading {Mb(offset)} of {Mb(total)} MB";
                                long from = offset;
                                HttpContent Make()
                                {
                                    var content = new ByteArrayContent(buffer, 0, length);
                                    content.Headers.ContentType = new MediaTypeHeaderValue(ContentType(path));
                                    content.Headers.ContentRange = new ContentRangeHeaderValue(from, from + length - 1, total);
                                    return content;
                                }
                                (offset, id) = await SendChunk(session, Make, offset, token).ConfigureAwait(false);
                            }
                            else
                            {
                                (offset, id) = await QueryOffset(session, total, token).ConfigureAwait(false);
                                if (id == null && offset >= total) throw new HttpFailure(500, "YouTube has every byte but did not finish the video.");
                            }
                            failures = 0;
                        }
                        catch (Exception e) when (!token.IsCancellationRequested && IsTransient(e))
                        {
                            if (++failures > MaxRetries) throw new InvalidOperationException("The upload kept failing: " + e.Message);
                            Retries++;
                            float delay = RetryDelaySeconds * Mathf.Min(32f, Mathf.Pow(2f, failures - 1));
                            Status = $"Connection problem ({e.Message}); retrying in {delay:0.#}s";
                            await Task.Delay(TimeSpan.FromSeconds(delay), token).ConfigureAwait(false);
                            try { (offset, id) = await QueryOffset(session, total, token).ConfigureAwait(false); }
                            catch (Exception q) when (!token.IsCancellationRequested && IsTransient(q)) { continue; }
                        }
                        BytesSent = Math.Min(offset, total);
                        Progress = total == 0 ? 1f : BytesSent / (float)total;
                        if (id != null)
                        {
                            VideoId = id;
                            Progress = 1f;
                            Finish(FilmUploadState.Done, "Uploaded: " + VideoUrl);
                            return;
                        }
                    }
                }
            }
            catch (Exception e)
            {
                if (token.IsCancellationRequested) Finish(FilmUploadState.Cancelled, "Upload cancelled.");
                else Fail(e.Message);
            }
        }

        private async Task<Uri> StartSession(string path, long total, JObject metadata, CancellationToken token)
        {
            for (int attempt = 0; ; attempt++)
            {
                string access = await AccessToken(token, attempt > 0).ConfigureAwait(false);
                string url = UploadEndpoint + (UploadEndpoint.Contains("?") ? "&" : "?") + "uploadType=resumable&part=snippet,status";
                using (var request = new HttpRequestMessage(HttpMethod.Post, url))
                {
                    request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", access);
                    request.Headers.TryAddWithoutValidation("X-Upload-Content-Type", ContentType(path));
                    request.Headers.TryAddWithoutValidation("X-Upload-Content-Length", total.ToString(System.Globalization.CultureInfo.InvariantCulture));
                    request.Content = new StringContent(metadata.ToString(Newtonsoft.Json.Formatting.None), Encoding.UTF8, "application/json");
                    using (var response = await Http.SendAsync(request, token).ConfigureAwait(false))
                    {
                        int code = (int)response.StatusCode;
                        if (code == 401 && attempt == 0) continue;
                        string body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                        if (code < 200 || code >= 300) throw new HttpFailure(code, ErrorText(body, code));
                        var location = response.Headers.Location;
                        if (location == null) throw new HttpFailure(code, "YouTube did not open an upload session.");
                        return location.IsAbsoluteUri ? location : new Uri(new Uri(url), location);
                    }
                }
            }
        }

        private async Task<(long offset, string id)> SendChunk(Uri session, Func<HttpContent> content, long offset, CancellationToken token)
        {
            for (int attempt = 0; ; attempt++)
            {
                using (var request = new HttpRequestMessage(HttpMethod.Put, session) { Content = content() })
                {
                    request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await AccessToken(token, attempt > 0).ConfigureAwait(false));
                    using (var response = await Http.SendAsync(request, token).ConfigureAwait(false))
                    {
                        int code = (int)response.StatusCode;
                        if (code == 401 && attempt == 0) continue;
                        return await ReadProgress(response, offset).ConfigureAwait(false);
                    }
                }
            }
        }

        private async Task<(long offset, string id)> QueryOffset(Uri session, long total, CancellationToken token)
        {
            using (var request = new HttpRequestMessage(HttpMethod.Put, session) { Content = new ByteArrayContent(new byte[0]) })
            {
                request.Content.Headers.ContentRange = new ContentRangeHeaderValue(total);
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await AccessToken(token).ConfigureAwait(false));
                using (var response = await Http.SendAsync(request, token).ConfigureAwait(false))
                    return await ReadProgress(response, 0).ConfigureAwait(false);
            }
        }

        private static async Task<(long offset, string id)> ReadProgress(HttpResponseMessage response, long fallback)
        {
            int code = (int)response.StatusCode;
            string body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            if (code == 200 || code == 201)
            {
                string id = null;
                try { id = (string)JObject.Parse(body)["id"]; }
                catch (Exception swallowed) { Log.Chatty($"FilmYouTube.ReadProgress shrugged off {swallowed.GetType().Name}: {swallowed.Message}"); }
                if (string.IsNullOrEmpty(id)) throw new HttpFailure(code, "YouTube finished the upload but gave no video id.");
                return (long.MaxValue, id);
            }
            if (code == 308)
            {
                long next = 0;
                if (response.Headers.TryGetValues("Range", out var values))
                {
                    string range = values.FirstOrDefault() ?? "";
                    int dash = range.LastIndexOf('-');
                    if (dash >= 0 && long.TryParse(range.Substring(dash + 1), out long last)) next = last + 1;
                }
                return (next, null);
            }
            throw new HttpFailure(code, ErrorText(body, code));
        }

        private static bool IsTransient(Exception e)
        {
            if (e is HttpFailure http) return http.Code >= 500 || http.Code == 429 || http.Code == 408;
            return e is HttpRequestException || e is IOException || e is SocketException || e is WebException ||
                   e is TaskCanceledException;
        }

        private static string Mb(long bytes) => (bytes / 1048576.0).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);

        public void Cancel()
        {
            lock (gate) cancel?.Cancel();
        }

        public bool TakeFinished()
        {
            lock (gate)
            {
                if (!finishedPending) return false;
                finishedPending = false;
                return true;
            }
        }

        private void Begin(FilmUploadState state, string status)
        {
            lock (gate)
            {
                cancel?.Dispose();
                cancel = new CancellationTokenSource();
                finishedPending = false;
                Error = "";
                Progress = 0f;
                Status = status;
                State = state;
            }
        }

        private void Finish(FilmUploadState state, string status)
        {
            lock (gate)
            {
                Status = status;
                State = state;
                finishedPending = true;
            }
        }

        private void Fail(string message)
        {
            lock (gate)
            {
                Error = message;
                Status = message;
                State = FilmUploadState.Failed;
                finishedPending = true;
            }
        }

        public void Dispose() => Cancel();

        private sealed class HttpFailure : Exception
        {
            public readonly int Code;
            public HttpFailure(int code, string message) : base(message) { Code = code; }
        }

        private static async Task<JObject> PostForm(string url, Dictionary<string, string> form, CancellationToken token)
        {
            using (var content = new FormUrlEncodedContent(form))
            using (var response = await Http.PostAsync(url, content, token).ConfigureAwait(false))
            {
                string body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                int code = (int)response.StatusCode;
                if (code < 200 || code >= 300) throw new HttpFailure(code, ErrorText(body, code));
                return JObject.Parse(body);
            }
        }

        private static string ErrorText(string body, int code)
        {
            try
            {
                var json = JObject.Parse(body);
                var error = json["error"];
                if (error is JObject obj) return $"YouTube error {code}: {(string)obj["message"]}";
                if (error != null) return $"Google error {code}: {(string)json["error_description"] ?? (string)error}";
            }
            catch (Exception swallowed) { Log.Chatty($"FilmYouTube.ErrorText shrugged off {swallowed.GetType().Name}: {swallowed.Message}"); }
            return $"YouTube answered {code}.";
        }

        private static string RandomToken(int bytes)
        {
            var data = new byte[bytes];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(data);
            return Base64Url(data);
        }

        private static string Base64Url(byte[] data) => Convert.ToBase64String(data).TrimEnd('=').Replace('+', '-').Replace('/', '_');

        private static string Query(Dictionary<string, string> values) =>
            string.Join("&", values.Select(p => Uri.EscapeDataString(p.Key) + "=" + Uri.EscapeDataString(p.Value ?? "")));

        public static Dictionary<string, string> ParseQuery(string query)
        {
            var result = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (string part in (query ?? "").TrimStart('?').Split('&'))
            {
                if (part.Length == 0) continue;
                int eq = part.IndexOf('=');
                string key = Uri.UnescapeDataString((eq >= 0 ? part.Substring(0, eq) : part).Replace('+', ' '));
                string value = eq >= 0 ? Uri.UnescapeDataString(part.Substring(eq + 1).Replace('+', ' ')) : "";
                result[key] = value;
            }
            return result;
        }
    }

    public static class FilmFileDialog
    {
        public enum Kind { Open, Save, Folder }

        public static Func<Kind, string, string> Responder;

        public static bool Supported =>
            Application.platform == RuntimePlatform.WindowsPlayer || Application.platform == RuntimePlatform.WindowsEditor;

        private static int busy;
        public static bool Busy => Volatile.Read(ref busy) != 0;

        public static string OpenTitle { get; private set; }

        private static readonly object Gate = new object();
        private static readonly List<(Action<string> done, string path)> Results = new List<(Action<string>, string)>();

        public static void Pump()
        {
            List<(Action<string> done, string path)> ready = null;
            lock (Gate)
            {
                if (Results.Count == 0) return;
                ready = new List<(Action<string>, string)>(Results);
                Results.Clear();
            }
            foreach (var (done, path) in ready)
            {
                try { done?.Invoke(path); }
                catch (Exception e) { Log.Error("[GPhys Filmmaker] File dialog callback failed: " + e); }
            }
        }

        private static void Deliver(Action<string> done, string path)
        {
            lock (Gate) Results.Add((done, path));
        }

        public static bool OpenFile(string title, string initialFolder, Action<string> done, params (string name, string patterns)[] filters) =>
            Start(Kind.Open, title, initialFolder, null, null, filters, done);

        public static bool SaveFile(string title, string initialFolder, string defaultName, string defaultExtension, Action<string> done,
            params (string name, string patterns)[] filters) =>
            Start(Kind.Save, title, initialFolder, defaultName, defaultExtension, filters, done);

        public static bool PickFolder(string title, string initialFolder, Action<string> done) =>
            Start(Kind.Folder, title, initialFolder, null, null, null, done);

        private static bool Start(Kind kind, string title, string initialFolder, string defaultName, string defaultExtension,
            (string name, string patterns)[] filters, Action<string> done)
        {
            if (Responder != null)
            {
                Deliver(done, Responder(kind, title));
                return true;
            }
            if (!Supported) return false;
            if (Interlocked.CompareExchange(ref busy, 1, 0) != 0) return false;
            OpenTitle = title;
            IntPtr owner = FindGameWindow();
            if (!string.IsNullOrEmpty(initialFolder) && !Directory.Exists(initialFolder)) initialFolder = null;
            var thread = new Thread(() =>
            {
                string result = null;
                bool ole = false;
                try
                {
                    ole = OleInitialize(IntPtr.Zero) >= 0;
                    result = kind == Kind.Folder
                        ? ShowFolder(owner, title, initialFolder)
                        : ShowFile(kind, owner, title, initialFolder, defaultName, defaultExtension, filters);
                }
                catch (Exception e)
                {
                    Log.Warn("[GPhys Filmmaker] File dialog failed: " + e.Message);
                }
                finally
                {
                    if (ole) OleUninitialize();
                    OpenTitle = null;
                    Volatile.Write(ref busy, 0);
                    Deliver(done, result);
                }
            }) { IsBackground = true, Name = "Filmmaker file dialog" };
            try { thread.SetApartmentState(ApartmentState.STA); }
            catch (Exception swallowed) { Log.Chatty($"FilmFileDialog.Start shrugged off {swallowed.GetType().Name}: {swallowed.Message}"); }
            thread.Start();
            return true;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct OpenFileName
        {
            public int lStructSize;
            public IntPtr hwndOwner;
            public IntPtr hInstance;
            public string lpstrFilter;
            public IntPtr lpstrCustomFilter;
            public int nMaxCustFilter;
            public int nFilterIndex;
            public IntPtr lpstrFile;
            public int nMaxFile;
            public IntPtr lpstrFileTitle;
            public int nMaxFileTitle;
            public string lpstrInitialDir;
            public string lpstrTitle;
            public int Flags;
            public short nFileOffset;
            public short nFileExtension;
            public string lpstrDefExt;
            public IntPtr lCustData;
            public IntPtr lpfnHook;
            public IntPtr lpTemplateName;
            public IntPtr pvReserved;
            public int dwReserved;
            public int FlagsEx;
        }

        private const int OFN_OVERWRITEPROMPT = 0x2, OFN_HIDEREADONLY = 0x4, OFN_NOCHANGEDIR = 0x8, OFN_PATHMUSTEXIST = 0x800,
            OFN_FILEMUSTEXIST = 0x1000, OFN_EXPLORER = 0x80000, OFN_ENABLESIZING = 0x800000;

        [DllImport("comdlg32.dll", CharSet = CharSet.Unicode, EntryPoint = "GetOpenFileNameW", SetLastError = true)]
        private static extern bool GetOpenFileName(ref OpenFileName ofn);

        [DllImport("comdlg32.dll", CharSet = CharSet.Unicode, EntryPoint = "GetSaveFileNameW", SetLastError = true)]
        private static extern bool GetSaveFileName(ref OpenFileName ofn);

        public static string FilterString((string name, string patterns)[] filters)
        {
            var builder = new StringBuilder();
            if (filters != null)
                foreach (var (name, patterns) in filters) builder.Append(name).Append(" (").Append(patterns).Append(")\0").Append(patterns).Append('\0');
            builder.Append("All files (*.*)\0*.*\0\0");
            return builder.ToString();
        }

        private static string ShowFile(Kind kind, IntPtr owner, string title, string initialFolder, string defaultName, string defaultExtension,
            (string name, string patterns)[] filters)
        {
            const int maxChars = 4096;
            IntPtr buffer = Marshal.AllocHGlobal(maxChars * 2);
            try
            {
                var initial = new char[maxChars];
                if (!string.IsNullOrEmpty(defaultName)) defaultName.CopyTo(0, initial, 0, Math.Min(defaultName.Length, maxChars - 1));
                Marshal.Copy(initial, 0, buffer, maxChars);
                var ofn = new OpenFileName
                {
                    lStructSize = Marshal.SizeOf(typeof(OpenFileName)),
                    hwndOwner = owner,
                    lpstrFilter = FilterString(filters),
                    nFilterIndex = 1,
                    lpstrFile = buffer,
                    nMaxFile = maxChars,
                    lpstrInitialDir = initialFolder,
                    lpstrTitle = title,
                    lpstrDefExt = string.IsNullOrEmpty(defaultExtension) ? null : defaultExtension.TrimStart('.'),
                    Flags = OFN_EXPLORER | OFN_NOCHANGEDIR | OFN_HIDEREADONLY | OFN_PATHMUSTEXIST | OFN_ENABLESIZING |
                            (kind == Kind.Open ? OFN_FILEMUSTEXIST : OFN_OVERWRITEPROMPT),
                };
                bool ok = kind == Kind.Open ? GetOpenFileName(ref ofn) : GetSaveFileName(ref ofn);
                if (!ok) return null;
                string path = Marshal.PtrToStringUni(buffer);
                return string.IsNullOrEmpty(path) ? null : path;
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct BrowseInfo
        {
            public IntPtr hwndOwner;
            public IntPtr pidlRoot;
            public IntPtr pszDisplayName;
            public string lpszTitle;
            public uint ulFlags;
            public BrowseCallback lpfn;
            public IntPtr lParam;
            public int iImage;
        }

        private delegate int BrowseCallback(IntPtr hwnd, uint message, IntPtr lParam, IntPtr data);

        private const uint BIF_RETURNONLYFSDIRS = 0x1, BIF_EDITBOX = 0x10, BIF_NEWDIALOGSTYLE = 0x40;
        private const uint BFFM_INITIALIZED = 1, BFFM_SETSELECTIONW = 0x467;

        [DllImport("shell32.dll", CharSet = CharSet.Unicode, EntryPoint = "SHBrowseForFolderW")]
        private static extern IntPtr SHBrowseForFolder(ref BrowseInfo info);

        [DllImport("shell32.dll", CharSet = CharSet.Unicode, EntryPoint = "SHGetPathFromIDListW")]
        private static extern bool SHGetPathFromIDList(IntPtr pidl, StringBuilder path);

        [DllImport("ole32.dll")]
        private static extern void CoTaskMemFree(IntPtr ptr);

        [DllImport("ole32.dll")]
        private static extern int OleInitialize(IntPtr reserved);

        [DllImport("ole32.dll")]
        private static extern void OleUninitialize();

        [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "SendMessageW")]
        private static extern IntPtr SendMessage(IntPtr hwnd, uint message, IntPtr wParam, string lParam);

        private static string ShowFolder(IntPtr owner, string title, string initialFolder)
        {
            IntPtr display = Marshal.AllocHGlobal(520 * 2);
            BrowseCallback callback = (hwnd, message, lParam, data) =>
            {
                if (message == BFFM_INITIALIZED && !string.IsNullOrEmpty(initialFolder)) SendMessage(hwnd, BFFM_SETSELECTIONW, (IntPtr)1, initialFolder);
                return 0;
            };
            try
            {
                var info = new BrowseInfo
                {
                    hwndOwner = owner,
                    pszDisplayName = display,
                    lpszTitle = title,
                    ulFlags = BIF_RETURNONLYFSDIRS | BIF_NEWDIALOGSTYLE | BIF_EDITBOX,
                    lpfn = callback,
                };
                IntPtr pidl = SHBrowseForFolder(ref info);
                if (pidl == IntPtr.Zero) return null;
                var path = new StringBuilder(1024);
                bool ok = SHGetPathFromIDList(pidl, path);
                CoTaskMemFree(pidl);
                return ok && path.Length > 0 ? path.ToString() : null;
            }
            finally
            {
                GC.KeepAlive(callback);
                Marshal.FreeHGlobal(display);
            }
        }

        private delegate bool EnumWindowsProc(IntPtr hwnd, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumWindowsProc callback, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint processId);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "GetClassNameW")]
        private static extern int GetClassName(IntPtr hwnd, StringBuilder name, int max);

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr hwnd);

        [DllImport("user32.dll")]
        private static extern IntPtr GetActiveWindow();

        public static IntPtr FindGameWindow()
        {
            if (!Supported) return IntPtr.Zero;
            try
            {
                uint pid = (uint)Process.GetCurrentProcess().Id;
                IntPtr found = IntPtr.Zero;
                var name = new StringBuilder(64);
                EnumWindows((hwnd, _) =>
                {
                    GetWindowThreadProcessId(hwnd, out uint owner);
                    if (owner != pid || !IsWindowVisible(hwnd)) return true;
                    name.Length = 0;
                    GetClassName(hwnd, name, name.Capacity);
                    if (name.ToString() != "UnityWndClass") return true;
                    found = hwnd;
                    return false;
                }, IntPtr.Zero);
                return found != IntPtr.Zero ? found : GetActiveWindow();
            }
            catch (Exception)
            {
                return IntPtr.Zero;
            }
        }
    }
}
