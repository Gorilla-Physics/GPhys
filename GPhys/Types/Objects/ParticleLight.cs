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
    public class ParticleLight : MonoBehaviour
    {
        public Color color = Color.white;
        public float intensity = 1f;
        public ParticleSystem particleSystem;

        public void Start()
        {
            if (particleSystem == null)
            {
                particleSystem = GetComponent<ParticleSystem>();
            }
        }

        public void SetColour(Color newColour)
        {
            color = newColour;
            var main = particleSystem.main;
            main.startColor = color;
            ResetSystem();
        }

        public void SetIntensity(float newIntensity)
        {
            intensity = newIntensity;
            var main = particleSystem.main;
            main.startColor = new Color(color.r * intensity, color.g * intensity, color.b * intensity, color.a);
            ResetSystem();
        }

        public void SetColourAndIntensity(Color newColour, float newIntensity)
        {
            color = newColour;
            intensity = newIntensity;
            var main = particleSystem.main;
            main.startColor = new Color(color.r * intensity, color.g * intensity, color.b * intensity, color.a);
            ResetSystem();
        }

        public void ResetSystem()
        {
            particleSystem.Clear();
            particleSystem.Play();
        }

        public void FlashColourThenFadeToColour(Color flashColour, Color fadeToColour, float flashDuration, float fadeDuration)
        {
            StartCoroutine(FlashAndFadeCoroutine(flashColour, fadeToColour, flashDuration, fadeDuration));
        }
        public System.Collections.IEnumerator FlashAndFadeCoroutine(Color flashColour, Color fadeToColour, float flashDuration, float fadeDuration)
        {
            var main = particleSystem.main;
            main.startColor = flashColour;
            ResetSystem();
            yield return new WaitForSeconds(flashDuration);
            float elapsedTime = 0f;
            while (elapsedTime < fadeDuration)
            {
                float t = elapsedTime / fadeDuration;
                Color currentColour = Color.Lerp(flashColour, fadeToColour, t);
                main.startColor = currentColour;
                elapsedTime += Time.deltaTime;
                yield return null;
            }
            main.startColor = fadeToColour;
        }
    }
}
