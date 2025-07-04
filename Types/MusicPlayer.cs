using System;
using System.Collections.Generic;
using System.Text;

namespace GPhys.Types
{
    public static class MusicPlayer
    {
        public static void PlayMusic(int musicIndex, bool looped = false)
        {
            if (musicIndex < 0 || musicIndex >= Plugin.Instance.MusicClips.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(musicIndex), "Invalid music index.");
            }
            Plugin.Instance.Music2D.clip = Plugin.Instance.MusicClips[musicIndex];
            Plugin.Instance.Music2D.loop = looped;
            Plugin.Instance.Music2D.Play();
        }

        public static void StopMusic()
        {
            if (Plugin.Instance.Music2D.isPlaying)
            {
                Plugin.Instance.Music2D.Stop();
                Plugin.Instance.Music2D.loop = false;
                Plugin.Instance.Music2D.clip = null;
            }
        }
    }
}
