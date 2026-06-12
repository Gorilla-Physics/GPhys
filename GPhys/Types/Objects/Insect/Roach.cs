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

using GPhys.Abstracts;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace GPhys.Types.Objects.Insect
{
    public class Roach : GNPC
    {
        public override string NpcClass => "Insect";

        private enum State
        {
            Idle,
            Bored,
            ScaredByEntity,
            ScaredByLight,
            SmellFood,
            Eating,
            Dead
        }

        private State currentState = State.Idle;

        public float walkSpeed = 1.2f;
        public float turnSpeed = 120f;
        public float detectionRange = 8f;
        public float foodDetectionRange = 6f;
        public float lightSensitivity = 0.3f;

        public AudioClip[] walkSounds;
        public AudioClip[] deathSounds;
        public AudioClip[] smashSounds;

        public AudioSource audioSource;
        public Animator animator;
        public Rigidbody rb;
        public Collider bodyCollider;
        public Light environmentLight;

        private Vector3 currentDestination;
        private bool hasDestination = false;
        private float lastLightLevel = -1f;
        private bool lightHacked = false;
        private float nextSmellTime = 0f;
        private float lastSoundTime = -100f;
        private float lastLookTime = 0f;
        private float lastStateChangeTime = 0f;
        private float eatEndTime = 0f;

        private readonly float lookInterval = 0.3f;
        private readonly float soundInterval = 5f;
        private readonly float smellInterval = 2f;
        private readonly float minDestinationDistance = 2f;
        private readonly float maxDestinationDistance = 8f;

        private static readonly List<GNPC> cachedNPCs = new List<GNPC>(32);
        private static float lastNPCCacheTime = -100f;
        private static readonly float npcCacheInterval = 3.0f;

        private string currentAnimation = "";

        protected override void Start()
        {
            maxHealth = 1f;
            isDangerous = false;
            base.Start();

            rb = GetComponent<Rigidbody>();
            if (rb == null)
                rb = gameObject.AddComponent<Rigidbody>();

            audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
                audioSource = gameObject.AddComponent<AudioSource>();

            animator = GetComponentInChildren<Animator>();
            bodyCollider = GetComponent<Collider>();

            SetRandomDestination(State.Bored);
            lastStateChangeTime = Time.time;

            this.gameObject.layer = 18;
            // make it so this rigidbody and collider collide with everything
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            bodyCollider.gameObject.layer = 18;

            // create collider
            GameObject squashColliderObj = new GameObject("SquashCollider");
            squashColliderObj.transform.parent = this.transform;
            squashColliderObj.transform.localPosition = Vector3.zero;
            squashColliderObj.transform.localRotation = Quaternion.identity;
            BoxCollider squashCollider = squashColliderObj.AddComponent<BoxCollider>();
            squashCollider.isTrigger = true;
            // match bodyCollider (sphere collider)'s size
            SphereCollider bodySphere = bodyCollider as SphereCollider;
            if (bodySphere != null)
            {
                squashCollider.size = new Vector3(bodySphere.radius * 2f, bodySphere.radius * 1.5f, bodySphere.radius * 2f);
                squashCollider.center = bodySphere.center;
            }
            SquashCollider squashColliderScript = squashColliderObj.AddComponent<SquashCollider>();
            squashColliderScript.roach = this;

            PlayAnimation("roach_idle");
        }

        protected override void Think()
        {
            if (isDead)
                return;

            if (!lightHacked)
            {
                lightHacked = true;
                lastLightLevel = GetCurrentLightLevel();
                SetNextThink(1f);
                return;
            }

            if (lastLightLevel < 0)
            {
                lastLightLevel = GetCurrentLightLevel();
            }

            UpdateNPCCache();
            UpdateBehavior();
        }

        private void UpdateBehavior()
        {
            switch (currentState)
            {
                case State.Idle:
                case State.Eating:
                    HandleIdleOrEating();
                    break;

                case State.ScaredByLight:
                    HandleScaredByLight();
                    break;

                case State.Bored:
                case State.ScaredByEntity:
                case State.SmellFood:
                    HandleMovingStates();
                    break;
            }

            UpdateMovement();
        }

        private void HandleIdleOrEating()
        {
            if (currentState == State.Eating && Time.time >= eatEndTime)
            {
                ChangeState(State.Idle);
                return;
            }

            if (Time.time >= lastLookTime + lookInterval && UnityEngine.Random.value < 0.25f)
            {
                LookForThreats();
                lastLookTime = Time.time;
            }

            if (currentState == State.Idle)
            {
                float currentLight = GetCurrentLightLevel();
                if (currentLight > lastLightLevel + lightSensitivity)
                {
                    ChangeState(State.ScaredByLight);
                    SetRandomDestination(State.ScaredByLight);
                    return;
                }

                if (Time.time >= nextSmellTime)
                {
                    CheckForFood();
                    nextSmellTime = Time.time + smellInterval;
                }

                if (!hasDestination && UnityEngine.Random.value < 0.007f)
                {
                    ChangeState(State.Bored);
                    SetRandomDestination(State.Bored);
                }
            }
        }

        private void HandleScaredByLight()
        {
            float currentLight = GetCurrentLightLevel();
            if (currentLight <= lastLightLevel)
            {
                ChangeState(State.Idle);
                lastLightLevel = currentLight;
                hasDestination = false;
            }
        }

        private void HandleMovingStates()
        {
            if (hasDestination)
            {
                float distanceToDestination = Vector3.Distance(transform.position, currentDestination);
                if (distanceToDestination <= 0.5f)
                {
                    hasDestination = false;

                    if (currentState == State.SmellFood)
                    {
                        ChangeState(State.Eating);
                        eatEndTime = Time.time + UnityEngine.Random.Range(3f, 8f);
                        nextSmellTime = Time.time + UnityEngine.Random.Range(30f, 45f);
                    }
                    else
                    {
                        ChangeState(State.Idle);
                    }

                    lastLightLevel = GetCurrentLightLevel();
                }
            }
            else
            {
                ChangeState(State.Idle);
            }
        }

        private void LookForThreats()
        {
            UpdateNPCCache();

            bool foundThreat = false;
            Vector3 roachPos = transform.position;

            if (GlobalGorillaTransform != null)
            {
                float distSqr = (GlobalGorillaTransform.position - roachPos).sqrMagnitude;
                if (distSqr <= detectionRange * detectionRange)
                {
                    foundThreat = true;
                }
            }

            for (int i = 0; i < cachedNPCs.Count; i++)
            {
                var npc = cachedNPCs[i];
                if (npc == null || npc == this || npc.IsDead)
                    continue;

                if (npc.IsDangerous)
                {
                    float distSqr = (npc.transform.position - roachPos).sqrMagnitude;
                    if (distSqr <= detectionRange * detectionRange)
                    {
                        foundThreat = true;
                        break;
                    }
                }
            }

            if (foundThreat)
            {
                ChangeState(State.ScaredByEntity);
                SetRandomDestination(State.ScaredByEntity);
                nextSmellTime = Time.time + UnityEngine.Random.Range(30f, 45f);
            }
        }

        private void CheckForFood()
        {
            if (ScentManager.cachedScents != null)
            {
                foreach (var scent in ScentManager.cachedScents)
                {
                    if (scent == null)
                        continue;

                    if (scent.ScentKind == ScentManager.Scents.Meat ||
                        scent.ScentKind == ScentManager.Scents.SmellFood ||
                        scent.ScentKind == ScentManager.Scents.Gib)
                    {
                        float distance = Vector3.Distance(transform.position, scent.transform.position);
                        if (distance <= foodDetectionRange)
                        {
                            if (Mathf.Abs(scent.transform.position.y - transform.position.y) <= 1f)
                            {
                                ChangeState(State.SmellFood);
                                SetDestination(scent.transform.position + Vector3.right * UnityEngine.Random.Range(-0.5f, 0.5f) + Vector3.forward * UnityEngine.Random.Range(-0.5f, 0.5f));
                                return;
                            }
                        }
                    }
                }
            }
        }

        public override void HandleForceChangeState(string newState)
        {
            // find the state enum value
            if (Enum.TryParse<State>(newState, out State parsedState))
            {
                ChangeState(parsedState);
            }
        }

        private void SetRandomDestination(State reason)
        {
            Vector3 randomDir;
            float distance;
            Vector3 destination;
            int attempts = 0;

            do
            {
                randomDir = new Vector3(
                    UnityEngine.Random.Range(-1f, 1f),
                    0f,
                    UnityEngine.Random.Range(-1f, 1f)
                ).normalized;

                distance = UnityEngine.Random.Range(minDestinationDistance, maxDestinationDistance);
                destination = transform.position + randomDir * distance;
                attempts++;
            }
            while ((destination - transform.position).magnitude < minDestinationDistance && attempts < 10);

            SetDestination(destination);

            if (UnityEngine.Random.value < 0.1f)
            {
                PlaySound(walkSounds);
            }
        }

        private void SetDestination(Vector3 destination)
        {
            currentDestination = destination;
            hasDestination = true;
        }

        private void UpdateMovement()
        {
            if (!hasDestination || isDead)
            {
                if (rb != null)
                    rb.velocity = new Vector3(0, rb.velocity.y, 0);
                return;
            }

            Vector3 direction = (currentDestination - transform.position).normalized;
            direction.y = 0;

            if (direction.magnitude > 0.1f)
            {
                Quaternion targetRotation = Quaternion.LookRotation(direction);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, turnSpeed * Time.deltaTime);

                if (rb != null)
                {
                    Vector3 velocity = transform.forward * walkSpeed;
                    velocity.y = rb.velocity.y;
                    rb.velocity = velocity;
                }

                PlayAnimation("roach_walk");
            }
            else
            {
                if (rb != null)
                    rb.velocity = new Vector3(0, rb.velocity.y, 0);
                PlayAnimation("roach_idle");
            }
        }

        private float GetCurrentLightLevel()
        {
            if (environmentLight != null)
            {
                float distance = Vector3.Distance(transform.position, environmentLight.transform.position);
                return environmentLight.intensity / (distance + 1f);
            }
            return 0.5f;
        }

        private static void UpdateNPCCache()
        {
            if (Time.time - lastNPCCacheTime > npcCacheInterval)
            {
                cachedNPCs.Clear();
                var npcs = Plugin.SpawnedGNPCs_GNPCType;
                cachedNPCs.AddRange(npcs);
                lastNPCCacheTime = Time.time;
            }
        }

        private void ChangeState(State newState)
        {
            if (currentState == newState)
                return;

            currentState = newState;
            lastStateChangeTime = Time.time;
        }

        private void PlayAnimation(string animationName)
        {
            if (currentAnimation == animationName || animator == null)
                return;

            animator.CrossFade(animationName, 0.1f);
            currentAnimation = animationName;
        }

        private void PlaySound(AudioClip[] clips)
        {
            if (clips == null || clips.Length == 0 || audioSource == null)
                return;

            if (Time.time - lastSoundTime > soundInterval)
            {
                AudioClip clip = clips[UnityEngine.Random.Range(0, clips.Length)];
                if (clip != null)
                {
                    audioSource.pitch = UnityEngine.Random.Range(0.8f, 1.2f);
                    audioSource.PlayOneShot(clip);
                    lastSoundTime = Time.time;
                }
            }
        }

        public override string GetCurrentState()
        {
            return currentState.ToString();
        }

        protected override void HandleStateChange()
        {
        }

        protected override void OnDie()
        {
            currentState = State.Dead;
            hasDestination = false;

            PlaySound(smashSounds);

            if (bodyCollider != null)
                bodyCollider.enabled = false;

            if (rb != null)
            {
                rb.isKinematic = true;
                rb.velocity = Vector3.zero;
            }

            BloodSystem.SplashBlood(transform.position, 0.2f);

            ScentManager.CreateScent(
                ScentManager.ScentType.Position,
                ScentManager.Scents.DeadBody,
                transform.position,
                1f,
                30,
                true
            );

            if (transform.childCount > 0)
                transform.GetChild(0).gameObject.SetActive(false);

            Destroy(gameObject, 3f);
        }

        protected override void OnTakeDamage(float damage)
        {
            if (isDead)
                return;
            Die();
        }

        public class SquashCollider : MonoBehaviour
        {
            public Roach roach;

            public void OnTriggerEnter(Collider other)
            {
                Explode(other.gameObject);
            }

            public void Update()
            {
                // check for overlapping colliders
                Collider[] colliders = Physics.OverlapBox(transform.position, transform.localScale * 0.5f);
                for (int i = 0; i < colliders.Length; i++)
                {
                    Explode(colliders[i].gameObject);
                }
            }

            public void Explode(GameObject other)
            {
                if (roach != null && !roach.isDead)
                {
                    if (other.transform.root == GlobalGorillaTransform.root)
                    {
                        BloodSystem.SplashBlood(roach.transform.position);
                        roach.TakeDamage(roach.maxHealth * 10f, LocalNickname());
                    }
                    else if (other.GetComponent<GNPC>() != null)
                    {
                        var npc = other.GetComponent<GNPC>();
                        if (npc.IsDangerous)
                        {
                            BloodSystem.SplashBlood(roach.transform.position);
                            roach.TakeDamage(roach.maxHealth * 10f, npc.GetType().Name);
                        }
                    }
                }
            }
        }
    }
}
