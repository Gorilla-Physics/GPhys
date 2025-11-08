using System;
using UnityEngine;

namespace GPhys.Types
{
    public static class MusicPlayer
    {
        public static void PlayMusic(int musicIndex, bool looped = false, float loopStart = 0f, float loopEnd = 0f, bool startFromLoop = true, float volume = 1f)
        {
            if (musicIndex < 0 || musicIndex >= Plugin.Instance.MusicClips.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(musicIndex), "Invalid music index.");
            }
            Plugin.Instance.Music2D.clip = Plugin.Instance.MusicClips[musicIndex];
            Plugin.Instance.Music2D.loop = looped;
            Plugin.Instance.Music2D.volume = volume;
            Plugin.Instance.Music2D.Play();
            if (looped)
            {
                if (loopStart > 0f || loopEnd > 0f)
                {
                    if (startFromLoop)
                    {
                        Plugin.Instance.Music2D.time = loopStart;
                    }
                    if (loopEnd > 0f)
                    {
                        Plugin.Instance.Music2D.SetScheduledEndTime(AudioSettings.dspTime + (loopEnd - loopStart));
                    }
                }
            }
        }

        public static void StopMusic()
        {
            if (Plugin.Instance.Music2D.isPlaying)
            {
                Plugin.Instance.Music2D.Stop();
                Plugin.Instance.Music2D.loop = false;
                Plugin.Instance.Music2D.clip = null;

                // Reset any scheduled end time
                Plugin.Instance.Music2D.SetScheduledEndTime(0);
            }
        }
    }
}