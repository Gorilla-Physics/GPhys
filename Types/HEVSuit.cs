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
        public List<HEVExtension> extensions = new List<HEVExtension>();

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

        public void PlaySound(AudioClip clip) // forced play
        {
            soundPlayer.PlayOneShot(clip);
        }

        public void Update()
        {
            for (int i = 0, count = extensions.Count; i < count; ++i)
            {
                if (extensions[i] != null)
                    extensions[i].OnHEVSuitUpdate();
                else
                    extensions.RemoveAt(i--);
            }
        }

        public void AddExtension(HEVExtension extension)
        {
            extension.hevSuit = this;
            extensions.Add(extension);
            extension.OnExtensionEquiped();
        }

        public void RemoveExtension(HEVExtension extension)
        {
            if (extensions.Remove(extension))
            {
                Debug.Log("[HEVSuit] Extension removed from HEV Suit.");
            }
        }

        public IEnumerator PlaySequence(HEVSuitSequence sequence)
        {
            for (int i = 0; i < sequence.soundNames.Count; ++i)
            {
                PlaySound(sequence.soundNames[i]);
                yield return new WaitForSeconds(sequence.delays[i]);
            }
            for (int i = 0; i < sequence.soundClips.Count; ++i)
            {
                PlaySound(sequence.soundClips[i]);
                yield return new WaitForSeconds(sequence.delays[i]);
            }
        }

        public IEnumerator PlayFlatline()
        {
            float shortBeep = 0.182f;
            float longBeep = 0.5f;

            var sequence = new HEVSuitSequence()
                .AddStep("impr_beep", shortBeep)
                .AddStep("impr_beep", shortBeep)
                .AddStep("impr_beep", longBeep)
                .AddStep("impr_beep", shortBeep)
                .AddStep("impr_beep", longBeep)
                .AddStep("impr_beep", longBeep)
                .AddStep("impr_beep", longBeep)
                .AddStep("impr_flatline", 1f);

            yield return StartCoroutine(PlaySequence(sequence));
        }

        public class HEVSuitSequence
        {
            public List<string> soundNames = new List<string>();
            public List<AudioClip> soundClips = new List<AudioClip>();
            public List<float> delays = new List<float>();
            public HEVSuitSequence AddStep(string soundName, float delay)
            {
                soundNames.Add(soundName);
                delays.Add(delay);
                return this;
            }
            public HEVSuitSequence AddStep(AudioClip soundClip, float delay)
            {
                soundClips.Add(soundClip);
                delays.Add(delay);
                return this;
            }
        }
    }

    /// <summary>
    /// Extension class for HEV Suit functionality.
    /// Can be inherited to create custom HEV suit behaviors.
    /// Like the long jump module.
    /// </summary>
    public abstract class HEVExtension
    {
        public HEVSuit hevSuit;
        public abstract void OnExtensionEquiped();
        public abstract void OnHEVSuitUpdate();
    }
}
