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

using System.Collections.Generic;
using UnityEngine;

namespace GPhys.Types
{
    [RequireComponent(typeof(AudioSource))]
    public class NearFarSourceManager : MonoBehaviour
    {
        public AudioSource source;
        public float nearDistance = 2.0f;
        public float farDistance = 25.0f;
        public float farVolumeDistance = 45f; // distance at which the volume is reduced to 0

        private Transform listenerTransform;
        private float currentDistance = 0f;
        private float panLeftToRight = 0f; 

        public bool flipPan = false; // flips the clips

        public void Start()
        {
            if (source == null) source = GetComponent<AudioSource>();
            source.spatialBlend = 0.0f;

            AudioListener listener = FindFirstObjectByType<AudioListener>();
            if (listener != null) listenerTransform = listener.transform;
        }

        public void Update()
        {
            if (listenerTransform == null) return;

            Vector3 toListener = listenerTransform.position - transform.position;
            currentDistance = toListener.magnitude;

            Vector3 directionToSource = -toListener.normalized;
            panLeftToRight = Vector3.Dot(directionToSource, listenerTransform.right);
        }

        public void OnAudioFilterRead(float[] data, int channels)
        {
            float distLerp = Mathf.InverseLerp(nearDistance, farDistance, currentDistance);
            float volAtten = Mathf.Clamp01(1.0f - (currentDistance / farVolumeDistance));
            float pan = (panLeftToRight + 1.0f) * 0.5f;
            float left = Mathf.Sqrt(1.0f - pan);
            float right = Mathf.Sqrt(pan);

            for (int i = 0; i < data.Length; i += channels)
            {
                float near = data[i];
                float far = (channels > 1) ? data[i + 1] : data[i];
                float blend = flipPan ? Mathf.Lerp(far, near, distLerp) : Mathf.Lerp(near, far, distLerp);
                blend *= volAtten;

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
