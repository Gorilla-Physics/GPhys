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
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Animations.Rigging;

namespace GPhys.Types
{
    public class BaseAnimating : MonoBehaviour
    {
        public enum FloatDriveMode
        {
            VelocityDot,
            VelocityDotNormalized,
            SpeedMagnitude,
            Manual,
        }

        [Serializable]
        public class FloatDriver
        {
            public string paramName;
            public FloatDriveMode mode;
            public Vector3 axis = Vector3.forward;
            public float scale = 1f;
            public float smoothTime = 0f;
            public float clampMin = float.MinValue;
            public float clampMax = float.MaxValue;

            [NonSerialized] internal float currentValue;
            [NonSerialized] internal float smoothVelocity;
        }

        [Serializable]
        public class RigWeightDriver
        {
            public enum RigDriverType { MultiAimConstraint, MultiRotationConstraint, TwoBoneIKConstraint, Custom }
            public RigDriverType type;

            public MultiAimConstraint aimConstraint;
            public MultiRotationConstraint rotConstraint;
            public TwoBoneIKConstraint ikConstraint;

            public Vector3 localAxis = Vector3.right;
            public bool useAbsoluteValue = false;
            public float smoothTime = 0.1f;

            [NonSerialized] internal float currentWeight;
            [NonSerialized] internal float smoothVel;
        }

        public Rigidbody drivenRigidbody;
        public NavMeshAgent drivenAgent;

        public List<FloatDriver> floatDrivers = new List<FloatDriver>();
        public List<RigWeightDriver> rigWeightDrivers = new List<RigWeightDriver>();

        public float defaultCrossFadeDuration = 0.15f;

        public bool deduplicateAnimations = true;

        private string _currentAnim = "";
        private bool _isPlayingLockedAnim = false;
        private Queue<(string anim, float fadeDuration)> _animQueue = new Queue<(string, float)>();
        private Coroutine _lockCoroutine;

        private Dictionary<string, int> _paramHashCache = new Dictionary<string, int>();

        public Animator animator;

        public void SetupGroundMovementFloats(Rigidbody rb,
                                              string moveXParam = "MoveX",
                                              string moveZParam = "MoveZ",
                                              float smooth = 0.08f)
        {
            drivenRigidbody = rb;

            AddFloatDriver(new FloatDriver
            {
                paramName = moveXParam,
                mode = FloatDriveMode.VelocityDot,
                axis = transform.right,              
                scale = 1f,
                smoothTime = smooth,
                clampMin = -1f,
                clampMax = 1f,
            }, axisIsLocal: true);

            AddFloatDriver(new FloatDriver
            {
                paramName = moveZParam,
                mode = FloatDriveMode.VelocityDot,
                axis = transform.forward,       
                scale = 1f,
                smoothTime = smooth,
                clampMin = -1f,
                clampMax = 1f,
            }, axisIsLocal: true);
        }

        public void SetupGroundMovementFloats(NavMeshAgent rb,
                                      string moveXParam = "MoveX",
                                      string moveZParam = "MoveZ",
                                      float smooth = 0.08f)
        {
            drivenAgent = rb;

            AddFloatDriver(new FloatDriver
            {
                paramName = moveXParam,
                mode = FloatDriveMode.VelocityDot,
                axis = transform.right,
                scale = 1f,
                smoothTime = smooth,
                clampMin = -1f,
                clampMax = 1f,
            }, axisIsLocal: true);

            AddFloatDriver(new FloatDriver
            {
                paramName = moveZParam,
                mode = FloatDriveMode.VelocityDot,
                axis = transform.forward,
                scale = 1f,
                smoothTime = smooth,
                clampMin = -1f,
                clampMax = 1f,
            }, axisIsLocal: true);
        }

        public void SetupFlyingMovementFloats(Rigidbody rb,
                                              string accelParam = "Accel",
                                              string swayParam = "Sway",
                                              float smooth = 0.05f)
        {
            drivenRigidbody = rb;

            AddFloatDriver(new FloatDriver
            {
                paramName = accelParam,
                mode = FloatDriveMode.VelocityDot,
                axis = transform.forward,
                scale = 1f,
                smoothTime = smooth,
            }, axisIsLocal: true);

            AddFloatDriver(new FloatDriver
            {
                paramName = swayParam,
                mode = FloatDriveMode.VelocityDot,
                axis = transform.right,
                scale = 1f,
                smoothTime = smooth,
            }, axisIsLocal: true);
        }

        private List<bool> _driverAxisIsLocal = new List<bool>();

        public void AddFloatDriver(FloatDriver driver, bool axisIsLocal = false)
        {
            floatDrivers.Add(driver);
            _driverAxisIsLocal.Add(axisIsLocal);
        }

        public void SetupTailAimRig(MultiAimConstraint left, MultiAimConstraint right,
                                    float smoothTime = 0.1f)
        {
            if (left != null)
                rigWeightDrivers.Add(new RigWeightDriver
                {
                    type = RigWeightDriver.RigDriverType.MultiAimConstraint,
                    aimConstraint = left,
                    localAxis = -Vector3.right,           
                    useAbsoluteValue = false,
                    smoothTime = smoothTime,
                });

            if (right != null)
                rigWeightDrivers.Add(new RigWeightDriver
                {
                    type = RigWeightDriver.RigDriverType.MultiAimConstraint,
                    aimConstraint = right,
                    localAxis = Vector3.right,
                    useAbsoluteValue = false,
                    smoothTime = smoothTime,
                });
        }

        public void SetupRotationConstraintRig(MultiRotationConstraint constraint,
                                               Vector3 localAxis,
                                               bool absValue = true,
                                               float smoothTime = 0.1f)
        {
            if (constraint == null) return;
            rigWeightDrivers.Add(new RigWeightDriver
            {
                type = RigWeightDriver.RigDriverType.MultiRotationConstraint,
                rotConstraint = constraint,
                localAxis = localAxis,
                useAbsoluteValue = absValue,
                smoothTime = smoothTime,
            });
        }

        public void UpdateAnimator()
        {
            if (animator == null) return;

            UpdateFloatDrivers();
            UpdateRigWeightDrivers();
        }

        private void UpdateFloatDrivers()
        {
            if (drivenRigidbody == null && drivenAgent == null || floatDrivers.Count == 0) return;

            Vector3 velocity = drivenRigidbody != null ? drivenRigidbody.velocity : drivenAgent.velocity;

            for (int i = 0; i < floatDrivers.Count; i++)
            {
                var d = floatDrivers[i];

                Vector3 axis = d.axis;
                if (i < _driverAxisIsLocal.Count && _driverAxisIsLocal[i])
                    axis = transform.TransformDirection(d.axis);

                float raw;
                switch (d.mode)
                {
                    case FloatDriveMode.VelocityDot:
                        raw = Vector3.Dot(velocity, axis) * d.scale;
                        break;
                    case FloatDriveMode.VelocityDotNormalized:
                        raw = Vector3.Dot(velocity.normalized, axis) * d.scale;
                        break;
                    case FloatDriveMode.SpeedMagnitude:
                        raw = velocity.magnitude * d.scale;
                        break;
                    default:    
                        continue;
                }

                raw = Mathf.Clamp(raw, d.clampMin, d.clampMax);

                float value = d.smoothTime > 0f
                    ? Mathf.SmoothDamp(d.currentValue, raw, ref d.smoothVelocity, d.smoothTime)
                    : raw;

                d.currentValue = value;
                animator.SetFloat(GetHash(d.paramName), value);
            }
        }

        private void UpdateRigWeightDrivers()
        {
            if (drivenRigidbody == null && drivenAgent == null|| rigWeightDrivers.Count == 0) return;

            Vector3 localVel = transform.InverseTransformDirection(drivenRigidbody != null ? drivenRigidbody.velocity : drivenAgent.velocity);

            for (int i = 0; i < rigWeightDrivers.Count; i++)
            {
                var d = rigWeightDrivers[i];

                float dot = Vector3.Dot(localVel.normalized, d.localAxis);
                float target = d.useAbsoluteValue ? Mathf.Abs(dot) : Mathf.Clamp01(dot);

                float weight = Mathf.SmoothDamp(d.currentWeight, target,
                                                ref d.smoothVel, d.smoothTime);
                d.currentWeight = weight;

                switch (d.type)
                {
                    case RigWeightDriver.RigDriverType.MultiAimConstraint:
                        if (d.aimConstraint != null) d.aimConstraint.weight = weight;
                        break;
                    case RigWeightDriver.RigDriverType.MultiRotationConstraint:
                        if (d.rotConstraint != null) d.rotConstraint.weight = weight;
                        break;
                    case RigWeightDriver.RigDriverType.TwoBoneIKConstraint:
                        if (d.ikConstraint != null) d.ikConstraint.weight = weight;
                        break;
                }
            }
        }

        public void PlayAnim(string animName, float fadeDuration = -1f, int layer = 0)
        {
            if (animator == null || string.IsNullOrEmpty(animName)) return;

            if (_isPlayingLockedAnim)
            {
                _animQueue.Enqueue((animName, fadeDuration));
                return;
            }

            if (deduplicateAnimations && _currentAnim == animName) return;

            float duration = fadeDuration < 0f ? defaultCrossFadeDuration : fadeDuration;
            animator.CrossFadeInFixedTime(animName, duration, layer);
            _currentAnim = animName;
        }

        public void PlayAnimLocked(string animName,
                                   float duration = 0f,
                                   float fadeDuration = -1f,
                                   int layer = 0,
                                   Action onComplete = null)
        {
            if (animator == null || string.IsNullOrEmpty(animName)) return;
            if (_isPlayingLockedAnim) return;      

            float fade = fadeDuration < 0f ? defaultCrossFadeDuration : fadeDuration;
            animator.CrossFadeInFixedTime(animName, fade, layer);
            _currentAnim = animName;

            float lockTime = duration > 0f ? duration : AutoDetectClipLength(animName, 0.5f);

            if (_lockCoroutine != null) StopCoroutine(_lockCoroutine);
            _lockCoroutine = StartCoroutine(LockRoutine(lockTime, onComplete));
        }

        private IEnumerator LockRoutine(float duration, Action onComplete)
        {
            _isPlayingLockedAnim = true;
            yield return new WaitForSeconds(duration);
            _isPlayingLockedAnim = false;
            onComplete?.Invoke();

            if (_animQueue.Count > 0)
            {
                var (nextAnim, nextFade) = _animQueue.Peek();
                _animQueue.Clear();
                PlayAnim(nextAnim, nextFade);
            }
        }

        public bool IsPlayingLockedAnim => _isPlayingLockedAnim;

        public string CurrentAnim => _currentAnim;

        public void ForceUnlock()
        {
            if (_lockCoroutine != null) StopCoroutine(_lockCoroutine);
            _isPlayingLockedAnim = false;
            _animQueue.Clear();
        }

        public void SetParam(string name, float value) =>
            animator?.SetFloat(GetHash(name), value);

        public void SetParamSmooth(string name, float target, ref float current,
                                   ref float smoothVel, float smoothTime)
        {
            if (animator == null) return;
            current = Mathf.SmoothDamp(current, target, ref smoothVel, smoothTime);
            animator.SetFloat(GetHash(name), current);
        }

        public void SetParam(string name, bool value) =>
            animator?.SetBool(GetHash(name), value);

        public void SetParam(string name, int value) =>
            animator?.SetInteger(GetHash(name), value);

        public void TriggerParam(string name) =>
            animator?.SetTrigger(GetHash(name));

        public float GetParam(string name) =>
            animator != null ? animator.GetFloat(GetHash(name)) : 0f;

        public bool GetParamBool(string name) =>
            animator != null && animator.GetBool(GetHash(name));

        public static void DriveRigWeight(MultiAimConstraint rig, float target,
                                          ref float current, ref float vel,
                                          float smoothTime, float deltaTime)
        {
            if (rig == null) return;
            current = Mathf.SmoothDamp(current, target, ref vel, smoothTime, float.MaxValue, deltaTime);
            rig.weight = current;
        }

        public static void DriveRigWeight(MultiRotationConstraint rig, float target,
                                          ref float current, ref float vel,
                                          float smoothTime, float deltaTime)
        {
            if (rig == null) return;
            current = Mathf.SmoothDamp(current, target, ref vel, smoothTime, float.MaxValue, deltaTime);
            rig.weight = current;
        }

        public static void DriveRigWeight(TwoBoneIKConstraint rig, float target,
                                          ref float current, ref float vel,
                                          float smoothTime, float deltaTime)
        {
            if (rig == null) return;
            current = Mathf.SmoothDamp(current, target, ref vel, smoothTime, float.MaxValue, deltaTime);
            rig.weight = current;
        }

        public int GetHash(string paramName)
        {
            if (!_paramHashCache.TryGetValue(paramName, out int hash))
            {
                hash = Animator.StringToHash(paramName);
                _paramHashCache[paramName] = hash;
            }
            return hash;
        }

        public float AutoDetectClipLength(string clipName, float fallback = 0.5f)
        {
            if (animator == null || animator.runtimeAnimatorController == null)
                return fallback;

            var clips = animator.runtimeAnimatorController.animationClips;
            for (int i = 0; i < clips.Length; i++)
            {
                if (clips[i].name == clipName)
                    return clips[i].length;
            }
            return fallback;
        }

        public bool IsPlayingState(string stateName, int layer = 0)
        {
            if (animator == null) return false;
            var info = animator.GetCurrentAnimatorStateInfo(layer);
            return info.IsName(stateName);
        }

        public float GetCurrentStateNormalizedTime(int layer = 0)
        {
            if (animator == null) return 0f;
            return animator.GetCurrentAnimatorStateInfo(layer).normalizedTime % 1f;
        }
    }
}

