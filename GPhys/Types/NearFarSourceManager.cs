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

using System.Collections.Generic;
using UnityEngine;

namespace GPhys.Types
{
    [RequireComponent(typeof(AudioSource))]
    public class NearFarSourceManager : MonoBehaviour
    {
        public AudioSource source;
        public float nearDistance = 1.0f;
        public float farDistance = 20.0f;
        public bool autoSetupSource = true;
        public float gainSmoothTime = 0.1f;

        private volatile float _leftGain = 1.0f;
        private volatile float _rightGain = 0.0f;

        private float _leftVel = 0f;
        private float _rightVel = 0f;

        private Transform _listenerTransform;

        private readonly List<GameObject> _oneShotChildren = new();

        private void Awake()
        {
            if (source == null)
                source = GetComponent<AudioSource>();

            if (autoSetupSource)
                ConfigureSource(source);

            AudioListener listener = FindObjectOfType<AudioListener>();
            _listenerTransform = listener != null ? listener.transform
                                                  : Camera.main != null ? Camera.main.transform
                                                  : null;
        }

        private void Update()
        {
            if (_listenerTransform == null)
            {
                AudioListener listener = FindObjectOfType<AudioListener>();
                if (listener != null) _listenerTransform = listener.transform;
                return;
            }

            float dist = Vector3.Distance(transform.position, _listenerTransform.position);
            ComputeTargetGains(dist, out float targetLeft, out float targetRight);

            _leftGain = Mathf.SmoothDamp(_leftGain, targetLeft, ref _leftVel, gainSmoothTime);
            _rightGain = Mathf.SmoothDamp(_rightGain, targetRight, ref _rightVel, gainSmoothTime);
        }

        private void OnDestroy()
        {
            foreach (GameObject go in _oneShotChildren)
            {
                if (go != null)
                    Destroy(go);
            }
            _oneShotChildren.Clear();
        }

        private void OnAudioFilterRead(float[] data, int channels)
        {
            if (channels < 2)
            {
                float g = _leftGain;
                for (int i = 0; i < data.Length; i++)
                    data[i] *= g;
                return;
            }

            float lg = _leftGain;
            float rg = _rightGain;

            for (int i = 0; i < data.Length; i += channels)
            {
                data[i] *= lg;     
                data[i + 1] *= rg;    

            }
        }

        public void PlayOneShot(AudioClip clip, float volumeScale = 1.0f)
        {
            if (clip == null) return;

            GameObject child = new GameObject($"[NearFar OneShot] {clip.name}");
            child.transform.SetParent(transform, worldPositionStays: false);

            AudioSource childSource = child.AddComponent<AudioSource>();
            ConfigureSource(childSource);
            CopySourceSettings(source, childSource);
            childSource.clip = clip;
            childSource.volume = source.volume * volumeScale;

            NearFarSourceManager childManager = child.AddComponent<NearFarSourceManager>();
            childManager.source = childSource;
            childManager.nearDistance = nearDistance;
            childManager.farDistance = farDistance;
            childManager.gainSmoothTime = gainSmoothTime;
            childManager.autoSetupSource = false;    

            if (_listenerTransform != null)
            {
                float dist = Vector3.Distance(transform.position, _listenerTransform.position);
                ComputeTargetGains(dist, out float tl, out float tr);
                childManager._leftGain = tl;
                childManager._rightGain = tr;
            }

            childSource.Play();

            _oneShotChildren.Add(child);
            StartCoroutine(DestroyAfterPlayback(child, clip.length / Mathf.Max(childSource.pitch, 0.001f)));
        }

        public void SnapGains(float leftGain, float rightGain)
        {
            _leftGain = leftGain;
            _rightGain = rightGain;
            _leftVel = 0f;
            _rightVel = 0f;
        }

        private static void ConfigureSource(AudioSource src)
        {
            src.bypassEffects = false;   
            src.bypassListenerEffects = false;
            src.bypassReverbZones = false;
        }

        private static void CopySourceSettings(AudioSource from, AudioSource to)
        {
            to.outputAudioMixerGroup = from.outputAudioMixerGroup;
            to.spatialBlend = from.spatialBlend;
            to.spatialize = from.spatialize;
            to.spatializePostEffects = from.spatializePostEffects;
            to.rolloffMode = from.rolloffMode;
            to.minDistance = from.minDistance;
            to.maxDistance = from.maxDistance;
            to.spread = from.spread;
            to.dopplerLevel = from.dopplerLevel;
            to.pitch = from.pitch;
            to.loop = false;    
            to.priority = from.priority;
            to.reverbZoneMix = from.reverbZoneMix;
        }

        private void ComputeTargetGains(float distance, out float leftGain, out float rightGain)
        {
            float range = farDistance - nearDistance;

            if (range <= 0f)
            {
                leftGain = 1f;
                rightGain = 0f;
                return;
            }

            float t = Mathf.Clamp01((distance - nearDistance) / range);

            leftGain = 1f - t;   
            rightGain = t;         
        }

        private System.Collections.IEnumerator DestroyAfterPlayback(GameObject child, float duration)
        {
            yield return new WaitForSeconds(duration + 0.05f);      

            if (child != null)
            {
                _oneShotChildren.Remove(child);
                Destroy(child);
            }
        }

#if UNITY_EDITOR
        // ── Editor gizmos ──────────────────────────────────────────────────────────

        private void OnDrawGizmosSelected()
        {
            // Near sphere — green
            Gizmos.color = new Color(0.2f, 1f, 0.2f, 0.25f);
            Gizmos.DrawSphere(transform.position, nearDistance);
            Gizmos.color = new Color(0.2f, 1f, 0.2f, 0.8f);
            Gizmos.DrawWireSphere(transform.position, nearDistance);

            // Far sphere — red
            Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.12f);
            Gizmos.DrawSphere(transform.position, farDistance);
            Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.8f);
            Gizmos.DrawWireSphere(transform.position, farDistance);

            // Crossfade zone label
            UnityEditor.Handles.Label(
                transform.position + Vector3.up * (nearDistance + 0.2f),
                $"Near: {nearDistance:F1}m  Far: {farDistance:F1}m\n" +
                $"L(near)={_leftGain:F2}  R(far)={_rightGain:F2}"
            );
        }
#endif
    }
}