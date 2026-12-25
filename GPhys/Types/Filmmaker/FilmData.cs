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
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace GPhys.Types.Filmmaker
{
    public enum FilmAudioMode
    {
        Auto,
        SceneRemix,
        LiveMix,
        Off
    }

    [Serializable]
    public class FilmRenderSettings
    {
        public int width = 1920;
        public int height = 1080;
        public float fps = 30f;
        public string preset = FilmExportPresets.Mp4H264;
        public int quality = 18;
        public string encoderSpeed = "slow";
        public bool hardwareEncoder;
        public int motionBlurSamples = 1;
        public float shutterAngle = 180f;
        public int supersample = 1;
        public FilmAudioMode audio = FilmAudioMode.Auto;
        public int audioBitrate = 320;
        public int audioSampleRate = 48000;
        public bool includeOverlays = true;
        public float rangeStart;
        public float rangeEnd = -1f;
        public string outputFolder = "";
        public string fileName = "";
        public bool openFolderWhenDone;
    }

    [Serializable]
    public class FilmRecordSettings
    {
        public float sampleRate = 30f;
        public bool recordPlayers = true;
        public bool recordNpcs = true;
        public bool recordProps = true;
        public bool recordEffects = true;
        public bool recordAudioEvents = true;
        public bool recordLiveMix = true;
        public bool recordMicrophone = true;
        public bool recordVoices = true;
        public bool recordPovCamera = true;
        public float scanInterval = 0.2f;
        public float maxRadius = 0f;
        public int maxTracks = 600;
        public int countdownSeconds = 3;
    }

    [Serializable]
    public class FilmRecordingRef
    {
        public string id = "";
        public string name = "";
        public string file = "";
        public float duration;
        public float sampleRate;
        public int trackCount;
        public int audioEventCount;
        public bool hasLiveMix;
        public string created = "";
        public string sceneName = "";
    }

    [Serializable]
    public class FilmShot
    {
        public string id = "";
        public string name = "";
        public float start;
        public float duration = 5f;
        public string cameraId = "";
        public Color color = new Color(0.25f, 0.72f, 0.3f);
        public string notes = "";
        public float End => start + duration;
    }

    [Serializable]
    public class FilmRecordingClip
    {
        public string id = "";
        public string recordingId = "";
        public string name = "";
        public float start;
        public float trimIn;
        public float trimOut = -1f;
        public float speed = 1f;
        public bool visible = true;
        public bool muted;
        public float volume = 1f;
        public Color color = new Color(0.32f, 0.38f, 0.85f);
        public List<int> hiddenTracks = new List<int>();

        public float SourceEnd(float recordingDuration) => trimOut < 0f ? recordingDuration : Mathf.Min(trimOut, recordingDuration);
        public float Length(float recordingDuration) => Mathf.Max(0f, SourceEnd(recordingDuration) - trimIn) / Mathf.Max(0.01f, speed);
        public float End(float recordingDuration) => start + Length(recordingDuration);

        public bool ToRecordingTime(float movieTime, float recordingDuration, out float recordingTime)
        {
            recordingTime = trimIn + (movieTime - start) * Mathf.Max(0.01f, speed);
            return movieTime >= start && movieTime <= End(recordingDuration);
        }
    }

    [Serializable]
    public class FilmSoundClip
    {
        public string id = "";
        public string name = "";
        public string file = "";
        public float start;
        public float trimIn;
        public float trimOut = -1f;
        public float volume = 1f;
        public float fadeIn;
        public float fadeOut;
        public bool muted;
        public bool loop;
        public Color color = new Color(0.85f, 0.75f, 0.2f);
        public string generatedBy = "";
        [NonSerialized] public float sourceLength;
    }

    [Serializable]
    public class FilmAttachment
    {
        public string ownerId = "";
        public int trackId = -1;
        public int node = -1;
        public bool followRotation = true;
        public bool IsSet => !string.IsNullOrEmpty(ownerId);
    }

    [Serializable]
    public class FilmCameraData
    {
        public string id = "";
        public string name = "Camera";
        public FilmVec3Curve position = new FilmVec3Curve("Position", Vector3.zero);
        public FilmQuatCurve rotation = new FilmQuatCurve("Rotation", Quaternion.identity);
        public FilmCurve fov = new FilmCurve("Field Of View", 60f);
        public FilmCurve roll = new FilmCurve("Roll", 0f);
        public FilmCurve focusDistance = new FilmCurve("Focus Distance", 5f);
        public FilmCurve aperture = new FilmCurve("Aperture", 5.6f);
        public FilmCurve shake = new FilmCurve("Shake", 0f);
        public FilmCurve shakeFrequency = new FilmCurve("Shake Frequency", 6f);
        public float nearClip = 0.03f;
        public float farClip = 5000f;
        public bool depthOfField;
        public FilmAttachment attach = new FilmAttachment();
        public FilmAttachment lookAt = new FilmAttachment();
        public Color gizmoColor = new Color(1f, 0.65f, 0.1f);
    }

    [Serializable]
    public class FilmLightData
    {
        public string id = "";
        public string name = "Light";
        public LightType type = LightType.Point;
        public FilmVec3Curve position = new FilmVec3Curve("Position", Vector3.zero);
        public FilmQuatCurve rotation = new FilmQuatCurve("Rotation", Quaternion.identity);
        public FilmColorCurve color = new FilmColorCurve("Color", Color.white);
        public FilmCurve intensity = new FilmCurve("Intensity", 2f);
        public FilmCurve range = new FilmCurve("Range", 10f);
        public FilmCurve spotAngle = new FilmCurve("Spot Angle", 45f);
        public FilmCurve innerSpotAngle = new FilmCurve("Inner Spot Angle", 25f);
        public FilmCurve on = new FilmCurve("On", 1f);
        public FilmCurve flicker = new FilmCurve("Flicker", 0f);
        public LightShadows shadows = LightShadows.Soft;
        public float shadowStrength = 1f;
        public FilmAttachment attach = new FilmAttachment();
    }

    [Serializable]
    public class FilmEnvironment
    {
        public bool freezeWorld = true;
        public bool hideLiveEntities = true;
        public bool overrideAmbient;
        public FilmColorCurve ambient = new FilmColorCurve("Ambient", new Color(0.4f, 0.42f, 0.48f));
        public FilmCurve ambientIntensity = new FilmCurve("Ambient Intensity", 1f);
        public bool overrideFog;
        public FilmColorCurve fogColor = new FilmColorCurve("Fog Color", new Color(0.55f, 0.6f, 0.68f));
        public FilmCurve fogDensity = new FilmCurve("Fog Density", 0.01f);
        public bool overrideBackground;
        public FilmColorCurve background = new FilmColorCurve("Background", Color.black);
        public bool dimMapLights;
        public FilmCurve mapLightScale = new FilmCurve("Map Light Scale", 1f);
    }

    [Serializable]
    public class FilmEffects
    {
        public bool enabled = true;
        public int tonemapping = 2;
        public FilmCurve exposure = new FilmCurve("Exposure", 0f);
        public FilmCurve contrast = new FilmCurve("Contrast", 0f);
        public FilmCurve saturation = new FilmCurve("Saturation", 0f);
        public FilmCurve hueShift = new FilmCurve("Hue Shift", 0f);
        public FilmCurve temperature = new FilmCurve("Temperature", 0f);
        public FilmCurve tint = new FilmCurve("Tint", 0f);
        public FilmColorCurve colorFilter = new FilmColorCurve("Color Filter", Color.white);
        public FilmCurve bloomIntensity = new FilmCurve("Bloom Intensity", 0.4f);
        public FilmCurve bloomThreshold = new FilmCurve("Bloom Threshold", 1f);
        public FilmCurve bloomScatter = new FilmCurve("Bloom Scatter", 0.7f);
        public FilmCurve vignette = new FilmCurve("Vignette", 0.2f);
        public FilmCurve vignetteSmoothness = new FilmCurve("Vignette Smoothness", 0.4f);
        public FilmCurve grain = new FilmCurve("Film Grain", 0f);
        public FilmCurve chromaticAberration = new FilmCurve("Chromatic Aberration", 0f);
        public FilmCurve lensDistortion = new FilmCurve("Lens Distortion", 0f);
        public FilmCurve motionBlur = new FilmCurve("Motion Blur", 0f);
        public FilmCurve letterbox = new FilmCurve("Letterbox Aspect", 0f);
        public FilmColorCurve fade = new FilmColorCurve("Fade", new Color(0f, 0f, 0f, 0f));
    }

    [Serializable]
    public class FilmTitle
    {
        public string id = "";
        public string text = "Title";
        public float start;
        public float duration = 3f;
        public float fadeIn = 0.5f;
        public float fadeOut = 0.5f;
        public Vector2 position = new Vector2(0.5f, 0.5f);
        public float size = 0.08f;
        public Color color = Color.white;
        public bool shadow = true;
        public int align = 1;

        public float AlphaAt(float t)
        {
            if (t < start || t > start + duration) return 0f;
            float a = 1f;
            if (fadeIn > 0f) a = Mathf.Min(a, (t - start) / fadeIn);
            if (fadeOut > 0f) a = Mathf.Min(a, (start + duration - t) / fadeOut);
            return Mathf.Clamp01(a) * color.a;
        }
    }

    [Serializable]
    public class FilmMarker
    {
        public float time;
        public string label = "";
        public Color color = new Color(0.4f, 0.6f, 1f);
    }

    [Serializable]
    public class FilmBoneChannel
    {
        public string ownerId = "";
        public int trackId = -1;
        public int node;
        public string nodeName = "";
        public bool additive = true;
        public FilmVec3Curve position = new FilmVec3Curve("Position", Vector3.zero);
        public FilmQuatCurve rotation = new FilmQuatCurve("Rotation", Quaternion.identity);
        public FilmVec3Curve scale = new FilmVec3Curve("Scale", Vector3.one);

        public bool Matches(string owner, int track, int nodeIndex) => ownerId == owner && trackId == track && node == nodeIndex;
    }

    [Serializable]
    public class FilmPuppetData
    {
        public string id = "";
        public string name = "Puppet";
        public string sourceKey = "";
        public FilmTrackKind kind = FilmTrackKind.Generic;
        public string templateFile = "";
        public float visibleFrom;
        public float visibleTo = -1f;
        public bool visible = true;
        public FilmVec3Curve rootPosition = new FilmVec3Curve("Position", Vector3.zero);
        public FilmQuatCurve rootRotation = new FilmQuatCurve("Rotation", Quaternion.identity);
        public FilmCurve rootScale = new FilmCurve("Scale", 1f);
        public FilmColorCurve tint = new FilmColorCurve("Tint", Color.white);
        public List<FilmMotionClip> motions = new List<FilmMotionClip>();
        public List<FilmSwitch> switches = new List<FilmSwitch>();

        public FilmSwitch FindSwitch(string name) => switches?.Find(s => s.name == name);

        public FilmSwitch Switch(string name)
        {
            switches ??= new List<FilmSwitch>();
            var found = FindSwitch(name);
            if (found == null) switches.Add(found = new FilmSwitch { name = name });
            return found;
        }
    }

    [Serializable]
    public class FilmSwitchKey
    {
        public float time;
        public bool on;
    }

    [Serializable]
    public class FilmSwitch
    {
        public string name = "";
        public bool startOn;
        public List<FilmSwitchKey> keys = new List<FilmSwitchKey>();

        public bool StateAt(float t, out float sinceChange, out float onSeconds)
        {
            bool state = startOn;
            float changedAt = float.NegativeInfinity, from = 0f;
            onSeconds = 0f;
            foreach (var key in Sorted())
            {
                if (key.time > t) break;
                if (key.on == state) continue;
                if (state) onSeconds += Mathf.Max(0f, key.time - from);
                state = key.on;
                from = key.time;
                changedAt = key.time;
            }
            if (state) onSeconds += Mathf.Max(0f, t - from);
            sinceChange = float.IsNegativeInfinity(changedAt) ? 1000f : t - changedAt;
            return state;
        }

        public bool StateAt(float t) => StateAt(t, out _, out _);

        public void Set(float t, bool on)
        {
            keys ??= new List<FilmSwitchKey>();
            keys.RemoveAll(k => Mathf.Abs(k.time - t) < 0.0005f);
            keys.Add(new FilmSwitchKey { time = Mathf.Max(0f, t), on = on });
            keys.Sort((a, b) => a.time.CompareTo(b.time));
            bool state = startOn;
            keys.RemoveAll(k =>
            {
                if (k.on == state) return true;
                state = k.on;
                return false;
            });
        }

        public List<(float time, bool on)> Changes()
        {
            var list = new List<(float, bool)>();
            bool state = startOn;
            if (startOn) list.Add((0f, true));
            foreach (var key in Sorted())
            {
                if (key.on == state) continue;
                state = key.on;
                list.Add((key.time, key.on));
            }
            return list;
        }

        private List<FilmSwitchKey> Sorted()
        {
            keys ??= new List<FilmSwitchKey>();
            for (int i = 1; i < keys.Count; i++)
                if (keys[i].time < keys[i - 1].time) { keys.Sort((a, b) => a.time.CompareTo(b.time)); break; }
            return keys;
        }
    }

    [Serializable]
    public class FilmMotionClip
    {
        public string id = "";
        public string clipName = "";
        public float start;
        public float duration = -1f;
        public float clipOffset;
        public float speed = 1f;
        public bool loop = true;
        public float blendIn = 0.25f;
        public float weight = 1f;
        public bool muted;
        public Color color = new Color(0.85f, 0.55f, 0.25f);

        public float Length(float clipLength) =>
            duration > 0f ? duration : Mathf.Max(0.05f, (clipLength > 0f ? clipLength - clipOffset : 1f) / Mathf.Max(0.01f, speed));

        public float End(float clipLength) => start + Length(clipLength);

        public float ClipTime(float movieTime, float clipLength)
        {
            float local = clipOffset + Mathf.Max(0f, movieTime - start) * speed;
            if (clipLength <= 0f) return local;
            if (loop) return Mathf.Repeat(local, clipLength);
            return Mathf.Min(local, clipLength);
        }
    }

    [Serializable]
    public class FilmMapCue
    {
        public string id = "";
        public string mapId = "";
        public string title = "";
        public float start;
        public bool muted;
    }

    [Serializable]
    public class FilmYouTubeSettings
    {
        public string title = "";
        public string description = "Made with the GPhys Filmmaker.";
        public string tags = "Gorilla Tag, GPhys";
        public string privacy = "private";
        public bool madeForKids;
        public string categoryId = "20";
        public bool uploadAfterExport;
        public string lastVideoId = "";
    }

    [Serializable]
    public class FilmViewState
    {
        public float playhead;
        public float viewStart;
        public float viewEnd = 30f;
        public Vector3 workCameraPosition = new Vector3(0f, 2f, -4f);
        public Vector3 workCameraEuler = new Vector3(10f, 0f, 0f);
        public float workCameraFov = 70f;
        public float workCameraSpeed = 4f;
    }

    [Serializable]
    public class FilmProject
    {
        public const int CurrentFormat = 1;

        public int formatVersion = CurrentFormat;
        public string name = "Untitled";
        public string created = "";
        public string modified = "";
        public string notes = "";
        public float duration = 30f;
        public int nextId;
        public FilmRenderSettings render = new FilmRenderSettings();
        public FilmRecordSettings record = new FilmRecordSettings();
        public FilmEnvironment environment = new FilmEnvironment();
        public FilmEffects effects = new FilmEffects();
        public FilmViewState view = new FilmViewState();
        public List<FilmRecordingRef> recordings = new List<FilmRecordingRef>();
        public List<FilmShot> shots = new List<FilmShot>();
        public List<FilmRecordingClip> clips = new List<FilmRecordingClip>();
        public List<FilmSoundClip> sounds = new List<FilmSoundClip>();
        public List<FilmCameraData> cameras = new List<FilmCameraData>();
        public List<FilmLightData> lights = new List<FilmLightData>();
        public List<FilmPuppetData> puppets = new List<FilmPuppetData>();
        public List<FilmBoneChannel> bones = new List<FilmBoneChannel>();
        public List<FilmTitle> titles = new List<FilmTitle>();
        public List<FilmMarker> markers = new List<FilmMarker>();
        public string startMapId = "";
        public string startMapTitle = "";
        public List<FilmMapCue> mapCues = new List<FilmMapCue>();
        public FilmYouTubeSettings youtube = new FilmYouTubeSettings();

        public string NewId(string prefix) => prefix + (++nextId).ToString(System.Globalization.CultureInfo.InvariantCulture);

        public FilmRecordingRef FindRecording(string id) => recordings.Find(r => r.id == id);
        public FilmCameraData FindCamera(string id) => string.IsNullOrEmpty(id) ? null : cameras.Find(c => c.id == id);
        public FilmLightData FindLight(string id) => lights.Find(l => l.id == id);
        public FilmRecordingClip FindClip(string id) => clips.Find(c => c.id == id);
        public FilmPuppetData FindPuppet(string id) => puppets.Find(p => p.id == id);

        public void ShiftPuppet(FilmPuppetData set, float delta)
        {
            if (set == null || Mathf.Abs(delta) < 1e-6f) return;
            const float all = float.MaxValue;
            set.visibleFrom += delta;
            if (set.visibleTo >= 0f) set.visibleTo = Mathf.Max(0f, set.visibleTo + delta);
            foreach (var ch in set.rootPosition.Channels()) ch.ShiftKeys(-all, all, delta);
            set.rootRotation.ShiftKeys(-all, all, delta);
            set.rootScale.ShiftKeys(-all, all, delta);
            foreach (var ch in set.tint.Channels()) ch.ShiftKeys(-all, all, delta);
            foreach (var bone in bones)
            {
                if (bone.ownerId != set.id) continue;
                foreach (var ch in bone.position.Channels()) ch.ShiftKeys(-all, all, delta);
                bone.rotation.ShiftKeys(-all, all, delta);
                foreach (var ch in bone.scale.Channels()) ch.ShiftKeys(-all, all, delta);
            }
            foreach (var motion in set.motions) motion.start += delta;
        }

        public FilmMotionClip FindMotion(string id, out FilmPuppetData owner)
        {
            foreach (var puppet in puppets)
            {
                var motion = puppet.motions?.Find(m => m.id == id);
                if (motion != null) { owner = puppet; return motion; }
            }
            owner = null;
            return null;
        }

        public FilmMapCue FindMapCue(string id) => string.IsNullOrEmpty(id) ? null : mapCues.Find(c => c.id == id);

        public FilmMapCue MapCueAt(float t)
        {
            FilmMapCue best = null;
            foreach (var cue in mapCues)
                if (!cue.muted && cue.start <= t + 1e-5f && (best == null || cue.start >= best.start)) best = cue;
            return best;
        }

        public string MapAt(float t) => MapCueAt(t)?.mapId ?? startMapId ?? "";

        public float MapCueEnd(FilmMapCue cue)
        {
            float end = Mathf.Max(duration, cue.start);
            foreach (var other in mapCues)
                if (other != cue && !other.muted && other.start > cue.start && other.start < end) end = other.start;
            return end;
        }

        public FilmShot ShotAt(float t)
        {
            FilmShot best = null;
            foreach (var shot in shots)
                if (t >= shot.start && t < shot.End && (best == null || shot.start >= best.start)) best = shot;
            return best;
        }

        public FilmBoneChannel FindBone(string owner, int track, int node) => bones.Find(b => b.Matches(owner, track, node));

        public FilmBoneChannel GetOrAddBone(string owner, int track, int node, string nodeName, bool additive)
        {
            var bone = FindBone(owner, track, node);
            if (bone != null) return bone;
            bone = new FilmBoneChannel { ownerId = owner, trackId = track, node = node, nodeName = nodeName ?? "", additive = additive };
            bones.Add(bone);
            return bone;
        }

        public float ContentEnd()
        {
            float end = 0f;
            foreach (var puppet in puppets)
            {
                if (puppet.motions == null) continue;
                foreach (var motion in puppet.motions)
                    end = Mathf.Max(end, motion.End(FilmMotionLibrary.ClipLength(puppet.sourceKey, motion.clipName)));
            }
            foreach (var shot in shots) end = Mathf.Max(end, shot.End);
            foreach (var clip in clips)
            {
                var recording = FindRecording(clip.recordingId);
                if (recording != null) end = Mathf.Max(end, clip.End(recording.duration));
            }
            foreach (var sound in sounds)
                end = Mathf.Max(end, sound.start + Mathf.Max(0f, (sound.trimOut < 0f ? sound.sourceLength : sound.trimOut) - sound.trimIn));
            foreach (var title in titles) end = Mathf.Max(end, title.start + title.duration);
            foreach (var cue in mapCues) end = Mathf.Max(end, cue.start);
            return end;
        }

        public void RemoveClip(string clipId)
        {
            clips.RemoveAll(c => c.id == clipId);
            bones.RemoveAll(b => b.ownerId == clipId);
            foreach (var camera in cameras)
            {
                if (camera.attach.ownerId == clipId) camera.attach = new FilmAttachment();
                if (camera.lookAt.ownerId == clipId) camera.lookAt = new FilmAttachment();
            }
            foreach (var light in lights)
                if (light.attach.ownerId == clipId) light.attach = new FilmAttachment();
        }

        public void RemovePuppet(string puppetId)
        {
            puppets.RemoveAll(p => p.id == puppetId);
            bones.RemoveAll(b => b.ownerId == puppetId);
        }

        public void RemoveCamera(string cameraId)
        {
            cameras.RemoveAll(c => c.id == cameraId);
            foreach (var shot in shots)
                if (shot.cameraId == cameraId) shot.cameraId = "";
        }

        public string ToJson() => FilmJson.ToJson(this);

        public static FilmProject FromJson(string json)
        {
            var project = FilmJson.FromJson<FilmProject>(json) ?? throw new FormatException("Project file is empty.");
            if (project.formatVersion > CurrentFormat)
                throw new FormatException($"Project format {project.formatVersion} is newer than this Filmmaker ({CurrentFormat}).");
            project.Repair();
            return project;
        }

        public void Repair()
        {
            render ??= new FilmRenderSettings();
            record ??= new FilmRecordSettings();
            environment ??= new FilmEnvironment();
            effects ??= new FilmEffects();
            view ??= new FilmViewState();
            recordings ??= new List<FilmRecordingRef>();
            shots ??= new List<FilmShot>();
            clips ??= new List<FilmRecordingClip>();
            sounds ??= new List<FilmSoundClip>();
            cameras ??= new List<FilmCameraData>();
            lights ??= new List<FilmLightData>();
            puppets ??= new List<FilmPuppetData>();
            bones ??= new List<FilmBoneChannel>();
            titles ??= new List<FilmTitle>();
            markers ??= new List<FilmMarker>();
            mapCues ??= new List<FilmMapCue>();
            startMapId ??= "";
            startMapTitle ??= "";
            youtube ??= new FilmYouTubeSettings();
            foreach (var cue in mapCues)
            {
                cue.mapId ??= "";
                cue.title ??= "";
                cue.start = Mathf.Max(0f, cue.start);
            }
            foreach (var clip in clips) clip.hiddenTracks ??= new List<int>();
            foreach (var puppet in puppets)
            {
                puppet.motions ??= new List<FilmMotionClip>();
                puppet.switches ??= new List<FilmSwitch>();
                foreach (var sw in puppet.switches) sw.keys ??= new List<FilmSwitchKey>();
                puppet.switches.RemoveAll(sw => sw == null);
                puppet.tint ??= new FilmColorCurve("Tint", Color.white);
            }
            foreach (var camera in cameras)
            {
                camera.attach ??= new FilmAttachment();
                camera.lookAt ??= new FilmAttachment();
            }
            foreach (var light in lights) light.attach ??= new FilmAttachment();
            render.width = Mathf.Clamp(render.width & ~1, 16, 8192);
            render.height = Mathf.Clamp(render.height & ~1, 16, 8192);
            render.fps = Mathf.Clamp(render.fps, 1f, 240f);
            render.motionBlurSamples = Mathf.Clamp(render.motionBlurSamples, 1, 64);
            render.supersample = Mathf.Clamp(render.supersample, 1, 4);
            record.sampleRate = Mathf.Clamp(record.sampleRate, 5f, 120f);
            duration = Mathf.Max(1f, duration);
        }
    }

    public enum FilmTrackKind : byte
    {
        Generic,
        Npc,
        Player,
        Prop,
        Effect,
        Vehicle,
        Weapon,
        Camera,
        Decal,
        Ragdoll,
        Light
    }

    public enum FilmTrackEnd : byte
    {
        RecordingStopped,
        Destroyed,
        Disabled
    }

    public enum FilmRendererKind : byte
    {
        Mesh,
        Skinned,
        Particle,
        Line,
        Trail,
        Other
    }

    public struct FilmBoolEvent
    {
        public int frame;
        public bool value;
        public FilmBoolEvent(int f, bool v) { frame = f; value = v; }
    }

    public struct FilmFloatEvent
    {
        public int frame;
        public float value;
        public FilmFloatEvent(int f, float v) { frame = f; value = v; }
    }

    public struct FilmMaterialEvent
    {
        public int frame;
        public int[] palette;
    }

    public struct FilmBlendEvent
    {
        public int frame;
        public int index;
        public float weight;
    }

    internal struct FilmEyeEvent
    {
        internal int frame;
        internal bool hasTarget;
        internal Vector3 target, origin, forward, up;
        static readonly int Target = Shader.PropertyToID("_Target"), Origin = Shader.PropertyToID("_Origin"),
            Forward = Shader.PropertyToID("_Forward"), Up = Shader.PropertyToID("_Up");

        internal static void Capture(Renderer renderer, MaterialPropertyBlock block, FilmRendererData record, int frame)
        {
            if (!(renderer is SkinnedMeshRenderer) || !renderer.HasPropertyBlock()) return;
            renderer.GetPropertyBlock(block);
            if (!block.HasVector(Target) || !block.HasVector(Origin) || !block.HasVector(Forward) || !block.HasVector(Up)) return;
            Vector4 point = block.GetVector(Target);
            var sample = new FilmEyeEvent
            {
                frame = frame, hasTarget = point.w != 0,
                target = point.w != 0 ? renderer.transform.InverseTransformPoint(point) : Vector3.zero,
                origin = block.GetVector(Origin), forward = block.GetVector(Forward), up = block.GetVector(Up)
            };
            var eyes = record.eyes ??= new List<FilmEyeEvent>();
            if (eyes.Count > 0)
            {
                var last = eyes[eyes.Count - 1];
                if (last.hasTarget == sample.hasTarget && last.target == sample.target && last.origin == sample.origin &&
                    last.forward == sample.forward && last.up == sample.up) return;
            }
            eyes.Add(sample);
        }

        internal void Apply(Renderer renderer, MaterialPropertyBlock block)
        {
            renderer.GetPropertyBlock(block);
            Vector4 point = hasTarget ? (Vector4)renderer.transform.TransformPoint(target) : Vector4.zero;
            point.w = hasTarget ? 1 : 0;
            block.SetVector(Target, point);
            block.SetVector(Origin, origin);
            block.SetVector(Forward, forward);
            block.SetVector(Up, up);
            renderer.SetPropertyBlock(block);
        }
    }

    public struct FilmLightEvent
    {
        public int frame;
        public bool enabled;
        public float intensity;
        public float range;
        public float spotAngle;
        public Color color;
    }

    public enum FilmParticleState : byte
    {
        Stopped,
        Playing,
        StoppedEmitting
    }

    public struct FilmParticleEvent
    {
        public int frame;
        public FilmParticleState state;
    }

    public struct FilmLineEvent
    {
        public int frame;
        public Vector3[] points;
    }

    public sealed class FilmNodeData
    {
        public string name = "";
        public int parent = -1;
        public int subtreeEnd;
        public int layer;
        public Vector3 restPos;
        public Quaternion restRot = Quaternion.identity;
        public Vector3 restScale = Vector3.one;
        public bool restActive = true;
        public List<float> pos;
        public List<short> rot;
        public List<float> scale;
        public List<FilmBoolEvent> active;
        public int lostFrame = -1;

        public int PosFrames => pos == null ? 0 : pos.Count / 3;
        public int RotFrames => rot == null ? 0 : rot.Count / 4;
        public int ScaleFrames => scale == null ? 0 : scale.Count / 3;

        public Vector3 GetPos(int f)
        {
            if (pos == null) return restPos;
            int n = PosFrames;
            if (n == 0) return restPos;
            f = Mathf.Clamp(f, 0, n - 1) * 3;
            return new Vector3(pos[f], pos[f + 1], pos[f + 2]);
        }

        public Quaternion GetRot(int f)
        {
            if (rot == null) return restRot;
            int n = RotFrames;
            if (n == 0) return restRot;
            f = Mathf.Clamp(f, 0, n - 1) * 4;
            return FilmQuatCurve.Normalize(new Quaternion(rot[f] / 32767f, rot[f + 1] / 32767f, rot[f + 2] / 32767f, rot[f + 3] / 32767f));
        }

        public Vector3 GetScale(int f)
        {
            if (scale == null) return restScale;
            int n = ScaleFrames;
            if (n == 0) return restScale;
            f = Mathf.Clamp(f, 0, n - 1) * 3;
            return new Vector3(scale[f], scale[f + 1], scale[f + 2]);
        }

        public static void PackRotation(List<short> list, Quaternion q)
        {
            q = FilmQuatCurve.Normalize(q);
            if (q.w < 0f) q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
            list.Add((short)Mathf.RoundToInt(q.x * 32767f));
            list.Add((short)Mathf.RoundToInt(q.y * 32767f));
            list.Add((short)Mathf.RoundToInt(q.z * 32767f));
            list.Add((short)Mathf.RoundToInt(q.w * 32767f));
        }

        public bool ActiveAt(int f)
        {
            if (lostFrame >= 0 && f >= lostFrame) return false;
            return FilmEvents.BoolAt(active, f, restActive);
        }
    }

    public sealed class FilmRendererData
    {
        public int node;
        public FilmRendererKind kind;
        public bool restEnabled = true;
        public int[] restMaterials = Array.Empty<int>();
        public List<FilmBoolEvent> enabled;
        public List<FilmMaterialEvent> materials;
        public List<FilmBlendEvent> blendShapes;
        public float[] restBlendShapes;
        internal List<FilmEyeEvent> eyes;
    }

    public sealed class FilmLightRecord
    {
        public int node;
        public FilmLightEvent rest;
        public List<FilmLightEvent> events;

        public FilmLightEvent At(int f)
        {
            if (events == null || events.Count == 0 || f < events[0].frame) return rest;
            int i = FilmEvents.LastAtOrBefore(events, f, e => e.frame);
            return i < 0 ? rest : events[i];
        }
    }

    public sealed class FilmParticleRecord
    {
        public int node;
        public uint seed;
        public bool topLevel = true;
        public FilmParticleState restState;
        public List<FilmParticleEvent> events;
    }

    public sealed class FilmLineRecord
    {
        public int node;
        public bool worldSpace;
        public Vector3[] restPoints = Array.Empty<Vector3>();
        public List<FilmLineEvent> events;
    }

    public sealed class FilmTrackData
    {
        public int id;
        public FilmTrackKind kind;
        public string label = "";
        public string sourceKey = "";
        public uint structureHash;
        public int startFrame;
        public int endFrame;
        public FilmTrackEnd endReason;
        public int parentTrack = -1;
        public List<FilmNodeData> nodes = new List<FilmNodeData>();
        public List<FilmRendererData> renderers = new List<FilmRendererData>();
        public List<FilmLightRecord> lights = new List<FilmLightRecord>();
        public List<FilmParticleRecord> particles = new List<FilmParticleRecord>();
        public List<FilmLineRecord> lines = new List<FilmLineRecord>();
        public List<FilmSurfaceRecord> surfaces = new List<FilmSurfaceRecord>();
        public List<FilmFloatEvent> fov;

        public int FrameCount => endFrame - startFrame;
        public bool Contains(int frame) => frame >= startFrame && frame < endFrame;

        public int FindNode(string nodeName)
        {
            for (int i = 0; i < nodes.Count; i++)
                if (nodes[i].name == nodeName) return i;
            return -1;
        }

        public string NodePath(int index)
        {
            var parts = new List<string>();
            for (int i = index; i >= 0 && i < nodes.Count; i = nodes[i].parent) parts.Add(nodes[i].name);
            parts.Reverse();
            return string.Join("/", parts);
        }

        public static uint ComputeStructureHash(IList<FilmNodeData> nodes)
        {
            unchecked
            {
                uint hash = 2166136261u;
                for (int i = 0; i < nodes.Count; i++)
                {
                    var node = nodes[i];
                    if (i > 0) foreach (char c in node.name) hash = (hash ^ c) * 16777619u;
                    hash = (hash ^ (uint)(node.parent + 1)) * 16777619u;
                }
                return hash;
            }
        }
    }

    public sealed class FilmAudioClipInfo
    {
        public string key = "";
        public string name = "";
        public int frequency;
        public int channels;
        public int samples;
        [NonSerialized] public AudioClip clip;
        [NonSerialized] public float[] data;

        public float Length => frequency <= 0 ? 0f : samples / (float)frequency;

        public AudioClip EnsureClip()
        {
            if (clip != null || data == null || data.Length == 0) return clip;
            try
            {
                clip = AudioClip.Create(string.IsNullOrEmpty(name) ? key : name, Mathf.Max(1, samples), Mathf.Max(1, channels), Mathf.Max(1, frequency), false);
                clip.SetData(data, 0);
            }
            catch (Exception e)
            {
                Log.Warn("[GPhys Filmmaker] Could not make a playable sound for " + name + ": " + e.Message);
                clip = null;
            }
            return clip;
        }

        public static string KeyFor(AudioClip clip) => clip == null ? "" : clip.name + "#" + clip.samples + "#" + clip.channels;
    }

    public sealed class FilmAudioEvent
    {
        public float time;
        public float stopTime = -1f;
        public string clip = "";
        public float clipOffset;
        public float volume = 1f;
        public float pitch = 1f;
        public float spatialBlend;
        public float panStereo;
        public float minDistance = 1f;
        public float maxDistance = 500f;
        public AudioRolloffMode rolloff = AudioRolloffMode.Logarithmic;
        public bool loop;
        public int track = -1;
        public int node = -1;
        public Vector3 position;
    }

    internal static class FilmEvents
    {
        internal static int LastAtOrBefore<T>(List<T> list, int frame, Func<T, int> frameOf)
        {
            int lo = 0, hi = list.Count - 1, best = -1;
            while (lo <= hi)
            {
                int mid = (lo + hi) >> 1;
                if (frameOf(list[mid]) <= frame) { best = mid; lo = mid + 1; }
                else hi = mid - 1;
            }
            return best;
        }

        internal static bool BoolAt(List<FilmBoolEvent> list, int frame, bool rest)
        {
            if (list == null || list.Count == 0 || frame < list[0].frame) return rest;
            int lo = 0, hi = list.Count - 1, best = -1;
            while (lo <= hi)
            {
                int mid = (lo + hi) >> 1;
                if (list[mid].frame <= frame) { best = mid; lo = mid + 1; }
                else hi = mid - 1;
            }
            return best < 0 ? rest : list[best].value;
        }
    }

    public sealed class FilmRecording
    {
        private static readonly byte[] Magic = Encoding.ASCII.GetBytes("GFREC");
        public const int FormatVersion = 3;

        public string id = "";
        public string name = "";
        public string sceneName = "";
        public string created = "";
        public float sampleRate = 30f;
        public readonly List<float> frameTimes = new List<float>();
        public readonly List<FilmTrackData> tracks = new List<FilmTrackData>();
        public readonly List<FilmAudioEvent> audioEvents = new List<FilmAudioEvent>();
        public readonly List<FilmAudioClipInfo> audioClips = new List<FilmAudioClipInfo>();
        public readonly List<string> materialNames = new List<string>();
        public readonly List<Material> materials = new List<Material>();
        public string liveMixPath = "";

        public int FrameCount => frameTimes.Count;
        public float Duration => frameTimes.Count == 0 ? 0f : frameTimes[frameTimes.Count - 1];

        public FilmTrackData FindTrack(int trackId)
        {
            foreach (var track in tracks)
                if (track.id == trackId) return track;
            return null;
        }

        public FilmAudioClipInfo FindClip(string key) => audioClips.Find(c => c.key == key);

        public void Locate(float t, out int frame, out int next, out float alpha)
        {
            int count = frameTimes.Count;
            if (count == 0) { frame = next = 0; alpha = 0f; return; }
            if (t <= frameTimes[0]) { frame = next = 0; alpha = 0f; return; }
            if (t >= frameTimes[count - 1]) { frame = next = count - 1; alpha = 0f; return; }
            int lo = 0, hi = count - 2;
            while (lo < hi)
            {
                int mid = (lo + hi + 1) >> 1;
                if (frameTimes[mid] <= t) lo = mid; else hi = mid - 1;
            }
            frame = lo;
            next = lo + 1;
            float span = frameTimes[next] - frameTimes[frame];
            alpha = span <= 1e-6f ? 0f : Mathf.Clamp01((t - frameTimes[frame]) / span);
        }

        public int IndexOfMaterial(Material material)
        {
            int index = materials.IndexOf(material);
            if (index >= 0) return index;
            materials.Add(material);
            materialNames.Add(material == null ? "" : material.name);
            return materials.Count - 1;
        }

        public long EstimateBytes()
        {
            long bytes = frameTimes.Count * 4L;
            foreach (var track in tracks)
            {
                foreach (var node in track.nodes)
                    bytes += (node.pos?.Count ?? 0) * 4L + (node.rot?.Count ?? 0) * 2L + (node.scale?.Count ?? 0) * 4L + 64;
                foreach (var surface in track.surfaces)
                    foreach (var frame in surface.frames)
                    {
                        bytes += (frame.texture?.Length ?? 0) + (frame.properties?.Length ?? 0) * 64L;
                        var mesh = frame.mesh;
                        if (mesh == null) continue;
                        bytes += (mesh.positions.Length + mesh.normals.Length) * 12L +
                            (mesh.tangents.Length + mesh.uv0.Length + mesh.uv1.Length + mesh.colors.Length) * 16L;
                        foreach (var indices in mesh.submeshes) bytes += indices.Length * 4L;
                    }
            }
            return bytes;
        }

        public void Save(string path)
        {
            string directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
            string temp = path + ".tmp";
            using (var file = File.Create(temp))
            {
                file.Write(Magic, 0, Magic.Length);
                var header = new BinaryWriter(file, Encoding.UTF8, true);
                header.Write(FormatVersion);
                header.Flush();
                using var gzip = new GZipStream(file, System.IO.Compression.CompressionLevel.Fastest, true);
                using var w = new BinaryWriter(gzip, Encoding.UTF8, true);
                Write(w);
            }
            if (File.Exists(path)) File.Delete(path);
            File.Move(temp, path);
        }

        public static FilmRecording Load(string path)
        {
            using var file = File.OpenRead(path);
            var magic = new byte[Magic.Length];
            if (file.Read(magic, 0, magic.Length) != magic.Length || Encoding.ASCII.GetString(magic) != "GFREC")
                throw new InvalidDataException("Not a GPhys Filmmaker recording.");
            var header = new BinaryReader(file, Encoding.UTF8, true);
            int version = header.ReadInt32();
            if (version > FormatVersion) throw new InvalidDataException($"Recording format {version} is newer than this Filmmaker.");
            using var gzip = new GZipStream(file, CompressionMode.Decompress, true);
            using var r = new BinaryReader(gzip, Encoding.UTF8, true);
            var recording = new FilmRecording();
            recording.Read(r, version);
            return recording;
        }

        private void Write(BinaryWriter w)
        {
            w.Write(id); w.Write(name); w.Write(sceneName); w.Write(created); w.Write(sampleRate);
            w.Write(frameTimes.Count);
            foreach (float t in frameTimes) w.Write(t);
            w.Write(materialNames.Count);
            foreach (string m in materialNames) w.Write(m ?? "");
            w.Write(audioClips.Count);
            foreach (var clip in audioClips)
            {
                w.Write(clip.key); w.Write(clip.name); w.Write(clip.frequency); w.Write(clip.channels); w.Write(clip.samples);
            }
            w.Write(audioEvents.Count);
            foreach (var e in audioEvents)
            {
                w.Write(e.time); w.Write(e.stopTime); w.Write(e.clip); w.Write(e.clipOffset); w.Write(e.volume); w.Write(e.pitch);
                w.Write(e.spatialBlend); w.Write(e.panStereo); w.Write(e.minDistance); w.Write(e.maxDistance); w.Write((byte)e.rolloff);
                w.Write(e.loop); w.Write(e.track); w.Write(e.node); WriteVec(w, e.position);
            }
            w.Write(tracks.Count);
            foreach (var track in tracks) WriteTrack(w, track);
        }

        private void Read(BinaryReader r, int version)
        {
            id = r.ReadString(); name = r.ReadString(); sceneName = r.ReadString(); created = r.ReadString(); sampleRate = r.ReadSingle();
            int frames = CheckedCount(r.ReadInt32());
            for (int i = 0; i < frames; i++) frameTimes.Add(r.ReadSingle());
            int materialCount = CheckedCount(r.ReadInt32());
            for (int i = 0; i < materialCount; i++) { materialNames.Add(r.ReadString()); materials.Add(null); }
            int clipCount = CheckedCount(r.ReadInt32());
            for (int i = 0; i < clipCount; i++)
                audioClips.Add(new FilmAudioClipInfo { key = r.ReadString(), name = r.ReadString(), frequency = r.ReadInt32(), channels = r.ReadInt32(), samples = r.ReadInt32() });
            int eventCount = CheckedCount(r.ReadInt32());
            for (int i = 0; i < eventCount; i++)
            {
                audioEvents.Add(new FilmAudioEvent
                {
                    time = r.ReadSingle(), stopTime = r.ReadSingle(), clip = r.ReadString(), clipOffset = r.ReadSingle(), volume = r.ReadSingle(),
                    pitch = r.ReadSingle(), spatialBlend = r.ReadSingle(), panStereo = r.ReadSingle(), minDistance = r.ReadSingle(),
                    maxDistance = r.ReadSingle(), rolloff = (AudioRolloffMode)r.ReadByte(), loop = r.ReadBoolean(), track = r.ReadInt32(),
                    node = r.ReadInt32(), position = ReadVec(r)
                });
            }
            int trackCount = CheckedCount(r.ReadInt32());
            for (int i = 0; i < trackCount; i++) tracks.Add(ReadTrack(r, version));
        }

        private static void WriteTrack(BinaryWriter w, FilmTrackData t)
        {
            w.Write(t.id); w.Write((byte)t.kind); w.Write(t.label); w.Write(t.sourceKey); w.Write(t.structureHash);
            w.Write(t.startFrame); w.Write(t.endFrame); w.Write((byte)t.endReason); w.Write(t.parentTrack);
            w.Write(t.nodes.Count);
            foreach (var n in t.nodes)
            {
                w.Write(n.name); w.Write(n.parent); w.Write(n.subtreeEnd); w.Write(n.layer);
                WriteVec(w, n.restPos); WriteQuat(w, n.restRot); WriteVec(w, n.restScale); w.Write(n.restActive); w.Write(n.lostFrame);
                WriteFloats(w, n.pos); WriteShorts(w, n.rot); WriteFloats(w, n.scale); WriteBools(w, n.active);
            }
            w.Write(t.renderers.Count);
            foreach (var rd in t.renderers)
            {
                w.Write(rd.node); w.Write((byte)rd.kind); w.Write(rd.restEnabled); WriteInts(w, rd.restMaterials);
                WriteBools(w, rd.enabled);
                w.Write(rd.materials?.Count ?? -1);
                if (rd.materials != null)
                    foreach (var m in rd.materials) { w.Write(m.frame); WriteInts(w, m.palette); }
                w.Write(rd.restBlendShapes?.Length ?? -1);
                if (rd.restBlendShapes != null) foreach (float b in rd.restBlendShapes) w.Write(b);
                w.Write(rd.blendShapes?.Count ?? -1);
                if (rd.blendShapes != null)
                    foreach (var b in rd.blendShapes) { w.Write(b.frame); w.Write(b.index); w.Write(b.weight); }
                w.Write(rd.eyes?.Count ?? 0);
                if (rd.eyes != null)
                    foreach (var e in rd.eyes)
                    {
                        w.Write(e.frame); w.Write(e.hasTarget);
                        WriteVec(w, e.target); WriteVec(w, e.origin); WriteVec(w, e.forward); WriteVec(w, e.up);
                    }
            }
            w.Write(t.lights.Count);
            foreach (var l in t.lights)
            {
                w.Write(l.node); WriteLight(w, l.rest);
                w.Write(l.events?.Count ?? -1);
                if (l.events != null) foreach (var e in l.events) WriteLight(w, e);
            }
            w.Write(t.particles.Count);
            foreach (var p in t.particles)
            {
                w.Write(p.node); w.Write(p.seed); w.Write(p.topLevel); w.Write((byte)p.restState);
                w.Write(p.events?.Count ?? -1);
                if (p.events != null) foreach (var e in p.events) { w.Write(e.frame); w.Write((byte)e.state); }
            }
            w.Write(t.lines.Count);
            foreach (var l in t.lines)
            {
                w.Write(l.node); w.Write(l.worldSpace); WritePoints(w, l.restPoints);
                w.Write(l.events?.Count ?? -1);
                if (l.events != null) foreach (var e in l.events) { w.Write(e.frame); WritePoints(w, e.points); }
            }
            w.Write(t.fov?.Count ?? -1);
            if (t.fov != null) foreach (var f in t.fov) { w.Write(f.frame); w.Write(f.value); }
            FilmSurfaceRecord.Write(w, t.surfaces);
        }

        private static FilmTrackData ReadTrack(BinaryReader r, int version)
        {
            var t = new FilmTrackData
            {
                id = r.ReadInt32(), kind = (FilmTrackKind)r.ReadByte(), label = r.ReadString(), sourceKey = r.ReadString(), structureHash = r.ReadUInt32(),
                startFrame = r.ReadInt32(), endFrame = r.ReadInt32(), endReason = (FilmTrackEnd)r.ReadByte(), parentTrack = r.ReadInt32()
            };
            int nodeCount = CheckedCount(r.ReadInt32());
            for (int i = 0; i < nodeCount; i++)
            {
                var n = new FilmNodeData
                {
                    name = r.ReadString(), parent = r.ReadInt32(), subtreeEnd = r.ReadInt32(), layer = r.ReadInt32(),
                    restPos = ReadVec(r), restRot = ReadQuat(r), restScale = ReadVec(r), restActive = r.ReadBoolean(), lostFrame = r.ReadInt32()
                };
                n.pos = ReadFloats(r); n.rot = ReadShorts(r); n.scale = ReadFloats(r); n.active = ReadBools(r);
                t.nodes.Add(n);
            }
            int rendererCount = CheckedCount(r.ReadInt32());
            for (int i = 0; i < rendererCount; i++)
            {
                var rd = new FilmRendererData { node = r.ReadInt32(), kind = (FilmRendererKind)r.ReadByte(), restEnabled = r.ReadBoolean(), restMaterials = ReadInts(r) };
                rd.enabled = ReadBools(r);
                int mats = r.ReadInt32();
                if (mats >= 0)
                {
                    rd.materials = new List<FilmMaterialEvent>(CheckedCount(mats));
                    for (int j = 0; j < mats; j++) rd.materials.Add(new FilmMaterialEvent { frame = r.ReadInt32(), palette = ReadInts(r) });
                }
                int restBlend = r.ReadInt32();
                if (restBlend >= 0)
                {
                    rd.restBlendShapes = new float[CheckedCount(restBlend)];
                    for (int j = 0; j < restBlend; j++) rd.restBlendShapes[j] = r.ReadSingle();
                }
                int blends = r.ReadInt32();
                if (blends >= 0)
                {
                    rd.blendShapes = new List<FilmBlendEvent>(CheckedCount(blends));
                    for (int j = 0; j < blends; j++) rd.blendShapes.Add(new FilmBlendEvent { frame = r.ReadInt32(), index = r.ReadInt32(), weight = r.ReadSingle() });
                }
                int eyes = version >= 3 ? CheckedCount(r.ReadInt32()) : 0;
                if (eyes > 0)
                {
                    rd.eyes = new List<FilmEyeEvent>(eyes);
                    for (int j = 0; j < eyes; j++) rd.eyes.Add(new FilmEyeEvent
                    {
                        frame = r.ReadInt32(), hasTarget = r.ReadBoolean(), target = ReadVec(r),
                        origin = ReadVec(r), forward = ReadVec(r), up = ReadVec(r)
                    });
                }
                t.renderers.Add(rd);
            }
            int lightCount = CheckedCount(r.ReadInt32());
            for (int i = 0; i < lightCount; i++)
            {
                var l = new FilmLightRecord { node = r.ReadInt32(), rest = ReadLight(r) };
                int events = r.ReadInt32();
                if (events >= 0)
                {
                    l.events = new List<FilmLightEvent>(CheckedCount(events));
                    for (int j = 0; j < events; j++) l.events.Add(ReadLight(r));
                }
                t.lights.Add(l);
            }
            int particleCount = CheckedCount(r.ReadInt32());
            for (int i = 0; i < particleCount; i++)
            {
                var p = new FilmParticleRecord { node = r.ReadInt32(), seed = r.ReadUInt32(), topLevel = r.ReadBoolean(), restState = (FilmParticleState)r.ReadByte() };
                int events = r.ReadInt32();
                if (events >= 0)
                {
                    p.events = new List<FilmParticleEvent>(CheckedCount(events));
                    for (int j = 0; j < events; j++) p.events.Add(new FilmParticleEvent { frame = r.ReadInt32(), state = (FilmParticleState)r.ReadByte() });
                }
                t.particles.Add(p);
            }
            int lineCount = CheckedCount(r.ReadInt32());
            for (int i = 0; i < lineCount; i++)
            {
                var l = new FilmLineRecord { node = r.ReadInt32(), worldSpace = r.ReadBoolean(), restPoints = ReadPoints(r) };
                int events = r.ReadInt32();
                if (events >= 0)
                {
                    l.events = new List<FilmLineEvent>(CheckedCount(events));
                    for (int j = 0; j < events; j++) l.events.Add(new FilmLineEvent { frame = r.ReadInt32(), points = ReadPoints(r) });
                }
                t.lines.Add(l);
            }
            int fovCount = r.ReadInt32();
            if (fovCount >= 0)
            {
                t.fov = new List<FilmFloatEvent>(CheckedCount(fovCount));
                for (int j = 0; j < fovCount; j++) t.fov.Add(new FilmFloatEvent(r.ReadInt32(), r.ReadSingle()));
            }
            if (version >= 2) FilmSurfaceRecord.Read(r, t.surfaces);
            return t;
        }

        private static int CheckedCount(int count)
        {
            if (count < 0 || count > 200_000_000) throw new InvalidDataException("Corrupt recording: bad element count.");
            return count;
        }

        private static void WriteVec(BinaryWriter w, Vector3 v) { w.Write(v.x); w.Write(v.y); w.Write(v.z); }
        private static Vector3 ReadVec(BinaryReader r) => new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
        private static void WriteQuat(BinaryWriter w, Quaternion q) { w.Write(q.x); w.Write(q.y); w.Write(q.z); w.Write(q.w); }
        private static Quaternion ReadQuat(BinaryReader r) => new Quaternion(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());

        private static void WriteLight(BinaryWriter w, FilmLightEvent e)
        {
            w.Write(e.frame); w.Write(e.enabled); w.Write(e.intensity); w.Write(e.range); w.Write(e.spotAngle);
            w.Write(e.color.r); w.Write(e.color.g); w.Write(e.color.b); w.Write(e.color.a);
        }

        private static FilmLightEvent ReadLight(BinaryReader r) => new FilmLightEvent
        {
            frame = r.ReadInt32(), enabled = r.ReadBoolean(), intensity = r.ReadSingle(), range = r.ReadSingle(), spotAngle = r.ReadSingle(),
            color = new Color(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle())
        };

        private static void WriteFloats(BinaryWriter w, List<float> list)
        {
            w.Write(list?.Count ?? -1);
            if (list != null) foreach (float f in list) w.Write(f);
        }

        private static List<float> ReadFloats(BinaryReader r)
        {
            int count = r.ReadInt32();
            if (count < 0) return null;
            var list = new List<float>(CheckedCount(count));
            for (int i = 0; i < count; i++) list.Add(r.ReadSingle());
            return list;
        }

        private static void WriteShorts(BinaryWriter w, List<short> list)
        {
            w.Write(list?.Count ?? -1);
            if (list != null) foreach (short s in list) w.Write(s);
        }

        private static List<short> ReadShorts(BinaryReader r)
        {
            int count = r.ReadInt32();
            if (count < 0) return null;
            var list = new List<short>(CheckedCount(count));
            for (int i = 0; i < count; i++) list.Add(r.ReadInt16());
            return list;
        }

        private static void WriteBools(BinaryWriter w, List<FilmBoolEvent> list)
        {
            w.Write(list?.Count ?? -1);
            if (list != null) foreach (var e in list) { w.Write(e.frame); w.Write(e.value); }
        }

        private static List<FilmBoolEvent> ReadBools(BinaryReader r)
        {
            int count = r.ReadInt32();
            if (count < 0) return null;
            var list = new List<FilmBoolEvent>(CheckedCount(count));
            for (int i = 0; i < count; i++) list.Add(new FilmBoolEvent(r.ReadInt32(), r.ReadBoolean()));
            return list;
        }

        private static void WriteInts(BinaryWriter w, int[] values)
        {
            values ??= Array.Empty<int>();
            w.Write(values.Length);
            foreach (int v in values) w.Write(v);
        }

        private static int[] ReadInts(BinaryReader r)
        {
            var values = new int[CheckedCount(r.ReadInt32())];
            for (int i = 0; i < values.Length; i++) values[i] = r.ReadInt32();
            return values;
        }

        private static void WritePoints(BinaryWriter w, Vector3[] points)
        {
            points ??= Array.Empty<Vector3>();
            w.Write(points.Length);
            foreach (var p in points) WriteVec(w, p);
        }

        private static Vector3[] ReadPoints(BinaryReader r)
        {
            var points = new Vector3[CheckedCount(r.ReadInt32())];
            for (int i = 0; i < points.Length; i++) points[i] = ReadVec(r);
            return points;
        }

        public void SaveAudio(string path, long maxBytes = 512L * 1024 * 1024)
        {
            string temp = path + ".tmp";
            long written = 0;
            using (var file = File.Create(temp))
            using (var gzip = new GZipStream(file, System.IO.Compression.CompressionLevel.Fastest))
            using (var w = new BinaryWriter(gzip))
            {
                w.Write(Encoding.ASCII.GetBytes("GFAUD"));
                w.Write(1);
                var withData = audioClips.FindAll(c => c.data != null && c.data.Length > 0);
                var included = new List<FilmAudioClipInfo>();
                foreach (var clip in withData)
                {
                    long size = clip.data.LongLength * 2;
                    if (written + size > maxBytes) continue;
                    written += size;
                    included.Add(clip);
                }
                w.Write(included.Count);
                foreach (var clip in included)
                {
                    w.Write(clip.key);
                    w.Write(clip.data.Length);
                    var buffer = new byte[clip.data.Length * 2];
                    for (int i = 0; i < clip.data.Length; i++)
                    {
                        short s = (short)Mathf.Clamp(Mathf.RoundToInt(clip.data[i] * 32767f), -32768, 32767);
                        buffer[i * 2] = (byte)s;
                        buffer[i * 2 + 1] = (byte)(s >> 8);
                    }
                    w.Write(buffer);
                }
            }
            if (File.Exists(path)) File.Delete(path);
            File.Move(temp, path);
        }

        public void LoadAudio(string path)
        {
            if (!File.Exists(path)) return;
            using var file = File.OpenRead(path);
            using var gzip = new GZipStream(file, CompressionMode.Decompress);
            using var r = new BinaryReader(gzip);
            if (Encoding.ASCII.GetString(r.ReadBytes(5)) != "GFAUD") throw new InvalidDataException("Not a Filmmaker audio file.");
            r.ReadInt32();
            int count = CheckedCount(r.ReadInt32());
            for (int c = 0; c < count; c++)
            {
                string key = r.ReadString();
                int length = CheckedCount(r.ReadInt32());
                var bytes = r.ReadBytes(length * 2);
                var info = FindClip(key);
                if (info == null) continue;
                var data = new float[length];
                for (int i = 0; i < length; i++) data[i] = (short)(bytes[i * 2] | (bytes[i * 2 + 1] << 8)) / 32768f;
                info.data = data;
            }
        }
    }

    public enum FilmInterp : byte
    {
        Constant,
        Linear,
        Smooth,
        Spline,
        EaseIn,
        EaseOut,
        Bezier
    }

    [Serializable]
    public struct FilmKey
    {
        public float t;
        public float v;
        public float inT;
        public float outT;
        public FilmInterp interp;

        public FilmKey(float time, float value, FilmInterp interpolation)
        {
            t = time;
            v = value;
            inT = 0f;
            outT = 0f;
            interp = interpolation;
        }
    }

    internal static class FilmEase
    {
        internal static float Apply(FilmInterp interp, float u)
        {
            switch (interp)
            {
                case FilmInterp.Constant: return 0f;
                case FilmInterp.Smooth: return u * u * (3f - 2f * u);
                case FilmInterp.EaseIn: return u * u;
                case FilmInterp.EaseOut: return 1f - (1f - u) * (1f - u);
                default: return u;
            }
        }
    }

    [Serializable]
    public class FilmCurve
    {
        public const float TimeEpsilon = 1f / 2000f;

        public string name = "";
        public float defaultValue;
        public List<FilmKey> keys = new List<FilmKey>();

        public FilmCurve() { }

        public FilmCurve(string channelName, float value)
        {
            name = channelName;
            defaultValue = value;
        }

        public int Count => keys.Count;
        public bool IsAnimated => keys.Count > 0;

        public float Evaluate(float t)
        {
            int count = keys.Count;
            if (count == 0) return defaultValue;
            if (count == 1 || t <= keys[0].t) return keys[0].v;
            if (t >= keys[count - 1].t) return keys[count - 1].v;
            int i = FindSegment(t);
            FilmKey a = keys[i], b = keys[i + 1];
            float span = b.t - a.t;
            if (span <= 1e-7f) return b.v;
            float u = (t - a.t) / span;
            switch (a.interp)
            {
                case FilmInterp.Constant:
                    return a.v;
                case FilmInterp.Spline:
                    return Hermite(a.v, b.v, AutoSlope(i) * span, AutoSlope(i + 1) * span, u);
                case FilmInterp.Bezier:
                    return Hermite(a.v, b.v, a.outT * span, b.inT * span, u);
                default:
                    return a.v + (b.v - a.v) * FilmEase.Apply(a.interp, u);
            }
        }

        public int FindSegment(float t)
        {
            int lo = 0, hi = keys.Count - 2;
            while (lo < hi)
            {
                int mid = (lo + hi + 1) >> 1;
                if (keys[mid].t <= t) lo = mid; else hi = mid - 1;
            }
            return lo;
        }

        public float AutoSlope(int i)
        {
            if (i <= 0 || i >= keys.Count - 1) return 0f;
            FilmKey p = keys[i - 1], c = keys[i], n = keys[i + 1];
            float d0 = c.v - p.v, d1 = n.v - c.v;
            if (d0 * d1 <= 0f) return 0f;
            float span = n.t - p.t;
            return span <= 1e-7f ? 0f : (n.v - p.v) / span;
        }

        private static float Hermite(float p0, float p1, float m0, float m1, float u)
        {
            float u2 = u * u, u3 = u2 * u;
            return (2f * u3 - 3f * u2 + 1f) * p0 + (u3 - 2f * u2 + u) * m0 + (-2f * u3 + 3f * u2) * p1 + (u3 - u2) * m1;
        }

        public int IndexOfKey(float t, float tolerance = TimeEpsilon)
        {
            for (int i = 0; i < keys.Count; i++)
                if (Mathf.Abs(keys[i].t - t) <= tolerance) return i;
            return -1;
        }

        public int SetKey(float t, float v, FilmInterp interp = FilmInterp.Spline)
        {
            int existing = IndexOfKey(t);
            if (existing >= 0)
            {
                var key = keys[existing];
                key.v = v;
                key.interp = interp;
                keys[existing] = key;
                return existing;
            }
            int index = 0;
            while (index < keys.Count && keys[index].t < t) index++;
            keys.Insert(index, new FilmKey(t, v, interp));
            return index;
        }

        public bool RemoveKey(float t, float tolerance = TimeEpsilon)
        {
            int index = IndexOfKey(t, tolerance);
            if (index < 0) return false;
            keys.RemoveAt(index);
            return true;
        }

        public int MoveKey(int index, float t, float v)
        {
            if (index < 0 || index >= keys.Count) return index;
            var key = keys[index];
            keys.RemoveAt(index);
            int clash = IndexOfKey(t);
            if (clash >= 0) keys.RemoveAt(clash);
            key.t = t;
            key.v = v;
            int insert = 0;
            while (insert < keys.Count && keys[insert].t < t) insert++;
            keys.Insert(insert, key);
            return insert;
        }

        public void SetInterpolation(int index, FilmInterp interp)
        {
            if (index < 0 || index >= keys.Count) return;
            var key = keys[index];
            if (interp == FilmInterp.Bezier && key.interp != FilmInterp.Bezier)
            {
                key.inT = key.outT = AutoSlope(index);
            }
            key.interp = interp;
            keys[index] = key;
        }

        public void SetAllInterpolation(FilmInterp interp)
        {
            for (int i = 0; i < keys.Count; i++) SetInterpolation(i, interp);
        }

        public void ShiftKeys(float from, float to, float delta)
        {
            for (int i = 0; i < keys.Count; i++)
            {
                if (keys[i].t < from || keys[i].t > to) continue;
                var key = keys[i];
                key.t += delta;
                keys[i] = key;
            }
            keys.Sort((a, b) => a.t.CompareTo(b.t));
            RemoveDuplicateTimes();
        }

        public void ScaleTime(float origin, float factor)
        {
            if (factor <= 0f) return;
            for (int i = 0; i < keys.Count; i++)
            {
                var key = keys[i];
                key.t = origin + (key.t - origin) * factor;
                key.inT /= factor;
                key.outT /= factor;
                keys[i] = key;
            }
            RemoveDuplicateTimes();
        }

        public void Smooth(float from, float to, float strength = 0.5f)
        {
            if (keys.Count < 3) return;
            var values = new float[keys.Count];
            for (int i = 0; i < keys.Count; i++) values[i] = keys[i].v;
            for (int i = 1; i < keys.Count - 1; i++)
            {
                if (keys[i].t < from || keys[i].t > to) continue;
                var key = keys[i];
                float average = (values[i - 1] + values[i] + values[i + 1]) / 3f;
                key.v = Mathf.Lerp(values[i], average, Mathf.Clamp01(strength));
                keys[i] = key;
            }
        }

        public void Jitter(float from, float to, float amount, int seed)
        {
            var random = new System.Random(seed);
            for (int i = 0; i < keys.Count; i++)
            {
                if (keys[i].t < from || keys[i].t > to) continue;
                var key = keys[i];
                key.v += ((float)random.NextDouble() * 2f - 1f) * amount;
                keys[i] = key;
            }
        }

        public int Simplify(float tolerance)
        {
            int removed = 0;
            for (int i = keys.Count - 2; i >= 1; i--)
            {
                var key = keys[i];
                keys.RemoveAt(i);
                if (Mathf.Abs(Evaluate(key.t) - key.v) > tolerance) keys.Insert(i, key);
                else removed++;
            }
            return removed;
        }

        private void RemoveDuplicateTimes()
        {
            for (int i = keys.Count - 1; i > 0; i--)
                if (Mathf.Abs(keys[i].t - keys[i - 1].t) <= TimeEpsilon) keys.RemoveAt(i - 1);
        }

        public void GetRange(out float min, out float max)
        {
            min = max = defaultValue;
            if (keys.Count == 0) return;
            min = float.MaxValue;
            max = float.MinValue;
            foreach (var key in keys)
            {
                if (key.v < min) min = key.v;
                if (key.v > max) max = key.v;
            }
        }

        public FilmCurve Clone()
        {
            var copy = new FilmCurve(name, defaultValue);
            copy.keys.AddRange(keys);
            return copy;
        }
    }

    [Serializable]
    public class FilmVec3Curve
    {
        public FilmCurve x = new FilmCurve("X", 0f), y = new FilmCurve("Y", 0f), z = new FilmCurve("Z", 0f);

        public FilmVec3Curve() { }

        public FilmVec3Curve(string prefix, Vector3 value)
        {
            x = new FilmCurve(prefix + " X", value.x);
            y = new FilmCurve(prefix + " Y", value.y);
            z = new FilmCurve(prefix + " Z", value.z);
        }

        public bool IsAnimated => x.IsAnimated || y.IsAnimated || z.IsAnimated;
        public Vector3 Default
        {
            get => new Vector3(x.defaultValue, y.defaultValue, z.defaultValue);
            set { x.defaultValue = value.x; y.defaultValue = value.y; z.defaultValue = value.z; }
        }

        public Vector3 Evaluate(float t) => new Vector3(x.Evaluate(t), y.Evaluate(t), z.Evaluate(t));

        public void SetKey(float t, Vector3 v, FilmInterp interp = FilmInterp.Spline)
        {
            x.SetKey(t, v.x, interp);
            y.SetKey(t, v.y, interp);
            z.SetKey(t, v.z, interp);
        }

        public void RemoveKey(float t)
        {
            x.RemoveKey(t);
            y.RemoveKey(t);
            z.RemoveKey(t);
        }

        public void ClearKeys(Vector3 value)
        {
            x.keys.Clear(); y.keys.Clear(); z.keys.Clear();
            Default = value;
        }

        public IEnumerable<FilmCurve> Channels()
        {
            yield return x;
            yield return y;
            yield return z;
        }
    }

    [Serializable]
    public struct FilmQuatKey
    {
        public float t;
        public Quaternion q;
        public FilmInterp interp;
    }

    [Serializable]
    public class FilmQuatCurve
    {
        public string name = "Rotation";
        public Quaternion defaultValue = Quaternion.identity;
        public List<FilmQuatKey> keys = new List<FilmQuatKey>();

        public FilmQuatCurve() { }

        public FilmQuatCurve(string channelName, Quaternion value)
        {
            name = channelName;
            defaultValue = value;
        }

        public bool IsAnimated => keys.Count > 0;

        public Quaternion Evaluate(float t)
        {
            int count = keys.Count;
            if (count == 0) return Normalize(defaultValue);
            if (count == 1 || t <= keys[0].t) return Normalize(keys[0].q);
            if (t >= keys[count - 1].t) return Normalize(keys[count - 1].q);
            int lo = 0, hi = count - 2;
            while (lo < hi)
            {
                int mid = (lo + hi + 1) >> 1;
                if (keys[mid].t <= t) lo = mid; else hi = mid - 1;
            }
            FilmQuatKey a = keys[lo], b = keys[lo + 1];
            float span = b.t - a.t;
            float u = span <= 1e-7f ? 1f : (t - a.t) / span;
            switch (a.interp)
            {
                case FilmInterp.Constant:
                    return Normalize(a.q);
                case FilmInterp.Spline:
                case FilmInterp.Bezier:
                {
                    Quaternion p = lo > 0 ? keys[lo - 1].q : a.q;
                    Quaternion n = lo + 2 < count ? keys[lo + 2].q : b.q;
                    return CatmullRom(Align(a.q, p), a.q, Align(a.q, b.q), Align(a.q, n), u);
                }
                default:
                    return Quaternion.Slerp(Normalize(a.q), Normalize(b.q), FilmEase.Apply(a.interp, u));
            }
        }

        public void SetKey(float t, Quaternion q, FilmInterp interp = FilmInterp.Spline)
        {
            q = Normalize(q);
            for (int i = 0; i < keys.Count; i++)
            {
                if (Mathf.Abs(keys[i].t - t) > FilmCurve.TimeEpsilon) continue;
                keys[i] = new FilmQuatKey { t = t, q = i > 0 ? Align(keys[i - 1].q, q) : q, interp = interp };
                return;
            }
            int index = 0;
            while (index < keys.Count && keys[index].t < t) index++;
            if (index > 0) q = Align(keys[index - 1].q, q);
            keys.Insert(index, new FilmQuatKey { t = t, q = q, interp = interp });
            for (int i = index + 1; i < keys.Count; i++)
            {
                var key = keys[i];
                key.q = Align(keys[i - 1].q, key.q);
                keys[i] = key;
            }
        }

        public bool RemoveKey(float t)
        {
            for (int i = 0; i < keys.Count; i++)
            {
                if (Mathf.Abs(keys[i].t - t) > FilmCurve.TimeEpsilon) continue;
                keys.RemoveAt(i);
                return true;
            }
            return false;
        }

        public void ShiftKeys(float from, float to, float delta)
        {
            for (int i = 0; i < keys.Count; i++)
            {
                if (keys[i].t < from || keys[i].t > to) continue;
                var key = keys[i];
                key.t += delta;
                keys[i] = key;
            }
            keys.Sort((a, b) => a.t.CompareTo(b.t));
        }

        internal static Quaternion Align(Quaternion reference, Quaternion q) =>
            Quaternion.Dot(reference, q) < 0f ? new Quaternion(-q.x, -q.y, -q.z, -q.w) : q;

        internal static Quaternion Normalize(Quaternion q)
        {
            float m = Mathf.Sqrt(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w);
            return m < 1e-8f ? Quaternion.identity : new Quaternion(q.x / m, q.y / m, q.z / m, q.w / m);
        }

        private static Quaternion CatmullRom(Quaternion p0, Quaternion p1, Quaternion p2, Quaternion p3, float u)
        {
            float u2 = u * u, u3 = u2 * u;
            float a = -0.5f * u3 + u2 - 0.5f * u;
            float b = 1.5f * u3 - 2.5f * u2 + 1f;
            float c = -1.5f * u3 + 2f * u2 + 0.5f * u;
            float d = 0.5f * u3 - 0.5f * u2;
            return Normalize(new Quaternion(
                a * p0.x + b * p1.x + c * p2.x + d * p3.x,
                a * p0.y + b * p1.y + c * p2.y + d * p3.y,
                a * p0.z + b * p1.z + c * p2.z + d * p3.z,
                a * p0.w + b * p1.w + c * p2.w + d * p3.w));
        }
    }

    [Serializable]
    public class FilmColorCurve
    {
        public FilmCurve r = new FilmCurve("R", 1f), g = new FilmCurve("G", 1f), b = new FilmCurve("B", 1f), a = new FilmCurve("A", 1f);

        public FilmColorCurve() { }

        public FilmColorCurve(string prefix, Color value)
        {
            r = new FilmCurve(prefix + " R", value.r);
            g = new FilmCurve(prefix + " G", value.g);
            b = new FilmCurve(prefix + " B", value.b);
            a = new FilmCurve(prefix + " A", value.a);
        }

        public bool IsAnimated => r.IsAnimated || g.IsAnimated || b.IsAnimated || a.IsAnimated;
        public Color Default
        {
            get => new Color(r.defaultValue, g.defaultValue, b.defaultValue, a.defaultValue);
            set { r.defaultValue = value.r; g.defaultValue = value.g; b.defaultValue = value.b; a.defaultValue = value.a; }
        }

        public Color Evaluate(float t) => new Color(r.Evaluate(t), g.Evaluate(t), b.Evaluate(t), a.Evaluate(t));

        public void SetKey(float t, Color c, FilmInterp interp = FilmInterp.Linear)
        {
            r.SetKey(t, c.r, interp);
            g.SetKey(t, c.g, interp);
            b.SetKey(t, c.b, interp);
            a.SetKey(t, c.a, interp);
        }

        public void RemoveKey(float t)
        {
            r.RemoveKey(t); g.RemoveKey(t); b.RemoveKey(t); a.RemoveKey(t);
        }

        public IEnumerable<FilmCurve> Channels()
        {
            yield return r;
            yield return g;
            yield return b;
            yield return a;
        }
    }

    public static class FilmJson
    {
        private sealed class FieldsOnlyResolver : DefaultContractResolver
        {
            protected override List<MemberInfo> GetSerializableMembers(Type objectType)
            {
                var members = new List<MemberInfo>();
                for (var type = objectType; type != null && type != typeof(object); type = type.BaseType)
                {
                    foreach (var field in type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                    {
                        if (field.IsNotSerialized || field.IsInitOnly) continue;
                        if (!field.IsPublic && field.GetCustomAttribute<SerializeField>() == null) continue;
                        if (members.Any(m => m.Name == field.Name)) continue;
                        members.Add(field);
                    }
                }
                return members;
            }

            protected override JsonProperty CreateProperty(MemberInfo member, MemberSerialization memberSerialization)
            {
                var property = base.CreateProperty(member, memberSerialization);
                property.Readable = true;
                property.Writable = true;
                return property;
            }

            protected override JsonObjectContract CreateObjectContract(Type objectType)
            {
                var contract = base.CreateObjectContract(objectType);
                if (objectType.IsValueType || objectType.GetConstructor(Type.EmptyTypes) != null)
                {
                    contract.OverrideCreator = null;
                    contract.CreatorParameters.Clear();
                }
                return contract;
            }
        }

        public static readonly JsonSerializerSettings Settings = new JsonSerializerSettings
        {
            ContractResolver = new FieldsOnlyResolver(),
            ObjectCreationHandling = ObjectCreationHandling.Replace,
            ReferenceLoopHandling = ReferenceLoopHandling.Error,
            NullValueHandling = NullValueHandling.Include,
            MissingMemberHandling = MissingMemberHandling.Ignore,
            FloatParseHandling = FloatParseHandling.Double,
            TypeNameHandling = TypeNameHandling.None,
            Formatting = Formatting.Indented,
        };

        private static readonly JsonSerializerSettings Compact = new JsonSerializerSettings
        {
            ContractResolver = Settings.ContractResolver,
            ObjectCreationHandling = ObjectCreationHandling.Replace,
            ReferenceLoopHandling = ReferenceLoopHandling.Error,
            MissingMemberHandling = MissingMemberHandling.Ignore,
            TypeNameHandling = TypeNameHandling.None,
            Formatting = Formatting.None,
        };

        public static string ToJson(object value, bool pretty = true) =>
            JsonConvert.SerializeObject(value, pretty ? Settings : Compact);

        public static T FromJson<T>(string json) => JsonConvert.DeserializeObject<T>(json, Settings);

        public static T Clone<T>(T value) where T : class =>
            value == null ? null : JsonConvert.DeserializeObject<T>(JsonConvert.SerializeObject(value, Compact), Compact);
    }

    public sealed class FilmLoadedRecording
    {
        public FilmRecording recording;
        public readonly Dictionary<int, GameObject> templates = new Dictionary<int, GameObject>();
        public bool unsaved;
        public int rebuiltFromPrefab;
        public int rebuiltFromBake;
        public int missingTemplates;
    }

    public sealed class FilmLibrary
    {
        private readonly IFilmHost host;
        private readonly Dictionary<string, FilmLoadedRecording> recordings = new Dictionary<string, FilmLoadedRecording>();
        private readonly Dictionary<string, GameObject> puppetTemplates = new Dictionary<string, GameObject>();
        private readonly HashSet<string> unsavedPuppets = new HashSet<string>();

        public FilmLibrary(IFilmHost host)
        {
            this.host = host;
        }

        public IEnumerable<FilmLoadedRecording> Recordings => recordings.Values;
        public bool HasUnsaved => recordings.Values.Any(r => r.unsaved) || unsavedPuppets.Count > 0;

        public FilmLoadedRecording Get(string id) => id != null && recordings.TryGetValue(id, out var loaded) ? loaded : null;

        public FilmLoadedRecording Add(FilmTake take)
        {
            var loaded = new FilmLoadedRecording { recording = take.recording, unsaved = true };
            foreach (var pair in take.templates) loaded.templates[pair.Key] = pair.Value;
            recordings[take.recording.id] = loaded;
            return loaded;
        }

        public void Remove(string id)
        {
            if (!recordings.TryGetValue(id, out var loaded)) return;
            foreach (var template in loaded.templates.Values) FilmTemplates.DestroyTemplate(template);
            recordings.Remove(id);
        }

        public GameObject GetPuppetTemplate(string id) => id != null && puppetTemplates.TryGetValue(id, out var t) ? t : null;

        public void SetPuppetTemplate(string id, GameObject template, bool unsaved = true)
        {
            if (puppetTemplates.TryGetValue(id, out var old) && old != template) FilmTemplates.DestroyTemplate(old);
            puppetTemplates[id] = template;
            if (unsaved) unsavedPuppets.Add(id);
        }

        public void RemovePuppetTemplate(string id)
        {
            if (puppetTemplates.TryGetValue(id, out var old)) FilmTemplates.DestroyTemplate(old);
            puppetTemplates.Remove(id);
            unsavedPuppets.Remove(id);
        }

        public void Clear()
        {
            foreach (var loaded in recordings.Values)
                foreach (var template in loaded.templates.Values) FilmTemplates.DestroyTemplate(template);
            recordings.Clear();
            foreach (var template in puppetTemplates.Values) FilmTemplates.DestroyTemplate(template);
            puppetTemplates.Clear();
            unsavedPuppets.Clear();
        }

        public static string RecordingPath(string folder, string id) => Path.Combine(folder, "recordings", id + ".gfrec");
        public static string AudioPath(string folder, string id) => Path.Combine(folder, "recordings", id + ".gfaud");
        public static string AssetPath(string folder, string id) => Path.Combine(folder, "recordings", id + ".gfasset");
        public static string MixPath(string folder, string id) => Path.Combine(folder, "recordings", id + "_mix.wav");
        public static string PuppetAssetPath(string folder) => Path.Combine(folder, "assets", "puppets.gfasset");

        public void SaveRecording(string folder, FilmRecordingRef reference, bool force = false)
        {
            var loaded = Get(reference.id);
            if (loaded == null || (!loaded.unsaved && !force && File.Exists(RecordingPath(folder, reference.id)))) return;
            var recording = loaded.recording;
            if (!string.IsNullOrEmpty(recording.liveMixPath) && File.Exists(recording.liveMixPath))
            {
                string target = MixPath(folder, reference.id);
                if (!PathsEqual(recording.liveMixPath, target))
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(target));
                    File.Copy(recording.liveMixPath, target, true);
                    recording.liveMixPath = target;
                }
            }
            reference.hasLiveMix = File.Exists(MixPath(folder, reference.id));
            recording.Save(RecordingPath(folder, reference.id));
            foreach (var clip in recording.audioClips) FilmAudioRecorder.TryReadSamples(clip.clip, clip);
            recording.SaveAudio(AudioPath(folder, reference.id));
            var bake = new List<(string, GameObject)>();
            foreach (var pair in loaded.templates)
                if (pair.Value != null) bake.Add((pair.Key.ToString(CultureInfo.InvariantCulture), pair.Value));
            if (bake.Count > 0) FilmAssets.Save(AssetPath(folder, reference.id), bake);
            reference.trackCount = recording.tracks.Count;
            reference.duration = recording.Duration;
            reference.sampleRate = recording.sampleRate;
            reference.audioEventCount = recording.audioEvents.Count;
            reference.file = Path.GetFileName(RecordingPath(folder, reference.id));
            loaded.unsaved = false;
        }

        public void SavePuppets(string folder, FilmProject project, bool force = false)
        {
            if (!force && unsavedPuppets.Count == 0 && File.Exists(PuppetAssetPath(folder))) return;
            var bake = new List<(string, GameObject)>();
            foreach (var puppet in project.puppets)
            {
                var template = GetPuppetTemplate(puppet.id);
                if (template == null) continue;
                bake.Add((puppet.id, template));
                puppet.templateFile = Path.GetFileName(PuppetAssetPath(folder));
            }
            if (bake.Count > 0) FilmAssets.Save(PuppetAssetPath(folder), bake);
            unsavedPuppets.Clear();
        }

        public FilmLoadedRecording LoadRecording(string folder, FilmRecordingRef reference)
        {
            var existing = Get(reference.id);
            if (existing != null) return existing;
            string path = RecordingPath(folder, reference.id);
            if (!File.Exists(path)) throw new FileNotFoundException($"Recording '{reference.name}' is missing from the project.", path);
            var recording = FilmRecording.Load(path);
            recording.id = reference.id;
            try { recording.LoadAudio(AudioPath(folder, reference.id)); }
            catch (Exception e) { Log.Warn("[GPhys Filmmaker] Embedded audio unreadable: " + e.Message); }
            string mix = MixPath(folder, reference.id);
            recording.liveMixPath = File.Exists(mix) ? mix : "";
            var loaded = new FilmLoadedRecording { recording = recording };
            ResolveMaterials(recording);
            ResolveClips(recording);

            Dictionary<string, GameObject> baked = null;
            string assetPath = AssetPath(folder, reference.id);
            if (File.Exists(assetPath))
            {
                try { baked = FilmAssets.Load(assetPath); }
                catch (Exception e) { Log.Warn("[GPhys Filmmaker] Baked templates unreadable: " + e.Message); }
            }
            var prefabCache = new Dictionary<string, GameObject>();
            foreach (var track in recording.tracks)
            {
                if (track.kind == FilmTrackKind.Camera) continue;
                string key = track.id.ToString(CultureInfo.InvariantCulture);
                GameObject template = null;
                if (track.kind != FilmTrackKind.Player && !string.IsNullOrEmpty(track.sourceKey))
                {
                    if (!prefabCache.TryGetValue(track.sourceKey, out var prefab))
                    {
                        try { prefab = host.ResolvePrefab(track.sourceKey); }
                        catch (Exception) { prefab = null; }
                        prefabCache[track.sourceKey] = prefab;
                    }
                    if (prefab != null && HashOf(prefab) == track.structureHash)
                    {
                        template = FilmTemplates.CreateTemplate(prefab, track.label);
                        loaded.rebuiltFromPrefab++;
                    }
                }
                if (template == null && baked != null && baked.TryGetValue(key, out var bakedTemplate))
                {
                    template = bakedTemplate;
                    baked.Remove(key);
                    loaded.rebuiltFromBake++;
                }
                if (template == null)
                {
                    loaded.missingTemplates++;
                    continue;
                }
                loaded.templates[track.id] = template;
            }
            if (baked != null)
                foreach (var unused in baked.Values) FilmTemplates.DestroyTemplate(unused);
            recordings[reference.id] = loaded;
            return loaded;
        }

        public void LoadPuppets(string folder, FilmProject project)
        {
            Dictionary<string, GameObject> baked = null;
            string path = PuppetAssetPath(folder);
            if (File.Exists(path))
            {
                try { baked = FilmAssets.Load(path); }
                catch (Exception e) { Log.Warn("[GPhys Filmmaker] Animation set assets unreadable: " + e.Message); }
            }
            foreach (var puppet in project.puppets)
            {
                GameObject template = null;
                if (baked != null && baked.TryGetValue(puppet.id, out var b))
                {
                    template = b;
                    baked.Remove(puppet.id);
                }
                else if (!string.IsNullOrEmpty(puppet.sourceKey))
                {
                    var prefab = host.ResolvePrefab(puppet.sourceKey);
                    if (prefab != null) template = FilmTemplates.CreateTemplate(prefab, puppet.name);
                }
                if (template != null) SetPuppetTemplate(puppet.id, template, false);
            }
            if (baked != null)
                foreach (var unused in baked.Values) FilmTemplates.DestroyTemplate(unused);
        }

        public static uint HashOf(GameObject root)
        {
            var nodes = new List<Transform>();
            var parents = new List<int>();
            FilmTemplates.CollectNodes(root.transform, nodes, parents);
            var data = new List<FilmNodeData>(nodes.Count);
            for (int i = 0; i < nodes.Count; i++) data.Add(new FilmNodeData { name = nodes[i].name, parent = parents[i] });
            return FilmTrackData.ComputeStructureHash(data);
        }

        private static void ResolveMaterials(FilmRecording recording)
        {
            Dictionary<string, Material> byName = null;
            for (int i = 0; i < recording.materials.Count; i++)
            {
                if (recording.materials[i] != null || string.IsNullOrEmpty(recording.materialNames[i])) continue;
                if (byName == null)
                {
                    byName = new Dictionary<string, Material>();
                    foreach (var material in Resources.FindObjectsOfTypeAll<Material>())
                        if (material != null && !byName.ContainsKey(material.name)) byName[material.name] = material;
                }
                string name = recording.materialNames[i];
                if (byName.TryGetValue(name, out var found) || byName.TryGetValue(name.Replace(" (Instance)", ""), out found))
                    recording.materials[i] = found;
            }
        }

        private static void ResolveClips(FilmRecording recording)
        {
            Dictionary<string, AudioClip> byKey = null;
            foreach (var info in recording.audioClips)
            {
                if (info.clip != null) continue;
                if (byKey == null)
                {
                    byKey = new Dictionary<string, AudioClip>();
                    foreach (var clip in Resources.FindObjectsOfTypeAll<AudioClip>())
                        if (clip != null) byKey[FilmAudioClipInfo.KeyFor(clip)] = clip;
                }
                if (byKey.TryGetValue(info.key, out var found)) info.clip = found;
                else info.EnsureClip();
            }
        }

        private static bool PathsEqual(string a, string b) =>
            string.Equals(Path.GetFullPath(a).TrimEnd('\\', '/'), Path.GetFullPath(b).TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase);
    }

    public static class FilmProjectStore
    {
        public const string ProjectFile = "project.json";
        public const int BackupsKept = 10;

        public static string ProjectsRoot(string dataRoot) => Path.Combine(dataRoot, "Projects");

        public static string SafeName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) name = "Untitled";
            var builder = new StringBuilder();
            foreach (char c in name.Trim())
                builder.Append(Array.IndexOf(Path.GetInvalidFileNameChars(), c) >= 0 || c == '.' ? '_' : c);
            string result = builder.ToString();
            return result.Length > 64 ? result.Substring(0, 64) : result;
        }

        public static string UniqueFolder(string dataRoot, string name)
        {
            string root = ProjectsRoot(dataRoot);
            string baseName = SafeName(name);
            string folder = Path.Combine(root, baseName);
            for (int i = 2; Directory.Exists(folder) && File.Exists(Path.Combine(folder, ProjectFile)); i++)
                folder = Path.Combine(root, baseName + " " + i);
            return folder;
        }

        public static void Save(FilmProject project, string folder, FilmLibrary library, string dataRoot = null)
        {
            Directory.CreateDirectory(folder);
            Directory.CreateDirectory(Path.Combine(folder, "recordings"));
            Directory.CreateDirectory(Path.Combine(folder, "sounds"));
            Directory.CreateDirectory(Path.Combine(folder, "renders"));
            foreach (var reference in project.recordings) library.SaveRecording(folder, reference);
            library.SavePuppets(folder, project);
            project.modified = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
            if (string.IsNullOrEmpty(project.created)) project.created = project.modified;
            string path = Path.Combine(folder, ProjectFile);
            if (File.Exists(path)) Backup(folder, path);
            string temp = path + ".tmp";
            File.WriteAllText(temp, project.ToJson(), Encoding.UTF8);
            if (File.Exists(path)) File.Delete(path);
            File.Move(temp, path);
            if (!string.IsNullOrEmpty(dataRoot)) AddRecent(dataRoot, folder);
        }

        private static void Backup(string folder, string path)
        {
            string backups = Path.Combine(folder, "backups");
            Directory.CreateDirectory(backups);
            string name = "project-" + DateTime.Now.ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture) + ".json";
            File.Copy(path, Path.Combine(backups, name), true);
            var old = new DirectoryInfo(backups).GetFiles("project-*.json").OrderByDescending(f => f.Name).Skip(BackupsKept);
            foreach (var file in old)
            {
                try { file.Delete(); } catch (IOException swallowed) { Log.Chatty($"FilmProjectStore.Backup shrugged off {swallowed.GetType().Name}: {swallowed.Message}"); }
            }
        }

        public static FilmProject Load(string folder, FilmLibrary library, List<string> warnings)
        {
            string path = Path.Combine(folder, ProjectFile);
            var project = FilmProject.FromJson(File.ReadAllText(path, Encoding.UTF8));
            library.Clear();
            foreach (var reference in project.recordings)
            {
                try
                {
                    var loaded = library.LoadRecording(folder, reference);
                    if (loaded.missingTemplates > 0)
                        warnings?.Add($"{reference.name}: {loaded.missingTemplates} object(s) could not be rebuilt and will be hidden.");
                }
                catch (Exception e)
                {
                    warnings?.Add($"{reference.name}: {e.Message}");
                }
            }
            library.LoadPuppets(folder, project);
            foreach (var sound in project.sounds)
            {
                string file = ResolveSound(folder, sound);
                if (File.Exists(file))
                {
                    try { sound.sourceLength = FilmWavData.Load(file).Length; }
                    catch (Exception e) { warnings?.Add($"{sound.name}: {e.Message}"); }
                }
                else warnings?.Add($"Sound '{sound.name}' is missing ({sound.file}).");
            }
            return project;
        }

        public static string ResolveSound(string folder, FilmSoundClip sound) =>
            Path.IsPathRooted(sound.file) || string.IsNullOrEmpty(folder) ? sound.file : Path.Combine(folder, sound.file);

        public static List<(string folder, string name, DateTime modified)> ListProjects(string dataRoot)
        {
            var list = new List<(string, string, DateTime)>();
            string root = ProjectsRoot(dataRoot);
            if (!Directory.Exists(root)) return list;
            foreach (string folder in Directory.GetDirectories(root))
            {
                string file = Path.Combine(folder, ProjectFile);
                if (!File.Exists(file)) continue;
                list.Add((folder, Path.GetFileName(folder), File.GetLastWriteTime(file)));
            }
            list.Sort((a, b) => b.Item3.CompareTo(a.Item3));
            return list;
        }

        public static List<string> LoadRecent(string dataRoot)
        {
            string file = Path.Combine(dataRoot, "recent.txt");
            if (!File.Exists(file)) return new List<string>();
            return File.ReadAllLines(file).Where(l => !string.IsNullOrWhiteSpace(l) && File.Exists(Path.Combine(l, ProjectFile))).Distinct().Take(10).ToList();
        }

        public static void AddRecent(string dataRoot, string folder)
        {
            Directory.CreateDirectory(dataRoot);
            var recent = LoadRecent(dataRoot);
            recent.RemoveAll(r => string.Equals(r, folder, StringComparison.OrdinalIgnoreCase));
            recent.Insert(0, folder);
            File.WriteAllLines(Path.Combine(dataRoot, "recent.txt"), recent.Take(10));
        }
    }

    public static class FilmMotionLibrary
    {
        public sealed class Entry
        {
            public readonly List<AnimationClip> clips = new List<AnimationClip>();
            public string animatorPath = "";
            public Avatar avatar;
        }

        public static IFilmHost Host;
        private static readonly Dictionary<string, Entry> Cache = new Dictionary<string, Entry>();
        private static readonly Entry Empty = new Entry();

        public static void Clear() => Cache.Clear();

        public static void Register(string sourceKey, GameObject source)
        {
            if (string.IsNullOrEmpty(sourceKey) || source == null) return;
            var entry = Build(source);
            if (entry.clips.Count > 0 || !Cache.ContainsKey(sourceKey)) Cache[sourceKey] = entry;
        }

        public static Entry Get(string sourceKey)
        {
            if (string.IsNullOrEmpty(sourceKey)) return Empty;
            if (Cache.TryGetValue(sourceKey, out var cached)) return cached;
            GameObject prefab = null;
            try { prefab = Host?.ResolvePrefab(sourceKey); }
            catch (Exception swallowed) { Log.Chatty($"FilmMotionLibrary.Get shrugged off {swallowed.GetType().Name}: {swallowed.Message}"); }
            var entry = prefab != null ? Build(prefab) : Empty;
            Cache[sourceKey] = entry;
            return entry;
        }

        public static IReadOnlyList<AnimationClip> Clips(string sourceKey) => Get(sourceKey).clips;

        public static AnimationClip Find(string sourceKey, string clipName)
        {
            if (string.IsNullOrEmpty(clipName)) return null;
            foreach (var clip in Get(sourceKey).clips)
                if (clip != null && clip.name == clipName) return clip;
            return null;
        }

        public static float ClipLength(string sourceKey, string clipName)
        {
            var clip = Find(sourceKey, clipName);
            return clip != null ? clip.length : 0f;
        }

        private static Entry Build(GameObject root)
        {
            var entry = new Entry();
            var seen = new HashSet<string>();
            Transform animated = null;
            foreach (var animator in root.GetComponentsInChildren<Animator>(true))
            {
                var controller = animator.runtimeAnimatorController;
                if (controller == null) continue;
                animated ??= animator.transform;
                entry.avatar ??= animator.avatar;
                foreach (var clip in controller.animationClips)
                    if (clip != null && seen.Add(clip.name)) entry.clips.Add(clip);
                if (entry.clips.Count > 0) break;
            }
            if (entry.clips.Count == 0)
            {
                foreach (var legacy in root.GetComponentsInChildren<Animation>(true))
                {
                    foreach (AnimationState state in legacy)
                        if (state.clip != null && seen.Add(state.clip.name)) entry.clips.Add(state.clip);
                    if (entry.clips.Count > 0) { animated = legacy.transform; break; }
                }
            }
            entry.clips.Sort((a, b) => string.Compare(a.name, b.name, StringComparison.OrdinalIgnoreCase));
            entry.animatorPath = animated != null ? PathFrom(root.transform, animated) : "";
            return entry;
        }

        public static string PathFrom(Transform root, Transform target)
        {
            if (target == null || target == root) return "";
            var parts = new List<string>();
            for (var t = target; t != null && t != root; t = t.parent) parts.Add(t.name);
            parts.Reverse();
            return string.Join("/", parts);
        }

        public static GameObject Target(GameObject puppetRoot, string sourceKey)
        {
            if (puppetRoot == null) return null;
            var entry = Get(sourceKey);
            string path = entry.animatorPath;
            var found = string.IsNullOrEmpty(path) ? null : puppetRoot.transform.Find(path);
            var target = found != null ? found.gameObject : puppetRoot;
            if (entry.clips.Count > 0 && !target.TryGetComponent<Animator>(out _) && !entry.clips.TrueForAll(c => c == null || c.legacy))
            {
                var animator = target.AddComponent<Animator>();
                animator.runtimeAnimatorController = null;
                animator.avatar = entry.avatar;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }
            return target;
        }

        public static bool Active(FilmPuppetData data, float t, out FilmMotionClip current, out FilmMotionClip previous)
        {
            current = previous = null;
            if (data?.motions == null) return false;
            foreach (var motion in data.motions)
            {
                if (motion.muted) continue;
                float length = ClipLength(data.sourceKey, motion.clipName);
                if (Find(data.sourceKey, motion.clipName) == null) continue;
                if (t < motion.start || t > motion.End(length)) continue;
                if (current == null || motion.start >= current.start)
                {
                    previous = current;
                    current = motion;
                }
                else if (previous == null || motion.start > previous.start) previous = motion;
            }
            if (current != null && previous != null && t - current.start >= current.blendIn) previous = null;
            return current != null;
        }
    }

    public static class FilmTemplates
    {
        public const int MaxNodes = 4096;

        private static readonly HashSet<Type> KeptTypes = new HashSet<Type>
        {
            typeof(Transform), typeof(RectTransform), typeof(MeshFilter), typeof(MeshRenderer), typeof(SkinnedMeshRenderer),
            typeof(ParticleSystem), typeof(ParticleSystemRenderer), typeof(Light), typeof(LineRenderer), typeof(TrailRenderer),
            typeof(LODGroup), typeof(SpriteRenderer), typeof(BillboardRenderer), typeof(TextMesh)
        };

        private static GameObject container;
        private static readonly List<Component> ComponentBuffer = new List<Component>();

        public static Action<GameObject> PuppetCreated;

        private struct SavedBlock
        {
            public int renderer;
            public int materialIndex;
            public MaterialPropertyBlock block;
        }

        private static readonly Dictionary<int, SavedBlock[]> Blocks = new Dictionary<int, SavedBlock[]>();
        private static readonly List<Renderer> RendererBuffer = new List<Renderer>();
        private static readonly List<Material> BlockMaterialBuffer = new List<Material>();

        public static Transform Container
        {
            get
            {
                if (container == null)
                {
                    container = new GameObject("GPhys Filmmaker Templates");
                    container.SetActive(false);
                    container.hideFlags = HideFlags.DontSave;
                    if (Application.isPlaying) Object.DontDestroyOnLoad(container);
                }
                return container.transform;
            }
        }

        public static bool IsRecordedRenderer(Renderer renderer) =>
            renderer is MeshRenderer || renderer is SkinnedMeshRenderer || renderer is ParticleSystemRenderer ||
            renderer is LineRenderer || renderer is TrailRenderer || renderer is SpriteRenderer || renderer is BillboardRenderer;

        public static FilmRendererKind KindOf(Renderer renderer)
        {
            switch (renderer)
            {
                case SkinnedMeshRenderer _: return FilmRendererKind.Skinned;
                case MeshRenderer _: return FilmRendererKind.Mesh;
                case ParticleSystemRenderer _: return FilmRendererKind.Particle;
                case LineRenderer _: return FilmRendererKind.Line;
                case TrailRenderer _: return FilmRendererKind.Trail;
                default: return FilmRendererKind.Other;
            }
        }

        public static void CollectNodes(Transform root, List<Transform> nodes, List<int> parents, int max = MaxNodes)
        {
            nodes.Clear();
            parents.Clear();
            var stack = new Stack<(Transform t, int parent)>();
            stack.Push((root, -1));
            while (stack.Count > 0 && nodes.Count < max)
            {
                var (t, parent) = stack.Pop();
                int index = nodes.Count;
                nodes.Add(t);
                parents.Add(parent);
                for (int c = t.childCount - 1; c >= 0; c--) stack.Push((t.GetChild(c), index));
            }
        }

        public static int[] ComputeSubtreeEnds(List<int> parents)
        {
            var ends = new int[parents.Count];
            for (int i = 0; i < ends.Length; i++) ends[i] = i + 1;
            for (int i = parents.Count - 1; i >= 0; i--)
            {
                int p = parents[i];
                if (p >= 0 && ends[i] > ends[p]) ends[p] = ends[i];
            }
            return ends;
        }

        public static void GatherComponents(IList<Transform> nodes, List<(int node, Renderer r)> renderers,
            List<(int node, Light l)> lights, List<(int node, ParticleSystem p)> particles, List<(int node, LineRenderer l)> lines)
        {
            renderers?.Clear();
            lights?.Clear();
            particles?.Clear();
            lines?.Clear();
            for (int i = 0; i < nodes.Count; i++)
            {
                var node = nodes[i];
                if (node == null) continue;
                ComponentBuffer.Clear();
                node.GetComponents(ComponentBuffer);
                foreach (var component in ComponentBuffer)
                {
                    switch (component)
                    {
                        case Renderer r when renderers != null && IsRecordedRenderer(r):
                            renderers.Add((i, r));
                            if (lines != null && r is LineRenderer line) lines.Add((i, line));
                            break;
                        case Light l when lights != null:
                            lights.Add((i, l));
                            break;
                        case ParticleSystem p when particles != null:
                            particles.Add((i, p));
                            break;
                    }
                }
            }
        }

        public static GameObject CreateTemplate(GameObject source, string label = null) => CreateTemplate(source, label, false);

        public static Action<GameObject, GameObject> CloneHook;

        public static GameObject CreateTemplate(GameObject source, string label, bool deferStrip)
        {
            if (source == null) return null;
            long p = FilmRecorder.Stamp();
            var blocks = CaptureBlocks(source);
            FilmRecorder.Spent(16, p);
            p = FilmRecorder.Stamp();
            var clone = Object.Instantiate(source, Container, true);
            FilmRecorder.Spent(14, p);
            clone.name = string.IsNullOrEmpty(label) ? CleanName(source.name) : label;
            if (CloneHook != null)
            {
                try { CloneHook(source, clone); }
                catch (Exception e) { Log.Warn("[GPhys Filmmaker] Could not adjust the copy of " + clone.name + ": " + e.Message); }
            }
            p = FilmRecorder.Stamp();
            PrepareVisuals(clone);
            FilmRecorder.Spent(15, p);
            if (deferStrip) PendingStrips[clone] = StripSteps(clone).GetEnumerator();
            else Strip(clone);
            if (blocks != null)
            {
                Blocks[clone.GetInstanceID()] = blocks;
                ApplyBlocks(clone, blocks);
            }
            return clone;
        }

        private static SavedBlock[] CaptureBlocks(GameObject source)
        {
            List<SavedBlock> found = null;
            RecordedRenderers(source, RendererBuffer);
            for (int i = 0; i < RendererBuffer.Count; i++)
            {
                var renderer = RendererBuffer[i];
                if (renderer == null || !renderer.HasPropertyBlock()) continue;
                var whole = new MaterialPropertyBlock();
                renderer.GetPropertyBlock(whole);
                if (!whole.isEmpty) (found ??= new List<SavedBlock>()).Add(new SavedBlock { renderer = i, materialIndex = -1, block = whole });
                BlockMaterialBuffer.Clear();
                renderer.GetSharedMaterials(BlockMaterialBuffer);
                for (int m = 0; m < BlockMaterialBuffer.Count; m++)
                {
                    var perMaterial = new MaterialPropertyBlock();
                    renderer.GetPropertyBlock(perMaterial, m);
                    if (!perMaterial.isEmpty) (found ??= new List<SavedBlock>()).Add(new SavedBlock { renderer = i, materialIndex = m, block = perMaterial });
                }
            }
            return found?.ToArray();
        }

        private static void ApplyBlocks(GameObject root, SavedBlock[] blocks)
        {
            RecordedRenderers(root, RendererBuffer);
            foreach (var saved in blocks)
            {
                if (saved.renderer >= RendererBuffer.Count) continue;
                var renderer = RendererBuffer[saved.renderer];
                if (renderer == null) continue;
                if (saved.materialIndex < 0) renderer.SetPropertyBlock(saved.block);
                else renderer.SetPropertyBlock(saved.block, saved.materialIndex);
            }
        }

        private static void RecordedRenderers(GameObject root, List<Renderer> renderers)
        {
            renderers.Clear();
            root.GetComponentsInChildren(true, renderers);
            renderers.RemoveAll(r => r == null || !IsRecordedRenderer(r));
        }

        public static void CopyBlocks(GameObject template, GameObject clone)
        {
            if (template == null || clone == null || !Blocks.TryGetValue(template.GetInstanceID(), out var blocks)) return;
            ApplyBlocks(clone, blocks);
        }

        public static bool HasBlocks(GameObject template) => template != null && Blocks.ContainsKey(template.GetInstanceID());

        public static string CleanName(string name)
        {
            if (string.IsNullOrEmpty(name)) return "";
            name = name.Replace("(Clone)", "");
            return name.Trim();
        }

        private static readonly List<Component> SiblingBuffer = new List<Component>();
        private static readonly Dictionary<Type, Type[]> RequiredTypes = new Dictionary<Type, Type[]>();

        private static readonly Dictionary<GameObject, IEnumerator<bool>> PendingStrips = new Dictionary<GameObject, IEnumerator<bool>>();
        private static readonly List<GameObject> PendingBuffer = new List<GameObject>();

        public static int PendingStripCount => PendingStrips.Count;
        public static bool IsStripPending(GameObject template) => template != null && PendingStrips.ContainsKey(template);

        public static void FinishStrip(GameObject template)
        {
            if (template == null || !PendingStrips.TryGetValue(template, out var steps)) return;
            PendingStrips.Remove(template);
            while (steps.MoveNext()) { }
        }

        public static void StripSome(double budgetMs)
        {
            if (PendingStrips.Count == 0) return;
            long end = System.Diagnostics.Stopwatch.GetTimestamp() + (long)(budgetMs * System.Diagnostics.Stopwatch.Frequency / 1000.0);
            PendingBuffer.Clear();
            PendingBuffer.AddRange(PendingStrips.Keys);
            foreach (var template in PendingBuffer)
            {
                var steps = PendingStrips[template];
                bool more = template != null;
                while (more && System.Diagnostics.Stopwatch.GetTimestamp() < end) more = steps.MoveNext();
                if (!more) PendingStrips.Remove(template);
                if (System.Diagnostics.Stopwatch.GetTimestamp() >= end) break;
            }
        }

        public static void Strip(GameObject root)
        {
            foreach (bool _ in StripSteps(root)) { }
        }

        private static IEnumerable<bool> StripSteps(GameObject root)
        {
            var components = new List<Component>();
            for (int phase = 0; phase < 3; phase++)
            {
                for (int pass = 0; pass < 8; pass++)
                {
                    if (root == null) yield break;
                    components.Clear();
                    root.GetComponentsInChildren(true, components);
                    bool removedAny = false;
                    foreach (var component in components)
                    {
                        if (component == null || KeptTypes.Contains(component.GetType())) continue;
                        bool eligible = phase switch
                        {
                            0 => component is MonoBehaviour || component is Joint,
                            1 => !(component is Rigidbody) && !(component is Collider),
                            _ => true
                        };
                        bool required;
                        try { required = IsRequiredBySibling(component); }
                        catch (Exception) { continue; }
                        if (!eligible || required) continue;
                        try
                        {
                            Object.DestroyImmediate(component);
                            removedAny = true;
                        }
                        catch (Exception swallowed)
                        {
                            Log.Chatty($"FilmTemplates.StripSteps shrugged off {swallowed.GetType().Name}: {swallowed.Message}");
                        }
                        yield return true;
                    }
                    if (!removedAny) break;
                }
            }
        }

        public static bool IsRequiredBySibling(Component component)
        {
            var type = component.GetType();
            SiblingBuffer.Clear();
            component.GetComponents(SiblingBuffer);
            foreach (var other in SiblingBuffer)
            {
                if (other == null || ReferenceEquals(other, component)) continue;
                foreach (var required in Requirements(other.GetType()))
                {
                    if (!required.IsAssignableFrom(type)) continue;
                    bool spare = false;
                    foreach (var alt in SiblingBuffer)
                        if (alt != null && !ReferenceEquals(alt, component) && !ReferenceEquals(alt, other) && required.IsInstanceOfType(alt)) { spare = true; break; }
                    if (!spare) return true;
                }
            }
            return false;
        }

        private static Type[] Requirements(Type type)
        {
            if (RequiredTypes.TryGetValue(type, out var cached)) return cached;
            var list = new List<Type>();
            try
            {
                foreach (var attribute in type.GetCustomAttributes(typeof(RequireComponent), true))
                {
                    var require = (RequireComponent)attribute;
                    if (require.m_Type0 != null) list.Add(require.m_Type0);
                    if (require.m_Type1 != null) list.Add(require.m_Type1);
                    if (require.m_Type2 != null) list.Add(require.m_Type2);
                }
            }
            catch (Exception swallowed)
            {
                Log.Chatty($"FilmTemplates.Requirements shrugged off {swallowed.GetType().Name}: {swallowed.Message}");
            }
            return RequiredTypes[type] = list.ToArray();
        }

        private static readonly List<Renderer> VisualRenderers = new List<Renderer>();
        private static readonly List<MeshFilter> VisualFilters = new List<MeshFilter>();
        private static readonly List<ParticleSystem> VisualParticles = new List<ParticleSystem>();
        private static readonly Dictionary<Mesh, Mesh> MeshCopies = new Dictionary<Mesh, Mesh>();
        private static readonly Dictionary<Material, Material> MaterialCopies = new Dictionary<Material, Material>();

        private static void PrepareVisuals(GameObject root)
        {
            MeshCopies.Clear();
            MaterialCopies.Clear();
            root.GetComponentsInChildren(true, VisualRenderers);
            foreach (var renderer in VisualRenderers)
            {
                if (renderer == null) continue;
                if (renderer.forceRenderingOff)
                {
                    renderer.forceRenderingOff = false;
                    renderer.enabled = false;
                }
                CopyRuntimeMaterials(renderer);
                if (renderer is SkinnedMeshRenderer skinned)
                {
                    skinned.updateWhenOffscreen = true;
                    var copy = CopyRuntimeMesh(skinned.sharedMesh);
                    if (copy != skinned.sharedMesh) skinned.sharedMesh = copy;
                }
            }
            root.GetComponentsInChildren(true, VisualFilters);
            foreach (var filter in VisualFilters)
            {
                if (filter == null) continue;
                var copy = CopyRuntimeMesh(filter.sharedMesh);
                if (copy != filter.sharedMesh) filter.sharedMesh = copy;
            }
            VisualRenderers.Clear();
            VisualFilters.Clear();
            MeshCopies.Clear();
            MaterialCopies.Clear();
            root.GetComponentsInChildren(true, VisualParticles);
            foreach (var particles in VisualParticles)
            {
                if (particles != null)
                {
                    try
                    {
                        particles.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                        var main = particles.main;
                        main.playOnAwake = false;
                        uint seed = particles.randomSeed;
                        particles.useAutoRandomSeed = false;
                        particles.randomSeed = seed;
                    }
                    catch (Exception swallowed)
                    {
                        Log.Chatty($"FilmTemplates.PrepareVisuals shrugged off {swallowed.GetType().Name}: {swallowed.Message}");
                    }
                }
            }
            VisualParticles.Clear();
        }

        private static Mesh CopyRuntimeMesh(Mesh mesh)
        {
            if (mesh == null || !IsRuntimeObject(mesh) || !mesh.isReadable) return mesh;
            if (!MeshCopies.TryGetValue(mesh, out var copy))
            {
                copy = Object.Instantiate(mesh);
                MeshCopies[mesh] = copy;
            }
            return copy;
        }

        public static Transform SamePlace(Transform root, Transform target, Transform copyRoot)
        {
            if (root == null || target == null || copyRoot == null) return null;
            var path = new List<int>();
            for (var t = target; t != root; t = t.parent)
            {
                if (t == null) return null;
                path.Add(t.GetSiblingIndex());
            }
            var at = copyRoot;
            for (int i = path.Count - 1; i >= 0; i--)
            {
                if (path[i] >= at.childCount) return null;
                at = at.GetChild(path[i]);
            }
            return at;
        }

        public static bool IsRuntimeObject(Object obj) => obj != null && obj.GetInstanceID() < 0;

        private static readonly List<Material> MaterialBuffer = new List<Material>();

        private static void CopyRuntimeMaterials(Renderer renderer)
        {
            MaterialBuffer.Clear();
            renderer.GetSharedMaterials(MaterialBuffer);
            bool changed = false;
            for (int i = 0; i < MaterialBuffer.Count; i++)
            {
                var material = MaterialBuffer[i];
                if (material == null || !IsRuntimeObject(material)) continue;
                if (!MaterialCopies.TryGetValue(material, out var copy))
                {
                    copy = new Material(material) { name = material.name };
                    MaterialCopies[material] = copy;
                }
                MaterialBuffer[i] = copy;
                changed = true;
            }
            if (changed) renderer.sharedMaterials = MaterialBuffer.ToArray();
        }

        public static void DestroyTemplate(GameObject template)
        {
            if (template == null) return;
            PendingStrips.Remove(template);
            Blocks.Remove(template.GetInstanceID());
            if (Application.isPlaying) Object.Destroy(template);
            else Object.DestroyImmediate(template);
        }
    }

    public sealed class FilmPuppet
    {
        public GameObject root;
        public Transform[] nodes;
        public Renderer[] renderers;
        public Light[] lights;
        public ParticleSystem[] particles;
        public LineRenderer[] lines;
        public float[] particleSimTime;
        public int[] particleStartFrame;
        public FilmParticleState[] particleState;
        public int[] materialEventIndex;
        internal int[] blendEventIndex;
        public bool visible;
        public bool[] nodeActive;
        public FilmTrackData track;
        public string ownerId;
        public Vector3[] basePos;
        public Quaternion[] baseRot;
        public Vector3[] baseScale;
        public bool[] isBone;
        internal FilmSurfacePlayback[] surfacePlayback;

        private static readonly List<Transform> NodeBuffer = new List<Transform>();
        private static readonly List<int> ParentBuffer = new List<int>();

        public static FilmPuppet Create(GameObject template, FilmTrackData track, Transform parent, string ownerId)
        {
            FilmTemplates.FinishStrip(template);
            var root = Object.Instantiate(template, parent, false);
            root.name = string.IsNullOrEmpty(track?.label) ? template.name : track.label;
            root.hideFlags = HideFlags.DontSave;
            FilmTemplates.CopyBlocks(template, root);
            try { FilmTemplates.PuppetCreated?.Invoke(root); }
            catch (Exception e) { Log.Warn("[GPhys Filmmaker] Puppet setup failed: " + e.Message); }
            root.SetActive(true);
            var puppet = new FilmPuppet { root = root, track = track, ownerId = ownerId };
            FilmTemplates.CollectNodes(root.transform, NodeBuffer, ParentBuffer);
            int nodeCount = track != null ? track.nodes.Count : NodeBuffer.Count;
            puppet.nodes = new Transform[nodeCount];
            for (int i = 0; i < nodeCount && i < NodeBuffer.Count; i++) puppet.nodes[i] = NodeBuffer[i];
            puppet.nodeActive = new bool[nodeCount];
            for (int i = 0; i < nodeCount; i++) puppet.nodeActive[i] = puppet.nodes[i] != null && puppet.nodes[i].gameObject.activeSelf;
            puppet.basePos = new Vector3[nodeCount];
            puppet.baseRot = new Quaternion[nodeCount];
            puppet.baseScale = new Vector3[nodeCount];
            puppet.FindBones();
            if (track != null) puppet.Bind(track);
            else puppet.BindAll();
            return puppet;
        }

        private void FindBones()
        {
            var index = new Dictionary<Transform, int>();
            for (int i = 0; i < nodes.Length; i++) if (nodes[i] != null) index[nodes[i]] = i;
            bool[] found = null;
            foreach (var skinned in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var bones = skinned.bones;
                if (bones == null) continue;
                foreach (var bone in bones)
                {
                    if (bone == null || !index.TryGetValue(bone, out int at) || at == 0) continue;
                    (found ??= new bool[nodes.Length])[at] = true;
                }
            }
            isBone = found;
        }

        private void Bind(FilmTrackData data)
        {
            renderers = new Renderer[data.renderers.Count];
            materialEventIndex = new int[data.renderers.Count];
            blendEventIndex = new int[data.renderers.Count];
            for (int i = 0; i < materialEventIndex.Length; i++) materialEventIndex[i] = int.MinValue;
            for (int i = 0; i < renderers.Length; i++)
                renderers[i] = Nth<Renderer>(data.renderers[i].node, Ordinal(data.renderers, i, r => r.node), FilmTemplates.IsRecordedRenderer);
            lights = new Light[data.lights.Count];
            for (int i = 0; i < lights.Length; i++) lights[i] = Nth<Light>(data.lights[i].node, Ordinal(data.lights, i, l => l.node), null);
            particles = new ParticleSystem[data.particles.Count];
            for (int i = 0; i < particles.Length; i++)
                particles[i] = Nth<ParticleSystem>(data.particles[i].node, Ordinal(data.particles, i, p => p.node), null);
            lines = new LineRenderer[data.lines.Count];
            for (int i = 0; i < lines.Length; i++) lines[i] = Nth<LineRenderer>(data.lines[i].node, Ordinal(data.lines, i, l => l.node), null);
            particleSimTime = new float[particles.Length];
            particleStartFrame = new int[particles.Length];
            particleState = new FilmParticleState[particles.Length];
            for (int i = 0; i < particles.Length; i++) particleSimTime[i] = -1f;
            surfacePlayback = new FilmSurfacePlayback[data.surfaces.Count];
            for (int i = 0; i < surfacePlayback.Length; i++)
            {
                var surface = data.surfaces[i];
                if ((uint)surface.renderer < renderers.Length)
                    surfacePlayback[i] = new FilmSurfacePlayback(surface, renderers[surface.renderer]);
            }
        }

        private void BindAll()
        {
            var r = new List<(int, Renderer)>();
            var l = new List<(int, Light)>();
            var p = new List<(int, ParticleSystem)>();
            var ln = new List<(int, LineRenderer)>();
            FilmTemplates.GatherComponents(nodes, r, l, p, ln);
            renderers = r.ConvertAll(x => x.Item2).ToArray();
            lights = l.ConvertAll(x => x.Item2).ToArray();
            particles = p.ConvertAll(x => x.Item2).ToArray();
            lines = ln.ConvertAll(x => x.Item2).ToArray();
            materialEventIndex = new int[renderers.Length];
            particleSimTime = new float[particles.Length];
            particleStartFrame = new int[particles.Length];
            particleState = new FilmParticleState[particles.Length];
        }

        private static int Ordinal<T>(List<T> list, int index, Func<T, int> nodeOf)
        {
            int node = nodeOf(list[index]), ordinal = 0;
            for (int i = 0; i < index; i++)
                if (nodeOf(list[i]) == node) ordinal++;
            return ordinal;
        }

        private static readonly List<Component> Buffer = new List<Component>();

        private T Nth<T>(int node, int ordinal, Func<T, bool> filter) where T : Component
        {
            if (node < 0 || node >= nodes.Length || nodes[node] == null) return null;
            Buffer.Clear();
            nodes[node].GetComponents(typeof(T), Buffer);
            int seen = 0;
            foreach (var component in Buffer)
            {
                if (!(component is T typed) || (filter != null && !filter(typed))) continue;
                if (seen++ == ordinal) return typed;
            }
            return null;
        }

        public void SetVisible(bool value)
        {
            if (visible == value || root == null) return;
            visible = value;
            root.SetActive(value);
            if (!value && particleSimTime != null)
                for (int i = 0; i < particleSimTime.Length; i++) particleSimTime[i] = -1f;
        }

        public void Destroy()
        {
            if (surfacePlayback != null) foreach (var surface in surfacePlayback) surface?.Dispose();
            surfacePlayback = null;
            if (root == null) return;
            if (Application.isPlaying) Object.Destroy(root);
            else Object.DestroyImmediate(root);
            root = null;
        }
    }

    public enum FilmViewMode
    {
        Scene,
        Work,
        Camera
    }

    public struct FilmCameraPose
    {
        public Vector3 position;
        public Quaternion rotation;
        public float fov;
        public float near;
        public float far;
        public FilmCameraData data;
    }

    public sealed class FilmScene
    {
        private readonly IFilmHost host;
        private readonly FilmPlayback playback;
        private GameObject root;
        private Camera camera;
        private Camera backdrop;
        private AudioListener listener;
        private IFilmPostFx postFx;
        private readonly Dictionary<string, Light> lights = new Dictionary<string, Light>();
        private readonly Dictionary<Light, float> mapLightIntensity = new Dictionary<Light, float>();
        private bool environmentSaved;
        private Color savedAmbient;
        private UnityEngine.Rendering.AmbientMode savedAmbientMode;
        private float savedAmbientIntensity;
        private bool savedFog;
        private Color savedFogColor;
        private float savedFogDensity;
        private FogMode savedFogMode;
        private CameraClearFlags baseClearFlags;
        private Color baseBackground;
        private Camera disabledSourceCamera;
        private AudioListener disabledListener;

        public Camera Camera => camera;
        public Transform Root => root != null ? root.transform : null;
        public IFilmPostFx PostFx => postFx;
        public FilmCameraPose LastPose { get; private set; }

        public FilmScene(IFilmHost host, FilmPlayback playback)
        {
            this.host = host;
            this.playback = playback;
        }

        public void Create()
        {
            if (root != null) return;
            root = new GameObject("GPhys Filmmaker Scene") { hideFlags = HideFlags.DontSave };
            if (Application.isPlaying) Object.DontDestroyOnLoad(root);
            var backdropObject = new GameObject("Filmmaker Backdrop");
            backdropObject.transform.SetParent(root.transform, false);
            backdrop = backdropObject.AddComponent<Camera>();
            backdrop.clearFlags = CameraClearFlags.SolidColor;
            backdrop.backgroundColor = new Color(0.09f, 0.09f, 0.1f);
            backdrop.cullingMask = 0;
            backdrop.depth = 90;
            backdrop.enabled = false;
            var cameraObject = new GameObject("Filmmaker Camera");
            cameraObject.transform.SetParent(root.transform, false);
            camera = cameraObject.AddComponent<Camera>();
            camera.depth = 91;
            camera.enabled = false;
            host.ConfigureFilmCamera(camera, true);
            host.ConfigureFilmCamera(backdrop, false);
            backdrop.cullingMask = 0;
            baseClearFlags = camera.clearFlags;
            baseBackground = camera.backgroundColor;
            try { postFx = host.CreatePostFx(); }
            catch (Exception e) { Log.Warn("[GPhys Filmmaker] Post effects unavailable: " + e.Message); }
        }

        public void Destroy()
        {
            SetPresenting(false);
            RestoreEnvironment();
            postFx?.Dispose();
            postFx = null;
            lights.Clear();
            if (root != null) FilmDefaultHost.DestroyObject(root);
            root = null;
            camera = null;
        }

        public void SetPresenting(bool presenting)
        {
            if (camera == null) return;
            camera.enabled = presenting;
            backdrop.enabled = presenting;
            try { host.SetEditorShowing(presenting); }
            catch (Exception e) { Log.Warn("[GPhys Filmmaker] Could not hand the screen to the editor: " + e.Message); }
            if (presenting)
            {
                var source = host.SourceCamera;
                if (source != null && source != camera && source.enabled)
                {
                    disabledSourceCamera = source;
                    source.enabled = false;
                }
                var gameListener = Object.FindFirstObjectByType<AudioListener>();
                if (gameListener != null && gameListener.enabled && gameListener.gameObject != camera.gameObject)
                {
                    disabledListener = gameListener;
                    gameListener.enabled = false;
                }
                if (listener == null) listener = camera.gameObject.AddComponent<AudioListener>();
                listener.enabled = true;
            }
            else
            {
                if (listener != null) listener.enabled = false;
                if (disabledListener != null) disabledListener.enabled = true;
                disabledListener = null;
                if (disabledSourceCamera != null) disabledSourceCamera.enabled = true;
                disabledSourceCamera = null;
            }
        }

        public void SetViewport(Rect normalized)
        {
            if (camera != null) camera.rect = normalized;
        }

        public FilmCameraPose ResolveCamera(FilmProject project, float t, FilmViewMode mode, string cameraId)
        {
            FilmCameraData data = null;
            if (mode == FilmViewMode.Camera) data = project.FindCamera(cameraId);
            else if (mode == FilmViewMode.Scene)
            {
                var shot = project.ShotAt(t);
                data = shot != null ? project.FindCamera(shot.cameraId) : project.cameras.Count > 0 && project.shots.Count == 0 ? project.cameras[0] : null;
            }
            if (data == null) return WorkPose(project.view);
            return Evaluate(project, data, t);
        }

        public static FilmCameraPose WorkPose(FilmViewState view) => new FilmCameraPose
        {
            position = view.workCameraPosition,
            rotation = Quaternion.Euler(view.workCameraEuler),
            fov = view.workCameraFov,
            near = 0.03f,
            far = 5000f
        };

        public FilmCameraPose Evaluate(FilmProject project, FilmCameraData data, float t)
        {
            var pos = data.position.Evaluate(t);
            var rot = data.rotation.Evaluate(t);
            float fov = data.fov.Evaluate(t);
            if (data.attach.IsSet && playback.TryGetAttachment(project, data.attach, t, out var ap, out var ar))
            {
                pos = ap + (data.attach.followRotation ? ar * pos : pos);
                if (data.attach.followRotation) rot = ar * rot;
                if (!data.fov.IsAnimated && playback.TryGetRecordedFov(project, data.attach, t, out float recordedFov)) fov = recordedFov;
            }
            if (data.lookAt.IsSet && playback.TryGetAttachment(project, data.lookAt, t, out var target, out _))
            {
                var direction = target - pos;
                if (direction.sqrMagnitude > 1e-6f) rot = Quaternion.LookRotation(direction, Vector3.up);
            }
            float roll = data.roll.Evaluate(t);
            if (Mathf.Abs(roll) > 1e-4f) rot = rot * Quaternion.Euler(0f, 0f, roll);
            float shake = data.shake.Evaluate(t);
            if (shake > 1e-4f)
            {
                float f = Mathf.Max(0.01f, data.shakeFrequency.Evaluate(t));
                float seed = (data.id?.GetHashCode() ?? 0) % 1000 * 0.137f;
                rot = rot * Quaternion.Euler(
                    (Mathf.PerlinNoise(seed, t * f) - 0.5f) * 2f * shake,
                    (Mathf.PerlinNoise(seed + 17.3f, t * f) - 0.5f) * 2f * shake,
                    (Mathf.PerlinNoise(seed + 41.9f, t * f) - 0.5f) * shake);
            }
            return new FilmCameraPose { position = pos, rotation = rot, fov = Mathf.Clamp(fov, 1f, 179f), near = data.nearClip, far = data.farClip, data = data };
        }

        public void Apply(FilmProject project, float t, FilmCameraPose pose)
        {
            if (camera == null) return;
            LastPose = pose;
            camera.transform.SetPositionAndRotation(pose.position, pose.rotation);
            camera.fieldOfView = pose.fov;
            camera.nearClipPlane = Mathf.Max(0.001f, pose.near);
            camera.farClipPlane = Mathf.Max(camera.nearClipPlane + 1f, pose.far);
            SyncLights(project, t);
            ApplyEnvironment(project.environment, t);
            postFx?.Apply(project.effects, t, pose.data, project.effects.enabled);
        }

        private void SyncLights(FilmProject project, float t)
        {
            List<string> removed = null;
            foreach (var pair in lights)
            {
                if (project.FindLight(pair.Key) != null && pair.Value != null) continue;
                (removed ??= new List<string>()).Add(pair.Key);
            }
            if (removed != null)
                foreach (string id in removed)
                {
                    if (lights[id] != null) FilmDefaultHost.DestroyObject(lights[id].gameObject);
                    lights.Remove(id);
                }
            foreach (var data in project.lights)
            {
                if (!lights.TryGetValue(data.id, out var light) || light == null)
                {
                    var go = new GameObject("Film Light " + data.name);
                    go.transform.SetParent(root.transform, false);
                    light = go.AddComponent<Light>();
                    lights[data.id] = light;
                }
                ApplyLight(project, data, light, t);
            }
        }

        private void ApplyLight(FilmProject project, FilmLightData data, Light light, float t)
        {
            var pos = data.position.Evaluate(t);
            var rot = data.rotation.Evaluate(t);
            if (data.attach.IsSet && playback.TryGetAttachment(project, data.attach, t, out var ap, out var ar))
            {
                pos = ap + (data.attach.followRotation ? ar * pos : pos);
                if (data.attach.followRotation) rot = ar * rot;
            }
            light.transform.SetPositionAndRotation(pos, rot);
            light.type = data.type;
            light.color = data.color.Evaluate(t);
            float intensity = Mathf.Max(0f, data.intensity.Evaluate(t));
            float flicker = Mathf.Clamp01(data.flicker.Evaluate(t));
            if (flicker > 0f) intensity *= 1f - flicker * Mathf.PerlinNoise(t * 13.7f, (data.id?.GetHashCode() ?? 0) % 97);
            light.intensity = intensity;
            light.range = Mathf.Max(0.01f, data.range.Evaluate(t));
            light.spotAngle = Mathf.Clamp(data.spotAngle.Evaluate(t), 1f, 179f);
            light.innerSpotAngle = Mathf.Clamp(data.innerSpotAngle.Evaluate(t), 0f, light.spotAngle);
            light.shadows = data.shadows;
            light.shadowStrength = data.shadowStrength;
            light.enabled = data.on.Evaluate(t) >= 0.5f;
        }

        private void ApplyEnvironment(FilmEnvironment env, float t)
        {
            bool any = env.overrideAmbient || env.overrideFog || env.dimMapLights;
            if (any && !environmentSaved) SaveEnvironment();
            if (env.overrideAmbient)
            {
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
                RenderSettings.ambientLight = env.ambient.Evaluate(t) * Mathf.Max(0f, env.ambientIntensity.Evaluate(t));
            }
            else if (environmentSaved)
            {
                RenderSettings.ambientMode = savedAmbientMode;
                RenderSettings.ambientLight = savedAmbient;
                RenderSettings.ambientIntensity = savedAmbientIntensity;
            }
            if (env.overrideFog)
            {
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.ExponentialSquared;
                RenderSettings.fogColor = env.fogColor.Evaluate(t);
                RenderSettings.fogDensity = Mathf.Max(0f, env.fogDensity.Evaluate(t));
            }
            else if (environmentSaved)
            {
                RenderSettings.fog = savedFog;
                RenderSettings.fogMode = savedFogMode;
                RenderSettings.fogColor = savedFogColor;
                RenderSettings.fogDensity = savedFogDensity;
            }
            if (env.dimMapLights)
            {
                float scale = Mathf.Max(0f, env.mapLightScale.Evaluate(t));
                foreach (var pair in mapLightIntensity)
                    if (pair.Key != null) pair.Key.intensity = pair.Value * scale;
            }
            else
            {
                foreach (var pair in mapLightIntensity)
                    if (pair.Key != null) pair.Key.intensity = pair.Value;
            }
            if (env.overrideBackground)
            {
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = env.background.Evaluate(t);
            }
            else
            {
                camera.clearFlags = baseClearFlags;
                camera.backgroundColor = baseBackground;
            }
        }

        private void SaveEnvironment()
        {
            environmentSaved = true;
            savedAmbient = RenderSettings.ambientLight;
            savedAmbientMode = RenderSettings.ambientMode;
            savedAmbientIntensity = RenderSettings.ambientIntensity;
            savedFog = RenderSettings.fog;
            savedFogColor = RenderSettings.fogColor;
            savedFogDensity = RenderSettings.fogDensity;
            savedFogMode = RenderSettings.fogMode;
            mapLightIntensity.Clear();
            foreach (var light in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (root != null && light.transform.IsChildOf(root.transform)) continue;
                if (playback.Root != null && light.transform.IsChildOf(playback.Root)) continue;
                mapLightIntensity[light] = light.intensity;
            }
        }

        public void RestoreEnvironment()
        {
            if (!environmentSaved) return;
            environmentSaved = false;
            RenderSettings.ambientLight = savedAmbient;
            RenderSettings.ambientMode = savedAmbientMode;
            RenderSettings.ambientIntensity = savedAmbientIntensity;
            RenderSettings.fog = savedFog;
            RenderSettings.fogColor = savedFogColor;
            RenderSettings.fogDensity = savedFogDensity;
            RenderSettings.fogMode = savedFogMode;
            foreach (var pair in mapLightIntensity)
                if (pair.Key != null) pair.Key.intensity = pair.Value;
            mapLightIntensity.Clear();
        }

        public void SetLightsVisible(bool visible)
        {
            foreach (var light in lights.Values)
                if (light != null) light.gameObject.SetActive(visible);
        }
    }

    public static class FilmOverlay
    {
        private static Material solid;
        private static Font font;
        private static Texture2D white;

        public static Font Font
        {
            get
            {
                if (font == null)
                {
                    try { font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); } catch (Exception swallowed) { Log.Chatty($"FilmOverlay.Font shrugged off {swallowed.GetType().Name}: {swallowed.Message}"); }
                    if (font == null) try { font = Resources.GetBuiltinResource<Font>("Arial.ttf"); } catch (Exception swallowed) { Log.Chatty($"FilmOverlay.Font shrugged off {swallowed.GetType().Name}: {swallowed.Message}"); }
                }
                return font;
            }
        }

        public static Texture2D White
        {
            get
            {
                if (white == null)
                {
                    white = new Texture2D(1, 1) { hideFlags = HideFlags.DontSave };
                    white.SetPixel(0, 0, Color.white);
                    white.Apply();
                }
                return white;
            }
        }

        private static Material Solid
        {
            get
            {
                if (solid == null)
                {
                    var shader = Shader.Find("Hidden/Internal-Colored");
                    solid = new Material(shader) { hideFlags = HideFlags.DontSave };
                    solid.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                    solid.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                    solid.SetInt("_Cull", (int)UnityEngine.Rendering.CullMode.Off);
                    solid.SetInt("_ZWrite", 0);
                    solid.SetInt("_ZTest", (int)UnityEngine.Rendering.CompareFunction.Always);
                }
                return solid;
            }
        }

        public static float LetterboxFraction(float targetAspect, float frameAspect)
        {
            if (targetAspect <= 0.01f || frameAspect <= 0.01f || targetAspect <= frameAspect) return 0f;
            return (1f - frameAspect / targetAspect) * 0.5f;
        }

        public static void DrawGL(FilmProject project, float t, int width, int height)
        {
            var fx = project.effects;
            GL.PushMatrix();
            GL.LoadPixelMatrix(0, width, 0, height);
            float bar = LetterboxFraction(fx.letterbox.Evaluate(t), width / (float)height) * height;
            if (bar > 0.5f)
            {
                Quad(0, 0, width, bar, Color.black);
                Quad(0, height - bar, width, bar, Color.black);
            }
            foreach (var title in project.titles)
            {
                float alpha = title.AlphaAt(t);
                if (alpha <= 0.001f || string.IsNullOrEmpty(title.text)) continue;
                int size = Mathf.Clamp(Mathf.RoundToInt(title.size * height), 4, 512);
                float x = title.position.x * width, y = (1f - title.position.y) * height;
                if (title.shadow) TextGL(title.text, x + size * 0.06f, y - size * 0.06f, size, title.align, new Color(0f, 0f, 0f, alpha * 0.75f));
                var color = title.color;
                color.a = alpha;
                TextGL(title.text, x, y, size, title.align, color);
            }
            var fade = fx.fade.Evaluate(t);
            if (fade.a > 0.001f) Quad(0, 0, width, height, fade);
            GL.PopMatrix();
        }

        private static void Quad(float x, float y, float w, float h, Color color)
        {
            Solid.SetPass(0);
            GL.Begin(GL.QUADS);
            GL.Color(color);
            GL.Vertex3(x, y, 0);
            GL.Vertex3(x, y + h, 0);
            GL.Vertex3(x + w, y + h, 0);
            GL.Vertex3(x + w, y, 0);
            GL.End();
        }

        private static void TextGL(string text, float x, float y, int size, int align, Color color)
        {
            var f = Font;
            if (f == null) return;
            f.RequestCharactersInTexture(text, size, FontStyle.Normal);
            float width = 0f;
            foreach (char c in text)
                if (f.GetCharacterInfo(c, out var info, size, FontStyle.Normal)) width += info.advance;
            float pen = align == 0 ? x : align == 2 ? x - width : x - width * 0.5f;
            float baseline = y - size * 0.35f;
            f.material.SetPass(0);
            GL.Begin(GL.QUADS);
            GL.Color(color);
            foreach (char c in text)
            {
                if (!f.GetCharacterInfo(c, out var info, size, FontStyle.Normal)) continue;
                float x0 = pen + info.minX, x1 = pen + info.maxX;
                float y0 = baseline + info.minY, y1 = baseline + info.maxY;
                GL.TexCoord(info.uvBottomLeft); GL.Vertex3(x0, y0, 0);
                GL.TexCoord(info.uvTopLeft); GL.Vertex3(x0, y1, 0);
                GL.TexCoord(info.uvTopRight); GL.Vertex3(x1, y1, 0);
                GL.TexCoord(info.uvBottomRight); GL.Vertex3(x1, y0, 0);
                pen += info.advance;
            }
            GL.End();
        }

        public static void DrawGUI(FilmProject project, float t, Rect frame)
        {
            var fx = project.effects;
            var previous = GUI.color;
            float bar = LetterboxFraction(fx.letterbox.Evaluate(t), frame.width / Mathf.Max(1f, frame.height)) * frame.height;
            if (bar > 0.5f)
            {
                GUI.color = Color.black;
                GUI.DrawTexture(new Rect(frame.x, frame.y, frame.width, bar), White);
                GUI.DrawTexture(new Rect(frame.x, frame.yMax - bar, frame.width, bar), White);
            }
            foreach (var title in project.titles)
            {
                float alpha = title.AlphaAt(t);
                if (alpha <= 0.001f || string.IsNullOrEmpty(title.text)) continue;
                var style = new GUIStyle(GUI.skin.label)
                {
                    font = Font,
                    fontSize = Mathf.Clamp(Mathf.RoundToInt(title.size * frame.height), 4, 512),
                    alignment = title.align == 0 ? TextAnchor.MiddleLeft : title.align == 2 ? TextAnchor.MiddleRight : TextAnchor.MiddleCenter,
                    wordWrap = false,
                    clipping = TextClipping.Overflow
                };
                float x = frame.x + title.position.x * frame.width, y = frame.y + title.position.y * frame.height;
                var rect = title.align == 0 ? new Rect(x, y - 200, 4000, 400) : title.align == 2 ? new Rect(x - 4000, y - 200, 4000, 400) : new Rect(x - 2000, y - 200, 4000, 400);
                if (title.shadow)
                {
                    GUI.color = new Color(0f, 0f, 0f, alpha * 0.75f);
                    float o = style.fontSize * 0.06f;
                    GUI.Label(new Rect(rect.x + o, rect.y + o, rect.width, rect.height), title.text, style);
                }
                var color = title.color;
                color.a = alpha;
                GUI.color = color;
                GUI.Label(rect, title.text, style);
            }
            var fade = fx.fade.Evaluate(t);
            if (fade.a > 0.001f)
            {
                GUI.color = fade;
                GUI.DrawTexture(frame, White);
            }
            GUI.color = previous;
        }
    }

    public sealed class FilmMapInfo
    {
        public string id = "";
        public string title = "";
        public string group = "";
        public Texture icon;
    }

    public abstract class FilmMapHandle
    {
        public string Id { get; internal set; } = "";
        public string Title { get; set; } = "";
        public Scene Scene { get; protected set; }
        public bool Owned { get; protected set; } = true;
        public bool Loaded => Scene.IsValid() && Scene.isLoaded;
        public bool Visible { get; private set; } = true;

        private readonly Dictionary<GameObject, bool> rootStates = new Dictionary<GameObject, bool>();

        public abstract Task LoadAsync(Action<string> status);

        public virtual async Task UnloadAsync()
        {
            if (!Owned || !Loaded) return;
            SetVisible(true);
            var unload = SceneManager.UnloadSceneAsync(Scene, UnloadSceneOptions.UnloadAllEmbeddedSceneObjects);
            if (unload != null) await Awaitable.FromAsyncOperation(unload);
        }

        public virtual void SetVisible(bool visible)
        {
            if (Owned && Loaded)
            {
                if (!visible)
                {
                    foreach (var root in Scene.GetRootGameObjects())
                    {
                        if (!rootStates.ContainsKey(root)) rootStates[root] = root.activeSelf;
                        root.SetActive(false);
                    }
                }
                else
                {
                    foreach (var root in Scene.GetRootGameObjects())
                        root.SetActive(!rootStates.TryGetValue(root, out bool was) || was);
                    rootStates.Clear();
                }
            }
            Visible = visible;
        }

        public virtual Material Skybox
        {
            get
            {
                if (!Loaded) return null;
                foreach (var root in Scene.GetRootGameObjects())
                    if (root.TryGetComponent<Skybox>(out var sky) && sky.material != null) return sky.material;
                return null;
            }
        }

        public virtual bool TryGetSpawn(out Vector3 position, out Quaternion rotation) =>
            FilmMapLoader.GuessSpawn(Scene, out position, out rotation);

        public virtual bool MovePlayerToSpawn(IFilmHost host)
        {
            if (!TryGetSpawn(out var position, out var rotation)) return false;
            host.MovePlayer(position, rotation);
            return true;
        }
    }

    public sealed class FilmSceneMapHandle : FilmMapHandle
    {
        public readonly string Path;

        public FilmSceneMapHandle(string path, string title)
        {
            Path = path;
            Title = title;
        }

        public override async Task LoadAsync(Action<string> status)
        {
            var existing = SceneManager.GetSceneByPath(Path);
            if (existing.IsValid() && existing.isLoaded)
            {
                Scene = existing;
                Owned = false;
                return;
            }
            var load = SceneManager.LoadSceneAsync(Path, LoadSceneMode.Additive)
                ?? throw new InvalidOperationException("Could not start loading " + Title + ".");
            while (!load.isDone)
            {
                status?.Invoke($"Loading {Title} {load.progress * 100f:0}%");
                await Awaitable.NextFrameAsync();
            }
            var scene = SceneManager.GetSceneByPath(Path);
            if (!scene.IsValid() || !scene.isLoaded) throw new InvalidOperationException(Title + " did not load.");
            Scene = scene;
            Owned = true;
        }

        public static string TitleFromPath(string path) => System.IO.Path.GetFileNameWithoutExtension(path ?? "");
    }

    public sealed class FilmMapLoader : IDisposable
    {
        public const string BaseId = "";

        private readonly IFilmHost host;
        private readonly Dictionary<string, FilmMapHandle> cache = new Dictionary<string, FilmMapHandle>();
        private readonly Dictionary<string, string> errors = new Dictionary<string, string>();
        private readonly Dictionary<string, (Vector3 position, Quaternion rotation)> playerPoses =
            new Dictionary<string, (Vector3, Quaternion)>();
        private readonly HashSet<string> visited = new HashSet<string>();
        private readonly List<string> pending = new List<string>();
        private Scene baseScene;
        private bool baseCaptured;
        private LightProbes baseProbes;
        private bool baseProbesCopied;
        private LightProbes desiredProbes;
        private bool overrideProbes;
        private bool disposed;

        public string ActiveId { get; private set; } = BaseId;
        public string LoadingId { get; private set; }
        public string Status { get; private set; } = "";
        public bool MovePlayer = true;
        public int ProbeAssignments { get; private set; }

        public event Action<string, string> Switching;
        public event Action<string> Switched;
        public event Action<string> MapLoaded;
        public event Action<string, string> MapFailed;

        public FilmMapLoader(IFilmHost host)
        {
            this.host = host;
            Camera.onPreCull += OnPreCull;
            RenderPipelineManager.beginContextRendering += OnBeginRendering;
        }

        public IEnumerable<FilmMapHandle> Cached => cache.Values;
        public int CachedCount => cache.Count;
        public bool Busy => LoadingId != null || pending.Count > 0;
        public string BaseTitle => host.BaseMapTitle;
        public string UnavailableReason => host.MapsUnavailableReason;

        public bool IsLoaded(string id) => string.IsNullOrEmpty(id) || cache.TryGetValue(id, out var h) && h.Loaded;
        public bool IsQueued(string id) => !string.IsNullOrEmpty(id) && (LoadingId == id || pending.Contains(id));
        public string ErrorFor(string id) => id != null && errors.TryGetValue(id, out var e) ? e : null;
        public void ClearError(string id) { if (id != null) errors.Remove(id); }
        public FilmMapHandle Get(string id) => id != null && cache.TryGetValue(id, out var h) ? h : null;

        public string TitleOf(string id, string fallback = null)
        {
            if (string.IsNullOrEmpty(id)) return BaseTitle;
            if (cache.TryGetValue(id, out var h) && !string.IsNullOrEmpty(h.Title)) return h.Title;
            return string.IsNullOrEmpty(fallback) ? id : fallback;
        }

        public void List(List<FilmMapInfo> maps)
        {
            CaptureBase();
            try { host.ListMaps(maps, baseScene); }
            catch (Exception e) { Log.Info("[GPhys Filmmaker] Could not list maps: " + e.Message); }
        }

        public bool Request(string id)
        {
            if (disposed) return false;
            if (string.IsNullOrEmpty(id)) return true;
            if (cache.TryGetValue(id, out var handle) && handle.Loaded) return true;
            if (errors.ContainsKey(id)) return false;
            if (LoadingId != id && !pending.Contains(id)) pending.Add(id);
            Pump();
            return false;
        }

        public void Preload(FilmProject project)
        {
            Request(project.startMapId);
            foreach (var cue in project.mapCues)
                if (!cue.muted) Request(cue.mapId);
        }

        public bool AllReady(FilmProject project, out string failedId)
        {
            string failed = null;
            bool ready = true;
            void Check(string id)
            {
                if (string.IsNullOrEmpty(id) || IsLoaded(id)) return;
                if (errors.ContainsKey(id)) failed ??= id;
                else ready = false;
            }
            Check(project.startMapId);
            foreach (var cue in project.mapCues)
                if (!cue.muted) Check(cue.mapId);
            failedId = failed;
            return ready;
        }

        private async void Pump()
        {
            if (LoadingId != null || pending.Count == 0 || disposed) return;
            string reason = host.MapsUnavailableReason;
            if (!string.IsNullOrEmpty(reason))
            {
                foreach (var id in pending)
                {
                    errors[id] = reason;
                    MapFailed?.Invoke(id, reason);
                }
                pending.Clear();
                Status = reason;
                return;
            }
            string loading = pending[0];
            pending.RemoveAt(0);
            LoadingId = loading;
            CaptureBase();
            FilmMapHandle handle = null;
            try
            {
                handle = host.CreateMap(loading) ?? throw new InvalidOperationException("This map is not installed.");
                handle.Id = loading;
                Status = "Loading " + handle.Title;
                await handle.LoadAsync(s => Status = s);
                if (disposed)
                {
                    await handle.UnloadAsync();
                    return;
                }
                if (!handle.Loaded) throw new InvalidOperationException(handle.Title + " did not load.");
                cache[loading] = handle;
                if (handle.Owned) handle.SetVisible(false);
                Reassert();
                Status = handle.Title + " is loaded";
                MapLoaded?.Invoke(loading);
            }
            catch (Exception e)
            {
                string message = e is InvalidOperationException ? e.Message : e.GetType().Name + ": " + e.Message;
                errors[loading] = message;
                Status = "Could not load " + (handle?.Title ?? loading) + ": " + message;
                Log.Info("[GPhys Filmmaker] " + Status + "\n" + e);
                cache.Remove(loading);
                try { if (handle != null && handle.Loaded) await handle.UnloadAsync(); }
                catch (Exception swallowed) { Log.Chatty($"FilmMapLoader.Pump shrugged off {swallowed.GetType().Name}: {swallowed.Message}"); }
                Reassert();
                MapFailed?.Invoke(loading, message);
            }
            finally
            {
                LoadingId = null;
                if (!disposed) Pump();
            }
        }

        private void Reassert()
        {
            var shown = Get(ActiveId);
            foreach (var pair in cache)
                if (pair.Value != shown && pair.Value.Loaded && pair.Value.Visible && pair.Value.Owned) pair.Value.SetVisible(false);
            var scene = ActiveId == BaseId ? baseScene : shown != null && shown.Loaded ? shown.Scene : baseScene;
            if (scene.IsValid() && scene.isLoaded && SceneManager.GetActiveScene() != scene) SceneManager.SetActiveScene(scene);
            UpdateProbes(shown);
        }

        public bool Apply(FilmProject project, float t, bool movePlayer = true)
        {
            string id = project.MapAt(t);
            if (!Request(id)) return false;
            return Show(id, movePlayer);
        }

        public bool Show(string id, bool movePlayer = true)
        {
            id ??= BaseId;
            FilmMapHandle next = null;
            if (id != BaseId && (!cache.TryGetValue(id, out next) || !next.Loaded)) return false;
            if (id == ActiveId)
            {
                ApplyProbes();
                return true;
            }
            CaptureBase();
            string from = ActiveId;
            Switching?.Invoke(from, id);
            bool move = movePlayer && MovePlayer;
            if (move && host.TryGetPlayerPose(out var p, out var r)) playerPoses[from] = (p, r);

            foreach (var pair in cache)
                if (pair.Value != next && pair.Value.Loaded && pair.Value.Owned && pair.Value.Visible) pair.Value.SetVisible(false);
            host.SetBaseEnvironmentVisible(id == BaseId);
            if (next != null && !next.Visible) next.SetVisible(true);

            var scene = next != null ? next.Scene : baseScene;
            if (scene.IsValid() && scene.isLoaded) SceneManager.SetActiveScene(scene);
            var sky = next?.Skybox;
            if (sky != null) RenderSettings.skybox = sky;
            DynamicGI.UpdateEnvironment();
            ActiveId = id;
            UpdateProbes(next);
            Physics.SyncTransforms();
            if (move) Place(id, next);
            visited.Add(id);
            Status = "Showing " + TitleOf(id);
            Switched?.Invoke(id);
            return true;
        }

        public bool Visited(string id) => visited.Contains(id ?? BaseId);

        private void Place(string id, FilmMapHandle next)
        {
            if (playerPoses.TryGetValue(id, out var pose))
            {
                host.MovePlayer(pose.position, pose.rotation);
                return;
            }
            if (next == null) return;
            try { next.MovePlayerToSpawn(host); }
            catch (Exception e) { Log.Info("[GPhys Filmmaker] Could not place the player in " + next.Title + ": " + e.Message); }
            Physics.SyncTransforms();
        }

        public bool TryGetViewPoint(string id, out Vector3 point, out Quaternion facing)
        {
            if (host.TryGetPlayerPose(out point, out facing) && (string.IsNullOrEmpty(id) || MovePlayer)) return true;
            var handle = Get(id);
            if (handle != null && handle.Loaded && handle.TryGetSpawn(out point, out facing)) return true;
            point = default;
            facing = Quaternion.identity;
            return false;
        }

        public async Task Unload(string id)
        {
            if (string.IsNullOrEmpty(id)) return;
            pending.Remove(id);
            errors.Remove(id);
            if (!cache.TryGetValue(id, out var handle)) return;
            if (ActiveId == id) Show(BaseId);
            cache.Remove(id);
            playerPoses.Remove(id);
            visited.Remove(id);
            try { await handle.UnloadAsync(); }
            catch (Exception e) { Log.Info("[GPhys Filmmaker] Could not unload " + handle.Title + ": " + e.Message); }
            AfterUnload();
        }

        public async Task UnloadAll()
        {
            pending.Clear();
            Show(BaseId);
            var handles = new List<FilmMapHandle>(cache.Values);
            cache.Clear();
            playerPoses.Clear();
            visited.Clear();
            errors.Clear();
            foreach (var handle in handles)
            {
                try { await handle.UnloadAsync(); }
                catch (Exception e) { Log.Info("[GPhys Filmmaker] Could not unload " + handle.Title + ": " + e.Message); }
            }
            AfterUnload();
        }

        private void AfterUnload()
        {
            if (ActiveId != BaseId || LoadingId != null) return;
            foreach (var handle in cache.Values)
                if (handle.Owned) return;
            if (overrideProbes)
            {
                overrideProbes = false;
                if (baseProbes != null) Assign(baseProbes);
                LightProbes.Tetrahedralize();
            }
            if (baseProbesCopied && baseProbes != null) Object.Destroy(baseProbes);
            baseProbes = null;
            baseProbesCopied = false;
            baseCaptured = false;
        }

        public void Dispose()
        {
            if (disposed) return;
            _ = UnloadAll();
            disposed = true;
            Camera.onPreCull -= OnPreCull;
            RenderPipelineManager.beginContextRendering -= OnBeginRendering;
        }

        private void CaptureBase()
        {
            if (baseCaptured) return;
            baseCaptured = true;
            baseScene = SceneManager.GetActiveScene();
            var probes = LightmapSettings.lightProbes;
            baseProbes = probes;
            baseProbesCopied = false;
            if (probes == null) return;
            try
            {
                var copy = Object.Instantiate(probes);
                if (copy != null)
                {
                    copy.hideFlags = HideFlags.HideAndDontSave;
                    baseProbes = copy;
                    baseProbesCopied = true;
                }
            }
            catch (Exception swallowed) { Log.Chatty($"FilmMapLoader.CaptureBase shrugged off {swallowed.GetType().Name}: {swallowed.Message}"); }
        }

        public static LightProbes ProbesOf(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded) return null;
            try
            {
                var shared = LightProbes.GetSharedLightProbesForScene(scene);
                if (shared != null && shared.count > 0) return shared;
                var instanced = LightProbes.GetInstantiatedLightProbesForScene(scene);
                if (instanced != null && instanced.count > 0) return instanced;
            }
            catch (Exception swallowed) { Log.Chatty($"FilmMapLoader.ProbesOf shrugged off {swallowed.GetType().Name}: {swallowed.Message}"); }
            return null;
        }

        private void UpdateProbes(FilmMapHandle shown)
        {
            bool anyOwned = false;
            foreach (var handle in cache.Values)
                if (handle.Owned && handle.Loaded) { anyOwned = true; break; }
            if (!anyOwned && shown == null)
            {
                if (overrideProbes) AfterUnload();
                return;
            }
            desiredProbes = shown != null ? ProbesOf(shown.Scene) : baseProbes;
            overrideProbes = true;
            ApplyProbes();
        }

        public void ApplyProbes()
        {
            if (!overrideProbes || disposed) return;
            var current = LightmapSettings.lightProbes;
            if (current == desiredProbes) return;
            Assign(desiredProbes);
        }

        private void Assign(LightProbes probes)
        {
            try
            {
                LightmapSettings.lightProbes = probes;
                ProbeAssignments++;
            }
            catch (Exception e)
            {
                overrideProbes = false;
                Log.Info("[GPhys Filmmaker] Could not switch light probes: " + e.Message);
            }
        }

        private void OnPreCull(Camera camera) => ApplyProbes();
        private void OnBeginRendering(ScriptableRenderContext context, List<Camera> cameras) => ApplyProbes();

        public static bool GuessSpawn(Scene scene, out Vector3 position, out Quaternion rotation)
        {
            position = default;
            rotation = Quaternion.identity;
            if (!scene.IsValid() || !scene.isLoaded) return false;
            bool any = false;
            var bounds = new Bounds();
            foreach (var root in scene.GetRootGameObjects())
            {
                if (!root.activeInHierarchy) continue;
                foreach (var renderer in root.GetComponentsInChildren<Renderer>())
                {
                    if (renderer is ParticleSystemRenderer || !renderer.enabled) continue;
                    if (!any) { bounds = renderer.bounds; any = true; }
                    else bounds.Encapsulate(renderer.bounds);
                }
            }
            if (!any) return false;
            var hits = new RaycastHit[32];
            float top = bounds.max.y + 1f;
            float best = float.PositiveInfinity, bestAny = float.PositiveInfinity;
            var anyPosition = default(Vector3);
            var offsets = new[] { Vector2.zero, new Vector2(0.15f, 0f), new Vector2(-0.15f, 0f), new Vector2(0f, 0.15f),
                new Vector2(0f, -0.15f), new Vector2(0.3f, 0.3f), new Vector2(-0.3f, -0.3f), new Vector2(0.3f, -0.3f), new Vector2(-0.3f, 0.3f) };
            foreach (var offset in offsets)
            {
                var origin = new Vector3(bounds.center.x + offset.x * bounds.size.x, top, bounds.center.z + offset.y * bounds.size.z);
                int count = Physics.RaycastNonAlloc(origin, Vector3.down, hits, bounds.size.y + 2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < count; i++)
                {
                    var hit = hits[i];
                    if (hit.collider.gameObject.scene != scene || hit.normal.y < 0.6f) continue;
                    float distance = Vector2.Distance(new Vector2(hit.point.x, hit.point.z), new Vector2(bounds.center.x, bounds.center.z));
                    var size = hit.collider.bounds.size;
                    bool wide = size.x >= 2f && size.z >= 2f;
                    if (wide && distance < best)
                    {
                        best = distance;
                        position = hit.point + Vector3.up;
                    }
                    if (distance < bestAny)
                    {
                        bestAny = distance;
                        anyPosition = hit.point + Vector3.up;
                    }
                }
                if (best < float.PositiveInfinity && offset == Vector2.zero) break;
            }
            if (float.IsPositiveInfinity(best))
                position = float.IsPositiveInfinity(bestAny) ? new Vector3(bounds.center.x, bounds.min.y + 1f, bounds.center.z) : anyPosition;
            return true;
        }
    }

    public static class FilmAssets
    {
        public static Func<string, Shader> ShaderResolver;
        private static readonly byte[] Magic = Encoding.ASCII.GetBytes("GFAST");
        public const int FormatVersion = 3;
        public const int MaxTextureSize = 1024;
        public const int MaxArraySize = 512;

        private enum TextureKind : byte { Flat, Array }

        private enum Part : byte { End, MeshRenderer, Skinned, Light, Line }

        private sealed class Context
        {
            public readonly Dictionary<Mesh, int> meshes = new Dictionary<Mesh, int>();
            public readonly Dictionary<Material, int> materials = new Dictionary<Material, int>();
            public readonly Dictionary<Texture, int> textures = new Dictionary<Texture, int>();
            public readonly List<Mesh> meshList = new List<Mesh>();
            public readonly List<Material> materialList = new List<Material>();
            public readonly List<Texture> textureList = new List<Texture>();
            public readonly Dictionary<Mesh, FilmMeshData> meshData = new Dictionary<Mesh, FilmMeshData>();
            public readonly Dictionary<Texture, SortedSet<int>> usedSlices = new Dictionary<Texture, SortedSet<int>>();

            public FilmMeshData MeshData(Mesh mesh)
            {
                if (mesh == null) return null;
                if (!meshData.TryGetValue(mesh, out var data)) meshData[mesh] = data = FilmMeshReader.Read(mesh);
                return data;
            }
        }

        public static void Save(string path, IList<(string key, GameObject template)> templates)
        {
            string directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
            var context = new Context();
            var bodies = new List<byte[]>();
            foreach (var (_, template) in templates)
            {
                FilmTemplates.FinishStrip(template);
                using var ms = new MemoryStream();
                using (var w = new BinaryWriter(ms, Encoding.UTF8, true)) WriteHierarchy(w, template, context);
                bodies.Add(ms.ToArray());
            }
            string temp = path + ".tmp";
            using (var file = File.Create(temp))
            {
                file.Write(Magic, 0, Magic.Length);
                using var gzip = new GZipStream(file, System.IO.Compression.CompressionLevel.Fastest);
                using var w = new BinaryWriter(gzip, Encoding.UTF8);
                w.Write(FormatVersion);
                w.Write(context.textureList.Count);
                foreach (var texture in context.textureList) WriteTexture(w, texture, context);
                w.Write(context.materialList.Count);
                foreach (var material in context.materialList) WriteMaterial(w, material, context);
                w.Write(context.meshList.Count);
                foreach (var mesh in context.meshList) WriteMesh(w, mesh, context);
                w.Write(templates.Count);
                for (int i = 0; i < templates.Count; i++)
                {
                    w.Write(templates[i].key ?? "");
                    w.Write(bodies[i].Length);
                    w.Write(bodies[i]);
                }
            }
            if (File.Exists(path)) File.Delete(path);
            File.Move(temp, path);
        }

        private static void WriteHierarchy(BinaryWriter w, GameObject root, Context context)
        {
            var nodes = new List<Transform>();
            var parents = new List<int>();
            FilmTemplates.CollectNodes(root.transform, nodes, parents);
            var index = new Dictionary<Transform, int>();
            for (int i = 0; i < nodes.Count; i++) index[nodes[i]] = i;
            w.Write(nodes.Count);
            for (int i = 0; i < nodes.Count; i++)
            {
                var t = nodes[i];
                w.Write(t.name); w.Write(parents[i]); w.Write(t.gameObject.layer); w.Write(t.gameObject.activeSelf);
                WriteVec(w, i == 0 ? t.position : t.localPosition);
                WriteQuat(w, i == 0 ? t.rotation : t.localRotation);
                WriteVec(w, t.localScale);
            }
            for (int i = 0; i < nodes.Count; i++)
            {
                var t = nodes[i];
                if (t.TryGetComponent<MeshFilter>(out var filter) && t.TryGetComponent<MeshRenderer>(out var meshRenderer))
                {
                    w.Write((byte)Part.MeshRenderer);
                    w.Write(MeshId(filter.sharedMesh, context));
                    WriteRendererCommon(w, meshRenderer, context, filter.sharedMesh);
                }
                if (t.TryGetComponent<SkinnedMeshRenderer>(out var skinned))
                {
                    w.Write((byte)Part.Skinned);
                    w.Write(MeshId(skinned.sharedMesh, context));
                    WriteRendererCommon(w, skinned, context, skinned.sharedMesh);
                    var bones = skinned.bones ?? Array.Empty<Transform>();
                    w.Write(bones.Length);
                    foreach (var bone in bones) w.Write(bone != null && index.TryGetValue(bone, out int b) ? b : -1);
                    w.Write(skinned.rootBone != null && index.TryGetValue(skinned.rootBone, out int rb) ? rb : -1);
                    var bounds = skinned.localBounds;
                    WriteVec(w, bounds.center); WriteVec(w, bounds.size);
                }
                if (t.TryGetComponent<Light>(out var light))
                {
                    w.Write((byte)Part.Light);
                    w.Write((int)light.type); WriteColor(w, light.color); w.Write(light.intensity); w.Write(light.range);
                    w.Write(light.spotAngle); w.Write((int)light.shadows); w.Write(light.enabled);
                }
                if (t.TryGetComponent<LineRenderer>(out var line))
                {
                    w.Write((byte)Part.Line);
                    WriteRendererCommon(w, line, context);
                    w.Write(line.useWorldSpace); w.Write(line.loop); w.Write(line.widthMultiplier);
                    WriteColor(w, line.startColor); WriteColor(w, line.endColor);
                    var points = new Vector3[line.positionCount];
                    line.GetPositions(points);
                    w.Write(points.Length);
                    foreach (var p in points) WriteVec(w, p);
                }
                w.Write((byte)Part.End);
            }
        }

        private static void WriteRendererCommon(BinaryWriter w, Renderer renderer, Context context, Mesh mesh = null)
        {
            var materials = renderer.sharedMaterials;
            w.Write(materials.Length);
            foreach (var material in materials) w.Write(MaterialId(material, context));
            NoteSlices(materials, mesh, context);
            w.Write(renderer.enabled);
            w.Write((int)renderer.shadowCastingMode);
            w.Write(renderer.receiveShadows);
        }

        private static int MeshId(Mesh mesh, Context context)
        {
            if (mesh == null) return -1;
            if (context.meshes.TryGetValue(mesh, out int id)) return id;
            id = context.meshList.Count;
            context.meshList.Add(mesh);
            context.meshes[mesh] = id;
            return id;
        }

        private static int MaterialId(Material material, Context context)
        {
            if (material == null) return -1;
            if (context.materials.TryGetValue(material, out int id)) return id;
            id = context.materialList.Count;
            context.materialList.Add(material);
            context.materials[material] = id;
            var shader = material.shader;
            if (shader != null)
            {
                int count = shader.GetPropertyCount();
                for (int p = 0; p < count; p++)
                {
                    if (shader.GetPropertyType(p) != ShaderPropertyType.Texture) continue;
                    var texture = material.GetTexture(shader.GetPropertyNameId(p));
                    if ((texture is Texture2D || texture is Texture2DArray) && !context.textures.ContainsKey(texture))
                    {
                        context.textures[texture] = context.textureList.Count;
                        context.textureList.Add(texture);
                    }
                }
            }
            return id;
        }

        private static void WriteMaterial(BinaryWriter w, Material material, Context context)
        {
            w.Write(material.name);
            w.Write(material.shader != null ? material.shader.name : "");
            w.Write(material.renderQueue);
            var keywords = material.shaderKeywords ?? Array.Empty<string>();
            w.Write(keywords.Length);
            foreach (string k in keywords) w.Write(k);
            var shader = material.shader;
            int count = shader != null ? shader.GetPropertyCount() : 0;
            w.Write(count);
            for (int p = 0; p < count; p++)
            {
                string name = shader.GetPropertyName(p);
                int nameId = shader.GetPropertyNameId(p);
                var type = shader.GetPropertyType(p);
                w.Write(name);
                w.Write((byte)type);
                switch (type)
                {
                    case ShaderPropertyType.Color:
                        WriteColor(w, material.GetColor(nameId));
                        break;
                    case ShaderPropertyType.Vector:
                        var v = material.GetVector(nameId);
                        w.Write(v.x); w.Write(v.y); w.Write(v.z); w.Write(v.w);
                        break;
                    case ShaderPropertyType.Float:
                    case ShaderPropertyType.Range:
                        w.Write(material.GetFloat(nameId));
                        break;
                    case ShaderPropertyType.Int:
                        w.Write((float)material.GetInt(nameId));
                        break;
                    case ShaderPropertyType.Texture:
                        var texture = material.GetTexture(nameId);
                        w.Write(texture != null && context.textures.TryGetValue(texture, out int tid) ? tid : -1);
                        var scale = material.GetTextureScale(nameId);
                        var offset = material.GetTextureOffset(nameId);
                        w.Write(scale.x); w.Write(scale.y); w.Write(offset.x); w.Write(offset.y);
                        break;
                }
            }
        }

        private static void NoteSlices(Material[] materials, Mesh mesh, Context context)
        {
            HashSet<int> meshSlices = null;
            foreach (var material in materials)
            {
                var shader = material != null ? material.shader : null;
                if (shader == null) continue;
                int count = shader.GetPropertyCount();
                for (int p = 0; p < count; p++)
                {
                    if (shader.GetPropertyType(p) != ShaderPropertyType.Texture) continue;
                    if (!(material.GetTexture(shader.GetPropertyNameId(p)) is Texture2DArray array)) continue;
                    if (!context.usedSlices.TryGetValue(array, out var used)) context.usedSlices[array] = used = new SortedSet<int>();
                    string sliceProperty = shader.GetPropertyName(p) + "Slice";
                    if (material.HasProperty(sliceProperty)) used.Add(Mathf.Clamp(SliceOf(material, sliceProperty), 0, array.depth - 1));
                    if (meshSlices == null)
                    {
                        meshSlices = new HashSet<int>();
                        var data = context.MeshData(mesh);
                        if (data != null && data.uv1Dimension >= 3)
                            foreach (var uv in data.uv1)
                                if (meshSlices.Count < 64) meshSlices.Add(Mathf.RoundToInt(uv.z));
                    }
                    foreach (int slice in meshSlices)
                        if (slice >= 0 && slice < array.depth) used.Add(slice);
                }
            }
        }

        private static int SliceOf(Material material, string property)
        {
            try { return Mathf.RoundToInt(material.GetFloat(property)); }
            catch (Exception)
            {
                try { return material.GetInteger(property); }
                catch (Exception) { return 0; }
            }
        }

        private static void WriteTexture(BinaryWriter w, Texture texture, Context context)
        {
            if (texture is Texture2DArray array)
            {
                w.Write((byte)TextureKind.Array);
                WriteTextureArray(w, array, context.usedSlices.TryGetValue(array, out var used) ? used : null);
                return;
            }
            w.Write((byte)TextureKind.Flat);
            w.Write(texture.name);
            w.Write((int)texture.wrapMode);
            w.Write((int)texture.filterMode);
            byte[] png = null;
            try
            {
                png = EncodeTexture(texture);
            }
            catch (Exception e)
            {
                Log.Warn($"[GPhys Filmmaker] Could not bake texture {texture.name}: {e.Message}");
            }
            w.Write(png?.Length ?? 0);
            if (png != null) w.Write(png);
        }

        private static void WriteTextureArray(BinaryWriter w, Texture2DArray array, SortedSet<int> used)
        {
            var slices = new List<int>();
            if (used != null) foreach (int slice in used) if (slice >= 0 && slice < array.depth) slices.Add(slice);
            if (slices.Count == 0) slices.Add(0);
            var (width, height) = Scaled(array.width, array.height, MaxArraySize);
            w.Write(array.name);
            w.Write((int)array.wrapMode);
            w.Write((int)array.filterMode);
            w.Write(array.depth);
            w.Write(width);
            w.Write(height);
            var encoded = new List<(int slice, byte[] png)>();
            foreach (int slice in slices)
            {
                byte[] png = null;
                try { png = EncodeSlice(array, slice, MaxArraySize); }
                catch (Exception e) { Log.Warn($"[GPhys Filmmaker] Could not bake slice {slice} of {array.name}: {e.Message}"); }
                if (png != null) encoded.Add((slice, png));
            }
            w.Write(encoded.Count);
            foreach (var (slice, png) in encoded)
            {
                w.Write(slice);
                w.Write(png.Length);
                w.Write(png);
            }
        }

        public static byte[] EncodeSlice(Texture2DArray array, int slice, int maxSize)
        {
            if (SystemInfo.copyTextureSupport != CopyTextureSupport.None)
            {
                Texture2D flat = null;
                try
                {
                    flat = new Texture2D(array.width, array.height, array.graphicsFormat, 1, UnityEngine.Experimental.Rendering.TextureCreationFlags.None);
                    Graphics.CopyTexture(array, slice, 0, flat, 0, 0);
                    return EncodeTexture(flat, maxSize);
                }
                catch (Exception swallowed)
                {
                    Log.Chatty($"FilmAssets.EncodeSlice shrugged off {swallowed.GetType().Name}: {swallowed.Message}");
                }
                finally
                {
                    if (flat != null) FilmDefaultHost.DestroyObject(flat);
                }
            }
            return EncodeTexture(array, maxSize, slice);
        }

        private static (int width, int height) Scaled(int width, int height, int maxSize)
        {
            float scale = Mathf.Min(1f, maxSize / (float)Mathf.Max(width, height));
            return (Mathf.Max(1, Mathf.RoundToInt(width * scale)), Mathf.Max(1, Mathf.RoundToInt(height * scale)));
        }

        public static byte[] EncodeTexture(Texture texture) => EncodeTexture(texture, MaxTextureSize);

        public static byte[] EncodeTexture(Texture texture, int maxSize, int slice = -1)
        {
            var (width, height) = Scaled(texture.width, texture.height, maxSize);
            var rt = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var previous = RenderTexture.active;
            try
            {
                if (slice >= 0) Graphics.Blit(texture, rt, slice, 0);
                else Graphics.Blit(texture, rt);
                RenderTexture.active = rt;
                var copy = new Texture2D(width, height, TextureFormat.RGBA32, false);
                copy.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                copy.Apply();
                var png = copy.EncodeToPNG();
                FilmDefaultHost.DestroyObject(copy);
                return png;
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(rt);
            }
        }

        private static void WriteMesh(BinaryWriter w, Mesh mesh, Context context)
        {
            var data = context.MeshData(mesh);
            w.Write(mesh.name);
            w.Write(data != null);
            if (data == null) return;
            WriteArray(w, data.positions, WriteVec);
            WriteArray(w, data.normals, WriteVec);
            WriteArray(w, data.tangents, (bw, v) => { bw.Write(v.x); bw.Write(v.y); bw.Write(v.z); bw.Write(v.w); });
            WriteUV(w, data.uv0, data.uv0Dimension);
            WriteUV(w, data.uv1, data.uv1Dimension);
            WriteArray(w, data.colors, (bw, c) => { bw.Write(c.r); bw.Write(c.g); bw.Write(c.b); bw.Write(c.a); });
            WriteArray(w, data.boneWeights, (bw, b) =>
            {
                bw.Write(b.boneIndex0); bw.Write(b.boneIndex1); bw.Write(b.boneIndex2); bw.Write(b.boneIndex3);
                bw.Write(b.weight0); bw.Write(b.weight1); bw.Write(b.weight2); bw.Write(b.weight3);
            });
            WriteArray(w, data.bindposes, (bw, m) => { for (int i = 0; i < 16; i++) bw.Write(m[i]); });
            w.Write(data.submeshes.Length);
            foreach (var indices in data.submeshes) WriteArray(w, indices, (bw, i) => bw.Write(i));
            WriteVec(w, data.bounds.center); WriteVec(w, data.bounds.size);
            int shapes = mesh.isReadable ? mesh.blendShapeCount : 0;
            w.Write(shapes);
            if (shapes == 0) return;
            var dv = new Vector3[mesh.vertexCount];
            var dn = new Vector3[dv.Length];
            var dt = new Vector3[dv.Length];
            for (int s = 0; s < shapes; s++)
            {
                w.Write(mesh.GetBlendShapeName(s));
                int frames = mesh.GetBlendShapeFrameCount(s);
                w.Write(frames);
                for (int f = 0; f < frames; f++)
                {
                    w.Write(mesh.GetBlendShapeFrameWeight(s, f));
                    mesh.GetBlendShapeFrameVertices(s, f, dv, dn, dt);
                    for (int i = 0; i < dv.Length; i++)
                    {
                        if (dv[i].sqrMagnitude + dn[i].sqrMagnitude + dt[i].sqrMagnitude == 0) continue;
                        w.Write(i);
                        WriteVec(w, dv[i]); WriteVec(w, dn[i]); WriteVec(w, dt[i]);
                    }
                    w.Write(-1);
                }
            }
        }

        public static Dictionary<string, GameObject> Load(string path)
        {
            var result = new Dictionary<string, GameObject>();
            using var file = File.OpenRead(path);
            var magic = new byte[Magic.Length];
            if (file.Read(magic, 0, magic.Length) != magic.Length || Encoding.ASCII.GetString(magic) != "GFAST")
                throw new InvalidDataException("Not a Filmmaker asset file.");
            using var gzip = new GZipStream(file, CompressionMode.Decompress);
            using var r = new BinaryReader(gzip, Encoding.UTF8);
            int version = r.ReadInt32();
            if (version > FormatVersion) throw new InvalidDataException("Asset file is newer than this Filmmaker.");
            var textures = new Texture[Count(r)];
            for (int i = 0; i < textures.Length; i++) textures[i] = ReadTexture(r, version);
            var materials = new Material[Count(r)];
            for (int i = 0; i < materials.Length; i++) materials[i] = ReadMaterial(r, textures);
            var meshes = new Mesh[Count(r)];
            for (int i = 0; i < meshes.Length; i++) meshes[i] = ReadMesh(r, version);
            int templates = Count(r);
            for (int i = 0; i < templates; i++)
            {
                string key = r.ReadString();
                var body = r.ReadBytes(Count(r));
                using var ms = new MemoryStream(body);
                using var br = new BinaryReader(ms, Encoding.UTF8);
                result[key] = ReadHierarchy(br, meshes, materials);
            }
            return result;
        }

        private static GameObject ReadHierarchy(BinaryReader r, Mesh[] meshes, Material[] materials)
        {
            int count = Count(r);
            var nodes = new Transform[count];
            for (int i = 0; i < count; i++)
            {
                string name = r.ReadString();
                int parent = r.ReadInt32();
                int layer = r.ReadInt32();
                bool active = r.ReadBoolean();
                var go = new GameObject(name) { layer = layer };
                var t = go.transform;
                t.SetParent(parent >= 0 && parent < i ? nodes[parent] : FilmTemplates.Container, false);
                t.localPosition = ReadVec(r);
                t.localRotation = ReadQuat(r);
                t.localScale = ReadVec(r);
                go.SetActive(active);
                nodes[i] = t;
            }
            for (int i = 0; i < count; i++)
            {
                var go = nodes[i].gameObject;
                while (true)
                {
                    var part = (Part)r.ReadByte();
                    if (part == Part.End) break;
                    switch (part)
                    {
                        case Part.MeshRenderer:
                        {
                            int mesh = r.ReadInt32();
                            go.AddComponent<MeshFilter>().sharedMesh = Pick(meshes, mesh);
                            ReadRendererCommon(r, go.AddComponent<MeshRenderer>(), materials);
                            break;
                        }
                        case Part.Skinned:
                        {
                            int mesh = r.ReadInt32();
                            var skinned = go.AddComponent<SkinnedMeshRenderer>();
                            skinned.sharedMesh = Pick(meshes, mesh);
                            ReadRendererCommon(r, skinned, materials);
                            var bones = new Transform[Count(r)];
                            for (int b = 0; b < bones.Length; b++)
                            {
                                int index = r.ReadInt32();
                                bones[b] = index >= 0 && index < count ? nodes[index] : null;
                            }
                            skinned.bones = bones;
                            int root = r.ReadInt32();
                            if (root >= 0 && root < count) skinned.rootBone = nodes[root];
                            skinned.localBounds = new Bounds(ReadVec(r), ReadVec(r));
                            skinned.updateWhenOffscreen = true;
                            break;
                        }
                        case Part.Light:
                        {
                            var light = go.AddComponent<Light>();
                            light.type = (LightType)r.ReadInt32();
                            light.color = ReadColor(r);
                            light.intensity = r.ReadSingle();
                            light.range = r.ReadSingle();
                            light.spotAngle = r.ReadSingle();
                            light.shadows = (LightShadows)r.ReadInt32();
                            light.enabled = r.ReadBoolean();
                            break;
                        }
                        case Part.Line:
                        {
                            var line = go.AddComponent<LineRenderer>();
                            ReadRendererCommon(r, line, materials);
                            line.useWorldSpace = r.ReadBoolean();
                            line.loop = r.ReadBoolean();
                            line.widthMultiplier = r.ReadSingle();
                            line.startColor = ReadColor(r);
                            line.endColor = ReadColor(r);
                            var points = new Vector3[Count(r)];
                            for (int p = 0; p < points.Length; p++) points[p] = ReadVec(r);
                            line.positionCount = points.Length;
                            line.SetPositions(points);
                            break;
                        }
                        default:
                            throw new InvalidDataException("Unknown asset part " + part);
                    }
                }
            }
            return nodes.Length > 0 ? nodes[0].gameObject : new GameObject("Empty");
        }

        private static T Pick<T>(T[] array, int index) where T : class => index >= 0 && index < array.Length ? array[index] : null;

        private static void ReadRendererCommon(BinaryReader r, Renderer renderer, Material[] materials)
        {
            var list = new Material[Count(r)];
            for (int i = 0; i < list.Length; i++) list[i] = Pick(materials, r.ReadInt32());
            renderer.sharedMaterials = list;
            renderer.enabled = r.ReadBoolean();
            renderer.shadowCastingMode = (ShadowCastingMode)r.ReadInt32();
            renderer.receiveShadows = r.ReadBoolean();
        }

        private static Texture ReadTexture(BinaryReader r, int version)
        {
            if (version >= 2 && (TextureKind)r.ReadByte() == TextureKind.Array) return ReadTextureArray(r);
            string name = r.ReadString();
            var wrap = (TextureWrapMode)r.ReadInt32();
            var filter = (FilterMode)r.ReadInt32();
            int length = r.ReadInt32();
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = name, wrapMode = wrap, filterMode = filter };
            if (length > 0) texture.LoadImage(r.ReadBytes(length), false);
            return texture;
        }

        private static Texture2DArray ReadTextureArray(BinaryReader r)
        {
            string name = r.ReadString();
            var wrap = (TextureWrapMode)r.ReadInt32();
            var filter = (FilterMode)r.ReadInt32();
            int depth = Mathf.Clamp(r.ReadInt32(), 1, 2048);
            int width = Mathf.Clamp(r.ReadInt32(), 1, 16384);
            int height = Mathf.Clamp(r.ReadInt32(), 1, 16384);
            var array = new Texture2DArray(width, height, depth, TextureFormat.RGBA32, true) { name = name, wrapMode = wrap, filterMode = filter };
            var filled = new bool[depth];
            var picture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                int count = Count(r);
                for (int i = 0; i < count; i++)
                {
                    int slice = r.ReadInt32();
                    var png = r.ReadBytes(Count(r));
                    if (slice < 0 || slice >= depth || !picture.LoadImage(png, false)) continue;
                    if (picture.width != width || picture.height != height) continue;
                    array.SetPixels32(picture.GetPixels32(), slice, 0);
                    filled[slice] = true;
                }
            }
            finally
            {
                FilmDefaultHost.DestroyObject(picture);
            }
            Color32[] clear = null;
            for (int slice = 0; slice < depth; slice++)
            {
                if (filled[slice]) continue;
                clear ??= new Color32[width * height];
                array.SetPixels32(clear, slice, 0);
            }
            array.Apply(true, true);
            return array;
        }

        public static Shader FindShader(string name)
        {
            Shader shader;
            if (!string.IsNullOrEmpty(name) && ShaderResolver != null)
            {
                shader = ShaderResolver(name);
                if (shader != null) return shader;
            }
            shader = string.IsNullOrEmpty(name) ? null : Shader.Find(name);
            if (shader != null) return shader;
            foreach (var loaded in Resources.FindObjectsOfTypeAll<Shader>())
                if (loaded != null && loaded.name == name) return loaded;
            return Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard") ?? Shader.Find("Unlit/Texture");
        }

        private static Material ReadMaterial(BinaryReader r, Texture[] textures)
        {
            string name = r.ReadString();
            string shaderName = r.ReadString();
            int queue = r.ReadInt32();
            var keywords = new string[Count(r)];
            for (int i = 0; i < keywords.Length; i++) keywords[i] = r.ReadString();
            var material = new Material(FindShader(shaderName)) { name = name };
            int count = Count(r);
            for (int p = 0; p < count; p++)
            {
                string property = r.ReadString();
                var type = (ShaderPropertyType)r.ReadByte();
                bool has = material.HasProperty(property);
                switch (type)
                {
                    case ShaderPropertyType.Color:
                    {
                        var c = ReadColor(r);
                        if (has) material.SetColor(property, c);
                        break;
                    }
                    case ShaderPropertyType.Vector:
                    {
                        var v = new Vector4(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                        if (has) material.SetVector(property, v);
                        break;
                    }
                    case ShaderPropertyType.Float:
                    case ShaderPropertyType.Range:
                    case ShaderPropertyType.Int:
                    {
                        float f = r.ReadSingle();
                        if (has) material.SetFloat(property, f);
                        break;
                    }
                    case ShaderPropertyType.Texture:
                    {
                        int id = r.ReadInt32();
                        var scale = new Vector2(r.ReadSingle(), r.ReadSingle());
                        var offset = new Vector2(r.ReadSingle(), r.ReadSingle());
                        if (!has) break;
                        material.SetTexture(property, Pick(textures, id));
                        material.SetTextureScale(property, scale);
                        material.SetTextureOffset(property, offset);
                        break;
                    }
                }
            }
            material.shaderKeywords = keywords;
            material.renderQueue = queue;
            return material;
        }

        private static Mesh ReadMesh(BinaryReader r, int version)
        {
            var mesh = new Mesh { name = r.ReadString() };
            if (!r.ReadBoolean()) return mesh;
            var positions = ReadArray(r, ReadVec);
            mesh.indexFormat = positions.Length > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.vertices = positions;
            var normals = ReadArray(r, ReadVec);
            if (normals.Length == positions.Length) mesh.normals = normals;
            var tangents = ReadArray(r, br => new Vector4(br.ReadSingle(), br.ReadSingle(), br.ReadSingle(), br.ReadSingle()));
            if (tangents.Length == positions.Length) mesh.tangents = tangents;
            ReadUV(r, version, mesh, 0, positions.Length);
            ReadUV(r, version, mesh, 1, positions.Length);
            var colors = ReadArray(r, br => new Color(br.ReadSingle(), br.ReadSingle(), br.ReadSingle(), br.ReadSingle()));
            if (colors.Length == positions.Length) mesh.colors = colors;
            var weights = ReadArray(r, br => new BoneWeight
            {
                boneIndex0 = br.ReadInt32(), boneIndex1 = br.ReadInt32(), boneIndex2 = br.ReadInt32(), boneIndex3 = br.ReadInt32(),
                weight0 = br.ReadSingle(), weight1 = br.ReadSingle(), weight2 = br.ReadSingle(), weight3 = br.ReadSingle()
            });
            if (weights.Length == positions.Length) mesh.boneWeights = weights;
            var bindposes = ReadArray(r, br =>
            {
                var m = new Matrix4x4();
                for (int i = 0; i < 16; i++) m[i] = br.ReadSingle();
                return m;
            });
            if (bindposes.Length > 0) mesh.bindposes = bindposes;
            int submeshes = Count(r);
            mesh.subMeshCount = Mathf.Max(1, submeshes);
            for (int s = 0; s < submeshes; s++)
            {
                var indices = ReadArray(r, br => br.ReadInt32());
                for (int i = 0; i < indices.Length; i++)
                    if ((uint)indices[i] >= (uint)positions.Length) indices[i] = 0;
                mesh.SetTriangles(indices, s, false);
            }
            mesh.bounds = new Bounds(ReadVec(r), ReadVec(r));
            if (normals.Length != positions.Length) mesh.RecalculateNormals();
            int shapes = version >= 3 ? Count(r) : 0;
            if (shapes == 0) return mesh;
            var dv = new Vector3[positions.Length];
            var dn = new Vector3[dv.Length];
            var dt = new Vector3[dv.Length];
            for (int s = 0; s < shapes; s++)
            {
                string shape = r.ReadString();
                int frames = Count(r);
                for (int f = 0; f < frames; f++)
                {
                    float weight = r.ReadSingle();
                    Array.Clear(dv, 0, dv.Length);
                    Array.Clear(dn, 0, dn.Length);
                    Array.Clear(dt, 0, dt.Length);
                    for (int i = r.ReadInt32(); i != -1; i = r.ReadInt32())
                    {
                        if ((uint)i >= (uint)dv.Length) throw new InvalidDataException("Invalid blend shape vertex.");
                        dv[i] = ReadVec(r); dn[i] = ReadVec(r); dt[i] = ReadVec(r);
                    }
                    mesh.AddBlendShapeFrame(shape, weight, dv, dn, dt);
                }
            }
            return mesh;
        }

        private static void WriteUV(BinaryWriter w, Vector4[] uv, int dimension)
        {
            uv ??= Array.Empty<Vector4>();
            dimension = uv.Length == 0 ? 2 : Mathf.Clamp(dimension, 2, 4);
            w.Write((byte)dimension);
            w.Write(uv.Length);
            foreach (var v in uv)
            {
                w.Write(v.x); w.Write(v.y);
                if (dimension > 2) w.Write(v.z);
                if (dimension > 3) w.Write(v.w);
            }
        }

        private static void ReadUV(BinaryReader r, int version, Mesh mesh, int channel, int vertexCount)
        {
            int dimension = version >= 2 ? Mathf.Clamp(r.ReadByte(), 2, 4) : 2;
            int count = Count(r);
            var uv = new Vector4[count];
            for (int i = 0; i < count; i++)
                uv[i] = new Vector4(r.ReadSingle(), r.ReadSingle(), dimension > 2 ? r.ReadSingle() : 0f, dimension > 3 ? r.ReadSingle() : 0f);
            if (count != vertexCount || count == 0) return;
            switch (dimension)
            {
                case 2: mesh.SetUVs(channel, Array.ConvertAll(uv, v => (Vector2)v)); break;
                case 3: mesh.SetUVs(channel, Array.ConvertAll(uv, v => (Vector3)v)); break;
                default: mesh.SetUVs(channel, uv); break;
            }
        }

        private static int Count(BinaryReader r)
        {
            int count = r.ReadInt32();
            if (count < 0 || count > 100_000_000) throw new InvalidDataException("Corrupt asset file.");
            return count;
        }

        private static void WriteArray<T>(BinaryWriter w, T[] array, Action<BinaryWriter, T> write)
        {
            array ??= Array.Empty<T>();
            w.Write(array.Length);
            foreach (var item in array) write(w, item);
        }

        private static T[] ReadArray<T>(BinaryReader r, Func<BinaryReader, T> read)
        {
            var array = new T[Count(r)];
            for (int i = 0; i < array.Length; i++) array[i] = read(r);
            return array;
        }

        private static void WriteVec(BinaryWriter w, Vector3 v) { w.Write(v.x); w.Write(v.y); w.Write(v.z); }
        private static Vector3 ReadVec(BinaryReader r) => new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
        private static void WriteQuat(BinaryWriter w, Quaternion q) { w.Write(q.x); w.Write(q.y); w.Write(q.z); w.Write(q.w); }
        private static Quaternion ReadQuat(BinaryReader r) => new Quaternion(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
        private static void WriteColor(BinaryWriter w, Color c) { w.Write(c.r); w.Write(c.g); w.Write(c.b); w.Write(c.a); }
        private static Color ReadColor(BinaryReader r) => new Color(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
    }

    public sealed class FilmMeshData
    {
        public Vector3[] positions = Array.Empty<Vector3>();
        public Vector3[] normals = Array.Empty<Vector3>();
        public Vector4[] tangents = Array.Empty<Vector4>();
        public Vector4[] uv0 = Array.Empty<Vector4>();
        public Vector4[] uv1 = Array.Empty<Vector4>();
        public int uv0Dimension = 2;
        public int uv1Dimension = 2;
        public Color[] colors = Array.Empty<Color>();
        public BoneWeight[] boneWeights = Array.Empty<BoneWeight>();
        public Matrix4x4[] bindposes = Array.Empty<Matrix4x4>();
        public int[][] submeshes = Array.Empty<int[]>();
        public Bounds bounds;
    }

    public static class FilmMeshReader
    {
        public static FilmMeshData Read(Mesh mesh)
        {
            if (mesh == null) return null;
            try
            {
                return mesh.isReadable ? FromCpu(mesh) : FromGpu(mesh);
            }
            catch (Exception e)
            {
                Log.Warn($"[GPhys Filmmaker] Could not read mesh {mesh.name}: {e.Message}");
                return null;
            }
        }

        private static FilmMeshData FromCpu(Mesh mesh)
        {
            var data = new FilmMeshData
            {
                positions = mesh.vertices,
                normals = mesh.normals,
                tangents = mesh.tangents,
                uv0 = CpuUV(mesh, 0),
                uv1 = CpuUV(mesh, 1),
                uv0Dimension = Dimension(mesh, VertexAttribute.TexCoord0),
                uv1Dimension = Dimension(mesh, VertexAttribute.TexCoord1),
                colors = mesh.colors,
                boneWeights = mesh.boneWeights,
                bindposes = mesh.bindposes,
                bounds = mesh.bounds,
                submeshes = new int[mesh.subMeshCount][]
            };
            for (int s = 0; s < mesh.subMeshCount; s++)
                data.submeshes[s] = mesh.GetTopology(s) == MeshTopology.Triangles ? mesh.GetTriangles(s) : Array.Empty<int>();
            return data;
        }

        private static FilmMeshData FromGpu(Mesh mesh)
        {
            int vertexCount = mesh.vertexCount;
            var streams = new Dictionary<int, byte[]>();
            byte[] Stream(int index)
            {
                if (streams.TryGetValue(index, out var bytes)) return bytes;
                using var buffer = mesh.GetVertexBuffer(index);
                bytes = new byte[buffer.count * buffer.stride];
                buffer.GetData(bytes);
                streams[index] = bytes;
                return bytes;
            }

            float[] Attribute(VertexAttribute attribute, out int dimension)
            {
                dimension = 0;
                if (!mesh.HasVertexAttribute(attribute)) return null;
                int stream = mesh.GetVertexAttributeStream(attribute);
                int stride = mesh.GetVertexBufferStride(stream);
                int offset = mesh.GetVertexAttributeOffset(attribute);
                dimension = mesh.GetVertexAttributeDimension(attribute);
                var format = mesh.GetVertexAttributeFormat(attribute);
                var bytes = Stream(stream);
                var values = new float[vertexCount * dimension];
                for (int v = 0; v < vertexCount; v++)
                    for (int d = 0; d < dimension; d++)
                        values[v * dimension + d] = Decode(bytes, v * stride + offset, d, format);
                return values;
            }

            var data = new FilmMeshData { bounds = mesh.bounds };
            var pos = Attribute(VertexAttribute.Position, out int pd);
            if (pos == null) return null;
            data.positions = new Vector3[vertexCount];
            for (int v = 0; v < vertexCount; v++) data.positions[v] = new Vector3(pos[v * pd], pd > 1 ? pos[v * pd + 1] : 0f, pd > 2 ? pos[v * pd + 2] : 0f);
            var nrm = Attribute(VertexAttribute.Normal, out int nd);
            if (nrm != null && nd >= 3)
            {
                data.normals = new Vector3[vertexCount];
                for (int v = 0; v < vertexCount; v++) data.normals[v] = new Vector3(nrm[v * nd], nrm[v * nd + 1], nrm[v * nd + 2]);
            }
            var tan = Attribute(VertexAttribute.Tangent, out int td);
            if (tan != null && td >= 4)
            {
                data.tangents = new Vector4[vertexCount];
                for (int v = 0; v < vertexCount; v++) data.tangents[v] = new Vector4(tan[v * td], tan[v * td + 1], tan[v * td + 2], tan[v * td + 3]);
            }
            data.uv0 = ReadUV(Attribute(VertexAttribute.TexCoord0, out int u0), u0, vertexCount);
            data.uv1 = ReadUV(Attribute(VertexAttribute.TexCoord1, out int u1), u1, vertexCount);
            data.uv0Dimension = Mathf.Clamp(u0, 2, 4);
            data.uv1Dimension = Mathf.Clamp(u1, 2, 4);
            var col = Attribute(VertexAttribute.Color, out int cd);
            if (col != null && cd >= 3)
            {
                data.colors = new Color[vertexCount];
                for (int v = 0; v < vertexCount; v++) data.colors[v] = new Color(col[v * cd], col[v * cd + 1], col[v * cd + 2], cd > 3 ? col[v * cd + 3] : 1f);
            }
            var weights = Attribute(VertexAttribute.BlendWeight, out int wd);
            var indices = Attribute(VertexAttribute.BlendIndices, out int id);
            if (indices != null && id > 0)
            {
                data.boneWeights = new BoneWeight[vertexCount];
                for (int v = 0; v < vertexCount; v++)
                {
                    float W(int k) => weights == null ? (k == 0 ? 1f : 0f) : k < wd ? weights[v * wd + k] : 0f;
                    int I(int k) => k < id ? Mathf.Max(0, (int)indices[v * id + k]) : 0;
                    data.boneWeights[v] = new BoneWeight
                    {
                        boneIndex0 = I(0), boneIndex1 = I(1), boneIndex2 = I(2), boneIndex3 = I(3),
                        weight0 = W(0), weight1 = W(1), weight2 = W(2), weight3 = W(3)
                    };
                }
            }
            try { data.bindposes = mesh.bindposes; } catch (Exception) { data.bindposes = Array.Empty<Matrix4x4>(); }

            using (var indexBuffer = mesh.GetIndexBuffer())
            {
                var bytes = new byte[indexBuffer.count * indexBuffer.stride];
                indexBuffer.GetData(bytes);
                int size = mesh.indexFormat == IndexFormat.UInt32 ? 4 : 2;
                data.submeshes = new int[mesh.subMeshCount][];
                for (int s = 0; s < mesh.subMeshCount; s++)
                {
                    var sub = mesh.GetSubMesh(s);
                    if (sub.topology != MeshTopology.Triangles) { data.submeshes[s] = Array.Empty<int>(); continue; }
                    var list = new int[sub.indexCount];
                    for (int i = 0; i < sub.indexCount; i++)
                    {
                        int o = (sub.indexStart + i) * size;
                        int value = size == 4 ? BitConverter.ToInt32(bytes, o) : BitConverter.ToUInt16(bytes, o);
                        list[i] = value + sub.baseVertex;
                    }
                    data.submeshes[s] = list;
                }
            }
            return data;
        }

        private static Vector4[] ReadUV(float[] values, int dimension, int count)
        {
            if (values == null || dimension < 2) return Array.Empty<Vector4>();
            var uv = new Vector4[count];
            for (int v = 0; v < count; v++)
                uv[v] = new Vector4(values[v * dimension], values[v * dimension + 1],
                    dimension > 2 ? values[v * dimension + 2] : 0f, dimension > 3 ? values[v * dimension + 3] : 0f);
            return uv;
        }

        private static Vector4[] CpuUV(Mesh mesh, int channel)
        {
            var list = new List<Vector4>();
            mesh.GetUVs(channel, list);
            return list.ToArray();
        }

        private static int Dimension(Mesh mesh, VertexAttribute attribute) =>
            mesh.HasVertexAttribute(attribute) ? Mathf.Clamp(mesh.GetVertexAttributeDimension(attribute), 2, 4) : 2;

        private static float Decode(byte[] bytes, int offset, int component, VertexAttributeFormat format)
        {
            switch (format)
            {
                case VertexAttributeFormat.Float32: return BitConverter.ToSingle(bytes, offset + component * 4);
                case VertexAttributeFormat.Float16: return Mathf.HalfToFloat(BitConverter.ToUInt16(bytes, offset + component * 2));
                case VertexAttributeFormat.UNorm8: return bytes[offset + component] / 255f;
                case VertexAttributeFormat.SNorm8: return Mathf.Max(-1f, (sbyte)bytes[offset + component] / 127f);
                case VertexAttributeFormat.UNorm16: return BitConverter.ToUInt16(bytes, offset + component * 2) / 65535f;
                case VertexAttributeFormat.SNorm16: return Mathf.Max(-1f, BitConverter.ToInt16(bytes, offset + component * 2) / 32767f);
                case VertexAttributeFormat.UInt8: return bytes[offset + component];
                case VertexAttributeFormat.SInt8: return (sbyte)bytes[offset + component];
                case VertexAttributeFormat.UInt16: return BitConverter.ToUInt16(bytes, offset + component * 2);
                case VertexAttributeFormat.SInt16: return BitConverter.ToInt16(bytes, offset + component * 2);
                case VertexAttributeFormat.UInt32: return BitConverter.ToUInt32(bytes, offset + component * 4);
                case VertexAttributeFormat.SInt32: return BitConverter.ToInt32(bytes, offset + component * 4);
                default: return 0f;
            }
        }
    }
}
