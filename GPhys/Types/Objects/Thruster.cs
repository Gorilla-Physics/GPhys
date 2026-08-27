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

using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

namespace GPhys.Types.Objects
{
    public class Thruster : MonoBehaviour
    {
        public float thrusterSpeed = 10f;
        public float currentThrusterSpeed = 0f;
        public Rigidbody rootRigidbody; // we set this somewhere else >:3 

        public AudioSource thrusterAudioSource; // same here >;3 (im really horny rn)

        public void Update()
        {
            Vector2 input = XRSettings.isDeviceActive ? ControllerInputPoller.instance.rightControllerPrimary2DAxis : Keyboard.current.wKey.isPressed ? new Vector2(0f, 1f) : Keyboard.current.sKey.isPressed ? new Vector2(0f, -1f) : Vector2.zero;
            float upForce = input.y * thrusterSpeed;

            thrusterAudioSource.volume = Mathf.Clamp01(Mathf.Abs(upForce) / thrusterSpeed);

            currentThrusterSpeed = Mathf.Lerp(currentThrusterSpeed, upForce, Time.deltaTime * 5f);
            rootRigidbody.AddForce(-transform.forward * currentThrusterSpeed * rootRigidbody.mass, ForceMode.Acceleration);
        }
    }
}
