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
using UnityEngine;

namespace GPhys.Types.Choreo
{
    public static class ChoreoLog
    {
        public static void Info(string message) => Log.Info(message);
        public static void Warning(string message) => Log.Warn(message);
        public static void Error(string message) => Log.Error(message);
    }

    public interface IFlexBoneDriver
    {
        void Controller(string name, float value);
        void Aim(Vector3 targetMeters, bool face, float weight, ChoreoEvent source);
    }

    public static partial class ShapeNames
    {
        static partial void AddRemaps(Dictionary<string, string> table);
        static readonly Dictionary<string, string> Remaps = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        static ShapeNames() { AddRemaps(Remaps); }

        static string Normalize(string name)
        {
            int path = name.LastIndexOf('|');
            if (path >= 0) name = name.Substring(path + 1);
            if (name.Length > 4 && name[name.Length - 4] == '.' && int.TryParse(name.Substring(name.Length - 3), out _))
                name = name.Substring(0, name.Length - 4);
            name = name.Substring(name.LastIndexOf('.') + 1);
            if (name.StartsWith("Key ", StringComparison.OrdinalIgnoreCase)) name = name.Substring(4);
            return name.Trim();
        }

        public static int Find(Mesh mesh, string desc, out string rule)
        {
            for (int pass = 0; pass < 4; pass++)
            {
                if (pass == 3 && !Remaps.ContainsKey(desc)) break;
                for (int j = 0; j < mesh.blendShapeCount; j++)
                {
                    string shape = mesh.GetBlendShapeName(j);
                    bool matched = pass == 0 ? shape == desc : pass == 1 ? string.Equals(shape, desc, StringComparison.OrdinalIgnoreCase) :
                        pass == 2 ? string.Equals(Normalize(shape), desc, StringComparison.OrdinalIgnoreCase) : shape == Remaps[desc];
                    if (!matched) continue;
                    rule = pass == 0 ? "exact" : pass == 1 ? "case-insensitive" : pass == 2 ? "normalized" : "remap";
                    return j;
                }
            }
            rule = "missing";
            return -1;
        }
    }

    public sealed class FlexLipSync : MonoBehaviour
    {
        public AudioSource audioSource;
        public AudioClip clip;
        public SentenceAsset baked;
        public SkinnedMeshRenderer[] renderers = Array.Empty<SkinnedMeshRenderer>();
        public MonoBehaviour boneDriver;
        public float filter = .08f, delay;
        public bool crossfade = true;
        public IFlexBoneDriver Bones { get; set; }
        public int PlaybackId { get; private set; }
        public readonly float[] Controllers = new float[SourceTables.Controllers.Length];
        public readonly float[] SceneWeights = new float[SourceTables.Controllers.Length];
        readonly float[] mixed = new float[SourceTables.Controllers.Length];
        readonly float[] descs = new float[SourceTables.Descs.Length];
        public ReadOnlySpan<float> Mixed => mixed;
        internal float[] ReplicaMix;
        internal byte[] ReplicaShapes;
        internal Vector3? ReplicaGaze;
        internal float ReplicaUntil;
        public ReadOnlySpan<float> Descriptions => descs;
        SentenceData sentence;
        int[][] indices = Array.Empty<int[]>();
        bool paused, started;
        float pausedTime;

        void Awake()
        {
            if (!audioSource) audioSource = GetComponent<AudioSource>();
            if (renderers.Length == 0) renderers = GetComponentsInChildren<SkinnedMeshRenderer>(true);
            if (boneDriver) Bones = boneDriver as IFlexBoneDriver;
            if (baked) sentence = baked.Data;
            if (!Rig) Rig = GetComponentInChildren<GPhys.Types.Studio.StudioRig>(true);
            Rebind();
        }

        CitizenFlex citizen;
        GPhys.Types.Studio.StudioFlex studio;
        public Transform gazeTarget;
        public GPhys.Types.Studio.StudioRig Rig;
        public Vector3? GazePoint;
        public GPhys.Types.Studio.StudioFlex Studio => studio;
        public void Rebind()
        {
            if (Rig)
            {
                studio = new GPhys.Types.Studio.StudioFlex(Rig);
                citizen = null;
                indices = Array.Empty<int[]>();
                return;
            }
            studio = null;
            citizen = new CitizenFlex();
            indices = new int[renderers.Length][];
            for (int i = 0; i < indices.Length; i++)
            {
                var mesh = renderers[i] ? renderers[i].sharedMesh : null;
                if (!mesh) { indices[i] = Array.Empty<int>(); continue; }
                citizen.Bind(renderers[i]);
                var ids = indices[i] = new int[descs.Length];
                for (int j = 0; j < ids.Length; j++) ids[j] = ShapeNames.Find(mesh, SourceTables.Descs[j], out _);
            }
        }

        public void Play() => Play(clip, baked ? baked.Data : sentence);
        public void Play(AudioClip sound, SentenceData data, float offset = 0, float pitch = 1)
        {
            if (!audioSource || !sound) { ChoreoLog.Warning("missing voice source or clip"); return; }
            PlaybackId++;
            clip = sound; sentence = data; paused = false; started = true;
            audioSource.clip = sound; audioSource.pitch = pitch;
            audioSource.timeSamples = Mathf.Clamp((int)(offset * sound.frequency), 0, sound.samples - 1);
            audioSource.Play();
        }
        public void Pause(bool state)
        {
            if (!started || !audioSource || paused == state) return;
            paused = state;
            if (state) { pausedTime = (float)audioSource.timeSamples / clip.frequency; audioSource.Pause(); }
            else audioSource.UnPause();
        }
        public void Stop()
        {
            if (started && audioSource && audioSource.clip == clip) audioSource.Stop();
            paused = started = false;
        }
        int sceneFrame = -1;
        // two scenes can share a face, so only the first one in gets to wipe it.
        internal void OpenScene()
        {
            if (sceneFrame == Time.frameCount) return;
            sceneFrame = Time.frameCount;
            ClearScene();
        }
        public void ClearScene() => Array.Clear(SceneWeights, 0, SceneWeights.Length);
        public void Apply(SentenceData data, float seconds, float duration) => Apply(data, seconds, duration, Time.deltaTime);
        public void Apply(SentenceData data, float seconds, float duration, float dt)
        {
            bool remote = ReplicaMix != null && Time.unscaledTime < ReplicaUntil;
            if (remote) ReplicaMix.CopyTo(mixed, 0);
            else
            {
                for (int i = 0; i < mixed.Length; i++) mixed[i] = Controllers[i] + SceneWeights[i];
                if (data != null) Visemes.Accumulate(data, seconds - delay, duration, mixed, filter, crossfade);
            }
            if (studio != null)
            {
                studio.Run(mixed, descs);
                studio.Apply(descs, dt);
                if (remote && ReplicaShapes != null && ReplicaShapes.Length > 0)
                {
                    int offset = 0;
                    foreach (var skin in Rig.Renderers)
                    {
                        if (!skin || !skin.sharedMesh) continue;
                        int count = skin.sharedMesh.blendShapeCount;
                        for (int i = 0; i < count && offset < ReplicaShapes.Length; i++)
                            skin.SetBlendShapeWeight(i, ReplicaShapes[offset++] * (100f / 255));
                    }
                }
                studio.UpdateEyes(remote ? ReplicaGaze : gazeTarget ? gazeTarget.position : GazePoint);
                return;
            }
            FlexRules.Run(mixed, descs);
            citizen?.Apply(descs, dt);
            citizen?.Aim(gazeTarget, mixed);
            if (Bones != null)
                for (int i = 0; i < mixed.Length; i++)
                    if (SourceTables.Controllers[i].Bone) Bones.Controller(SourceTables.Controllers[i].Name, mixed[i]);
            for (int i = 0; i < indices.Length; i++)
            {
                var renderer = renderers[i];
                if (!renderer) continue;
                var ids = indices[i];
                for (int j = 0; j < ids.Length; j++)
                    if (ids[j] >= 0) renderer.SetBlendShapeWeight(ids[j], Mathf.Clamp01(descs[j]) * 100);
            }
        }
        void LateUpdate()
        {
            if (audioSource && clip && audioSource.clip == clip && (paused || audioSource.isPlaying))
                Apply(sentence, paused ? pausedTime : (float)audioSource.timeSamples / clip.frequency, clip.length);
            else Apply(null, 0, 0);
        }
    }
}
