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
    public class AudioEffectRingModulator : MonoBehaviour
    {
        private float output;

        private float sampleRate;

        public LFO carrierLFO;

        [SerializeField]
        private float _carrierFrequency = 400f;

        [SerializeField]
        private float _dryWet = 0.75f;

        public float CarrierFrequency
        {
            get
            {
                return _carrierFrequency;
            }
            set
            {
                _carrierFrequency = Mathf.Clamp(value, 20f, 5000f);
                carrierLFO.SetRate(1f / _carrierFrequency);
            }
        }

        public float DryWet
        {
            get
            {
                return _dryWet;
            }
            set
            {
                _dryWet = Mathf.Clamp(value, 0f, 1f);
            }
        }

        private void OnEnable()
        {
            sampleRate = (Settings.SampleRate = AudioSettings.outputSampleRate);
            ResetUtils();
        }

        private void ResetUtils()
        {
            carrierLFO = new LFO(1f / CarrierFrequency);
        }

        private void OnAudioFilterRead(float[] data, int channels)
        {
            for (int i = 0; i < data.Length; i += channels)
            {
                for (int j = 0; j < channels; j++)
                {
                    float num = data[i + j];
                    float num2 = num * carrierLFO.GetValue();
                    data[i + j] = num * (1f - DryWet) + num2 * DryWet;
                }
                carrierLFO.MoveIndex();
            }
        }
    }
}
