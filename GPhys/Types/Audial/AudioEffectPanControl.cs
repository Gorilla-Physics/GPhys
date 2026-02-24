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

using UnityEngine;

namespace GPhys.Types.Audial
{
    public class AudioEffectPanControl : MonoBehaviour
    {
        [SerializeField]
        [Range(-1f, 1f)]
        private float _panAmount;

        public float PanAmount
        {
            get
            {
                return _panAmount;
            }
            set
            {
                _panAmount = Mathf.Clamp(value, -1f, 1f);
            }
        }

        private void OnAudioFilterRead(float[] data, int channels)
        {
            if (channels != 2)
            {
                return;
            }
            for (int i = 0; i < data.Length; i += channels)
            {
                if (Mathf.Sign(PanAmount) > 0f)
                {
                    data[i] = (1f - Mathf.Abs(PanAmount)) * data[i];
                }
                else
                {
                    data[i + 1] = (1f - Mathf.Abs(PanAmount)) * data[i + 1];
                }
            }
        }
    }
}
