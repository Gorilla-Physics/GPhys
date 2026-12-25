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
using UnityEngine.InputSystem;

namespace GPhys.Types.Objects
{
    public class Thruster : MonoBehaviour
    {
        public float thrusterSpeed = 10f;
        public float currentThrusterSpeed = 0f;
        public Rigidbody rootRigidbody;
        public AudioSource thrusterAudioSource;

        private static float Throttle()
        {
            if (!HEVSuit.IsDesktop) return ControllerInputPoller.instance ? ControllerInputPoller.instance.rightControllerPrimary2DAxis.y : 0f;
            var keyboard = Keyboard.current;
            return keyboard == null ? 0f : (keyboard.wKey.isPressed ? 1f : 0f) - (keyboard.sKey.isPressed ? 1f : 0f);
        }

        public void Update()
        {
            float throttle = Throttle();
            if (!rootRigidbody || rootRigidbody.isKinematic) throttle = 0f;
            currentThrusterSpeed = Mathf.Lerp(currentThrusterSpeed, throttle * thrusterSpeed, Time.deltaTime * 5f);
            if (rootRigidbody && !rootRigidbody.isKinematic)
                rootRigidbody.AddForce(-transform.forward * currentThrusterSpeed * rootRigidbody.mass, ForceMode.Acceleration);
            float volume = Mathf.Clamp01(Mathf.Abs(throttle));
            if (!thrusterAudioSource) return;
            thrusterAudioSource.volume = volume;
            if (volume > .01f && thrusterAudioSource.resource && !thrusterAudioSource.isPlaying) thrusterAudioSource.Play();
        }
    }
}
