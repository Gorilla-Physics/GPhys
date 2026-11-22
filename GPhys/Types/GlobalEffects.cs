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

using GorillaLocomotion;
using GPhys.Types.HEVModules;
using HarmonyLib;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR;
using Color = UnityEngine.Color;
using Quaternion = UnityEngine.Quaternion;
using Random = UnityEngine.Random;
using Vector3 = UnityEngine.Vector3;
using TrackedPosDevice = UnityEngine.SpatialTracking.TrackedPoseDriver;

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

            // Stores the PRE-MUFFLING volume for every source we've ever touched.
            // Never overwritten once set — only cleared when muffling ends completely.
            private readonly Dictionary<AudioSource, float> trueOriginalVolumes = new Dictionary<AudioSource, float>();

            private bool mufflingActive = false;

            private const float TWO_PI = 2f * Mathf.PI;

            private Coroutine mufflingCoroutine;

            public void Init()
            {
                DontDestroyOnLoad(gameObject);

                source = gameObject.AddComponent<AudioSource>();
                source.spatialBlend = 0f;
                source.loop = false;
                source.playOnAwake = false;
                source.outputAudioMixerGroup = Plugin.Instance.mainMixer.FindMatchingGroups("Sounds")[0];

                generatedClips = new Dictionary<EffectType, AudioClip>(1);
                generatedClips[EffectType.EarRing] = GenerateEarRingClip();

                if (ASOPM.Instance != null)
                {
                    ASOPM.Instance.OnAudioSourcePlay += HandleNewAudioSourcePlay;
                    ASOPM.Instance.OnAudioSourcePlayOneShot += HandleNewAudioSourcePlayOneShot;
                }
            }

            private void OnDestroy()
            {
                if (ASOPM.Instance != null)
                {
                    ASOPM.Instance.OnAudioSourcePlay -= HandleNewAudioSourcePlay;
                    ASOPM.Instance.OnAudioSourcePlayOneShot -= HandleNewAudioSourcePlayOneShot;
                }
            }

            public void HandleNewAudioSourcePlay(AudioSource newSource)
            {
                if (mufflingActive)
                    ApplyMufflingToSource(newSource);
            }

            public bool HandleNewAudioSourcePlayOneShot(AudioSource newSource, AudioClip clip, float volume)
            {
                if (mufflingActive)
                    ApplyMufflingToSource(newSource);
                return false;
            }

            private void ApplyMufflingToSource(AudioSource s)
            {
                if (s == null || s == source || s == MusicPlayer.Source)
                    return;
                if (affectedSources.Contains(s))
                    return;

                // Only record the true original if we haven't seen this source before.
                // If we have seen it, its volume is already modified — use the saved value.
                if (!trueOriginalVolumes.ContainsKey(s))
                    trueOriginalVolumes[s] = s.volume;

                float trueVol = trueOriginalVolumes[s];

                affectedSources.Add(s);
                originalVolumes.Add(trueVol);

                var filter = s.GetComponent<AudioLowPassFilter>();
                if (filter == null)
                    filter = s.gameObject.AddComponent<AudioLowPassFilter>();

                cachedFilters.Add(filter);
                filter.cutoffFrequency = 300f;
                s.volume = trueVol * 0.5f;
            }

            public void Update()
            {
                if (!mufflingActive)
                {
                    for (int i = affectedSources.Count - 1; i >= 0; i--)
                    {
                        var s = affectedSources[i];
                        if (s == null)
                        {
                            var filter = cachedFilters[i];
                            if (filter != null)
                                Destroy(filter);

                            affectedSources.RemoveAt(i);
                            cachedFilters.RemoveAt(i);
                            originalVolumes.RemoveAt(i);
                        }
                    }
                }
            }

            public void PlayEffect(EffectType type)
            {
                if (!generatedClips.TryGetValue(type, out AudioClip clip))
                    return;

                if (type == EffectType.EarRing)
                {
                    if (mufflingActive)
                    {
                        if (mufflingCoroutine != null)
                            StopCoroutine(mufflingCoroutine);
                        // Do NOT clear trueOriginalVolumes here — we need those saved values.
                        mufflingCoroutine = StartCoroutine(ApplyMuffling(clip.length, skipFadeIn: true));
                    }
                    else
                    {
                        mufflingCoroutine = StartCoroutine(ApplyMuffling(clip.length, skipFadeIn: false));
                    }

                    if (source.isPlaying)
                        return;
                }

                source.Stop();
                source.clip = clip;
                source.Play();
            }

            private IEnumerator ApplyMuffling(float duration, bool skipFadeIn)
            {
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
                    if (s == MusicPlayer.Source) continue;

                    // If we've seen this source before (e.g. chained explosion), its volume
                    // is already halved — use the saved true original, not the current value.
                    if (!trueOriginalVolumes.ContainsKey(s))
                        trueOriginalVolumes[s] = s.volume;

                    float trueVol = trueOriginalVolumes[s];

                    affectedSources.Add(s);
                    originalVolumes.Add(trueVol);

                    var filter = s.GetComponent<AudioLowPassFilter>();
                    if (filter == null)
                        filter = s.gameObject.AddComponent<AudioLowPassFilter>();

                    cachedFilters.Add(filter);

                    if (skipFadeIn)
                    {
                        // Already muffled (or mid-fade-out) — snap immediately.
                        filter.cutoffFrequency = 300f;
                        s.volume = trueVol * 0.5f;
                    }
                    else
                    {
                        filter.cutoffFrequency = 22000f;
                        s.volume = trueVol;
                    }
                }

                if (!skipFadeIn)
                {
                    float fadeInTime = 0.1f;
                    float fadeInElapsed = 0f;
                    while (fadeInElapsed < fadeInTime)
                    {
                        float t = fadeInElapsed / fadeInTime;
                        float cutoff = Mathf.Lerp(22000f, 300f, t);
                        float vol = Mathf.Lerp(1f, 0.5f, t);

                        for (int i = 0; i < affectedSources.Count; i++)
                        {
                            if (cachedFilters[i] != null)
                                cachedFilters[i].cutoffFrequency = cutoff;
                            if (affectedSources[i] != null)
                                affectedSources[i].volume = originalVolumes[i] * vol;
                        }

                        fadeInElapsed += Time.deltaTime;
                        yield return null;
                    }
                }

                // Snap to fully muffled state.
                for (int i = 0; i < affectedSources.Count; i++)
                {
                    if (cachedFilters[i] != null)
                        cachedFilters[i].cutoffFrequency = 300f;
                    if (affectedSources[i] != null)
                        affectedSources[i].volume = originalVolumes[i] * 0.5f;
                }

                yield return new WaitForSeconds(duration);

                float fadeOutTime = 0.7f;
                float fadeOutElapsed = 0f;
                while (fadeOutElapsed < fadeOutTime)
                {
                    float t = fadeOutElapsed / fadeOutTime;
                    float cutoff = Mathf.Lerp(300f, 22000f, t);
                    float vol = Mathf.Lerp(0.5f, 1f, t);

                    for (int i = 0; i < affectedSources.Count; i++)
                    {
                        if (cachedFilters[i] != null)
                            cachedFilters[i].cutoffFrequency = cutoff;
                        if (affectedSources[i] != null)
                            affectedSources[i].volume = originalVolumes[i] * vol;
                    }

                    fadeOutElapsed += Time.deltaTime;
                    yield return null;
                }

                // Restore everything exactly and clean up.
                int affectedCount = affectedSources.Count;
                for (int i = 0; i < affectedCount; i++)
                {
                    if (cachedFilters[i] != null)
                        Destroy(cachedFilters[i]);
                    if (affectedSources[i] != null)
                        affectedSources[i].volume = originalVolumes[i];
                }

                affectedSources.Clear();
                cachedFilters.Clear();
                originalVolumes.Clear();
                trueOriginalVolumes.Clear(); // Safe to clear now — muffling is fully done.

                mufflingActive = false;
                mufflingCoroutine = null;
            }

            private AudioClip GenerateEarRingClip(
                float baseFreq = 3000f,
                float duration = 3.2f,
                float fadeIn = 0.2f,
                float fadeOut = 1.6f,
                float maxVolume = 0.4f,
                float lfoRate = 0.25f,
                float lfoAmp = 0.25f,
                float delayTime = 0.02f,
                int delayTaps = 2,
                float feedback = 0.15f)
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

                int delaySamples = Mathf.RoundToInt(sampleRate * delayTime);
                int delayBufferSize = delaySamples * delayTaps;
                float[] delayBuffer = new float[delayBufferSize];
                int delayIndex = 0;

                for (int i = 0; i < sampleCount; i++)
                {
                    float t = i * invSampleRate;

                    float env = 1f;
                    if (t < fadeIn)
                        env = t * invFadeIn;
                    else if (t > fadeOutStart)
                        env = (duration - t) * invFadeOut;

                    float lfo = 1f + lfoAmp * Mathf.Sin(lfoRateTwoPi * t);
                    float dry = Mathf.Sin(baseFreqTwoPi * t) * maxVolume * env * lfo;

                    float wet = 0f;
                    for (int tap = 1; tap <= delayTaps; tap++)
                    {
                        int readIndex = delayIndex - delaySamples * tap;
                        if (readIndex < 0)
                            readIndex += delayBufferSize;
                        wet += delayBuffer[readIndex];
                    }

                    wet *= feedback;
                    float output = dry + wet;

                    delayBuffer[delayIndex] = output;
                    delayIndex++;
                    if (delayIndex >= delayBufferSize)
                        delayIndex = 0;

                    data[i] = output;
                }

                AudioClip clip = AudioClip.Create("ShockMuffle3", sampleCount, 1, sampleRate, false);
                clip.SetData(data, 0);
                return clip;
            }
        }

        public class ScreenEffects : Singleton<ScreenEffects>
        {
            public struct ScreenShake_t
            {
                public float endtime;
                public float duration;
                public float amplitude;
                public float frequency;
                public float nextShake;
                public Vector3 offset;
                public float angle;
            };

            public class ScreenOverlay
            {
                public Texture2D[] frames;
                public float frameRate = 15f;
                public Material overlayMaterial;
                public GameObject[] overlayObjects;

                public ScreenOverlay(Texture2D[] frames, float frameRate = 15f)
                {
                    this.frames = frames;
                    this.frameRate = frameRate;
                }
            }

            // base overlay examples
            public enum BaseOverlayType
            {
                Teleport,
            }

            public Dictionary<BaseOverlayType, ScreenOverlay> baseOverlays;

            public bool isFollowingObject = false;
            public GameObject objectToFollow = null;
            public Quaternion rotationLast;
            public bool smoothPlayer = false;

            private float smoothTime = 0.35f;
            private float rotSmooth = 0.35f;
            private Vector3 vel = Vector3.zero;
            private float rotVel = 0f;
            public bool foreverFollowing = false;

            public ScreenOverlay currentGifOverlay = null;
            public const float maxShakeAmplitude = 16;

            public List<GlobalEffects.ScreenEffects.ScreenShake_t> m_ShakeList = new List<GlobalEffects.ScreenEffects.ScreenShake_t>();
            private UnityEngine.SpatialTracking.TrackedPoseDriver activeTrackedPoseDriver = null;

            private Vector3 m_vecShakeAppliedOffset = Vector3.zero;
            private float m_flShakeAppliedAngle = 0f;

            public void Start()
            {
              //  baseOverlays = new Dictionary<BaseOverlayType, ScreenOverlay>() {
              //  { 
              //          BaseOverlayType.Teleport, new ScreenOverlay(new Texture2D[] { PrecacheAsset<Texture2D>("") }) }
           //     };
            }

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
                    GTPlayer.Instance.turnParent.transform.rotation = Quaternion.Euler(0f, GTPlayer.Instance.turnParent.transform.rotation.eulerAngles.y, 0f);
                }
            }

            public void RestartFollowing(bool setAsForever)
            {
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

                if (!Directory.Exists(System.IO.Path.GetDirectoryName(path)))
                    System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));

                int width = Screen.width;
                int height = Screen.height;
                Texture2D screenImage = new Texture2D(width, height, TextureFormat.RGB24, false);
                screenImage.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                screenImage.Apply();
                byte[] imageBytes = screenImage.EncodeToPNG();
                System.IO.File.WriteAllBytes(path, imageBytes);
                Debug.Log($"Screenshot saved to: {path}");
                Destroy(screenImage);
            }

            /*inline float ComputeShakeAmplitude( const Vector &center, const Vector &shakePt, float amplitude, float radius ) 
{
	if ( radius <= 0 )
		return amplitude;

	float localAmplitude = -1;
	Vector delta = center - shakePt;
	float distance = delta.Length();

	if ( distance <= radius )
	{
		// Make the amplitude fall off over distance
		float flPerc = 1.0 - (distance / radius);
		localAmplitude = amplitude * flPerc;
	}

	return localAmplitude;
}*/
            public float ComputeShakeAmplitude(Vector3 center, Vector3 shakePt, float amplitude, float radius)
            {
                if (radius <= 0f)
                    return amplitude;
                Vector3 delta = center - shakePt;
                float distance = delta.magnitude;
                if (distance <= radius)
                {
                    float flPerc = 1f - (distance / radius);
                    return amplitude * flPerc;
                }
                return -1f;
            }

            //void UTIL_ScreenShake( const Vector &center, float amplitude, float frequency, float duration, float radius, ShakeCommand_t eCommand, bool bAirShake )
            internal void INTERN_SCREENSHAKE(Vector3 center, float amplitude, float frequency, float duration, float radius, bool bAirShake)
            {
                if (amplitude <= 0f || frequency <= 0f || duration <= 0f)
                    return;
                if (GTPlayer.Instance == null)
                    return;
                Vector3 playerPos = GTPlayer.Instance.mainCamera.transform.position;
                float localAmplitude = ComputeShakeAmplitude(playerPos, center, amplitude, radius);
                if (localAmplitude < 0f)
                    return;
                ScreenShake_t shake = new ScreenShake_t
                {
                    endtime = Time.time + duration,
                    duration = duration,
                    amplitude = localAmplitude,
                    frequency = frequency,
                    nextShake = Time.time
                };
                m_ShakeList.Add(shake);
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

            public void SetOverlay(ScreenOverlay overlayG)
            {
                if (currentGifOverlay != null)
                    ClearOverlay();
                currentGifOverlay = overlayG;
                if (currentGifOverlay != null && currentGifOverlay.frames.Length > 0)
                {
                    Material mat = new Material(Shader.Find("Custom/WorldSpaceCanvas_ThroughWalls"));
                    mat.SetTexture("_MainTex", currentGifOverlay.frames[0]);
                    currentGifOverlay.overlayMaterial = mat;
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

                        overlay.GetComponent<MeshRenderer>().material = mat;
                        if (currentGifOverlay.overlayObjects == null || currentGifOverlay.overlayObjects.Length <= i)
                        {
                            Array.Resize(ref currentGifOverlay.overlayObjects, i + 1);
                        }
                    }
                }
            }

            public void ClearOverlay()
            {
                if (currentGifOverlay != null && currentGifOverlay.overlayMaterial != null)
                {
                    for (int i = 0; i < currentGifOverlay.overlayObjects.Length; i++)
                    {
                        if (currentGifOverlay.overlayObjects[i] != null)
                            Destroy(currentGifOverlay.overlayObjects[i]);
                    }
                    Destroy(currentGifOverlay.overlayMaterial);
                    currentGifOverlay.overlayMaterial = null;
                }
                currentGifOverlay = null;
            }

            public void Update()
            {
                if (currentGifOverlay != null && currentGifOverlay.frames.Length > 0)
                {
                    int frameIndex = Mathf.FloorToInt(Time.time * currentGifOverlay.frameRate) % currentGifOverlay.frames.Length;
                    if (currentGifOverlay.overlayMaterial != null)
                        currentGifOverlay.overlayMaterial.SetTexture("_MainTex", currentGifOverlay.frames[frameIndex]);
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

                    if (HEVSuit.Instance.isPCOrConsoleMode)
                    {
                        GTPlayer.Instance.turnParent.transform.rotation =
    objectToFollow.transform.rotation * Quaternion.Euler(0f, HEVSuit.FollowYawOffset, 0f);

                    }
                    else
                    {
                        GTPlayer.Instance.turnParent.transform.rotation = objectToFollow.transform.rotation;
                    }
                    GTHealth.Instance.DoLaunch(Vector3.zero);
                }
               /* if (m_ShakeList.Count == 0 && activeTrackedPoseDriver != null)
                {
                    activeTrackedPoseDriver.enabled = true;
                    activeTrackedPoseDriver = null;
                }

                CalcShake();

                for (int i = m_ShakeList.Count - 1; i >= 0; i--)
                {
                    var shake = m_ShakeList[i];
                    if (Time.time > shake.endtime)
                    {
                        m_ShakeList.RemoveAt(i);
                        continue;
                    }
                    if (Time.time >= shake.nextShake)
                    {
                        var cam = GTPlayer.Instance.mainCamera;
                        if (cam == null) continue;

                        var xrRig = cam.GetComponent<UnityEngine.SpatialTracking.TrackedPoseDriver>();
                        if (xrRig != null)
                        {
                            if (activeTrackedPoseDriver == null)
                            {
                                xrRig.enabled = false;
                                activeTrackedPoseDriver = xrRig;
                            }

                            Vector3 hmdPosition = InputTracking.GetLocalPosition(XRNode.Head);
                            Quaternion hmdRotation = InputTracking.GetLocalRotation(XRNode.Head);
                            
                            ApplyShake(ref hmdPosition, ref hmdRotation, 1f);

                            cam.transform.localPosition = InputTracking.GetLocalPosition(XRNode.Head); // no no, NO positioning the head.
                            cam.transform.localRotation = hmdRotation;
                        }
                        else
                        {
                            Debug.LogWarning("No TrackedPoseDriver found on main camera for screen shake.");
                        }
                    }
                }*/
            }


            private void CalcShake()
            {
                m_vecShakeAppliedOffset = Vector3.zero;
                m_flShakeAppliedAngle = 0f;

                for (int i = m_ShakeList.Count - 1; i >= 0; i--)
                {
                    var pShake = m_ShakeList[i];

                    if (pShake.endtime == 0f)
                        continue;

                    if (Time.time > pShake.endtime || pShake.duration <= 0f || pShake.amplitude <= 0f || pShake.frequency <= 0f)
                    {
                        m_ShakeList.RemoveAt(i);
                        continue;
                    }

                    if (Time.time > pShake.nextShake)
                    {
                        pShake.nextShake = Time.time + (1f / pShake.frequency);

                        pShake.offset = new Vector3(
                            Random.Range(-pShake.amplitude, pShake.amplitude),
                            Random.Range(-pShake.amplitude, pShake.amplitude),
                            Random.Range(-pShake.amplitude, pShake.amplitude)
                        );

                        pShake.angle = Random.Range(-pShake.amplitude * 0.25f, pShake.amplitude * 0.25f);
                    }

                    float fraction = (pShake.endtime - Time.time) / pShake.duration;
                    float freq = fraction != 0f ? (pShake.frequency / fraction) : 0f;

                    fraction *= fraction;

                    float angle = Time.time * freq;
                    if (angle > 1e8f)
                        angle = 1e8f;

                    fraction = fraction * Mathf.Sin(angle);

                    m_vecShakeAppliedOffset += pShake.offset * fraction;
                    m_flShakeAppliedAngle += pShake.angle * fraction;

                    pShake.amplitude -= pShake.amplitude * (Time.deltaTime / pShake.duration);
                    m_ShakeList[i] = pShake;
                }
            }

            private void ApplyShake(ref Vector3 position, ref Quaternion rotation, float factor)
            {
                position += m_vecShakeAppliedOffset * factor;
                Vector3 eulerAngles = rotation.eulerAngles;
                eulerAngles.z += m_flShakeAppliedAngle * factor;
                rotation = Quaternion.Euler(eulerAngles);
            }

            public void ClearAllShakes()
            {
                m_ShakeList.Clear();
                m_vecShakeAppliedOffset = Vector3.zero;
                m_flShakeAppliedAngle = 0f;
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