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
        public Dictionary<AudioClip, string> captionTokens = new Dictionary<AudioClip, string>();
        public List<HEVExtension> extensions = new List<HEVExtension>();

        private Queue<HEVSuitSequence> scheduledSequences = new Queue<HEVSuitSequence>();
        private bool sequencePlaying = false;

        public void PlaySound(string name, float pitch = 1f)
        {
            if (soundEffects.TryGetValue(name, out AudioClip clip))
            {
                soundPlayer.pitch = pitch;
                soundPlayer.clip = clip;
                soundPlayer.Play();
                if (captionTokens.ContainsKey(clip))
                {
                    VRGUI.Instance.ShowCaptionsText(
                        captionTokens.ContainsKey(clip) ? captionTokens[clip] : name,
                        Color.orange,
                        clip.length
                    );
                }
            }
            else
            {
                Debug.LogWarning($"Sound '{name}' not found in HEVSuit sound effects.");
            }
        }

        public void PlaySound(int index, float pitch = 1f)
        {
            if (index < 0 || index >= soundEffects.Count)
            {
                Debug.LogWarning($"Sound index '{index}' is out of range.");
                return;
            }

            soundPlayer.pitch = pitch;
            var clip = soundEffects.ElementAt(index).Value;
            soundPlayer.clip = clip;
            soundPlayer.Play();
        }

        public void PlaySound(AudioClip clip, float pitch = 1f)
        {
            soundPlayer.pitch = pitch;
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

        public void PlaySequenceScheduled(HEVSuitSequence sequence, bool important = false)
        {
            if (important)
            {
                StopAllCoroutines();
                scheduledSequences.Clear();
                sequencePlaying = true;
                StartCoroutine(PlaySequence(sequence, true));
            }
            else
            {
                scheduledSequences.Enqueue(sequence);
                if (!sequencePlaying)
                    StartCoroutine(ProcessSequenceQueue());
            }
        }

        private IEnumerator ProcessSequenceQueue()
        {
            sequencePlaying = true;

            while (scheduledSequences.Count > 0)
            {
                var nextSeq = scheduledSequences.Dequeue();
                yield return StartCoroutine(PlaySequence(nextSeq));
                yield return new WaitForSeconds(1f);
            }

            sequencePlaying = false;
        }

        public IEnumerator PlaySequence(HEVSuitSequence sequence, bool important = false)
        {
            foreach (var step in sequence.steps)
            {
                if (!string.IsNullOrEmpty(step.soundName))
                    PlaySound(step.soundName, step.pitch);
                else if (step.soundClip != null)
                    PlaySound(step.soundClip, step.pitch);

                yield return new WaitForSeconds(step.delay);
            }
            if (important)
            {
                sequencePlaying = false;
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

            PlaySequenceScheduled(sequence, true);
            yield break;
        }

        public class HEVSuitSequence
        {
            public struct Step
            {
                public string soundName;
                public AudioClip soundClip;
                public float pitch;
                public float delay;
            }
            public List<Step> steps = new List<Step>();

            public HEVSuitSequence AddStep(string soundName, float delay, float pitch = 1f)
            {
                steps.Add(new Step { soundName = soundName, soundClip = null, delay = delay, pitch = pitch });
                return this;
            }

            public HEVSuitSequence AddStep(AudioClip clip, float delay, float pitch = 1f)
            {
                steps.Add(new Step { soundName = null, soundClip = clip, delay = delay, pitch = pitch });
                return this;
            }
        }
    }

    public abstract class HEVExtension
    {
        public HEVSuit hevSuit;
        public abstract void OnExtensionEquiped();
        public abstract void OnHEVSuitUpdate();
    }
}
