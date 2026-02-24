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

namespace GPhys.Types.Objects
{
    public class TalkMonster : MonoBehaviour
    {
        public Transform jawBone;
        public float maxRotation = 20f;
        public float threshold = 0.01f;
        public float volumeScale = 15f;
        public float openScale = 30f;
        public AudioSource audioSource;

        private readonly float[] samples = new float[1024];
        private Quaternion initialRotation;

        public void Init()
        {
            if (jawBone == null)
            {
                Debug.LogError("[TalkMonster] jawBone is not assigned.");
                enabled = false;
                return;
            }

            if (audioSource == null)
            {
                Debug.LogError("[TalkMonster] audioSource is not assigned.");
                enabled = false;
                return;
            }

            initialRotation = jawBone.localRotation;
            Debug.Log("[TalkMonster] Initial jawBone rotation stored.");
        }

        private float GetRMSVolume(float[] data)
        {
            float sum = 0f;
            for (int i = 0; i < data.Length; i++)
                sum += data[i] * data[i];

            return Mathf.Sqrt(sum / data.Length);
        }

        private void Update()
        {
            if (!audioSource.isPlaying) { if (jawBone.localRotation != initialRotation) { jawBone.localRotation = initialRotation; } return; }
            ;

            audioSource.GetOutputData(samples, 0);
            float peak = GetRMSVolume(samples) * volumeScale;

            float openAmount = (peak > threshold) ? Mathf.Clamp01((peak - threshold) * openScale) : 0f;
            float angle = openAmount * maxRotation;

            jawBone.localRotation = initialRotation * Quaternion.Euler(0f, 0f, -angle);
        }
    }
}
