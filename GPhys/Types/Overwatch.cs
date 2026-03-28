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
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace GPhys.Types
{
    public class Overwatch : Singleton<Overwatch>
    {
        public Dictionary<string, AudioClip> soundEffects { get; private set; }
        public AudioSource soundPlayer;

        protected override void Awake()
        {
            soundEffects = new Dictionary<string, AudioClip>();
            soundPlayer = gameObject.AddComponent<AudioSource>();
            base.Awake();
        }

        public void PlaySound(string name, float pitch = 1f, bool showCaption = false)
        {
            if (soundEffects.TryGetValue(name, out AudioClip clip))
            {
                soundPlayer.pitch = pitch;
                soundPlayer.clip = clip;
                soundPlayer.Play();
                if (showCaption)
                {
                    VRGUI.Instance.ShowCaptionsText(name, Color.white, clip.length);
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
            VRGUI.Instance.ShowCaptionsText(clip.name, Color.white, clip.length);
        }

        public void PlaySound(AudioClip clip, float pitch = 1f)
        {
            soundPlayer.pitch = pitch;
            soundPlayer.PlayOneShot(clip);
            VRGUI.Instance.ShowCaptionsText(clip.name, Color.white, clip.length);
        }
    }
}
