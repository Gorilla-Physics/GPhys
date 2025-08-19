using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace GPhys.Types
{
    public class HEVSuit : MonoBehaviour
    {
        public static HEVSuit Instance;
        public AudioSource soundPlayer;
        public Dictionary<string, AudioClip> soundEffects = new Dictionary<string, AudioClip>();

        public void PlaySound(string name)
        {
            if (soundEffects.TryGetValue(name, out AudioClip clip))
            {
                soundPlayer.clip = clip;
                soundPlayer.Play();
            }
            else
            {
                Debug.LogWarning($"Sound '{name}' not found in HEVSuit sound effects.");
            }
        }

        public void PlaySound(int index)
        {
            if (index < 0 || index >= soundEffects.Count)
            {
                Debug.LogWarning($"Sound index '{index}' is out of range.");
                return;
            }

            var clip = soundEffects.ElementAt(index).Value;
            soundPlayer.clip = clip;
            soundPlayer.Play();
        }
    }
}
