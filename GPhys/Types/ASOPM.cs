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

        private readonly HashSet<int> m_processedPlayCalls = new HashSet<int>();
        private int m_frameCount = -1;

        private void Update()
        {
            if (Time.frameCount != m_frameCount)
            {
                m_frameCount = Time.frameCount;
                m_processedPlayCalls.Clear();
            }
        }

        internal void NotifyAudioSourcePlay(AudioSource source, AudioClip oneShot = null, float volume = 1f)
        {
            if (source == null) return;

            int callId = source.GetInstanceID() ^ (oneShot?.GetInstanceID() ?? 0) ^ Time.frameCount;

            if (m_processedPlayCalls.Contains(callId))
                return;

            m_processedPlayCalls.Add(callId);

            Debug.Log($"ASOPM: Detected play on {source.gameObject.name}");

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
