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
using GPhys.Abstracts;

using GPhys.Abstracts;

using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace GPhys.Types.Objects
{
    public class XenPlantLight : GNPC
    {
        private static AudioClip[] _ActivationSoundsClips;
        internal static AudioClip[] ActivationSounds => _ActivationSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("xpl_activation1"),
            GSounds.Get("xpl_activation2"),
            GSounds.Get("xpl_activation3"),
        };
        private static AudioClip[] _AmbientSoundsClips;
        internal static AudioClip[] AmbientSounds => _AmbientSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("xpl_ambient1"),
            GSounds.Get("xpl_ambient2"),
            GSounds.Get("xpl_ambient3"),
        };

        public override string NpcClass => "Friendly";

        private enum State
        {
            Idle,
            Crouch,
            CrouchIdle,
            Stand,
            Dead
        }

        private State currentState = State.Idle;

        public float triggerRange = 5f;
        public float hideTime = 5f;
        public float lightIntensity = 5.7432f;
        public Color lightColor = new Color(191f, 110f, 48f);
        public float lightRange = 10f;

        public AudioClip[] ambientSounds;
        public AudioClip[] activationSounds;

        public SkinnedMeshRenderer plantMesh;

        public Animator animator;
        public AudioSource audioSource;
        public Collider triggerCollider;

        private float hideEndTime = 0f;
        private bool isPlayerNearby = false;
        private Transform playerTransform;

        private const string ANIM_IDLE = "xenplant_idle";
        private const string ANIM_CROUCH = "xenplant_crouch";
        private const string ANIM_CROUCH_IDLE = "xenplant_crouch_idle";
        private const string ANIM_STAND = "xenplant_stand";
        private const string ANIM_DEATH = "xenplant_death";

        public static List<Transform> sharedPotentialTargets = new List<Transform>(16);
        private static float lastGlobalTargetScanTime = -100f;
        private static readonly float globalTargetScanInterval = 1.0f;

        private float triggerRangeSqr;

        protected override void Start()
        {
            maxHealth = 30f;
            isDangerous = false;
            base.Start();

            triggerRangeSqr = triggerRange * triggerRange;

            animator = GetComponentInChildren<Animator>();
            audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
                audioSource = gameObject.AddComponent<AudioSource>();

            if (plantMesh == null)
            {
                plantMesh = GetComponentInChildren<SkinnedMeshRenderer>();
            }

            triggerCollider = GetComponent<Collider>();
            if (triggerCollider == null)
            {
                var sphereCollider = gameObject.AddComponent<SphereCollider>();
                sphereCollider.isTrigger = true;
                sphereCollider.radius = triggerRange;
                triggerCollider = sphereCollider;
            }

            ConfigureAudioSource();

            if (animator != null)
            {
                animator.speed = UnityEngine.Random.Range(0.7f, 1.4f);
                animator.Play(ANIM_IDLE, 0, UnityEngine.Random.Range(0f, 1f));
            }

            LightOn();
            StartNamedCoroutine("AmbientSounds", AmbientSoundRoutine());
        }

        private void ConfigureLight()
        {
        }

        private void ConfigureAudioSource()
        {
            audioSource.spatialBlend = 1f;
            audioSource.rolloffMode = AudioRolloffMode.Linear;
            audioSource.maxDistance = triggerRange * 2f;
            audioSource.volume = 0.6f;
        }

        protected override void Think()
        {
            if (isDead)
                return;

            UpdateGlobalTargetCache();
            UpdatePlayerDetection();
            UpdateState();
            HandleCurrentState();
        }

        private static void UpdateGlobalTargetCache()
        {
            if (Time.time - lastGlobalTargetScanTime < globalTargetScanInterval)
                return;

            sharedPotentialTargets.Clear();

            if (GTPlayer.Instance != null && GlobalGorillaTransform != null)
            {
                sharedPotentialTargets.Add(GlobalGorillaTransform);
            }

            lastGlobalTargetScanTime = Time.time;
        }

        private void UpdatePlayerDetection()
        {
            bool wasPlayerNearby = isPlayerNearby;
            isPlayerNearby = false;
            playerTransform = null;

            for (int i = 0; i < sharedPotentialTargets.Count; i++)
            {
                var target = sharedPotentialTargets[i];
                if (target == null)
                    continue;

                float distSqr = (transform.position - target.position).sqrMagnitude;
                if (distSqr <= triggerRangeSqr)
                {
                    isPlayerNearby = true;
                    playerTransform = target;
                    break;
                }
            }

            if (isPlayerNearby && !wasPlayerNearby)
            {
                OnPlayerEnter();
            }
        }

        private void OnPlayerEnter()
        {
            hideEndTime = Time.time + hideTime;
            if (currentState == State.Idle || currentState == State.Stand)
            {
                ChangeState(State.Crouch);
            }
        }

        private void UpdateState()
        {
            switch (currentState)
            {
                case State.Idle:
                    break;

                case State.Crouch:
                    break;

                case State.CrouchIdle:
                    if (Time.time >= hideEndTime)
                    {
                        ChangeState(State.Stand);
                    }
                    break;

                case State.Stand:
                    break;
            }
        }

        private void ChangeState(State newState)
        {
            if (currentState == newState)
                return;

            currentState = newState;
            HandleStateChange();
        }

        public override void HandleForceChangeState(string newState)
        {
            // which state did they mean
            if (Enum.TryParse<State>(newState, out State parsedState))
            {
                ChangeState(parsedState);
            }
        }

        protected override void HandleStateChange()
        {
            switch (currentState)
            {
                case State.Idle:
                    PlayAnim(ANIM_IDLE);
                    break;

                case State.Crouch:
                    PlayAnim(ANIM_CROUCH);
                    PlaySound(activationSounds);
                    break;

                case State.CrouchIdle:
                    PlayAnim(ANIM_CROUCH_IDLE);
                    LightOff();
                    break;

                case State.Stand:
                    PlayAnim(ANIM_STAND);
                    LightOn();
                    PlaySound(activationSounds);
                    break;

                case State.Dead:
                    PlayAnim(ANIM_DEATH);
                    LightOff();
                    break;
            }
        }

        private void HandleCurrentState()
        {
            if (animator != null && IsAnimationComplete())
            {
                switch (currentState)
                {
                    case State.Crouch:
                        ChangeState(State.CrouchIdle);
                        break;

                    case State.Stand:
                        ChangeState(State.Idle);
                        break;
                }
            }
        }

        private bool IsAnimationComplete()
        {
            if (animator == null)
                return true;

            var stateInfo = animator.GetCurrentAnimatorStateInfo(0);
            return stateInfo.normalizedTime >= 1.0f && !animator.IsInTransition(0);
        }

        private bool possessedLightOn = true;
        protected internal override float PossessedAttackInterval => .65f;

        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            if (reload) return false;
            possessedLightOn = !possessedLightOn;
            if (possessedLightOn) LightOn();
            else LightOff();
            return true;
        }

        private void LightOn()
        {
            plantMesh.material.SetColor("_EmissionColor", lightColor * lightIntensity);
        }

        private void LightOff()
        {
            plantMesh.material.SetColor("_EmissionColor", Color.black);
        }

        private void PlayAnim(string animName)
        {
            if (animator != null && !string.IsNullOrEmpty(animName))
            {
                animator.CrossFade(animName, 0.2f);
            }
        }

        private void PlaySound(AudioClip[] clips)
        {
            if (clips == null || clips.Length == 0 || audioSource == null)
                return;

            AudioClip clip = clips[UnityEngine.Random.Range(0, clips.Length)];
            if (clip != null)
            {
                audioSource.PlayOneShot(clip);
            }
        }

        private IEnumerator AmbientSoundRoutine()
        {
            while (!isDead)
            {
                yield return new WaitForSeconds(UnityEngine.Random.Range(10f, 20f));

                if (currentState == State.Idle && UnityEngine.Random.value < 0.2f)
                {
                    PlaySound(ambientSounds);
                }
            }
        }

        public override void TakeDamage(float damage)
        {
            OnPlayerEnter();
            base.TakeDamage(damage);
        }

        protected override void OnTakeDamage(float damage)
        { }

        protected override void OnDie()
        {
            currentState = State.Dead;
            LightOff();
            StopNamedCoroutine("AmbientSounds");

            if (triggerCollider != null)
                triggerCollider.enabled = false;

            StartNamedCoroutine("Death", DeathSequence());
        }

        private IEnumerator DeathSequence()
        {
            PlayAnim(ANIM_DEATH);
            yield return new WaitForSeconds(3f);
            // dont destroy, just stay dead, plants dont work like that
        }

        public override string GetCurrentState()
        {
            return currentState.ToString();
        }

        private void OnTriggerEnter(Collider other)
        {
            if (other.transform.root == GorillaTagger.Instance.transform.root)
            {
                OnPlayerEnter();
            }
        }
    }
}
