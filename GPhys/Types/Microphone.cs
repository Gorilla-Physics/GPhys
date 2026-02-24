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
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace GPhys.Types
{
    public class Microphone : MonoBehaviour
    {
        [System.Serializable]
        private class AudioPlayback
        {
            public AudioSource audioSource;
            public AudioClip clip;
            public float volume;
            public float startTime;
            public bool isOneShot;
        }

        private bool m_disabled = false;
        private Transform m_measureTarget;
        private float m_sensitivity = 1.0f;
        private float m_smoothFactor = 0.1f;
        private float m_maxRange = 100.0f;
        private GameObject m_speaker;
        private LayerMask m_soundMask = -1;

        private bool m_ignoreNonAttenuated = false;
        private bool m_swallowRoutedSounds = false;
        private int m_maxConcurrentSounds = 8;       

        public UnityEvent<float> OnSoundLevel;
        public UnityEvent OnRoutedSound;
        public UnityEvent OnHeardSound;
        public UnityEvent<AudioClip, float> OnPlayOneShotDetected;

        private float m_currentSoundLevel = 0.0f;
        private bool m_avoidFeedback = false;
        private string m_lastSound = "";

        private readonly List<AudioSource> m_speakerAudioSources = new List<AudioSource>();
        private readonly Queue<AudioPlayback> m_pendingPlaybacks = new Queue<AudioPlayback>();
        private readonly List<AudioPlayback> m_activePlaybacks = new List<AudioPlayback>();

        private static readonly List<Microphone> s_activeMicrophones = new List<Microphone>();

        private void Awake()
        {
            if (m_measureTarget == null)
                m_measureTarget = transform;

            m_sensitivity = Mathf.Clamp(m_sensitivity, 0.1f, 10.0f);
            m_smoothFactor = Mathf.Clamp01(m_smoothFactor);
            m_maxConcurrentSounds = Mathf.Clamp(m_maxConcurrentSounds, 1, 16);
        }

        private void Start()
        {
            if (ASOPM.Instance != null && !m_disabled)
            {
                ASOPM.Instance.OnAudioSourcePlay += OnAudioSourceDetected;
                ASOPM.Instance.OnAudioSourcePlayOneShot += OnAudioSourcePlayOneShotDetected;
                s_activeMicrophones.Add(this);
            }

            if (m_speaker != null)
            {
                StartCoroutine(ManageAudioPlayback());
            }
        }

        private void OnDestroy()
        {
            if (ASOPM.Instance != null)
            {
                ASOPM.Instance.OnAudioSourcePlay -= OnAudioSourceDetected;
                ASOPM.Instance.OnAudioSourcePlayOneShot -= OnAudioSourcePlayOneShotDetected;
            }
            s_activeMicrophones.Remove(this);

            CleanupAudioSources();
        }

        private void OnAudioSourceDetected(AudioSource audioSource)
        {
            if (m_disabled || m_avoidFeedback || audioSource == null)
                return;

            if (IsSpeakerAudioSource(audioSource))
                return;

            float volume = 0f;
            if (CanHearSound(audioSource, out volume))
            {
                ProcessHeardSound(audioSource, volume);
            }
        }

        private bool OnAudioSourcePlayOneShotDetected(AudioSource audioSource, AudioClip clip, float volumeScale)
        {
            if (m_disabled || m_avoidFeedback || audioSource == null || clip == null)
                return false;

            if (IsSpeakerAudioSource(audioSource))
                return false;

            float volume = 0f;
            if (CanHearSound(audioSource, out volume))
            {
                volume *= volumeScale;
                ProcessHeardPlayOneShot(audioSource, clip, volume, volumeScale);
                return m_swallowRoutedSounds;
            }

            return false;
        }

        private bool IsSpeakerAudioSource(AudioSource audioSource)
        {
            if (m_speaker == null || audioSource == null)
                return false;

            return audioSource.gameObject == m_speaker || m_speakerAudioSources.Contains(audioSource);
        }

        private bool CanHearSound(AudioSource audioSource, out float volume)
        {
            volume = 0f;

            if (m_disabled || audioSource == null)
                return false;

            Vector3 sourcePosition = audioSource.transform.position;
            Vector3 measurePosition = m_measureTarget.position;
            float distance = Vector3.Distance(sourcePosition, measurePosition);

            if (m_maxRange > 0 && distance > m_maxRange)
                return false;

            if (m_ignoreNonAttenuated && audioSource.rolloffMode == AudioRolloffMode.Linear && audioSource.maxDistance == 500000f)
                return false;

            float sourceVolume = audioSource.volume;
            float maxDistance = audioSource.maxDistance;

            if (distance == 0f)
            {
                volume = sourceVolume;
                return true;
            }

            float attenuation = CalculateAttenuation(audioSource, distance, maxDistance);

            float effectiveRange = maxDistance * m_sensitivity;
            if (distance <= effectiveRange)
            {
                volume = sourceVolume * attenuation * (1.0f - (distance / effectiveRange));
                volume = Mathf.Clamp01(volume);
                return volume > 0f;
            }

            return false;
        }

        private float CalculateAttenuation(AudioSource audioSource, float distance, float maxDistance)
        {
            switch (audioSource.rolloffMode)
            {
                case AudioRolloffMode.Logarithmic:
                    return Mathf.Clamp01(1.0f / (1.0f + distance / maxDistance));

                case AudioRolloffMode.Linear:
                    return Mathf.Clamp01(1.0f - (distance / maxDistance));

                case AudioRolloffMode.Custom:
                    var curve = audioSource.GetCustomCurve(AudioSourceCurveType.CustomRolloff);
                    return curve?.Evaluate(distance / maxDistance) ?? 1.0f;

                default:
                    return 1.0f;
            }
        }

        private void ProcessHeardSound(AudioSource audioSource, float volume)
        {
            UpdateSoundLevel(volume);
            OnHeardSound?.Invoke();

            if (m_speaker != null && audioSource.clip != null)
            {
                EnqueueSound(audioSource, audioSource.clip, volume, false);
            }
        }

        private void ProcessHeardPlayOneShot(AudioSource audioSource, AudioClip clip, float volume, float volumeScale)
        {
            UpdateSoundLevel(volume);
            OnHeardSound?.Invoke();
            OnPlayOneShotDetected?.Invoke(clip, volumeScale);

            if (m_speaker != null && clip != null)
            {
                EnqueueSound(audioSource, clip, volumeScale, true);
            }
        }

        private void EnqueueSound(AudioSource originalSource, AudioClip clip, float volume, bool isOneShot)
        {
            var playback = new AudioPlayback
            {
                clip = clip,
                volume = volume,
                startTime = Time.time,
                isOneShot = isOneShot
            };

            if (originalSource != null)
            {
                playback.audioSource = originalSource;
            }

            m_pendingPlaybacks.Enqueue(playback);
        }

        private IEnumerator ManageAudioPlayback()
        {
            while (this != null && m_speaker != null)
            {
                CleanupFinishedPlaybacks();

                while (m_pendingPlaybacks.Count > 0 && m_activePlaybacks.Count < m_maxConcurrentSounds)
                {
                    var playback = m_pendingPlaybacks.Dequeue();
                    PlaySound(playback);
                }

                yield return new WaitForSeconds(0.1f);    
            }
        }

        private void CleanupFinishedPlaybacks()
        {
            for (int i = m_activePlaybacks.Count - 1; i >= 0; i--)
            {
                var playback = m_activePlaybacks[i];
                var audioSource = m_speakerAudioSources[i % m_speakerAudioSources.Count];

                if (playback.isOneShot)
                {
                    float estimatedDuration = playback.clip.length / Mathf.Abs(audioSource.pitch);
                    if (Time.time - playback.startTime > estimatedDuration + 0.1f)
                    {
                        m_activePlaybacks.RemoveAt(i);
                    }
                }
                else if (!audioSource.isPlaying)
                {
                    m_activePlaybacks.RemoveAt(i);
                }
            }
        }

        private void PlaySound(AudioPlayback playback)
        {
            if (playback.clip == null) return;

            m_avoidFeedback = true;

            AudioSource speakerSource = GetAvailableAudioSource();
            if (speakerSource == null)
            {
                m_avoidFeedback = false;
                return;    
            }

            ConfigureAudioSource(speakerSource, playback);

            if (playback.isOneShot)
            {
                speakerSource.PlayOneShot(playback.clip, playback.volume);
            }
            else
            {
                RouteRegularSound(speakerSource, playback);
            }

            m_activePlaybacks.Add(playback);
            m_lastSound = playback.clip.name;
            OnRoutedSound?.Invoke();

            m_avoidFeedback = false;
        }

        private AudioSource GetAvailableAudioSource()
        {
            foreach (var source in m_speakerAudioSources)
            {
                if (!source.isPlaying)
                    return source;
            }

            if (m_speakerAudioSources.Count < m_maxConcurrentSounds)
            {
                var newSource = m_speaker.AddComponent<AudioSource>();
                m_speakerAudioSources.Add(newSource);
                return newSource;
            }

            return m_speakerAudioSources[m_activePlaybacks.Count % m_speakerAudioSources.Count];
        }

        private void ConfigureAudioSource(AudioSource speakerSource, AudioPlayback playback)
        {
            var originalSource = playback.audioSource;

            if (originalSource != null)
            {
                speakerSource.spatialBlend = originalSource.spatialBlend;
                speakerSource.rolloffMode = originalSource.rolloffMode;
                speakerSource.minDistance = originalSource.minDistance;
                speakerSource.maxDistance = originalSource.maxDistance;
                speakerSource.dopplerLevel = originalSource.dopplerLevel;
                speakerSource.spread = originalSource.spread;
                speakerSource.pitch = originalSource.pitch;
                speakerSource.volume = originalSource.volume;
            }
            else
            {
                speakerSource.volume = playback.volume;
                speakerSource.pitch = 1.0f;
                speakerSource.spatialBlend = 1.0f;
            }

            speakerSource.playOnAwake = false;
            speakerSource.loop = false;
        }

        private void RouteRegularSound(AudioSource speakerSource, AudioPlayback playback)
        {
            var originalSource = playback.audioSource;
            if (originalSource == null)
            {
                speakerSource.clip = playback.clip;
                speakerSource.Play();
                return;
            }

            speakerSource.clip = playback.clip;

            double currentDspTime = AudioSettings.dspTime;
            int originalTimeSamples = originalSource.timeSamples;
            double sampleRate = playback.clip.frequency;
            double playbackDelay = 0.01;
            double preciseStartTime = currentDspTime + playbackDelay;

            speakerSource.timeSamples = originalTimeSamples;
            speakerSource.PlayScheduled(preciseStartTime);

            if (!originalSource.loop)
            {
                double clipDuration = (double)playback.clip.samples / sampleRate;
                double remainingDuration = clipDuration - ((double)originalTimeSamples / sampleRate);
                speakerSource.SetScheduledEndTime(preciseStartTime + remainingDuration);
            }

            if (m_swallowRoutedSounds)
            {
                originalSource.Stop();
            }
        }

        private void CleanupAudioSources()
        {
            foreach (var source in m_speakerAudioSources)
            {
                if (source != null)
                {
                    source.Stop();
                    if (Application.isPlaying)
                        Destroy(source);
                }
            }
            m_speakerAudioSources.Clear();
            m_activePlaybacks.Clear();
        }

        private void UpdateSoundLevel(float newLevel)
        {
            const float SETTLE_EPSILON = 0.005f;

            if (Mathf.Abs(newLevel - m_currentSoundLevel) < SETTLE_EPSILON)
            {
                m_currentSoundLevel = newLevel;
            }
            else
            {
                m_currentSoundLevel = Mathf.Lerp(newLevel, m_currentSoundLevel, m_smoothFactor);
            }

            OnSoundLevel?.Invoke(m_currentSoundLevel);
        }

        private void Update()
        {
            if (!m_disabled)
            {
                if (m_currentSoundLevel > 0.01f)
                {
                    UpdateSoundLevel(0f);
                }
            }
        }

        #region Public Interface

        public void Enable()
        {
            if (m_disabled)
            {
                m_disabled = false;
                if (ASOPM.Instance != null)
                {
                    ASOPM.Instance.OnAudioSourcePlay += OnAudioSourceDetected;
                    ASOPM.Instance.OnAudioSourcePlayOneShot += OnAudioSourcePlayOneShotDetected;
                    if (!s_activeMicrophones.Contains(this))
                        s_activeMicrophones.Add(this);
                }
            }
        }

        public void Disable()
        {
            m_disabled = true;
            if (ASOPM.Instance != null)
            {
                ASOPM.Instance.OnAudioSourcePlay -= OnAudioSourceDetected;
                ASOPM.Instance.OnAudioSourcePlayOneShot -= OnAudioSourcePlayOneShotDetected;
            }
            s_activeMicrophones.Remove(this);

            CleanupAudioSources();
        }

        public void SetSensitivity(float sensitivity)
        {
            m_sensitivity = Mathf.Clamp(sensitivity, 0.1f, 10.0f);
        }

        public void SetSpeaker(GameObject speaker)
        {
            if (m_speaker != speaker)
            {
                CleanupAudioSources();
                m_speaker = speaker;

                if (m_speaker != null && Application.isPlaying)
                {
                    StartCoroutine(ManageAudioPlayback());
                }
            }
        }

        public void SetMeasureTarget(Transform target)
        {
            m_measureTarget = target ?? transform;
        }

        public void SetMaxConcurrentSounds(int maxSounds)
        {
            m_maxConcurrentSounds = Mathf.Clamp(maxSounds, 1, 16);
        }

        public void SetMaxRange(float maxRange)
        {
            m_maxRange = Mathf.Max(0f, maxRange);
        }

        public float GetCurrentSoundLevel()
        {
            return m_currentSoundLevel;
        }

        public bool IsEnabled => !m_disabled;
        public int ActiveSoundCount => m_activePlaybacks.Count;
        public int PendingSoundCount => m_pendingPlaybacks.Count;

        #endregion

        #region Static Methods

        public static bool OnSoundPlayed(AudioSource audioSource)
        {
            bool soundSwallowed = false;

            for (int i = s_activeMicrophones.Count - 1; i >= 0; i--)
            {
                if (s_activeMicrophones[i] == null)
                {
                    s_activeMicrophones.RemoveAt(i);
                    continue;
                }

                var microphone = s_activeMicrophones[i];
                if (microphone.m_disabled)
                    continue;

                float volume;
                if (microphone.CanHearSound(audioSource, out volume))
                {
                    microphone.ProcessHeardSound(audioSource, volume);

                    if (microphone.m_swallowRoutedSounds)
                    {
                        soundSwallowed = true;
                    }
                }
            }

            return soundSwallowed;
        }

        #endregion
    }
}
