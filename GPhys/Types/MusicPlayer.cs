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
using UnityEngine;

namespace GPhys.Types
{
    public static class MusicPlayer
    {
        private static int _currentIndex = -1;
        private static Coroutine _fadeRoutine;

        public static int CurrentIndex => _currentIndex;

        public static AudioClip CurrentClip
        {
            get
            {
                var clips = Plugin.Instance.MusicClips;
                return (_currentIndex >= 0 && _currentIndex < clips.Length) ? clips[_currentIndex] : null;
            }
        }

        public static AudioSource Source => Plugin.Instance.Music2D;

        public static event Action<int, AudioClip> OnTrackChanged;

        public static bool TryPlayMusicByName(string name)
        {
            var clips = Plugin.Instance?.MusicClips;
            if (clips == null || string.IsNullOrWhiteSpace(name)) return false;
            int index = Array.FindIndex(clips, clip => clip && string.Equals(clip.name, name, StringComparison.OrdinalIgnoreCase));
            if (index < 0) return false;
            if (CurrentIndex != index || !IsPlaying()) PlayMusic(index);
            return true;
        }

        public static void PlayMusic(int index, bool loop = false, float loopStart = 0f, float loopEnd = 0f, bool startFromLoop = true, float volume = 1f)
        {
            var clips = Plugin.Instance.MusicClips;
            if (index < 0 || index >= clips.Length)
                throw new ArgumentOutOfRangeException(nameof(index));

            _currentIndex = index;

            var src = Source;
            src.clip = clips[index];
            src.loop = loop;
            src.volume = Mathf.Clamp01(volume);
            src.Play();

            if (loop && (loopStart > 0f || loopEnd > 0f))
            {
                if (startFromLoop)
                    src.time = Mathf.Clamp(loopStart, 0f, src.clip.length);

                if (loopEnd > 0f)
                {
                    double duration = Mathf.Max(loopEnd - loopStart, 0f);
                    src.SetScheduledEndTime(AudioSettings.dspTime + duration);
                }
            }

            OnTrackChanged?.Invoke(_currentIndex, src.clip);
        }

        public static void FadeIn(float duration, float targetVolume = 1f)
        {
            var src = Source;
            if (src.clip == null)
                return;

            StopFade();
            _fadeRoutine = Plugin.Instance.StartCoroutine(FadeRoutine(src, 0f, Mathf.Clamp01(targetVolume), duration));
        }

        public static void FadeOut(float duration, bool stopAfter = true)
        {
            var src = Source;
            if (src.clip == null)
                return;

            StopFade();
            _fadeRoutine = Plugin.Instance.StartCoroutine(FadeRoutine(src, src.volume, 0f, duration, stopAfter));
        }

        public static void CrossFade(int nextIndex, float duration)
        {
            var clips = Plugin.Instance.MusicClips;
            if (nextIndex < 0 || nextIndex >= clips.Length)
                return;

            var src = Source;
            var oldClip = src.clip;

            StopFade();
            _fadeRoutine = Plugin.Instance.StartCoroutine(CrossFadeRoutine(oldClip, clips[nextIndex], duration));
        }

        public static void Play()
        {
            var s = Source;
            if (s.clip != null)
                s.Play();
        }

        public static void Pause()
        {
            var s = Source;
            if (s.isPlaying)
                s.Pause();
        }

        public static void StopMusic()
        {
            StopFade();

            var s = Source;
            if (s.isPlaying)
                s.Stop();

            s.loop = false;
            s.clip = null;
            s.SetScheduledEndTime(0);

            _currentIndex = -1;
        }

        public static void Next()
        {
            var clips = Plugin.Instance.MusicClips;
            if (clips == null || clips.Length == 0)
                return;

            int next = (_currentIndex + 1 + clips.Length) % clips.Length;
            PlayMusic(next);
        }

        public static void Previous()
        {
            var clips = Plugin.Instance.MusicClips;
            if (clips == null || clips.Length == 0)
                return;

            int prev = (_currentIndex - 1 + clips.Length) % clips.Length;
            PlayMusic(prev);
        }

        public static void SetTime(float time)
        {
            var s = Source;
            if (s.clip != null)
                s.time = Mathf.Clamp(time, 0f, s.clip.length);
        }

        public static float GetTime()
        {
            return Source.time;
        }

        public static float GetLength()
        {
            var c = Source.clip;
            return c != null ? c.length : 0f;
        }

        public static void SetVolume(float volume)
        {
            Source.volume = Mathf.Clamp01(volume);
        }

        public static float GetVolume()
        {
            return Source.volume;
        }

        public static bool IsPlaying()
        {
            return Source.isPlaying;
        }

        private static void StopFade()
        {
            if (_fadeRoutine != null)
            {
                Plugin.Instance.StopCoroutine(_fadeRoutine);
                _fadeRoutine = null;
            }
        }

        private static System.Collections.IEnumerator FadeRoutine(AudioSource src, float start, float end, float duration, bool stopAfter = false)
        {
            float t = 0f;
            src.volume = start;

            while (t < duration)
            {
                t += Time.deltaTime;
                src.volume = Mathf.Lerp(start, end, t / duration);
                yield return null;
            }

            src.volume = end;

            if (stopAfter && end <= 0f)
            {
                src.Stop();
                src.clip = null;
                _currentIndex = -1;
            }

            _fadeRoutine = null;
        }

        private static System.Collections.IEnumerator CrossFadeRoutine(AudioClip oldClip, AudioClip newClip, float duration)
        {
            var src = Source;

            float startVol = src.volume;
            float t = 0f;

            AudioSource temp = Plugin.Instance.gameObject.AddComponent<AudioSource>();
            temp.clip = newClip;
            temp.volume = 0f;
            temp.Play();

            while (t < duration)
            {
                t += Time.deltaTime;
                float p = t / duration;

                src.volume = Mathf.Lerp(startVol, 0f, p);
                temp.volume = Mathf.Lerp(0f, startVol, p);

                yield return null;
            }

            src.Stop();
            src.clip = newClip;
            src.volume = startVol;
            src.Play();
            src.time = temp.time;

            UnityEngine.Object.Destroy(temp);

            _fadeRoutine = null;
        }
    }
}
