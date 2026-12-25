// GPhys - Gorilla Physics
// Basically Garry's Mod in Gorilla Tag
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

namespace GPhys.Types
{
    [RequireComponent(typeof(AudioSource))]
    public class NearFarSourceManager : MonoBehaviour
    {
        public AudioSource source;
        public float nearDistance = 2.0f;
        public float farDistance = 25.0f;
        public float farVolumeDistance = 45f; // past this you cant hear it at all

        private static AudioListener listener;
        private static float nextListenerSearch;
        private volatile float nearGain = 1f;
        private volatile float farGain;
        private volatile float leftGain = 0.707107f;
        private volatile float rightGain = 0.707107f;

        public bool flipPan = false; // flips the clips

        public void Start()
        {
            if (source == null) source = GetComponent<AudioSource>();
            source.spatialBlend = 0.0f;

            Update();
        }

        public void Update()
        {
            if (!listener || !listener.isActiveAndEnabled)
            {
                if (Time.unscaledTime >= nextListenerSearch)
                {
                    nextListenerSearch = Time.unscaledTime + 0.5f;
                    foreach (var candidate in FindObjectsByType<AudioListener>(FindObjectsSortMode.None))
                    {
                        if (!candidate.isActiveAndEnabled) continue;
                        listener = candidate;
                        break;
                    }
                }

                if (!listener || !listener.isActiveAndEnabled)
                {
                    nearGain = 1f;
                    farGain = 0f;
                    leftGain = rightGain = 0.707107f;
                    return;
                }
            }

            Transform ears = listener.transform;
            Vector3 offset = transform.position - ears.position;
            float distance = offset.magnitude;
            float blend = Mathf.InverseLerp(nearDistance, farDistance, distance);
            if (flipPan) blend = 1f - blend;
            float volume = Mathf.Clamp01(1f - distance / Mathf.Max(0.001f, farVolumeDistance));
            float pan = Mathf.Clamp01((Vector3.Dot(offset.normalized, ears.right) + 1f) * 0.5f);
            nearGain = volume * (1f - blend);
            farGain = volume * blend;
            leftGain = Mathf.Sqrt(1f - pan);
            rightGain = Mathf.Sqrt(pan);
        }

        public void OnAudioFilterRead(float[] data, int channels)
        {
            if (channels <= 0) return;
            float near = nearGain, far = farGain;
            float left = leftGain, right = rightGain;
            for (int i = 0; i < data.Length; i += channels)
            {
                float blend = data[i] * near + (channels > 1 ? data[i + 1] : data[i]) * far;
                if (channels >= 2)
                {
                    data[i] = blend * left;
                    data[i + 1] = blend * right;

                    for (int c = 2; c < channels; c++)
                    {
                        data[i + c] = 0f;
                    }
                }
                else
                {
                    data[i] = blend;
                }
            }
        }
    }
}
