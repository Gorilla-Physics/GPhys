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

using GorillaLocomotion;
using GPhys.Types.HEVModules;
using HarmonyLib;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.XR;
using Random = UnityEngine.Random;

namespace GPhys.Types
{
    public class GlobalEffects 
    {
        public static class MapEffects
        {
            public static void SetTime(double time)
            {
                var instance = BetterDayNightManager.instance;

                Traverse.Create(instance).Field("currentTime").SetValue(time);
                instance.currentSetting = TimeSettings.Static;
            }
        }

        [DisallowMultipleComponent]
        public class AudioEffects : Singleton<AudioEffects>
        {
            public enum EffectType
            { EarRing }

            private AudioSource source;
            private Dictionary<EffectType, AudioClip> generatedClips;
            private readonly List<AudioSource> affectedSources = new List<AudioSource>(16);
            private readonly List<AudioLowPassFilter> cachedFilters = new List<AudioLowPassFilter>(16);
            private readonly List<float> originalVolumes = new List<float>(16);

            private bool mufflingActive = false;

            private const float TWO_PI = 2f * Mathf.PI;

            public void Init()
            {
                DontDestroyOnLoad(gameObject);

                source = gameObject.AddComponent<AudioSource>();
                source.spatialBlend = 0f;
                source.loop = false;
                source.playOnAwake = false;

                generatedClips = new Dictionary<EffectType, AudioClip>(1);
                generatedClips[EffectType.EarRing] = GenerateEarRingClip(8000f, 3f, 0.2f, 1.5f, 0.8f);
            }

            public void PlayEffect(EffectType type)
            {
                if (!generatedClips.TryGetValue(type, out AudioClip clip))
                    return;

                source.Stop();
                source.clip = clip;
                source.Play();

                if (type == EffectType.EarRing)
                    StartCoroutine(ApplyMuffling(clip.length));
            }

            private System.Collections.IEnumerator ApplyMuffling(float duration)
            {
                if (mufflingActive) yield break;
                mufflingActive = true;

                affectedSources.Clear();
                cachedFilters.Clear();
                originalVolumes.Clear();

                AudioSource[] allSources = FindObjectsOfType<AudioSource>();
                int sourceCount = allSources.Length;

                for (int i = 0; i < sourceCount; i++)
                {
                    var s = allSources[i];
                    if (s == source) continue;

                    affectedSources.Add(s);
                    originalVolumes.Add(s.volume);

                    var filter = s.GetComponent<AudioLowPassFilter>();
                    if (filter == null)
                        filter = s.gameObject.AddComponent<AudioLowPassFilter>();

                    cachedFilters.Add(filter);
                    filter.cutoffFrequency = 800f;
                    s.volume *= 0.5f;
                }

                yield return new WaitForSeconds(duration);

                int affectedCount = affectedSources.Count;
                for (int i = 0; i < affectedCount; i++)
                {
                    var s = affectedSources[i];
                    var filter = cachedFilters[i];

                    if (filter != null)
                        Destroy(filter);

                    if (s != null)
                        s.volume = originalVolumes[i];
                }

                mufflingActive = false;
            }

            private AudioClip GenerateEarRingClip(
                float baseFreq = 3000f,
                float duration = 3.0f,
                float fadeIn = 0.1f,
                float fadeOut = 1.5f,
                float maxVolume = 0.8f,
                float lfoRate = 0.25f,
                float lfoAmp = 0.2f
            )
            {
                const int sampleRate = 44100;
                int sampleCount = Mathf.RoundToInt(sampleRate * duration);
                float[] data = new float[sampleCount];

                float invSampleRate = 1f / sampleRate;
                float baseFreqTwoPi = TWO_PI * baseFreq;
                float lfoRateTwoPi = TWO_PI * lfoRate;
                float invFadeIn = 1f / fadeIn;
                float invFadeOut = 1f / fadeOut;
                float fadeOutStart = duration - fadeOut;

                for (int i = 0; i < sampleCount; i++)
                {
                    float t = i * invSampleRate;

                    float env = 1f;
                    if (t < fadeIn)
                        env = t * invFadeIn;
                    else if (t > fadeOutStart)
                        env = (duration - t) * invFadeOut;

                    float lfo = 1f + lfoAmp * Mathf.Sin(lfoRateTwoPi * t);
                    float sample = Mathf.Sin(baseFreqTwoPi * t);
                    data[i] = sample * maxVolume * env * lfo;
                }

                AudioClip clip = AudioClip.Create("EarRing", sampleCount, 1, sampleRate, false);
                clip.SetData(data, 0);
                return clip;
            }
        }
        public class ScreenEffects : Singleton<ScreenEffects>
        {
            public bool isFollowingObject = false;
            public GameObject objectToFollow = null;
            public Quaternion rotationLast;
            public bool smoothPlayer = false;

            private float smoothTime = 0.35f;
            private float rotSmooth = 0.35f;
            private Vector3 vel = Vector3.zero;
            private float rotVel = 0f;
            public bool foreverFollowing = false;

            public void FollowObject(GameObject obj, bool smooth = false)
            {
                isFollowingObject = true;
                objectToFollow = obj;
                rotationLast = GTPlayer.Instance.turnParent.transform.rotation;
                smoothPlayer = smooth;

                if (smoothPlayer)
                {
                    StopAllCoroutines();
                    StartCoroutine(SmoothFollowIn());
                }
            }

            public void StopFollowingObject(bool smoothOut = false)
            {
                if (smoothOut && smoothPlayer)
                {
                    StopAllCoroutines();
                    StartCoroutine(SmoothFollowOut());
                }
                else
                {
                    isFollowingObject = false;
                    objectToFollow = null;
                    // keep the left and right of the rotation, but no up and down or anything else
                    GTPlayer.Instance.turnParent.transform.rotation = Quaternion.Euler(0f, GTPlayer.Instance.turnParent.transform.rotation.eulerAngles.y, 0f);
                }
            }

            public void RestartFollowing(bool setAsForever)
            {
                // used for a rigidbody that makes the player look funky without smoothing
                isFollowingObject = true;
                smoothPlayer = true;
                foreverFollowing = setAsForever;
                StartCoroutine(SmoothFollowIn());
            }

            private IEnumerator SmoothFollowIn()
            {
                Vector3 startPos = GTPlayer.Instance.transform.position;
                Quaternion startRot = GTPlayer.Instance.turnParent.transform.rotation;

                while (objectToFollow != null)
                {
                    Vector3 headOffset = Camera.main.transform.position - GTPlayer.Instance.transform.position;
                    Vector3 targetPos = objectToFollow.transform.position - headOffset;

                    GTPlayer.Instance.transform.position =
                        Vector3.SmoothDamp(
                            GTPlayer.Instance.transform.position,
                            targetPos,
                            ref vel,
                            smoothTime
                        );

                    GTPlayer.Instance.turnParent.transform.rotation =
                        SmoothDampRotation(
                            GTPlayer.Instance.turnParent.transform.rotation,
                            objectToFollow.transform.rotation,
                            ref rotVel,
                            rotSmooth
                        );

                    if (!foreverFollowing)
                    {
                        GTHealth.Instance.DoLaunch(Vector3.zero);
                        if (Vector3.Distance(GTPlayer.Instance.transform.position, targetPos) < 0.05f)
                        {
                            GTPlayer.Instance.transform.position = targetPos;
                            GTPlayer.Instance.turnParent.transform.rotation = objectToFollow.transform.rotation;
                            Debug.Log("Finished smoothing follow in.");
                            smoothPlayer = false;
                            break;
                        }
                    }

                    yield return null;
                }

                smoothPlayer = false;
                Debug.Log("Exiting SmoothFollowIn coroutine.");
            }

            public void TakeScreenshot(string path, bool flashScreen = false, bool withGUI = true) => StartCoroutine(CaptureScreenshot(path, flashScreen, withGUI));
            private IEnumerator CaptureScreenshot(string path, bool flashScreen = false, bool withGUI = true)
            {
                yield return new WaitForEndOfFrame();
                if (!withGUI)
                    GL.Clear(true, true, Color.black);

                if(!Directory.Exists(System.IO.Path.GetDirectoryName(path)))
                {
                    System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
                }

                int width = Screen.width;
                int height = Screen.height;
                Texture2D screenImage = new Texture2D(width, height, TextureFormat.RGB24, false);
                //Get Image from screen
                screenImage.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                screenImage.Apply();
                //Convert to png
                byte[] imageBytes = screenImage.EncodeToPNG();
                //Save image to file
                System.IO.File.WriteAllBytes(path, imageBytes);
                Debug.Log($"Screenshot saved to: {path}");
                Destroy(screenImage);
            }

            private IEnumerator SmoothFollowOut()
            {
                Vector3 targetPos = GTPlayer.Instance.lastHeadPosition;
                Quaternion targetRot = rotationLast;

                while (true)
                {
                    GTPlayer.Instance.transform.position =
                        Vector3.SmoothDamp(
                            GTPlayer.Instance.transform.position,
                            targetPos,
                            ref vel,
                            smoothTime
                        );

                    GTPlayer.Instance.turnParent.transform.rotation =
                        SmoothDampRotation(
                            GTPlayer.Instance.turnParent.transform.rotation,
                            targetRot,
                            ref rotVel,
                            rotSmooth
                        );

                    if (Vector3.Distance(GTPlayer.Instance.transform.position, targetPos) < 0.01f)
                        break;

                    yield return null;
                }
            }

            private Quaternion SmoothDampRotation(Quaternion current, Quaternion target, ref float vel, float time)
            {
                float angle = Quaternion.Angle(current, target);
                float smoothed = Mathf.SmoothDamp(angle, 0f, ref vel, time);
                float t = 1f - (smoothed / angle);
                if (float.IsNaN(t)) t = 1f;
                return Quaternion.Slerp(current, target, t);
            }

            public void HidePlayerAndCosmetics() => TogglePlayerAndCosmeticsVisibility(false);

            public void ShowPlayerAndCosmetics() => TogglePlayerAndCosmeticsVisibility(true);

            public void TogglePlayerAndCosmeticsVisibility(bool visible)
            {
                GameObject skin = GameObject.Find("Player Objects/Local VRRig/Local Gorilla Player/gorilla_new/");
                GameObject cosmetics = GameObject.Find("Player Objects/Local VRRig/Local Gorilla Player/rig/");

                if (skin != null)
                    skin.SetActive(visible);
                if (cosmetics != null)
                    cosmetics.SetActive(visible);

                if (HEVSuit.Instance?.extensions != null)
                {
                    var longJumpModule = HEVSuit.Instance.extensions.FirstOrDefault(f => f.GetType() == typeof(HEVLongJumpModule));
                    if (longJumpModule != null && Plugin.Instance.CosmeticLJ != null)
                        Plugin.Instance.CosmeticLJ.SetActive(visible);
                }
            }

            public void FixedUpdate()
            {
                if (!smoothPlayer && isFollowingObject && objectToFollow != null)
                {
                    var mainCamera = Camera.main;
                    if (mainCamera != null && GTPlayer.Instance != null)
                    {
                        Vector3 headOffset = mainCamera.transform.position - GTPlayer.Instance.transform.position;
                        Vector3 seatHeadPosition = objectToFollow.transform.position - headOffset;
                        GTPlayer.Instance.transform.position = seatHeadPosition;
                        GTPlayer.Instance.lastHeadPosition = seatHeadPosition;
                    }
                    else if (GTPlayer.Instance != null)
                    {
                        GTPlayer.Instance.transform.position = objectToFollow.transform.position;
                        GTPlayer.Instance.lastHeadPosition = objectToFollow.transform.position;
                    }

                    GTPlayer.Instance.turnParent.transform.rotation = objectToFollow.transform.rotation;
                    GTHealth.Instance.DoLaunch(Vector3.zero);
                }
            }

            public void DoShake(float duration, float amplitude, float frequency, Vector3 direction, bool oneShot)
            {
                StartCoroutine(ShakeRoutine(duration, amplitude, frequency, direction, oneShot));
            }

            public void DoShake(float duration)
            {
                DoShake(duration, 1f, 20f, Vector3.one, false);
            }

            public void DoShake(float duration, float amplitude)
            {
                DoShake(duration, amplitude, 20f, Vector3.one, false);
            }

            public void DoShake()
            {
                DoShake(0.5f, 1f, 20f, Vector3.one, false);
            }

            public void DamageShake(float damage, Vector3 direction)
            {
                float duration = Mathf.Clamp(damage * 0.05f, 0.2f, 1f);
                float amplitude = Mathf.Clamp(damage * 0.1f, 0.5f, 3f);
                DoShake(duration, amplitude, 25f, direction.normalized, true);
            }

            public void DamageShake(float damage)
            {
                Vector3 dir = Random.onUnitSphere;
                DamageShake(damage, dir);
            }

            private IEnumerator ShakeRoutine(float duration, float amplitude, float frequency, Vector3 direction, bool oneShot)
            {
                var cams = Camera.allCameras;
                Quaternion[] originalRot = new Quaternion[cams.Length];
                bool vrActive = UnityEngine.XR.XRSettings.isDeviceActive;

                for (int i = 0; i < cams.Length; i++)
                {
                    originalRot[i] = cams[i].transform.localRotation;
                }

                float elapsed = 0f;

                while (elapsed < duration)
                {
                    float progress = elapsed / duration;
                    float fade = oneShot ? (1f - progress) : 1f;

                    float shakeX = Mathf.Sin(elapsed * frequency) * amplitude * fade * direction.x;
                    float shakeY = Mathf.Cos(elapsed * frequency) * amplitude * fade * direction.y;
                    float shakeZ = Mathf.Sin(elapsed * frequency) * amplitude * fade * direction.z;

                    Vector3 baseEuler;

                    if (vrActive)
                    {
                        baseEuler = InputTracking.GetLocalRotation(UnityEngine.XR.XRNode.Head).eulerAngles;
                    }
                    else
                    {
                        baseEuler = cams[0].transform.localRotation.eulerAngles - originalRot[0].eulerAngles;
                    }

                    Quaternion offset = Quaternion.Euler(
                        baseEuler.x + shakeX,
                        baseEuler.y + shakeY,
                        baseEuler.z + shakeZ
                    );

                    for (int i = 0; i < cams.Length; i++)
                    {
                        cams[i].transform.localRotation = originalRot[i] * offset;
                    }

                    elapsed += Time.deltaTime;
                    yield return null;
                }

                // restore
                for (int i = 0; i < cams.Length; i++)
                {
                    cams[i].transform.localRotation = originalRot[i];
                }
            }

            public void FlashScreen(float duration, Color color, bool fadeOutAfterSeconds = false)
            {
                StartCoroutine(FlashAllCameras(duration, color, fadeOutAfterSeconds));
            }

            private IEnumerator FlashAllCameras(float duration, Color color, bool fadeOutAfterSeconds)
            {
                var cameras = Camera.allCameras;

                for (int i = 0; i < cameras.Length; i++)
                {
                    var cam = cameras[i];

                    var overlay = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    overlay.name = "FlashOverlay";
                    overlay.transform.SetParent(cam.transform, false);
                    overlay.transform.localPosition = new Vector3(0, 0, 0.5f);
                    overlay.transform.localScale = new Vector3(3f, 3f, 1f);

                    Destroy(overlay.GetComponent<Collider>());

                    var mat = new Material(Shader.Find("GUI/Text Shader"));
                    mat.color = color;
                    overlay.GetComponent<MeshRenderer>().material = mat;

                    StartCoroutine(FadeAndDestroy(overlay, mat, duration, fadeOutAfterSeconds));
                }

                yield break;
            }

            private IEnumerator FadeAndDestroy(GameObject overlay, Material mat, float duration, bool fadeOutAfterSeconds)
            {
                if (fadeOutAfterSeconds)
                    yield return new WaitForSeconds(duration);

                float startTime = Time.time;

                while (Time.time - startTime < duration)
                {
                    float t = (Time.time - startTime) / duration;
                    float alpha = Mathf.Lerp(1f, 0f, t);
                    mat.color = new Color(mat.color.r, mat.color.g, mat.color.b, alpha);
                    yield return null;
                }

                Destroy(overlay);
            }
        }
    }
}
