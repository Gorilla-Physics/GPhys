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
using System.Collections.Generic;
using UnityEngine.InputSystem;

namespace GPhys.Types.Shake
{
    public class ScreenShakeController : Singleton<ScreenShakeController>
    {
        private float shakeMagnitude = 0.1f;
        private float shakeFrequency = 20f;
        private bool shakeOnSpace = true;

        private float shakeVal;
        private float shakeCumulation;

        public static float currentShake;

        private class ShakeEvent
        {
            public float magnitude;
            public float length;
            public float exponent;
            private float time;

            public bool Finished => time >= length;
            public float CurrentStrength => magnitude * Mathf.Pow(Mathf.Clamp01(1 - time / length), exponent);

            public ShakeEvent(float mag, float len, float exp = 2)
            {
                magnitude = mag;
                length = len;
                exponent = exp;
                time = 0f;
            }

            public void Update(float deltaTime)
            {
                time += deltaTime;
            }
        }

        private List<ShakeEvent> activeShakes = new List<ShakeEvent>();

        private void Update()
        {
            if(Keyboard.current.spaceKey.wasPressedThisFrame && shakeOnSpace)
            {
                TriggerShake(1f, 0.5f, 2f);
            }

            shakeCumulation = 0f;
            for (int i = activeShakes.Count - 1; i >= 0; i--)
            {
                activeShakes[i].Update(Time.deltaTime);
                shakeCumulation += activeShakes[i].CurrentStrength;
                if (activeShakes[i].Finished)
                    activeShakes.RemoveAt(i);
            }

            if (shakeCumulation > 0f)
            {
                shakeVal = Mathf.PerlinNoise(Time.time * shakeFrequency, 10.234896f) * shakeCumulation * shakeMagnitude;
            }
            else
            {
                shakeVal = 0f;
            }

            currentShake = shakeVal;
        }

        public void TriggerShake(float magnitude, float duration = 0.5f, float exponent = 2f)
        {
            activeShakes.Add(new ShakeEvent(Mathf.Clamp01(magnitude), duration, exponent));
        }

        public void TriggerShakeNormalized(float normalized, float duration = 0.5f, float exponent = 2f)
        {
            TriggerShake(Mathf.Clamp01(normalized), duration, exponent);
        }

        public float GetCurrentShakeValue()
        {
            return shakeVal;
        }
    }
}
