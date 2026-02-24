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

using GPhys.Types.Audial.Utils;
using UnityEngine;

namespace GPhys.Types.Audial
{
    public class AudioEffectFader : MonoBehaviour
    {
        [SerializeField]
        private float _gain = 1f;

        public bool Mute;

        private LFO lfo = new LFO();

        public float Gain
        {
            get
            {
                return _gain;
            }
            set
            {
                _gain = Mathf.Clamp(value, 0f, 3f);
            }
        }

        private void OnAudioFilterRead(float[] data, int channels)
        {
            if (Mute)
            {
                for (int i = 0; i < data.Length; i++)
                {
                    data[i] = 0f;
                }
            }
            else
            {
                for (int j = 0; j < data.Length; j++)
                {
                    data[j] *= Gain;
                }
            }
        }
    }
}
