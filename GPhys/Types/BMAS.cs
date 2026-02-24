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

using Photon.Voice;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

namespace GPhys.Types
{
    /// <summary>
    /// Black Mesa Announcement System (BMAS) related types and utilities.
    /// </summary>
    public class BMAS : Singleton<BMAS>
    {
        public AudioSource soundPlayer;
        public Dictionary<string, AudioClip> soundEffects = new Dictionary<string, AudioClip>();
        //public Dictionary<AudioClip, string> captionTokens = new Dictionary<AudioClip, string>(); the sounds are simplistic enough to not need this

        public void PlaySound(string name) => PlaySound(name, out _);

        public void PlaySound(int index) => PlaySound(index, out _);

        public void PlaySound(string name, out AudioClip clip, bool doCaption = true)
        {
            clip = null;
            if (soundEffects.TryGetValue(name, out clip))
            {
                PlayAudioClip(clip, doCaption);
            }
            else
            {
                Debug.LogWarning($"Sound '{name}' not found in BMAS sound effects.");
            }
        }

        public void PlaySound(int index, out AudioClip clip)
        {
            clip = null;
            if (index < 0 || index >= soundEffects.Count)
            {
                Debug.LogWarning($"Sound index '{index}' is out of range.");
                return;
            }
            clip = soundEffects.ElementAt(index).Value;
            PlayAudioClip(clip);
        }

        private void PlayAudioClip(AudioClip clip, bool doCaption = true)
        {
            if (clip != null)
            {
                soundPlayer.clip = clip;
                soundPlayer.Play();
                if (clip.name.ToLower().Contains("comma") || clip.name.ToLower().Contains("period"))
                {
                    // Punctuation sound, no caption
                    return;
                }

                string associatedKey = soundEffects.FirstOrDefault(pair => pair.Value == clip).Key;
                if (!string.IsNullOrEmpty(associatedKey))
                {
                    associatedKey = char.ToUpper(associatedKey[0]) + associatedKey.Substring(1);
                }
                if (doCaption)
                {
                    VRGUI.Instance.ShowCaptionsText(associatedKey ?? clip.name, Color.yellow, clip.length, false);
                }
            }
            else
            {
                Debug.LogWarning($"AudioClip is null, cannot play sound.");
            }
        }

        public void PlayStrings(string[] strings) => PlayStrings(string.Join(" ", strings));

        public void PlayStrings(string text)
        {
            string processedText = Regex.Replace(text, @"([,.])", match =>
            {
                return match.Value == "," ? " _comma" : " _period";
            });

            var strings = processedText.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);

            float calculatedLength = 0f;
            foreach (var word in strings)
            {
                if (soundEffects.TryGetValue(word.ToLower(), out AudioClip clip))
                {
                    calculatedLength += clip.length; // Adding a small buffer between words
                }
            }
            VRGUI.Instance.ShowCaptionsText(text, Color.yellow, calculatedLength, false);

            StartCoroutine(PlayStringsCoroutine(strings));
        }

        private IEnumerator PlayStringsCoroutine(string[] strings)
        {
            foreach (var str in strings)
            {
                yield return StartCoroutine(PlayString(str));
            }
        }

        public IEnumerator PlayString(string text)
        {
            var words = text.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (var word in words)
            {
                if (!(word.ToLower().Contains("comma") || word.ToLower().Contains("period")))
                {
                    PlaySound(word.ToLower(), out AudioClip waitClip, false);
                    if (waitClip != null)
                    {
                        float silenceThreshold = 0.01f;
                        int silenceSamples = 0;
                        int lastNonSilent = waitClip.samples - 1;

                        float[] sampleBuffer = new float[1024];
                        int offset = waitClip.samples - 1024;

                        while (offset >= 0)
                        {
                            waitClip.GetData(sampleBuffer, offset);
                            for (int i = sampleBuffer.Length - 1; i >= 0; i--)
                            {
                                if (Mathf.Abs(sampleBuffer[i]) >= silenceThreshold)
                                {
                                    lastNonSilent = offset + i;
                                    offset = -1;
                                    break;
                                }
                                else
                                {
                                    silenceSamples++;
                                }
                            }
                            offset -= sampleBuffer.Length;
                        }

                        float truncatedLength = (float)lastNonSilent / waitClip.frequency;
                        if (truncatedLength <= 0f || truncatedLength > waitClip.length)
                            truncatedLength = waitClip.length;

                        yield return new WaitForSeconds(truncatedLength);
                    }
                    else
                    {
                        yield return null;
                    }
                }
                else
                {
                    Debug.Log($"[BMAS] Played punctuation sound, waiting full length seconds.");
                    yield return new WaitForSeconds(soundEffects[word].length + 0.2f);
                }
            }
        }
    }
}
