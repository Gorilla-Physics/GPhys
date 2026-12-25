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
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using Random = UnityEngine.Random;

namespace GPhys.Types
{
    public class FizzleManager : Singleton<FizzleManager>
    {
        public Material fizzleMaterial;

        public void FizzleObject(GameObject obj, float duration = 1.0f, bool electrical = false)
        {
            StartCoroutine(FizzleCoroutine(obj, duration, electrical));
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

        private static readonly HashSet<GameObject> fizzling = new HashSet<GameObject>();
        internal static bool IsFizzling(GameObject obj) => fizzling.Contains(obj);

        // hl2 does these per hitbox. a bone or a bit of the bounds is close enough.
        private static bool Spot(Renderer[] renderers, out Vector3 at, out float radiusHU)
        {
            at = default;
            radiusHU = 6f;
            var rend = renderers.Length > 0 ? renderers[Random.Range(0, renderers.Length)] : null;
            if (!rend || !rend.enabled) return false;
            if (rend is SkinnedMeshRenderer { bones: { Length: > 0 } bones })
            {
                var bone = bones[Random.Range(0, bones.Length)];
                if (!bone) return false;
                at = bone.position;
                return true;
            }
            var bounds = rend.bounds;
            at = bounds.center + Vector3.Scale(bounds.extents, new Vector3(Random.Range(-.6f, .6f), Random.Range(-.6f, .6f), Random.Range(-.6f, .6f)));
            radiusHU = Mathf.Clamp(bounds.extents.magnitude / HL2FXLibrary.HU * .3f, 2f, 16f);
            return true;
        }

        // FX_BuildTeslaHitbox. arcs from one part of a body to another.
        internal static void TeslaHitboxes(Renderer[] renderers, int beams)
        {
            if (!HL2FXLibrary.Ready || renderers == null) return;
            for (int i = 0; i < beams; i++)
                if (Spot(renderers, out var a, out _) && Spot(renderers, out var b, out _) && (a - b).sqrMagnitude > 1e-4f)
                    HL2FXLibrary.Instance.TeslaBeam("lgtning", a, b, Random.Range(.05f, .2f), Random.Range(2f, 6f), Random.Range(2f, 6f), Random.Range(16f, 32f), 12);
        }

        public IEnumerator FizzleCoroutine(GameObject obj, float duration, bool electrical = false)
        {
            if (obj == null) yield break;
            fizzling.RemoveWhere(gone => !gone);
            fizzling.Add(obj);

            // tell the log somethings about to go fizz
            Log.Info($"FizzleManager: Starting fizzle on {obj.name}");

            Renderer[] renderers = obj.GetComponentsInChildren<Renderer>();

            if (renderers.Length == 0)
            {
                Log.Warn($"FizzleManager: No renderers found on {obj.name}");
                yield break;
            }

            if (fizzleMaterial == null)
            {
                Log.Error("FizzleManager: fizzleMaterial is null!");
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

                    // every shader names its textures something different and none of them asked me
                    if (mat.HasProperty("_MainTex") && newMat.HasProperty("_MainTex"))
                        newMat.SetTexture("_MainTex", mat.GetTexture("_MainTex"));
                    else if (mat.HasProperty("_MainTex") && newMat.HasProperty("_Main_Texture"))
                        newMat.SetTexture("_Main_Texture", mat.GetTexture("_MainTex"));

                    if (mat.HasProperty("_BumpMap") && newMat.HasProperty("_BumpMap"))
                        newMat.SetTexture("_BumpMap", mat.GetTexture("_BumpMap"));
                    else if (mat.HasProperty("_BumpMap") && newMat.HasProperty("_Normal"))
                        newMat.SetTexture("_Normal", mat.GetTexture("_BumpMap"));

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

                    // start the clock
                    if (newMat.HasProperty("_time"))
                    {
                        newMat.SetFloat("_time", 0.75f);
                        Log.Info($"FizzleManager: Set initial _time to 0.75 on material {i}");
                    }
                    else
                    {
                        Log.Warn($"FizzleManager: fizzleMaterial doesn't have '_time' property!");
                    }

                    materials[i] = newMat;
                }

                // hand the materials back
                rend.materials = materials;
            }

            // and now the pretty part :D
            float elapsed = 0f;
            float startTime = 0.75f;
            float endTime = 1.02f;

            Log.Info($"FizzleManager: Starting time animation from {startTime} to {endTime} over {duration}s");

            float nextGlow = 0f, nextArcs = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                if (HL2FXLibrary.Ready && obj)
                {
                    float burnt = Mathf.Clamp01(elapsed / duration);
                    for (; nextGlow <= elapsed; nextGlow += .02f)
                        if (Spot(renderers, out var glow, out float radius))
                            HL2FXLibrary.Instance.DissolveGlow(glow, radius, Mathf.Clamp(burnt, .75f, 1f));
                    // only the supercharged gravity gun's kind throws lightning around. it gets busier as it goes.
                    if (electrical && elapsed >= nextArcs)
                    {
                        nextArcs = elapsed + Mathf.SmoothStep(.4f, .03f, burnt);
                        float yaw = Random.Range(0f, 360f);
                        for (int i = 0; i < 3; i++)
                            if (Spot(renderers, out var from, out _))
                                HL2FXLibrary.Instance.DissolveArc(from, yaw + i * 120f, i == 2, col => col.transform.IsChildOf(obj.transform));
                    }
                }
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

            Log.Info($"FizzleManager: Fizzle complete, destroying {obj.name}");
            Destroy(obj);
        }
    }
}
