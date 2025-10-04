using GPhys.Types.Objects;
using System;
using System.Collections;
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
        // for captions
        public Dictionary<AudioClip, string> captionTokens = new Dictionary<AudioClip, string>();

        public void PlaySound(string name)
        {
            if (soundEffects.TryGetValue(name, out AudioClip clip))
            {
                soundPlayer.clip = clip;
                soundPlayer.Play();
                if (captionTokens.ContainsKey(clip))
                {
                    VRGUI.Instance.ShowCaptionsText(captionTokens.ContainsKey(clip) ? captionTokens[clip] : name, Color.orange, clip.length);
                }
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

        public IEnumerator PlayFlatline()
        {
            // HL1/HL2 flatline sequence timings thingy
            float shortBeep = 0.182f;
            float longBeep = 0.5f;

            float[] sequence = new float[]
            {
        shortBeep, shortBeep, longBeep,
        shortBeep, longBeep, longBeep, longBeep,
        1f // flatline sound
            };

            foreach (var duration in sequence)
            {
                PlaySound(duration == 1f ? "impr_flatline" : "impr_beep");
                yield return new WaitForSeconds(duration);
            }
        }
    }
}
