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
using GPhys.Types.Objects;
using GPhys.Types.Patches;
using HarmonyLib;
using Photon.Voice;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;
using static GPhys.Types.ImpactSoundManager;
using Random = UnityEngine.Random;

namespace GPhys.Types
{
    public static class ComponentExtensions
    {
        public static T GetOrAddComponent<T>(this GameObject obj) where T : Component
        {
            T component = obj.GetComponent<T>();
            if (component == null)
            {
                component = obj.AddComponent<T>();
            }
            return component;
        }

        public class AudioPeak
        {
            public float PeakValue { get; private set; }
            public float PeakTime { get; private set; }
            public AudioPeak(float peakValue, float peakTime)
            {
                PeakValue = peakValue;
                PeakTime = peakTime;
            }
        }

        #region Mono Behaviour

        public static Dictionary<Transform, List<Transform>> _cachedChildTransforms = new Dictionary<Transform, List<Transform>>();

        public static Dictionary<MonoBehaviour, List<Coroutine>> _delayedActions
                = new Dictionary<MonoBehaviour, List<Coroutine>>();

        public static void DelayedAction(this MonoBehaviour mb, float delaySeconds, Action action)
        {
            if (!_delayedActions.TryGetValue(mb, out var list))
            {
                list = new List<Coroutine>();
                _delayedActions[mb] = list;
            }

            Coroutine c = mb.StartCoroutine(DelayedActionCoroutine(mb, delaySeconds, action));
            list.Add(c);
        }

        public static void DelayedActionFrames(this MonoBehaviour mb, int delayFrames, Action action)
        {
            if (!_delayedActions.TryGetValue(mb, out var list))
            {
                list = new List<Coroutine>();
                _delayedActions[mb] = list;
            }
            Coroutine c = mb.StartCoroutine(DelayedActionFramesCoroutine(mb, delayFrames, action));
            list.Add(c);
        }

        public static void StopDelayedActions(this MonoBehaviour mb)
        {
            if (_delayedActions.TryGetValue(mb, out var list))
            {
                foreach (var c in list)
                    mb.StopCoroutine(c);

                _delayedActions.Remove(mb);
            }
        }

        private static IEnumerator DelayedActionCoroutine(MonoBehaviour mb, float delaySeconds, Action action)
        {
            yield return new WaitForSeconds(delaySeconds);
            action?.Invoke();

            if (_delayedActions.TryGetValue(mb, out var list))
            {
                list.RemoveAll(x => x == null);
                if (list.Count == 0)
                    _delayedActions.Remove(mb);
            }
        }

        public static IEnumerator DelayedActionFramesCoroutine(MonoBehaviour mb, int delayFrames, Action action)
        {
            for (int i = 0; i < delayFrames; i++)
                yield return new WaitForEndOfFrame();
            action?.Invoke();
            if (_delayedActions.TryGetValue(mb, out var list))
            {
                list.RemoveAll(x => x == null);
                if (list.Count == 0)
                    _delayedActions.Remove(mb);
            }
        }

        public static Transform FindBone(this MonoBehaviour mb, string name, Transform targ = null)
        {
            if (!_cachedChildTransforms.TryGetValue(mb.transform, out var boneSearchList))
            {
                boneSearchList = new List<Transform>();
                _cachedChildTransforms.Add(mb.transform, boneSearchList);
            }

            boneSearchList.Clear();
            var root = targ == null ? mb.transform : targ;
            boneSearchList.Add(root);

            while (boneSearchList.Count > 0)
            {
                var current = boneSearchList[boneSearchList.Count - 1];
                boneSearchList.RemoveAt(boneSearchList.Count - 1);

                if (current.name == name)
                    return current;

                if (current.name.ToLower() == name.ToLower())
                    return current;

                for (int i = 0; i < current.childCount; i++)
                    boneSearchList.Add(current.GetChild(i));
            }

            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == name)
                    return t;

                if (t.name.ToLower() == name.ToLower())
                    return t;
            }

            return null;
        }

        public static Transform FindBone(this Transform transform, string name, Transform targ = null)
        {
            if (!_cachedChildTransforms.TryGetValue(transform, out var boneSearchList))
            {
                boneSearchList = new List<Transform>();
                _cachedChildTransforms.Add(transform, boneSearchList);
            }

            boneSearchList.Clear();
            var root = targ == null ? transform : targ;
            boneSearchList.Add(root);

            while (boneSearchList.Count > 0)
            {
                var current = boneSearchList[boneSearchList.Count - 1];
                boneSearchList.RemoveAt(boneSearchList.Count - 1);

                if (current.name == name)
                    return current;

                if (current.name.ToLower() == name.ToLower())
                    return current;

                for (int i = 0; i < current.childCount; i++)
                    boneSearchList.Add(current.GetChild(i));
            }

            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == name)
                    return t;

                if (t.name.ToLower() == name.ToLower())
                    return t;
            }

            return null;
        }
        #endregion Mono Behaviour

        #region Particle System

        public static void CalculateEndPointToRandomPointInRaycastedSphere(
            Vector3 origin,
            float radius,
            int particleCount,
            ParticleSystem system,
            LayerMask mask
        )
        {
            var emitParams = new ParticleSystem.EmitParams();
            for (int i = 0; i < particleCount; i++)
            {
                Vector3 dir = Random.onUnitSphere;
                Vector3 target = origin + dir * radius;

                if (Physics.Raycast(origin, dir, out RaycastHit hit, radius, mask))
                    target = hit.point;

                Vector3 velocity = (target - origin) / Time.fixedDeltaTime;

                emitParams.position = origin;
                emitParams.velocity = velocity;
                emitParams.applyShapeToPosition = true;
                system.Emit(emitParams, 1);
            }
        }

        #endregion Particle System

        #region GTag

        public static SurfaceType GTMatTypeToGPhysSurfType(this GTPlayer instance, int index) => ImpactSoundManager.Instance.GTagSurfaceTypeToGPhysSurfaceType(index);

        #endregion GTag

        #region Raycast

        public static int GetSurfaceOverrideIndex(this RaycastHit hit)
        {
            var surfaceOverride = hit.collider.GetComponent<GorillaSurfaceOverride>();
            if (surfaceOverride != null)
            {
                return surfaceOverride.overrideIndex;
            }
            return -1;
        }

        public static void PlayImpactSound(this RaycastHit hit, ImpactSoundManager.ImpactType impactType, float volume = 1f)
        {
            var surfaceType = ImpactSoundManager.Instance.GTagSurfaceTypeToGPhysSurfaceType(
                hit.GetSurfaceOverrideIndex()
            );
            var sound = ImpactSoundManager.Instance.GetRandomSound(surfaceType, impactType);
            if (sound != null)
            {
                PlayClipAtPoint(sound, hit.point, volume);
            }
        }

        public static void PlayBodySound(Vector3 pos, ImpactSoundManager.ImpactType impactType, float volume = 1f)
        {
            var surfaceType = ImpactSoundManager.SurfaceType.Body;
            var sound = ImpactSoundManager.Instance.GetRandomSound(surfaceType, impactType);
            if (sound != null)
            {
                PlayClipAtPoint(sound, pos, volume);
            }
        }

        public static void PlayStriderBodySound(Vector3 pos, ImpactSoundManager.ImpactType impactType, float volume = 1f)
        {
            var surfaceType = ImpactSoundManager.SurfaceType.Body;
            AudioClip[] sounds = new AudioClip[] { PrecacheAsset<AudioClip>("flesh_strider_impact_bullet1"), PrecacheAsset<AudioClip>("flesh_strider_impact_bullet2"), PrecacheAsset<AudioClip>("flesh_strider_impact_bullet3"), };
            if (sounds.Length > 0)
            {
                PlayClipsAtPoint(sounds, pos, volume);
            }
            // also play a metal hit
            var metalSound = ImpactSoundManager.Instance.GetRandomSound(ImpactSoundManager.SurfaceType.Metal, impactType);
            if (metalSound != null)
            {
                PlayClipAtPoint(metalSound, pos, volume * 0.5f);
            }
        }

        #endregion Raycast

        #region Collider

        public static int GetSurfaceOverrideIndex(this Collider collider)
        {
            var surfaceOverride = collider.GetComponent<GorillaSurfaceOverride>();
            if (surfaceOverride != null)
            {
                return surfaceOverride.overrideIndex;
            }
            return -1;
        }

        #endregion Collider

        #region GameObject

        public static int GetSurfaceOverrideIndex(this GameObject obj)
        {
            var surfaceOverride = obj.GetComponent<GorillaSurfaceOverride>();
            if (surfaceOverride != null)
            {
                return surfaceOverride.overrideIndex;
            }
            return -1;
        }

        public static void PlayImpactSound(this GameObject obj, ImpactSoundManager.ImpactType impactType)
        {
            var surfaceType = obj.gameObject.GetComponent<PhysicObject>() != null ? obj.gameObject.GetComponent<PhysicObject>().surfaceType : ImpactSoundManager.Instance.GTagSurfaceTypeToGPhysSurfaceType(
                obj.GetSurfaceOverrideIndex()
            );
            var sound = ImpactSoundManager.Instance.GetRandomSound(surfaceType, impactType);
            if (sound != null)
            {
                PlayClipAtPoint(sound, obj.transform.position);
            }
        }

        public static void PlayImpactSound(this GameObject obj, Collision collision, ImpactSoundManager.ImpactType impactType)
        {
            if (collision.contactCount > 0)
            {
                var contact = collision.GetContact(0);
                var surfaceType = ImpactSoundManager.Instance.GTagSurfaceTypeToGPhysSurfaceType(
                    contact.thisCollider.GetSurfaceOverrideIndex()
                );
                var sound = ImpactSoundManager.Instance.GetRandomSound(surfaceType, impactType);
                if (sound != null)
                {
                    PlayClipAtPoint(sound, contact.point);
                }
            }
        }

        #endregion GameObject

        #region Collision

        public static int GetSurfaceOverrideIndex(this Collision collision)
        {
            if (collision.contactCount > 0)
            {
                var contact = collision.GetContact(0);
                return contact.thisCollider.GetSurfaceOverrideIndex();
            }
            return -1;
        }

        public static void PlayImpactSound(this Collision collision, ImpactSoundManager.ImpactType impactType)
        {
            if (collision.contactCount > 0)
            {
                var contact = collision.GetContact(0);
                var surfaceType = ImpactSoundManager.Instance.GTagSurfaceTypeToGPhysSurfaceType(
                    contact.thisCollider.GetSurfaceOverrideIndex()
                );
                var sound = ImpactSoundManager.Instance.GetRandomSound(surfaceType, impactType);
                if (sound != null)
                {
                    PlayClipAtPoint(sound, contact.point);
                }
            }
        }

        #endregion Collision

        #region Audio

        /* void CSoundControllerImp::SoundChangePitch( CSoundPatch *pSound, float pitchTarget, float deltaTime )
        {
        pSound->ChangePitch( pitchTarget, deltaTime );
        } */

        public static void EmitSound(this MonoBehaviour mb, string clipName = null, float volume = 1f, float pitch = 1f)
        {
            AudioClip clip = null;
            if (!string.IsNullOrEmpty(clipName))
            {
                clip = PrecacheAsset<AudioClip>(clipName);
            }
            if (clip != null)
            {
                if (mb.GetComponent<AudioSource>() is AudioSource source)
                {
                    GlobalEffects.AudioEffects.Instance.HandleNewAudioSourcePlayOneShot(source, clip, volume);
                    source.PlayOneShot(clip, volume);
                    source.pitch = pitch;
                }
                else
                {
                    PlayClipAtPoint(clip, mb.transform.position, volume, pitch);
                }
            }
        }

        public static void EmitSounds(this MonoBehaviour mb, string[] clipNames = null, float volume = 1f)
        {
            if (clipNames == null || clipNames.Length == 0)
                return;

            var validNames = new List<string>();
            foreach (var name in clipNames)
            {
                if (!string.IsNullOrEmpty(name))
                    validNames.Add(name);
            }

            if (validNames.Count == 0)
                return;

            string chosenName = validNames[UnityEngine.Random.Range(0, validNames.Count)];
            AudioClip clip = PrecacheAsset<AudioClip>(chosenName);
            if (clip != null)
            {
                if (mb.GetComponent<AudioSource>() is AudioSource source)
                {
                    GlobalEffects.AudioEffects.Instance.HandleNewAudioSourcePlayOneShot(source, clip, volume);
                    source.PlayOneShot(clip, volume);
                }
                else
                {
                    PlayClipAtPoint(clip, mb.transform.position, volume);
                }
            }
        }

        public static void EmitSound(this AudioSource source, string clipName, float volume = 1f, float pitch = 1f)
        {
            AudioClip clip = PrecacheAsset<AudioClip>(clipName);
            if (clip != null)
            {
                GlobalEffects.AudioEffects.Instance.HandleNewAudioSourcePlayOneShot(source, clip, volume);
                source.pitch = pitch;
                source.PlayOneShot(clip, volume);
            }
        }

        public static float EmitSound_L(this MonoBehaviour mb, string clipName = null, float volume = 1f)
        {
            AudioClip clip = null;
            if (!string.IsNullOrEmpty(clipName))
            {
                clip = PrecacheAsset<AudioClip>(clipName);
            }
            if (clip != null)
            {
                if (mb.GetComponent<AudioSource>() is AudioSource source)
                {
                    GlobalEffects.AudioEffects.Instance.HandleNewAudioSourcePlayOneShot(source, clip, volume);
                    source.PlayOneShot(clip, volume);
                }
                else
                {
                    PlayClipAtPoint(clip, mb.transform.position, volume);
                }
                return clip.length;
            }
            return 0f;
        }

        public static AudioPeak[] GetAudioPeaks(this AudioSource source, float threshold = 0.6f, int sampleSize = 1024)
        {
            if (source == null || !source.isPlaying)
                return System.Array.Empty<AudioPeak>();

            float[] samples = new float[sampleSize];
            source.GetOutputData(samples, 0);

            List<AudioPeak> peaks = new List<AudioPeak>();

            float maxAmp = 0f;

            for (int i = 0; i < samples.Length; i++)
            {
                float amp = Mathf.Abs(samples[i]);
                if (amp > maxAmp)
                    maxAmp = amp;
            }

            if (maxAmp >= threshold)
            {
                peaks.Add(new AudioPeak(maxAmp, source.time));
            }

            return peaks.ToArray();
        }

        public static void SoundChangePitch(this AudioSource source, float targetPitch, float deltaTime)
        {
            if (source == null) return;
            float sourceEnginePitch = targetPitch; // 0-100
            float unityConversion; // 0-1
            unityConversion = sourceEnginePitch / 100f;
            source.pitch = Mathf.MoveTowards(source.pitch, unityConversion, deltaTime);
        }

        public static void PlayClipsAtPoint(this AudioSource source, AudioClip[] clips, Vector3 position, float volume = 1f)
        {
            if (clips == null || clips.Length == 0) return;
            PlayClipAtPoint(clips[UnityEngine.Random.Range(0, clips.Length)], position, volume);
        }

        public static void PlayClipsAtPoint(this AudioClip[] clips, Vector3 position, float volume = 1f)
        {
            if (clips == null || clips.Length == 0) return;
            PlayClipAtPoint(clips[UnityEngine.Random.Range(0, clips.Length)], position, volume);
        }

        public static void PlayClip2D(this AudioClip clip, float volume = 1f)
        {
            AudioSource tempAudio = new GameObject("TempAudio").AddComponent<AudioSource>();
            tempAudio.outputAudioMixerGroup = Plugin.Instance.mainMixer.FindMatchingGroups("Sounds")[0];
            tempAudio.clip = clip;
            tempAudio.volume = volume;
            tempAudio.spatialBlend = 0f;
            tempAudio.Play();
            UnityEngine.Object.Destroy(tempAudio.gameObject, clip.length);
        }

        public static void PlayClipAtPoint(AudioClip clip, Vector3 position, float volume = 1f, float pitch = 1f)
        {
            AudioSource tempAudio = new GameObject("TempAudio").AddComponent<AudioSource>();
            tempAudio.outputAudioMixerGroup = Plugin.Instance.mainMixer.FindMatchingGroups("Sounds")[0];
            GlobalEffects.AudioEffects.Instance.HandleNewAudioSourcePlayOneShot(tempAudio, clip, volume);
            tempAudio.clip = clip;
            tempAudio.volume = volume;
            tempAudio.transform.position = position;
            tempAudio.spatialBlend = 1f;
            tempAudio.rolloffMode = AudioRolloffMode.Logarithmic;
            tempAudio.dopplerLevel = 0f;
            tempAudio.minDistance = 1f;
            tempAudio.maxDistance = 50f;
            tempAudio.pitch = pitch;
            tempAudio.Play();
            UnityEngine.Object.Destroy(tempAudio.gameObject, clip.length);
        }

        public static void PlayImpactSound(this AudioSource source, Collision collision, ImpactSoundManager.ImpactType impactType)
        {
            if (source == null) return;
            if (collision.contactCount > 0)
            {
                var contact = collision.GetContact(0);
                var surfaceType = ImpactSoundManager.Instance.GTagSurfaceTypeToGPhysSurfaceType(
                    contact.thisCollider.GetSurfaceOverrideIndex()
                );
                var sound = ImpactSoundManager.Instance.GetRandomSound(surfaceType, impactType);
                if (sound != null)
                {
                    GlobalEffects.AudioEffects.Instance.HandleNewAudioSourcePlayOneShot(source, sound, 1f);
                    source.PlayOneShot(sound);
                }
            }
        }

        public static void PlayImpactSound(this AudioSource source, RaycastHit hit, ImpactSoundManager.ImpactType impactType)
        {
            if (source == null) return;

            var surfaceType = ImpactSoundManager.Instance.GTagSurfaceTypeToGPhysSurfaceType(
                hit.GetSurfaceOverrideIndex()
            );

            var sound = ImpactSoundManager.Instance.GetRandomSound(surfaceType, impactType);
            if (sound != null)
            {
                GlobalEffects.AudioEffects.Instance.HandleNewAudioSourcePlayOneShot(source, sound, 1f);
                source.PlayOneShot(sound);
            }
        }

        public static void PlayImpactSound(this AudioSource source, Vector3 position, ImpactSoundManager.ImpactType impactType, ImpactSoundManager.SurfaceType surfaceType)
        {
            if (source == null) return;
            var sound = ImpactSoundManager.Instance.GetRandomSound(surfaceType, impactType);
            if (sound != null)
            {
                GlobalEffects.AudioEffects.Instance.HandleNewAudioSourcePlayOneShot(source, sound, 1f);
                source.PlayOneShot(sound);
            }
        }

        public static void PlayFootstepSound(this AudioSource source, Vector3 position)
        {
            if (source == null) return;

            if (Physics.Raycast(position + Vector3.up * 0.1f, Vector3.down, out RaycastHit hit, 0.5f))
            {
                var surfaceType = ImpactSoundManager.Instance.GTagSurfaceTypeToGPhysSurfaceType(
                    hit.GetSurfaceOverrideIndex()
                );

                var sound = ImpactSoundManager.Instance.GetRandomSound(surfaceType, ImpactSoundManager.ImpactType.Footstep);
                if (sound != null)
                {
                    GlobalEffects.AudioEffects.Instance.HandleNewAudioSourcePlayOneShot(source, sound, 1f);
                    source.PlayOneShot(sound, 0.7f);
                }
            }
        }

        #endregion Audio

        #region Matrix4x4
        public static Bounds GetBounds(this Matrix4x4 matrix)
        {
            Vector3[] corners = new Vector3[8];
            corners[0] = matrix.MultiplyPoint3x4(new Vector3(-0.5f, -0.5f, -0.5f));
            corners[1] = matrix.MultiplyPoint3x4(new Vector3(0.5f, -0.5f, -0.5f));
            corners[2] = matrix.MultiplyPoint3x4(new Vector3(-0.5f, 0.5f, -0.5f));
            corners[3] = matrix.MultiplyPoint3x4(new Vector3(0.5f, 0.5f, -0.5f));
            corners[4] = matrix.MultiplyPoint3x4(new Vector3(-0.5f, -0.5f, 0.5f));
            corners[5] = matrix.MultiplyPoint3x4(new Vector3(0.5f, -0.5f, 0.5f));
            corners[6] = matrix.MultiplyPoint3x4(new Vector3(-0.5f, 0.5f, 0.5f));
            corners[7] = matrix.MultiplyPoint3x4(new Vector3(0.5f, 0.5f, 0.5f));
            Bounds bounds = new Bounds(corners[0], Vector3.zero);
            for (int i = 1; i < corners.Length; i++)
            {
                bounds.Encapsulate(corners[i]);
            }
            return bounds;
        }
        #endregion

        #region Color
        public static Color SimpleHEXToColor(this Color color, string hex)
        {
            if (hex.StartsWith("#"))
                hex = hex.Substring(1);
            if (hex.Length == 6)
            {
                byte r = Convert.ToByte(hex.Substring(0, 2), 16);
                byte g = Convert.ToByte(hex.Substring(2, 2), 16);
                byte b = Convert.ToByte(hex.Substring(4, 2), 16);
                return new Color32(r, g, b, 255);
            }
            else if (hex.Length == 8)
            {
                byte r = Convert.ToByte(hex.Substring(0, 2), 16);
                byte g = Convert.ToByte(hex.Substring(2, 2), 16);
                byte b = Convert.ToByte(hex.Substring(4, 2), 16);
                byte a = Convert.ToByte(hex.Substring(6, 2), 16);
                return new Color32(r, g, b, a);
            }
            else
            {
                throw new ArgumentException("Invalid HEX color format. Use #RRGGBB or #RRGGBBAA.");
            }
        }
        #endregion

        #region GTPlayer

        public static float lastWarpTime = -1f;
        public static float warpCooldown = 0.08f;

        private static Portal lastInPortal = null;
        private static Portal lastOutPortal = null;
        private static float portalReentryCooldown = 0.2f;
        public static int layer = 29, layerMask = 1 << layer;
        public static LayerMask baseMask;

        public static void WarpThroughPortal(this GTPlayer gtplayer, Portal inPortal, Portal outPortal)
        {
            float now = Time.time;
            // prevent rapid warping and prevent re-entering the same portal for 0.2s
            if ((lastWarpTime > 0 && now - lastWarpTime < warpCooldown) ||
                (lastInPortal == outPortal && lastOutPortal == inPortal && now - lastWarpTime < portalReentryCooldown))
                return;

            lastWarpTime = now;
            lastInPortal = inPortal;
            lastOutPortal = outPortal;
            var inTransform = inPortal.transform;
            var outTransform = outPortal.transform;
            Vector3 velocity = gtplayer.GetComponent<Rigidbody>().velocity;
            baseMask = GTPlayer.Instance.locomotionEnabledLayers;


            GTHealth.Instance.StartCoroutine(WarpThroughPortalCoroutine(gtplayer, outTransform, 0.015f, velocity));
        }

        private static IEnumerator WarpThroughPortalCoroutine(GTPlayer gtplayer, Transform outTransform, float duration, Vector3 velocity)
        {
            float timer = 0f;
            WaitForFixedUpdate waitForFixed = new WaitForFixedUpdate();
            GTPlayer.Instance.bodyCollider.isTrigger = true;
            GTPlayer.Instance.headCollider.isTrigger = true;
            gtplayer.bodyCollider.enabled = false;
            gtplayer.headCollider.enabled = false;

            GTPlayer.Instance.locomotionEnabledLayers = layerMask;

            gtplayer.GetComponent<Rigidbody>().isKinematic = true;
            while (timer < duration)
            {
                gtplayer.TeleportTo(outTransform.position, Quaternion.Euler(outTransform.rotation.x, 0, outTransform.rotation.z), true, true);
                GayPatch.TeleportPlayer(outTransform.position);
                Physics.SyncTransforms();
                gtplayer.GetComponent<Rigidbody>().isKinematic = true;
                Traverse.Create(gtplayer).Field("lastLeftHandPosition")
        .SetValue(gtplayer.LeftHand.handFollower.transform.position);
                Traverse.Create(gtplayer).Field("lastRightHandPosition")
                    .SetValue(gtplayer.LeftHand.handFollower.transform.position);

                Traverse.Create(gtplayer).Field("lastPosition").SetValue(outTransform.position);
                Traverse.Create(gtplayer).Field("lastOpenHeadPosition")
                    .SetValue(gtplayer.headCollider.transform.position);
                yield return waitForFixed;
                timer += Time.fixedDeltaTime;
            }

            gtplayer.GetComponent<Rigidbody>().isKinematic = false;
            gtplayer.bodyCollider.enabled = true;
            gtplayer.headCollider.enabled = true;
            gtplayer.bodyCollider.isTrigger = false;
            gtplayer.headCollider.isTrigger = false;
            gtplayer.locomotionEnabledLayers = baseMask;
            // Quaternion lastRotation = gtplayer.transform.GetChild(0).rotation;
            // gtplayer.transform.GetChild(0).rotation = Quaternion.Euler(outTransform.rotation.x, outTransform.rotation.y, outTransform.rotation.z);
            GTHealth.Instance.DoLaunch(outTransform.up * velocity.magnitude);
            GTHealth.Instance.StartCoroutine(QuicklyRotatePlayerToWorldUp(gtplayer, 0.2f));
        }

        public static IEnumerator QuicklyRotatePlayerToWorldUp(this GTPlayer gtplayer, float duration = 0.2f)
        {
            float timer = 0f;
            WaitForFixedUpdate waitForFixed = new WaitForFixedUpdate();
            Quaternion initialRotation = gtplayer.transform.GetChild(0).rotation;
            Quaternion targetRotation = Quaternion.FromToRotation(gtplayer.transform.GetChild(0).up, Vector3.up) * initialRotation;
            while (timer < duration)
            {
                gtplayer.transform.GetChild(0).rotation = Quaternion.Slerp(initialRotation, targetRotation, timer / duration);
                yield return waitForFixed;
                timer += Time.fixedDeltaTime;
            }
            gtplayer.transform.GetChild(0).rotation = targetRotation;
        }

        #endregion

        #region Vector3
        public static float DistanceTo(this Vector3 vector, Vector3 other)
        {
            return Vector3.Distance(vector, other);
        }
        public static bool isCloseTo(this Vector3 vector, Vector3 other, float threshold)
        {
            return Vector3.Distance(vector, other) <= threshold;
        }

        public static Vector3 Length2D(this Vector3 vector)
        {
            return new Vector3(vector.x, 0, vector.z);
        }
        #endregion

        #region RigidBody
        public static void Teleport(this Rigidbody rb, Vector3 position, Quaternion rotation, bool maintainVelocity = false, bool ignoreCollisions = false)
        {
            if (ignoreCollisions)
            {
                Collider[] colliders = rb.GetComponentsInChildren<Collider>();
                foreach (var col in colliders)
                {
                    col.enabled = false;
                }
            }
            rb.isKinematic = true;
            rb.position = position;
            rb.rotation = rotation;
            GorillaTagger.Instance.StartCoroutine(WaitForSeconds(0.01f, () =>
            {
                rb.isKinematic = false;
                if (!maintainVelocity)
                {
                    rb.velocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                }
                if (ignoreCollisions)
                {
                    Collider[] colliders = rb.GetComponentsInChildren<Collider>();
                    foreach (var col in colliders)
                    {
                        col.enabled = true;
                    }
                }
            }));
        }
        #endregion

        public static IEnumerator WaitForSeconds(float seconds, Action after)
        {
            yield return new WaitForSeconds(seconds);
        }
    }
}
