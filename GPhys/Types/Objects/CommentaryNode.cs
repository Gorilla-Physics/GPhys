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

namespace GPhys.Types.Objects
{
    public class CommentaryNode : MonoBehaviour
    {
        public string commentaryText;
        public AudioClip commentaryAudio;
        private AudioSource audioSource;
        public Animator animator;
        public Renderer nodeRenderer;
        public Material highlightMaterial;
        public Material nonHighlightMaterial;

        private void Start()
        {
            audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
            {
                Debug.LogWarning("CommentaryNode requires an AudioSource component.");
            }
            nodeRenderer = GetComponentInChildren<Renderer>();
            animator = GetComponentInChildren<Animator>();
            commentaryText = commentaryAudio.name;
            audioSource.volume = getAudioMultiplier();
            //  commentaryAudio = commentaryAudio != null ? commentaryAudio : audioSource.clip;
        }

        public float getAudioMultiplier()
        {
            if (commentaryAudio != null)
            {
                float averageVolume = 0f;
                float[] samples = new float[commentaryAudio.samples * commentaryAudio.channels];
                commentaryAudio.GetData(samples, 0);
                foreach (float sample in samples)
                {
                    averageVolume += Mathf.Abs(sample);
                }
                averageVolume /= samples.Length;
                return Mathf.Clamp(averageVolume * 10f, 0.5f, 6f); 
            }
            return 1f;
        }

        public void PlayCommentary()
        {
            if(nodeRenderer != null)
            {
                nodeRenderer.material = highlightMaterial;
                if (animator != null)
                {
                    animator.SetBool("isPlaying", true);
                }
            }
            if (audioSource != null && commentaryAudio != null)
            {
                VRGUI.Instance.ShowCaptionsText(commentaryText, Color.white, commentaryAudio.length, true);
                audioSource.clip = commentaryAudio;
                audioSource.Play();
            }
            else
            {
                Debug.LogWarning("No audio source or commentary audio assigned to CommentaryNode.");
            }
        }

        public void StopCommentary()
        {
            if (nodeRenderer != null)
            {
                nodeRenderer.material = nonHighlightMaterial;
                if (animator != null)
                {
                    animator.SetBool("isPlaying", false);
                }
            }
            if (audioSource != null)
            {
                audioSource.Stop();
            }
        }

        public void Update()
        {
            if(Vector3.Distance(transform.position, Camera.main.transform.position) < 4f)
            {
                if (!audioSource.isPlaying)
                {
                    if(ControllerInputPoller.instance.leftControllerPrimaryButton || ControllerInputPoller.instance.rightControllerPrimaryButton)
                        PlayCommentary();
                }
            }
        }
    }
}
