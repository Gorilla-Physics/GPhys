using System;
using UnityEngine;

namespace GPhys.Types
{
    public static class MusicPlayer
    {
        private static int _currentIndex = -1;
        public static int CurrentIndex => _currentIndex;
        public static AudioClip CurrentClip => (_currentIndex >= 0 && _currentIndex < Plugin.Instance.MusicClips.Length) ? Plugin.Instance.MusicClips[_currentIndex] : null;
        public static AudioSource Source => Plugin.Instance.Music2D;

        public static event Action<int, AudioClip> OnTrackChanged;

        public static void PlayMusic(int musicIndex, bool looped = false, float loopStart = 0f, float loopEnd = 0f, bool startFromLoop = true, float volume = 1f)
        {
            if (musicIndex < 0 || musicIndex >= Plugin.Instance.MusicClips.Length)
                throw new ArgumentOutOfRangeException(nameof(musicIndex), "Invalid music index.");

            _currentIndex = musicIndex;
            Source.clip = Plugin.Instance.MusicClips[musicIndex];
            Source.loop = looped;
            Source.volume = volume;
            Source.Play();
            if (looped && (loopStart > 0f || loopEnd > 0f))
            {
                if (startFromLoop)
                    Source.time = loopStart;
                if (loopEnd > 0f)
                    Source.SetScheduledEndTime(AudioSettings.dspTime + (loopEnd - loopStart));
            }
            OnTrackChanged?.Invoke(_currentIndex, Source.clip);
        }

        public static void Play()
        {
            if (Source.clip != null)
                Source.Play();
        }

        public static void Pause()
        {
            if (Source.isPlaying)
                Source.Pause();
        }

        public static void StopMusic()
        {
            if (Source.isPlaying)
            {
                Source.Stop();
                Source.loop = false;
                Source.clip = null;
                Source.SetScheduledEndTime(0);
            }
            _currentIndex = -1;
        }

        public static void Next()
        {
            if (Plugin.Instance.MusicClips == null || Plugin.Instance.MusicClips.Length == 0)
                return;
            int nextIndex = (_currentIndex + 1) % Plugin.Instance.MusicClips.Length;
            PlayMusic(nextIndex);
        }

        public static void Previous()
        {
            if (Plugin.Instance.MusicClips == null || Plugin.Instance.MusicClips.Length == 0)
                return;
            int prevIndex = (_currentIndex - 1 + Plugin.Instance.MusicClips.Length) % Plugin.Instance.MusicClips.Length;
            PlayMusic(prevIndex);
        }

        public static void SetTime(float time)
        {
            if (Source.clip != null)
                Source.time = Mathf.Clamp(time, 0f, Source.clip.length);
        }

        public static float GetTime()
        {
            return Source.time;
        }

        public static float GetLength()
        {
            return Source.clip != null ? Source.clip.length : 0f;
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
    }
}