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

using System.Collections.Generic;
using UnityEngine;

namespace GPhys.Types
{
    // unity only runs OnAudioFilterRead on one AudioSource per object, so every sound that wants
    // room dsp needs an object to itself. the second one on anything goes on a child instead.
    internal static class SoundEmitters
    {
        internal static AudioSource AddEmitter(this GameObject host)
        {
            if (!host.TryGetComponent<AudioSource>(out _)) return host.AddComponent<AudioSource>();
            var emitter = new GameObject("Emitter") { layer = host.layer };
            emitter.transform.SetParent(host.transform, false);
            return emitter.AddComponent<AudioSource>();
        }

        // for prefabs that were baked with a pile of sources on one object. hands back the root's own, in their old order.
        internal static AudioSource[] SplitEmitters(this GameObject root)
        {
            var hosts = new HashSet<GameObject> { root };
            foreach (var source in root.GetComponentsInChildren<AudioSource>(true)) hosts.Add(source.gameObject);
            AudioSource[] own = null;
            foreach (var host in hosts)
            {
                var sources = host.GetComponents<AudioSource>();
                for (int i = 1; i < sources.Length; i++) sources[i] = Move(sources[i]);
                if (host == root) own = sources;
            }
            return own;
        }

        static AudioSource Move(AudioSource from)
        {
            bool playing = from.isPlaying;
            var to = from.gameObject.AddEmitter();
            to.playOnAwake = from.playOnAwake;
            to.enabled = from.enabled;
            to.clip = from.clip;
            to.outputAudioMixerGroup = from.outputAudioMixerGroup;
            to.mute = from.mute;
            to.bypassEffects = from.bypassEffects;
            to.bypassListenerEffects = from.bypassListenerEffects;
            to.bypassReverbZones = from.bypassReverbZones;
            to.loop = from.loop;
            to.priority = from.priority;
            to.volume = from.volume;
            to.pitch = from.pitch;
            to.panStereo = from.panStereo;
            to.dopplerLevel = from.dopplerLevel;
            to.minDistance = from.minDistance;
            to.maxDistance = from.maxDistance;
            to.rolloffMode = from.rolloffMode;
            if (from.rolloffMode == AudioRolloffMode.Custom) Curve(AudioSourceCurveType.CustomRolloff);
            Curve(AudioSourceCurveType.SpatialBlend);
            Curve(AudioSourceCurveType.ReverbZoneMix);
            Curve(AudioSourceCurveType.Spread);
            // right now, or the next GetComponents still finds it.
            Object.DestroyImmediate(from);
            if (playing) to.Play();
            return to;

            void Curve(AudioSourceCurveType type) => to.SetCustomCurve(type, from.GetCustomCurve(type));
        }
    }
}
