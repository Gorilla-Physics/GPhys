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

using GPhys.Types.PSVR2;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text;
using UnityEngine;
using Vector3 = UnityEngine.Vector3;

namespace GPhys.Types
{
    public static class VibrationManager
    {
        public static void Vibrate(float duration, float frequency, float amplitude, bool isLeftHand) => GorillaTagger.Instance.StartVibration(isLeftHand, amplitude, duration);

        public static System.Collections.IEnumerator RiseVibration(float duration, float frequency, float maxAmplitude, bool isLeftHand)
        {
            float elapsed = 0f;
            float step = 0.05f;
            while (elapsed < duration)
            {
                float currentAmplitude = (elapsed / duration) * maxAmplitude;
                Vibrate(step, frequency, currentAmplitude, isLeftHand);
                yield return new UnityEngine.WaitForSeconds(step);
                elapsed += step;
            }
        }

        public static void GunshotVibration(bool isLeftHand) => Vibrate(0.1f, 1f, 0.5f, isLeftHand);

        public static void RocketLaunchVibration(bool isLeftHand) => GorillaTagger.Instance.StartCoroutine(RiseVibration(0.5f, 1f, 1f, isLeftHand));

        public static void ExplosionVibration(UnityEngine.Vector3 positon, float force)
        {
            // due to the force being potentially very high due to physics, we need to reduce it to a manageable level
            float reducedForce = MathF.Min(force / 100f, 1f);
            float maxDistance = 20f; // maximum distance for vibration effect
            var playerPosition = GorillaTagger.Instance.transform.position;
            float distance = UnityEngine.Vector3.Distance(new UnityEngine.Vector3(positon.x, positon.y, positon.z), new Vector3(playerPosition.x, playerPosition.y, playerPosition.z));
            if (distance > maxDistance) return; // too far away to feel the explosion
            float distanceFactor = 1f - (distance / maxDistance); // closer means stronger vibration
            float amplitude = reducedForce * distanceFactor; // scale amplitude based on distance
            float duration = 0.3f + (reducedForce * 0.7f); // duration between 0.3s to 1s based on force
            Vibrate(duration, 1f, amplitude, true);
            Vibrate(duration, 1f, amplitude, false);
        }

        /// <summary>
        /// yeowch that hurt man
        /// </summary>
        /// <param name="damage"></param>
        public static void DamageVibration(float damage)
        {
            float clampedDamage = MathF.Min(damage, 100f); // clamp damage to a maximum of 100
            float amplitude = clampedDamage / 100f; // scale amplitude between 0 and 1
            float duration = 0.1f + (clampedDamage / 100f) * 0.4f; // duration between 0.1s to 0.5s based on damage
            Vibrate(duration, 1f, amplitude, true);
            Vibrate(duration, 1f, amplitude, false);
        }
    }
}
