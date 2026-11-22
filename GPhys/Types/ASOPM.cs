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
using HarmonyLib;

namespace GPhys.Types
{
    public class ASOPM : Singleton<ASOPM>
    {
        public event Action<AudioSource> OnAudioSourcePlay;
        public event Func<AudioSource, AudioClip, float, bool> OnAudioSourcePlayOneShot;
        public event Action<Vector3> OnLocalHandTap;
        public event Action<Vector3> OnLocalFootstep;

        private readonly HashSet<int> m_processedPlayCalls = new HashSet<int>();
        private int m_frameCount = -1;
        private GorillaTagger handTapSource;

        private void Update()
        {
            var tagger = GorillaTagger.Instance;
            if (handTapSource == tagger) return;
            if (handTapSource != null) handTapSource.OnHandTap -= ForwardHandTap;
            handTapSource = tagger;
            if (handTapSource != null) handTapSource.OnHandTap += ForwardHandTap;
        }

        private void OnDestroy()
        {
            if (handTapSource != null) handTapSource.OnHandTap -= ForwardHandTap;
        }

        private void ForwardHandTap(bool isLeft, Vector3 position, Vector3 normal) =>
            OnLocalHandTap?.Invoke(position);

        internal void NotifyLocalFootstep(Vector3 position) => OnLocalFootstep?.Invoke(position);

        internal void NotifyAudioSourcePlay(AudioSource source, AudioClip oneShot = null, float volume = 1f)
        {
            if (source == null) return;
            if (Time.frameCount != m_frameCount)
            {
                m_frameCount = Time.frameCount;
                m_processedPlayCalls.Clear();
            }

            int callId = source.GetInstanceID() ^ (oneShot != null ? oneShot.GetInstanceID() : 0);
            if (!m_processedPlayCalls.Add(callId)) return;

            if (oneShot != null)
            {
                OnAudioSourcePlayOneShot?.Invoke(source, oneShot, volume);
            }
            else
            {
                OnAudioSourcePlay?.Invoke(source);
            }
        }
    }

    public static class AudioSourcePatches
    {
        [HarmonyPatch(typeof(AudioSource), "Play", new Type[] { })]
        public static class PlayPatch
        {
            public static void Postfix(AudioSource __instance)
            {
                if (ASOPM.Instance != null && __instance != null)
                {
                    ASOPM.Instance.NotifyAudioSourcePlay(__instance);
                }
            }
        }

        [HarmonyPatch(typeof(AudioSource), "Play", new Type[] { typeof(ulong) })]
        public static class PlayDelayPatch
        {
            public static void Postfix(AudioSource __instance)
            {
                if (ASOPM.Instance != null && __instance != null)
                {
                    ASOPM.Instance.NotifyAudioSourcePlay(__instance);
                }
            }
        }

        [HarmonyPatch(typeof(AudioSource), "PlayDelayed", new Type[] { typeof(float) })]
        public static class PlayDelayedPatch
        {
            public static void Postfix(AudioSource __instance)
            {
                if (ASOPM.Instance != null && __instance != null)
                {
                    ASOPM.Instance.NotifyAudioSourcePlay(__instance);
                }
            }
        }

        [HarmonyPatch(typeof(AudioSource), "PlayScheduled", new Type[] { typeof(double) })]
        public static class PlayScheduledPatch
        {
            public static void Postfix(AudioSource __instance)
            {
                if (ASOPM.Instance != null && __instance != null)
                {
                    ASOPM.Instance.NotifyAudioSourcePlay(__instance);
                }
            }
        }

        [HarmonyPatch(typeof(AudioSource), "PlayOneShot", new Type[] { typeof(AudioClip) })]
        public static class PlayOneShotPatch
        {
            public static void Postfix(AudioSource __instance, AudioClip clip)
            {
                if (ASOPM.Instance != null && __instance != null && clip != null)
                {
                    ASOPM.Instance.NotifyAudioSourcePlay(__instance, clip, 1.0f);
                }
            }
        }


        [HarmonyPatch(typeof(AudioSource), "PlayOneShot", new Type[] { typeof(AudioClip), typeof(float) })]
        public static class PlayOneShotVolumePatch
        {
            public static void Postfix(AudioSource __instance, AudioClip clip, float volumeScale)
            {
                if (ASOPM.Instance != null && __instance != null && clip != null)
                {
                    ASOPM.Instance.NotifyAudioSourcePlay(__instance, clip, volumeScale);
                }
            }
        }
    }
}
