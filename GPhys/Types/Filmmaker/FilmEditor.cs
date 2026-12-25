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
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GPhys.Types.Filmmaker
{
    public enum FilmMode
    {
        Closed,
        Editor,
        Countdown,
        Recording,
        Exporting
    }

    [DefaultExecutionOrder(100)]
    public sealed class FilmmakerController : MonoBehaviour
    {
        public static FilmmakerController Instance { get; private set; }

        public const KeyCode ToggleKey = KeyCode.F9;
        private const int MaxUndo = 64;
        private const float AutosaveInterval = 120f;

        public IFilmHost Host { get; private set; }
        public FilmProject Project { get; private set; }
        public string ProjectFolder { get; private set; }
        public FilmLibrary Library { get; private set; }
        public FilmPlayback Playback { get; private set; }
        public FilmScene Scene { get; private set; }
        public FilmRecorder Recorder { get; private set; }
        public FilmExportJob Export { get; private set; }
        public FilmEditorUI UI { get; private set; }
        public FilmAudioPreview AudioPreview { get; private set; }
        public FilmMapLoader Maps { get; private set; }
        public FilmYouTube YouTube { get; private set; }
        public FilmRenderResult LastRender { get; private set; }
        public FilmVideoPreview Preview { get; private set; }
        public event Action<FilmYouTube> YouTubeFinished;
        public event Action<FilmRenderResult> RenderFinished;
        public FilmMode Mode { get; private set; } = FilmMode.Closed;
        public bool Dirty { get; private set; }
        public string LastMessage { get; private set; } = "";
        public float LastMessageTime { get; private set; }
        public string FfmpegPath { get; set; }
        public string ConfiguredFfmpeg { get; set; } = "";

        public float Playhead;
        public bool Playing;
        public float PlaybackRate = 1f;
        public bool Loop;
        public FilmViewMode ViewMode = FilmViewMode.Scene;
        public string ViewCameraId = "";
        public bool ShowGizmos = true;

        private readonly List<(string label, string json)> undo = new List<(string, string)>();
        private readonly List<(string label, string json)> redo = new List<(string, string)>();
        private string lastUndoLabel;
        private float lastUndoTime;
        private float countdownEnd;
        private FilmListenerCapture listenerCapture;
        private readonly FilmLiveHider liveHider = new FilmLiveHider();
        public int LiveHiddenCount => liveHider.HiddenCount;
        private string recordingMap = "";
        private string frameMapWhenShown;
        private float nextAutosave;
        private bool exportWasPresenting;
        private readonly List<string> loadWarnings = new List<string>();
        private int takeCounter;
        private FilmMcpBridge mcp;

        public IReadOnlyList<string> LoadWarnings => loadWarnings;
        public bool CanUndo => undo.Count > 0;
        public bool CanRedo => redo.Count > 0;
        public string UndoLabel => undo.Count > 0 ? undo[undo.Count - 1].label : "";
        public string RedoLabel => redo.Count > 0 ? redo[redo.Count - 1].label : "";
        public float CountdownRemaining => Mathf.Max(0f, countdownEnd - Time.unscaledTime);

        public static FilmmakerController Create(IFilmHost host)
        {
            if (Instance != null) return Instance;
            var go = new GameObject("GPhys Filmmaker");
            if (Application.isPlaying) DontDestroyOnLoad(go);
            var controller = go.AddComponent<FilmmakerController>();
            controller.Initialize(host);
            return controller;
        }

        private void Initialize(IFilmHost host)
        {
            Instance = this;
            Host = host;
            FilmMotionLibrary.Host = host;
            FilmMotionLibrary.Clear();
            Library = new FilmLibrary(host);
            Playback = new FilmPlayback(Library) { Host = host };
            Scene = new FilmScene(host, Playback);
            UI = new FilmEditorUI(this);
            AudioPreview = new FilmAudioPreview(this);
            Maps = new FilmMapLoader(host);
            Maps.Switching += (from, to) => Scene?.RestoreEnvironment();
            Maps.Switched += OnMapShown;
            Maps.MapLoaded += id => Message(Maps.TitleOf(id) + " is loaded and cached.");
            Maps.MapFailed += (id, error) => Message("Could not load " + Maps.TitleOf(id, MapTitleFromProject(id)) + ": " + error);
            YouTube = new FilmYouTube(host.DataRoot);
            LoadPreferences();
            NewProject(false);
            if (Environment.GetCommandLineArgs().Contains("-gphysFilmMcp"))
                mcp = new FilmMcpBridge(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GPhys", "FilmMcp"));
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (Mode == FilmMode.Recording) StopRecording();
            CloseInternal();
            ClosePreview();
            LastRender?.Release();
            LastRender = null;
            Maps?.Dispose();
            YouTube?.Dispose();
            Playback?.Destroy();
            Scene?.Destroy();
            Library?.Clear();
        }

        public void Message(string text)
        {
            LastMessage = text;
            LastMessageTime = Time.unscaledTime;
            Log.Info("[GPhys Filmmaker] " + text);
        }

        public void Toggle()
        {
            switch (Mode)
            {
                case FilmMode.Closed: Open(); break;
                case FilmMode.Editor: Close(); break;
                case FilmMode.Countdown: CancelRecording(); break;
                case FilmMode.Recording: StopRecording(); break;
            }
        }

        public void Open()
        {
            if (Mode != FilmMode.Closed) return;
            FfmpegPath = FilmFfmpeg.Find(ConfiguredFfmpeg, Host.DataRoot);
            EnterEditor();
            nextAutosave = Time.unscaledTime + AutosaveInterval;
            Message(Host.IsVR
                ? "Filmmaker opened on your monitor. Ctrl+R records; in the headset, hold B and Y together to start or stop a take."
                : "Filmmaker opened. Press F9 to close, Ctrl+R to record.");
        }

        public void Close()
        {
            if (Mode == FilmMode.Exporting) CancelExport();
            if (Dirty && !string.IsNullOrEmpty(ProjectFolder)) TrySave(true);
            CloseInternal();
        }

        private void CloseInternal()
        {
            if (Mode == FilmMode.Closed) return;
            ExitEditorVisuals();
            ClosePreview();
            Mode = FilmMode.Closed;
            if (Maps != null && (Maps.CachedCount > 0 || Maps.ActiveId != FilmMapLoader.BaseId || Maps.Busy)) _ = Maps.UnloadAll();
        }

        private void EnterEditor()
        {
            Mode = FilmMode.Editor;
            gibInEditor = false;
            Scene.Create();
            Recorder?.Exclude(Scene.Root);
            Playback.SetAllVisible(true);
            Playback.Sync(Project);
            if (Project.environment.hideLiveEntities) liveHider.Hide(Host, Playback.Root, Scene.Root);
            Host.SetWorldFrozen(Project.environment.freezeWorld);
            Host.SetGameInputBlocked(true);
            Scene.SetPresenting(true);
            Evaluate();
        }

        private void ExitEditorVisuals()
        {
            Playing = false;
            AudioPreview.StopAll();
            Scene.SetPresenting(false);
            Scene.RestoreEnvironment();
            Scene.SetLightsVisible(false);
            Scene.PostFx?.Apply(Project.effects, 0f, null, false);
            Playback.SetAllVisible(false);
            liveHider.Restore();
            Host.SetWorldFrozen(false);
            Host.SetGameInputBlocked(false);
        }

        public static float GestureHoldSeconds = 0.8f;
        private float gestureHeldFor;
        private bool gestureFired;

        private void UpdateRecordGesture()
        {
            bool held = false;
            if (Host.IsVR && (Mode == FilmMode.Editor || Mode == FilmMode.Recording || Mode == FilmMode.Countdown))
            {
                try { held = Host.RecordGestureHeld; }
                catch (Exception) { held = false; }
            }
            if (!held)
            {
                gestureHeldFor = 0f;
                gestureFired = false;
                return;
            }
            gestureHeldFor += Time.unscaledDeltaTime;
            if (gestureFired || gestureHeldFor < GestureHoldSeconds) return;
            gestureFired = true;
            switch (Mode)
            {
                case FilmMode.Editor:
                    if (!UI.ModalOpen) StartRecording(true);
                    break;
                case FilmMode.Countdown:
                    CancelRecording();
                    Host.Notify("Filmmaker: take cancelled.");
                    break;
                case FilmMode.Recording:
                    StopRecording();
                    Host.Notify("Filmmaker: take saved. It is in the editor on your monitor.");
                    break;
            }
        }

        private void Update()
        {
            FilmFileDialog.Pump();
            mcp?.Poll(this);
            UpdateRecordGesture();
            Preview?.Update();
            if (YouTube != null && YouTube.TakeFinished()) OnYouTubeFinished();
            switch (Mode)
            {
                case FilmMode.Editor:
                    UpdateEditor();
                    break;
                case FilmMode.Countdown:
                    if (Time.unscaledTime >= countdownEnd) BeginRecordingNow();
                    else
                    {
                        try { FilmRecorder.Prewarm(Host, Project.record); }
                        catch (Exception e) { Log.Warn("[GPhys Filmmaker] Preparing the take failed: " + e.Message); }
                    }
                    break;
                case FilmMode.Recording:
                    if (gibTake) UpdateGibTake();
                    break;
                case FilmMode.Exporting:
                    UpdateExport();
                    break;
            }
        }

        private bool tickFailed;

        private void LateUpdate()
        {
            if (Mode != FilmMode.Recording || Recorder == null) return;
            try { Recorder.Tick(Time.realtimeSinceStartupAsDouble); }
            catch (Exception e)
            {
                if (!tickFailed) Log.Exception(e);
                tickFailed = true;
            }
        }

        private void UpdateEditor()
        {
            UI.Tick(Time.unscaledDeltaTime);
            if (Playing)
            {
                float previous = Playhead;
                Playhead += Time.unscaledDeltaTime * PlaybackRate;
                float end = Mathf.Max(0.1f, Project.duration);
                if (Playhead >= end)
                {
                    if (Loop) { Playhead = 0f; AudioPreview.StopAll(); }
                    else { Playhead = end; Playing = false; }
                }
                if (Playing) AudioPreview.Advance(previous, Playhead);
                else AudioPreview.StopAll();
            }
            Evaluate();
            AudioPreview.Update(Playhead);
            if (Dirty && Time.unscaledTime >= nextAutosave)
            {
                nextAutosave = Time.unscaledTime + AutosaveInterval;
                TrySave(true);
            }
        }

        public void Evaluate()
        {
            if (Mode != FilmMode.Editor && Mode != FilmMode.Exporting) return;
            Project.view.playhead = Playhead;
            if (Mode == FilmMode.Editor) Maps.Apply(Project, Playhead);
            Playback.Evaluate(Project, Playhead);
            Scene.Apply(Project, Playhead, Scene.ResolveCamera(Project, Playhead, ViewMode, ViewCameraId));
        }

        public void SetPlaying(bool playing)
        {
            if (Playing == playing) return;
            Playing = playing;
            if (!playing) AudioPreview.StopAll();
            else
            {
                if (Playhead >= Project.duration - 0.01f) Playhead = 0f;
                AudioPreview.StartAt(Playhead);
            }
        }

        public void Seek(float time)
        {
            Playhead = Mathf.Clamp(time, 0f, Mathf.Max(0.1f, Project.duration));
            if (Playing) AudioPreview.StartAt(Playhead);
        }

        public float FrameDuration => 1f / Mathf.Max(1f, Project.render.fps);

        public void StepFrames(int frames)
        {
            SetPlaying(false);
            float frame = FrameDuration;
            Seek(Mathf.Round(Playhead / frame) * frame + frames * frame);
        }

        public void RecordUndo(string label)
        {
            float now = Time.unscaledTime;
            if (label == lastUndoLabel && now - lastUndoTime < 0.75f)
            {
                lastUndoTime = now;
                Dirty = true;
                return;
            }
            lastUndoLabel = label;
            lastUndoTime = now;
            undo.Add((label, Project.ToJson()));
            if (undo.Count > MaxUndo) undo.RemoveAt(0);
            redo.Clear();
            Dirty = true;
        }

        public void Undo()
        {
            if (undo.Count == 0) return;
            var step = undo[undo.Count - 1];
            undo.RemoveAt(undo.Count - 1);
            redo.Add((step.label, Project.ToJson()));
            RestoreSnapshot(step.json);
            Message("Undo " + step.label);
        }

        public void Redo()
        {
            if (redo.Count == 0) return;
            var step = redo[redo.Count - 1];
            redo.RemoveAt(redo.Count - 1);
            undo.Add((step.label, Project.ToJson()));
            RestoreSnapshot(step.json);
            Message("Redo " + step.label);
        }

        public void RevertToLastUndo()
        {
            if (undo.Count == 0) return;
            var step = undo[undo.Count - 1];
            undo.RemoveAt(undo.Count - 1);
            RestoreSnapshot(step.json);
        }

        private void RestoreSnapshot(string json)
        {
            var restored = FilmProject.FromJson(json);
            foreach (var sound in restored.sounds)
            {
                var old = Project.sounds.Find(s => s.id == sound.id);
                if (old != null) sound.sourceLength = old.sourceLength;
            }
            Project = restored;
            lastUndoLabel = null;
            Dirty = true;
            Playback.Sync(Project);
            UI.OnProjectReplaced();
            Evaluate();
        }

        public void NewProject(bool keepOpen = true)
        {
            if (Mode == FilmMode.Recording || Mode == FilmMode.Exporting) return;
            Playback.Clear();
            Library.Clear();
            Project = new FilmProject
            {
                name = "Untitled",
                created = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)
            };
            Project.render.fps = 30f;
            ProjectFolder = null;
            undo.Clear();
            redo.Clear();
            loadWarnings.Clear();
            Dirty = false;
            Playhead = 0f;
            takeCounter = 0;
            UI?.OnProjectReplaced();
            if (keepOpen && Mode == FilmMode.Editor)
            {
                Playback.Sync(Project);
                Evaluate();
            }
        }

        public bool OpenProject(string folder)
        {
            if (Mode == FilmMode.Recording || Mode == FilmMode.Exporting) return false;
            try
            {
                Playback.Clear();
                loadWarnings.Clear();
                var project = FilmProjectStore.Load(folder, Library, loadWarnings);
                Project = project;
                ProjectFolder = folder;
                undo.Clear();
                redo.Clear();
                Dirty = false;
                Playhead = Mathf.Clamp(project.view.playhead, 0f, project.duration);
                takeCounter = project.recordings.Count;
                FilmProjectStore.AddRecent(Host.DataRoot, folder);
                Playback.Sync(Project);
                UI.OnProjectReplaced();
                Evaluate();
                Message(loadWarnings.Count == 0 ? $"Opened {project.name}." : $"Opened {project.name} with {loadWarnings.Count} warning(s).");
                return true;
            }
            catch (Exception e)
            {
                Message("Could not open project: " + e.Message);
                Log.Exception(e);
                NewProject();
                return false;
            }
        }

        public bool SaveProject() => TrySave(false);

        public bool SaveProjectAs(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return false;
            string oldFolder = ProjectFolder;
            Project.name = name.Trim();
            string folder = FilmProjectStore.UniqueFolder(Host.DataRoot, Project.name);
            if (!string.IsNullOrEmpty(oldFolder)) CopyProjectFiles(oldFolder, folder);
            ProjectFolder = folder;
            return TrySave(false);
        }

        public bool SaveProjectTo(string folder)
        {
            if (string.IsNullOrWhiteSpace(folder)) return false;
            folder = Path.GetFullPath(folder);
            string oldFolder = ProjectFolder;
            Project.name = Path.GetFileName(folder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            if (!string.IsNullOrEmpty(oldFolder) && !string.Equals(Path.GetFullPath(oldFolder), folder, StringComparison.OrdinalIgnoreCase))
                CopyProjectFiles(oldFolder, folder);
            ProjectFolder = folder;
            return TrySave(false);
        }

        private static void CopyProjectFiles(string from, string to)
        {
            foreach (string sub in new[] { "recordings", "sounds", "assets" })
            {
                string source = Path.Combine(from, sub);
                if (!Directory.Exists(source)) continue;
                string target = Path.Combine(to, sub);
                Directory.CreateDirectory(target);
                foreach (string file in Directory.GetFiles(source)) File.Copy(file, Path.Combine(target, Path.GetFileName(file)), true);
            }
        }

        private bool TrySave(bool auto)
        {
            if (Mode == FilmMode.Recording) return false;
            try
            {
                if (string.IsNullOrEmpty(ProjectFolder)) ProjectFolder = FilmProjectStore.UniqueFolder(Host.DataRoot, Project.name);
                FilmProjectStore.Save(Project, ProjectFolder, Library, Host.DataRoot);
                Dirty = false;
                if (!auto) Message("Saved " + Project.name + " to " + ProjectFolder);
                return true;
            }
            catch (Exception e)
            {
                Message((auto ? "Autosave failed: " : "Save failed: ") + e.Message);
                Log.Exception(e);
                return false;
            }
        }

        public void StartRecording()
        {
            StartRecording(false);
        }

        public static int VrCountdownSeconds = 5;

        private void StartRecording(bool fromHeadset)
        {
            if (Mode != FilmMode.Editor && Mode != FilmMode.Closed) return;
            if (Mode == FilmMode.Editor) ExitEditorVisuals();
            int countdown = Mathf.Clamp(Project.record.countdownSeconds, 0, 10);
            if (Host.IsVR && !fromHeadset) countdown = Mathf.Max(countdown, VrCountdownSeconds);
            if (Host.IsVR) Host.Notify(countdown > 0 ? $"Filmmaker: recording in {countdown}s. Hold B and Y to stop." : "Filmmaker: recording. Hold B and Y to stop.");
            if (countdown > 0)
            {
                Mode = FilmMode.Countdown;
                countdownEnd = Time.unscaledTime + countdown;
            }
            else BeginRecordingNow();
        }

        private void BeginRecordingNow() => BeginRecordingNow(null);

        private void BeginRecordingNow(string takeName)
        {
            Mode = FilmMode.Recording;
            recordingMap = Maps.ActiveId;
            Recorder = new FilmRecorder(Host, Project.record);
            Recorder.Exclude(Playback.Root);
            Recorder.Exclude(Scene.Root);
            Recorder.Exclude(FilmTemplates.Container);
            Recorder.Exclude(transform);
            if (Project.record.recordAudioEvents) FilmAudioPatches.Apply();
            takeCounter++;
            string id = Project.NewId("rec");
            Recorder.Begin(Time.realtimeSinceStartupAsDouble, string.IsNullOrEmpty(takeName) ? "Take " + takeCounter : takeName);
            Recorder.Recording.id = id;
            if (Project.record.recordLiveMix)
            {
                var listener = Object.FindFirstObjectByType<AudioListener>();
                string path = Path.Combine(Host.DataRoot, "Temp", id + "_" + Guid.NewGuid().ToString("N").Substring(0, 8) + "_mix.wav");
                try { listenerCapture = FilmListenerCapture.Attach(listener, path); }
                catch (Exception e) { Message("Live audio capture unavailable: " + e.Message); }
            }
            Message("Recording " + Recorder.Recording.name + ". Press F9 to stop, Esc to discard.");
        }

        public void StopRecording()
        {
            if (Mode == FilmMode.Countdown) { CancelRecording(); return; }
            if (Mode != FilmMode.Recording) return;
            gibTake = false;
            tickFailed = false;
            FilmTake take = null;
            if (Recorder != null)
            {
                try { take = Recorder.End(Time.realtimeSinceStartupAsDouble); }
                catch (Exception e)
                {
                    Log.Exception(e);
                    Message("The take could not be finished: " + e.Message);
                    try { Recorder.Cancel(); } catch (Exception swallowed) { Log.Chatty($"FilmmakerController.StopRecording shrugged off {swallowed.GetType().Name}: {swallowed.Message}"); }
                    take = null;
                }
            }
            Recorder = null;
            FinishGibs();
            string liveMix = null;
            if (listenerCapture != null)
            {
                try { liveMix = listenerCapture.Stop(); }
                catch (Exception e) { Log.Warn("[GPhys Filmmaker] Live audio capture did not stop cleanly: " + e.Message); }
                listenerCapture = null;
            }
            try
            {
                if (take != null) take.recording.liveMixPath = liveMix;
                else if (!string.IsNullOrEmpty(liveMix) && File.Exists(liveMix)) File.Delete(liveMix);
                AddTake(take);
            }
            catch (Exception e)
            {
                Log.Exception(e);
                Message("The take was recorded but could not be added: " + e.Message);
            }
            EnterEditor();
        }

        private void AddTake(FilmTake take)
        {
            if (take == null) return;
            if (take.recording.FrameCount < 2)
            {
                take.DestroyTemplates();
                Message("Recording was too short and was discarded.");
                return;
            }
            RecordUndo("Record " + take.recording.name);
            Library.Add(take);
            var reference = new FilmRecordingRef
            {
                id = take.recording.id,
                name = take.recording.name,
                duration = take.recording.Duration,
                sampleRate = take.recording.sampleRate,
                trackCount = take.recording.tracks.Count,
                audioEventCount = take.recording.audioEvents.Count,
                created = take.recording.created,
                sceneName = take.recording.sceneName,
                hasLiveMix = !string.IsNullOrEmpty(take.recording.liveMixPath)
            };
            Project.recordings.Add(reference);
            float start = 0f;
            foreach (var existing in Project.clips)
            {
                var r = Project.FindRecording(existing.recordingId);
                if (r != null) start = Mathf.Max(start, existing.End(r.duration));
            }
            var clip = new FilmRecordingClip { id = Project.NewId("clip"), recordingId = reference.id, name = reference.name, start = start };
            Project.clips.Add(clip);
            if (Project.MapAt(clip.start) != (recordingMap ?? ""))
            {
                if (Project.mapCues.Count == 0 && clip.start <= 0f)
                {
                    Project.startMapId = recordingMap ?? "";
                    Project.startMapTitle = Maps.TitleOf(recordingMap);
                }
                else Project.mapCues.Add(new FilmMapCue { id = Project.NewId("map"), mapId = recordingMap ?? "", title = Maps.TitleOf(recordingMap), start = clip.start });
            }
            if (Project.shots.Count == 0)
            {
                var pov = take.recording.tracks.Find(t => t.kind == FilmTrackKind.Camera);
                if (pov != null)
                {
                    var camera = new FilmCameraData { id = Project.NewId("cam"), name = "Player View" };
                    camera.attach = new FilmAttachment { ownerId = clip.id, trackId = pov.id, node = 0, followRotation = true };
                    Project.cameras.Add(camera);
                    Project.shots.Add(new FilmShot { id = Project.NewId("shot"), name = "Shot 1", start = clip.start, duration = reference.duration, cameraId = camera.id });
                }
            }
            Project.duration = Mathf.Max(Project.duration, Project.ContentEnd());
            Playhead = clip.start;
            Message($"Recorded {reference.name}: {reference.duration:0.0}s, {reference.trackCount} tracks, {reference.audioEventCount} sounds.");
        }

        public void CancelRecording()
        {
            if (Mode == FilmMode.Recording)
            {
                gibTake = false;
                tickFailed = false;
                try { Recorder?.Cancel(); }
                catch (Exception e) { Log.Exception(e); }
                Recorder = null;
                FinishGibs();
                if (listenerCapture != null)
                {
                    string path = listenerCapture.Stop();
                    try { if (File.Exists(path)) File.Delete(path); } catch (Exception swallowed) { Log.Chatty($"FilmmakerController.CancelRecording shrugged off {swallowed.GetType().Name}: {swallowed.Message}"); }
                    listenerCapture = null;
                }
                Message("Recording discarded.");
            }
            if (Mode == FilmMode.Countdown) FilmRecorder.DiscardPrewarm();
            if (Mode == FilmMode.Recording || Mode == FilmMode.Countdown) EnterEditor();
        }

        public static float GibLeadIn = 0.6f;
        public static float GibTakeSeconds = 4f;

        private bool gibTake;
        private bool gibInEditor;
        public bool GibTakeInEditor => gibInEditor && Mode == FilmMode.Recording;
        private bool gibDone;
        private bool gibsUsed;
        private GameObject gibTarget;
        private FilmGib gibKind;
        private double gibTakeStart;

        public bool GibTakeRunning => gibTake;

        public string GibPlayer(GameObject player, FilmGib gib, string label = null)
        {
            string reason = Host.GibUnavailableReason;
            if (reason != null) return reason;
            if (player == null) return "That player is not here any more.";
            if (Mode == FilmMode.Recording) return DoGib(player, gib);
            if (Mode != FilmMode.Editor) return "Open the editor first.";
            Playing = false;
            AudioPreview.StopAll();
            liveHider.Restore();
            Host.SetWorldFrozen(false);
            gibInEditor = true;
            gibTarget = player;
            gibKind = gib;
            gibDone = false;
            gibTake = true;
            string who = string.IsNullOrEmpty(label) ? FilmTemplates.CleanName(player.name) : label;
            BeginRecordingNow("Gib " + who + " (" + GibName(gib) + ")");
            gibTakeStart = Time.realtimeSinceStartupAsDouble;
            Message($"Recording {who} getting gibbed ({GibName(gib).ToLowerInvariant()}). The take stops by itself, or press F9 or Stop.");
            return null;
        }

        public static string GibName(FilmGib gib)
        {
            switch (gib)
            {
                case FilmGib.Explode: return "Blown up";
                case FilmGib.RipInHalf: return "Ripped in half";
                case FilmGib.Head: return "Head off";
                case FilmGib.LeftArm: return "Left arm off";
                default: return "Right arm off";
            }
        }

        private string DoGib(GameObject player, FilmGib gib)
        {
            if (player == null) return "That player is not here any more.";
            string error;
            try
            {
                if (!Host.GibPlayer(player, gib, out error)) return string.IsNullOrEmpty(error) ? "It didn't work." : error;
            }
            catch (Exception e) { return e.Message; }
            gibsUsed = true;
            return null;
        }

        private void UpdateGibTake()
        {
            double elapsed = Time.realtimeSinceStartupAsDouble - gibTakeStart;
            if (!gibDone && elapsed >= GibLeadIn)
            {
                gibDone = true;
                string error = DoGib(gibTarget, gibKind);
                if (error != null)
                {
                    CancelRecording();
                    Message("Could not gib: " + error);
                    return;
                }
            }
            if (gibDone && elapsed >= Mathf.Max(GibLeadIn + 0.5f, GibTakeSeconds)) StopRecording();
        }

        private void FinishGibs()
        {
            gibTarget = null;
            if (!gibsUsed) return;
            gibsUsed = false;
            try { Host.EndGibs(); }
            catch (Exception e) { Log.Warn("[GPhys Filmmaker] Could not undo the gibbing: " + e.Message); }
        }

        public void StartExport()
        {
            if (Mode != FilmMode.Editor) return;
            SetPlaying(false);
            FfmpegPath = FilmFfmpeg.Find(ConfiguredFfmpeg, Host.DataRoot);
            if (Dirty && !string.IsNullOrEmpty(ProjectFolder)) TrySave(true);
            Export = new FilmExportJob(new FilmExportRequest
            {
                project = Project, library = Library, playback = Playback, scene = Scene, host = Host,
                projectFolder = ProjectFolder, ffmpegPath = FfmpegPath, maps = Maps
            });
            Maps.Preload(Project);
            ClosePreview();
            Mode = FilmMode.Exporting;
            exportWasPresenting = true;
            Scene.SetPresenting(false);
            if (!Export.Begin())
            {
                Message("Export failed: " + Export.Error);
                FinishExport();
                return;
            }
            Message("Exporting " + Path.GetFileName(Export.OutputPath));
        }

        private void UpdateExport()
        {
            if (Export == null) { FinishExport(); return; }
            var budget = System.Diagnostics.Stopwatch.StartNew();
            while (budget.ElapsedMilliseconds < 40)
            {
                if (!Export.Step()) break;
            }
            if (Export.Done || Export.Failed || Export.Cancelled)
            {
                if (Export.Done)
                {
                    Message("Export finished: " + Export.OutputPath);
                    LastRender?.Release();
                    long bytes = 0;
                    try { if (File.Exists(Export.OutputPath)) bytes = new FileInfo(Export.OutputPath).Length; }
                    catch (Exception swallowed) { Log.Chatty($"FilmmakerController.UpdateExport shrugged off {swallowed.GetType().Name}: {swallowed.Message}"); }
                    LastRender = new FilmRenderResult
                    {
                        path = Export.OutputPath, frames = Export.FrameCount, width = Project.render.width, height = Project.render.height,
                        fps = Project.render.fps, elapsed = Export.Elapsed, bytes = bytes, hasAudio = Export.Audio != null && Export.Audio.hasAudio,
                        thumbnail = Export.TakeThumbnail()
                    };
                    OpenPreview();
                    if (Project.render.openFolderWhenDone) OpenFolder(Path.GetDirectoryName(Export.OutputPath));
                    if (Project.youtube.uploadAfterExport && YouTube.SignedIn && FilmYouTube.IsUploadable(LastRender.path))
                        UploadToYouTube(LastRender.path);
                    RenderFinished?.Invoke(LastRender);
                }
                else if (Export.Failed) Message("Export failed: " + Export.Error);
                FinishExport();
            }
        }

        public void CancelExport()
        {
            Export?.Cancel();
            FinishExport();
            Message("Export cancelled.");
        }

        private void FinishExport()
        {
            if (Mode == FilmMode.Exporting)
            {
                Mode = FilmMode.Editor;
                if (exportWasPresenting) Scene.SetPresenting(true);
                Evaluate();
            }
        }

        public string RenderStill()
        {
            if (!Maps.Apply(Project, Playhead, false))
            {
                Message("The map at the playhead is still loading; try again in a moment.");
                return null;
            }
            try
            {
                string folder = !string.IsNullOrEmpty(ProjectFolder) ? Path.Combine(ProjectFolder, "renders") : Path.Combine(Host.DataRoot, "Renders");
                string path = Path.Combine(folder, FilmProjectStore.SafeName(Project.name) + "_" +
                    DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + ".png");
                FilmExportJob.RenderStill(new FilmExportRequest
                {
                    project = Project, library = Library, playback = Playback, scene = Scene, host = Host, projectFolder = ProjectFolder,
                    viewMode = ViewMode, cameraId = ViewCameraId
                }, Playhead, path);
                Evaluate();
                Message("Saved still " + path);
                return path;
            }
            catch (Exception e)
            {
                Message("Still failed: " + e.Message);
                return null;
            }
        }

        public static void OpenFolder(string folder)
        {
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return;
            try { Application.OpenURL("file:///" + folder.Replace('\\', '/')); }
            catch (Exception swallowed) { Log.Chatty($"FilmmakerController.OpenFolder shrugged off {swallowed.GetType().Name}: {swallowed.Message}"); }
        }

        private string MapTitleFromProject(string id)
        {
            if (Project == null || string.IsNullOrEmpty(id)) return null;
            if (Project.startMapId == id && !string.IsNullOrEmpty(Project.startMapTitle)) return Project.startMapTitle;
            foreach (var cue in Project.mapCues)
                if (cue.mapId == id && !string.IsNullOrEmpty(cue.title)) return cue.title;
            return null;
        }

        public string MapTitle(string id) => Maps.TitleOf(id, MapTitleFromProject(id));

        public void SetMapAt(float t, string mapId, string title)
        {
            RecordUndo("Change Map");
            mapId ??= "";
            var cue = Project.MapCueAt(t);
            if (cue != null)
            {
                cue.mapId = mapId;
                cue.title = title ?? "";
            }
            else
            {
                Project.startMapId = mapId;
                Project.startMapTitle = title ?? "";
            }
            RequestMap(mapId);
        }

        public FilmMapCue AddMapCue(float t, string mapId, string title)
        {
            RecordUndo("Add Map Change");
            float frame = FrameDuration;
            var cue = Project.mapCues.Find(c => Mathf.Abs(c.start - t) < frame * 0.5f);
            if (cue == null)
            {
                cue = new FilmMapCue { id = Project.NewId("map"), start = Mathf.Max(0f, t) };
                Project.mapCues.Add(cue);
            }
            cue.mapId = mapId ?? "";
            cue.title = title ?? "";
            cue.muted = false;
            Project.duration = Mathf.Max(Project.duration, cue.start + 1f);
            RequestMap(cue.mapId);
            return cue;
        }

        private void RequestMap(string mapId)
        {
            Maps.ClearError(mapId);
            if (!Maps.Visited(mapId)) frameMapWhenShown = mapId;
            Maps.Request(mapId);
            if (Mode == FilmMode.Editor) Evaluate();
        }

        private void OnMapShown(string id)
        {
            if (frameMapWhenShown != id) return;
            frameMapWhenShown = null;
            if (Mode == FilmMode.Editor) FrameMap(id);
        }

        public bool FrameMap(string id)
        {
            if (!Maps.TryGetViewPoint(id, out var point, out var facing)) return false;
            float yaw = facing.eulerAngles.y;
            var rotation = Quaternion.Euler(18f, yaw, 0f);
            Project.view.workCameraPosition = point + Vector3.up * 0.6f - rotation * Vector3.forward * 4f;
            Project.view.workCameraEuler = new Vector3(18f, yaw, 0f);
            return true;
        }

        public void OpenPreview()
        {
            ClosePreview();
            if (LastRender == null) return;
            Preview = new FilmVideoPreview(LastRender.path, LastRender.thumbnail);
        }

        public void ClosePreview()
        {
            Preview?.Dispose();
            Preview = null;
        }

        public bool UploadToYouTube(string path)
        {
            if (YouTube.Upload(path, Project.youtube, Project.name))
            {
                Message("Uploading " + Path.GetFileName(path) + " to YouTube.");
                return true;
            }
            Message(YouTube.Status);
            return false;
        }

        private void OnYouTubeFinished()
        {
            if (YouTube.State == FilmUploadState.Done && !string.IsNullOrEmpty(YouTube.VideoId))
            {
                Project.youtube.lastVideoId = YouTube.VideoId;
                Dirty = true;
            }
            if (!string.IsNullOrEmpty(YouTube.Status)) Message(YouTube.Status);
            YouTubeFinished?.Invoke(YouTube);
        }

        public FilmCameraData AddCameraFromView()
        {
            RecordUndo("Add Camera");
            var pose = Scene.LastPose;
            var camera = new FilmCameraData { id = Project.NewId("cam"), name = "Camera " + (Project.cameras.Count + 1) };
            camera.position.Default = pose.position;
            camera.rotation.defaultValue = pose.rotation;
            camera.fov.defaultValue = pose.fov;
            Project.cameras.Add(camera);
            return camera;
        }

        public FilmLightData AddLight(LightType type)
        {
            RecordUndo("Add Light");
            var pose = Scene.LastPose;
            var light = new FilmLightData
            {
                id = Project.NewId("light"),
                name = type + " Light " + (Project.lights.Count + 1),
                type = type
            };
            light.position.Default = pose.position + pose.rotation * Vector3.forward * 2f;
            light.rotation.defaultValue = pose.rotation;
            if (type == LightType.Directional) light.intensity.defaultValue = 1f;
            Project.lights.Add(light);
            return light;
        }

        public FilmShot AddShot(string cameraId)
        {
            float start = 0f;
            foreach (var s in Project.shots) start = Mathf.Max(start, s.End);
            if (Project.ShotAt(Playhead) == null) start = Playhead;
            return AddShot(cameraId, start, 5f);
        }

        internal FilmShot AddShot(string cameraId, float start, float duration)
        {
            RecordUndo("Add Shot");
            var shot = new FilmShot { id = Project.NewId("shot"), name = "Shot " + (Project.shots.Count + 1), start = start, duration = duration, cameraId = cameraId ?? "" };
            Project.shots.Add(shot);
            Project.duration = Mathf.Max(Project.duration, shot.End);
            return shot;
        }

        public FilmTitle AddTitle()
        {
            RecordUndo("Add Title");
            var title = new FilmTitle { id = Project.NewId("title"), text = Project.name, start = Playhead };
            Project.titles.Add(title);
            return title;
        }

        public FilmSoundClip ImportSound(string path)
        {
            if (!File.Exists(path)) { Message("No such file: " + path); return null; }
            if (string.IsNullOrEmpty(ProjectFolder) && !TrySave(true)) return null;
            string folder = Path.Combine(ProjectFolder, "sounds");
            Directory.CreateDirectory(folder);
            string name = Path.GetFileNameWithoutExtension(path);
            string target = Path.Combine(folder, FilmProjectStore.SafeName(name) + ".wav");
            for (int i = 2; File.Exists(target); i++) target = Path.Combine(folder, FilmProjectStore.SafeName(name) + " " + i + ".wav");
            try
            {
                if (string.Equals(Path.GetExtension(path), ".wav", StringComparison.OrdinalIgnoreCase))
                {
                    FilmWavData.Load(path);
                    File.Copy(path, target);
                }
                else
                {
                    FfmpegPath ??= FilmFfmpeg.Find(ConfiguredFfmpeg, Host.DataRoot);
                    if (string.IsNullOrEmpty(FfmpegPath)) { Message("FFmpeg is needed to import non-WAV audio."); return null; }
                    FilmFfmpeg.Run(FfmpegPath, $"-hide_banner -loglevel error -y -i {FilmFfmpeg.Quote(path)} -vn -ac 2 -ar 48000 -c:a pcm_s16le {FilmFfmpeg.Quote(target)}", 120000);
                    if (!File.Exists(target)) { Message("FFmpeg could not convert " + Path.GetFileName(path)); return null; }
                }
                var wav = FilmWavData.Load(target);
                RecordUndo("Import Sound");
                var sound = new FilmSoundClip
                {
                    id = Project.NewId("snd"), name = name, file = Path.Combine("sounds", Path.GetFileName(target)), start = Playhead, sourceLength = wav.Length
                };
                Project.sounds.Add(sound);
                Project.duration = Mathf.Max(Project.duration, sound.start + wav.Length);
                Message($"Imported {name} ({wav.Length:0.0}s).");
                return sound;
            }
            catch (Exception e)
            {
                Message("Import failed: " + e.Message);
                return null;
            }
        }

        public FilmClipCapture ClipImport { get; private set; }

        public bool ImportAudioClip(AudioClip clip, string name, Action<FilmSoundClip> done = null)
        {
            if (clip == null) { Message("That sound could not be loaded."); return false; }
            if (ClipImport != null) { Message("Still importing " + ClipImport.Name + "."); return false; }
            if (string.IsNullOrEmpty(ProjectFolder) && !TrySave(true)) return false;
            string folder = Path.Combine(ProjectFolder, "sounds");
            Directory.CreateDirectory(folder);
            if (string.IsNullOrEmpty(name)) name = clip.name;
            string target = Path.Combine(folder, FilmProjectStore.SafeName(name) + ".wav");
            for (int i = 2; File.Exists(target); i++) target = Path.Combine(folder, FilmProjectStore.SafeName(name) + " " + i + ".wav");
            float at = Playhead;
            void Finish(bool ok)
            {
                ClipImport = null;
                if (!ok || !File.Exists(target)) { Message("Could not import " + name + "."); done?.Invoke(null); return; }
                var sound = AddImportedWav(target, name, at);
                done?.Invoke(sound);
            }
            if (clip.loadState != AudioDataLoadState.Loaded) clip.LoadAudioData();
            if (clip.loadType == AudioClipLoadType.DecompressOnLoad && clip.loadState == AudioDataLoadState.Loaded && clip.samples > 0)
            {
                try
                {
                    var data = new float[clip.samples * clip.channels];
                    if (clip.GetData(data, 0))
                    {
                        using (var writer = new FilmWavWriter(target, clip.frequency, clip.channels)) writer.Write(data, data.Length);
                        Finish(true);
                        return true;
                    }
                }
                catch (Exception e) { Log.Warn("[GPhys Filmmaker] Reading " + name + " failed, capturing it instead: " + e.Message); }
            }
            ClipImport = FilmClipCapture.Start(this, clip, name, target, Finish);
            Message($"Importing {name}: playing it silently to capture it ({clip.length:0.0}s)...");
            return true;
        }

        private FilmSoundClip AddImportedWav(string target, string name, float at)
        {
            try
            {
                var wav = FilmWavData.Load(target);
                RecordUndo("Import Sound");
                var sound = new FilmSoundClip
                {
                    id = Project.NewId("snd"), name = name, file = Path.Combine("sounds", Path.GetFileName(target)), start = at, sourceLength = wav.Length
                };
                Project.sounds.Add(sound);
                Project.duration = Mathf.Max(Project.duration, sound.start + wav.Length);
                Message($"Imported {name} ({wav.Length:0.0}s).");
                return sound;
            }
            catch (Exception e)
            {
                Message("Import failed: " + e.Message);
                return null;
            }
        }

        public FilmPuppetData AddPuppet(string sourceKey, string label, GameObject source = null, FilmTrackKind kind = FilmTrackKind.Generic,
            string[] forceActive = null)
        {
            var prefab = source != null ? source : Host.ResolvePrefab(sourceKey);
            if (prefab == null) { Message("Could not find " + (label ?? sourceKey)); return null; }
            RecordUndo("Add Animation Set");
            var puppet = new FilmPuppetData
            {
                id = Project.NewId("set"), name = string.IsNullOrEmpty(label) ? FilmTemplates.CleanName(prefab.name) : label,
                sourceKey = sourceKey ?? FilmTemplates.CleanName(prefab.name), kind = kind, visibleFrom = 0f
            };
            var pose = Scene.LastPose;
            var forward = pose.rotation * Vector3.forward;
            forward.y = 0f;
            puppet.rootPosition.Default = pose.position + (forward.sqrMagnitude > 0.01f ? forward.normalized : Vector3.forward) * 3f + Vector3.down * 1f;
            puppet.rootRotation.defaultValue = Quaternion.LookRotation(-(forward.sqrMagnitude > 0.01f ? forward.normalized : Vector3.forward), Vector3.up);
            FilmMotionLibrary.Register(puppet.sourceKey, prefab);
            var template = FilmTemplates.CreateTemplate(prefab, puppet.name);
            template.transform.position = Vector3.zero;
            template.transform.rotation = Quaternion.identity;
            if (forceActive != null && forceActive.Length > 0)
                foreach (var t in template.GetComponentsInChildren<Transform>(true))
                    if (t != template.transform && Array.IndexOf(forceActive, t.name) >= 0) t.gameObject.SetActive(true);
            Library.SetPuppetTemplate(puppet.id, template);
            Project.puppets.Add(puppet);
            Playback.Sync(Project);
            return puppet;
        }

        public FilmPuppetData AddSpecialSet(string key, string label)
        {
            if (!Host.TryGetSpecialSetSource(key, out var source, out string error) || source.root == null)
            {
                Message(string.IsNullOrEmpty(error) ? "Could not create " + label + "." : error);
                return null;
            }
            int same = Project.puppets.Count(p => p.sourceKey == key);
            return AddPuppet(key, same == 0 ? label : label + " " + (same + 1), source.root, source.kind, source.forceActive);
        }

        public bool AddSwitchSounds(FilmPuppetData set, string switchName, Action<int> done = null)
        {
            var sw = set?.FindSwitch(switchName);
            if (sw == null || sw.Changes().Count == 0) { Message("Switch " + switchName + " on somewhere first."); return false; }
            if (ClipImport != null) { Message("Still importing " + ClipImport.Name + "."); return false; }
            string tag = set.id + "/" + switchName;
            var cues = new[] { "on", "off", "loop" };
            var files = new Dictionary<string, (string file, float length)>();
            foreach (var old in Project.sounds)
                if (old.generatedBy == tag)
                    foreach (string cue in cues)
                        if (old.name.EndsWith("(" + cue + ")") && !files.ContainsKey(cue))
                        {
                            float length = old.sourceLength;
                            if (length <= 0f) try { length = FilmWavData.Load(ResolveSoundPath(old.file)).Length; } catch (Exception swallowed) { Log.Chatty($"FilmmakerController.AddSwitchSounds shrugged off {swallowed.GetType().Name}: {swallowed.Message}"); }
                            if (length > 0f) files[cue] = (old.file, length);
                        }
            var pending = new Queue<string>(cues.Where(c => !files.ContainsKey(c)));
            void Next()
            {
                while (pending.Count > 0)
                {
                    string cue = pending.Dequeue();
                    var clip = Host.PuppetSwitchSound(set, switchName, cue);
                    if (clip == null) continue;
                    string label = set.name + " " + switchName + " (" + cue + ")";
                    bool started = ImportAudioClip(clip, label, sound =>
                    {
                        if (sound != null)
                        {
                            files[cue] = (sound.file, sound.sourceLength);
                            Project.sounds.Remove(sound);
                        }
                        Next();
                    });
                    if (started) return;
                }
                done?.Invoke(PlaceSwitchSounds(set, sw, tag, files));
            }
            Next();
            return true;
        }

        private string ResolveSoundPath(string file) =>
            Path.IsPathRooted(file) || string.IsNullOrEmpty(ProjectFolder) ? file : Path.Combine(ProjectFolder, file);

        private int PlaceSwitchSounds(FilmPuppetData set, FilmSwitch sw, string tag, Dictionary<string, (string file, float length)> files)
        {
            RecordUndo("Switch Sounds");
            Project.sounds.RemoveAll(s => s.generatedBy == tag);
            int placed = 0;
            void Place(string cue, float start, float length = -1f)
            {
                if (!files.TryGetValue(cue, out var f) || f.length <= 0f) return;
                Project.sounds.Add(new FilmSoundClip
                {
                    id = Project.NewId("snd"), name = set.name + " " + sw.name + " (" + cue + ")", file = f.file, start = start,
                    trimOut = length > 0f && length < f.length ? length : -1f, sourceLength = f.length, generatedBy = tag,
                    color = new Color(0.9f, 0.45f, 0.3f)
                });
                placed++;
            }
            var changes = sw.Changes();
            float end = Mathf.Max(Project.duration, Project.ContentEnd());
            for (int i = 0; i < changes.Count; i++)
            {
                var (time, on) = changes[i];
                Place(on ? "on" : "off", time);
                if (!on || !files.TryGetValue("loop", out var loop) || loop.length < 0.05f) continue;
                float until = i + 1 < changes.Count ? changes[i + 1].time : end;
                for (float at = time; at < until - 0.01f && placed < 2000; at += loop.length)
                    Place("loop", at, Mathf.Min(loop.length, until - at));
            }
            Message($"Placed {placed} {sw.name.ToLowerInvariant()} sounds for {set.name}.");
            return placed;
        }

        public void DeleteRecording(string recordingId)
        {
            RecordUndo("Delete Recording");
            foreach (var clip in Project.clips.FindAll(c => c.recordingId == recordingId)) Project.RemoveClip(clip.id);
            Project.recordings.RemoveAll(r => r.id == recordingId);
            Playback.Sync(Project);
        }

        public void AfterStructureChange()
        {
            Playback.Sync(Project);
            Evaluate();
        }

        private void OnGUI()
        {
            var e = Event.current;
            if (e.type == EventType.KeyDown && e.keyCode == ToggleKey)
            {
                e.Use();
                Toggle();
                return;
            }
            if (Mode == FilmMode.Recording || Mode == FilmMode.Countdown)
            {
                if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape)
                {
                    e.Use();
                    CancelRecording();
                    return;
                }
                if (GibTakeInEditor)
                {
                    DrawGibTakeInEditor(e);
                    return;
                }
                UI.DrawRecordingOverlay();
                return;
            }
            if (Mode == FilmMode.Editor || Mode == FilmMode.Exporting) UI.Draw();
        }

        private void DrawGibTakeInEditor(Event e)
        {
            if (e.type == EventType.MouseDown && e.button == 0 && UI.RecordingStopRect.Contains(e.mousePosition))
            {
                e.Use();
                StopRecording();
                return;
            }
            if (e.isMouse || e.isKey || e.type == EventType.ScrollWheel) e.type = EventType.Ignore;
            bool enabled = GUI.enabled;
            GUI.enabled = false;
            try { UI.Draw(); }
            finally { GUI.enabled = enabled; }
            UI.DrawRecordingOverlay(true);
        }

        private void OnApplicationQuit()
        {
            if (Mode == FilmMode.Recording) StopRecording();
            if (Dirty && !string.IsNullOrEmpty(ProjectFolder)) TrySave(true);
            SavePreferences();
        }

        private string PreferencesPath => Path.Combine(Host.DataRoot, "preferences.json");

        [Serializable]
        private class Preferences
        {
            public string ffmpeg = "";
            public bool mapMovePlayer = true;
        }

        private void LoadPreferences()
        {
            try
            {
                if (!File.Exists(PreferencesPath)) return;
                var prefs = FilmJson.FromJson<Preferences>(File.ReadAllText(PreferencesPath));
                ConfiguredFfmpeg = prefs?.ffmpeg ?? "";
                if (prefs != null && Maps != null) Maps.MovePlayer = prefs.mapMovePlayer;
            }
            catch (Exception swallowed) { Log.Chatty($"FilmmakerController.LoadPreferences shrugged off {swallowed.GetType().Name}: {swallowed.Message}"); }
        }

        public void SavePreferences()
        {
            try
            {
                Directory.CreateDirectory(Host.DataRoot);
                File.WriteAllText(PreferencesPath, FilmJson.ToJson(new Preferences { ffmpeg = ConfiguredFfmpeg ?? "", mapMovePlayer = Maps == null || Maps.MovePlayer }));
            }
            catch (Exception swallowed) { Log.Chatty($"FilmmakerController.SavePreferences shrugged off {swallowed.GetType().Name}: {swallowed.Message}"); }
        }
    }

    public sealed class FilmLiveHider
    {
        private readonly List<Renderer> hidden = new List<Renderer>();
        private readonly List<Light> hiddenLights = new List<Light>();

        public int HiddenCount => hidden.Count;

        public void Hide(IFilmHost host, params Transform[] keep)
        {
            Restore();
            var roots = new HashSet<Transform>();
            var candidates = new List<FilmCandidate>();
            try { host.CollectCandidates(candidates); } catch (Exception swallowed) { Log.Chatty($"FilmLiveHider.Hide shrugged off {swallowed.GetType().Name}: {swallowed.Message}"); }
            foreach (var candidate in candidates)
                if (candidate.root != null) roots.Add(candidate.root.transform);
            foreach (var body in Object.FindObjectsByType<Rigidbody>(FindObjectsSortMode.None)) roots.Add(body.transform);
            foreach (var animator in Object.FindObjectsByType<Animator>(FindObjectsSortMode.None)) roots.Add(animator.transform);
            foreach (var root in roots)
            {
                if (root == null || host.IsExcluded(root) || Under(root, keep)) continue;
                foreach (var renderer in root.GetComponentsInChildren<Renderer>())
                {
                    if (!renderer.enabled) continue;
                    renderer.enabled = false;
                    hidden.Add(renderer);
                }
                foreach (var light in root.GetComponentsInChildren<Light>())
                {
                    if (!light.enabled) continue;
                    light.enabled = false;
                    hiddenLights.Add(light);
                }
            }
        }

        private static bool Under(Transform t, Transform[] roots)
        {
            foreach (var root in roots)
                if (root != null && (t == root || t.IsChildOf(root))) return true;
            return false;
        }

        public void Restore()
        {
            foreach (var renderer in hidden)
                if (renderer != null) renderer.enabled = true;
            foreach (var light in hiddenLights)
                if (light != null) light.enabled = true;
            hidden.Clear();
            hiddenLights.Clear();
        }
    }

    public sealed class FilmAudioPreview
    {
        private sealed class Active
        {
            public AudioSource source;
            public FilmAudioEvent ev;
            public FilmRecordingClip clip;
            public FilmRecording recording;
            public float end;
        }

        private readonly FilmmakerController controller;
        private readonly List<Active> active = new List<Active>();
        private readonly Stack<AudioSource> pool = new Stack<AudioSource>();
        private readonly Dictionary<string, AudioClip> soundCache = new Dictionary<string, AudioClip>();
        private GameObject root;

        public int ActiveCount => active.Count;

        public bool IsPlaying(string clipKey) => active.Exists(a => a.ev != null && a.ev.clip == clipKey && a.source != null && a.source.isPlaying);

        public FilmAudioPreview(FilmmakerController controller)
        {
            this.controller = controller;
        }

        private AudioSource Rent()
        {
            if (root == null)
            {
                root = new GameObject("GPhys Filmmaker Audio") { hideFlags = HideFlags.DontSave };
                if (Application.isPlaying) Object.DontDestroyOnLoad(root);
            }
            if (pool.Count > 0)
            {
                var pooled = pool.Pop();
                if (pooled != null) return pooled;
            }
            var go = new GameObject("Voice");
            go.transform.SetParent(root.transform, false);
            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            return source;
        }

        public void StopAll()
        {
            foreach (var a in active)
            {
                if (a.source == null) continue;
                a.source.Stop();
                a.source.clip = null;
                pool.Push(a.source);
            }
            active.Clear();
        }

        public void StartAt(float t)
        {
            StopAll();
            Schedule(float.NegativeInfinity, t, t);
        }

        public void Advance(float from, float to) => Schedule(from, to, to);

        private void Schedule(float from, float to, float now)
        {
            var project = controller.Project;
            float rate = Mathf.Max(0.05f, controller.PlaybackRate);
            foreach (var clip in project.clips)
            {
                if (clip.muted) continue;
                var loaded = controller.Library.Get(clip.recordingId);
                if (loaded == null) continue;
                var recording = loaded.recording;
                float speed = Mathf.Max(0.01f, clip.speed);
                float clipEnd = clip.End(recording.Duration);
                if (now > clipEnd || to < clip.start) continue;
                foreach (var e in recording.audioEvents)
                {
                    float start = clip.start + (e.time - clip.trimIn) / speed;
                    var info = recording.FindClip(e.clip);
                    if (info == null || info.EnsureClip() == null) continue;
                    float pitch = Mathf.Max(0.01f, Mathf.Abs(e.pitch)) * speed;
                    float end = e.loop ? clipEnd : start + Mathf.Max(0f, info.Length - e.clipOffset) / pitch;
                    if (e.stopTime >= 0f) end = Mathf.Min(end, clip.start + (e.stopTime - clip.trimIn) / speed);
                    end = Mathf.Min(end, clipEnd);
                    bool begins = start > from && start <= to;
                    bool midway = float.IsNegativeInfinity(from) && start <= now && end > now;
                    if (!begins && !midway) continue;
                    float offset = e.clipOffset + Mathf.Max(0f, now - start) * pitch;
                    if (e.loop && info.Length > 0f) offset %= info.Length;
                    if (offset >= info.Length) continue;
                    var source = Rent();
                    source.clip = info.clip;
                    source.volume = e.volume * clip.volume;
                    source.pitch = pitch * rate;
                    source.spatialBlend = e.spatialBlend;
                    source.panStereo = e.panStereo;
                    source.minDistance = e.minDistance;
                    source.maxDistance = e.maxDistance;
                    source.rolloffMode = e.rolloff;
                    source.loop = e.loop;
                    source.dopplerLevel = 0f;
                    source.transform.position = e.position;
                    source.time = Mathf.Clamp(offset, 0f, Mathf.Max(0f, info.Length - 0.001f));
                    source.Play();
                    active.Add(new Active { source = source, ev = e, clip = clip, recording = recording, end = end });
                }
            }
            foreach (var sound in project.sounds)
            {
                if (sound.muted) continue;
                var clipAsset = SoundClip(sound);
                if (clipAsset == null) continue;
                float length = Mathf.Max(0f, (sound.trimOut < 0f ? clipAsset.length : Mathf.Min(sound.trimOut, clipAsset.length)) - sound.trimIn);
                float end = sound.loop ? float.PositiveInfinity : sound.start + length;
                bool begins = sound.start > from && sound.start <= to;
                bool midway = float.IsNegativeInfinity(from) && sound.start <= now && end > now;
                if (!begins && !midway) continue;
                float offset = sound.trimIn + Mathf.Max(0f, now - sound.start);
                if (sound.loop && length > 0f) offset = sound.trimIn + (offset - sound.trimIn) % length;
                var source = Rent();
                source.clip = clipAsset;
                source.volume = sound.volume;
                source.pitch = rate;
                source.spatialBlend = 0f;
                source.panStereo = 0f;
                source.loop = sound.loop;
                source.time = Mathf.Clamp(offset, 0f, Mathf.Max(0f, clipAsset.length - 0.001f));
                source.Play();
                active.Add(new Active { source = source, end = end });
            }
        }

        private AudioClip SoundClip(FilmSoundClip sound)
        {
            string path = FilmProjectStore.ResolveSound(controller.ProjectFolder, sound);
            if (string.IsNullOrEmpty(path)) return null;
            if (soundCache.TryGetValue(path, out var cached)) return cached;
            AudioClip clip = null;
            try { if (File.Exists(path)) clip = FilmWavData.Load(path).ToClip(sound.name); }
            catch (Exception e) { Log.Warn("[GPhys Filmmaker] " + e.Message); }
            soundCache[path] = clip;
            return clip;
        }

        public void Update(float t)
        {
            for (int i = active.Count - 1; i >= 0; i--)
            {
                var a = active[i];
                if (a.source == null || t >= a.end || (!a.source.isPlaying && !a.source.loop))
                {
                    if (a.source != null)
                    {
                        a.source.Stop();
                        pool.Push(a.source);
                    }
                    active.RemoveAt(i);
                    continue;
                }
                if (a.ev != null && a.ev.track >= 0)
                {
                    var puppet = controller.Playback.FindPuppet(a.clip.id, a.ev.track);
                    if (puppet != null && a.ev.node >= 0 && a.ev.node < puppet.nodes.Length && puppet.nodes[a.ev.node] != null)
                        a.source.transform.position = puppet.nodes[a.ev.node].position;
                }
            }
        }
    }

    public enum FilmSelectionKind
    {
        None,
        Camera,
        Light,
        Clip,
        Track,
        Node,
        Puppet,
        Shot,
        Sound,
        Title,
        Effects,
        Environment,
        Recording,
        Marker,
        Motion,
        MapCue
    }

    public struct FilmSelection
    {
        public FilmSelectionKind kind;
        public string id;
        public int track;
        public int node;

        public static FilmSelection Of(FilmSelectionKind kind, string id, int track = -1, int node = -1) =>
            new FilmSelection { kind = kind, id = id, track = track, node = node };

        public bool Is(FilmSelectionKind k, string i) => kind == k && id == i;
    }

    public static class FilmGui
    {
        public static readonly Color Panel = new Color(0.16f, 0.16f, 0.17f, 1f);
        public static readonly Color PanelDark = new Color(0.11f, 0.11f, 0.12f, 1f);
        public static readonly Color Header = new Color(0.22f, 0.22f, 0.24f, 1f);
        public static readonly Color Accent = new Color(0.35f, 0.6f, 1f, 1f);
        public static readonly Color Selected = new Color(0.3f, 0.5f, 0.85f, 0.55f);
        public static readonly Color Playhead = new Color(0.45f, 0.75f, 1f, 1f);
        public static readonly Color KeyColor = new Color(1f, 0.82f, 0.25f, 1f);
        public static readonly Color Record = new Color(0.95f, 0.2f, 0.2f, 1f);

        private static GUIStyle label, small, header, tree, treeSelected, centered, big, mono, toolbar, wrap;
        private static int styleScreen;

        public static GUIStyle Label => Ensure(ref label, () => new GUIStyle(GUI.skin.label) { normal = { textColor = new Color(0.86f, 0.86f, 0.88f) }, fontSize = 12, wordWrap = false });
        public static GUIStyle Wrap => Ensure(ref wrap, () => new GUIStyle(Label) { wordWrap = true });
        public static GUIStyle Small => Ensure(ref small, () => new GUIStyle(Label) { fontSize = 10, normal = { textColor = new Color(0.65f, 0.65f, 0.7f) } });
        public static GUIStyle HeaderStyle => Ensure(ref header, () => new GUIStyle(Label) { fontStyle = FontStyle.Bold, fontSize = 12 });
        public static GUIStyle Tree => Ensure(ref tree, () => new GUIStyle(Label) { padding = new RectOffset(2, 2, 1, 1), margin = new RectOffset(0, 0, 0, 0) });
        public static GUIStyle TreeSelected => Ensure(ref treeSelected, () => new GUIStyle(Tree) { normal = { background = Tex(Selected), textColor = Color.white } });
        public static GUIStyle Centered => Ensure(ref centered, () => new GUIStyle(Label) { alignment = TextAnchor.MiddleCenter });
        public static GUIStyle Big => Ensure(ref big, () => new GUIStyle(Label) { fontSize = 18, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold });
        public static GUIStyle Mono => Ensure(ref mono, () => new GUIStyle(Label) { fontSize = 16, alignment = TextAnchor.MiddleCenter });
        public static GUIStyle Toolbar => Ensure(ref toolbar, () => new GUIStyle(GUI.skin.button) { fontSize = 11, padding = new RectOffset(6, 6, 2, 2), margin = new RectOffset(1, 1, 1, 1) });

        private static GUIStyle Ensure(ref GUIStyle style, Func<GUIStyle> make)
        {
            if (style == null || styleScreen != Screen.height)
            {
                style = make();
                if (style == label) styleScreen = Screen.height;
            }
            return style;
        }

        private static readonly Dictionary<Color, Texture2D> Textures = new Dictionary<Color, Texture2D>();

        public static Texture2D Tex(Color color)
        {
            if (Textures.TryGetValue(color, out var texture) && texture != null) return texture;
            texture = new Texture2D(1, 1) { hideFlags = HideFlags.DontSave };
            texture.SetPixel(0, 0, color);
            texture.Apply();
            Textures[color] = texture;
            return texture;
        }

        public static void Fill(Rect rect, Color color)
        {
            if (Event.current.type != EventType.Repaint) return;
            var previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, FilmOverlay.White);
            GUI.color = previous;
        }

        public static void Frame(Rect rect, Color color, float thickness = 1f)
        {
            Fill(new Rect(rect.x, rect.y, rect.width, thickness), color);
            Fill(new Rect(rect.x, rect.yMax - thickness, rect.width, thickness), color);
            Fill(new Rect(rect.x, rect.y, thickness, rect.height), color);
            Fill(new Rect(rect.xMax - thickness, rect.y, thickness, rect.height), color);
        }

        public static void Diamond(Vector2 center, float size, Color color)
        {
            if (Event.current.type != EventType.Repaint) return;
            var matrix = GUI.matrix;
            GUIUtility.RotateAroundPivot(45f, center);
            Fill(new Rect(center.x - size * 0.5f, center.y - size * 0.5f, size, size), color);
            GUI.matrix = matrix;
        }

        public static string Time(float seconds, float fps)
        {
            if (seconds < 0f) seconds = 0f;
            int total = Mathf.FloorToInt(seconds);
            int ms = Mathf.FloorToInt((seconds - total) * 1000f);
            return $"{total / 3600:00}:{total / 60 % 60:00}:{total % 60:00}.{ms:000}";
        }

        private static int fieldIndex;
        private static string editingField, editingText;
        private static readonly Dictionary<string, string> delayedText = new Dictionary<string, string>();

        public static int EvenSize(int value) => Mathf.Clamp(value, FilmExportJob.MinRenderSize, 8192) & ~1;

        public static float DelayedFloatField(string text, float value, float width = 60f)
        {
            string name = "filmdelayed" + fieldIndex++;
            bool focused = GUI.GetNameOfFocusedControl() == name;
            var e = Event.current;
            bool enter = focused && e.type == EventType.KeyDown && (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter);
            bool escape = focused && e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape;
            bool pending = delayedText.TryGetValue(name, out string buffer);
            string display = pending ? buffer : value.ToString("0.###", CultureInfo.InvariantCulture);
            GUI.SetNextControlName(name);
            string edited = GUILayout.TextField(display, GUILayout.Width(width));
            if (escape)
            {
                delayedText.Remove(name);
                GUIUtility.keyboardControl = 0;
                e.Use();
                return value;
            }
            if (focused && !enter)
            {
                if (pending || edited != display) delayedText[name] = edited;
                return value;
            }
            if (!pending && !enter) return value;
            delayedText.Remove(name);
            if (enter)
            {
                GUIUtility.keyboardControl = 0;
                e.Use();
            }
            return float.TryParse(edited, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed) && !float.IsNaN(parsed) && !float.IsInfinity(parsed) ? parsed : value;
        }

        public static void BeginFrame() => fieldIndex = 0;

        public static float FloatField(string text, float value, float width = 60f)
        {
            string name = "filmfloat" + fieldIndex++;
            bool focused = GUI.GetNameOfFocusedControl() == name;
            string display = focused && editingField == name ? editingText : value.ToString("0.###", CultureInfo.InvariantCulture);
            GUI.SetNextControlName(name);
            string edited = GUILayout.TextField(display, GUILayout.Width(width));
            if (!focused)
            {
                if (editingField == name) editingField = null;
                return value;
            }
            editingField = name;
            editingText = edited;
            return float.TryParse(edited, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed) && !float.IsNaN(parsed) && !float.IsInfinity(parsed) ? parsed : value;
        }
    }

    public sealed class FilmEditorUI
    {
        private enum BottomTab { Clips, Graph, Render, Project, Help }
        private enum Dialog { None, Open, SaveAs, AddSet, ImportSound, Rename, Confirm, Ffmpeg, Maps, YouTube, RenderDone, Gib }
        private enum ImportSource { Bundles, Browse }

        public readonly FilmmakerController controller;
        public readonly FilmTimelineView timeline;
        public readonly FilmViewportView viewport;
        public FilmSelection selection;
        public readonly HashSet<KeyCode> held = new HashSet<KeyCode>();
        public bool autoKey = true;
        public string motionFilter = "";
        public string motionFilterShown = "";
        public Vector2 motionScroll;
        public bool focusMotionSearch;
        public Action deferred;
        private Dictionary<string, (Vector3 pos, Quaternion rot, Vector3 scale)> poseClipboard;
        public bool hideUI;

        private BottomTab tab = BottomTab.Clips;
        private FilmSelection inspected;
        private bool inspectedValid;
        private Dialog dialog;
        private string menuOpen;
        private Rect menuRect;
        private Vector2 treeScroll, inspectorScroll, dialogScroll, projectScroll, renderScroll, helpScroll;
        private readonly HashSet<string> expanded = new HashSet<string> { "cameras", "lights", "sets", "recordings", "clips" };
        private string textInput = "";
        private string searchInput = "";
        private string browsePath = "";
        private ImportSource importSource = ImportSource.Bundles;
        private readonly List<FilmBundleSound> bundleSounds = new List<FilmBundleSound>();
        private string bundleFilter = "", bundleFilterShown = "";
        private AudioSource previewSource;
        private Action confirmAction;
        private string confirmText = "";
        private Action<string> renameAction;
        private readonly List<FilmSpawnable> spawnables = new List<FilmSpawnable>();
        private List<(string folder, string name, DateTime modified)> projectList = new List<(string, string, DateTime)>();
        private Rect leftRect, rightRect, centerRect, bottomRect;

        public const float MenuHeight = 22f;
        public const float StatusHeight = 20f;

        public FilmEditorUI(FilmmakerController controller)
        {
            this.controller = controller;
            timeline = new FilmTimelineView(this);
            viewport = new FilmViewportView(this);
            controller.RenderFinished += _ => ShowRenderDone();
        }

        public FilmProject Project => controller.Project;
        public float Playhead => controller.Playhead;
        public bool TextFocused => GUIUtility.keyboardControl != 0;

        public void OnProjectReplaced()
        {
            if (!SelectionExists()) selection = default;
            timeline.OnProjectReplaced();
        }

        private bool SelectionExists()
        {
            var p = Project;
            switch (selection.kind)
            {
                case FilmSelectionKind.Camera: return p.FindCamera(selection.id) != null;
                case FilmSelectionKind.Light: return p.FindLight(selection.id) != null;
                case FilmSelectionKind.Clip:
                case FilmSelectionKind.Track: return p.FindClip(selection.id) != null;
                case FilmSelectionKind.Node: return p.FindClip(selection.id) != null || p.FindPuppet(selection.id) != null;
                case FilmSelectionKind.Puppet: return p.FindPuppet(selection.id) != null;
                case FilmSelectionKind.Motion: return p.FindMotion(selection.id, out _) != null;
                case FilmSelectionKind.Shot: return p.shots.Exists(s => s.id == selection.id);
                case FilmSelectionKind.Sound: return p.sounds.Exists(s => s.id == selection.id);
                case FilmSelectionKind.Title: return p.titles.Exists(s => s.id == selection.id);
                case FilmSelectionKind.Recording: return p.FindRecording(selection.id) != null;
                case FilmSelectionKind.MapCue: return string.IsNullOrEmpty(selection.id) || p.FindMapCue(selection.id) != null;
                default: return true;
            }
        }

        public void Select(FilmSelection value)
        {
            selection = value;
            GUIUtility.keyboardControl = 0;
            timeline.OnSelectionChanged();
        }

        public void Tick(float dt) => viewport.Tick(dt);

        public int RepaintCount { get; private set; }

        public void Draw()
        {
            var e = Event.current;
            if (e.type == EventType.Repaint) RepaintCount++;
            FilmGui.BeginFrame();
            TrackHeldKeys(e);
            GUI.depth = -100;
            float w = Screen.width, h = Screen.height;
            if (controller.Mode == FilmMode.Exporting)
            {
                DrawExportOverlay(w, h);
                return;
            }

            if (dialog == Dialog.None && menuOpen == null && popupItems == null) HandleHotkeys(e);

            if (hideUI)
            {
                var full = new Rect(0, 0, w, h);
                viewport.Draw(full, true);
                GUI.Label(new Rect(8, 6, 400, 20), "Tab: show editor", FilmGui.Small);
                return;
            }

            float left = Mathf.Clamp(w * 0.17f, 220f, 320f);
            float right = Mathf.Clamp(w * 0.2f, 260f, 360f);
            float bottom = Mathf.Clamp(h * 0.32f, 200f, 420f);
            leftRect = new Rect(0, MenuHeight, left, h - MenuHeight - bottom - StatusHeight);
            rightRect = new Rect(w - right, MenuHeight, right, h - MenuHeight - bottom - StatusHeight);
            centerRect = new Rect(left, MenuHeight, w - left - right, h - MenuHeight - bottom - StatusHeight);
            bottomRect = new Rect(0, h - bottom - StatusHeight, w, bottom);

            var original = e.type;
            bool blocking = dialog != Dialog.None;
            bool maskPanels = OverlayOwns(e, includeMenuBar: false);
            bool maskBar = OverlayOwns(e, includeMenuBar: true);
            GUI.enabled = !blocking;
            if (maskPanels) e.type = EventType.Ignore;
            DrawTree(leftRect);
            DrawInspector(rightRect);
            viewport.Draw(centerRect, false);
            DrawBottom(bottomRect);
            DrawStatus(new Rect(0, h - StatusHeight, w, StatusHeight));
            if (maskPanels) e.type = original;
            if (maskBar) e.type = EventType.Ignore;
            DrawMenuBar(new Rect(0, 0, w, MenuHeight));
            if (maskBar) e.type = original;
            GUI.enabled = true;
            if (blocking) e.type = original;
            if (popupItems != null && !blocking) DrawPopup();
            if (menuOpen != null && !blocking) DrawMenu();
            if (blocking) DrawDialog(w, h);
        }

        private bool OverlayOwns(Event e, bool includeMenuBar)
        {
            bool mouse = e.type == EventType.MouseDown || e.type == EventType.MouseDrag || e.type == EventType.ScrollWheel || e.type == EventType.ContextClick;
            bool key = e.type == EventType.KeyDown;
            if (dialog != Dialog.None) return mouse || key;
            if (popupItems != null) return mouse && (!includeMenuBar || e.mousePosition.y >= MenuHeight);
            if (menuOpen != null) return mouse && e.mousePosition.y >= MenuHeight;
            return false;
        }

        private List<(string label, Action action, bool enabled)> popupItems;
        private Rect popupRect;

        public bool OverlayOpen => dialog != Dialog.None || menuOpen != null || popupItems != null;
        public string OpenMenu => menuOpen;
        public string OpenDialog => dialog == Dialog.None ? null : dialog.ToString();
        public bool PopupOpen => popupItems != null;
        public Rect PopupRect => popupRect;
        public Rect MenuRect => menuRect;
        private readonly Dictionary<string, Rect> menuHeaders = new Dictionary<string, Rect>();

        public bool TryGetMenuHeader(string menu, out Rect rect) => menuHeaders.TryGetValue(menu, out rect);

        public void OpenPopup(Vector2 position, List<(string label, Action action)> options)
        {
            if (options == null || options.Count == 0) return;
            menuOpen = null;
            popupItems = options.ConvertAll(o => (o.label, o.action, true));
            popupRect = new Rect(position.x, position.y, 200, popupItems.Count * 22 + 6);
            if (popupRect.yMax > Screen.height) popupRect.y = Mathf.Max(0f, popupRect.y - popupRect.height);
            if (popupRect.xMax > Screen.width) popupRect.x = Mathf.Max(0f, popupRect.x - popupRect.width);
        }

        public void ClosePopup() => popupItems = null;

        private void DrawPopup()
        {
            var e = Event.current;
            if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape) { popupItems = null; e.Use(); return; }
            if ((e.type == EventType.MouseDown || e.type == EventType.ScrollWheel) && !popupRect.Contains(e.mousePosition))
            {
                popupItems = null;
                e.Use();
                return;
            }
            if (DrawItemList(popupRect, popupItems, out var chosen))
            {
                popupItems = null;
                chosen?.Invoke();
            }
        }

        private bool DrawItemList(Rect rect, List<(string label, Action action, bool enabled)> items, out Action chosen)
        {
            chosen = null;
            var e = Event.current;
            FilmGui.Fill(rect, FilmGui.PanelDark);
            FilmGui.Frame(rect, FilmGui.Header);
            for (int i = 0; i < items.Count; i++)
            {
                var (labelText, action, enabled) = items[i];
                var r = new Rect(rect.x + 3, rect.y + 3 + i * 22, rect.width - 6, 21);
                GUI.enabled = enabled;
                if (r.Contains(e.mousePosition) && enabled) FilmGui.Fill(r, FilmGui.Selected);
                bool clicked = GUI.Button(r, labelText, FilmGui.Tree);
                GUI.enabled = true;
                if (clicked)
                {
                    chosen = action;
                    return true;
                }
            }
            return false;
        }

        private void TrackHeldKeys(Event e)
        {
            if (e.type == EventType.KeyDown && e.keyCode != KeyCode.None) held.Add(e.keyCode);
            else if (e.type == EventType.KeyUp) held.Remove(e.keyCode);
            if (!Application.isFocused) held.Clear();
        }

        private void HandleHotkeys(Event e)
        {
            if (e.type != EventType.KeyDown || TextFocused) return;
            bool ctrl = e.control || e.command;
            bool shift = e.shift;
            switch (e.keyCode)
            {
                case KeyCode.Space: controller.SetPlaying(!controller.Playing); break;
                case KeyCode.LeftArrow: if (shift) controller.Seek(Playhead - 1f); else controller.StepFrames(-1); break;
                case KeyCode.RightArrow: if (shift) controller.Seek(Playhead + 1f); else controller.StepFrames(1); break;
                case KeyCode.Home: controller.Seek(0f); break;
                case KeyCode.End: controller.Seek(Project.duration); break;
                case KeyCode.Z when ctrl && shift:
                case KeyCode.Y when ctrl: controller.Redo(); break;
                case KeyCode.Z when ctrl: controller.Undo(); break;
                case KeyCode.S when ctrl && shift: OpenSaveAs(); break;
                case KeyCode.S when ctrl: Save(); break;
                case KeyCode.O when ctrl: OpenOpenDialog(); break;
                case KeyCode.N when ctrl: Confirm("Start a new project? Unsaved changes are kept only if autosaved.", () => controller.NewProject()); break;
                case KeyCode.R when ctrl: controller.StartRecording(); break;
                case KeyCode.E when ctrl: controller.StartExport(); break;
                case KeyCode.K: KeySelection(); break;
                case KeyCode.Delete:
                case KeyCode.Backspace:
                    if (!timeline.DeleteSelectedKeys()) DeleteSelection();
                    break;
                case KeyCode.Tab: hideUI = !hideUI; break;
                case KeyCode.Alpha1: controller.ViewMode = FilmViewMode.Scene; break;
                case KeyCode.Alpha2: controller.ViewMode = FilmViewMode.Work; break;
                case KeyCode.C when !ctrl: Select(FilmSelection.Of(FilmSelectionKind.Camera, controller.AddCameraFromView().id)); break;
                case KeyCode.M when !ctrl:
                    controller.RecordUndo("Add Marker");
                    Project.markers.Add(new FilmMarker { time = Playhead, label = "Marker " + (Project.markers.Count + 1) });
                    break;
                case KeyCode.F: viewport.FocusSelection(); timeline.FrameAll(); break;
                case KeyCode.G when !ctrl: viewport.BeginManipulation(FilmViewportView.Manipulation.Move); break;
                case KeyCode.W when !ctrl && !viewport.IsFlying: viewport.gizmoMode = FilmViewportView.GizmoMode.Move; break;
                case KeyCode.E when !ctrl && !viewport.IsFlying: viewport.gizmoMode = FilmViewportView.GizmoMode.Rotate; break;
                case KeyCode.R when !ctrl: viewport.BeginManipulation(FilmViewportView.Manipulation.Rotate); break;
                case KeyCode.L when !ctrl: controller.Loop = !controller.Loop; break;
                default: return;
            }
            e.Use();
        }

        public void Save()
        {
            if (string.IsNullOrEmpty(controller.ProjectFolder) && Project.name == "Untitled") OpenSaveAs();
            else controller.SaveProject();
        }

        private static readonly string[] Menus = { "File", "Edit", "Create", "Windows", "View", "Record", "Help" };

        private void DrawMenuBar(Rect rect)
        {
            FilmGui.Fill(rect, FilmGui.Header);
            float x = rect.x + 4;
            foreach (string menu in Menus)
            {
                float width = FilmGui.Label.CalcSize(new GUIContent(menu)).x + 16;
                var r = new Rect(x, rect.y + 1, width, rect.height - 2);
                menuHeaders[menu] = r;
                if (GUI.Button(r, menu, menuOpen == menu ? FilmGui.TreeSelected : FilmGui.Tree))
                {
                    popupItems = null;
                    menuOpen = menuOpen == menu ? null : menu;
                    menuRect = new Rect(r.x, rect.yMax, 230, 0);
                }
                x += width;
            }
            string title = (controller.Dirty ? "* " : "") + Project.name + (string.IsNullOrEmpty(controller.ProjectFolder) ? " (unsaved)" : "");
            GUI.Label(new Rect(x + 20, rect.y + 3, 500, rect.height), "GPhys Filmmaker  —  " + title, FilmGui.Small);
            var rec = new Rect(rect.xMax - 120, rect.y + 2, 112, rect.height - 4);
            var previous = GUI.backgroundColor;
            GUI.backgroundColor = FilmGui.Record;
            if (GUI.Button(rec, "● Record (Ctrl+R)", FilmGui.Toolbar)) controller.StartRecording();
            GUI.backgroundColor = previous;
        }

        private List<(string label, Action action, bool enabled)> MenuItems(string menu)
        {
            var c = controller;
            var items = new List<(string, Action, bool)>();
            void Add(string label, Action action, bool enabled = true) => items.Add((label, action, enabled));
            switch (menu)
            {
                case "File":
                    Add("New Project        Ctrl+N", () => Confirm("Start a new project?", () => c.NewProject()));
                    Add("Open Project...    Ctrl+O", OpenOpenDialog);
                    Add("Open Recent...", OpenRecentDialog);
                    Add("Save               Ctrl+S", Save);
                    Add("Save As...         Ctrl+Shift+S", OpenSaveAs);
                    Add("Import Sound from File...", ImportSoundFromFile);
                    Add("Import Sound from GPhys...", () => OpenImportSound(ImportSource.Bundles));
                    Add("Export Movie...    Ctrl+E", () => tab = BottomTab.Render);
                    Add("Last Render (preview)...", ShowRenderDone, c.LastRender != null);
                    Add("Upload to YouTube...", () => OpenYouTube(null));
                    Add("Export Still (PNG)", () => c.RenderStill());
                    Add("Open Project Folder", () => FilmmakerController.OpenFolder(c.ProjectFolder ?? FilmProjectStore.ProjectsRoot(c.Host.DataRoot)), true);
                    Add("Close Filmmaker    F9", c.Close);
                    break;
                case "Edit":
                    Add("Undo " + c.UndoLabel + "    Ctrl+Z", c.Undo, c.CanUndo);
                    Add("Redo " + c.RedoLabel + "    Ctrl+Y", c.Redo, c.CanRedo);
                    Add("Set Key on Selection    K", KeySelection);
                    Add("Delete Selection    Del", DeleteSelection);
                    Add("Duplicate Selection", DuplicateSelection);
                    Add((autoKey ? "[x] " : "   ") + "Auto Key", () => autoKey = !autoKey);
                    Add("Fit Movie Length to Content", () => { c.RecordUndo("Fit Length"); Project.duration = Mathf.Max(1f, Project.ContentEnd()); });
                    break;
                case "Create":
                    Add("Player (gorilla) to animate", AddLocalPlayerSet);
                    Add("NPC / Prop to animate...", OpenAddSet);
                    {
                        var specials = new List<FilmSpecialSet>();
                        try { c.Host.ListSpecialSets(specials); } catch (Exception swallowed) { Log.Chatty($"FilmEditorUI.MenuItems shrugged off {swallowed.GetType().Name}: {swallowed.Message}"); }
                        foreach (var special in specials)
                        {
                            var key = special.key;
                            var label = special.label;
                            Add(label + " to animate", () =>
                            {
                                var set = c.AddSpecialSet(key, label);
                                if (set != null) Select(FilmSelection.Of(FilmSelectionKind.Puppet, set.id));
                            });
                        }
                    }
                    Add("Camera From View    C", () => Select(FilmSelection.Of(FilmSelectionKind.Camera, c.AddCameraFromView().id)));
                    Add("Point Light", () => Select(FilmSelection.Of(FilmSelectionKind.Light, c.AddLight(LightType.Point).id)));
                    Add("Spot Light", () => Select(FilmSelection.Of(FilmSelectionKind.Light, c.AddLight(LightType.Spot).id)));
                    Add("Directional Light", () => Select(FilmSelection.Of(FilmSelectionKind.Light, c.AddLight(LightType.Directional).id)));
                    Add("Shot at Playhead", () => Select(FilmSelection.Of(FilmSelectionKind.Shot, c.AddShot(c.ViewMode == FilmViewMode.Camera ? c.ViewCameraId : "").id)));
                    Add("Title / Text", () => Select(FilmSelection.Of(FilmSelectionKind.Title, c.AddTitle().id)));
                    Add("Map Change at Playhead...", () => OpenMaps(Playhead, true));
                    Add("Gib a Player...", () => OpenGib(null));
                    Add("Marker    M", () => { c.RecordUndo("Add Marker"); Project.markers.Add(new FilmMarker { time = Playhead, label = "Marker" }); });
                    break;
                case "Windows":
                    Add("Clip Editor", () => tab = BottomTab.Clips);
                    Add("Graph Editor", () => tab = BottomTab.Graph);
                    Add("Render / Export", () => tab = BottomTab.Render);
                    Add("Project & Recording Settings", () => tab = BottomTab.Project);
                    Add("Effects (post processing)", () => Select(FilmSelection.Of(FilmSelectionKind.Effects, "fx")));
                    Add("Lighting Environment", () => Select(FilmSelection.Of(FilmSelectionKind.Environment, "env")));
                    Add("Maps...", () => OpenMaps(Playhead));
                    Add("YouTube Upload...", () => OpenYouTube(null));
                    break;
                case "View":
                    Add((c.ViewMode == FilmViewMode.Scene ? "[x] " : "   ") + "Scene Camera (shots)    1", () => c.ViewMode = FilmViewMode.Scene);
                    Add((c.ViewMode == FilmViewMode.Work ? "[x] " : "   ") + "Work Camera    2", () => c.ViewMode = FilmViewMode.Work);
                    foreach (var cam in Project.cameras)
                    {
                        var id = cam.id;
                        Add((c.ViewMode == FilmViewMode.Camera && c.ViewCameraId == id ? "[x] " : "   ") + "Through " + cam.name, () => { c.ViewMode = FilmViewMode.Camera; c.ViewCameraId = id; });
                    }
                    Add((c.ShowGizmos ? "[x] " : "   ") + "Gizmos", () => c.ShowGizmos = !c.ShowGizmos);
                    Add((viewport.safeFrame ? "[x] " : "   ") + "Safe Frame Guides", () => viewport.safeFrame = !viewport.safeFrame);
                    Add("Hide Editor (preview)    Tab", () => hideUI = true);
                    break;
                case "Record":
                    Add("Record New Take    Ctrl+R", c.StartRecording);
                    Add("Recording Settings...", () => tab = BottomTab.Project);
                    break;
                case "Help":
                    Add("Shortcuts & Guide", () => tab = BottomTab.Help);
                    Add("FFmpeg: " + (string.IsNullOrEmpty(c.FfmpegPath) ? "not found" : "found"), () => { dialog = Dialog.Ffmpeg; textInput = c.ConfiguredFfmpeg ?? ""; });
                    break;
            }
            return items;
        }

        private void DrawMenu()
        {
            var items = MenuItems(menuOpen);
            menuRect.height = items.Count * 22 + 6;
            var e = Event.current;
            if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape) { menuOpen = null; e.Use(); return; }
            if (e.type == EventType.MouseDown && !menuRect.Contains(e.mousePosition) && e.mousePosition.y >= MenuHeight)
            {
                menuOpen = null;
                e.Use();
                return;
            }
            if (DrawItemList(menuRect, items, out var chosen))
            {
                menuOpen = null;
                chosen?.Invoke();
            }
        }

        private void DrawTree(Rect rect)
        {
            FilmGui.Fill(rect, FilmGui.Panel);
            FilmGui.Fill(new Rect(rect.x, rect.y, rect.width, 20), FilmGui.Header);
            GUI.Label(new Rect(rect.x + 6, rect.y + 2, rect.width, 18), "Animation Set Editor", FilmGui.HeaderStyle);
            if (GUI.Button(new Rect(rect.xMax - 24, rect.y + 1, 22, 18), "+", FilmGui.Toolbar)) { menuOpen = "Create"; menuRect = new Rect(rect.xMax - 24, rect.y + 20, 230, 0); }
            GUILayout.BeginArea(new Rect(rect.x + 2, rect.y + 22, rect.width - 4, rect.height - 24));
            treeScroll = GUILayout.BeginScrollView(treeScroll);
            var p = Project;

            Item(FilmSelection.Of(FilmSelectionKind.Effects, "fx"), "Effects (post processing)", 0);
            Item(FilmSelection.Of(FilmSelectionKind.Environment, "env"), "Lighting Environment", 0);
            if (Group("maps", $"Maps ({p.mapCues.Count + 1})"))
            {
                Item(FilmSelection.Of(FilmSelectionKind.MapCue, ""), "⌂ Start: " + controller.MapTitle(p.startMapId), 1);
                foreach (var cue in p.mapCues.OrderBy(m => m.start))
                    Item(FilmSelection.Of(FilmSelectionKind.MapCue, cue.id), $"⌂ {cue.start:0.00}s: {controller.MapTitle(cue.mapId)}{(cue.muted ? " (muted)" : "")}", 1);
            }

            if (Group("cameras", $"Cameras ({p.cameras.Count})"))
                foreach (var cam in p.cameras) Item(FilmSelection.Of(FilmSelectionKind.Camera, cam.id), "[Cam] " + cam.name, 1);
            if (Group("lights", $"Lights ({p.lights.Count})"))
                foreach (var light in p.lights) Item(FilmSelection.Of(FilmSelectionKind.Light, light.id), "[Light] " + light.name, 1);
            if (Group("sets", $"Animation Sets ({p.puppets.Count})"))
                foreach (var puppet in p.puppets)
                {
                    string key = "set:" + puppet.id;
                    bool open = ItemFold(key, FilmSelection.Of(FilmSelectionKind.Puppet, puppet.id), puppet.name, 1);
                    if (!open) continue;
                    foreach (var motion in puppet.motions) Item(FilmSelection.Of(FilmSelectionKind.Motion, motion.id), "▶ " + motion.clipName, 2);
                    NodeList(puppet.id, -1, controller.Playback.FindPuppet(puppet.id, -1), 2);
                }
            if (Group("clips", $"Recording Clips ({p.clips.Count})"))
                foreach (var clip in p.clips)
                {
                    string key = "clip:" + clip.id;
                    if (!ItemFold(key, FilmSelection.Of(FilmSelectionKind.Clip, clip.id), clip.name + (clip.visible ? "" : " (hidden)"), 1)) continue;
                    var loaded = controller.Library.Get(clip.recordingId);
                    if (loaded == null) { GUILayout.Label("      (recording missing)", FilmGui.Small); continue; }
                    foreach (var track in loaded.recording.tracks)
                    {
                        string trackKey = key + ":" + track.id;
                        bool hidden = clip.hiddenTracks.Contains(track.id);
                        string label = $"{KindIcon(track.kind)} {track.label}{(hidden ? " (hidden)" : "")}{(track.endReason == FilmTrackEnd.Destroyed ? " (dead)" : "")}";
                        if (!ItemFold(trackKey, FilmSelection.Of(FilmSelectionKind.Track, clip.id, track.id), label, 2)) continue;
                        NodeList(clip.id, track.id, controller.Playback.FindPuppet(clip.id, track.id), 3, track);
                    }
                }
            if (Group("recordings", $"Recordings ({p.recordings.Count})"))
                foreach (var rec in p.recordings) Item(FilmSelection.Of(FilmSelectionKind.Recording, rec.id), $"[Rec] {rec.name} ({rec.duration:0.0}s)", 1);
            if (Group("shots", $"Shots ({p.shots.Count})"))
                foreach (var shot in p.shots.OrderBy(s => s.start)) Item(FilmSelection.Of(FilmSelectionKind.Shot, shot.id), shot.name, 1);
            if (Group("sounds", $"Sounds ({p.sounds.Count})"))
                foreach (var sound in p.sounds) Item(FilmSelection.Of(FilmSelectionKind.Sound, sound.id), "♪ " + sound.name, 1);
            if (Group("titles", $"Titles ({p.titles.Count})"))
                foreach (var title in p.titles) Item(FilmSelection.Of(FilmSelectionKind.Title, title.id), "T " + title.text, 1);
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        private static string KindIcon(FilmTrackKind kind)
        {
            switch (kind)
            {
                case FilmTrackKind.Player: return "[Player]";
                case FilmTrackKind.Npc: return "[NPC]";
                case FilmTrackKind.Camera: return "[Cam]";
                case FilmTrackKind.Effect: return "[FX]";
                case FilmTrackKind.Light: return "[Light]";
                case FilmTrackKind.Vehicle: return "[Veh]";
                case FilmTrackKind.Weapon: return "[Wpn]";
                case FilmTrackKind.Decal: return "[Decal]";
                case FilmTrackKind.Ragdoll: return "[Rag]";
                default: return "[Obj]";
            }
        }

        private void NodeList(string ownerId, int trackId, FilmPuppet puppet, int indent, FilmTrackData track = null)
        {
            int count = track != null ? track.nodes.Count : puppet?.nodes.Length ?? 0;
            int shown = 0;
            for (int i = 0; i < count && shown < 400; i++)
            {
                string name = track != null ? track.nodes[i].name : puppet.nodes[i] != null ? puppet.nodes[i].name : "?";
                int depth = 0;
                if (track != null) for (int p = track.nodes[i].parent; p >= 0 && depth < 12; p = track.nodes[p].parent) depth++;
                bool hasLayer = Project.FindBone(ownerId, trackId, i) != null;
                Item(FilmSelection.Of(FilmSelectionKind.Node, ownerId, trackId, i), (hasLayer ? "◊ " : "") + name, indent + Mathf.Min(depth, 8) * 0.5f);
                shown++;
            }
            if (count > shown) GUILayout.Label(new string(' ', indent * 3) + $"... {count - shown} more", FilmGui.Small);
        }

        private bool Group(string key, string label)
        {
            bool open = expanded.Contains(key);
            if (GUILayout.Button((open ? "▼ " : "► ") + label, FilmGui.HeaderStyle))
            {
                if (open) expanded.Remove(key); else expanded.Add(key);
            }
            return open;
        }

        private void Item(FilmSelection target, string label, float indent)
        {
            bool selected = selection.kind == target.kind && selection.id == target.id && selection.track == target.track && selection.node == target.node;
            GUILayout.BeginHorizontal();
            GUILayout.Space(indent * 12f + 14f);
            if (GUILayout.Button(label, selected ? FilmGui.TreeSelected : FilmGui.Tree)) Select(target);
            GUILayout.EndHorizontal();
        }

        private bool ItemFold(string key, FilmSelection target, string label, float indent)
        {
            bool open = expanded.Contains(key);
            bool selected = selection.kind == target.kind && selection.id == target.id && selection.track == target.track && selection.node == target.node;
            GUILayout.BeginHorizontal();
            GUILayout.Space(indent * 12f);
            if (GUILayout.Button(open ? "▼" : "►", FilmGui.Tree, GUILayout.Width(14)))
            {
                if (open) expanded.Remove(key); else expanded.Add(key);
            }
            if (GUILayout.Button(label, selected ? FilmGui.TreeSelected : FilmGui.Tree)) Select(target);
            GUILayout.EndHorizontal();
            return open;
        }

        private void DrawInspector(Rect rect)
        {
            FilmGui.Fill(rect, FilmGui.Panel);
            FilmGui.Fill(new Rect(rect.x, rect.y, rect.width, 20), FilmGui.Header);
            GUI.Label(new Rect(rect.x + 6, rect.y + 2, rect.width, 18), "Inspector", FilmGui.HeaderStyle);
            GUI.Label(new Rect(rect.xMax - 90, rect.y + 3, 88, 18), autoKey ? "Auto Key ON" : "Auto Key off", FilmGui.Small);
            GUILayout.BeginArea(new Rect(rect.x + 4, rect.y + 22, rect.width - 8, rect.height - 24));
            inspectorScroll = GUILayout.BeginScrollView(inspectorScroll);
            if (Event.current.type == EventType.Layout || !inspectedValid) { inspected = selection; inspectedValid = true; }
            if (Event.current.type == EventType.Layout) motionFilterShown = motionFilter;
            var inspector = new FilmInspector(this);
            inspector.Draw(inspected);
            GUILayout.EndScrollView();
            GUILayout.EndArea();
            var run = deferred;
            deferred = null;
            run?.Invoke();
        }

        public void FocusMotionList()
        {
            focusMotionSearch = true;
        }

        public FilmMotionClip AddMotion(string setId, string clipName, float? at = null)
        {
            var set = Project.FindPuppet(setId);
            if (set == null || FilmMotionLibrary.Find(set.sourceKey, clipName) == null) return null;
            controller.RecordUndo("Add Animation");
            var motion = new FilmMotionClip { id = Project.NewId("motion"), clipName = clipName, start = Mathf.Max(0f, at ?? Playhead) };
            if (set.motions.Count % 2 == 1) motion.color = new Color(0.75f, 0.45f, 0.3f);
            set.motions.Add(motion);
            Project.duration = Mathf.Max(Project.duration, Project.ContentEnd());
            controller.Evaluate();
            return motion;
        }

        public void KeyWholePose(string setId)
        {
            var set = Project.FindPuppet(setId);
            if (set == null) return;
            var t = Playhead;
            controller.RecordUndo("Key Pose");
            set.rootPosition.SetKey(t, set.rootPosition.Evaluate(t));
            set.rootRotation.SetKey(t, set.rootRotation.Evaluate(t));
            foreach (var bone in Project.bones)
            {
                if (bone.ownerId != setId) continue;
                bone.position.SetKey(t, bone.position.Evaluate(t));
                bone.rotation.SetKey(t, bone.rotation.Evaluate(t));
            }
            controller.Message("Keyed the pose at " + t.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + "s.");
        }

        public void ResetPose(string setId)
        {
            var t = Playhead;
            controller.RecordUndo("Reset Pose");
            foreach (var bone in Project.bones)
            {
                if (bone.ownerId != setId || !bone.additive) continue;
                if (bone.position.IsAnimated) bone.position.SetKey(t, Vector3.zero); else bone.position.Default = Vector3.zero;
                if (bone.rotation.IsAnimated) bone.rotation.SetKey(t, Quaternion.identity); else bone.rotation.defaultValue = Quaternion.identity;
                if (bone.scale.IsAnimated) bone.scale.SetKey(t, Vector3.one); else bone.scale.Default = Vector3.one;
            }
            controller.Evaluate();
        }

        public bool HasCopiedPose => poseClipboard != null && poseClipboard.Count > 0;

        public void CopyPose(string setId)
        {
            var t = Playhead;
            poseClipboard = new Dictionary<string, (Vector3, Quaternion, Vector3)>();
            foreach (var bone in Project.bones)
                if (bone.ownerId == setId && bone.additive)
                    poseClipboard[bone.nodeName + "#" + bone.node] = (bone.position.Evaluate(t), bone.rotation.Evaluate(t), bone.scale.Evaluate(t));
            controller.Message($"Copied {poseClipboard.Count} posed bones.");
        }

        public void PastePose(string setId)
        {
            if (!HasCopiedPose) return;
            var puppet = controller.Playback.FindPuppet(setId, -1);
            if (puppet == null) return;
            var t = Playhead;
            controller.RecordUndo("Paste Pose");
            int pasted = 0;
            foreach (var pair in poseClipboard)
            {
                int hash = pair.Key.LastIndexOf('#');
                string name = pair.Key.Substring(0, hash);
                int.TryParse(pair.Key.Substring(hash + 1), out int index);
                int node = index < puppet.nodes.Length && puppet.nodes[index] != null && puppet.nodes[index].name == name ? index : Array.FindIndex(puppet.nodes, n => n != null && n.name == name);
                if (node <= 0) continue;
                var bone = GetOrCreateBone(setId, -1, node);
                bone.position.SetKey(t, pair.Value.pos);
                bone.rotation.SetKey(t, pair.Value.rot);
                bone.scale.SetKey(t, pair.Value.scale);
                pasted++;
            }
            controller.Evaluate();
            controller.Message($"Pasted {pasted} bones.");
        }

        private void DrawBottom(Rect rect)
        {
            FilmGui.Fill(rect, FilmGui.PanelDark);
            var tabs = new[] { ("Clip Editor", BottomTab.Clips), ("Graph Editor", BottomTab.Graph), ("Render", BottomTab.Render), ("Project", BottomTab.Project), ("Help", BottomTab.Help) };
            float x = rect.x + 4;
            var shown = tab;
            foreach (var (labelText, value) in tabs)
            {
                var r = new Rect(x, rect.y + 2, 100, 20);
                if (GUI.Button(r, labelText, tab == value ? FilmGui.TreeSelected : FilmGui.Toolbar)) tab = value;
                x += 102;
            }
            var body = new Rect(rect.x, rect.y + 24, rect.width, rect.height - 24);
            switch (shown)
            {
                case BottomTab.Clips: timeline.DrawClips(body); break;
                case BottomTab.Graph: timeline.DrawGraph(body); break;
                case BottomTab.Render: DrawRender(body); break;
                case BottomTab.Project: DrawProject(body); break;
                case BottomTab.Help: DrawHelp(body); break;
            }
        }

        private void DrawStatus(Rect rect)
        {
            FilmGui.Fill(rect, FilmGui.Header);
            var c = controller;
            string message = Time.unscaledTime - c.LastMessageTime < 8f ? c.LastMessage : "";
            string stats = $"Puppets {c.Playback.VisiblePuppetCount}/{c.Playback.PuppetCount}   Voices {c.AudioPreview.ActiveCount}   " +
                $"{(c.Playing ? ">" : "||")} {FilmGui.Time(c.Playhead, Project.render.fps)}   {Project.render.width}x{Project.render.height} @ {Project.render.fps:0.##}   " +
                $"FFmpeg: {(string.IsNullOrEmpty(c.FfmpegPath) ? "missing" : "ok")}   {1f / Mathf.Max(0.0001f, Time.unscaledDeltaTime):0} fps";
            GUI.Label(new Rect(rect.x + 6, rect.y + 2, rect.width * 0.55f, rect.height), message, FilmGui.Small);
            var size = FilmGui.Small.CalcSize(new GUIContent(stats));
            GUI.Label(new Rect(rect.xMax - size.x - 8, rect.y + 2, size.x + 4, rect.height), stats, FilmGui.Small);
        }

        private void DrawRender(Rect rect)
        {
            var c = controller;
            var r = Project.render;
            GUILayout.BeginArea(new Rect(rect.x + 8, rect.y + 4, rect.width - 16, rect.height - 8));
            renderScroll = GUILayout.BeginScrollView(renderScroll);
            GUILayout.BeginHorizontal();
            GUILayout.BeginVertical(GUILayout.Width(420));
            GUILayout.Label("Movie", FilmGui.HeaderStyle);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Resolution", FilmGui.Label, GUILayout.Width(110));
            foreach (var (w, h, name) in new[] { (1280, 720, "720p"), (1920, 1080, "1080p"), (2560, 1440, "1440p"), (3840, 2160, "4K"), (1080, 1920, "Vertical"), (1080, 1080, "Square") })
            {
                if (GUILayout.Toggle(r.width == w && r.height == h, name, FilmGui.Toolbar) && (r.width != w || r.height != h))
                {
                    c.RecordUndo("Resolution");
                    r.width = w;
                    r.height = h;
                }
            }
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUILayout.Label("Custom size", FilmGui.Label, GUILayout.Width(110));
            int nw = Mathf.RoundToInt(FilmGui.DelayedFloatField("w", r.width, 60));
            GUILayout.Label("x", FilmGui.Label, GUILayout.Width(12));
            int nh = Mathf.RoundToInt(FilmGui.DelayedFloatField("h", r.height, 60));
            if (nw != r.width || nh != r.height)
            {
                c.RecordUndo("Resolution");
                r.width = FilmGui.EvenSize(nw);
                r.height = FilmGui.EvenSize(nh);
            }
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUILayout.Label("Frame rate", FilmGui.Label, GUILayout.Width(110));
            foreach (float fps in new[] { 24f, 25f, 30f, 48f, 50f, 60f, 120f })
                if (GUILayout.Toggle(Mathf.Approximately(r.fps, fps), fps.ToString(CultureInfo.InvariantCulture), FilmGui.Toolbar) && !Mathf.Approximately(r.fps, fps)) { c.RecordUndo("Frame Rate"); r.fps = fps; }
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUILayout.Label("Movie length (s)", FilmGui.Label, GUILayout.Width(110));
            float duration = FilmGui.FloatField("d", Project.duration, 70);
            if (!Mathf.Approximately(duration, Project.duration)) { c.RecordUndo("Length"); Project.duration = Mathf.Max(1f, duration); }
            if (GUILayout.Button("Fit to content", FilmGui.Toolbar)) { c.RecordUndo("Length"); Project.duration = Mathf.Max(1f, Project.ContentEnd()); }
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUILayout.Label("Range (s)", FilmGui.Label, GUILayout.Width(110));
            r.rangeStart = Mathf.Max(0f, FilmGui.FloatField("rs", r.rangeStart, 60));
            GUILayout.Label("to", FilmGui.Label, GUILayout.Width(18));
            r.rangeEnd = FilmGui.FloatField("re", r.rangeEnd, 60);
            GUILayout.Label("(-1 = end)", FilmGui.Small);
            GUILayout.EndHorizontal();
            GUILayout.Space(6);
            GUILayout.Label("Quality", FilmGui.HeaderStyle);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Motion blur samples", FilmGui.Label, GUILayout.Width(140));
            r.motionBlurSamples = Mathf.RoundToInt(GUILayout.HorizontalSlider(r.motionBlurSamples, 1, 16, GUILayout.Width(160)));
            GUILayout.Label(r.motionBlurSamples == 1 ? "off" : r.motionBlurSamples.ToString(), FilmGui.Label);
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUILayout.Label("Shutter angle", FilmGui.Label, GUILayout.Width(140));
            r.shutterAngle = Mathf.Round(GUILayout.HorizontalSlider(r.shutterAngle, 0f, 360f, GUILayout.Width(160)));
            GUILayout.Label(r.shutterAngle + "°", FilmGui.Label);
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUILayout.Label("Supersampling", FilmGui.Label, GUILayout.Width(140));
            for (int s = 1; s <= 3; s++)
                if (GUILayout.Toggle(r.supersample == s, s + "x", FilmGui.Toolbar)) r.supersample = s;
            GUILayout.EndHorizontal();
            r.includeOverlays = GUILayout.Toggle(r.includeOverlays, " Burn in titles, letterbox and fades", FilmGui.Label);
            GUILayout.EndVertical();

            GUILayout.BeginVertical(GUILayout.Width(420));
            GUILayout.Label("Encoding (FFmpeg)", FilmGui.HeaderStyle);
            foreach (string preset in FilmExportPresets.All)
                if (GUILayout.Toggle(r.preset == preset, " " + FilmExportPresets.Label(preset), FilmGui.Label) && r.preset != preset) r.preset = preset;
            GUILayout.BeginHorizontal();
            GUILayout.Label("Quality (CRF, lower = better)", FilmGui.Label, GUILayout.Width(180));
            r.quality = Mathf.RoundToInt(GUILayout.HorizontalSlider(r.quality, 0, 40, GUILayout.Width(120)));
            GUILayout.Label(r.quality.ToString(), FilmGui.Label);
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUILayout.Label("Encoder speed", FilmGui.Label, GUILayout.Width(180));
            foreach (string speed in new[] { "fast", "medium", "slow", "veryslow" })
                if (GUILayout.Toggle(r.encoderSpeed == speed, speed, FilmGui.Toolbar)) r.encoderSpeed = speed;
            GUILayout.EndHorizontal();
            r.hardwareEncoder = GUILayout.Toggle(r.hardwareEncoder, " Use GPU encoder when available (NVENC/AMF/QSV)", FilmGui.Label);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Audio", FilmGui.Label, GUILayout.Width(60));
            foreach (FilmAudioMode mode in Enum.GetValues(typeof(FilmAudioMode)))
                if (GUILayout.Toggle(r.audio == mode, mode.ToString(), FilmGui.Toolbar)) r.audio = mode;
            GUILayout.EndHorizontal();
            GUILayout.Label("Scene Remix re-mixes recorded sounds from the shot camera; Live Mix uses what you heard while recording.", FilmGui.Small);
            GUILayout.BeginHorizontal();
            GUILayout.Label("File name", FilmGui.Label, GUILayout.Width(80));
            r.fileName = GUILayout.TextField(r.fileName ?? "", GUILayout.Width(200));
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUILayout.Label("Output folder", FilmGui.Label, GUILayout.Width(80));
            r.outputFolder = GUILayout.TextField(r.outputFolder ?? "", GUILayout.Width(200));
            if (GUILayout.Button("Browse...", FilmGui.Toolbar, GUILayout.Width(70)))
            {
                var render = r;
                FilmFileDialog.PickFolder("Where should movies be saved?", Directory.Exists(render.outputFolder ?? "") ? render.outputFolder : c.ProjectFolder,
                    path => { if (!string.IsNullOrEmpty(path)) render.outputFolder = path; });
            }
            GUILayout.EndHorizontal();
            GUILayout.Label(string.IsNullOrEmpty(r.outputFolder) ? "(empty = project's renders folder)" : "", FilmGui.Small);
            r.openFolderWhenDone = GUILayout.Toggle(r.openFolderWhenDone, " Open folder when done", FilmGui.Label);
            bool upload = GUILayout.Toggle(Project.youtube.uploadAfterExport, " Upload to YouTube when done" + (c.YouTube.SignedIn ? "" : " (sign in first)"), FilmGui.Label);
            if (upload != Project.youtube.uploadAfterExport) { c.RecordUndo("YouTube Upload"); Project.youtube.uploadAfterExport = upload; }
            GUILayout.EndVertical();

            GUILayout.BeginVertical();
            GUILayout.Label("Export", FilmGui.HeaderStyle);
            GUILayout.Label("FFmpeg: " + (string.IsNullOrEmpty(c.FfmpegPath) ? "NOT FOUND" : c.FfmpegPath), FilmGui.Small);
            if (GUILayout.Button("Set FFmpeg path...", FilmGui.Toolbar, GUILayout.Width(160))) { dialog = Dialog.Ffmpeg; textInput = c.ConfiguredFfmpeg ?? ""; }
            float frames = (r.rangeEnd > r.rangeStart ? r.rangeEnd - r.rangeStart : Project.duration - r.rangeStart) * r.fps;
            GUILayout.Label($"{Mathf.Max(0, Mathf.RoundToInt(frames))} frames, {FilmExportPresets.Label(r.preset)}", FilmGui.Label);
            var previous = GUI.backgroundColor;
            GUI.backgroundColor = new Color(0.3f, 0.75f, 0.35f);
            if (GUILayout.Button("Export Movie", GUILayout.Height(36), GUILayout.Width(200))) c.StartExport();
            GUI.backgroundColor = previous;
            if (GUILayout.Button("Export Still (PNG) at Playhead", FilmGui.Toolbar, GUILayout.Width(200))) c.RenderStill();
            GUILayout.BeginHorizontal();
            GUI.enabled = c.LastRender != null;
            if (GUILayout.Button("Last render...", FilmGui.Toolbar, GUILayout.Width(98))) ShowRenderDone();
            GUI.enabled = true;
            if (GUILayout.Button("YouTube...", FilmGui.Toolbar, GUILayout.Width(98))) OpenYouTube(null);
            GUILayout.EndHorizontal();
            if (c.Export != null)
            {
                GUILayout.Space(6);
                GUILayout.Label("Last export: " + c.Export.Status, FilmGui.Small);
                foreach (string line in c.Export.Log.Skip(Math.Max(0, c.Export.Log.Count - 6))) GUILayout.Label(line, FilmGui.Small);
                if (c.Export.Done && GUILayout.Button("Show in folder", FilmGui.Toolbar, GUILayout.Width(140)))
                    FilmmakerController.OpenFolder(Path.GetDirectoryName(c.Export.OutputPath));
            }
            GUILayout.EndVertical();
            GUILayout.EndHorizontal();
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        private void DrawExportOverlay(float w, float h)
        {
            var job = controller.Export;
            FilmGui.Fill(new Rect(0, 0, w, h), new Color(0.05f, 0.05f, 0.06f, 1f));
            var box = new Rect(w * 0.5f - 260, h * 0.5f - 90, 520, 180);
            FilmGui.Fill(box, FilmGui.Panel);
            GUI.Label(new Rect(box.x, box.y + 10, box.width, 30), "Exporting movie", FilmGui.Big);
            if (job != null)
            {
                var bar = new Rect(box.x + 20, box.y + 56, box.width - 40, 18);
                FilmGui.Fill(bar, FilmGui.PanelDark);
                FilmGui.Fill(new Rect(bar.x, bar.y, bar.width * job.Progress, bar.height), FilmGui.Accent);
                GUI.Label(new Rect(box.x + 20, box.y + 80, box.width - 40, 20), job.Status, FilmGui.Centered);
                double remaining = job.FramesRendered > 0 ? job.Elapsed.TotalSeconds / job.FramesRendered * (job.FrameCount - job.FramesRendered) : 0;
                GUI.Label(new Rect(box.x + 20, box.y + 100, box.width - 40, 20), $"Elapsed {job.Elapsed:mm\\:ss}   Remaining ~{TimeSpan.FromSeconds(remaining):mm\\:ss}", FilmGui.Centered);
            }
            if (GUI.Button(new Rect(box.center.x - 60, box.yMax - 40, 120, 28), "Cancel")) controller.CancelExport();
        }

        private void DrawProject(Rect rect)
        {
            var c = controller;
            var rec = Project.record;
            GUILayout.BeginArea(new Rect(rect.x + 8, rect.y + 4, rect.width - 16, rect.height - 8));
            projectScroll = GUILayout.BeginScrollView(projectScroll);
            GUILayout.BeginHorizontal();
            GUILayout.BeginVertical(GUILayout.Width(380));
            GUILayout.Label("Project", FilmGui.HeaderStyle);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Name", FilmGui.Label, GUILayout.Width(60));
            string name = GUILayout.TextField(Project.name, GUILayout.Width(220));
            if (name != Project.name) { c.RecordUndo("Rename Project"); Project.name = name; }
            GUILayout.EndHorizontal();
            GUILayout.Label("Folder: " + (c.ProjectFolder ?? "(not saved yet)"), FilmGui.Small);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("New", FilmGui.Toolbar)) Confirm("Start a new project?", () => c.NewProject());
            if (GUILayout.Button("Open...", FilmGui.Toolbar)) OpenOpenDialog();
            if (GUILayout.Button("Save", FilmGui.Toolbar)) Save();
            if (GUILayout.Button("Save As...", FilmGui.Toolbar)) OpenSaveAs();
            GUILayout.EndHorizontal();
            GUILayout.Label("Notes", FilmGui.Label);
            Project.notes = GUILayout.TextArea(Project.notes ?? "", GUILayout.Height(50), GUILayout.Width(360));
            if (c.LoadWarnings.Count > 0)
            {
                GUILayout.Label("Load warnings", FilmGui.HeaderStyle);
                foreach (string warning in c.LoadWarnings) GUILayout.Label(warning, FilmGui.Small);
            }
            GUILayout.EndVertical();

            GUILayout.BeginVertical(GUILayout.Width(380));
            GUILayout.Label("Recording", FilmGui.HeaderStyle);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Sample rate", FilmGui.Label, GUILayout.Width(100));
            foreach (float hz in new[] { 15f, 30f, 60f, 90f })
                if (GUILayout.Toggle(Mathf.Approximately(rec.sampleRate, hz), hz + " Hz", FilmGui.Toolbar)) rec.sampleRate = hz;
            GUILayout.EndHorizontal();
            rec.recordPlayers = GUILayout.Toggle(rec.recordPlayers, " Players (you and others)", FilmGui.Label);
            rec.recordNpcs = GUILayout.Toggle(rec.recordNpcs, " NPCs, ragdolls and corpses", FilmGui.Label);
            rec.recordProps = GUILayout.Toggle(rec.recordProps, " Props, vehicles, weapons", FilmGui.Label);
            rec.recordEffects = GUILayout.Toggle(rec.recordEffects, " Effects (particles, lights, beams, decals)", FilmGui.Label);
            rec.recordAudioEvents = GUILayout.Toggle(rec.recordAudioEvents, " Sound events (for scene remix)", FilmGui.Label);
            rec.recordLiveMix = GUILayout.Toggle(rec.recordLiveMix, " Live audio mix (what you hear)", FilmGui.Label);
            rec.recordMicrophone = GUILayout.Toggle(rec.recordMicrophone, " Your voice (microphone)", FilmGui.Label);
            rec.recordVoices = GUILayout.Toggle(rec.recordVoices, " Other players' voices", FilmGui.Label);
            rec.recordPovCamera = GUILayout.Toggle(rec.recordPovCamera, " Player view camera", FilmGui.Label);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Countdown", FilmGui.Label, GUILayout.Width(100));
            rec.countdownSeconds = Mathf.RoundToInt(GUILayout.HorizontalSlider(rec.countdownSeconds, 0, 10, GUILayout.Width(140)));
            GUILayout.Label(rec.countdownSeconds + "s", FilmGui.Label);
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUILayout.Label("Max radius (m)", FilmGui.Label, GUILayout.Width(100));
            rec.maxRadius = FilmGui.FloatField("r", rec.maxRadius, 60);
            GUILayout.Label("0 = everywhere", FilmGui.Small);
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();

            GUILayout.BeginVertical();
            GUILayout.Label("World while editing", FilmGui.HeaderStyle);
            var env = Project.environment;
            bool freeze = GUILayout.Toggle(env.freezeWorld, " Freeze the live game", FilmGui.Label);
            if (freeze != env.freezeWorld) { env.freezeWorld = freeze; c.Host.SetWorldFrozen(freeze); }
            env.hideLiveEntities = GUILayout.Toggle(env.hideLiveEntities, " Hide live NPCs/players (show only recordings)", FilmGui.Label);
            GUILayout.Space(6);
            GUILayout.Label("Recent projects", FilmGui.HeaderStyle);
            foreach (string folder in FilmProjectStore.LoadRecent(c.Host.DataRoot).Take(6))
                if (GUILayout.Button(Path.GetFileName(folder), FilmGui.Tree)) { var f = folder; Confirm("Open " + Path.GetFileName(f) + "?", () => c.OpenProject(f)); }
            GUILayout.EndVertical();
            GUILayout.EndHorizontal();
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        private void DrawHelp(Rect rect)
        {
            GUILayout.BeginArea(new Rect(rect.x + 8, rect.y + 4, rect.width - 16, rect.height - 8));
            helpScroll = GUILayout.BeginScrollView(helpScroll);
            GUILayout.Label("GPhys Filmmaker — quick guide", FilmGui.HeaderStyle);
            GUILayout.Label(
                "1. Ctrl+R records a take: play normally; every NPC, player, prop, effect and sound is captured, including things that die or despawn.\n" +
                "   F9 stops (Esc discards). The take lands on the timeline as a clip, with a 'Player View' camera shot to start from.\n" +
                "2. Cameras: press C to create a camera from the current view. Select it and press K to key it, move the playhead, fly the\n" +
                "   work camera (hold right mouse + WASD/QE, Shift = fast, scroll = speed), select the camera and click 'Set From View' to key again.\n" +
                "3. Shots (Picture track) choose which camera the movie uses. Drag clips to move them, drag edges to trim, right-click for actions.\n" +
                "4. Animate anything: select a bone in the tree or click one in the viewport, press G to move or R to rotate (X/Y/Z lock an axis,\n" +
                "   click to confirm, right-click/Esc to cancel). Recorded bones take additive layers; animation sets (Create menu) are posed directly.\n" +
                "5. Lights, Effects (bloom, depth of field, grading, grain, letterbox, fades) and Titles are all keyable with the ◊ buttons.\n" +
                "6. Graph Editor: drag keys, box-select, set interpolation (Constant/Linear/Smooth/Spline/Ease/Bezier), Smooth/Jitter procedurals.\n" +
                "7. Render tab: pick resolution, fps, motion blur and an FFmpeg preset, then Export Movie. Audio is mixed offline.\n\n" +
                "Shortcuts: Space play/pause · ←/→ frame · Shift+←/→ second · Home/End · K key · Del delete · Ctrl+Z/Y undo/redo · Ctrl+S save\n" +
                "Ctrl+O open · Ctrl+E export · 1 scene camera · 2 work camera · Tab hide editor · M marker · L loop · F frame selection",
                FilmGui.Label);
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        public void KeySelection()
        {
            var t = Playhead;
            var p = Project;
            switch (selection.kind)
            {
                case FilmSelectionKind.Camera:
                {
                    var cam = p.FindCamera(selection.id);
                    if (cam == null) return;
                    controller.RecordUndo("Key Camera");
                    cam.position.SetKey(t, cam.position.Evaluate(t));
                    cam.rotation.SetKey(t, cam.rotation.Evaluate(t));
                    cam.fov.SetKey(t, cam.fov.Evaluate(t));
                    break;
                }
                case FilmSelectionKind.Light:
                {
                    var light = p.FindLight(selection.id);
                    if (light == null) return;
                    controller.RecordUndo("Key Light");
                    light.position.SetKey(t, light.position.Evaluate(t));
                    light.rotation.SetKey(t, light.rotation.Evaluate(t));
                    light.intensity.SetKey(t, light.intensity.Evaluate(t));
                    light.color.SetKey(t, light.color.Evaluate(t));
                    break;
                }
                case FilmSelectionKind.Puppet:
                {
                    var puppet = p.FindPuppet(selection.id);
                    if (puppet == null) return;
                    controller.RecordUndo("Key Animation Set");
                    puppet.rootPosition.SetKey(t, puppet.rootPosition.Evaluate(t));
                    puppet.rootRotation.SetKey(t, puppet.rootRotation.Evaluate(t));
                    break;
                }
                case FilmSelectionKind.Node:
                {
                    controller.RecordUndo("Key Bone");
                    var bone = GetOrCreateBone(selection.id, selection.track, selection.node);
                    if (bone == null) return;
                    bone.position.SetKey(t, bone.position.Evaluate(t));
                    bone.rotation.SetKey(t, bone.rotation.Evaluate(t));
                    break;
                }
                default:
                    controller.Message("Select a camera, light, animation set or bone to key.");
                    return;
            }
            controller.Message("Key set at " + FilmGui.Time(t, p.render.fps));
        }

        public FilmBoneChannel GetOrCreateBone(string ownerId, int trackId, int node)
        {
            var existing = Project.FindBone(ownerId, trackId, node);
            if (existing != null) return existing;
            var puppet = controller.Playback.FindPuppet(ownerId, trackId);
            string nodeName = puppet != null && node >= 0 && node < puppet.nodes.Length && puppet.nodes[node] != null ? puppet.nodes[node].name : "";
            return Project.GetOrAddBone(ownerId, trackId, node, nodeName, true);
        }

        public void DeleteSelection()
        {
            var p = Project;
            var c = controller;
            switch (selection.kind)
            {
                case FilmSelectionKind.Camera: c.RecordUndo("Delete Camera"); p.RemoveCamera(selection.id); break;
                case FilmSelectionKind.Light: c.RecordUndo("Delete Light"); p.lights.RemoveAll(l => l.id == selection.id); break;
                case FilmSelectionKind.Clip: c.RecordUndo("Delete Clip"); p.RemoveClip(selection.id); break;
                case FilmSelectionKind.Track:
                {
                    var clip = p.FindClip(selection.id);
                    if (clip == null) return;
                    c.RecordUndo("Hide Track");
                    if (!clip.hiddenTracks.Contains(selection.track)) clip.hiddenTracks.Add(selection.track);
                    break;
                }
                case FilmSelectionKind.Node:
                    c.RecordUndo("Clear Bone Layer");
                    p.bones.RemoveAll(b => b.Matches(selection.id, selection.track, selection.node));
                    break;
                case FilmSelectionKind.Puppet:
                    c.RecordUndo("Delete Animation Set");
                    p.RemovePuppet(selection.id);
                    break;
                case FilmSelectionKind.Motion:
                {
                    if (p.FindMotion(selection.id, out var owner) == null) return;
                    c.RecordUndo("Delete Motion");
                    owner.motions.RemoveAll(m => m.id == selection.id);
                    break;
                }
                case FilmSelectionKind.MapCue:
                    if (string.IsNullOrEmpty(selection.id))
                    {
                        c.RecordUndo("Reset Start Map");
                        p.startMapId = p.startMapTitle = "";
                        break;
                    }
                    c.RecordUndo("Delete Map Change");
                    p.mapCues.RemoveAll(m => m.id == selection.id);
                    break;
                case FilmSelectionKind.Shot: c.RecordUndo("Delete Shot"); p.shots.RemoveAll(s => s.id == selection.id); break;
                case FilmSelectionKind.Sound: c.RecordUndo("Delete Sound"); p.sounds.RemoveAll(s => s.id == selection.id); break;
                case FilmSelectionKind.Title: c.RecordUndo("Delete Title"); p.titles.RemoveAll(s => s.id == selection.id); break;
                case FilmSelectionKind.Recording:
                {
                    var id = selection.id;
                    Confirm("Delete this recording and every clip that uses it?", () => c.DeleteRecording(id));
                    return;
                }
                default: return;
            }
            selection = default;
            c.AfterStructureChange();
        }

        public void DuplicateSelection()
        {
            var p = Project;
            var c = controller;
            switch (selection.kind)
            {
                case FilmSelectionKind.Camera:
                {
                    var cam = p.FindCamera(selection.id);
                    if (cam == null) return;
                    c.RecordUndo("Duplicate Camera");
                    var copy = FilmJson.Clone(cam);
                    copy.id = p.NewId("cam");
                    copy.name = cam.name + " copy";
                    p.cameras.Add(copy);
                    Select(FilmSelection.Of(FilmSelectionKind.Camera, copy.id));
                    break;
                }
                case FilmSelectionKind.Light:
                {
                    var light = p.FindLight(selection.id);
                    if (light == null) return;
                    c.RecordUndo("Duplicate Light");
                    var copy = FilmJson.Clone(light);
                    copy.id = p.NewId("light");
                    copy.name = light.name + " copy";
                    p.lights.Add(copy);
                    Select(FilmSelection.Of(FilmSelectionKind.Light, copy.id));
                    break;
                }
                case FilmSelectionKind.Clip:
                {
                    var clip = p.FindClip(selection.id);
                    var rec = clip == null ? null : p.FindRecording(clip.recordingId);
                    if (rec == null) return;
                    c.RecordUndo("Duplicate Clip");
                    var copy = FilmJson.Clone(clip);
                    copy.id = p.NewId("clip");
                    copy.start = clip.End(rec.duration);
                    p.clips.Add(copy);
                    c.AfterStructureChange();
                    Select(FilmSelection.Of(FilmSelectionKind.Clip, copy.id));
                    break;
                }
                case FilmSelectionKind.Shot:
                {
                    var shot = p.shots.Find(s => s.id == selection.id);
                    if (shot == null) return;
                    c.RecordUndo("Duplicate Shot");
                    var copy = FilmJson.Clone(shot);
                    copy.id = p.NewId("shot");
                    copy.start = shot.End;
                    p.shots.Add(copy);
                    Select(FilmSelection.Of(FilmSelectionKind.Shot, copy.id));
                    break;
                }
                case FilmSelectionKind.Puppet:
                {
                    var set = p.FindPuppet(selection.id);
                    var template = set == null ? null : controller.Library.GetPuppetTemplate(set.id);
                    if (template == null) return;
                    c.RecordUndo("Duplicate Animation Set");
                    var copy = FilmJson.Clone(set);
                    copy.id = p.NewId("set");
                    copy.name = set.name + " copy";
                    foreach (var motion in copy.motions) motion.id = p.NewId("motion");
                    var copyTemplate = FilmTemplates.CreateTemplate(template, copy.name);
                    controller.Library.SetPuppetTemplate(copy.id, copyTemplate);
                    foreach (var bone in p.bones.FindAll(b => b.ownerId == set.id))
                    {
                        var boneCopy = FilmJson.Clone(bone);
                        boneCopy.ownerId = copy.id;
                        p.bones.Add(boneCopy);
                    }
                    p.puppets.Add(copy);
                    c.AfterStructureChange();
                    Select(FilmSelection.Of(FilmSelectionKind.Puppet, copy.id));
                    break;
                }
                case FilmSelectionKind.Motion:
                {
                    var motion = p.FindMotion(selection.id, out var owner);
                    if (motion == null) return;
                    c.RecordUndo("Duplicate Motion");
                    var copy = FilmJson.Clone(motion);
                    copy.id = p.NewId("motion");
                    copy.start = motion.End(FilmMotionLibrary.ClipLength(owner.sourceKey, motion.clipName));
                    owner.motions.Add(copy);
                    Select(FilmSelection.Of(FilmSelectionKind.Motion, copy.id));
                    break;
                }
                default:
                    controller.Message("Duplicate works on cameras, lights, clips, shots, animation sets and motions.");
                    break;
            }
        }

        private void AddLocalPlayerSet()
        {
            var candidates = new List<FilmCandidate>();
            controller.Host.CollectCandidates(candidates);
            var player = candidates.FirstOrDefault(cd => cd.kind == FilmTrackKind.Player && cd.root != null);
            if (player.root == null) { controller.Message("No player rig found."); return; }
            int players = Project.puppets.Count(p => p.kind == FilmTrackKind.Player);
            var set = controller.AddPuppet(player.sourceKey ?? "player", players == 0 ? player.label ?? "Player" : $"{player.label ?? "Player"} {players + 1}", player.root, FilmTrackKind.Player,
                player.forceActive);
            if (set == null) return;
            Color[] colours = { Color.white, new Color(1f, 0.55f, 0.5f), new Color(0.55f, 0.75f, 1f), new Color(0.6f, 1f, 0.6f), new Color(1f, 0.9f, 0.45f), new Color(0.85f, 0.6f, 1f) };
            set.tint.Default = colours[players % colours.Length];
            Select(FilmSelection.Of(FilmSelectionKind.Puppet, set.id));
        }

        private void Confirm(string text, Action action)
        {
            confirmText = text;
            confirmAction = action;
            dialog = Dialog.Confirm;
        }

        public void Rename(string current, Action<string> apply)
        {
            textInput = current;
            renameAction = apply;
            dialog = Dialog.Rename;
        }

        private void OpenOpenDialog()
        {
            string root = FilmProjectStore.ProjectsRoot(controller.Host.DataRoot);
            Directory.CreateDirectory(root);
            bool shown = FilmFileDialog.OpenFile("Open GPhys Filmmaker project", root, path =>
            {
                if (string.IsNullOrEmpty(path)) return;
                string folder = Directory.Exists(path) ? path : Path.GetDirectoryName(path);
                if (!File.Exists(Path.Combine(folder, FilmProjectStore.ProjectFile))) { controller.Message("That folder has no " + FilmProjectStore.ProjectFile + "."); return; }
                controller.OpenProject(folder);
            }, ("GPhys Filmmaker project", FilmProjectStore.ProjectFile));
            if (!shown) OpenRecentDialog();
        }

        private void OpenRecentDialog()
        {
            projectList = FilmProjectStore.ListProjects(controller.Host.DataRoot);
            dialog = Dialog.Open;
        }

        private void OpenSaveAs()
        {
            string name = Project.name == "Untitled" ? "My Movie" : Project.name;
            string root = FilmProjectStore.ProjectsRoot(controller.Host.DataRoot);
            Directory.CreateDirectory(root);
            string start = string.IsNullOrEmpty(controller.ProjectFolder) ? root : Path.GetDirectoryName(controller.ProjectFolder);
            bool shown = FilmFileDialog.SaveFile("Save GPhys Filmmaker project as (a folder with this name is created)", start, FilmProjectStore.SafeName(name), null,
                path =>
                {
                    if (string.IsNullOrEmpty(path)) return;
                    controller.SaveProjectTo(ProjectFolderFromSavePath(path));
                }, ("Project folder", "*."));
            if (shown) return;
            textInput = name;
            dialog = Dialog.SaveAs;
        }

        public static string ProjectFolderFromSavePath(string path)
        {
            if (string.Equals(Path.GetFileName(path), FilmProjectStore.ProjectFile, StringComparison.OrdinalIgnoreCase)) return Path.GetDirectoryName(path);
            string ext = Path.GetExtension(path);
            return ext.Length > 0 && ext.Length <= 5 && !ext.Contains(" ") ? Path.ChangeExtension(path, null) : path;
        }

        public void ImportSoundFromFile()
        {
            bool shown = FilmFileDialog.OpenFile("Import sound or music", DefaultBrowseFolder(), path =>
            {
                if (string.IsNullOrEmpty(path)) return;
                var sound = controller.ImportSound(path);
                if (sound != null) Select(FilmSelection.Of(FilmSelectionKind.Sound, sound.id));
            }, ("Sound and music", "*.wav;*.mp3;*.ogg;*.flac;*.m4a;*.aac;*.opus"));
            if (!shown) OpenImportSound(ImportSource.Browse);
        }

        public void OpenGameSoundImport() => OpenImportSound(ImportSource.Bundles);

        private void OpenImportSound(ImportSource source)
        {
            importSource = source;
            if (string.IsNullOrEmpty(browsePath)) browsePath = DefaultBrowseFolder();
            bundleSounds.Clear();
            try { controller.Host.ListBundleSounds(bundleSounds); }
            catch (Exception e) { controller.Message("Could not list GPhys sounds: " + e.Message); }
            bundleSounds.Sort((a, b) =>
            {
                int g = string.Compare(a.group, b.group, StringComparison.OrdinalIgnoreCase);
                return g != 0 ? g : string.Compare(a.name, b.name, StringComparison.OrdinalIgnoreCase);
            });
            bundleFilter = bundleFilterShown = "";
            dialogScroll = Vector2.zero;
            dialog = Dialog.ImportSound;
        }

        public IReadOnlyList<FilmBundleSound> ListedBundleSounds => bundleSounds;

        public void ImportBundleSound(FilmBundleSound item)
        {
            StopPreview();
            var clip = controller.Host.LoadBundleSound(item);
            controller.ImportAudioClip(clip, item.name, sound =>
            {
                if (sound != null) Select(FilmSelection.Of(FilmSelectionKind.Sound, sound.id));
            });
        }

        private void PreviewBundleSound(FilmBundleSound item)
        {
            var clip = controller.Host.LoadBundleSound(item);
            if (clip == null) { controller.Message("Could not load " + item.name + "."); return; }
            if (previewSource == null)
            {
                var go = new GameObject("Filmmaker sound preview") { hideFlags = HideFlags.HideAndDontSave };
                UnityEngine.Object.DontDestroyOnLoad(go);
                previewSource = go.AddComponent<AudioSource>();
                previewSource.spatialBlend = 0f;
                previewSource.ignoreListenerPause = true;
            }
            if (previewSource.isPlaying && previewSource.clip == clip) { previewSource.Stop(); return; }
            previewSource.clip = clip;
            previewSource.Play();
        }

        private void StopPreview()
        {
            if (previewSource != null) previewSource.Stop();
        }

        private void OpenAddSet()
        {
            spawnables.Clear();
            controller.Host.ListSpawnables(spawnables);
            spawnables.Sort((a, b) => string.Compare(a.category + a.label, b.category + b.label, StringComparison.OrdinalIgnoreCase));
            searchInput = "";
            dialog = Dialog.AddSet;
        }

        private string DefaultBrowseFolder()
        {
            string music = Environment.GetFolderPath(Environment.SpecialFolder.MyMusic);
            return Directory.Exists(music) ? music : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        }

        private string browseListedPath;
        private bool browseIsFile;
        private string[] browseDirs = Array.Empty<string>(), browseFiles = Array.Empty<string>();
        private string browseError;
        private float browseListedAt;

        private void RefreshBrowseListing(string path)
        {
            if (path == browseListedPath && Time.unscaledTime - browseListedAt < 3f) return;
            if (Event.current.type != EventType.Layout && browseListedPath != null) return;
            browseListedPath = path;
            browseListedAt = Time.unscaledTime;
            browseIsFile = false;
            browseError = null;
            browseDirs = Array.Empty<string>();
            browseFiles = Array.Empty<string>();
            try
            {
                if (File.Exists(path)) { browseIsFile = true; return; }
                if (!Directory.Exists(path)) { browseError = "Folder not found."; return; }
                browseDirs = Directory.GetDirectories(path).OrderBy(d => d, StringComparer.OrdinalIgnoreCase).Take(300).ToArray();
                browseFiles = Directory.GetFiles(path).Where(IsAudioFile).OrderBy(f => f, StringComparer.OrdinalIgnoreCase).Take(500).ToArray();
            }
            catch (Exception ex)
            {
                browseError = ex.Message;
            }
        }

        private Rect dialogCancelRect;

        public Rect DialogCancelRect => dialogCancelRect;

        private void RememberCancelRect()
        {
            if (Event.current.type != EventType.Repaint) return;
            var r = GUILayoutUtility.GetLastRect();
            var topLeft = GUIUtility.GUIToScreenPoint(r.position);
            dialogCancelRect = new Rect(topLeft, r.size);
        }

        private void DrawDialog(float w, float h)
        {
            FilmGui.Fill(new Rect(0, 0, w, h), new Color(0f, 0f, 0f, 0.55f));
            var size = dialog == Dialog.RenderDone ? new Vector2(860, 640) : dialog == Dialog.Maps ? new Vector2(760, 600) :
                dialog == Dialog.YouTube ? new Vector2(680, 620) : new Vector2(600, 440);
            size = new Vector2(Mathf.Min(size.x, w - 20), Mathf.Min(size.y, h - 20));
            var box = new Rect(w * 0.5f - size.x * 0.5f, h * 0.5f - size.y * 0.5f, size.x, size.y);
            FilmGui.Fill(box, FilmGui.Panel);
            FilmGui.Frame(box, FilmGui.Accent);
            GUILayout.BeginArea(new Rect(box.x + 12, box.y + 10, box.width - 24, box.height - 20));
            var e = Event.current;
            bool escape = e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape;
            bool enter = e.type == EventType.KeyDown && (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter);
            switch (dialog)
            {
                case Dialog.Confirm:
                    GUILayout.Label("Confirm", FilmGui.HeaderStyle);
                    GUILayout.Label(confirmText, FilmGui.Label);
                    GUILayout.FlexibleSpace();
                    GUILayout.BeginHorizontal();
                    if (GUILayout.Button("OK", GUILayout.Height(28)) || enter) { dialog = Dialog.None; confirmAction?.Invoke(); }
                    if (GUILayout.Button("Cancel", GUILayout.Height(28)) || escape) dialog = Dialog.None;
                    GUILayout.EndHorizontal();
                    break;
                case Dialog.Rename:
                    GUILayout.Label("Rename", FilmGui.HeaderStyle);
                    GUI.SetNextControlName("film-rename");
                    textInput = GUILayout.TextField(textInput);
                    GUI.FocusControl("film-rename");
                    GUILayout.FlexibleSpace();
                    GUILayout.BeginHorizontal();
                    if (GUILayout.Button("OK", GUILayout.Height(28)) || enter) { dialog = Dialog.None; GUIUtility.keyboardControl = 0; renameAction?.Invoke(textInput); }
                    if (GUILayout.Button("Cancel", GUILayout.Height(28)) || escape) { dialog = Dialog.None; GUIUtility.keyboardControl = 0; }
                    GUILayout.EndHorizontal();
                    break;
                case Dialog.SaveAs:
                    GUILayout.Label("Save project as", FilmGui.HeaderStyle);
                    GUILayout.Label("Projects are saved in " + FilmProjectStore.ProjectsRoot(controller.Host.DataRoot), FilmGui.Small);
                    GUI.SetNextControlName("film-saveas");
                    textInput = GUILayout.TextField(textInput);
                    GUI.FocusControl("film-saveas");
                    GUILayout.FlexibleSpace();
                    GUILayout.BeginHorizontal();
                    if (GUILayout.Button("Save", GUILayout.Height(28)) || enter) { dialog = Dialog.None; GUIUtility.keyboardControl = 0; controller.SaveProjectAs(textInput); }
                    if (GUILayout.Button("Cancel", GUILayout.Height(28)) || escape) { dialog = Dialog.None; GUIUtility.keyboardControl = 0; }
                    GUILayout.EndHorizontal();
                    break;
                case Dialog.Open:
                    GUILayout.Label("Open project", FilmGui.HeaderStyle);
                    dialogScroll = GUILayout.BeginScrollView(dialogScroll, GUILayout.Height(330));
                    if (projectList.Count == 0) GUILayout.Label("No projects yet. Record something and save it!", FilmGui.Label);
                    foreach (var (folder, name, modified) in projectList)
                    {
                        GUILayout.BeginHorizontal();
                        if (GUILayout.Button(name, FilmGui.Toolbar, GUILayout.Width(380)))
                        {
                            dialog = Dialog.None;
                            controller.OpenProject(folder);
                        }
                        GUILayout.Label(modified.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture), FilmGui.Small);
                        GUILayout.EndHorizontal();
                    }
                    GUILayout.EndScrollView();
                    if (GUILayout.Button("Cancel", GUILayout.Height(26)) || escape) dialog = Dialog.None;
                    break;
                case Dialog.AddSet:
                    GUILayout.Label("Add an NPC or prop to animate", FilmGui.HeaderStyle);
                    GUILayout.Label("It appears in front of the camera. Give it animations in the inspector, or pose its bones.", FilmGui.Small);
                    GUILayout.BeginHorizontal();
                    GUILayout.Label("Search", FilmGui.Label, GUILayout.Width(50));
                    string filter = searchInput ?? "";
                    searchInput = GUILayout.TextField(filter);
                    GUILayout.EndHorizontal();
                    dialogScroll = GUILayout.BeginScrollView(dialogScroll, GUILayout.Height(320));
                    string category = null;
                    foreach (var item in spawnables)
                    {
                        if (!string.IsNullOrEmpty(filter) && item.label.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0 &&
                            item.key.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0) continue;
                        if (item.category != category) { category = item.category; GUILayout.Label(category, FilmGui.HeaderStyle); }
                        if (GUILayout.Button(item.label, FilmGui.Tree))
                        {
                            dialog = Dialog.None;
                            var kind = item.category != null && item.category.IndexOf("npc", StringComparison.OrdinalIgnoreCase) >= 0 ? FilmTrackKind.Npc : FilmTrackKind.Prop;
                            var set = controller.AddPuppet(item.key, item.label, null, kind);
                            if (set != null) Select(FilmSelection.Of(FilmSelectionKind.Puppet, set.id));
                        }
                    }
                    if (spawnables.Count == 0) GUILayout.Label("No spawnables available.", FilmGui.Label);
                    GUILayout.EndScrollView();
                    if (GUILayout.Button("Cancel", GUILayout.Height(26)) || escape) dialog = Dialog.None;
                    break;
                case Dialog.ImportSound:
                {
                    var source = importSource;
                    GUILayout.Label("Import sound or music", FilmGui.HeaderStyle);
                    GUILayout.BeginHorizontal();
                    if (GUILayout.Button("From a file (Explorer)...", FilmGui.Toolbar))
                    {
                        dialog = Dialog.None;
                        ImportSoundFromFile();
                    }
                    if (GUILayout.Toggle(source == ImportSource.Bundles, $"From GPhys ({bundleSounds.Count})", FilmGui.Toolbar)) importSource = ImportSource.Bundles;
                    if (GUILayout.Toggle(source == ImportSource.Browse, "Browse folders here", FilmGui.Toolbar)) importSource = ImportSource.Browse;
                    GUILayout.EndHorizontal();
                    if (controller.ClipImport != null)
                        GUILayout.Label($"Importing {controller.ClipImport.Name}... {controller.ClipImport.Progress * 100f:0}%", FilmGui.Label);
                    if (source == ImportSource.Bundles) DrawBundleSoundList(escape);
                    else DrawSoundBrowser(escape);
                    break;
                }
                case Dialog.Ffmpeg:
                    GUILayout.Label("FFmpeg", FilmGui.HeaderStyle);
                    GUILayout.Label("The Filmmaker encodes movies with FFmpeg. Point it at ffmpeg.exe (or its folder), or put ffmpeg.exe in:", FilmGui.Label);
                    GUILayout.Label(Path.Combine(controller.Host.DataRoot, "ffmpeg"), FilmGui.Small);
                    GUILayout.BeginHorizontal();
                    textInput = GUILayout.TextField(textInput ?? "");
                    if (GUILayout.Button("Browse...", FilmGui.Toolbar, GUILayout.Width(80)))
                        FilmFileDialog.OpenFile("Find ffmpeg.exe", Directory.Exists(Path.GetDirectoryName(textInput ?? "") ?? "") ? Path.GetDirectoryName(textInput) : null,
                            path => { if (!string.IsNullOrEmpty(path)) textInput = path; }, ("FFmpeg", "ffmpeg.exe"));
                    GUILayout.EndHorizontal();
                    GUILayout.Label("Current: " + (string.IsNullOrEmpty(controller.FfmpegPath) ? "not found" : controller.FfmpegPath + "\n" + FilmFfmpeg.Version(controller.FfmpegPath)), FilmGui.Small);
                    GUILayout.FlexibleSpace();
                    GUILayout.BeginHorizontal();
                    if (GUILayout.Button("Apply", GUILayout.Height(28)) || enter)
                    {
                        controller.ConfiguredFfmpeg = textInput?.Trim().Trim('"') ?? "";
                        controller.FfmpegPath = FilmFfmpeg.Find(controller.ConfiguredFfmpeg, controller.Host.DataRoot);
                        controller.SavePreferences();
                        controller.Message(string.IsNullOrEmpty(controller.FfmpegPath) ? "FFmpeg still not found." : "Using " + controller.FfmpegPath);
                        dialog = Dialog.None;
                        GUIUtility.keyboardControl = 0;
                    }
                    if (GUILayout.Button("Open download page", GUILayout.Height(28))) Application.OpenURL(FilmFfmpeg.DownloadPage);
                    if (GUILayout.Button("Close", GUILayout.Height(28)) || escape) { dialog = Dialog.None; GUIUtility.keyboardControl = 0; }
                    GUILayout.EndHorizontal();
                    break;
                case Dialog.Maps:
                    DrawMapsDialog(escape);
                    break;
                case Dialog.YouTube:
                    DrawYouTubeDialog(escape);
                    break;
                case Dialog.RenderDone:
                    DrawRenderDone(box, escape);
                    break;
                case Dialog.Gib:
                    DrawGibDialog(escape);
                    break;
            }
            GUILayout.EndArea();
        }

        private readonly List<FilmMapInfo> mapList = new List<FilmMapInfo>();
        private string mapFilter = "", mapFilterShown = "";
        private float mapsAt;
        private bool mapsAddCue;
        private Vector2 mapScroll, cacheScroll;

        private readonly List<FilmCandidate> gibPlayers = new List<FilmCandidate>();
        private int gibSelected;
        private string gibError = "";

        public bool GibOpen => dialog == Dialog.Gib;
        public IReadOnlyList<FilmCandidate> GibPlayers => gibPlayers;

        public void OpenGib(string preferLabel)
        {
            gibPlayers.Clear();
            var found = new List<FilmCandidate>();
            try { controller.Host.CollectCandidates(found); } catch (Exception swallowed) { Log.Chatty($"FilmEditorUI.OpenGib shrugged off {swallowed.GetType().Name}: {swallowed.Message}"); }
            foreach (var candidate in found)
                if (candidate.kind == FilmTrackKind.Player && candidate.root != null) gibPlayers.Add(candidate);
            gibSelected = 0;
            if (!string.IsNullOrEmpty(preferLabel))
            {
                int match = gibPlayers.FindIndex(p => string.Equals(p.label, preferLabel, StringComparison.OrdinalIgnoreCase));
                if (match < 0) match = gibPlayers.FindIndex(p => p.label.IndexOf(preferLabel, StringComparison.OrdinalIgnoreCase) >= 0);
                if (match >= 0) gibSelected = match;
            }
            gibError = "";
            dialog = Dialog.Gib;
        }

        public bool ChooseGib(int player, FilmGib gib)
        {
            if (player < 0 || player >= gibPlayers.Count) { gibError = "Pick a player first."; return false; }
            var target = gibPlayers[player];
            string error = controller.GibPlayer(target.root, gib, target.label);
            if (error != null)
            {
                gibError = error;
                return false;
            }
            CloseDialog();
            return true;
        }

        private void DrawGibDialog(bool escape)
        {
            GUILayout.Label("Gib a Player", FilmGui.HeaderStyle);
            string reason = controller.Host.GibUnavailableReason;
            GUILayout.Label($"Records a short take: the player comes apart {FilmmakerController.GibLeadIn:0.0}s in and the take stops after " +
                $"{FilmmakerController.GibTakeSeconds:0}s. Only the film sees it: nobody in the room is hurt, and the gore is cleaned up when the take ends.",
                FilmGui.Wrap);
            if (reason != null) GUILayout.Label(reason, FilmGui.Wrap);
            GUILayout.Space(6);
            if (gibPlayers.Count == 0) GUILayout.Label("There are no players here to gib.", FilmGui.Small);
            for (int i = 0; i < gibPlayers.Count; i++)
            {
                var p = gibPlayers[i];
                bool alive = p.root != null;
                if (GUILayout.Toggle(gibSelected == i, (alive ? "" : "(gone) ") + p.label, FilmGui.Toolbar) && gibSelected != i) gibSelected = i;
            }
            GUILayout.Space(6);
            GUI.enabled = reason == null && gibPlayers.Count > 0;
            GUILayout.BeginHorizontal();
            foreach (FilmGib gib in Enum.GetValues(typeof(FilmGib)))
                if (GUILayout.Button(FilmmakerController.GibName(gib), GUILayout.Height(30))) ChooseGib(gibSelected, gib);
            GUILayout.EndHorizontal();
            GUI.enabled = true;
            if (!string.IsNullOrEmpty(gibError)) GUILayout.Label(gibError, FilmGui.Wrap);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Close", GUILayout.Height(28)) || escape) CloseDialog();
        }

        public void OpenMaps(float at, bool addCue = false)
        {
            mapsAt = Mathf.Max(0f, at);
            mapsAddCue = addCue;
            RefreshMaps();
            dialog = Dialog.Maps;
        }

        public IReadOnlyList<FilmMapInfo> ListedMaps => mapList;

        private void RefreshMaps()
        {
            mapList.Clear();
            controller.Maps.List(mapList);
            mapList.Sort((a, b) =>
            {
                int g = string.Compare(a.group, b.group, StringComparison.OrdinalIgnoreCase);
                return g != 0 ? g : string.Compare(a.title, b.title, StringComparison.OrdinalIgnoreCase);
            });
        }

        public void ChooseMap(string id, string title)
        {
            if (mapsAddCue)
            {
                var cue = controller.AddMapCue(mapsAt, id, title);
                Select(FilmSelection.Of(FilmSelectionKind.MapCue, cue.id));
            }
            else
            {
                controller.SetMapAt(mapsAt, id, title);
                var cue = Project.MapCueAt(mapsAt);
                Select(FilmSelection.Of(FilmSelectionKind.MapCue, cue?.id ?? ""));
            }
            dialog = Dialog.None;
            GUIUtility.keyboardControl = 0;
        }

        private string MapState(string id)
        {
            var maps = controller.Maps;
            if (maps.ActiveId == (id ?? "")) return "showing";
            if (string.IsNullOrEmpty(id)) return "";
            if (maps.IsLoaded(id)) return "cached";
            if (maps.IsQueued(id)) return "loading...";
            return maps.ErrorFor(id) != null ? "failed" : "";
        }

        private bool MapUsed(string id) => Project.startMapId == id || Project.mapCues.Exists(c => c.mapId == id);

        private void DrawMapsDialog(bool escape)
        {
            var maps = controller.Maps;
            GUILayout.Label("Maps", FilmGui.HeaderStyle);
            GUILayout.Label("Maps load in the background with no loading screen and stay loaded (hidden) while the Filmmaker is open, so the " +
                "Map track cuts between them instantly. The sky, ambient light, fog, reflections and light probes follow the map that shows.", FilmGui.Small);
            var cueHere = Project.MapCueAt(mapsAt);
            string target = mapsAddCue ? $"Picking adds a map change at {mapsAt:0.00}s." :
                cueHere != null ? $"Picking changes the map change at {cueHere.start:0.00}s." : "Picking sets the map the movie starts in.";
            GUILayout.Label(target, FilmGui.Label);
            if (!string.IsNullOrEmpty(maps.UnavailableReason)) GUILayout.Label(maps.UnavailableReason, FilmGui.Label);
            if (!string.IsNullOrEmpty(maps.Status)) GUILayout.Label(maps.Status, FilmGui.Small);

            GUILayout.BeginHorizontal();
            GUILayout.Label("Search", FilmGui.Label, GUILayout.Width(50));
            if (Event.current.type == EventType.Layout) mapFilterShown = mapFilter;
            mapFilter = GUILayout.TextField(mapFilter ?? "");
            if (GUILayout.Button("Refresh", FilmGui.Toolbar, GUILayout.Width(70))) RefreshMaps();
            bool move = GUILayout.Toggle(maps.MovePlayer, " Move my gorilla with the map", FilmGui.Label, GUILayout.Width(210));
            if (move != maps.MovePlayer) { maps.MovePlayer = move; controller.SavePreferences(); }
            GUILayout.EndHorizontal();

            string filter = mapFilterShown ?? "";
            bool Match(string text) => filter.Length == 0 || text.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0;
            mapScroll = GUILayout.BeginScrollView(mapScroll, GUILayout.Height(300));
            if (Match(maps.BaseTitle)) MapRow("", maps.BaseTitle, "Hides nothing: the world you started in");
            string group = null;
            foreach (var info in mapList)
            {
                if (!Match(info.title) && !Match(info.group)) continue;
                if (info.group != group)
                {
                    group = info.group;
                    GUILayout.Label(group, FilmGui.HeaderStyle);
                }
                MapRow(info.id, info.title, null);
            }
            if (mapList.Count == 0) GUILayout.Label("No other maps were found.", FilmGui.Small);
            GUILayout.EndScrollView();

            GUILayout.Label($"Loaded maps ({maps.CachedCount})", FilmGui.HeaderStyle);
            cacheScroll = GUILayout.BeginScrollView(cacheScroll, GUILayout.Height(84));
            foreach (var handle in maps.Cached.ToList())
            {
                GUILayout.BeginHorizontal();
                bool used = MapUsed(handle.Id);
                GUILayout.Label((maps.ActiveId == handle.Id ? "● " : "   ") + handle.Title + (handle.Owned ? "" : " (the game's own copy)") + (used ? "  — used by the timeline" : ""), FilmGui.Label);
                GUI.enabled = !used;
                if (GUILayout.Button("Unload", FilmGui.Toolbar, GUILayout.Width(70))) { string id = handle.Id; _ = maps.Unload(id); }
                GUI.enabled = true;
                GUILayout.EndHorizontal();
            }
            GUILayout.EndScrollView();
            GUILayout.FlexibleSpace();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Unload maps the timeline doesn't use", GUILayout.Height(26)))
                foreach (var handle in maps.Cached.ToList())
                    if (!MapUsed(handle.Id)) _ = maps.Unload(handle.Id);
            if (GUILayout.Button("Close", GUILayout.Height(26)) || escape) { dialog = Dialog.None; GUIUtility.keyboardControl = 0; }
            GUILayout.EndHorizontal();
        }

        private void MapRow(string id, string title, string note)
        {
            GUILayout.BeginHorizontal();
            string state = MapState(id);
            string error = controller.Maps.ErrorFor(id);
            if (GUILayout.Button((controller.Maps.ActiveId == id ? "● " : "") + title, FilmGui.Tree, GUILayout.ExpandWidth(true))) ChooseMap(id, title);
            GUILayout.Label(error != null ? "can't load" : state, FilmGui.Small, GUILayout.Width(90));
            GUILayout.EndHorizontal();
            if (error != null) GUILayout.Label("      " + error, FilmGui.Small);
            else if (!string.IsNullOrEmpty(note)) GUILayout.Label("      " + note, FilmGui.Small);
        }

        private string uploadPath = "";
        private Vector2 youtubeScroll;
        private bool youtubeAdvanced;
        private static readonly string[] Privacies = { "private", "unlisted", "public" };

        public void OpenYouTube(string path)
        {
            uploadPath = !string.IsNullOrEmpty(path) ? path :
                !string.IsNullOrEmpty(uploadPath) ? uploadPath :
                controller.LastRender != null && FilmYouTube.IsUploadable(controller.LastRender.path) ? controller.LastRender.path : "";
            if (string.IsNullOrEmpty(Project.youtube.title)) Project.youtube.title = Project.name;
            dialog = Dialog.YouTube;
        }

        public string UploadPath { get => uploadPath; set => uploadPath = value ?? ""; }

        private void DrawYouTubeDialog(bool escape)
        {
            var yt = controller.YouTube;
            var meta = Project.youtube;
            GUILayout.Label("Upload to YouTube", FilmGui.HeaderStyle);
            youtubeScroll = GUILayout.BeginScrollView(youtubeScroll);
            GUILayout.Label("Account", FilmGui.HeaderStyle);
            if (!yt.SignedIn)
            {
                GUILayout.Label("Sign in with your Google account to upload. It happens on Google's own page in your browser; " +
                    "the Filmmaker never sees your password.", FilmGui.Small);
                GUILayout.BeginHorizontal();
                GUI.enabled = !yt.Working && yt.HasClient;
                if (GUILayout.Button("Sign in with Google", FilmGui.Toolbar, GUILayout.Width(150)))
                {
                    yt.Save();
                    yt.SignIn();
                }
                GUI.enabled = true;
                if (yt.State == FilmUploadState.SigningIn)
                {
                    if (GUILayout.Button("Cancel", FilmGui.Toolbar, GUILayout.Width(70))) yt.Cancel();
                    if (GUILayout.Button("Copy sign-in link", FilmGui.Toolbar, GUILayout.Width(120))) GUIUtility.systemCopyBuffer = yt.LastSignInUrl;
                }
                GUILayout.EndHorizontal();
                if (!yt.HasClient)
                    GUILayout.Label("Google sign-in is not set up in this copy of GPhys yet. Under Advanced you can use your own Google client.", FilmGui.Small);
                youtubeAdvanced = GUILayout.Toggle(youtubeAdvanced || !yt.HasClient && yt.UsingOwnClient, " Advanced: use my own Google client", FilmGui.Label);
                if (youtubeAdvanced)
                {
                    GUILayout.Label("In Google Cloud Console create a project, enable \"YouTube Data API v3\", then Credentials → Create OAuth " +
                        "client ID → Desktop app, and paste its client ID and secret here. Leave them empty to use GPhys's sign-in.", FilmGui.Small);
                    GUILayout.BeginHorizontal();
                    GUILayout.Label("Client ID", FilmGui.Label, GUILayout.Width(90));
                    yt.ClientId = GUILayout.TextField(yt.ClientId ?? "").Trim();
                    GUILayout.EndHorizontal();
                    GUILayout.BeginHorizontal();
                    GUILayout.Label("Client secret", FilmGui.Label, GUILayout.Width(90));
                    yt.ClientSecret = GUILayout.PasswordField(yt.ClientSecret ?? "", '•').Trim();
                    GUILayout.EndHorizontal();
                    if (GUILayout.Button("Open Google Cloud Console", FilmGui.Toolbar, GUILayout.Width(190)))
                        Application.OpenURL("https://console.cloud.google.com/apis/credentials");
                }
            }
            else
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label("Signed in to YouTube" + (string.IsNullOrEmpty(yt.AccountLabel) ? "" : " · " + yt.AccountLabel), FilmGui.Label);
                GUI.enabled = !yt.Working;
                if (GUILayout.Button("Sign out", FilmGui.Toolbar, GUILayout.Width(80))) yt.SignOut();
                GUI.enabled = true;
                GUILayout.EndHorizontal();
            }

            GUILayout.Space(6);
            GUILayout.Label("Video", FilmGui.HeaderStyle);
            GUILayout.BeginHorizontal();
            GUILayout.Label("File", FilmGui.Label, GUILayout.Width(90));
            uploadPath = GUILayout.TextField(uploadPath ?? "");
            if (GUILayout.Button("Browse...", FilmGui.Toolbar, GUILayout.Width(70)))
                FilmFileDialog.OpenFile("Choose a movie to upload", File.Exists(uploadPath ?? "") ? Path.GetDirectoryName(uploadPath) : null,
                    path => { if (!string.IsNullOrEmpty(path)) uploadPath = path; }, ("Videos", "*.mp4;*.mov;*.webm;*.mkv;*.avi;*.m4v"));
            GUI.enabled = controller.LastRender != null && FilmYouTube.IsUploadable(controller.LastRender.path);
            if (GUILayout.Button("Last render", FilmGui.Toolbar, GUILayout.Width(80))) uploadPath = controller.LastRender.path;
            GUI.enabled = true;
            GUILayout.EndHorizontal();
            if (!string.IsNullOrEmpty(uploadPath) && !File.Exists(uploadPath)) GUILayout.Label("      That file doesn't exist.", FilmGui.Small);
            else if (!string.IsNullOrEmpty(uploadPath) && !FilmYouTube.IsUploadable(uploadPath)) GUILayout.Label("      YouTube needs a video file (MP4, MOV, WebM...).", FilmGui.Small);

            string title = Field("Title", meta.title);
            GUILayout.Label("Description", FilmGui.Label);
            string description = GUILayout.TextArea(meta.description ?? "", GUILayout.Height(70));
            string tags = Field("Tags", meta.tags);
            GUILayout.Label("      Separate tags with commas.", FilmGui.Small);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Visibility", FilmGui.Label, GUILayout.Width(90));
            int privacy = Mathf.Max(0, Array.IndexOf(Privacies, meta.privacy));
            privacy = GUILayout.Toolbar(privacy, new[] { "Private", "Unlisted", "Public" }, GUILayout.Width(300));
            GUILayout.EndHorizontal();
            GUILayout.Label("      Uploads are marked as not made for kids.", FilmGui.Small);
            bool after = GUILayout.Toggle(meta.uploadAfterExport, " Upload automatically when an export finishes", FilmGui.Label);
            if (title != meta.title || description != meta.description || tags != meta.tags || Privacies[privacy] != meta.privacy ||
                after != meta.uploadAfterExport)
            {
                controller.RecordUndo("YouTube Details");
                meta.title = title;
                meta.description = description;
                meta.tags = tags;
                meta.privacy = Privacies[privacy];
                meta.uploadAfterExport = after;
            }
            GUILayout.EndScrollView();

            DrawUploadStatus();
            GUILayout.BeginHorizontal();
            GUI.enabled = yt.SignedIn && !yt.Working && File.Exists(uploadPath ?? "") && FilmYouTube.IsUploadable(uploadPath);
            var previous = GUI.backgroundColor;
            GUI.backgroundColor = new Color(0.85f, 0.25f, 0.25f);
            if (GUILayout.Button(meta.privacy == "public" ? "Upload (public)" : "Upload", GUILayout.Height(30))) controller.UploadToYouTube(uploadPath);
            GUI.backgroundColor = previous;
            GUI.enabled = true;
            if (yt.State == FilmUploadState.Uploading && GUILayout.Button("Cancel upload", GUILayout.Height(30))) yt.Cancel();
            if (GUILayout.Button("Close", GUILayout.Height(30)) || escape) { dialog = Dialog.None; GUIUtility.keyboardControl = 0; }
            GUILayout.EndHorizontal();
        }

        private static string Field(string label, string value)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, FilmGui.Label, GUILayout.Width(90));
            string result = GUILayout.TextField(value ?? "");
            GUILayout.EndHorizontal();
            return result;
        }

        private void DrawUploadStatus()
        {
            var yt = controller.YouTube;
            if (yt.State == FilmUploadState.Uploading)
            {
                var bar = GUILayoutUtility.GetRect(10, 16, GUILayout.ExpandWidth(true));
                FilmGui.Fill(bar, new Color(0f, 0f, 0f, 0.4f));
                FilmGui.Fill(new Rect(bar.x, bar.y, bar.width * yt.Progress, bar.height), new Color(0.85f, 0.25f, 0.25f));
                GUI.Label(bar, $"  {yt.Progress * 100f:0}%  {yt.Status}", FilmGui.Small);
            }
            else if (yt.State == FilmUploadState.Done && !string.IsNullOrEmpty(yt.VideoId))
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label("Uploaded: " + yt.VideoUrl, FilmGui.Label);
                if (GUILayout.Button("Open video", FilmGui.Toolbar, GUILayout.Width(90))) Application.OpenURL(yt.VideoUrl);
                if (GUILayout.Button("YouTube Studio", FilmGui.Toolbar, GUILayout.Width(110))) Application.OpenURL(yt.StudioUrl);
                if (GUILayout.Button("Copy link", FilmGui.Toolbar, GUILayout.Width(80))) GUIUtility.systemCopyBuffer = yt.VideoUrl;
                GUILayout.EndHorizontal();
            }
            else if (!string.IsNullOrEmpty(yt.Status)) GUILayout.Label(yt.Status, FilmGui.Small);
        }

        public void ShowRenderDone()
        {
            if (controller.LastRender == null) return;
            if (controller.Preview == null || controller.Preview.Path != controller.LastRender.path) controller.OpenPreview();
            menuOpen = null;
            popupItems = null;
            dialog = Dialog.RenderDone;
        }

        public bool RenderDoneOpen => dialog == Dialog.RenderDone;
        public bool ModalOpen => dialog != Dialog.None;

        public void CloseDialog()
        {
            if (dialog == Dialog.RenderDone) controller.ClosePreview();
            dialog = Dialog.None;
            GUIUtility.keyboardControl = 0;
        }
        public bool MapsOpen => dialog == Dialog.Maps;
        public bool YouTubeOpen => dialog == Dialog.YouTube;

        private void CloseRenderDone()
        {
            controller.ClosePreview();
            dialog = Dialog.None;
            GUIUtility.keyboardControl = 0;
        }

        public void RenderDoneAction(string action)
        {
            var result = controller.LastRender;
            switch (action)
            {
                case "youtube":
                    CloseRenderDone();
                    OpenYouTube(result != null && FilmYouTube.IsUploadable(result.path) ? result.path : null);
                    break;
                case "folder":
                    if (result != null) FilmmakerController.OpenFolder(result.Folder);
                    break;
                case "rerender":
                    CloseRenderDone();
                    tab = BottomTab.Render;
                    controller.Message("Change the render settings below, then press Export Movie.");
                    break;
                case "again":
                    CloseRenderDone();
                    controller.StartExport();
                    break;
                case "close":
                    CloseRenderDone();
                    break;
            }
        }

        private void DrawRenderDone(Rect box, bool escape)
        {
            var result = controller.LastRender;
            var preview = controller.Preview;
            if (result == null) { CloseRenderDone(); return; }
            GUILayout.Label("Render finished", FilmGui.HeaderStyle);
            float width = box.width - 24;
            float height = Mathf.Max(120f, Mathf.Min(width * result.height / Mathf.Max(1f, result.width), box.height - 250));
            var area = GUILayoutUtility.GetRect(width, height, GUILayout.ExpandWidth(true));
            FilmGui.Fill(area, Color.black);
            var texture = preview?.Texture;
            if (texture != null && Event.current.type == EventType.Repaint) GUI.DrawTexture(area, texture, ScaleMode.ScaleToFit, false);
            if (preview != null && preview.State == FilmVideoPreview.PreviewState.Loading)
                GUI.Label(new Rect(area.x + 10, area.yMax - 24, 300, 20), "Loading preview...", FilmGui.Label);
            else if (preview != null && preview.State == FilmVideoPreview.PreviewState.Failed)
                GUI.Label(new Rect(area.x + 10, area.yMax - 40, area.width - 20, 36), preview.Error, FilmGui.Small);
            else if (preview != null && preview.State == FilmVideoPreview.PreviewState.Still)
                GUI.Label(new Rect(area.x + 10, area.yMax - 24, area.width - 20, 20), result.IsSequence ? "First frame of the image sequence" : "A frame from the movie", FilmGui.Small);

            GUILayout.BeginHorizontal();
            GUI.enabled = preview != null && (preview.CanPlay || preview.State == FilmVideoPreview.PreviewState.Loading);
            bool playing = preview != null && preview.State == FilmVideoPreview.PreviewState.Playing;
            if (GUILayout.Button(playing ? "❚❚" : "▶", FilmGui.Toolbar, GUILayout.Width(36))) preview.TogglePlay();
            GUI.enabled = preview != null && preview.CanPlay;
            GUI.changed = false;
            float fraction = GUILayout.HorizontalSlider(preview?.Fraction ?? 0f, 0f, 1f, GUILayout.ExpandWidth(true));
            if (GUI.changed && preview != null) preview.Seek(fraction);
            GUILayout.Label(preview != null && preview.Length > 0 ? $"{preview.Time:0.0} / {preview.Length:0.0}s" : "", FilmGui.Small, GUILayout.Width(90));
            if (preview != null && GUILayout.Button(preview.Muted ? "Unmute" : "Mute", FilmGui.Toolbar, GUILayout.Width(60))) preview.SetMuted(!preview.Muted);
            GUI.enabled = true;
            GUILayout.EndHorizontal();

            GUILayout.Label(Path.GetFileName(result.path), FilmGui.Label);
            GUILayout.Label($"{result.width}x{result.height} · {result.fps:0.##} fps · {result.Duration:0.0}s · {result.frames} frames · " +
                $"{result.bytes / 1048576.0:0.0} MB · rendered in {result.elapsed.TotalSeconds:0.0}s · {(result.hasAudio ? "with sound" : "no sound")}", FilmGui.Small);
            GUILayout.Label(result.Folder, FilmGui.Small);
            DrawUploadStatus();
            GUILayout.FlexibleSpace();
            GUILayout.BeginHorizontal();
            bool canUpload = FilmYouTube.IsUploadable(result.path);
            GUI.enabled = canUpload;
            var previous = GUI.backgroundColor;
            GUI.backgroundColor = new Color(0.85f, 0.25f, 0.25f);
            if (GUILayout.Button("Upload to YouTube...", GUILayout.Height(32))) RenderDoneAction("youtube");
            GUI.backgroundColor = previous;
            GUI.enabled = true;
            if (GUILayout.Button("Open in Folder", GUILayout.Height(32))) RenderDoneAction("folder");
            if (GUILayout.Button("Re-render with different settings", GUILayout.Height(32))) RenderDoneAction("rerender");
            if (GUILayout.Button("Render again", GUILayout.Height(32))) RenderDoneAction("again");
            if (GUILayout.Button("Close", GUILayout.Height(32)) || escape) RenderDoneAction("close");
            GUILayout.EndHorizontal();
        }

        private void DrawBundleSoundList(bool escape)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label("Search", FilmGui.Label, GUILayout.Width(50));
            if (Event.current.type == EventType.Layout) bundleFilterShown = bundleFilter;
            bundleFilter = GUILayout.TextField(bundleFilter ?? "");
            GUILayout.EndHorizontal();
            string filter = bundleFilterShown ?? "";
            dialogScroll = GUILayout.BeginScrollView(dialogScroll, GUILayout.Height(300));
            string group = null;
            int shown = 0;
            foreach (var item in bundleSounds)
            {
                if (filter.Length > 0 && item.name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0 &&
                    (item.group == null || item.group.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0)) continue;
                if (item.group != group) { group = item.group; GUILayout.Label(group, FilmGui.HeaderStyle); }
                GUILayout.BeginHorizontal();
                var row = item;
                if (GUILayout.Button("▶", FilmGui.Toolbar, GUILayout.Width(24))) PreviewBundleSound(row);
                if (GUILayout.Button("♪ " + item.name, FilmGui.Tree))
                {
                    dialog = Dialog.None;
                    ImportBundleSound(row);
                }
                GUILayout.EndHorizontal();
                if (++shown >= 400) { GUILayout.Label("…more: type to search.", FilmGui.Small); break; }
            }
            if (bundleSounds.Count == 0) GUILayout.Label("No sounds are loaded right now.", FilmGui.Label);
            else if (shown == 0) GUILayout.Label("Nothing matches.", FilmGui.Small);
            GUILayout.EndScrollView();
            GUILayout.Label("▶ previews a sound. Clicking a name adds it at the playhead.", FilmGui.Small);
            if (GUILayout.Button("Cancel", GUILayout.Height(26)) || escape) { dialog = Dialog.None; StopPreview(); }
            RememberCancelRect();
        }

        private void DrawSoundBrowser(bool escape)
        {
            string path = browsePath ?? "";
            GUILayout.BeginHorizontal();
            string typed = GUILayout.TextField(path);
            string next = typed;
            if (GUILayout.Button("Up", FilmGui.Toolbar, GUILayout.Width(40)))
            {
                try
                {
                    var parent = Directory.GetParent(path);
                    if (parent != null) next = parent.FullName;
                }
                catch (Exception swallowed) { Log.Chatty($"FilmEditorUI.DrawSoundBrowser shrugged off {swallowed.GetType().Name}: {swallowed.Message}"); }
            }
            GUILayout.EndHorizontal();
            dialogScroll = GUILayout.BeginScrollView(dialogScroll, GUILayout.Height(300));
            RefreshBrowseListing(path);
            if (browseIsFile)
            {
                if (GUILayout.Button("Import " + Path.GetFileName(path), FilmGui.Toolbar))
                {
                    dialog = Dialog.None;
                    var sound = controller.ImportSound(path);
                    if (sound != null) Select(FilmSelection.Of(FilmSelectionKind.Sound, sound.id));
                }
            }
            else
            {
                foreach (string dir in browseDirs)
                    if (GUILayout.Button("[Dir] " + Path.GetFileName(dir), FilmGui.Tree)) next = dir;
                foreach (string file in browseFiles)
                    if (GUILayout.Button("♪ " + Path.GetFileName(file), FilmGui.Tree)) next = file;
                if (!string.IsNullOrEmpty(browseError)) GUILayout.Label(browseError, FilmGui.Small);
                else if (browseDirs.Length == 0 && browseFiles.Length == 0) GUILayout.Label("No folders or sound files here.", FilmGui.Small);
            }
            GUILayout.EndScrollView();
            if (GUILayout.Button("Cancel", GUILayout.Height(26)) || escape) dialog = Dialog.None;
            RememberCancelRect();
            if (next != path)
            {
                browsePath = next;
                if (next != typed) dialogScroll = Vector2.zero;
            }
        }

        private static bool IsAudioFile(string path)
        {
            string ext = Path.GetExtension(path).ToLowerInvariant();
            return ext == ".wav" || ext == ".mp3" || ext == ".ogg" || ext == ".flac" || ext == ".m4a" || ext == ".aac" || ext == ".opus";
        }

        public Rect RecordingStopRect => new Rect(12 + 360 + 6, 12, 110, 52);

        public void DrawRecordingOverlay(bool stopButton = false)
        {
            var c = controller;
            if (c.Mode == FilmMode.Countdown)
            {
                float remaining = c.CountdownRemaining;
                var box = new Rect(Screen.width * 0.5f - 90, Screen.height * 0.3f, 180, 110);
                FilmGui.Fill(box, new Color(0f, 0f, 0f, 0.6f));
                GUI.Label(new Rect(box.x, box.y + 8, box.width, 60), Mathf.CeilToInt(remaining).ToString(), new GUIStyle(FilmGui.Big) { fontSize = 54 });
                GUI.Label(new Rect(box.x, box.y + 72, box.width, 30), "Recording starts… (Esc cancels)", FilmGui.Centered);
                return;
            }
            var rec = c.Recorder;
            var r = new Rect(12, 12, 360, 52);
            FilmGui.Fill(r, new Color(0f, 0f, 0f, 0.55f));
            bool blink = Mathf.FloorToInt(Time.unscaledTime * 2f) % 2 == 0;
            if (blink) FilmGui.Fill(new Rect(r.x + 10, r.y + 12, 14, 14), FilmGui.Record);
            GUI.Label(new Rect(r.x + 32, r.y + 6, 320, 22), $"REC  {FilmGui.Time(rec?.Elapsed ?? 0f, 30f)}   {rec?.Recording?.name}", FilmGui.HeaderStyle);
            GUI.Label(new Rect(r.x + 32, r.y + 26, 320, 20),
                $"{rec?.ActiveTrackCount ?? 0} live / {rec?.TotalTrackCount ?? 0} tracks · {rec?.Audio?.EventCount ?? 0} sounds · F9 stop · Esc discard", FilmGui.Small);
            if (!stopButton) return;
            var stop = RecordingStopRect;
            FilmGui.Fill(stop, new Color(0f, 0f, 0f, 0.55f));
            GUI.Button(new Rect(stop.x + 6, stop.y + 6, stop.width - 12, stop.height - 12), "Stop take", FilmGui.Toolbar);
        }
    }

    public static class FilmGL
    {
        private static Material material;
        private static readonly Dictionary<int, RenderTexture> Targets = new Dictionary<int, RenderTexture>();
        private static RenderTexture target, previousTarget;
        private static Rect area;
        private static int width, height;
        private static bool drawing;

        private static Material Material
        {
            get
            {
                if (material != null) return material;
                var shader = Shader.Find("Hidden/Internal-Colored");
                if (shader == null) return null;
                material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                material.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                material.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                material.SetInt("_Cull", 0);
                material.SetInt("_ZWrite", 0);
                material.SetInt("_ZTest", (int)UnityEngine.Rendering.CompareFunction.Always);
                return material;
            }
        }

        private static RenderTexture Target(int slot, int w, int h)
        {
            if (Targets.TryGetValue(slot, out var rt) && rt != null && rt.width == w && rt.height == h && rt.IsCreated()) return rt;
            if (rt != null) { rt.Release(); UnityEngine.Object.Destroy(rt); }
            rt = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32) { name = "Filmmaker lines " + slot, hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Point };
            rt.Create();
            Targets[slot] = rt;
            return rt;
        }

        public static bool Begin(Rect guiRect, int slot = 0)
        {
            if (drawing || Event.current == null || Event.current.type != EventType.Repaint || Material == null) return false;
            width = Mathf.RoundToInt(guiRect.width);
            height = Mathf.RoundToInt(guiRect.height);
            if (width < 2 || height < 2) return false;
            area = new Rect(guiRect.x, guiRect.y, width, height);
            target = Target(slot, width, height);
            previousTarget = RenderTexture.active;
            RenderTexture.active = target;
            GL.PushMatrix();
            GL.LoadPixelMatrix(0, width, 0, height);
            GL.Clear(false, true, Color.clear);
            Material.SetPass(0);
            GL.Begin(GL.LINES);
            drawing = true;
            return true;
        }

        public static void End()
        {
            if (!drawing) return;
            GL.End();
            GL.PopMatrix();
            RenderTexture.active = previousTarget;
            drawing = false;
            GUI.DrawTexture(area, target, ScaleMode.StretchToFill, true);
        }

        public static void Line(Vector2 a, Vector2 b, Color color)
        {
            if (!drawing) return;
            a -= area.position;
            b -= area.position;
            if (!ClipSegment(ref a, ref b, new Rect(0f, 0f, width, height))) return;
            GL.Color(color);
            GL.Vertex3(a.x, height - a.y, 0f);
            GL.Vertex3(b.x, height - b.y, 0f);
        }

        public static void ThickLine(Vector2 a, Vector2 b, Color color)
        {
            var d = b - a;
            if (d.sqrMagnitude < 1e-6f) return;
            var n = new Vector2(-d.y, d.x).normalized * 0.75f;
            Line(a, b, color);
            Line(a + n, b + n, color);
            Line(a - n, b - n, color);
        }

        public static void ThickLine(Vector2 a, Vector2 b, Color color, float pixels)
        {
            var d = b - a;
            if (d.sqrMagnitude < 1e-6f) return;
            var n = new Vector2(-d.y, d.x).normalized;
            int strands = Mathf.Max(1, Mathf.RoundToInt(pixels / 0.75f));
            for (int i = 0; i < strands; i++)
            {
                float offset = (i - (strands - 1) * 0.5f) * 0.75f;
                Line(a + n * offset, b + n * offset, color);
            }
        }

        public static void Polyline(List<Vector2> points, Color color)
        {
            for (int i = 1; i < points.Count; i++) Line(points[i - 1], points[i], color);
        }

        public static void Cross(Vector2 c, float size, Color color)
        {
            Line(new Vector2(c.x - size, c.y), new Vector2(c.x + size, c.y), color);
            Line(new Vector2(c.x, c.y - size), new Vector2(c.x, c.y + size), color);
        }

        public static void Box(Rect r, Color color)
        {
            Line(new Vector2(r.xMin, r.yMin), new Vector2(r.xMax, r.yMin), color);
            Line(new Vector2(r.xMax, r.yMin), new Vector2(r.xMax, r.yMax), color);
            Line(new Vector2(r.xMax, r.yMax), new Vector2(r.xMin, r.yMax), color);
            Line(new Vector2(r.xMin, r.yMax), new Vector2(r.xMin, r.yMin), color);
        }

        public static void Circle(Vector2 c, float radius, Color color, int segments = 20)
        {
            var previous = c + new Vector2(radius, 0f);
            for (int i = 1; i <= segments; i++)
            {
                float a = i * Mathf.PI * 2f / segments;
                var next = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
                Line(previous, next, color);
                previous = next;
            }
        }

        public static bool ClipSegment(ref Vector2 a, ref Vector2 b, Rect r)
        {
            float t0 = 0f, t1 = 1f;
            float dx = b.x - a.x, dy = b.y - a.y;
            if (!ClipTest(-dx, a.x - r.xMin, ref t0, ref t1)) return false;
            if (!ClipTest(dx, r.xMax - a.x, ref t0, ref t1)) return false;
            if (!ClipTest(-dy, a.y - r.yMin, ref t0, ref t1)) return false;
            if (!ClipTest(dy, r.yMax - a.y, ref t0, ref t1)) return false;
            var start = a;
            if (t1 < 1f) b = new Vector2(start.x + t1 * dx, start.y + t1 * dy);
            if (t0 > 0f) a = new Vector2(start.x + t0 * dx, start.y + t0 * dy);
            return true;
        }

        private static bool ClipTest(float p, float q, ref float t0, ref float t1)
        {
            if (Mathf.Abs(p) < 1e-9f) return q >= 0f;
            float r = q / p;
            if (p < 0f)
            {
                if (r > t1) return false;
                if (r > t0) t0 = r;
            }
            else
            {
                if (r < t0) return false;
                if (r < t1) t1 = r;
            }
            return true;
        }
    }

    public sealed class FilmChannel
    {
        public string label;
        public FilmCurve curve;
        public FilmQuatCurve quat;
        public Color color;
        public bool visible = true;
    }

    public sealed class FilmTimelineView
    {
        private enum DragMode { None, Scrub, Pan, Move, TrimStart, TrimEnd, Duration, Keys, BoxSelect, GraphPan, Marker }
        private enum ItemKind { Shot, Clip, Sound, Title, Set, Motion, Map }
        private const string StartMapItem = "mapstart";

        private struct Item
        {
            public ItemKind kind;
            public string id;
            public float start, length;
            public Color color;
            public string label;
            public Rect rect;
        }

        private struct SelectedKey
        {
            public FilmChannel channel;
            public float t;
            public float v;
            public float originalT, originalV;
        }

        private readonly FilmEditorUI ui;
        private FilmmakerController C => ui.controller;
        private FilmProject P => ui.controller.Project;
        private FilmViewState View => ui.controller.Project.view;

        private DragMode drag;
        private Vector2 dragOrigin;
        private ItemKind dragKind;
        private string dragId;
        private float dragStart, dragTrimIn, dragTrimOut, dragLength, dragSpeed;
        private int dragMarker = -1;
        private bool dragMoved;
        private float scrollY;
        private string contextId;
        private ItemKind contextKind;
        private bool snapping = true;

        private readonly List<FilmChannel> channels = new List<FilmChannel>();
        private readonly List<SelectedKey> selectedKeys = new List<SelectedKey>();
        private readonly Dictionary<string, bool> hiddenChannels = new Dictionary<string, bool>();
        private bool channelsDirty = true;
        private float valueMin = -1f, valueMax = 1f;
        private Vector2 channelScroll;
        private Rect boxSelect;
        private int jitterSeed = 1;
        private readonly List<Vector2> points = new List<Vector2>();

        private const float HeaderWidth = 120f;
        private const float RulerHeight = 20f;
        private const float RowHeight = 22f;
        private const float ToolbarHeight = 22f;

        public FilmTimelineView(FilmEditorUI ui)
        {
            this.ui = ui;
        }

        public IReadOnlyList<FilmChannel> Channels
        {
            get
            {
                RebuildChannels();
                return channels;
            }
        }

        public int SelectedKeyCount => selectedKeys.Count;

        private readonly Dictionary<string, Rect> itemRects = new Dictionary<string, Rect>();

        public bool TryGetItemRect(string id, out Rect rect) => itemRects.TryGetValue(id, out rect);

        public void OnProjectReplaced()
        {
            selectedKeys.Clear();
            channelsDirty = true;
            drag = DragMode.None;
            ui.ClosePopup();
        }

        public void OnSelectionChanged()
        {
            selectedKeys.Clear();
            channelsDirty = true;
        }

        private float TimeToX(float t, Rect area) => area.x + (t - View.viewStart) / Mathf.Max(0.001f, View.viewEnd - View.viewStart) * area.width;
        private float XToTime(float x, Rect area) => View.viewStart + (x - area.x) / Mathf.Max(1f, area.width) * (View.viewEnd - View.viewStart);
        private float PixelsToTime(float px, Rect area) => px / Mathf.Max(1f, area.width) * (View.viewEnd - View.viewStart);

        private void EnsureView()
        {
            if (View.viewEnd - View.viewStart < 0.05f || float.IsNaN(View.viewStart) || float.IsNaN(View.viewEnd))
            {
                View.viewStart = 0f;
                View.viewEnd = Mathf.Max(5f, P.duration * 1.05f);
            }
        }

        private void Zoom(float factor, float pivotTime)
        {
            float start = pivotTime - (pivotTime - View.viewStart) * factor;
            float end = pivotTime + (View.viewEnd - pivotTime) * factor;
            if (end - start < 0.05f || end - start > 36000f) return;
            View.viewStart = start;
            View.viewEnd = end;
        }

        public void FrameAll()
        {
            float from = 0f, to = Mathf.Max(1f, P.duration);
            if (selectedKeys.Count > 0)
            {
                from = float.MaxValue; to = float.MinValue;
                foreach (var k in selectedKeys) { from = Mathf.Min(from, k.t); to = Mathf.Max(to, k.t); }
                if (to - from < 0.5f) { from -= 0.5f; to += 0.5f; }
            }
            float pad = (to - from) * 0.05f;
            View.viewStart = from - pad;
            View.viewEnd = to + pad;
            FrameValues();
        }

        private void FrameValues()
        {
            RebuildChannels();
            float min = float.MaxValue, max = float.MinValue;
            foreach (var ch in channels)
            {
                if (!ch.visible || ch.curve == null) continue;
                ch.curve.GetRange(out float a, out float b);
                float current = ch.curve.Evaluate(C.Playhead);
                min = Mathf.Min(min, Mathf.Min(a, current));
                max = Mathf.Max(max, Mathf.Max(b, current));
            }
            if (min > max) { min = -1f; max = 1f; }
            if (max - min < 0.1f) { float mid = (min + max) * 0.5f; min = mid - 0.5f; max = mid + 0.5f; }
            float pad = (max - min) * 0.1f;
            valueMin = min - pad;
            valueMax = max + pad;
        }

        private float Snap(float t, Rect area, string ignoreId)
        {
            if (!snapping || Event.current.alt) return t;
            float threshold = PixelsToTime(7f, area);
            float best = t, bestDistance = threshold;
            void Try(float candidate)
            {
                float d = Mathf.Abs(candidate - t);
                if (d < bestDistance) { bestDistance = d; best = candidate; }
            }
            Try(C.Playhead);
            Try(0f);
            foreach (var m in P.markers) Try(m.time);
            foreach (var s in P.shots) if (s.id != ignoreId) { Try(s.start); Try(s.End); }
            foreach (var c in P.clips)
            {
                if (c.id == ignoreId) continue;
                float duration = P.FindRecording(c.recordingId)?.duration ?? 0f;
                Try(c.start); Try(c.End(duration));
            }
            foreach (var s in P.sounds) if (s.id != ignoreId) { Try(s.start); Try(s.start + SoundLength(s)); }
            foreach (var s in P.titles) if (s.id != ignoreId) { Try(s.start); Try(s.start + s.duration); }
            foreach (var cue in P.mapCues) if (cue.id != ignoreId) Try(cue.start);
            foreach (var set in P.puppets)
            {
                if (set.id != ignoreId) { Try(set.visibleFrom); if (set.visibleTo >= 0f) Try(set.visibleTo); }
                if (set.motions == null) continue;
                foreach (var m in set.motions)
                    if (m.id != ignoreId) { Try(m.start); Try(m.End(FilmMotionLibrary.ClipLength(set.sourceKey, m.clipName))); }
            }
            if (Event.current.shift)
            {
                float frame = C.FrameDuration;
                return Mathf.Round(best / frame) * frame;
            }
            return best;
        }

        private static float SoundLength(FilmSoundClip s)
        {
            float end = s.trimOut >= 0f ? s.trimOut : s.sourceLength;
            float length = Mathf.Max(0f, end - s.trimIn);
            return length <= 0f ? 1f : length;
        }

        public void DrawClips(Rect rect)
        {
            EnsureView();
            var e = Event.current;
            DrawClipToolbar(new Rect(rect.x, rect.y, rect.width, ToolbarHeight));
            var ruler = new Rect(rect.x + HeaderWidth, rect.y + ToolbarHeight, rect.width - HeaderWidth - 10f, RulerHeight);
            var lanes = new Rect(ruler.x, ruler.yMax, ruler.width, rect.yMax - ruler.yMax);
            var headers = new Rect(rect.x, lanes.y, HeaderWidth, lanes.height);

            var rows = BuildRows(out var labels);
            float contentHeight = rows.Count * RowHeight;
            scrollY = Mathf.Clamp(scrollY, 0f, Mathf.Max(0f, contentHeight - lanes.height));

            FilmGui.Fill(headers, FilmGui.Panel);
            FilmGui.Fill(lanes, new Color(0.13f, 0.13f, 0.14f));
            GUI.BeginGroup(new Rect(rect.x, lanes.y, rect.width, lanes.height));
            for (int i = 0; i < rows.Count; i++)
            {
                float y = i * RowHeight - scrollY;
                if (y + RowHeight < 0 || y > lanes.height) continue;
                if (i % 2 == 0) FilmGui.Fill(new Rect(HeaderWidth, y, lanes.width, RowHeight), new Color(1f, 1f, 1f, 0.025f));
                GUI.Label(new Rect(6, y + 3, HeaderWidth - 8, RowHeight - 4), labels[i], FilmGui.Small);
            }
            GUI.EndGroup();

            var allItems = new List<Item>();
            for (int i = 0; i < rows.Count; i++)
            {
                float y = lanes.y + i * RowHeight - scrollY;
                foreach (var item in rows[i])
                {
                    var it = item;
                    float x0 = TimeToX(it.start, lanes), x1 = TimeToX(it.start + it.length, lanes);
                    it.rect = new Rect(x0, y + 2, Mathf.Max(3f, x1 - x0), RowHeight - 4);
                    allItems.Add(it);
                }
            }
            itemRects.Clear();
            foreach (var it in allItems) itemRects[it.id] = it.rect;
            DrawWorkArea(lanes);
            foreach (var it in allItems)
            {
                var visible = Rect.MinMaxRect(Mathf.Max(it.rect.xMin, lanes.xMin), Mathf.Max(it.rect.yMin, lanes.yMin), Mathf.Min(it.rect.xMax, lanes.xMax), Mathf.Min(it.rect.yMax, lanes.yMax));
                if (visible.width <= 0 || visible.height <= 0) continue;
                bool selected = IsSelected(it);
                var color = it.color;
                if (it.kind == ItemKind.Clip && P.FindClip(it.id) is FilmRecordingClip clip && (!clip.visible)) color *= 0.5f;
                if (it.kind == ItemKind.Set && P.FindPuppet(it.id) is FilmPuppetData set && !set.visible) color *= 0.5f;
                FilmGui.Fill(visible, new Color(color.r, color.g, color.b, selected ? 0.95f : 0.7f));
                if (selected) FilmGui.Frame(visible, Color.white);
                if (it.kind == ItemKind.Clip) DrawClipDetail(it, visible);
                else if (it.kind == ItemKind.Set) DrawSetDetail(it, visible);
                else if (it.kind == ItemKind.Motion) DrawMotionDetail(it, visible);
                GUI.Label(new Rect(visible.x + 4, visible.y + 1, Mathf.Max(0f, visible.width - 6), visible.height), it.label, FilmGui.Small);
            }

            DrawRuler(ruler);
            DrawMarkers(ruler, lanes);
            DrawPlayhead(ruler, lanes);

            HandleClipInput(e, ruler, lanes, allItems, contentHeight);
        }

        private void DrawClipToolbar(Rect r)
        {
            FilmGui.Fill(r, FilmGui.Header);
            GUILayout.BeginArea(new Rect(r.x + 4, r.y + 1, r.width - 8, r.height));
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("+ Shot", FilmGui.Toolbar)) ui.Select(FilmSelection.Of(FilmSelectionKind.Shot, C.AddShot(ui.selection.kind == FilmSelectionKind.Camera ? ui.selection.id : "").id));
            if (GUILayout.Button("+ Title", FilmGui.Toolbar)) ui.Select(FilmSelection.Of(FilmSelectionKind.Title, C.AddTitle().id));
            if (GUILayout.Button("+ Marker", FilmGui.Toolbar))
            {
                C.RecordUndo("Add Marker");
                P.markers.Add(new FilmMarker { time = C.Playhead, label = "Marker " + (P.markers.Count + 1) });
            }
            var clip = ui.selection.kind == FilmSelectionKind.Clip ? P.FindClip(ui.selection.id) : null;
            GUI.enabled = clip != null;
            if (GUILayout.Button("Split", FilmGui.Toolbar) && clip != null) SplitClip(clip);
            GUI.enabled = true;
            snapping = GUILayout.Toggle(snapping, " Snap", FilmGui.Label, GUILayout.Width(56));
            GUILayout.Space(12);
            if (GUILayout.Button("-", FilmGui.Toolbar, GUILayout.Width(22))) Zoom(1.25f, C.Playhead);
            if (GUILayout.Button("+", FilmGui.Toolbar, GUILayout.Width(22))) Zoom(0.8f, C.Playhead);
            if (GUILayout.Button("Fit", FilmGui.Toolbar)) { View.viewStart = -0.02f * P.duration; View.viewEnd = P.duration * 1.04f; }
            GUILayout.Space(12);
            GUILayout.Label("Length", FilmGui.Small);
            float duration = FilmGui.FloatField("duration", P.duration, 54);
            if (!Mathf.Approximately(duration, P.duration)) { C.RecordUndo("Movie Length"); P.duration = Mathf.Clamp(duration, 0.1f, 36000f); }
            if (GUILayout.Button("Fit content", FilmGui.Toolbar))
            {
                C.RecordUndo("Movie Length");
                P.duration = Mathf.Max(0.1f, P.ContentEnd());
            }
            GUILayout.FlexibleSpace();
            GUILayout.Label("Drag edges to trim · Alt disables snap · Shift snaps to frames · Wheel zooms · Middle-drag pans", FilmGui.Small);
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        private List<List<Item>> BuildRows(out List<string> labels)
        {
            var rows = new List<List<Item>>();
            labels = new List<string>();

            var shots = new List<Item>();
            foreach (var s in P.shots)
            {
                string cam = P.FindCamera(s.cameraId)?.name ?? "work cam";
                shots.Add(new Item { kind = ItemKind.Shot, id = s.id, start = s.start, length = s.duration, color = s.color, label = $"{s.name} [{cam}]" });
            }
            rows.Add(shots);
            labels.Add("Picture (shots)");

            var maps = new List<Item>();
            float firstCue = P.duration;
            foreach (var cue in P.mapCues) if (!cue.muted) firstCue = Mathf.Min(firstCue, cue.start);
            if (firstCue > 0.001f || P.mapCues.Count == 0)
                maps.Add(new Item { kind = ItemKind.Map, id = StartMapItem, start = 0f, length = Mathf.Max(0.05f, firstCue),
                    color = new Color(0.22f, 0.42f, 0.4f), label = "⌂ " + MapLabel(P.startMapId, P.startMapTitle) });
            foreach (var cue in P.mapCues)
                maps.Add(new Item { kind = ItemKind.Map, id = cue.id, start = cue.start, length = Mathf.Max(0.05f, P.MapCueEnd(cue) - cue.start),
                    color = cue.muted ? new Color(0.3f, 0.3f, 0.3f) : new Color(0.18f, 0.55f, 0.5f),
                    label = "⌂ " + MapLabel(cue.mapId, cue.title) + (cue.muted ? " (muted)" : "") });
            AddLanes(rows, labels, maps, "Map");

            foreach (var set in P.puppets)
            {
                float end = set.visibleTo >= 0f ? set.visibleTo : Mathf.Max(P.duration, set.visibleFrom + 0.05f);
                rows.Add(new List<Item> { new Item { kind = ItemKind.Set, id = set.id, start = set.visibleFrom, length = Mathf.Max(0.05f, end - set.visibleFrom),
                    color = SetColor(set), label = set.name + (set.visible ? "" : " (hidden)") } });
                labels.Add(set.name);
                if (set.motions == null || set.motions.Count == 0) continue;
                var motions = new List<Item>();
                foreach (var m in set.motions)
                {
                    float clipLength = FilmMotionLibrary.ClipLength(set.sourceKey, m.clipName);
                    string speed = Mathf.Approximately(m.speed, 1f) ? "" : $" x{m.speed:0.##}";
                    string note = clipLength <= 0f ? " (missing)" : m.muted ? " (muted)" : "";
                    motions.Add(new Item { kind = ItemKind.Motion, id = m.id, start = m.start, length = m.Length(clipLength), color = m.color, label = "▶ " + m.clipName + speed + note });
                }
                AddLanes(rows, labels, motions, "   motions");
            }

            var clipItems = new List<Item>();
            foreach (var c in P.clips)
            {
                float duration = P.FindRecording(c.recordingId)?.duration ?? 0f;
                string speed = Mathf.Approximately(c.speed, 1f) ? "" : $" x{c.speed:0.##}";
                clipItems.Add(new Item { kind = ItemKind.Clip, id = c.id, start = c.start, length = c.Length(duration), color = c.color, label = c.name + speed + (c.muted ? " (muted)" : "") });
            }
            AddLanes(rows, labels, clipItems, "Recordings");

            var sounds = new List<Item>();
            foreach (var s in P.sounds)
                sounds.Add(new Item { kind = ItemKind.Sound, id = s.id, start = s.start, length = SoundLength(s), color = s.color, label = "♪ " + s.name + (s.muted ? " (muted)" : "") });
            AddLanes(rows, labels, sounds, "Sound");

            var titles = new List<Item>();
            foreach (var t in P.titles)
            {
                string text = (t.text ?? "").Replace('\n', ' ');
                if (text.Length > 40) text = text.Substring(0, 40) + "…";
                titles.Add(new Item { kind = ItemKind.Title, id = t.id, start = t.start, length = t.duration, color = new Color(0.6f, 0.35f, 0.75f), label = text });
            }
            AddLanes(rows, labels, titles, "Titles");
            return rows;
        }

        private string MapLabel(string id, string title)
        {
            var maps = C.Maps;
            string name = string.IsNullOrEmpty(id) ? maps.BaseTitle : maps.TitleOf(id, title);
            if (string.IsNullOrEmpty(id) || maps.IsLoaded(id)) return name;
            if (maps.ErrorFor(id) != null) return name + " (can't load)";
            if (maps.IsQueued(id)) return name + " (loading...)";
            return name + " (not loaded)";
        }

        private static void AddLanes(List<List<Item>> rows, List<string> labels, List<Item> items, string label)
        {
            items.Sort((a, b) => a.start.CompareTo(b.start));
            var lanes = new List<List<Item>>();
            var laneEnds = new List<float>();
            foreach (var item in items)
            {
                int lane = laneEnds.FindIndex(end => end <= item.start + 1e-4f);
                if (lane < 0)
                {
                    lanes.Add(new List<Item>());
                    laneEnds.Add(0f);
                    lane = lanes.Count - 1;
                }
                lanes[lane].Add(item);
                laneEnds[lane] = item.start + Mathf.Max(item.length, 0.001f);
            }
            if (lanes.Count == 0) lanes.Add(new List<Item>());
            for (int i = 0; i < lanes.Count; i++)
            {
                rows.Add(lanes[i]);
                labels.Add(i == 0 ? label : "");
            }
        }

        private bool IsSelected(Item it)
        {
            var s = ui.selection;
            switch (it.kind)
            {
                case ItemKind.Shot: return s.Is(FilmSelectionKind.Shot, it.id);
                case ItemKind.Clip: return (s.kind == FilmSelectionKind.Clip || s.kind == FilmSelectionKind.Track || s.kind == FilmSelectionKind.Node) && s.id == it.id;
                case ItemKind.Sound: return s.Is(FilmSelectionKind.Sound, it.id);
                case ItemKind.Title: return s.Is(FilmSelectionKind.Title, it.id);
                case ItemKind.Set: return (s.kind == FilmSelectionKind.Puppet || s.kind == FilmSelectionKind.Node) && s.id == it.id;
                case ItemKind.Motion: return s.Is(FilmSelectionKind.Motion, it.id);
                case ItemKind.Map: return s.Is(FilmSelectionKind.MapCue, it.id == StartMapItem ? "" : it.id);
            }
            return false;
        }

        private void DrawClipDetail(Item it, Rect visible)
        {
            var clip = P.FindClip(it.id);
            if (clip == null) return;
            foreach (var bone in P.bones)
            {
                if (bone.ownerId != clip.id) continue;
                foreach (var ch in bone.position.Channels()) DrawKeyTicks(ch.keys, visible, it);
                foreach (var k in bone.rotation.keys) Tick(k.t, visible, it);
            }
        }

        private static Color SetColor(FilmPuppetData set) =>
            set.kind == FilmTrackKind.Player ? new Color(0.3f, 0.62f, 0.4f) : set.kind == FilmTrackKind.Npc ? new Color(0.7f, 0.42f, 0.32f) : new Color(0.42f, 0.5f, 0.62f);

        private void DrawSetDetail(Item it, Rect visible)
        {
            var set = P.FindPuppet(it.id);
            if (set == null) return;
            foreach (var ch in set.rootPosition.Channels()) DrawKeyTicks(ch.keys, visible, it);
            foreach (var k in set.rootRotation.keys) Tick(k.t, visible, it);
            foreach (var bone in P.bones)
            {
                if (bone.ownerId != set.id) continue;
                foreach (var ch in bone.position.Channels()) DrawKeyTicks(ch.keys, visible, it);
                foreach (var k in bone.rotation.keys) Tick(k.t, visible, it);
            }
        }

        private void DrawMotionDetail(Item it, Rect visible)
        {
            var motion = P.FindMotion(it.id, out var owner);
            if (motion == null) return;
            float clipLength = FilmMotionLibrary.ClipLength(owner.sourceKey, motion.clipName);
            if (motion.loop && clipLength > 0f)
            {
                float period = clipLength / Mathf.Max(0.01f, motion.speed);
                float first = motion.start + (clipLength - motion.clipOffset % clipLength) / Mathf.Max(0.01f, motion.speed);
                int guard = 0;
                for (float t = first; t < it.start + it.length - 1e-3f && guard++ < 200; t += period)
                {
                    float x = it.rect.x + (t - it.start) / Mathf.Max(0.0001f, it.length) * it.rect.width;
                    if (x > visible.xMin && x < visible.xMax) FilmGui.Fill(new Rect(x, visible.y, 1, visible.height), new Color(0f, 0f, 0f, 0.35f));
                }
            }
            if (motion.blendIn > 0f)
            {
                float w = motion.blendIn / Mathf.Max(0.0001f, it.length) * it.rect.width;
                var ramp = Rect.MinMaxRect(Mathf.Max(visible.xMin, it.rect.x), visible.y, Mathf.Min(visible.xMax, it.rect.x + w), visible.y + 3);
                if (ramp.width > 0) FilmGui.Fill(ramp, new Color(1f, 1f, 1f, 0.45f));
            }
        }

        private void DrawKeyTicks(List<FilmKey> keys, Rect visible, Item it)
        {
            foreach (var k in keys) Tick(k.t, visible, it);
        }

        private void Tick(float t, Rect visible, Item it)
        {
            float x = it.rect.x + (t - it.start) / Mathf.Max(0.0001f, it.length) * it.rect.width;
            if (x < visible.xMin || x > visible.xMax) return;
            FilmGui.Fill(new Rect(x - 1, visible.yMax - 5, 2, 4), FilmGui.KeyColor);
        }

        private void DrawWorkArea(Rect lanes)
        {
            float endX = TimeToX(P.duration, lanes);
            if (endX < lanes.xMax) FilmGui.Fill(new Rect(Mathf.Max(lanes.x, endX), lanes.y, lanes.xMax - Mathf.Max(lanes.x, endX), lanes.height), new Color(0f, 0f, 0f, 0.35f));
            float startX = TimeToX(0f, lanes);
            if (startX > lanes.x) FilmGui.Fill(new Rect(lanes.x, lanes.y, Mathf.Min(startX, lanes.xMax) - lanes.x, lanes.height), new Color(0f, 0f, 0f, 0.35f));
            if (endX >= lanes.x && endX <= lanes.xMax) FilmGui.Fill(new Rect(endX - 1, lanes.y, 2, lanes.height), new Color(1f, 0.4f, 0.3f, 0.8f));
        }

        private void DrawRuler(Rect ruler)
        {
            FilmGui.Fill(ruler, FilmGui.Header);
            float span = View.viewEnd - View.viewStart;
            float fps = Mathf.Max(1f, P.render.fps);
            float[] steps = { 1f / fps, 2f / fps, 5f / fps, 10f / fps, 0.5f, 1f, 2f, 5f, 10f, 15f, 30f, 60f, 120f, 300f, 600f };
            float step = steps[steps.Length - 1];
            foreach (float s in steps)
                if (s / span * ruler.width >= 70f) { step = s; break; }
            float minor = step / 5f;
            float first = Mathf.Floor(View.viewStart / minor) * minor;
            for (float t = first; t <= View.viewEnd; t += minor)
            {
                float x = TimeToX(t, ruler);
                if (x < ruler.x || x > ruler.xMax) continue;
                bool major = Mathf.Abs(t / step - Mathf.Round(t / step)) < 0.001f;
                FilmGui.Fill(new Rect(x, ruler.yMax - (major ? 10 : 4), 1, major ? 10 : 4), new Color(0.7f, 0.7f, 0.75f, major ? 0.9f : 0.5f));
                if (major) GUI.Label(new Rect(x + 2, ruler.y, 80, 14), FormatRuler(t, step, fps), FilmGui.Small);
            }
        }

        private static string FormatRuler(float t, float step, float fps)
        {
            if (step < 0.5f) return Mathf.RoundToInt(t * fps).ToString(CultureInfo.InvariantCulture) + "f";
            if (t >= 60f) return $"{Mathf.FloorToInt(t / 60f)}:{t % 60f:00}";
            return t.ToString("0.#", CultureInfo.InvariantCulture) + "s";
        }

        private void DrawMarkers(Rect ruler, Rect lanes)
        {
            foreach (var m in P.markers)
            {
                float x = TimeToX(m.time, ruler);
                if (x < ruler.x || x > ruler.xMax) continue;
                FilmGui.Fill(new Rect(x - 1, lanes.y, 1, lanes.height), new Color(m.color.r, m.color.g, m.color.b, 0.4f));
                FilmGui.Diamond(new Vector2(x, ruler.y + 6), 8, m.color);
                GUI.Label(new Rect(x + 6, ruler.y + 4, 100, 14), m.label, FilmGui.Small);
            }
        }

        private void DrawPlayhead(Rect ruler, Rect lanes)
        {
            float x = TimeToX(C.Playhead, ruler);
            if (x < ruler.x || x > ruler.xMax) return;
            FilmGui.Fill(new Rect(x - 1, ruler.y, 2, ruler.height + lanes.height), FilmGui.Playhead);
            FilmGui.Fill(new Rect(x - 5, ruler.y, 10, 6), FilmGui.Playhead);
        }

        private void HandleClipInput(Event e, Rect ruler, Rect lanes, List<Item> items, float contentHeight)
        {
            var full = new Rect(ruler.x, ruler.y, ruler.width, ruler.height + lanes.height);
            switch (e.type)
            {
                case EventType.ScrollWheel when full.Contains(e.mousePosition):
                    if (e.shift) scrollY += e.delta.y * 10f;
                    else Zoom(e.delta.y > 0 ? 1.15f : 1f / 1.15f, XToTime(e.mousePosition.x, ruler));
                    e.Use();
                    break;
                case EventType.MouseDown when full.Contains(e.mousePosition):
                {
                    GUIUtility.keyboardControl = 0;
                    dragOrigin = e.mousePosition;
                    dragMoved = false;
                    if (e.button == 2 || e.button == 0 && e.alt && e.control) { drag = DragMode.Pan; e.Use(); break; }
                    if (ruler.Contains(e.mousePosition))
                    {
                        dragMarker = HitMarker(e.mousePosition, ruler);
                        if (dragMarker >= 0 && e.button == 0) { drag = DragMode.Marker; e.Use(); break; }
                        if (e.button == 0) { drag = DragMode.Scrub; C.SetPlaying(false); C.Seek(XToTime(e.mousePosition.x, ruler)); }
                        e.Use();
                        break;
                    }
                    if (Mathf.Abs(e.mousePosition.x - TimeToX(P.duration, lanes)) < 4f && e.button == 0)
                    {
                        drag = DragMode.Duration;
                        dragStart = P.duration;
                        e.Use();
                        break;
                    }
                    int hit = -1;
                    for (int i = items.Count - 1; i >= 0; i--)
                        if (items[i].rect.Contains(e.mousePosition) && lanes.Contains(e.mousePosition)) { hit = i; break; }
                    if (hit < 0)
                    {
                        if (e.button == 0)
                        {
                            drag = DragMode.Scrub;
                            C.SetPlaying(false);
                            C.Seek(XToTime(e.mousePosition.x, ruler));
                        }
                        e.Use();
                        break;
                    }
                    var it = items[hit];
                    SelectItem(it);
                    if (e.button == 1)
                    {
                        contextKind = it.kind;
                        contextId = it.id;
                        ui.OpenPopup(e.mousePosition, ContextOptions());
                        e.Use();
                        break;
                    }
                    if (e.clickCount == 2)
                    {
                        if (it.kind == ItemKind.Shot) C.Seek(it.start);
                        else C.Seek(XToTime(e.mousePosition.x, ruler));
                        e.Use();
                        break;
                    }
                    BeginItemDrag(it, e.mousePosition);
                    e.Use();
                    break;
                }
                case EventType.MouseDrag when drag != DragMode.None:
                {
                    if ((e.mousePosition - dragOrigin).sqrMagnitude > 9f) dragMoved = true;
                    switch (drag)
                    {
                        case DragMode.Pan:
                        {
                            float dt = PixelsToTime(e.delta.x, ruler);
                            View.viewStart -= dt;
                            View.viewEnd -= dt;
                            scrollY = Mathf.Clamp(scrollY - e.delta.y, 0f, Mathf.Max(0f, contentHeight - lanes.height));
                            break;
                        }
                        case DragMode.Scrub:
                            C.Seek(Snap(XToTime(e.mousePosition.x, ruler), ruler, null));
                            break;
                        case DragMode.Marker when dragMarker >= 0 && dragMarker < P.markers.Count:
                            if (dragMoved)
                            {
                                C.RecordUndo("Move Marker");
                                P.markers[dragMarker].time = Mathf.Max(0f, XToTime(e.mousePosition.x, ruler));
                            }
                            break;
                        case DragMode.Duration:
                            C.RecordUndo("Movie Length");
                            P.duration = Mathf.Max(0.1f, Snap(XToTime(e.mousePosition.x, ruler), ruler, null));
                            break;
                        case DragMode.Move:
                        case DragMode.TrimStart:
                        case DragMode.TrimEnd:
                            if (dragMoved) ApplyItemDrag(e.mousePosition, ruler);
                            break;
                    }
                    e.Use();
                    break;
                }
                case EventType.MouseUp when drag != DragMode.None:
                    if (drag == DragMode.Marker && !dragMoved && dragMarker >= 0 && dragMarker < P.markers.Count) C.Seek(P.markers[dragMarker].time);
                    if ((drag == DragMode.Move || drag == DragMode.TrimStart || drag == DragMode.TrimEnd) && dragMoved)
                    {
                        P.duration = Mathf.Max(P.duration, P.ContentEnd());
                        if (dragKind == ItemKind.Clip) C.AfterStructureChange();
                    }
                    drag = DragMode.None;
                    dragMarker = -1;
                    e.Use();
                    break;
            }
            if (drag == DragMode.None && full.Contains(e.mousePosition) && e.type == EventType.Repaint)
            {
                foreach (var it in items)
                {
                    if (!it.rect.Contains(e.mousePosition)) continue;
                    bool edge = Mathf.Abs(e.mousePosition.x - it.rect.xMin) < 6f || Mathf.Abs(e.mousePosition.x - it.rect.xMax) < 6f;
                    if (edge) FilmGui.Fill(new Rect(Mathf.Abs(e.mousePosition.x - it.rect.xMin) < 6f ? it.rect.xMin : it.rect.xMax - 3, it.rect.y, 3, it.rect.height), Color.white);
                }
            }
        }

        private int HitMarker(Vector2 mouse, Rect ruler)
        {
            for (int i = 0; i < P.markers.Count; i++)
                if (Mathf.Abs(TimeToX(P.markers[i].time, ruler) - mouse.x) < 6f) return i;
            return -1;
        }

        private void SelectItem(Item it)
        {
            switch (it.kind)
            {
                case ItemKind.Shot: ui.Select(FilmSelection.Of(FilmSelectionKind.Shot, it.id)); break;
                case ItemKind.Clip:
                    if (!IsSelected(it)) ui.Select(FilmSelection.Of(FilmSelectionKind.Clip, it.id));
                    break;
                case ItemKind.Sound: ui.Select(FilmSelection.Of(FilmSelectionKind.Sound, it.id)); break;
                case ItemKind.Title: ui.Select(FilmSelection.Of(FilmSelectionKind.Title, it.id)); break;
                case ItemKind.Set:
                    if (!IsSelected(it)) ui.Select(FilmSelection.Of(FilmSelectionKind.Puppet, it.id));
                    break;
                case ItemKind.Motion: ui.Select(FilmSelection.Of(FilmSelectionKind.Motion, it.id)); break;
                case ItemKind.Map: ui.Select(FilmSelection.Of(FilmSelectionKind.MapCue, it.id == StartMapItem ? "" : it.id)); break;
            }
        }

        private void BeginItemDrag(Item it, Vector2 mouse)
        {
            dragKind = it.kind;
            dragId = it.id;
            dragStart = it.start;
            dragLength = it.length;
            dragSpeed = 1f;
            dragTrimIn = 0f;
            dragTrimOut = 0f;
            if (it.kind == ItemKind.Clip)
            {
                var clip = P.FindClip(it.id);
                float duration = P.FindRecording(clip.recordingId)?.duration ?? 0f;
                dragTrimIn = clip.trimIn;
                dragTrimOut = clip.SourceEnd(duration);
                dragSpeed = Mathf.Max(0.01f, clip.speed);
            }
            else if (it.kind == ItemKind.Sound)
            {
                var sound = P.sounds.Find(s => s.id == it.id);
                dragTrimIn = sound.trimIn;
                dragTrimOut = sound.trimIn + SoundLength(sound);
            }
            else if (it.kind == ItemKind.Motion)
            {
                var motion = P.FindMotion(it.id, out var owner);
                dragSpeed = Mathf.Max(0.01f, motion.speed);
                dragTrimIn = motion.loop ? 1e6f : motion.clipOffset;
            }
            else if (it.kind == ItemKind.Set)
            {
                dragTrimIn = 1e6f;
            }
            else if (it.kind == ItemKind.Map)
            {
                drag = it.id == StartMapItem ? DragMode.None : DragMode.Move;
                return;
            }
            if (Mathf.Abs(mouse.x - it.rect.xMin) < 6f && it.rect.width > 14f) drag = DragMode.TrimStart;
            else if (Mathf.Abs(mouse.x - it.rect.xMax) < 6f) drag = DragMode.TrimEnd;
            else drag = DragMode.Move;
        }

        private void ApplyItemDrag(Vector2 mouse, Rect ruler)
        {
            float delta = PixelsToTime(mouse.x - dragOrigin.x, ruler);
            switch (drag)
            {
                case DragMode.Move:
                {
                    float start = Mathf.Max(0f, dragStart + delta);
                    float snappedStart = Snap(start, ruler, dragId);
                    float snappedEnd = Snap(start + dragLength, ruler, dragId) - dragLength;
                    start = Mathf.Abs(snappedStart - start) <= Mathf.Abs(snappedEnd - start) ? snappedStart : snappedEnd;
                    C.RecordUndo("Move " + dragKind);
                    SetItemStart(Mathf.Max(0f, start));
                    break;
                }
                case DragMode.TrimStart:
                {
                    float start = Snap(dragStart + delta, ruler, dragId);
                    float minStart = dragStart - dragTrimIn / dragSpeed;
                    start = Mathf.Clamp(start, Mathf.Max(0f, minStart), dragStart + dragLength - 0.05f);
                    float moved = start - dragStart;
                    C.RecordUndo("Trim " + dragKind);
                    TrimItemStart(start, moved);
                    break;
                }
                case DragMode.TrimEnd:
                {
                    float end = Snap(dragStart + dragLength + delta, ruler, dragId);
                    end = Mathf.Max(dragStart + 0.05f, end);
                    C.RecordUndo("Trim " + dragKind);
                    TrimItemEnd(end);
                    break;
                }
            }
        }

        private void SetItemStart(float start)
        {
            switch (dragKind)
            {
                case ItemKind.Shot: { var s = P.shots.Find(x => x.id == dragId); if (s != null) s.start = start; break; }
                case ItemKind.Clip:
                {
                    var c = P.FindClip(dragId);
                    if (c == null) break;
                    c.start = start;
                    break;
                }
                case ItemKind.Sound: { var s = P.sounds.Find(x => x.id == dragId); if (s != null) s.start = start; break; }
                case ItemKind.Title: { var s = P.titles.Find(x => x.id == dragId); if (s != null) s.start = start; break; }
                case ItemKind.Set: { var s = P.FindPuppet(dragId); if (s != null) P.ShiftPuppet(s, start - s.visibleFrom); break; }
                case ItemKind.Motion: { var m = P.FindMotion(dragId, out _); if (m != null) m.start = start; break; }
                case ItemKind.Map: { var cue = P.FindMapCue(dragId); if (cue != null) cue.start = start; break; }
            }
        }

        private void TrimItemStart(float start, float moved)
        {
            switch (dragKind)
            {
                case ItemKind.Shot:
                {
                    var s = P.shots.Find(x => x.id == dragId);
                    if (s == null) break;
                    s.start = start;
                    s.duration = Mathf.Max(0.05f, dragLength - moved);
                    break;
                }
                case ItemKind.Title:
                {
                    var s = P.titles.Find(x => x.id == dragId);
                    if (s == null) break;
                    s.start = start;
                    s.duration = Mathf.Max(0.05f, dragLength - moved);
                    break;
                }
                case ItemKind.Clip:
                {
                    var c = P.FindClip(dragId);
                    if (c == null) break;
                    c.start = start;
                    c.trimIn = Mathf.Max(0f, dragTrimIn + moved * dragSpeed);
                    break;
                }
                case ItemKind.Sound:
                {
                    var s = P.sounds.Find(x => x.id == dragId);
                    if (s == null) break;
                    s.start = start;
                    s.trimIn = Mathf.Max(0f, dragTrimIn + moved);
                    if (s.trimOut < 0f) s.trimOut = dragTrimOut;
                    break;
                }
                case ItemKind.Set:
                {
                    var s = P.FindPuppet(dragId);
                    if (s != null) s.visibleFrom = Mathf.Max(0f, start);
                    break;
                }
                case ItemKind.Motion:
                {
                    var m = P.FindMotion(dragId, out var owner);
                    if (m == null) break;
                    float clipLength = FilmMotionLibrary.ClipLength(owner.sourceKey, m.clipName);
                    float offset = m.clipOffset + (start - m.start) * dragSpeed;
                    if (m.loop && clipLength > 0f) offset = Mathf.Repeat(offset, clipLength);
                    m.clipOffset = Mathf.Max(0f, offset);
                    m.start = start;
                    m.duration = Mathf.Max(0.05f, dragLength - moved);
                    break;
                }
            }
        }

        private void TrimItemEnd(float end)
        {
            switch (dragKind)
            {
                case ItemKind.Shot: { var s = P.shots.Find(x => x.id == dragId); if (s != null) s.duration = end - s.start; break; }
                case ItemKind.Title: { var s = P.titles.Find(x => x.id == dragId); if (s != null) s.duration = end - s.start; break; }
                case ItemKind.Clip:
                {
                    var c = P.FindClip(dragId);
                    if (c == null) break;
                    float duration = P.FindRecording(c.recordingId)?.duration ?? 0f;
                    float sourceEnd = c.trimIn + (end - c.start) * dragSpeed;
                    c.trimOut = Mathf.Clamp(sourceEnd, c.trimIn + 0.01f, duration);
                    if (c.trimOut >= duration - 1e-4f) c.trimOut = -1f;
                    break;
                }
                case ItemKind.Sound:
                {
                    var s = P.sounds.Find(x => x.id == dragId);
                    if (s == null) break;
                    float sourceEnd = s.trimIn + (end - s.start);
                    s.trimOut = s.sourceLength > 0f && !s.loop ? Mathf.Min(sourceEnd, s.sourceLength) : sourceEnd;
                    break;
                }
                case ItemKind.Set: { var s = P.FindPuppet(dragId); if (s != null) s.visibleTo = end; break; }
                case ItemKind.Motion: { var m = P.FindMotion(dragId, out _); if (m != null) m.duration = Mathf.Max(0.05f, end - m.start); break; }
            }
        }

        private List<(string label, Action action)> ContextOptions()
        {
            var options = new List<(string label, Action action)>();
            if (contextKind == ItemKind.Map)
            {
                var cue = contextId == StartMapItem ? null : P.FindMapCue(contextId);
                float at = cue?.start ?? 0f;
                options.Add(("Change map...", () => ui.OpenMaps(at)));
                options.Add(("Add map change at playhead...", () => ui.OpenMaps(C.Playhead, true)));
                if (cue != null)
                {
                    options.Add(("Move to playhead", () => { C.RecordUndo("Move Map Change"); cue.start = C.Playhead; }));
                    options.Add((cue.muted ? "Unmute" : "Mute", () => { C.RecordUndo("Map Change Mute"); cue.muted = !cue.muted; }));
                    options.Add(("Delete", () => ui.DeleteSelection()));
                }
                return options;
            }
            switch (contextKind)
            {
                case ItemKind.Clip:
                {
                    var clip = P.FindClip(contextId);
                    if (clip == null) break;
                    options.Add(("Split at playhead", () => SplitClip(clip)));
                    options.Add((clip.visible ? "Hide" : "Show", () => { C.RecordUndo("Clip Visibility"); clip.visible = !clip.visible; }));
                    options.Add((clip.muted ? "Unmute" : "Mute", () => { C.RecordUndo("Clip Mute"); clip.muted = !clip.muted; }));
                    options.Add(("Move to playhead", () => { C.RecordUndo("Move Clip"); clip.start = C.Playhead; }));
                    options.Add(("Reset speed and trims", () => { C.RecordUndo("Reset Clip"); clip.speed = 1f; clip.trimIn = 0f; clip.trimOut = -1f; }));
                    break;
                }
                case ItemKind.Shot:
                {
                    var shot = P.shots.Find(s => s.id == contextId);
                    if (shot == null) break;
                    options.Add(("Split at playhead", () => SplitShot(shot)));
                    options.Add(("Look through shot camera", () =>
                    {
                        if (string.IsNullOrEmpty(shot.cameraId)) return;
                        C.ViewMode = FilmViewMode.Camera;
                        C.ViewCameraId = shot.cameraId;
                    }));
                    options.Add(("Use selected camera", () =>
                    {
                        if (ui.selection.kind != FilmSelectionKind.Camera) { C.Message("Select a camera in the tree first."); return; }
                        C.RecordUndo("Shot Camera");
                        shot.cameraId = ui.selection.id;
                    }));
                    break;
                }
                case ItemKind.Sound:
                {
                    var sound = P.sounds.Find(s => s.id == contextId);
                    if (sound == null) break;
                    options.Add((sound.muted ? "Unmute" : "Mute", () => { C.RecordUndo("Sound Mute"); sound.muted = !sound.muted; }));
                    options.Add(("Move to playhead", () => { C.RecordUndo("Move Sound"); sound.start = C.Playhead; }));
                    break;
                }
                case ItemKind.Title:
                {
                    var title = P.titles.Find(s => s.id == contextId);
                    if (title == null) break;
                    options.Add(("Move to playhead", () => { C.RecordUndo("Move Title"); title.start = C.Playhead; }));
                    break;
                }
                case ItemKind.Set:
                {
                    var set = P.FindPuppet(contextId);
                    if (set == null) break;
                    options.Add(("Add animation at playhead...", () => { ui.Select(FilmSelection.Of(FilmSelectionKind.Puppet, set.id)); ui.FocusMotionList(); }));
                    options.Add(("Key whole pose at playhead", () => ui.KeyWholePose(set.id)));
                    options.Add(("Appear at playhead", () => { C.RecordUndo("Set Visibility"); set.visibleFrom = C.Playhead; }));
                    options.Add(("Disappear at playhead", () => { C.RecordUndo("Set Visibility"); set.visibleTo = Mathf.Max(set.visibleFrom + 0.05f, C.Playhead); }));
                    options.Add(("Stay until the end", () => { C.RecordUndo("Set Visibility"); set.visibleTo = -1f; }));
                    options.Add((set.visible ? "Hide" : "Show", () => { C.RecordUndo("Set Visibility"); set.visible = !set.visible; }));
                    break;
                }
                case ItemKind.Motion:
                {
                    var motion = P.FindMotion(contextId, out var owner);
                    if (motion == null) break;
                    options.Add(("Split at playhead", () => SplitMotion(owner, motion)));
                    options.Add(("Move to playhead", () => { C.RecordUndo("Move Animation"); motion.start = C.Playhead; }));
                    options.Add((motion.loop ? "Play once" : "Loop", () => { C.RecordUndo("Animation Loop"); motion.loop = !motion.loop; }));
                    options.Add((motion.muted ? "Unmute" : "Mute", () => { C.RecordUndo("Animation Mute"); motion.muted = !motion.muted; }));
                    options.Add(("Fit to clip length", () => { C.RecordUndo("Animation Length"); motion.duration = -1f; motion.speed = 1f; }));
                    break;
                }
            }
            options.Add(("Duplicate", () => ui.DuplicateSelection()));
            options.Add(("Delete", () => ui.DeleteSelection()));

            return options;
        }

        public FilmMotionClip SplitMotion(FilmPuppetData owner, FilmMotionClip motion)
        {
            float clipLength = FilmMotionLibrary.ClipLength(owner.sourceKey, motion.clipName);
            float t = C.Playhead;
            float end = motion.End(clipLength);
            if (t <= motion.start + 0.01f || t >= end - 0.01f)
            {
                C.Message("Move the playhead inside the animation to split it.");
                return null;
            }
            C.RecordUndo("Split Animation");
            var right = FilmJson.Clone(motion);
            right.id = P.NewId("motion");
            right.start = t;
            right.duration = end - t;
            right.blendIn = 0f;
            right.clipOffset = motion.clipOffset + (t - motion.start) * motion.speed;
            if (motion.loop && clipLength > 0f) right.clipOffset = Mathf.Repeat(right.clipOffset, clipLength);
            motion.duration = t - motion.start;
            owner.motions.Add(right);
            ui.Select(FilmSelection.Of(FilmSelectionKind.Motion, right.id));
            return right;
        }

        public FilmRecordingClip SplitClip(FilmRecordingClip clip)
        {
            float duration = P.FindRecording(clip.recordingId)?.duration ?? 0f;
            float t = C.Playhead;
            if (t <= clip.start + 0.01f || t >= clip.End(duration) - 0.01f || !clip.ToRecordingTime(t, duration, out float recordingTime))
            {
                C.Message("Move the playhead inside the clip to split it.");
                return null;
            }
            C.RecordUndo("Split Clip");
            var right = FilmJson.Clone(clip);
            right.id = P.NewId("clip");
            right.start = t;
            right.trimIn = recordingTime;
            right.name = clip.name + " (2)";
            clip.trimOut = recordingTime;
            P.clips.Add(right);
            var copies = new List<FilmBoneChannel>();
            foreach (var bone in P.bones)
            {
                if (bone.ownerId != clip.id) continue;
                var copy = FilmJson.Clone(bone);
                copy.ownerId = right.id;
                copies.Add(copy);
            }
            P.bones.AddRange(copies);
            C.AfterStructureChange();
            ui.Select(FilmSelection.Of(FilmSelectionKind.Clip, right.id));
            return right;
        }

        public FilmShot SplitShot(FilmShot shot)
        {
            float t = C.Playhead;
            if (t <= shot.start + 0.01f || t >= shot.End - 0.01f) { C.Message("Move the playhead inside the shot to split it."); return null; }
            C.RecordUndo("Split Shot");
            var right = FilmJson.Clone(shot);
            right.id = P.NewId("shot");
            right.name = shot.name + " B";
            right.start = t;
            right.duration = shot.End - t;
            shot.duration = t - shot.start;
            P.shots.Add(right);
            P.shots.Sort((a, b) => a.start.CompareTo(b.start));
            ui.Select(FilmSelection.Of(FilmSelectionKind.Shot, right.id));
            return right;
        }

        private void RebuildChannels()
        {
            if (!channelsDirty && channels.Count > 0 && (Event.current == null || Event.current.type != EventType.Layout)) return;
            channelsDirty = false;
            channels.Clear();
            var s = ui.selection;
            switch (s.kind)
            {
                case FilmSelectionKind.Camera:
                {
                    var cam = P.FindCamera(s.id);
                    if (cam == null) break;
                    AddVec3("Position", cam.position);
                    AddQuat("Rotation", cam.rotation);
                    Add("FOV", cam.fov);
                    Add("Roll", cam.roll);
                    Add("Focus", cam.focusDistance);
                    Add("Aperture", cam.aperture);
                    Add("Shake", cam.shake);
                    Add("Shake speed", cam.shakeFrequency);
                    break;
                }
                case FilmSelectionKind.Light:
                {
                    var light = P.FindLight(s.id);
                    if (light == null) break;
                    AddVec3("Position", light.position);
                    AddQuat("Rotation", light.rotation);
                    Add("On", light.on);
                    Add("Intensity", light.intensity);
                    Add("Range", light.range);
                    Add("Spot angle", light.spotAngle);
                    Add("Inner angle", light.innerSpotAngle);
                    Add("Flicker", light.flicker);
                    AddColor("Color", light.color);
                    break;
                }
                case FilmSelectionKind.Puppet:
                {
                    var puppet = P.FindPuppet(s.id);
                    if (puppet == null) break;
                    AddVec3("Root pos", puppet.rootPosition);
                    AddQuat("Root rot", puppet.rootRotation);
                    Add("Root scale", puppet.rootScale);
                    AddColor("Tint", puppet.tint);
                    foreach (var bone in P.bones)
                        if (bone.ownerId == puppet.id) AddBone(bone);
                    break;
                }
                case FilmSelectionKind.Node:
                {
                    var bone = P.FindBone(s.id, s.track, s.node);
                    if (bone != null) AddBone(bone, false);
                    break;
                }
                case FilmSelectionKind.Track:
                    foreach (var bone in P.bones)
                        if (bone.ownerId == s.id && bone.trackId == s.track) AddBone(bone);
                    break;
                case FilmSelectionKind.Clip:
                    foreach (var bone in P.bones)
                        if (bone.ownerId == s.id) AddBone(bone);
                    break;
                case FilmSelectionKind.Effects:
                {
                    var fx = P.effects;
                    Add("Exposure", fx.exposure); Add("Contrast", fx.contrast); Add("Saturation", fx.saturation);
                    Add("Hue shift", fx.hueShift); Add("Temperature", fx.temperature); Add("Tint", fx.tint);
                    AddColor("Color filter", fx.colorFilter);
                    Add("Bloom", fx.bloomIntensity); Add("Bloom threshold", fx.bloomThreshold); Add("Bloom scatter", fx.bloomScatter);
                    Add("Vignette", fx.vignette); Add("Vignette soft", fx.vignetteSmoothness); Add("Grain", fx.grain);
                    Add("Chromatic", fx.chromaticAberration); Add("Distortion", fx.lensDistortion); Add("Motion blur", fx.motionBlur);
                    Add("Letterbox", fx.letterbox);
                    AddColor("Fade", fx.fade, true);
                    break;
                }
                case FilmSelectionKind.Environment:
                {
                    var env = P.environment;
                    AddColor("Ambient", env.ambient); Add("Ambient boost", env.ambientIntensity);
                    AddColor("Fog", env.fogColor); Add("Fog density", env.fogDensity);
                    AddColor("Background", env.background); Add("Map lights", env.mapLightScale);
                    break;
                }
            }
            foreach (var ch in channels)
                if (hiddenChannels.TryGetValue(ch.label, out bool hidden)) ch.visible = !hidden;
        }

        private static readonly Color[] Palette =
        {
            new Color(1f, 0.55f, 0.2f), new Color(0.3f, 0.85f, 0.9f), new Color(0.85f, 0.45f, 0.95f),
            new Color(0.95f, 0.85f, 0.3f), new Color(0.5f, 0.95f, 0.5f), new Color(0.95f, 0.5f, 0.6f)
        };

        private void Add(string label, FilmCurve curve, Color? color = null)
        {
            channels.Add(new FilmChannel { label = label, curve = curve, color = color ?? Palette[channels.Count % Palette.Length] });
        }

        private void AddVec3(string label, FilmVec3Curve curve)
        {
            Add(label + " X", curve.x, new Color(0.95f, 0.35f, 0.35f));
            Add(label + " Y", curve.y, new Color(0.45f, 0.9f, 0.4f));
            Add(label + " Z", curve.z, new Color(0.4f, 0.6f, 1f));
        }

        private void AddQuat(string label, FilmQuatCurve curve)
        {
            channels.Add(new FilmChannel { label = label, quat = curve, color = new Color(0.9f, 0.9f, 0.5f) });
        }

        private void AddColor(string label, FilmColorCurve curve, bool alpha = false)
        {
            Add(label + " R", curve.r, new Color(1f, 0.3f, 0.3f));
            Add(label + " G", curve.g, new Color(0.3f, 1f, 0.3f));
            Add(label + " B", curve.b, new Color(0.35f, 0.5f, 1f));
            if (alpha) Add(label + " A", curve.a, new Color(0.8f, 0.8f, 0.8f));
        }

        private void AddBone(FilmBoneChannel bone, bool prefix = true)
        {
            string name = prefix ? (string.IsNullOrEmpty(bone.nodeName) ? "node " + bone.node : bone.nodeName) + " " : "";
            AddVec3(name + (bone.additive ? "Offset" : "Pos"), bone.position);
            AddQuat(name + "Rot", bone.rotation);
            AddVec3(name + "Scale", bone.scale);
        }

        public void DrawGraph(Rect rect)
        {
            EnsureView();
            RebuildChannels();
            var e = Event.current;
            var toolbar = new Rect(rect.x, rect.y, rect.width, ToolbarHeight);
            DrawGraphToolbar(toolbar);
            var list = new Rect(rect.x, toolbar.yMax, HeaderWidth + 40f, rect.yMax - toolbar.yMax);
            var ruler = new Rect(list.xMax, toolbar.yMax, rect.xMax - list.xMax - 10f, RulerHeight);

            var quats = channels.FindAll(c => c.quat != null && c.visible);
            float dopeHeight = Mathf.Min(quats.Count * 16f, 80f);
            var dope = new Rect(ruler.x, ruler.yMax, ruler.width, dopeHeight);
            var graph = new Rect(ruler.x, dope.yMax, ruler.width, rect.yMax - dope.yMax);

            DrawChannelList(list);
            if (channels.Count == 0)
            {
                FilmGui.Fill(new Rect(ruler.x, ruler.y, ruler.width, rect.yMax - ruler.y), new Color(0.12f, 0.12f, 0.13f));
                GUI.Label(new Rect(ruler.x + 12, ruler.y + 12, 600, 60),
                    "Select a camera, light, animation set, bone or Effects to see its curves.\nKeys are added with K, the ◊ buttons in the inspector, or by moving things with Auto-Key on.", FilmGui.Small);
                return;
            }

            FilmGui.Fill(graph, new Color(0.12f, 0.12f, 0.13f));
            FilmGui.Fill(dope, new Color(0.15f, 0.15f, 0.16f));
            DrawRuler(ruler);
            DrawValueGrid(graph);
            DrawWorkAreaShade(graph);

            if (FilmGL.Begin(graph, 0))
            {
                foreach (var ch in channels)
                {
                    if (!ch.visible || ch.curve == null) continue;
                    points.Clear();
                    for (float x = graph.x; x <= graph.xMax; x += 2f)
                        points.Add(new Vector2(x, ValueToY(ch.curve.Evaluate(XToTime(x, graph)), graph)));
                    FilmGL.Polyline(points, ch.color);
                }
                FilmGL.End();
            }

            foreach (var ch in channels)
            {
                if (!ch.visible || ch.curve == null) continue;
                foreach (var k in ch.curve.keys)
                {
                    var p = new Vector2(TimeToX(k.t, graph), ValueToY(k.v, graph));
                    if (!graph.Contains(p)) continue;
                    bool selected = IsKeySelected(ch, k.t);
                    FilmGui.Fill(new Rect(p.x - 3, p.y - 3, 7, 7), selected ? Color.white : ch.color * 0.9f);
                    if (selected) FilmGui.Frame(new Rect(p.x - 4, p.y - 4, 9, 9), FilmGui.KeyColor);
                }
            }
            for (int i = 0; i < quats.Count && i * 16f < dopeHeight; i++)
            {
                var row = new Rect(dope.x, dope.y + i * 16f, dope.width, 16f);
                GUI.Label(new Rect(list.xMax - 70, row.y, 68, 16), quats[i].label, FilmGui.Small);
                foreach (var k in quats[i].quat.keys)
                {
                    float x = TimeToX(k.t, dope);
                    if (x < dope.x || x > dope.xMax) continue;
                    FilmGui.Diamond(new Vector2(x, row.center.y), 8, IsKeySelected(quats[i], k.t) ? Color.white : quats[i].color);
                }
            }

            DrawPlayhead(ruler, new Rect(graph.x, dope.y, graph.width, graph.yMax - dope.y));
            if (drag == DragMode.BoxSelect && Event.current.type == EventType.Repaint)
            {
                FilmGui.Fill(boxSelect, new Color(0.4f, 0.6f, 1f, 0.15f));
                FilmGui.Frame(boxSelect, new Color(0.5f, 0.7f, 1f, 0.8f));
            }
            HandleGraphInput(e, ruler, dope, graph, quats);
        }

        private void DrawGraphToolbar(Rect r)
        {
            FilmGui.Fill(r, FilmGui.Header);
            GUILayout.BeginArea(new Rect(r.x + 4, r.y + 1, r.width - 8, r.height));
            GUILayout.BeginHorizontal();
            GUILayout.Label(selectedKeys.Count > 0 ? $"{selectedKeys.Count} key(s)" : "No keys selected", FilmGui.Small, GUILayout.Width(100));
            foreach (FilmInterp interp in Enum.GetValues(typeof(FilmInterp)))
                if (GUILayout.Button(interp.ToString(), FilmGui.Toolbar)) SetInterpolation(interp);
            GUILayout.Space(10);
            if (GUILayout.Button("Smooth", FilmGui.Toolbar)) ApplyToSelectedRange("Smooth Keys", (c, a, b) => c.Smooth(a, b));
            if (GUILayout.Button("Jitter", FilmGui.Toolbar)) ApplyToSelectedRange("Jitter Keys", (c, a, b) => c.Jitter(a, b, Mathf.Max(0.01f, (valueMax - valueMin) * 0.02f), jitterSeed++));
            if (GUILayout.Button("Simplify", FilmGui.Toolbar))
            {
                C.RecordUndo("Simplify Keys");
                int removed = 0;
                foreach (var ch in channels) if (ch.visible && ch.curve != null) removed += ch.curve.Simplify(Mathf.Max(0.0005f, (valueMax - valueMin) * 0.002f));
                selectedKeys.Clear();
                C.Message($"Removed {removed} redundant key(s).");
            }
            if (GUILayout.Button("Key all here", FilmGui.Toolbar))
            {
                C.RecordUndo("Key Channels");
                foreach (var ch in channels)
                {
                    if (!ch.visible) continue;
                    if (ch.curve != null) ch.curve.SetKey(C.Playhead, ch.curve.Evaluate(C.Playhead));
                    else ch.quat.SetKey(C.Playhead, ch.quat.Evaluate(C.Playhead));
                }
            }
            GUILayout.Space(10);
            if (GUILayout.Button("Frame (F)", FilmGui.Toolbar)) FrameAll();
            if (GUILayout.Button("Frame values", FilmGui.Toolbar)) FrameValues();
            GUILayout.FlexibleSpace();
            GUILayout.Label("Click/drag keys · Shift adds · drag empty space to box select · Ctrl+drag pans · wheel zooms (Shift: values)", FilmGui.Small);
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        private void DrawChannelList(Rect r)
        {
            FilmGui.Fill(r, FilmGui.Panel);
            GUILayout.BeginArea(new Rect(r.x + 2, r.y + 2, r.width - 4, r.height - 4));
            channelScroll = GUILayout.BeginScrollView(channelScroll);
            if (channels.Count > 0)
            {
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("All", FilmGui.Toolbar)) SetAllChannelsVisible(true);
                if (GUILayout.Button("None", FilmGui.Toolbar)) SetAllChannelsVisible(false);
                GUILayout.EndHorizontal();
            }
            foreach (var ch in channels)
            {
                var previous = GUI.color;
                GUI.color = ch.color;
                bool animated = ch.curve != null ? ch.curve.IsAnimated : ch.quat.IsAnimated;
                bool visible = GUILayout.Toggle(ch.visible, (animated ? "◊ " : "  ") + ch.label, FilmGui.Label);
                GUI.color = previous;
                if (visible != ch.visible)
                {
                    ch.visible = visible;
                    hiddenChannels[ch.label] = !visible;
                }
            }
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        private void SetAllChannelsVisible(bool visible)
        {
            foreach (var ch in channels)
            {
                ch.visible = visible;
                hiddenChannels[ch.label] = !visible;
            }
        }

        private float ValueToY(float v, Rect graph) => graph.yMax - (v - valueMin) / Mathf.Max(1e-6f, valueMax - valueMin) * graph.height;
        private float YToValue(float y, Rect graph) => valueMin + (graph.yMax - y) / Mathf.Max(1f, graph.height) * (valueMax - valueMin);

        private void DrawValueGrid(Rect graph)
        {
            float span = valueMax - valueMin;
            float step = Mathf.Pow(10f, Mathf.Floor(Mathf.Log10(Mathf.Max(1e-6f, span))));
            if (span / step < 4f) step /= 2f;
            if (span / step > 10f) step *= 2f;
            for (float v = Mathf.Ceil(valueMin / step) * step; v <= valueMax; v += step)
            {
                float y = ValueToY(v, graph);
                FilmGui.Fill(new Rect(graph.x, y, graph.width, 1), Mathf.Abs(v) < step * 0.01f ? new Color(1f, 1f, 1f, 0.18f) : new Color(1f, 1f, 1f, 0.06f));
                GUI.Label(new Rect(graph.x + 2, y - 14, 80, 14), v.ToString("0.###", CultureInfo.InvariantCulture), FilmGui.Small);
            }
        }

        private void DrawWorkAreaShade(Rect graph)
        {
            float endX = TimeToX(P.duration, graph);
            if (endX < graph.xMax) FilmGui.Fill(new Rect(Mathf.Max(graph.x, endX), graph.y, graph.xMax - Mathf.Max(graph.x, endX), graph.height), new Color(0f, 0f, 0f, 0.3f));
        }

        private bool IsKeySelected(FilmChannel ch, float t)
        {
            foreach (var k in selectedKeys)
                if (Same(k.channel, ch) && Mathf.Abs(k.t - t) <= FilmCurve.TimeEpsilon) return true;
            return false;
        }

        private static bool Same(FilmChannel a, FilmChannel b) => a == b || a != null && b != null && a.curve == b.curve && a.quat == b.quat;

        private void HandleGraphInput(Event e, Rect ruler, Rect dope, Rect graph, List<FilmChannel> quats)
        {
            var area = new Rect(ruler.x, ruler.y, ruler.width, graph.yMax - ruler.y);
            switch (e.type)
            {
                case EventType.ScrollWheel when area.Contains(e.mousePosition):
                {
                    float factor = e.delta.y > 0 ? 1.15f : 1f / 1.15f;
                    if (e.shift || e.control)
                    {
                        float pivot = YToValue(e.mousePosition.y, graph);
                        valueMin = pivot - (pivot - valueMin) * factor;
                        valueMax = pivot + (valueMax - pivot) * factor;
                    }
                    else Zoom(factor, XToTime(e.mousePosition.x, graph));
                    e.Use();
                    break;
                }
                case EventType.MouseDown when area.Contains(e.mousePosition):
                {
                    GUIUtility.keyboardControl = 0;
                    dragOrigin = e.mousePosition;
                    dragMoved = false;
                    if (e.button == 2 || e.button == 0 && e.control) { drag = DragMode.GraphPan; e.Use(); break; }
                    if (e.button != 0) break;
                    if (ruler.Contains(e.mousePosition))
                    {
                        drag = DragMode.Scrub;
                        C.SetPlaying(false);
                        C.Seek(XToTime(e.mousePosition.x, ruler));
                        e.Use();
                        break;
                    }
                    if (TryHitKey(e.mousePosition, dope, graph, quats, out var channel, out float keyT, out float keyV))
                    {
                        bool already = IsKeySelected(channel, keyT);
                        if (!e.shift && !already) selectedKeys.Clear();
                        if (e.shift && already) selectedKeys.RemoveAll(k => Same(k.channel, channel) && Mathf.Abs(k.t - keyT) <= FilmCurve.TimeEpsilon);
                        else if (!already) selectedKeys.Add(new SelectedKey { channel = channel, t = keyT, v = keyV });
                        for (int i = 0; i < selectedKeys.Count; i++)
                        {
                            var k = selectedKeys[i];
                            k.originalT = k.t;
                            k.originalV = k.v;
                            selectedKeys[i] = k;
                        }
                        if (e.clickCount == 2) C.Seek(keyT);
                        drag = DragMode.Keys;
                        e.Use();
                        break;
                    }
                    if (!e.shift) selectedKeys.Clear();
                    drag = DragMode.BoxSelect;
                    boxSelect = new Rect(e.mousePosition, Vector2.zero);
                    e.Use();
                    break;
                }
                case EventType.MouseDrag when drag != DragMode.None:
                {
                    if ((e.mousePosition - dragOrigin).sqrMagnitude > 9f) dragMoved = true;
                    switch (drag)
                    {
                        case DragMode.GraphPan:
                        {
                            float dt = PixelsToTime(e.delta.x, graph);
                            View.viewStart -= dt;
                            View.viewEnd -= dt;
                            float dv = e.delta.y / Mathf.Max(1f, graph.height) * (valueMax - valueMin);
                            valueMin += dv;
                            valueMax += dv;
                            break;
                        }
                        case DragMode.Scrub:
                            C.Seek(XToTime(e.mousePosition.x, ruler));
                            break;
                        case DragMode.Keys when dragMoved:
                        {
                            float dt = PixelsToTime(e.mousePosition.x - dragOrigin.x, graph);
                            float dv = -(e.mousePosition.y - dragOrigin.y) / Mathf.Max(1f, graph.height) * (valueMax - valueMin);
                            if (e.shift) { if (Mathf.Abs(e.mousePosition.x - dragOrigin.x) > Mathf.Abs(e.mousePosition.y - dragOrigin.y)) dv = 0f; else dt = 0f; }
                            float frame = C.FrameDuration;
                            if (!e.alt) dt = Mathf.Round(dt / frame) * frame;
                            C.RecordUndo("Move Keys");
                            MoveSelectedKeys(dt, dv);
                            break;
                        }
                        case DragMode.BoxSelect:
                            boxSelect = Rect.MinMaxRect(Mathf.Min(dragOrigin.x, e.mousePosition.x), Mathf.Min(dragOrigin.y, e.mousePosition.y),
                                Mathf.Max(dragOrigin.x, e.mousePosition.x), Mathf.Max(dragOrigin.y, e.mousePosition.y));
                            break;
                    }
                    e.Use();
                    break;
                }
                case EventType.MouseUp when drag != DragMode.None:
                    if (drag == DragMode.BoxSelect)
                    {
                        if (dragMoved) BoxSelectKeys(dope, graph, quats);
                        else { C.SetPlaying(false); C.Seek(XToTime(e.mousePosition.x, graph)); }
                    }
                    drag = DragMode.None;
                    e.Use();
                    break;
            }
        }

        private bool TryHitKey(Vector2 mouse, Rect dope, Rect graph, List<FilmChannel> quats, out FilmChannel channel, out float t, out float v)
        {
            channel = null; t = 0f; v = 0f;
            float best = 64f;
            if (dope.Contains(mouse))
            {
                int row = Mathf.FloorToInt((mouse.y - dope.y) / 16f);
                if (row >= 0 && row < quats.Count)
                    foreach (var k in quats[row].quat.keys)
                    {
                        float d = Mathf.Abs(TimeToX(k.t, dope) - mouse.x);
                        if (d * d < best) { best = d * d; channel = quats[row]; t = k.t; }
                    }
                return channel != null;
            }
            foreach (var ch in channels)
            {
                if (!ch.visible || ch.curve == null) continue;
                foreach (var k in ch.curve.keys)
                {
                    float d = (new Vector2(TimeToX(k.t, graph), ValueToY(k.v, graph)) - mouse).sqrMagnitude;
                    if (d < best) { best = d; channel = ch; t = k.t; v = k.v; }
                }
            }
            return channel != null;
        }

        private void BoxSelectKeys(Rect dope, Rect graph, List<FilmChannel> quats)
        {
            foreach (var ch in channels)
            {
                if (!ch.visible || ch.curve == null) continue;
                foreach (var k in ch.curve.keys)
                    if (boxSelect.Contains(new Vector2(TimeToX(k.t, graph), ValueToY(k.v, graph))) && !IsKeySelected(ch, k.t))
                        selectedKeys.Add(new SelectedKey { channel = ch, t = k.t, v = k.v });
            }
            for (int row = 0; row < quats.Count; row++)
            {
                float y = dope.y + row * 16f + 8f;
                foreach (var k in quats[row].quat.keys)
                    if (boxSelect.Contains(new Vector2(TimeToX(k.t, dope), y)) && !IsKeySelected(quats[row], k.t))
                        selectedKeys.Add(new SelectedKey { channel = quats[row], t = k.t });
            }
        }

        public void MoveSelectedKeys(float dt, float dv)
        {
            var lifted = new List<(SelectedKey sel, FilmKey key, FilmQuatKey quat)>();
            foreach (var sel in selectedKeys)
            {
                if (sel.channel.curve != null)
                {
                    int index = sel.channel.curve.IndexOfKey(sel.t);
                    if (index < 0) continue;
                    lifted.Add((sel, sel.channel.curve.keys[index], default));
                    sel.channel.curve.keys.RemoveAt(index);
                }
                else
                {
                    int index = sel.channel.quat.keys.FindIndex(k => Mathf.Abs(k.t - sel.t) <= FilmCurve.TimeEpsilon);
                    if (index < 0) continue;
                    lifted.Add((sel, default, sel.channel.quat.keys[index]));
                    sel.channel.quat.keys.RemoveAt(index);
                }
            }
            selectedKeys.Clear();
            foreach (var (sel, key, quat) in lifted)
            {
                var moved = sel;
                moved.t = Mathf.Max(0f, sel.originalT + dt);
                if (sel.channel.curve != null)
                {
                    var k = key;
                    k.t = moved.t;
                    k.v = sel.originalV + dv;
                    moved.v = k.v;
                    InsertKey(sel.channel.curve.keys, k);
                }
                else
                {
                    var q = quat;
                    q.t = moved.t;
                    var keys = sel.channel.quat.keys;
                    keys.RemoveAll(x => Mathf.Abs(x.t - q.t) <= FilmCurve.TimeEpsilon);
                    int at = keys.FindIndex(x => x.t > q.t);
                    if (at < 0) keys.Add(q); else keys.Insert(at, q);
                    for (int i = 1; i < keys.Count; i++)
                    {
                        var aligned = keys[i];
                        aligned.q = FilmQuatCurve.Align(keys[i - 1].q, aligned.q);
                        keys[i] = aligned;
                    }
                }
                selectedKeys.Add(moved);
            }
        }

        private static void InsertKey(List<FilmKey> keys, FilmKey key)
        {
            keys.RemoveAll(x => Mathf.Abs(x.t - key.t) <= FilmCurve.TimeEpsilon);
            int at = keys.FindIndex(x => x.t > key.t);
            if (at < 0) keys.Add(key); else keys.Insert(at, key);
        }

        private void SetInterpolation(FilmInterp interp)
        {
            C.RecordUndo("Interpolation");
            if (selectedKeys.Count > 0)
            {
                foreach (var sel in selectedKeys)
                {
                    if (sel.channel.curve != null)
                    {
                        int index = sel.channel.curve.IndexOfKey(sel.t);
                        if (index >= 0) sel.channel.curve.SetInterpolation(index, interp);
                    }
                    else
                    {
                        var keys = sel.channel.quat.keys;
                        int index = keys.FindIndex(k => Mathf.Abs(k.t - sel.t) <= FilmCurve.TimeEpsilon);
                        if (index >= 0) { var k = keys[index]; k.interp = interp; keys[index] = k; }
                    }
                }
                return;
            }
            foreach (var ch in channels)
            {
                if (!ch.visible) continue;
                if (ch.curve != null) ch.curve.SetAllInterpolation(interp);
                else for (int i = 0; i < ch.quat.keys.Count; i++) { var k = ch.quat.keys[i]; k.interp = interp; ch.quat.keys[i] = k; }
            }
        }

        private void ApplyToSelectedRange(string label, Action<FilmCurve, float, float> action)
        {
            float from = View.viewStart, to = View.viewEnd;
            if (selectedKeys.Count > 1)
            {
                from = float.MaxValue; to = float.MinValue;
                foreach (var k in selectedKeys) { from = Mathf.Min(from, k.t); to = Mathf.Max(to, k.t); }
            }
            C.RecordUndo(label);
            foreach (var ch in channels)
                if (ch.visible && ch.curve != null) action(ch.curve, from, to);
            selectedKeys.Clear();
        }

        public bool DeleteSelectedKeys()
        {
            if (selectedKeys.Count == 0) return false;
            C.RecordUndo("Delete Keys");
            foreach (var sel in selectedKeys)
            {
                if (sel.channel.curve != null) sel.channel.curve.RemoveKey(sel.t);
                else sel.channel.quat.RemoveKey(sel.t);
            }
            selectedKeys.Clear();
            return true;
        }
    }

    public sealed class FilmViewportView
    {
        public enum Manipulation { None, Move, Rotate }
        public enum GizmoMode { Move, Rotate }

        private enum Axis { Free, X, Y, Z }

        private readonly FilmEditorUI ui;
        private FilmmakerController C => ui.controller;
        private FilmProject P => ui.controller.Project;
        private float T => ui.controller.Playhead;

        public bool safeFrame;
        public bool showBones = true;
        public bool showPaths = true;
        public Rect Frame { get; private set; }

        private bool flying;
        private bool panning;
        private Manipulation manipulation;
        private Axis axis;
        private bool localAxis;
        private Vector2 manipulationMouse;
        private Vector3 startWorldPos;
        private Quaternion startWorldRot;
        private Vector3 startValuePos;
        private Quaternion startValueRot;
        private Quaternion startParentRot = Quaternion.identity;
        private Vector3 startParentPos;
        private Vector3 startParentScale = Vector3.one;
        private float startDepth;
        private string numericInput = "";
        private readonly List<Vector2> points = new List<Vector2>();

        public GizmoMode gizmoMode = GizmoMode.Move;
        public bool gizmoLocal;
        private bool gizmoDrag;
        private int gizmoHover = -1;
        private const float GizmoPixels = 90f;
        private static readonly Color[] AxisColors = { new Color(1f, 0.25f, 0.25f), new Color(0.35f, 1f, 0.3f), new Color(0.3f, 0.55f, 1f) };

        private const float HeaderHeight = 22f;
        private const float TransportHeight = 26f;

        public FilmViewportView(FilmEditorUI ui)
        {
            this.ui = ui;
        }

        public bool IsManipulating => manipulation != Manipulation.None;
        public bool IsFlying => flying;

        public static Rect FitAspect(Rect area, float aspect)
        {
            if (area.width <= 1f || area.height <= 1f) return area;
            float w = area.width, h = w / Mathf.Max(0.01f, aspect);
            if (h > area.height) { h = area.height; w = h * aspect; }
            return new Rect(Mathf.Round(area.x + (area.width - w) * 0.5f), Mathf.Round(area.y + (area.height - h) * 0.5f), Mathf.Round(w), Mathf.Round(h));
        }

        public static Rect ToNormalizedViewport(Rect guiRect, float screenWidth, float screenHeight)
        {
            if (screenWidth <= 0f || screenHeight <= 0f) return new Rect(0, 0, 1, 1);
            return new Rect(guiRect.x / screenWidth, (screenHeight - guiRect.yMax) / screenHeight, guiRect.width / screenWidth, guiRect.height / screenHeight);
        }

        public void Draw(Rect rect, bool fullscreen)
        {
            var e = Event.current;
            Rect pictureArea;
            if (fullscreen) pictureArea = rect;
            else
            {
                DrawHeader(new Rect(rect.x, rect.y, rect.width, HeaderHeight));
                DrawTransport(new Rect(rect.x, rect.yMax - TransportHeight, rect.width, TransportHeight));
                pictureArea = new Rect(rect.x, rect.y + HeaderHeight, rect.width, rect.height - HeaderHeight - TransportHeight);
            }
            float aspect = P.render.width / (float)Mathf.Max(1, P.render.height);
            var frame = FitAspect(pictureArea, aspect);
            Frame = frame;
            FillOutside(pictureArea, frame, Color.black);
            if (e.type == EventType.Repaint || e.type == EventType.Layout)
            {
                var guiMin = GUIUtility.GUIToScreenPoint(frame.min);
                C.Scene.SetViewport(ToNormalizedViewport(new Rect(guiMin, frame.size), Screen.width, Screen.height));
            }

            FilmOverlay.DrawGUI(P, T, frame);
            if (C.ShowGizmos && !fullscreen) DrawGizmos(frame);
            if (safeFrame) DrawSafeFrame(frame);
            DrawInfo(frame);
            HandleInput(e, frame);
        }

        private static void FillOutside(Rect area, Rect hole, Color color)
        {
            if (hole.yMin > area.yMin) FilmGui.Fill(new Rect(area.x, area.y, area.width, hole.yMin - area.yMin), color);
            if (hole.yMax < area.yMax) FilmGui.Fill(new Rect(area.x, hole.yMax, area.width, area.yMax - hole.yMax), color);
            if (hole.xMin > area.xMin) FilmGui.Fill(new Rect(area.x, hole.y, hole.xMin - area.xMin, hole.height), color);
            if (hole.xMax < area.xMax) FilmGui.Fill(new Rect(hole.xMax, hole.y, area.xMax - hole.xMax, hole.height), color);
        }

        private void DrawHeader(Rect r)
        {
            FilmGui.Fill(r, FilmGui.Header);
            GUILayout.BeginArea(new Rect(r.x + 4, r.y + 1, r.width - 8, r.height));
            GUILayout.BeginHorizontal();
            if (GUILayout.Toggle(C.ViewMode == FilmViewMode.Scene, "Scene camera (1)", FilmGui.Toolbar)) C.ViewMode = FilmViewMode.Scene;
            if (GUILayout.Toggle(C.ViewMode == FilmViewMode.Work, "Work camera (2)", FilmGui.Toolbar)) C.ViewMode = FilmViewMode.Work;
            foreach (var cam in P.cameras)
            {
                bool on = C.ViewMode == FilmViewMode.Camera && C.ViewCameraId == cam.id;
                if (GUILayout.Toggle(on, cam.name, FilmGui.Toolbar) && !on)
                {
                    C.ViewMode = FilmViewMode.Camera;
                    C.ViewCameraId = cam.id;
                }
            }
            GUILayout.FlexibleSpace();
            var shot = P.ShotAt(T);
            string viewing = DescribeView();
            GUILayout.Label($"{viewing}{(shot != null ? "   shot: " + shot.name : "")}", FilmGui.Small);
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        private string DescribeView()
        {
            var pose = C.Scene.LastPose;
            string name = pose.data != null ? pose.data.name : "work camera";
            return $"{name} · {pose.fov:0}°";
        }

        private void DrawTransport(Rect r)
        {
            FilmGui.Fill(r, FilmGui.Header);
            GUILayout.BeginArea(new Rect(r.x + 4, r.y + 2, r.width - 8, r.height - 2));
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("|<", FilmGui.Toolbar, GUILayout.Width(30))) C.Seek(0f);
            if (GUILayout.Button("<|", FilmGui.Toolbar, GUILayout.Width(30))) C.StepFrames(-1);
            if (GUILayout.Button(C.Playing ? "||" : "►", FilmGui.Toolbar, GUILayout.Width(40))) C.SetPlaying(!C.Playing);
            if (GUILayout.Button("|>", FilmGui.Toolbar, GUILayout.Width(30))) C.StepFrames(1);
            if (GUILayout.Button(">|", FilmGui.Toolbar, GUILayout.Width(30))) C.Seek(P.duration);
            C.Loop = GUILayout.Toggle(C.Loop, " Loop", FilmGui.Label, GUILayout.Width(52));
            GUILayout.Label("Rate", FilmGui.Small);
            foreach (float rate in new[] { 0.25f, 0.5f, 1f, 2f })
                if (GUILayout.Toggle(Mathf.Approximately(C.PlaybackRate, rate), rate.ToString("0.##", CultureInfo.InvariantCulture) + "x", FilmGui.Toolbar)) C.PlaybackRate = rate;
            GUILayout.Space(10);
            float fps = Mathf.Max(1f, P.render.fps);
            GUILayout.Label($"{FilmGui.Time(T, fps)}  frame {Mathf.RoundToInt(T * fps)}", FilmGui.Label);
            GUILayout.FlexibleSpace();
            var previous = GUI.color;
            if (ui.autoKey) GUI.color = new Color(1f, 0.55f, 0.5f);
            ui.autoKey = GUILayout.Toggle(ui.autoKey, " Auto-Key", FilmGui.Label, GUILayout.Width(80));
            GUI.color = previous;
            if (GUILayout.Toggle(gizmoMode == GizmoMode.Move, "Move (W)", FilmGui.Toolbar)) gizmoMode = GizmoMode.Move;
            if (GUILayout.Toggle(gizmoMode == GizmoMode.Rotate, "Rotate (E)", FilmGui.Toolbar)) gizmoMode = GizmoMode.Rotate;
            if (GUILayout.Button(gizmoLocal ? "Local" : "World", FilmGui.Toolbar, GUILayout.Width(46))) gizmoLocal = !gizmoLocal;
            GUILayout.Space(6);
            C.ShowGizmos = GUILayout.Toggle(C.ShowGizmos, " Gizmos", FilmGui.Label, GUILayout.Width(70));
            showBones = GUILayout.Toggle(showBones, " Bones", FilmGui.Label, GUILayout.Width(62));
            showPaths = GUILayout.Toggle(showPaths, " Paths", FilmGui.Label, GUILayout.Width(60));
            safeFrame = GUILayout.Toggle(safeFrame, " Safe", FilmGui.Label, GUILayout.Width(52));
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        private void DrawInfo(Rect frame)
        {
            if (manipulation != Manipulation.None)
            {
                string axisText = axis == Axis.Free ? "free (press X, Y or Z to lock" + (manipulation == Manipulation.Move ? "" : "") + ")" : axis + (localAxis ? " local" : " world");
                string text = $"{manipulation}: {axisText}{(numericInput.Length > 0 ? "  value " + numericInput : "")}   Click/Enter to confirm, Right-click/Esc to cancel";
                GUI.Label(new Rect(frame.x + 8, frame.yMax - 22, frame.width - 16, 20), text, FilmGui.Label);
            }
            else if (flying)
            {
                GUI.Label(new Rect(frame.x + 8, frame.yMax - 22, frame.width - 16, 20),
                    $"Flying · WASD move · Q/E down/up · Shift fast · wheel speed ({P.view.workCameraSpeed:0.#} m/s)", FilmGui.Label);
            }
            if (C.Recorder != null && C.Mode == FilmMode.Recording) return;
            DrawHint(frame);
        }

        public bool hintDismissed;
        private float hintShownAt = -1f;
        public const float HintSeconds = 8f;

        public bool HintVisible => !hintDismissed && hintShownAt >= 0f && Time.unscaledTime - hintShownAt < HintSeconds;

        private void DrawHint(Rect frame)
        {
            bool empty = P.clips.Count == 0 && P.puppets.Count == 0 && P.cameras.Count == 0 && P.lights.Count == 0;
            if (hintDismissed || !empty || C.Mode != FilmMode.Editor)
            {
                if (!empty) hintDismissed = true;
                return;
            }
            if (hintShownAt < 0f) hintShownAt = Time.unscaledTime;
            float age = Time.unscaledTime - hintShownAt;
            if (age >= HintSeconds) { hintDismissed = true; return; }
            var previous = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01((HintSeconds - age) / 1.5f));
            GUI.Label(new Rect(frame.x, frame.center.y - 30, frame.width, 60),
                "Create > Player or NPC to animate, or record a take with Ctrl+R.\nRight mouse + WASD flies the camera. Click anywhere to hide this.", FilmGui.Centered);
            GUI.color = previous;
        }

        private static void DrawSafeFrame(Rect frame)
        {
            var color = new Color(1f, 1f, 1f, 0.35f);
            FilmGui.Frame(Inset(frame, 0.05f), color);
            FilmGui.Frame(Inset(frame, 0.1f), new Color(1f, 1f, 1f, 0.2f));
            for (int i = 1; i < 3; i++)
            {
                FilmGui.Fill(new Rect(frame.x + frame.width * i / 3f, frame.y, 1, frame.height), new Color(1f, 1f, 1f, 0.12f));
                FilmGui.Fill(new Rect(frame.x, frame.y + frame.height * i / 3f, frame.width, 1), new Color(1f, 1f, 1f, 0.12f));
            }
        }

        private static Rect Inset(Rect r, float fraction) =>
            new Rect(r.x + r.width * fraction, r.y + r.height * fraction, r.width * (1f - 2f * fraction), r.height * (1f - 2f * fraction));

        public bool Project(Vector3 world, out Vector2 gui)
        {
            gui = default;
            var cam = C.Scene.Camera;
            if (cam == null) return false;
            var view = cam.worldToCameraMatrix.MultiplyPoint(world);
            if (view.z > -cam.nearClipPlane) return false;
            gui = ViewToGui(cam, view);
            return true;
        }

        private Vector2 ViewToGui(Camera cam, Vector3 view)
        {
            var clip = cam.projectionMatrix * new Vector4(view.x, view.y, view.z, 1f);
            float w = Mathf.Abs(clip.w) < 1e-6f ? 1e-6f : clip.w;
            float nx = clip.x / w * 0.5f + 0.5f, ny = clip.y / w * 0.5f + 0.5f;
            return new Vector2(Frame.x + nx * Frame.width, Frame.yMax - ny * Frame.height);
        }

        private void Line3(Vector3 a, Vector3 b, Color color)
        {
            var cam = C.Scene.Camera;
            if (cam == null) return;
            var va = cam.worldToCameraMatrix.MultiplyPoint(a);
            var vb = cam.worldToCameraMatrix.MultiplyPoint(b);
            float near = -cam.nearClipPlane - 1e-3f;
            if (va.z > near && vb.z > near) return;
            if (va.z > near) va = Vector3.Lerp(va, vb, (va.z - near) / (va.z - vb.z));
            else if (vb.z > near) vb = Vector3.Lerp(vb, va, (vb.z - near) / (vb.z - va.z));
            FilmGL.Line(ViewToGui(cam, va), ViewToGui(cam, vb), color);
        }

        private void DrawGizmos(Rect frame)
        {
            if (Event.current.type != EventType.Repaint) return;
            var viewing = C.Scene.LastPose.data;
            if (!FilmGL.Begin(frame, 1)) return;
            foreach (var cam in P.cameras)
            {
                if (cam == viewing) continue;
                var pose = C.Scene.Evaluate(P, cam, T);
                bool selected = ui.selection.Is(FilmSelectionKind.Camera, cam.id);
                DrawFrustum(pose, selected ? Color.white : cam.gizmoColor);
                if (showPaths && (selected || cam.position.IsAnimated && cam.attach.IsSet == false)) DrawPath(cam.position, selected ? cam.gizmoColor : cam.gizmoColor * 0.6f);
            }
            foreach (var light in P.lights)
            {
                var pos = LightWorldPos(light, out var rot);
                bool selected = ui.selection.Is(FilmSelectionKind.Light, light.id);
                var color = light.color.Evaluate(T);
                color.a = 1f;
                if (selected) color = Color.white;
                if (Project(pos, out var p))
                {
                    FilmGL.Circle(p, 7f, color, 12);
                    FilmGL.Cross(p, 4f, color);
                }
                if (light.type != LightType.Point) Line3(pos, pos + rot * Vector3.forward * (light.type == LightType.Spot ? Mathf.Min(2f, light.range.Evaluate(T)) : 1.5f), color);
                if (light.type == LightType.Spot && selected)
                {
                    float range = Mathf.Min(light.range.Evaluate(T), 4f);
                    float radius = Mathf.Tan(light.spotAngle.Evaluate(T) * 0.5f * Mathf.Deg2Rad) * range;
                    var tip = pos + rot * Vector3.forward * range;
                    for (int i = 0; i < 4; i++)
                    {
                        float a = i * Mathf.PI * 0.5f;
                        Line3(pos, tip + rot * new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * radius, color * 0.8f);
                    }
                }
                if (showPaths && selected) DrawPath(light.position, color * 0.7f);
            }
            foreach (var puppet in C.Playback.AllPuppets())
            {
                if (puppet == null || !puppet.visible || puppet.nodes == null || puppet.nodes.Length == 0 || puppet.nodes[0] == null) continue;
                bool owner = OwnsSelection(puppet);
                var color = owner ? new Color(0.4f, 0.85f, 1f) : new Color(0.4f, 0.85f, 1f, 0.35f);
                if (Project(puppet.nodes[0].position, out var root)) FilmGL.Box(new Rect(root.x - 4, root.y - 4, 8, 8), color);
                if (!owner || !showBones) continue;
                for (int i = 1; i < puppet.nodes.Length; i++)
                {
                    var node = puppet.nodes[i];
                    if (puppet.isBone != null && (i >= puppet.isBone.Length || !puppet.isBone[i])) continue;
                    if (node == null || !node.gameObject.activeInHierarchy) continue;
                    var parent = node.parent;
                    if (parent == null || parent == puppet.root.transform.parent) continue;
                    bool nodeSelected = ui.selection.kind == FilmSelectionKind.Node && ui.selection.node == i;
                    bool animated = P.FindBone(puppet.ownerId, puppet.track?.id ?? -1, i) != null;
                    Line3(parent.position, node.position, nodeSelected ? Color.white : animated ? FilmGui.KeyColor : new Color(0.5f, 0.9f, 1f, 0.6f));
                    if (Project(node.position, out var p) && (nodeSelected || animated)) FilmGL.Circle(p, nodeSelected ? 5f : 3f, nodeSelected ? Color.white : FilmGui.KeyColor, 8);
                }
            }
            if (manipulation != Manipulation.None && axis != Axis.Free && !gizmoDrag) DrawAxisLine();
            DrawTransformGizmo();
            FilmGL.End();
        }

        private void DrawFrustum(FilmCameraPose pose, Color color)
        {
            float aspect = P.render.width / (float)Mathf.Max(1, P.render.height);
            float d = 0.6f;
            float h = Mathf.Tan(pose.fov * 0.5f * Mathf.Deg2Rad) * d, w = h * aspect;
            var o = pose.position;
            var r = pose.rotation;
            var c0 = o + r * new Vector3(-w, -h, d);
            var c1 = o + r * new Vector3(w, -h, d);
            var c2 = o + r * new Vector3(w, h, d);
            var c3 = o + r * new Vector3(-w, h, d);
            Line3(o, c0, color); Line3(o, c1, color); Line3(o, c2, color); Line3(o, c3, color);
            Line3(c0, c1, color); Line3(c1, c2, color); Line3(c2, c3, color); Line3(c3, c0, color);
            Line3(c3 + (c2 - c3) * 0.35f, o + r * new Vector3(0f, h * 1.4f, d), color);
            Line3(c3 + (c2 - c3) * 0.65f, o + r * new Vector3(0f, h * 1.4f, d), color);
        }

        private void DrawPath(FilmVec3Curve curve, Color color)
        {
            if (!curve.IsAnimated) return;
            float from = float.MaxValue, to = float.MinValue;
            foreach (var ch in curve.Channels())
                foreach (var k in ch.keys) { from = Mathf.Min(from, k.t); to = Mathf.Max(to, k.t); }
            if (to <= from) return;
            int samples = Mathf.Clamp(Mathf.CeilToInt((to - from) * 20f), 8, 400);
            var previous = curve.Evaluate(from);
            for (int i = 1; i <= samples; i++)
            {
                var next = curve.Evaluate(Mathf.Lerp(from, to, i / (float)samples));
                Line3(previous, next, color);
                previous = next;
            }
            foreach (var k in curve.x.keys)
                if (Project(curve.Evaluate(k.t), out var p)) FilmGL.Box(new Rect(p.x - 2, p.y - 2, 4, 4), FilmGui.KeyColor);
        }

        private void DrawAxisLine()
        {
            var dir = AxisDirection();
            Color color = axis == Axis.X ? new Color(1f, 0.3f, 0.3f) : axis == Axis.Y ? new Color(0.3f, 1f, 0.3f) : new Color(0.3f, 0.5f, 1f);
            Line3(startWorldPos - dir * 500f, startWorldPos + dir * 500f, color);
        }

        private bool OwnsSelection(FilmPuppet puppet)
        {
            var s = ui.selection;
            if (s.id != puppet.ownerId) return false;
            if (s.kind == FilmSelectionKind.Puppet) return true;
            if (s.kind == FilmSelectionKind.Track || s.kind == FilmSelectionKind.Node) return P.FindPuppet(s.id) != null || puppet.track != null && puppet.track.id == s.track;
            return false;
        }

        private Vector3 LightWorldPos(FilmLightData light, out Quaternion rot)
        {
            var pos = light.position.Evaluate(T);
            rot = light.rotation.Evaluate(T);
            if (light.attach.IsSet && C.Playback.TryGetAttachment(P, light.attach, T, out var ap, out var ar))
            {
                pos = ap + (light.attach.followRotation ? ar * pos : pos);
                if (light.attach.followRotation) rot = ar * rot;
            }
            return pos;
        }

        private void HandleInput(Event e, Rect frame)
        {
            if (manipulation != Manipulation.None)
            {
                HandleManipulationInput(e, frame);
                return;
            }
            bool inside = frame.Contains(e.mousePosition);
            if (inside && (e.type == EventType.MouseDown || e.type == EventType.ScrollWheel)) hintDismissed = true;
            switch (e.type)
            {
                case EventType.MouseDown when inside && e.button == 1:
                    BeginFlying();
                    e.Use();
                    break;
                case EventType.MouseDown when inside && e.button == 2:
                    panning = true;
                    EnsureWorkView();
                    e.Use();
                    break;
                case EventType.MouseDown when inside && e.button == 0:
                    GUIUtility.keyboardControl = 0;
                    if (C.ShowGizmos && HitGizmo(e.mousePosition, out int handle)) BeginGizmoDrag(handle, e.mousePosition);
                    else Pick(e.mousePosition, e.shift);
                    e.Use();
                    break;
                case EventType.MouseMove when inside:
                    gizmoHover = C.ShowGizmos && HitGizmo(e.mousePosition, out int hover) ? hover : -1;
                    break;
                case EventType.MouseDrag when flying:
                    Look(e.delta);
                    e.Use();
                    break;
                case EventType.MouseDrag when panning:
                {
                    var view = P.view;
                    var rot = Quaternion.Euler(view.workCameraEuler);
                    float scale = 0.01f * Mathf.Max(0.5f, view.workCameraSpeed * 0.5f);
                    view.workCameraPosition += rot * new Vector3(-e.delta.x * scale, e.delta.y * scale, 0f);
                    e.Use();
                    break;
                }
                case EventType.MouseUp when flying && e.button == 1:
                    flying = false;
                    e.Use();
                    break;
                case EventType.MouseUp when panning && e.button == 2:
                    panning = false;
                    e.Use();
                    break;
                case EventType.ScrollWheel when inside:
                    if (flying)
                    {
                        P.view.workCameraSpeed = Mathf.Clamp(P.view.workCameraSpeed * (e.delta.y < 0 ? 1.2f : 1f / 1.2f), 0.1f, 200f);
                    }
                    else if (C.ViewMode == FilmViewMode.Camera && P.FindCamera(C.ViewCameraId) is FilmCameraData cam && e.alt)
                    {
                        float fov = Mathf.Clamp(cam.fov.Evaluate(T) * (e.delta.y > 0 ? 1.05f : 1f / 1.05f), 5f, 140f);
                        C.RecordUndo("Camera FOV");
                        if (cam.fov.IsAnimated || ui.autoKey && cam.position.IsAnimated) cam.fov.SetKey(T, fov); else cam.fov.defaultValue = fov;
                    }
                    else
                    {
                        EnsureWorkView();
                        var view = P.view;
                        view.workCameraPosition += Quaternion.Euler(view.workCameraEuler) * Vector3.forward * (-e.delta.y * 0.15f * Mathf.Max(0.5f, view.workCameraSpeed * 0.4f));
                    }
                    e.Use();
                    break;
            }
            if (e.rawType == EventType.MouseUp)
            {
                if (e.button == 1) flying = false;
                if (e.button == 2) panning = false;
            }
        }

        private void EnsureWorkView()
        {
            if (C.ViewMode != FilmViewMode.Scene) return;
            var pose = C.Scene.LastPose;
            if (pose.data != null)
            {
                P.view.workCameraPosition = pose.position;
                var euler = pose.rotation.eulerAngles;
                P.view.workCameraEuler = new Vector3(euler.x, euler.y, 0f);
                P.view.workCameraFov = pose.fov;
            }
            C.ViewMode = FilmViewMode.Work;
        }

        private void BeginFlying()
        {
            flying = true;
            GUIUtility.keyboardControl = 0;
            if (C.ViewMode == FilmViewMode.Camera && P.FindCamera(C.ViewCameraId) != null)
            {
                C.RecordUndo("Pilot Camera");
                return;
            }
            EnsureWorkView();
        }

        private void Look(Vector2 delta)
        {
            const float sensitivity = 0.25f;
            var piloted = PilotedCamera();
            if (piloted != null)
            {
                var euler = BaseRotation(piloted).eulerAngles;
                float pitch = Mathf.Clamp(Wrap(euler.x) + delta.y * sensitivity, -89f, 89f);
                float yaw = euler.y + delta.x * sensitivity;
                SetPilotPose(piloted, C.Scene.LastPose.position, Quaternion.Euler(pitch, yaw, euler.z));
                return;
            }
            var view = P.view;
            view.workCameraEuler = new Vector3(Mathf.Clamp(Wrap(view.workCameraEuler.x) + delta.y * sensitivity, -89f, 89f), view.workCameraEuler.y + delta.x * sensitivity, 0f);
        }

        private FilmCameraData PilotedCamera() => C.ViewMode == FilmViewMode.Camera ? P.FindCamera(C.ViewCameraId) : null;

        private Quaternion BaseRotation(FilmCameraData cam)
        {
            var rot = cam.rotation.Evaluate(T);
            if (cam.attach.IsSet && cam.attach.followRotation && C.Playback.TryGetAttachment(P, cam.attach, T, out _, out var ar)) rot = ar * rot;
            return rot;
        }

        private void SetPilotPose(FilmCameraData cam, Vector3 worldPos, Quaternion worldRot)
        {
            var pos = worldPos;
            var rot = worldRot;
            if (cam.attach.IsSet && C.Playback.TryGetAttachment(P, cam.attach, T, out var ap, out var ar))
            {
                if (cam.attach.followRotation)
                {
                    var inverse = Quaternion.Inverse(ar);
                    pos = inverse * (worldPos - ap);
                    rot = inverse * worldRot;
                }
                else pos = worldPos - ap;
            }
            if (cam.lookAt.IsSet) rot = cam.rotation.Evaluate(T);
            bool key = cam.position.IsAnimated || cam.rotation.IsAnimated;
            if (key) { cam.position.SetKey(T, pos); cam.rotation.SetKey(T, rot); }
            else { cam.position.Default = pos; cam.rotation.defaultValue = rot; }
        }

        private static float Wrap(float degrees)
        {
            degrees %= 360f;
            if (degrees > 180f) degrees -= 360f;
            if (degrees < -180f) degrees += 360f;
            return degrees;
        }

        public void Tick(float dt)
        {
            if (!flying || ui.TextFocused) return;
            var held = ui.held;
            var move = Vector3.zero;
            if (held.Contains(KeyCode.W)) move.z += 1f;
            if (held.Contains(KeyCode.S)) move.z -= 1f;
            if (held.Contains(KeyCode.D)) move.x += 1f;
            if (held.Contains(KeyCode.A)) move.x -= 1f;
            if (held.Contains(KeyCode.E) || held.Contains(KeyCode.Space)) move.y += 1f;
            if (held.Contains(KeyCode.Q) || held.Contains(KeyCode.LeftControl)) move.y -= 1f;
            if (move == Vector3.zero) return;
            float speed = P.view.workCameraSpeed * (held.Contains(KeyCode.LeftShift) || held.Contains(KeyCode.RightShift) ? 4f : 1f);
            dt = Mathf.Min(dt, 0.1f);
            var piloted = PilotedCamera();
            if (piloted != null)
            {
                var pose = C.Scene.LastPose;
                var baseRot = BaseRotation(piloted);
                var step = pose.rotation * new Vector3(move.x, 0f, move.z) + Vector3.up * move.y;
                SetPilotPose(piloted, pose.position + step * speed * dt, baseRot);
                return;
            }
            var view = P.view;
            var rot = Quaternion.Euler(view.workCameraEuler);
            view.workCameraPosition += (rot * new Vector3(move.x, 0f, move.z) + Vector3.up * move.y) * speed * dt;
        }

        private void Pick(Vector2 mouse, bool additiveHint)
        {
            float best = 14f * 14f;
            FilmSelection? hit = null;
            void Consider(Vector3 world, FilmSelection selection, float bias = 0f)
            {
                if (!Project(world, out var p)) return;
                float d = (p - mouse).sqrMagnitude + bias;
                if (d < best) { best = d; hit = selection; }
            }

            var viewing = C.Scene.LastPose.data;
            foreach (var cam in P.cameras)
            {
                if (cam == viewing) continue;
                var pose = C.Scene.Evaluate(P, cam, T);
                Consider(pose.position + pose.rotation * Vector3.forward * 0.3f, FilmSelection.Of(FilmSelectionKind.Camera, cam.id));
            }
            foreach (var light in P.lights) Consider(LightWorldPos(light, out _), FilmSelection.Of(FilmSelectionKind.Light, light.id));
            foreach (var puppet in C.Playback.AllPuppets())
            {
                if (puppet == null || !puppet.visible || puppet.nodes == null || puppet.nodes.Length == 0 || puppet.nodes[0] == null) continue;
                bool isSet = P.FindPuppet(puppet.ownerId) != null;
                int trackId = puppet.track?.id ?? -1;
                var rootSelection = isSet ? FilmSelection.Of(FilmSelectionKind.Puppet, puppet.ownerId) : FilmSelection.Of(FilmSelectionKind.Track, puppet.ownerId, trackId);
                Consider(puppet.nodes[0].position, rootSelection, 4f);
                if (!OwnsSelection(puppet) || !showBones) continue;
                for (int i = 1; i < puppet.nodes.Length; i++)
                {
                    if (puppet.isBone != null && (i >= puppet.isBone.Length || !puppet.isBone[i])) continue;
                    var node = puppet.nodes[i];
                    if (node == null || !node.gameObject.activeInHierarchy) continue;
                    Consider(node.position, FilmSelection.Of(FilmSelectionKind.Node, puppet.ownerId, isSet ? -1 : trackId, i));
                }
            }
            if (hit.HasValue)
            {
                ui.Select(hit.Value);
                return;
            }
            var ray = MouseRay(mouse);
            float nearest = float.MaxValue;
            foreach (var puppet in C.Playback.AllPuppets())
            {
                if (puppet == null || !puppet.visible || puppet.renderers == null) continue;
                foreach (var renderer in puppet.renderers)
                {
                    if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy) continue;
                    if (!renderer.bounds.IntersectRay(ray, out float distance) || distance >= nearest) continue;
                    nearest = distance;
                    bool isSet = P.FindPuppet(puppet.ownerId) != null;
                    hit = isSet ? FilmSelection.Of(FilmSelectionKind.Puppet, puppet.ownerId) : FilmSelection.Of(FilmSelectionKind.Track, puppet.ownerId, puppet.track?.id ?? -1);
                }
            }
            if (hit.HasValue) ui.Select(hit.Value);
            else if (!additiveHint) ui.Select(default);
        }

        private Ray MouseRay(Vector2 mouse)
        {
            var cam = C.Scene.Camera;
            var pose = C.Scene.LastPose;
            float nx = (mouse.x - Frame.x) / Mathf.Max(1f, Frame.width) * 2f - 1f;
            float ny = (Frame.yMax - mouse.y) / Mathf.Max(1f, Frame.height) * 2f - 1f;
            float aspect = Frame.width / Mathf.Max(1f, Frame.height);
            float tan = Mathf.Tan((cam != null ? cam.fieldOfView : pose.fov) * 0.5f * Mathf.Deg2Rad);
            var dir = new Vector3(nx * tan * aspect, ny * tan, 1f).normalized;
            var rot = cam != null ? cam.transform.rotation : pose.rotation;
            var origin = cam != null ? cam.transform.position : pose.position;
            return new Ray(origin, rot * dir);
        }

        public bool TryGetGizmoPose(out Vector3 pos, out Quaternion rot, out float scale)
        {
            scale = 1f;
            rot = Quaternion.identity;
            pos = default;
            var s = ui.selection;
            switch (s.kind)
            {
                case FilmSelectionKind.Camera:
                    if (P.FindCamera(s.id) == C.Scene.LastPose.data) return false;
                    break;
                case FilmSelectionKind.Light:
                case FilmSelectionKind.Puppet:
                case FilmSelectionKind.Node:
                    break;
                default:
                    return false;
            }
            if (manipulation != Manipulation.None) { pos = startWorldPos; rot = startWorldRot; }
            else if (!TryGetSelectionWorld(out pos, out rot, out _)) return false;
            if (s.kind == FilmSelectionKind.Puppet && manipulation == Manipulation.None)
            {
                var puppet = C.Playback.FindPuppet(s.id, -1);
                if (puppet != null && puppet.nodes.Length > 0 && puppet.nodes[0] != null) { pos = puppet.nodes[0].position; rot = puppet.nodes[0].rotation; }
            }
            var cam = C.Scene.Camera;
            if (cam == null) return false;
            float depth = Vector3.Dot(pos - cam.transform.position, cam.transform.forward);
            if (depth <= cam.nearClipPlane) return false;
            scale = 2f * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * depth / Mathf.Max(1f, Frame.height) * GizmoPixels;
            return true;
        }

        private Vector3 GizmoAxis(int index, Quaternion rot)
        {
            var dir = index == 0 ? Vector3.right : index == 1 ? Vector3.up : Vector3.forward;
            return gizmoLocal ? rot * dir : dir;
        }

        private void DrawTransformGizmo()
        {
            if (!TryGetGizmoPose(out var pos, out var rot, out float scale)) return;
            var cam = C.Scene.Camera;
            var toCam = (cam.transform.position - pos).normalized;
            int active = gizmoDrag ? (int)axis - 1 : gizmoHover;
            var mode = gizmoDrag ? (manipulation == Manipulation.Rotate ? GizmoMode.Rotate : GizmoMode.Move) : gizmoMode;
            if (mode == GizmoMode.Move)
            {
                for (int i = 0; i < 3; i++)
                {
                    var dir = GizmoAxis(i, rot);
                    var color = i == active ? Color.yellow : AxisColors[i];
                    if (Mathf.Abs(Vector3.Dot(dir, toCam)) > 0.985f) color.a = 0.25f;
                    var tip = pos + dir * scale;
                    ThickLine3(pos, tip, color);
                    if (Project(tip, out var t) && Project(pos + dir * scale * 0.8f, out var b))
                    {
                        var along = (t - b);
                        var side = new Vector2(-along.y, along.x) * 0.45f;
                        FilmGL.ThickLine(t, b + side, color, 2f);
                        FilmGL.ThickLine(t, b - side, color, 2f);
                    }
                }
                if (Project(pos, out var center))
                    FilmGL.Box(new Rect(center.x - 6, center.y - 6, 12, 12), active == 3 ? Color.yellow : new Color(1f, 1f, 1f, 0.8f));
            }
            else
            {
                for (int i = 0; i < 3; i++)
                {
                    var color = i == active ? Color.yellow : AxisColors[i];
                    RingPoints(pos, GizmoAxis(i, rot), scale, ringBuffer);
                    for (int k = 0; k < ringBuffer.Count; k++)
                    {
                        var a = ringBuffer[k];
                        var b = ringBuffer[(k + 1) % ringBuffer.Count];
                        bool front = Vector3.Dot(((a + b) * 0.5f - pos), toCam) >= -0.05f * scale;
                        var c = front ? color : new Color(color.r, color.g, color.b, 0.22f);
                        if (front) ThickLine3(a, b, c); else Line3(a, b, c);
                    }
                }
                RingPoints(pos, toCam, scale * 1.18f, ringBuffer);
                for (int k = 0; k < ringBuffer.Count; k++) Line3(ringBuffer[k], ringBuffer[(k + 1) % ringBuffer.Count], active == 3 ? Color.yellow : new Color(1f, 1f, 1f, 0.6f));
            }
        }

        private readonly List<Vector3> ringBuffer = new List<Vector3>();

        private static void RingPoints(Vector3 center, Vector3 normal, float radius, List<Vector3> into)
        {
            into.Clear();
            var u = Vector3.Cross(normal, Mathf.Abs(normal.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            var v = Vector3.Cross(normal, u);
            const int segments = 48;
            for (int k = 0; k < segments; k++)
            {
                float a = k * Mathf.PI * 2f / segments;
                into.Add(center + (u * Mathf.Cos(a) + v * Mathf.Sin(a)) * radius);
            }
        }

        private void ThickLine3(Vector3 a, Vector3 b, Color color)
        {
            var cam = C.Scene.Camera;
            if (cam == null) return;
            var va = cam.worldToCameraMatrix.MultiplyPoint(a);
            var vb = cam.worldToCameraMatrix.MultiplyPoint(b);
            float near = -cam.nearClipPlane - 1e-3f;
            if (va.z > near && vb.z > near) return;
            if (va.z > near) va = Vector3.Lerp(va, vb, (va.z - near) / (va.z - vb.z));
            else if (vb.z > near) vb = Vector3.Lerp(vb, va, (vb.z - near) / (vb.z - va.z));
            FilmGL.ThickLine(ViewToGui(cam, va), ViewToGui(cam, vb), color, 3f);
        }

        public bool HitGizmo(Vector2 mouse, out int handle)
        {
            handle = -1;
            if (!TryGetGizmoPose(out var pos, out var rot, out float scale)) return false;
            const float reach = 8f;
            float best = reach;
            if (gizmoMode == GizmoMode.Move)
            {
                if (Project(pos, out var center) && Mathf.Abs(mouse.x - center.x) <= 7f && Mathf.Abs(mouse.y - center.y) <= 7f) { handle = 3; return true; }
                for (int i = 0; i < 3; i++)
                {
                    if (!Project(pos, out var a) || !Project(pos + GizmoAxis(i, rot) * scale, out var b)) continue;
                    if ((b - a).sqrMagnitude < 16f) continue;
                    float d = DistanceToSegment(mouse, a, b);
                    if (d < best) { best = d; handle = i; }
                }
            }
            else
            {
                var toCam = (C.Scene.Camera.transform.position - pos).normalized;
                for (int i = 0; i < 4; i++)
                {
                    RingPoints(pos, i < 3 ? GizmoAxis(i, rot) : toCam, i < 3 ? scale : scale * 1.18f, ringBuffer);
                    for (int k = 0; k < ringBuffer.Count; k++)
                    {
                        var wa = ringBuffer[k];
                        var wb = ringBuffer[(k + 1) % ringBuffer.Count];
                        if (i < 3 && Vector3.Dot((wa + wb) * 0.5f - pos, toCam) < -0.05f * scale) continue;
                        if (!Project(wa, out var a) || !Project(wb, out var b)) continue;
                        float d = DistanceToSegment(mouse, a, b);
                        if (d < best) { best = d; handle = i; }
                    }
                }
            }
            return handle >= 0;
        }

        private static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            float t = ab.sqrMagnitude < 1e-6f ? 0f : Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return Vector2.Distance(p, a + ab * t);
        }

        private void BeginGizmoDrag(int handle, Vector2 mouse)
        {
            BeginManipulation(gizmoMode == GizmoMode.Move ? Manipulation.Move : Manipulation.Rotate);
            if (manipulation == Manipulation.None) return;
            gizmoDrag = true;
            manipulationMouse = mouse;
            axis = handle == 0 ? Axis.X : handle == 1 ? Axis.Y : handle == 2 ? Axis.Z : Axis.Free;
            localAxis = gizmoLocal && axis != Axis.Free;
        }

        public bool TryGetGizmoHandlePoint(int handle, out Vector2 point)
        {
            point = default;
            if (!TryGetGizmoPose(out var pos, out var rot, out float scale)) return false;
            if (handle == 3) return Project(pos, out point);
            var dir = GizmoAxis(handle, rot);
            if (gizmoMode == GizmoMode.Move) return Project(pos + dir * scale * 0.6f, out point);
            var toCam = (C.Scene.Camera.transform.position - pos).normalized;
            var onRing = Vector3.ProjectOnPlane(toCam + C.Scene.Camera.transform.right, dir);
            if (onRing.sqrMagnitude < 1e-6f) onRing = Vector3.Cross(dir, Vector3.up);
            return Project(pos + onRing.normalized * scale, out point);
        }

        public void FocusSelection()
        {
            if (!TryGetSelectionWorld(out var pos, out _, out float size)) return;
            EnsureWorkView();
            if (C.ViewMode == FilmViewMode.Camera) C.ViewMode = FilmViewMode.Work;
            var view = P.view;
            var rot = Quaternion.Euler(view.workCameraEuler);
            float distance = Mathf.Clamp(size * 2.5f, 1f, 50f);
            view.workCameraPosition = pos - rot * Vector3.forward * distance;
        }

        private bool TryGetSelectionWorld(out Vector3 pos, out Quaternion rot, out float size)
        {
            pos = default; rot = Quaternion.identity; size = 1f;
            var s = ui.selection;
            switch (s.kind)
            {
                case FilmSelectionKind.Camera:
                {
                    var cam = P.FindCamera(s.id);
                    if (cam == null) return false;
                    var pose = C.Scene.Evaluate(P, cam, T);
                    pos = pose.position; rot = BaseRotation(cam);
                    return true;
                }
                case FilmSelectionKind.Light:
                {
                    var light = P.FindLight(s.id);
                    if (light == null) return false;
                    pos = LightWorldPos(light, out rot);
                    return true;
                }
                case FilmSelectionKind.Puppet:
                case FilmSelectionKind.Track:
                case FilmSelectionKind.Node:
                case FilmSelectionKind.Clip:
                {
                    var puppet = s.kind == FilmSelectionKind.Clip ? FirstVisiblePuppet(s.id) : C.Playback.FindPuppet(s.id, s.track);
                    if (puppet == null || puppet.nodes == null || puppet.nodes.Length == 0) return false;
                    int index = s.kind == FilmSelectionKind.Node ? Mathf.Clamp(s.node, 0, puppet.nodes.Length - 1) : 0;
                    var node = puppet.nodes[index];
                    if (node == null) return false;
                    pos = node.position; rot = node.rotation;
                    if (s.kind != FilmSelectionKind.Node && puppet.renderers != null)
                    {
                        bool any = false;
                        var bounds = new Bounds(pos, Vector3.zero);
                        foreach (var r in puppet.renderers)
                        {
                            if (r == null || !r.enabled) continue;
                            if (!any) { bounds = r.bounds; any = true; } else bounds.Encapsulate(r.bounds);
                        }
                        if (any) { pos = bounds.center; size = bounds.extents.magnitude; }
                    }
                    else size = 0.4f;
                    return true;
                }
            }
            return false;
        }

        private FilmPuppet FirstVisiblePuppet(string clipId)
        {
            foreach (var puppet in C.Playback.AllPuppets())
                if (puppet != null && puppet.ownerId == clipId && puppet.visible) return puppet;
            return null;
        }

        public void BeginManipulation(Manipulation mode)
        {
            if (mode == Manipulation.None || manipulation != Manipulation.None) return;
            if (!TryGetSelectionWorld(out var pos, out var rot, out _)) { C.Message("Select a camera, light, animation set or bone to move it."); return; }
            if (ui.selection.kind == FilmSelectionKind.Track || ui.selection.kind == FilmSelectionKind.Clip)
            {
                C.Message("Recorded objects follow their recording. Select one of their bones (shown when selected) to offset it, or use an animation set.");
                return;
            }
            if (ui.selection.kind == FilmSelectionKind.Camera && P.FindCamera(ui.selection.id) == C.Scene.LastPose.data)
            {
                C.Message("You are looking through this camera: fly it with right mouse + WASD instead.");
                return;
            }
            C.RecordUndo(mode == Manipulation.Move ? "Move" : "Rotate");
            manipulation = mode;
            axis = Axis.Free;
            localAxis = false;
            numericInput = "";
            manipulationMouse = Event.current != null ? Event.current.mousePosition : Frame.center;
            startWorldPos = pos;
            startWorldRot = rot;
            var cam = C.Scene.Camera;
            startDepth = cam != null ? Mathf.Max(0.5f, Vector3.Dot(pos - cam.transform.position, cam.transform.forward)) : 3f;
            CaptureStartValues();
        }

        private void CaptureStartValues()
        {
            startParentRot = Quaternion.identity;
            startParentPos = Vector3.zero;
            startParentScale = Vector3.one;
            var s = ui.selection;
            switch (s.kind)
            {
                case FilmSelectionKind.Camera:
                {
                    var cam = P.FindCamera(s.id);
                    startValuePos = cam.position.Evaluate(T);
                    startValueRot = cam.rotation.Evaluate(T);
                    ParentFromAttachment(cam.attach);
                    break;
                }
                case FilmSelectionKind.Light:
                {
                    var light = P.FindLight(s.id);
                    startValuePos = light.position.Evaluate(T);
                    startValueRot = light.rotation.Evaluate(T);
                    ParentFromAttachment(light.attach);
                    break;
                }
                case FilmSelectionKind.Puppet:
                {
                    var puppet = P.FindPuppet(s.id);
                    startValuePos = puppet.rootPosition.Evaluate(T);
                    startValueRot = puppet.rootRotation.Evaluate(T);
                    break;
                }
                case FilmSelectionKind.Node:
                {
                    var bone = ui.GetOrCreateBone(s.id, s.track, s.node);
                    startValuePos = bone.position.Evaluate(T);
                    startValueRot = bone.rotation.Evaluate(T);
                    var puppet = C.Playback.FindPuppet(s.id, s.track);
                    var parent = puppet != null && s.node < puppet.nodes.Length && puppet.nodes[s.node] != null ? puppet.nodes[s.node].parent : null;
                    if (parent != null)
                    {
                        startParentRot = parent.rotation;
                        startParentPos = parent.position;
                        startParentScale = parent.lossyScale;
                    }
                    break;
                }
            }
        }

        private void ParentFromAttachment(FilmAttachment attach)
        {
            if (!attach.IsSet || !C.Playback.TryGetAttachment(P, attach, T, out var ap, out var ar)) return;
            startParentPos = ap;
            startParentRot = attach.followRotation ? ar : Quaternion.identity;
        }

        private Vector3 AxisDirection()
        {
            var basis = localAxis ? startWorldRot : Quaternion.identity;
            switch (axis)
            {
                case Axis.X: return basis * Vector3.right;
                case Axis.Y: return basis * Vector3.up;
                case Axis.Z: return basis * Vector3.forward;
            }
            return Vector3.zero;
        }

        private void HandleManipulationInput(Event e, Rect frame)
        {
            switch (e.type)
            {
                case EventType.KeyDown:
                    switch (e.keyCode)
                    {
                        case KeyCode.X: SetAxis(Axis.X); break;
                        case KeyCode.Y: SetAxis(Axis.Y); break;
                        case KeyCode.Z: SetAxis(Axis.Z); break;
                        case KeyCode.Return:
                        case KeyCode.KeypadEnter: Confirm(); break;
                        case KeyCode.Escape: Cancel(); break;
                        case KeyCode.Backspace:
                            if (numericInput.Length > 0) numericInput = numericInput.Substring(0, numericInput.Length - 1);
                            ApplyManipulation(e.mousePosition);
                            break;
                        default:
                            if (e.character != 0 && "0123456789.-".IndexOf(e.character) >= 0)
                            {
                                numericInput += e.character;
                                ApplyManipulation(e.mousePosition);
                            }
                            else if (e.keyCode == KeyCode.None) return;
                            break;
                    }
                    e.Use();
                    break;
                case EventType.MouseMove:
                case EventType.MouseDrag:
                    ApplyManipulation(e.mousePosition);
                    e.Use();
                    break;
                case EventType.MouseDown:
                    if (e.button == 0 && !gizmoDrag) Confirm(); else Cancel();
                    e.Use();
                    break;
                case EventType.MouseUp when gizmoDrag && e.button == 0:
                    ApplyManipulation(e.mousePosition);
                    Confirm();
                    e.Use();
                    break;
            }
        }

        private void SetAxis(Axis value)
        {
            if (axis == value) localAxis = !localAxis;
            else { axis = value; localAxis = false; }
            ApplyManipulation(Event.current.mousePosition);
        }

        private void Confirm()
        {
            manipulation = Manipulation.None;
            numericInput = "";
            if (!gizmoDrag) C.Message("Done.");
            gizmoDrag = false;
        }

        private void Cancel()
        {
            manipulation = Manipulation.None;
            numericInput = "";
            gizmoDrag = false;
            C.RevertToLastUndo();
        }

        private void ApplyManipulation(Vector2 mouse)
        {
            var cam = C.Scene.Camera;
            if (cam == null) return;
            bool typed = float.TryParse(numericInput, NumberStyles.Float, CultureInfo.InvariantCulture, out float typedValue);
            var worldPos = startWorldPos;
            var worldRot = startWorldRot;
            if (manipulation == Manipulation.Move)
            {
                float tan = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
                float metersPerPixel = 2f * tan * startDepth / Mathf.Max(1f, Frame.height);
                var delta = mouse - manipulationMouse;
                var move = cam.transform.right * delta.x * metersPerPixel - cam.transform.up * delta.y * metersPerPixel;
                if (axis != Axis.Free)
                {
                    var dir = AxisDirection();
                    if (typed) move = dir * typedValue;
                    else if (Project(startWorldPos, out var p0) && Project(startWorldPos + dir * 0.1f, out var p1) && (p1 - p0).sqrMagnitude > 0.25f)
                    {
                        var screenAxis = (p1 - p0) / 0.1f;
                        move = dir * (Vector2.Dot(delta, screenAxis) / screenAxis.sqrMagnitude);
                    }
                    else move = dir * Vector3.Dot(move, dir);
                }
                worldPos = startWorldPos + move;
            }
            else
            {
                Vector2 center = Project(startWorldPos, out var c) ? c : Frame.center;
                float a0 = Mathf.Atan2(manipulationMouse.y - center.y, manipulationMouse.x - center.x);
                float a1 = Mathf.Atan2(mouse.y - center.y, mouse.x - center.x);
                float angle = -Mathf.DeltaAngle(a0 * Mathf.Rad2Deg, a1 * Mathf.Rad2Deg);
                Vector3 rotationAxis = axis == Axis.Free ? cam.transform.forward : AxisDirection();
                if (axis != Axis.Free && Vector3.Dot(rotationAxis, cam.transform.forward) > 0f) angle = -angle;
                if (typed) angle = typedValue;
                worldRot = Quaternion.AngleAxis(angle, rotationAxis) * startWorldRot;
            }
            WriteSelection(worldPos, worldRot);
        }

        private void WriteSelection(Vector3 worldPos, Quaternion worldRot)
        {
            var s = ui.selection;
            var localPos = Quaternion.Inverse(startParentRot) * (worldPos - startParentPos);
            var localRot = Quaternion.Inverse(startParentRot) * worldRot;
            bool rotating = manipulation == Manipulation.Rotate;
            switch (s.kind)
            {
                case FilmSelectionKind.Camera:
                {
                    var cam = P.FindCamera(s.id);
                    if (cam == null) return;
                    if (rotating) Write(cam.rotation, localRot);
                    else Write(cam.position, localPos);
                    break;
                }
                case FilmSelectionKind.Light:
                {
                    var light = P.FindLight(s.id);
                    if (light == null) return;
                    if (rotating) Write(light.rotation, localRot); else Write(light.position, localPos);
                    break;
                }
                case FilmSelectionKind.Puppet:
                {
                    var puppet = P.FindPuppet(s.id);
                    if (puppet == null) return;
                    if (rotating) Write(puppet.rootRotation, worldRot); else Write(puppet.rootPosition, startValuePos + (worldPos - startWorldPos));
                    break;
                }
                case FilmSelectionKind.Node:
                {
                    var bone = P.FindBone(s.id, s.track, s.node);
                    if (bone == null) return;
                    var parentInverse = Quaternion.Inverse(startParentRot);
                    if (rotating)
                    {
                        var worldDelta = worldRot * Quaternion.Inverse(startWorldRot);
                        var newLocal = parentInverse * worldDelta * startWorldRot;
                        var oldLocal = parentInverse * startWorldRot;
                        if (bone.additive)
                        {
                            var recorded = oldLocal * Quaternion.Inverse(startValueRot);
                            Write(bone.rotation, Quaternion.Inverse(recorded) * newLocal);
                        }
                        else Write(bone.rotation, newLocal);
                    }
                    else
                    {
                        var deltaWorld = worldPos - startWorldPos;
                        var deltaLocal = parentInverse * deltaWorld;
                        deltaLocal = new Vector3(deltaLocal.x / Safe(startParentScale.x), deltaLocal.y / Safe(startParentScale.y), deltaLocal.z / Safe(startParentScale.z));
                        Write(bone.position, startValuePos + deltaLocal);
                    }
                    break;
                }
            }
            C.Evaluate();
        }

        private static float Safe(float v) => Mathf.Abs(v) < 1e-5f ? 1f : v;

        private void Write(FilmVec3Curve curve, Vector3 value)
        {
            if (curve.IsAnimated || ui.autoKey) curve.SetKey(T, value);
            else curve.Default = value;
        }

        private void Write(FilmQuatCurve curve, Quaternion value)
        {
            if (curve.IsAnimated || ui.autoKey) curve.SetKey(T, value);
            else curve.defaultValue = value;
        }
    }

    public sealed class FilmInspector
    {
        private readonly FilmEditorUI ui;
        private FilmmakerController C => ui.controller;
        private FilmProject P => ui.controller.Project;
        private float T => ui.controller.Playhead;

        public FilmInspector(FilmEditorUI ui)
        {
            this.ui = ui;
        }

        public void Draw(FilmSelection s)
        {
            switch (s.kind)
            {
                case FilmSelectionKind.None:
                    GUILayout.Label("Select something in the Animation Set Editor, the timeline or the viewport.", FilmGui.Small);
                    GUILayout.Space(8);
                    GUILayout.Label("Quick start", FilmGui.HeaderStyle);
                    if (GUILayout.Button("● Record a take (Ctrl+R)")) C.StartRecording();
                    if (GUILayout.Button("Add camera from view (C)")) ui.Select(FilmSelection.Of(FilmSelectionKind.Camera, C.AddCameraFromView().id));
                    if (GUILayout.Button("Effects")) ui.Select(FilmSelection.Of(FilmSelectionKind.Effects, "fx"));
                    break;
                case FilmSelectionKind.Camera: DrawCamera(P.FindCamera(s.id)); break;
                case FilmSelectionKind.Light: DrawLight(P.FindLight(s.id)); break;
                case FilmSelectionKind.Clip: DrawClip(P.FindClip(s.id)); break;
                case FilmSelectionKind.Track: DrawTrack(P.FindClip(s.id), s.track); break;
                case FilmSelectionKind.Node: DrawNode(s); break;
                case FilmSelectionKind.Puppet: DrawPuppet(P.FindPuppet(s.id)); break;
                case FilmSelectionKind.Shot: DrawShot(P.shots.Find(x => x.id == s.id)); break;
                case FilmSelectionKind.Sound: DrawSound(P.sounds.Find(x => x.id == s.id)); break;
                case FilmSelectionKind.Title: DrawTitle(P.titles.Find(x => x.id == s.id)); break;
                case FilmSelectionKind.Effects: DrawEffects(P.effects); break;
                case FilmSelectionKind.Environment: DrawEnvironment(P.environment); break;
                case FilmSelectionKind.Recording: DrawRecording(P.FindRecording(s.id)); break;
                case FilmSelectionKind.Motion: DrawMotion(s.id); break;
                case FilmSelectionKind.MapCue: DrawMapCue(s.id); break;
            }
        }

        private void Section(string title)
        {
            GUILayout.Space(6);
            GUILayout.Label(title, FilmGui.HeaderStyle);
        }

        private string NameField(string label, string value, string undo)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, FilmGui.Label, GUILayout.Width(70));
            string edited = GUILayout.TextField(value ?? "");
            GUILayout.EndHorizontal();
            if (edited != value) C.RecordUndo(undo);
            return edited;
        }

        private bool KeyButton(bool hasKey, bool animated)
        {
            var previous = GUI.color;
            GUI.color = hasKey ? FilmGui.KeyColor : animated ? new Color(0.9f, 0.7f, 0.3f, 0.7f) : new Color(0.6f, 0.6f, 0.6f, 0.6f);
            bool clicked = GUILayout.Button(hasKey ? "◊" : animated ? "◊" : "◊", FilmGui.Toolbar, GUILayout.Width(22));
            GUI.color = previous;
            return clicked;
        }

        public float Curve(string label, FilmCurve curve, float min, float max, string undo, bool slider = true)
        {
            float value = curve.Evaluate(T);
            bool hasKey = curve.IndexOfKey(T) >= 0;
            GUILayout.BeginHorizontal();
            if (KeyButton(hasKey, curve.IsAnimated))
            {
                C.RecordUndo("Key " + label);
                if (hasKey) curve.RemoveKey(T); else curve.SetKey(T, value);
            }
            GUILayout.Label(label, FilmGui.Label, GUILayout.Width(104));
            float edited = slider ? GUILayout.HorizontalSlider(value, min, max, GUILayout.MinWidth(60)) : value;
            edited = FilmGui.FloatField(label, edited, 52);
            GUILayout.EndHorizontal();
            if (Mathf.Abs(edited - value) > 1e-6f) SetCurve(curve, edited, undo);
            return edited;
        }

        private void SetCurve(FilmCurve curve, float value, string undo)
        {
            C.RecordUndo(undo);
            if (curve.IsAnimated || ui.autoKey && curve.IsAnimated) curve.SetKey(T, value);
            else curve.defaultValue = value;
        }

        public void Vec3(string label, FilmVec3Curve curve, string undo)
        {
            var value = curve.Evaluate(T);
            bool hasKey = curve.x.IndexOfKey(T) >= 0;
            GUILayout.BeginHorizontal();
            if (KeyButton(hasKey, curve.IsAnimated))
            {
                C.RecordUndo("Key " + label);
                if (hasKey) curve.RemoveKey(T); else curve.SetKey(T, value);
            }
            GUILayout.Label(label, FilmGui.Label, GUILayout.Width(70));
            var edited = new Vector3(FilmGui.FloatField("x", value.x, 54), FilmGui.FloatField("y", value.y, 54), FilmGui.FloatField("z", value.z, 54));
            GUILayout.EndHorizontal();
            if ((edited - value).sqrMagnitude > 1e-10f) SetVec3(curve, edited, undo);
        }

        public void SetVec3(FilmVec3Curve curve, Vector3 value, string undo)
        {
            C.RecordUndo(undo);
            if (curve.IsAnimated) curve.SetKey(T, value);
            else curve.Default = value;
        }

        public void Rotation(string label, FilmQuatCurve curve, string undo)
        {
            var q = curve.Evaluate(T);
            var euler = q.eulerAngles;
            bool hasKey = curve.keys.Exists(k => Mathf.Abs(k.t - T) <= FilmCurve.TimeEpsilon);
            GUILayout.BeginHorizontal();
            if (KeyButton(hasKey, curve.IsAnimated))
            {
                C.RecordUndo("Key " + label);
                if (hasKey) curve.RemoveKey(T); else curve.SetKey(T, q);
            }
            GUILayout.Label(label, FilmGui.Label, GUILayout.Width(70));
            var edited = new Vector3(Wrap(FilmGui.FloatField("p", Wrap(euler.x), 54)), Wrap(FilmGui.FloatField("y", Wrap(euler.y), 54)), Wrap(FilmGui.FloatField("r", Wrap(euler.z), 54)));
            GUILayout.EndHorizontal();
            if ((edited - new Vector3(Wrap(euler.x), Wrap(euler.y), Wrap(euler.z))).sqrMagnitude > 1e-6f) SetRotation(curve, Quaternion.Euler(edited), undo);
        }

        public void SetRotation(FilmQuatCurve curve, Quaternion value, string undo)
        {
            C.RecordUndo(undo);
            if (curve.IsAnimated) curve.SetKey(T, value);
            else curve.defaultValue = value;
        }

        private static float Wrap(float degrees)
        {
            degrees %= 360f;
            if (degrees > 180f) degrees -= 360f;
            if (degrees < -180f) degrees += 360f;
            return degrees;
        }

        private void ColorCurve(string label, FilmColorCurve curve, string undo, bool alpha = false)
        {
            var value = curve.Evaluate(T);
            bool hasKey = curve.r.IndexOfKey(T) >= 0;
            GUILayout.BeginHorizontal();
            if (KeyButton(hasKey, curve.IsAnimated))
            {
                C.RecordUndo("Key " + label);
                if (hasKey) curve.RemoveKey(T); else curve.SetKey(T, value);
            }
            GUILayout.Label(label, FilmGui.Label, GUILayout.Width(80));
            var swatch = GUILayoutUtility.GetRect(28, 16, GUILayout.Width(28));
            FilmGui.Fill(swatch, new Color(value.r, value.g, value.b, 1f));
            GUILayout.EndHorizontal();
            var edited = value;
            edited.r = Channel("R", value.r);
            edited.g = Channel("G", value.g);
            edited.b = Channel("B", value.b);
            if (alpha) edited.a = Channel("A", value.a);
            if (edited != value)
            {
                C.RecordUndo(undo);
                if (curve.IsAnimated) curve.SetKey(T, edited);
                else curve.Default = edited;
            }
        }

        private static float Channel(string name, float value)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Space(30);
            GUILayout.Label(name, FilmGui.Small, GUILayout.Width(14));
            float edited = GUILayout.HorizontalSlider(value, 0f, 1f);
            GUILayout.Label(value.ToString("0.00", CultureInfo.InvariantCulture), FilmGui.Small, GUILayout.Width(30));
            GUILayout.EndHorizontal();
            return edited;
        }

        private float Number(string label, float value, string undo, float width = 70f)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, FilmGui.Label, GUILayout.Width(110));
            float edited = FilmGui.FloatField(label, value, width);
            GUILayout.EndHorizontal();
            if (!Mathf.Approximately(edited, value)) C.RecordUndo(undo);
            return edited;
        }

        private bool Toggle(string label, bool value, string undo)
        {
            bool edited = GUILayout.Toggle(value, " " + label, FilmGui.Label);
            if (edited != value) C.RecordUndo(undo);
            return edited;
        }

        private float Slider(string label, float value, float min, float max, string undo)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, FilmGui.Label, GUILayout.Width(110));
            float edited = GUILayout.HorizontalSlider(value, min, max);
            GUILayout.Label(edited.ToString("0.00", CultureInfo.InvariantCulture), FilmGui.Small, GUILayout.Width(36));
            GUILayout.EndHorizontal();
            if (!Mathf.Approximately(edited, value)) C.RecordUndo(undo);
            return edited;
        }

        private void AttachRow(string label, FilmAttachment attach, Action<FilmAttachment> set, string undo)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, FilmGui.Label, GUILayout.Width(70));
            GUILayout.Label(attach.IsSet ? DescribeAttachment(attach) : "(none)", FilmGui.Small);
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            var s = ui.selection;
            if (GUILayout.Button("Use selected node", FilmGui.Toolbar))
            {
                ui.controller.Message("Select a bone or track in the tree first, then click 'Use selected node' on the item you pinned with 'Pin'.");
            }
            if (attach.IsSet && GUILayout.Button("Clear", FilmGui.Toolbar))
            {
                C.RecordUndo(undo);
                set(new FilmAttachment());
            }
            GUILayout.EndHorizontal();
        }

        private string DescribeAttachment(FilmAttachment attach)
        {
            var clip = P.FindClip(attach.ownerId);
            if (clip != null)
            {
                var track = C.Library.Get(clip.recordingId)?.recording.FindTrack(attach.trackId);
                string node = track != null && attach.node > 0 && attach.node < track.nodes.Count ? "/" + track.nodes[attach.node].name : "";
                return $"{clip.name} › {track?.label ?? "?"}{node}";
            }
            var puppet = P.FindPuppet(attach.ownerId);
            return puppet != null ? puppet.name + (attach.node > 0 ? $" node {attach.node}" : "") : "(missing)";
        }

        public static FilmAttachment PinnedTarget = new FilmAttachment();

        private void PinButton(string ownerId, int trackId, int node)
        {
            if (GUILayout.Button("Pin as camera/light target", FilmGui.Toolbar))
            {
                PinnedTarget = new FilmAttachment { ownerId = ownerId, trackId = trackId, node = node, followRotation = true };
                C.Message("Pinned " + DescribeAttachment(PinnedTarget) + ". Now select a camera or light and use Attach / Look At.");
            }
        }

        private void TargetButtons(FilmAttachment attach, FilmAttachment lookAt, Action<FilmAttachment> setAttach, Action<FilmAttachment> setLook, string undo)
        {
            Section("Follow");
            GUILayout.Label("Attach: " + (attach.IsSet ? DescribeAttachment(attach) : "(none)"), FilmGui.Small);
            if (lookAt != null) GUILayout.Label("Look at: " + (lookAt.IsSet ? DescribeAttachment(lookAt) : "(none)"), FilmGui.Small);
            GUILayout.Label("Pinned target: " + (PinnedTarget.IsSet ? DescribeAttachment(PinnedTarget) : "none — select a bone/track and click Pin"), FilmGui.Small);
            GUILayout.BeginHorizontal();
            GUI.enabled = PinnedTarget.IsSet;
            if (GUILayout.Button("Attach to pinned", FilmGui.Toolbar))
            {
                C.RecordUndo(undo);
                setAttach(new FilmAttachment { ownerId = PinnedTarget.ownerId, trackId = PinnedTarget.trackId, node = PinnedTarget.node, followRotation = true });
            }
            if (setLook != null && GUILayout.Button("Look at pinned", FilmGui.Toolbar))
            {
                C.RecordUndo(undo);
                setLook(new FilmAttachment { ownerId = PinnedTarget.ownerId, trackId = PinnedTarget.trackId, node = PinnedTarget.node });
            }
            GUI.enabled = true;
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (attach.IsSet)
            {
                bool follow = GUILayout.Toggle(attach.followRotation, " Follow rotation", FilmGui.Label);
                if (follow != attach.followRotation) { C.RecordUndo(undo); attach.followRotation = follow; }
                if (GUILayout.Button("Detach", FilmGui.Toolbar)) { C.RecordUndo(undo); setAttach(new FilmAttachment()); }
            }
            if (lookAt != null && lookAt.IsSet && GUILayout.Button("Clear look-at", FilmGui.Toolbar)) { C.RecordUndo(undo); setLook(new FilmAttachment()); }
            GUILayout.EndHorizontal();
        }

        private void DrawCamera(FilmCameraData cam)
        {
            if (cam == null) return;
            cam.name = NameField("Name", cam.name, "Rename Camera");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Look through", FilmGui.Toolbar)) { C.ViewMode = FilmViewMode.Camera; C.ViewCameraId = cam.id; }
            if (GUILayout.Button("Set from view", FilmGui.Toolbar)) SetCameraFromView(cam);
            if (GUILayout.Button("Shot", FilmGui.Toolbar)) ui.Select(FilmSelection.Of(FilmSelectionKind.Shot, C.AddShot(cam.id).id));
            GUILayout.EndHorizontal();
            GUILayout.Label(C.ViewMode == FilmViewMode.Camera && C.ViewCameraId == cam.id
                ? "Piloting: fly with right mouse + WASD; the camera follows (keys when animated)."
                : "Tip: 'Look through' then fly to pilot this camera.", FilmGui.Small);
            Section("Transform");
            Vec3("Position", cam.position, "Move Camera");
            Rotation("Rotation", cam.rotation, "Rotate Camera");
            Curve("Roll", cam.roll, -180f, 180f, "Camera Roll");
            Section("Lens");
            Curve("Field of view", cam.fov, 5f, 140f, "Camera FOV");
            cam.depthOfField = Toggle("Depth of field", cam.depthOfField, "Camera DOF");
            Curve("Focus distance", cam.focusDistance, 0.1f, 100f, "Camera Focus");
            Curve("Aperture (f)", cam.aperture, 1f, 22f, "Camera Aperture");
            cam.nearClip = Mathf.Max(0.001f, Number("Near clip", cam.nearClip, "Camera Clip"));
            cam.farClip = Mathf.Max(cam.nearClip + 1f, Number("Far clip", cam.farClip, "Camera Clip"));
            Section("Handheld shake");
            Curve("Shake (deg)", cam.shake, 0f, 10f, "Camera Shake");
            Curve("Shake speed", cam.shakeFrequency, 0.1f, 30f, "Camera Shake");
            TargetButtons(cam.attach, cam.lookAt, a => cam.attach = a, a => cam.lookAt = a, "Camera Target");
        }

        public void SetCameraFromView(FilmCameraData cam)
        {
            var pose = FilmScene.WorkPose(P.view);
            C.RecordUndo("Camera From View");
            if (cam.position.IsAnimated || ui.autoKey) cam.position.SetKey(T, pose.position); else cam.position.Default = pose.position;
            if (cam.rotation.IsAnimated || ui.autoKey) cam.rotation.SetKey(T, pose.rotation); else cam.rotation.defaultValue = pose.rotation;
            if (cam.fov.IsAnimated) cam.fov.SetKey(T, pose.fov); else cam.fov.defaultValue = pose.fov;
        }

        private void DrawLight(FilmLightData light)
        {
            if (light == null) return;
            light.name = NameField("Name", light.name, "Rename Light");
            GUILayout.BeginHorizontal();
            foreach (var type in new[] { LightType.Point, LightType.Spot, LightType.Directional })
                if (GUILayout.Toggle(light.type == type, type.ToString(), FilmGui.Toolbar) && light.type != type) { C.RecordUndo("Light Type"); light.type = type; }
            GUILayout.EndHorizontal();
            if (GUILayout.Button("Move to view", FilmGui.Toolbar))
            {
                var pose = FilmScene.WorkPose(P.view);
                C.RecordUndo("Move Light");
                if (light.position.IsAnimated) light.position.SetKey(T, pose.position); else light.position.Default = pose.position;
                if (light.rotation.IsAnimated) light.rotation.SetKey(T, pose.rotation); else light.rotation.defaultValue = pose.rotation;
            }
            Section("Transform");
            Vec3("Position", light.position, "Move Light");
            Rotation("Rotation", light.rotation, "Rotate Light");
            Section("Light");
            Curve("On", light.on, 0f, 1f, "Light On");
            ColorCurve("Color", light.color, "Light Color");
            Curve("Intensity", light.intensity, 0f, 20f, "Light Intensity");
            Curve("Range", light.range, 0.1f, 100f, "Light Range");
            if (light.type == LightType.Spot)
            {
                Curve("Spot angle", light.spotAngle, 1f, 179f, "Light Angle");
                Curve("Inner angle", light.innerSpotAngle, 0f, 179f, "Light Angle");
            }
            Curve("Flicker", light.flicker, 0f, 1f, "Light Flicker");
            GUILayout.BeginHorizontal();
            GUILayout.Label("Shadows", FilmGui.Label, GUILayout.Width(70));
            foreach (LightShadows mode in Enum.GetValues(typeof(LightShadows)))
                if (GUILayout.Toggle(light.shadows == mode, mode.ToString(), FilmGui.Toolbar) && light.shadows != mode) { C.RecordUndo("Light Shadows"); light.shadows = mode; }
            GUILayout.EndHorizontal();
            light.shadowStrength = Slider("Shadow strength", light.shadowStrength, 0f, 1f, "Light Shadows");
            TargetButtons(light.attach, null, a => light.attach = a, null, "Light Target");
        }

        private void DrawClip(FilmRecordingClip clip)
        {
            if (clip == null) return;
            var rec = P.FindRecording(clip.recordingId);
            float recDuration = rec?.duration ?? 0f;
            clip.name = NameField("Name", clip.name, "Rename Clip");
            GUILayout.Label($"Recording: {rec?.name ?? "missing"} ({recDuration:0.00}s)", FilmGui.Small);
            clip.start = Mathf.Max(0f, Number("Start (s)", clip.start, "Move Clip"));
            clip.trimIn = Mathf.Clamp(Number("Trim in (s)", clip.trimIn, "Trim Clip"), 0f, recDuration);
            clip.trimOut = Number("Trim out (s)", clip.trimOut, "Trim Clip");
            clip.speed = Mathf.Clamp(Slider("Speed", clip.speed, 0.1f, 4f, "Clip Speed"), 0.01f, 16f);
            clip.volume = Slider("Volume", clip.volume, 0f, 2f, "Clip Volume");
            bool visible = Toggle("Visible", clip.visible, "Clip Visibility");
            if (visible != clip.visible) { clip.visible = visible; }
            clip.muted = Toggle("Muted", clip.muted, "Clip Mute");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Split at playhead", FilmGui.Toolbar)) ui.timeline.SplitClip(clip);
            if (GUILayout.Button("Duplicate", FilmGui.Toolbar)) ui.DuplicateSelection();
            if (GUILayout.Button("Delete", FilmGui.Toolbar)) ui.DeleteSelection();
            GUILayout.EndHorizontal();
            var loaded = C.Library.Get(clip.recordingId);
            if (loaded == null) return;
            Section($"Tracks ({loaded.recording.tracks.Count})");
            if (loaded.missingTemplates > 0) GUILayout.Label($"{loaded.missingTemplates} object(s) could not be rebuilt.", FilmGui.Small);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Show all", FilmGui.Toolbar)) { C.RecordUndo("Show Tracks"); clip.hiddenTracks.Clear(); }
            if (GUILayout.Button("Hide all", FilmGui.Toolbar)) { C.RecordUndo("Hide Tracks"); clip.hiddenTracks.Clear(); foreach (var t in loaded.recording.tracks) clip.hiddenTracks.Add(t.id); }
            GUILayout.EndHorizontal();
            foreach (var track in loaded.recording.tracks)
            {
                bool shown = !clip.hiddenTracks.Contains(track.id);
                GUILayout.BeginHorizontal();
                bool toggled = GUILayout.Toggle(shown, "", GUILayout.Width(18));
                if (toggled != shown)
                {
                    C.RecordUndo("Track Visibility");
                    if (toggled) clip.hiddenTracks.Remove(track.id); else clip.hiddenTracks.Add(track.id);
                }
                if (GUILayout.Button($"{track.label} [{track.kind}]", FilmGui.Tree)) ui.Select(FilmSelection.Of(FilmSelectionKind.Track, clip.id, track.id));
                GUILayout.EndHorizontal();
            }
        }

        private void DrawTrack(FilmRecordingClip clip, int trackId)
        {
            if (clip == null) return;
            var loaded = C.Library.Get(clip.recordingId);
            var track = loaded?.recording.FindTrack(trackId);
            if (track == null) return;
            GUILayout.Label(track.label, FilmGui.HeaderStyle);
            var rec = loaded.recording;
            float from = rec.frameTimes.Count > 0 ? rec.frameTimes[Mathf.Clamp(track.startFrame, 0, rec.frameTimes.Count - 1)] : 0f;
            float to = rec.frameTimes.Count > 0 ? rec.frameTimes[Mathf.Clamp(track.endFrame - 1, 0, rec.frameTimes.Count - 1)] : 0f;
            GUILayout.Label($"Kind: {track.kind}   Source: {track.sourceKey}", FilmGui.Small);
            GUILayout.Label($"Alive {from:0.00}s → {to:0.00}s ({track.FrameCount} frames), ended: {track.endReason}", FilmGui.Small);
            GUILayout.Label($"{track.nodes.Count} bones · {track.renderers.Count} renderers · {track.particles.Count} particle systems · {track.lights.Count} lights", FilmGui.Small);
            if (!loaded.templates.ContainsKey(track.id) && track.kind != FilmTrackKind.Camera) GUILayout.Label("Visuals could not be rebuilt for this track.", FilmGui.Small);
            bool shown = !clip.hiddenTracks.Contains(track.id);
            bool toggled = Toggle("Visible", shown, "Track Visibility");
            if (toggled != shown)
            {
                if (toggled) clip.hiddenTracks.Remove(track.id); else clip.hiddenTracks.Add(track.id);
            }
            if (GUILayout.Button("Jump to first frame", FilmGui.Toolbar)) C.Seek(clip.start + (from - clip.trimIn) / Mathf.Max(0.01f, clip.speed));
            PinButton(clip.id, track.id, 0);
            if (track.kind == FilmTrackKind.Player && GUILayout.Button("Gib this player (records a new take)...", FilmGui.Toolbar))
                ui.OpenGib(track.label);
            if (GUILayout.Button("New camera following this", FilmGui.Toolbar))
            {
                C.RecordUndo("Follow Camera");
                var cam = new FilmCameraData { id = P.NewId("cam"), name = track.label + " Cam" };
                cam.attach = new FilmAttachment { ownerId = clip.id, trackId = track.id, node = 0, followRotation = track.kind == FilmTrackKind.Camera };
                if (track.kind != FilmTrackKind.Camera)
                {
                    cam.position.Default = new Vector3(0f, 1.2f, -3f);
                    cam.lookAt = new FilmAttachment { ownerId = clip.id, trackId = track.id, node = 0 };
                }
                P.cameras.Add(cam);
                ui.Select(FilmSelection.Of(FilmSelectionKind.Camera, cam.id));
            }
        }

        private void DrawNode(FilmSelection s)
        {
            var puppet = C.Playback.FindPuppet(s.id, s.track);
            string nodeName = puppet != null && s.node >= 0 && s.node < puppet.nodes.Length && puppet.nodes[s.node] != null ? puppet.nodes[s.node].name : "node " + s.node;
            GUILayout.Label(nodeName, FilmGui.HeaderStyle);
            bool isPuppet = P.FindPuppet(s.id) != null;
            GUILayout.Label(isPuppet ? "Keys offset this bone on top of the model's animations." : "Recorded bone: keys add an offset layer on top of the recording.", FilmGui.Small);
            GUILayout.Label("Viewport: G move, R rotate (X/Y/Z axis), click to confirm.", FilmGui.Small);
            var bone = P.FindBone(s.id, s.track, s.node);
            if (bone == null)
            {
                if (GUILayout.Button("Animate this bone")) ui.GetOrCreateBone(s.id, s.track, s.node);
                PinButton(s.id, s.track, s.node);
                return;
            }
            {
                bool additive = Toggle(isPuppet ? "Additive (offset animation)" : "Additive (offset recording)", bone.additive, "Bone Mode");
                if (additive != bone.additive)
                {
                    bone.additive = additive;
                    if (!additive && puppet != null && s.node < puppet.nodes.Length && puppet.nodes[s.node] != null)
                    {
                        bone.position.Default = puppet.nodes[s.node].localPosition;
                        bone.rotation.defaultValue = puppet.nodes[s.node].localRotation;
                        bone.scale.Default = puppet.nodes[s.node].localScale;
                    }
                }
            }
            Vec3(bone.additive ? "Offset" : "Position", bone.position, "Move Bone");
            Rotation(bone.additive ? "Rot offset" : "Rotation", bone.rotation, "Rotate Bone");
            Vec3("Scale", bone.scale, "Scale Bone");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Key (K)", FilmGui.Toolbar)) ui.KeySelection();
            if (GUILayout.Button("Clear layer", FilmGui.Toolbar)) ui.DeleteSelection();
            GUILayout.EndHorizontal();
            PinButton(s.id, s.track, s.node);
        }

        private void DrawPuppet(FilmPuppetData puppet)
        {
            if (puppet == null) return;
            puppet.name = NameField("Name", puppet.name, "Rename Set");
            GUILayout.Label("Source: " + puppet.sourceKey, FilmGui.Small);
            if (C.Library.GetPuppetTemplate(puppet.id) == null) GUILayout.Label("Model could not be loaded.", FilmGui.Small);
            puppet.visible = Toggle("Visible", puppet.visible, "Set Visibility");
            puppet.visibleFrom = Number("Visible from (s)", puppet.visibleFrom, "Set Visibility");
            puppet.visibleTo = Number("Visible to (s)", puppet.visibleTo, "Set Visibility");
            if (GUILayout.Button("Move in front of view", FilmGui.Toolbar))
            {
                var pose = FilmScene.WorkPose(P.view);
                var forward = pose.rotation * Vector3.forward;
                forward.y = 0f;
                if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;
                SetVec3(puppet.rootPosition, pose.position + forward.normalized * 3f + Vector3.down, "Move Set");
            }
            Section("Root");
            Vec3("Position", puppet.rootPosition, "Move Set");
            Rotation("Rotation", puppet.rootRotation, "Rotate Set");
            Curve("Scale", puppet.rootScale, 0.05f, 10f, "Scale Set");
            ColorCurve("Tint", puppet.tint, "Tint Set");
            GUILayout.Label("Viewport: W move / E rotate gizmo, or G / R then X/Y/Z. Click a bone dot to pose it.", FilmGui.Small);

            Section("Pose");
            string id = puppet.id;
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Key pose", FilmGui.Toolbar)) ui.deferred += () => ui.KeyWholePose(id);
            if (GUILayout.Button("Reset pose", FilmGui.Toolbar)) ui.deferred += () => ui.ResetPose(id);
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Copy pose", FilmGui.Toolbar)) ui.CopyPose(id);
            GUI.enabled = ui.HasCopiedPose;
            if (GUILayout.Button("Paste pose", FilmGui.Toolbar)) ui.deferred += () => ui.PastePose(id);
            GUI.enabled = true;
            GUILayout.EndHorizontal();
            int posed = 0;
            foreach (var bone in P.bones) if (bone.ownerId == id) posed++;
            GUILayout.Label(posed == 0 ? "No posed bones yet: pick a bone in the tree or viewport." : $"{posed} posed bones.", FilmGui.Small);

            DrawSwitches(puppet);
            DrawMotionList(puppet);
            PinButton(puppet.id, -1, 0);
        }

        private void DrawSwitches(FilmPuppetData puppet)
        {
            string[] names;
            try { names = C.Host.PuppetSwitches(puppet) ?? Array.Empty<string>(); }
            catch (Exception) { names = Array.Empty<string>(); }
            foreach (string name in names)
            {
                Section(name);
                var sw = puppet.FindSwitch(name);
                bool on = sw != null && sw.StateAt(T);
                GUILayout.Label($"{name} is {(on ? "ON" : "off")} at {T:0.00}s.", FilmGui.Label);
                string switchName = name;
                if (GUILayout.Button(on ? $"Turn {name.ToLowerInvariant()} off here" : $"Turn {name.ToLowerInvariant()} on here", FilmGui.Toolbar))
                {
                    C.RecordUndo("Switch " + name);
                    puppet.Switch(switchName).Set(T, !on);
                }
                bool startOn = sw != null && sw.startOn;
                bool newStart = GUILayout.Toggle(startOn, "On from the start");
                if (newStart != startOn)
                {
                    C.RecordUndo("Switch " + name);
                    var target = puppet.Switch(switchName);
                    target.startOn = newStart;
                    var keys = target.keys.ToArray();
                    target.keys.Clear();
                    foreach (var key in keys) target.Set(key.time, key.on);
                }
                if (sw != null)
                {
                    foreach (var key in sw.keys.ToArray())
                    {
                        GUILayout.BeginHorizontal();
                        GUILayout.Label($"{key.time:0.00}s  {(key.on ? "on" : "off")}", FilmGui.Small, GUILayout.Width(110));
                        var k = key;
                        if (GUILayout.Button("Go", FilmGui.Toolbar, GUILayout.Width(36))) C.Seek(k.time);
                        if (GUILayout.Button("x", FilmGui.Toolbar, GUILayout.Width(24)))
                        {
                            C.RecordUndo("Switch " + name);
                            sw.keys.Remove(k);
                        }
                        GUILayout.EndHorizontal();
                    }
                    if (sw.Changes().Count > 0 && GUILayout.Button("Put its sounds on the soundtrack", FilmGui.Toolbar))
                        ui.deferred += () => C.AddSwitchSounds(puppet, switchName);
                }
            }
        }

        private void DrawMotionList(FilmPuppetData puppet)
        {
            Section("Animations");
            var clips = FilmMotionLibrary.Clips(puppet.sourceKey);
            string id = puppet.id;
            if (puppet.motions.Count > 0)
            {
                foreach (var motion in puppet.motions.OrderBy(m => m.start))
                {
                    string motionId = motion.id;
                    float length = FilmMotionLibrary.ClipLength(puppet.sourceKey, motion.clipName);
                    if (GUILayout.Button($"{motion.start:0.00}s  ▶ {motion.clipName}  ({motion.Length(length):0.0}s{(motion.loop ? ", loop" : "")})", FilmGui.Toolbar))
                        ui.deferred += () => ui.Select(FilmSelection.Of(FilmSelectionKind.Motion, motionId));
                }
            }
            if (clips.Count == 0)
            {
                GUILayout.Label(puppet.kind == FilmTrackKind.Player
                    ? "Players have no built-in animations: pose their bones and key them."
                    : "This model has no animations of its own: pose its bones and key them.", FilmGui.Small);
                return;
            }
            GUILayout.Label($"{clips.Count} animations. Click one to add it at the playhead.", FilmGui.Small);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Search", FilmGui.Label, GUILayout.Width(50));
            GUI.SetNextControlName("motionSearch");
            ui.motionFilter = GUILayout.TextField(ui.motionFilter ?? "");
            GUILayout.EndHorizontal();
            if (ui.focusMotionSearch && Event.current.type == EventType.Repaint)
            {
                ui.focusMotionSearch = false;
                GUI.FocusControl("motionSearch");
            }
            string filter = ui.motionFilterShown ?? "";
            ui.motionScroll = GUILayout.BeginScrollView(ui.motionScroll, GUILayout.Height(170));
            int shown = 0;
            foreach (var clip in clips)
            {
                if (clip == null) continue;
                if (filter.Length > 0 && clip.name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0) continue;
                string name = clip.name;
                if (GUILayout.Button($"+ {name}  ({clip.length:0.0}s)", FilmGui.Toolbar))
                    ui.deferred += () =>
                    {
                        var added = ui.AddMotion(id, name);
                        if (added != null) ui.Select(FilmSelection.Of(FilmSelectionKind.Motion, added.id));
                    };
                if (++shown >= 300) break;
            }
            if (shown == 0) GUILayout.Label("Nothing matches.", FilmGui.Small);
            GUILayout.EndScrollView();
        }

        private void DrawMapCue(string cueId)
        {
            var maps = C.Maps;
            var cue = P.FindMapCue(cueId);
            bool start = cue == null;
            if (!start || string.IsNullOrEmpty(cueId))
            {
                string id = start ? P.startMapId : cue.mapId;
                GUILayout.Label("⌂ " + C.MapTitle(id), FilmGui.HeaderStyle);
                GUILayout.Label(start ? "The map the movie starts in, until the first map change." :
                    $"Shows from {cue.start:0.00}s until {P.MapCueEnd(cue):0.00}s.", FilmGui.Small);
                string error = maps.ErrorFor(id);
                string state = string.IsNullOrEmpty(id) ? "The world you started in." :
                    error != null ? "Can't load: " + error :
                    maps.IsLoaded(id) ? (maps.ActiveId == id ? "Loaded and showing." : "Loaded (hidden until the playhead reaches it).") :
                    maps.IsQueued(id) ? "Loading: " + maps.Status : "Not loaded yet.";
                GUILayout.Label(state, FilmGui.Label);
                if (!start)
                {
                    cue.start = Mathf.Max(0f, Number("Start (s)", cue.start, "Move Map Change"));
                    cue.muted = Toggle("Muted", cue.muted, "Map Change Mute");
                }
                GUILayout.BeginHorizontal();
                float at = start ? 0f : cue.start;
                if (GUILayout.Button("Change map...", FilmGui.Toolbar)) ui.OpenMaps(at);
                if (!start && GUILayout.Button("Go to it", FilmGui.Toolbar)) C.Seek(cue.start);
                if (GUILayout.Button(error != null ? "Retry" : "Load now", FilmGui.Toolbar)) { maps.ClearError(id); maps.Request(id); }
                if (GUILayout.Button("Look at it", FilmGui.Toolbar)) C.FrameMap(id);
                GUILayout.EndHorizontal();
                GUILayout.Label("Maps stay loaded while the Filmmaker is open, so cuts between them are instant. " +
                    "Windows → Maps... lists everything that can load.", FilmGui.Small);
            }
        }

        private void DrawMotion(string motionId)
        {
            var motion = P.FindMotion(motionId, out var owner);
            if (motion == null) return;
            float clipLength = FilmMotionLibrary.ClipLength(owner.sourceKey, motion.clipName);
            GUILayout.Label("▶ " + motion.clipName, FilmGui.HeaderStyle);
            GUILayout.Label($"On {owner.name} · clip is {clipLength:0.00}s" + (clipLength <= 0f ? " (not found on this model)" : ""), FilmGui.Small);
            var clips = FilmMotionLibrary.Clips(owner.sourceKey);
            if (clips.Count > 1)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label("Clip", FilmGui.Label, GUILayout.Width(70));
                if (GUILayout.Button("◀", FilmGui.Toolbar, GUILayout.Width(24))) SwapClip(motion, clips, -1);
                if (GUILayout.Button("▶", FilmGui.Toolbar, GUILayout.Width(24))) SwapClip(motion, clips, 1);
                GUILayout.EndHorizontal();
            }
            motion.start = Mathf.Max(0f, Number("Start (s)", motion.start, "Move Animation"));
            float length = motion.Length(clipLength);
            float editedLength = Number("Length (s)", length, "Animation Length");
            if (!Mathf.Approximately(editedLength, length)) motion.duration = Mathf.Max(0.05f, editedLength);
            motion.speed = Mathf.Clamp(Number("Speed", motion.speed, "Animation Speed"), 0.01f, 20f);
            motion.clipOffset = Mathf.Max(0f, Number("Clip offset (s)", motion.clipOffset, "Animation Offset"));
            motion.blendIn = Mathf.Max(0f, Number("Blend in (s)", motion.blendIn, "Animation Blend"));
            motion.weight = Slider("Weight", motion.weight, 0f, 1f, "Animation Weight");
            motion.loop = Toggle("Loop", motion.loop, "Animation Loop");
            motion.muted = Toggle("Muted", motion.muted, "Animation Mute");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Fit to clip", FilmGui.Toolbar)) { C.RecordUndo("Animation Length"); motion.duration = -1f; }
            if (GUILayout.Button("Go to start", FilmGui.Toolbar)) C.Seek(motion.start);
            string ownerId = owner.id;
            if (GUILayout.Button("Select set", FilmGui.Toolbar)) ui.deferred += () => ui.Select(FilmSelection.Of(FilmSelectionKind.Puppet, ownerId));
            GUILayout.EndHorizontal();
            GUILayout.Label("Later animations blend in over earlier ones. Bone keys on the set add on top.", FilmGui.Small);
        }

        private void SwapClip(FilmMotionClip motion, IReadOnlyList<AnimationClip> clips, int step)
        {
            int index = -1;
            for (int i = 0; i < clips.Count; i++) if (clips[i] != null && clips[i].name == motion.clipName) { index = i; break; }
            index = ((index < 0 ? 0 : index + step) % clips.Count + clips.Count) % clips.Count;
            C.RecordUndo("Animation Clip");
            motion.clipName = clips[index].name;
        }

        private void DrawShot(FilmShot shot)
        {
            if (shot == null) return;
            shot.name = NameField("Name", shot.name, "Rename Shot");
            shot.start = Mathf.Max(0f, Number("Start (s)", shot.start, "Move Shot"));
            shot.duration = Mathf.Max(0.05f, Number("Duration (s)", shot.duration, "Trim Shot"));
            GUILayout.Label("Camera", FilmGui.Label);
            if (GUILayout.Toggle(string.IsNullOrEmpty(shot.cameraId), "Work camera", FilmGui.Toolbar) && !string.IsNullOrEmpty(shot.cameraId)) { C.RecordUndo("Shot Camera"); shot.cameraId = ""; }
            foreach (var cam in P.cameras)
                if (GUILayout.Toggle(shot.cameraId == cam.id, cam.name, FilmGui.Toolbar) && shot.cameraId != cam.id) { C.RecordUndo("Shot Camera"); shot.cameraId = cam.id; }
            GUILayout.Label("Notes", FilmGui.Label);
            shot.notes = GUILayout.TextArea(shot.notes ?? "", GUILayout.Height(40));
            if (GUILayout.Button("Go to shot", FilmGui.Toolbar)) C.Seek(shot.start);
        }

        private void DrawSound(FilmSoundClip sound)
        {
            if (sound == null) return;
            sound.name = NameField("Name", sound.name, "Rename Sound");
            GUILayout.Label($"{sound.file} ({sound.sourceLength:0.0}s)", FilmGui.Small);
            sound.start = Mathf.Max(0f, Number("Start (s)", sound.start, "Move Sound"));
            sound.trimIn = Mathf.Max(0f, Number("Trim in (s)", sound.trimIn, "Trim Sound"));
            sound.trimOut = Number("Trim out (s)", sound.trimOut, "Trim Sound");
            sound.volume = Slider("Volume", sound.volume, 0f, 2f, "Sound Volume");
            sound.fadeIn = Mathf.Max(0f, Number("Fade in (s)", sound.fadeIn, "Sound Fade"));
            sound.fadeOut = Mathf.Max(0f, Number("Fade out (s)", sound.fadeOut, "Sound Fade"));
            sound.loop = Toggle("Loop", sound.loop, "Sound Loop");
            sound.muted = Toggle("Muted", sound.muted, "Sound Mute");
        }

        private void DrawTitle(FilmTitle title)
        {
            if (title == null) return;
            GUILayout.Label("Text", FilmGui.Label);
            string text = GUILayout.TextArea(title.text ?? "", GUILayout.Height(44));
            if (text != title.text) { C.RecordUndo("Edit Title"); title.text = text; }
            title.start = Mathf.Max(0f, Number("Start (s)", title.start, "Move Title"));
            title.duration = Mathf.Max(0.05f, Number("Duration (s)", title.duration, "Trim Title"));
            title.fadeIn = Mathf.Max(0f, Number("Fade in (s)", title.fadeIn, "Title Fade"));
            title.fadeOut = Mathf.Max(0f, Number("Fade out (s)", title.fadeOut, "Title Fade"));
            title.position.x = Slider("Position X", title.position.x, 0f, 1f, "Move Title");
            title.position.y = Slider("Position Y", title.position.y, 0f, 1f, "Move Title");
            title.size = Slider("Size", title.size, 0.01f, 0.3f, "Title Size");
            GUILayout.BeginHorizontal();
            GUILayout.Label("Align", FilmGui.Label, GUILayout.Width(70));
            string[] aligns = { "Left", "Center", "Right" };
            for (int i = 0; i < 3; i++)
                if (GUILayout.Toggle(title.align == i, aligns[i], FilmGui.Toolbar) && title.align != i) { C.RecordUndo("Title Align"); title.align = i; }
            GUILayout.EndHorizontal();
            var c = title.color;
            c.r = Slider("Red", c.r, 0f, 1f, "Title Color");
            c.g = Slider("Green", c.g, 0f, 1f, "Title Color");
            c.b = Slider("Blue", c.b, 0f, 1f, "Title Color");
            c.a = Slider("Opacity", c.a, 0f, 1f, "Title Color");
            title.color = c;
            title.shadow = Toggle("Drop shadow", title.shadow, "Title Shadow");
        }

        private void DrawEffects(FilmEffects fx)
        {
            bool supported = C.Scene.PostFx?.Supported ?? false;
            fx.enabled = Toggle("Post processing enabled", fx.enabled, "Effects");
            if (!supported) GUILayout.Label("Post processing is not available in this render pipeline; overlays still work.", FilmGui.Small);
            Section("Color grading");
            GUILayout.BeginHorizontal();
            GUILayout.Label("Tonemapping", FilmGui.Label, GUILayout.Width(90));
            string[] modes = { "None", "Neutral", "ACES" };
            for (int i = 0; i < 3; i++)
                if (GUILayout.Toggle(fx.tonemapping == i, modes[i], FilmGui.Toolbar) && fx.tonemapping != i) { C.RecordUndo("Tonemapping"); fx.tonemapping = i; }
            GUILayout.EndHorizontal();
            Curve("Exposure", fx.exposure, -5f, 5f, "Exposure");
            Curve("Contrast", fx.contrast, -100f, 100f, "Contrast");
            Curve("Saturation", fx.saturation, -100f, 100f, "Saturation");
            Curve("Hue shift", fx.hueShift, -180f, 180f, "Hue");
            Curve("Temperature", fx.temperature, -100f, 100f, "Temperature");
            Curve("Tint", fx.tint, -100f, 100f, "Tint");
            ColorCurve("Color filter", fx.colorFilter, "Color Filter");
            Section("Lens");
            Curve("Bloom", fx.bloomIntensity, 0f, 10f, "Bloom");
            Curve("Bloom threshold", fx.bloomThreshold, 0f, 3f, "Bloom");
            Curve("Bloom scatter", fx.bloomScatter, 0f, 1f, "Bloom");
            Curve("Vignette", fx.vignette, 0f, 1f, "Vignette");
            Curve("Vignette soft", fx.vignetteSmoothness, 0.01f, 1f, "Vignette");
            Curve("Chromatic ab.", fx.chromaticAberration, 0f, 1f, "Chromatic");
            Curve("Lens distortion", fx.lensDistortion, -1f, 1f, "Distortion");
            Curve("Film grain", fx.grain, 0f, 1f, "Grain");
            Curve("Motion blur", fx.motionBlur, 0f, 1f, "Motion Blur");
            GUILayout.Label("Depth of field is set per camera (Lens section).", FilmGui.Small);
            Section("Frame");
            Curve("Letterbox aspect", fx.letterbox, 0f, 3f, "Letterbox");
            GUILayout.BeginHorizontal();
            foreach (var (label, aspect) in new[] { ("Off", 0f), ("1.85", 1.85f), ("2.39", 2.39f), ("2.76", 2.76f) })
                if (GUILayout.Button(label, FilmGui.Toolbar)) SetCurve(fx.letterbox, aspect, "Letterbox");
            GUILayout.EndHorizontal();
            ColorCurve("Fade", fx.fade, "Fade", true);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Fade in from black here (1s)", FilmGui.Toolbar))
            {
                C.RecordUndo("Fade In");
                fx.fade.SetKey(T, new Color(0f, 0f, 0f, 1f));
                fx.fade.SetKey(T + 1f, new Color(0f, 0f, 0f, 0f));
            }
            if (GUILayout.Button("Fade out to black here (1s)", FilmGui.Toolbar))
            {
                C.RecordUndo("Fade Out");
                fx.fade.SetKey(T, new Color(0f, 0f, 0f, 0f));
                fx.fade.SetKey(T + 1f, new Color(0f, 0f, 0f, 1f));
            }
            GUILayout.EndHorizontal();
        }

        private void DrawEnvironment(FilmEnvironment env)
        {
            env.overrideAmbient = Toggle("Override ambient light", env.overrideAmbient, "Ambient");
            if (env.overrideAmbient)
            {
                ColorCurve("Ambient", env.ambient, "Ambient");
                Curve("Ambient boost", env.ambientIntensity, 0f, 4f, "Ambient");
            }
            env.overrideFog = Toggle("Override fog", env.overrideFog, "Fog");
            if (env.overrideFog)
            {
                ColorCurve("Fog color", env.fogColor, "Fog");
                Curve("Fog density", env.fogDensity, 0f, 0.2f, "Fog");
            }
            env.overrideBackground = Toggle("Solid background (hide sky)", env.overrideBackground, "Background");
            if (env.overrideBackground) ColorCurve("Background", env.background, "Background");
            env.dimMapLights = Toggle("Scale map lights", env.dimMapLights, "Map Lights");
            if (env.dimMapLights) Curve("Map light scale", env.mapLightScale, 0f, 3f, "Map Lights");
            Section("While editing");
            bool freeze = Toggle("Freeze the live game", env.freezeWorld, "Freeze");
            if (freeze != env.freezeWorld) { env.freezeWorld = freeze; C.Host.SetWorldFrozen(freeze); }
            env.hideLiveEntities = Toggle("Hide live NPCs/players", env.hideLiveEntities, "Hide Live");
            GUILayout.Label("Add film lights from the Create menu for key, fill and rim lighting.", FilmGui.Small);
        }

        private void DrawRecording(FilmRecordingRef rec)
        {
            if (rec == null) return;
            rec.name = NameField("Name", rec.name, "Rename Recording");
            GUILayout.Label($"Recorded {rec.created} in {rec.sceneName}", FilmGui.Small);
            GUILayout.Label($"{rec.duration:0.00}s at {rec.sampleRate:0} Hz · {rec.trackCount} tracks · {rec.audioEventCount} sounds · live mix: {(rec.hasLiveMix ? "yes" : "no")}", FilmGui.Small);
            var loaded = C.Library.Get(rec.id);
            if (loaded == null) GUILayout.Label("Not loaded (file missing?)", FilmGui.Small);
            else
            {
                GUILayout.Label($"Memory ≈ {loaded.recording.EstimateBytes() / (1024f * 1024f):0.0} MB{(loaded.unsaved ? " · unsaved" : "")}", FilmGui.Small);
                if (loaded.rebuiltFromPrefab + loaded.rebuiltFromBake > 0)
                    GUILayout.Label($"Rebuilt {loaded.rebuiltFromPrefab} from prefabs, {loaded.rebuiltFromBake} from saved models", FilmGui.Small);
            }
            if (GUILayout.Button("Add clip at playhead", FilmGui.Toolbar))
            {
                C.RecordUndo("Add Clip");
                var clip = new FilmRecordingClip { id = P.NewId("clip"), recordingId = rec.id, name = rec.name, start = T };
                P.clips.Add(clip);
                P.duration = Mathf.Max(P.duration, clip.End(rec.duration));
                C.AfterStructureChange();
                ui.Select(FilmSelection.Of(FilmSelectionKind.Clip, clip.id));
            }
            if (GUILayout.Button("Delete recording", FilmGui.Toolbar)) ui.DeleteSelection();
        }
    }
}
