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
using System.Text;
using UnityEngine;

namespace GPhys.Types
{
    // basically, left channel is the "near", and right channel is the "far".
    [RequireComponent(typeof(AudioSource))]
    public class NearFarSourceManager : MonoBehaviour
    {
        public AudioSource source;
        public float nearDistance = 1.0f;
        public float farDistance = 20.0f;
        public bool autoSetupSource = true;

        private float leftGain = 1.0f;
        private float rightGain = 0.0f;

        private void OnEnable()
        {
            if (source == null)
                source = GetComponent<AudioSource>();

            source.spatialBlend = 0.0f;

            if (autoSetupSource)
            {
                nearDistance = source.minDistance;
                farDistance = source.maxDistance;
            }
        }

        private void Update()
        {
            Transform listenerTransform = GetListenerTransform();
            if (listenerTransform == null) return;

            float dist = Vector3.Distance(transform.position, listenerTransform.position);
            float t = Mathf.Clamp01(Mathf.InverseLerp(nearDistance, farDistance, dist));

            leftGain = 1.0f - t;
            rightGain = t;
        }

        private void OnAudioFilterRead(float[] data, int channels)
        {
            for (int i = 0; i < data.Length; i += channels)
            {
                data[i] *= leftGain;

                if (channels > 1)
                {
                    data[i + 1] *= rightGain;
                }
            }
        }

        private Transform GetListenerTransform()
        {
            AudioListener listener = FindObjectOfType<AudioListener>();
            if (listener != null) return listener.transform;
            return Camera.main != null ? Camera.main.transform : null;
        }
    }
}