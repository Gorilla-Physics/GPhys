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
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace GPhys.Types
{
    public class FizzleManager : Singleton<FizzleManager>
    {
        public Material fizzleMaterial;

        public void FizzleObject(GameObject obj, float duration = 1.0f)
        {
            StartCoroutine(FizzleCoroutine(obj, duration));
        }
        public void FizzleObject(Transform obj, float duration = 1.0f)
        {
            StartCoroutine(FizzleCoroutine(obj.gameObject, duration));
        }
        public void FizzleObject(MonoBehaviour obj, float duration = 1.0f)
        {
            StartCoroutine(FizzleCoroutine(obj.gameObject, duration));
        }
        public void FizzleObject(Collider obj, float duration = 1.0f)
        {
            StartCoroutine(FizzleCoroutine(obj.gameObject, duration));
        }

        public IEnumerator FizzleCoroutine(GameObject obj, float duration)
        {
            if (obj == null) yield break;

            // Add debug logging
            Debug.Log($"FizzleManager: Starting fizzle on {obj.name}");

            Renderer[] renderers = obj.GetComponentsInChildren<Renderer>();

            if (renderers.Length == 0)
            {
                Debug.LogWarning($"FizzleManager: No renderers found on {obj.name}");
                yield break;
            }

            if (fizzleMaterial == null)
            {
                Debug.LogError("FizzleManager: fizzleMaterial is null!");
                yield break;
            }

            foreach (Renderer rend in renderers)
            {
                if (rend == null) continue;

                Material[] materials = rend.materials;
                for (int i = 0; i < materials.Length; i++)
                {
                    Material mat = materials[i];
                    if (mat == null) continue;

                    Material newMat = new Material(fizzleMaterial);

                    // Fix property name mapping - use consistent names
                    if (mat.HasProperty("_MainTex") && newMat.HasProperty("_MainTex"))
                        newMat.SetTexture("_MainTex", mat.GetTexture("_MainTex"));
                    else if (mat.HasProperty("_MainTex") && newMat.HasProperty("_Main_Texture"))
                        newMat.SetTexture("_Main_Texture", mat.GetTexture("_MainTex"));

                    if (mat.HasProperty("_BumpMap") && newMat.HasProperty("_BumpMap"))
                        newMat.SetTexture("_BumpMap", mat.GetTexture("_BumpMap"));
                    else if (mat.HasProperty("_BumpMap") && newMat.HasProperty("_Normal"))
                        newMat.SetTexture("_Normal", mat.GetTexture("_BumpMap"));

                    // Handle metallic/smoothness properties
                    if (mat.HasProperty("_MetallicGlossMap"))
                    {
                        if (newMat.HasProperty("_MetallicGlossMap"))
                            newMat.SetTexture("_MetallicGlossMap", mat.GetTexture("_MetallicGlossMap"));
                        else if (newMat.HasProperty("_smoothness"))
                            newMat.SetTexture("_smoothness", mat.GetTexture("_MetallicGlossMap"));

                        if (newMat.HasProperty("_Metallic"))
                            newMat.SetFloat("_Metallic", 1f);
                        else if (newMat.HasProperty("_metallic"))
                            newMat.SetFloat("_metallic", 1f);
                    }
                    else
                    {
                        if (mat.HasProperty("_Glossiness"))
                        {
                            if (newMat.HasProperty("_Glossiness"))
                                newMat.SetFloat("_Glossiness", mat.GetFloat("_Glossiness"));
                            else if (newMat.HasProperty("_smoothness"))
                                newMat.SetFloat("_smoothness", mat.GetFloat("_Glossiness"));
                        }

                        if (mat.HasProperty("_Metallic"))
                        {
                            if (newMat.HasProperty("_Metallic"))
                                newMat.SetFloat("_Metallic", mat.GetFloat("_Metallic"));
                            else if (newMat.HasProperty("_metallic"))
                                newMat.SetFloat("_metallic", mat.GetFloat("_Metallic"));
                        }
                    }

                    // Set initial time value
                    if (newMat.HasProperty("_time"))
                    {
                        newMat.SetFloat("_time", 0.75f);
                        Debug.Log($"FizzleManager: Set initial _time to 0.75 on material {i}");
                    }
                    else
                    {
                        Debug.LogWarning($"FizzleManager: fizzleMaterial doesn't have '_time' property!");
                    }

                    materials[i] = newMat;
                }

                // Apply the modified materials array back to the renderer
                rend.materials = materials;
            }

            // Animate the fizzle effect
            float elapsed = 0f;
            float startTime = 0.75f;
            float endTime = 1.02f;

            Debug.Log($"FizzleManager: Starting time animation from {startTime} to {endTime} over {duration}s");

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Lerp(startTime, endTime, elapsed / duration);

                for (int i = 0; i < renderers.Length; i++)
                {
                    if (renderers[i] == null) continue;

                    Material[] materials = renderers[i].materials;
                    for (int j = 0; j < materials.Length; j++)
                    {
                        if (materials[j] != null && materials[j].HasProperty("_time"))
                        {
                            materials[j].SetFloat("_time", t);
                        }
                    }
                }
                yield return null;
            }

            Debug.Log($"FizzleManager: Fizzle complete, destroying {obj.name}");
            Destroy(obj);
        }
    }
}
