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

using GPhys.Abstracts;
using System;
using GPhys.Types.Maps.GoldSrc;
using UnityEngine.AI;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace GPhys.Types.Objects.Insect
{
    public class Roach : GNPC
    {
        private static AudioClip[] _WalkSoundsClips;
        internal static AudioClip[] WalkSounds => _WalkSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("rch_walk"),
        };
        private static AudioClip[] _SmashSoundsClips;
        internal static AudioClip[] SmashSounds => _SmashSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("rch_smash"),
        };
        private static AudioClip[] _DeathSoundsClips;
        internal static AudioClip[] DeathSounds => _DeathSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("rch_die"),
        };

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

        [Range(0f, 1f)] public float brightLightThreshold = .8f;

        private NavMeshAgent agent;
        private NavMeshPath path;
        private GoldSrcLighting mapLighting;
        private float nextLightRoute;
        private float nextBehavior;
        internal void ConfigureMapLighting(GoldSrcLighting lighting) => mapLighting = lighting;
        private bool hasDestination = false;
        private float lastLightLevel = -1f;
        private float nextSmellTime = 0f;
        private float lastSoundTime = -100f;
        private float lastLookTime = 0f;
        private float eatEndTime = 0f;

        private const float LookInterval = 0.3f;
        private const float SoundInterval = 5f;
        private const float SmellInterval = 2f;
        private const float MinDestinationDistance = 2f;
        private const float MaxDestinationDistance = 8f;

        private static readonly List<GNPC> cachedNPCs = new List<GNPC>(32);
        private static float lastNPCCacheTime = -100f;
        private const float NpcCacheInterval = 3.0f;

        private string currentAnimation = "";

        protected override void InitializeGNPC()
        {
            maxHealth = 1f;
            isDangerous = false;

            if (!TryGetComponent(out rb)) rb = gameObject.AddComponent<Rigidbody>();

            if (!TryGetComponent(out audioSource)) audioSource = gameObject.AddComponent<AudioSource>();

            animator = GetComponentInChildren<Animator>();
            bodyCollider = GetComponent<Collider>();

            agent = GetComponent<NavMeshAgent>();
            if (!agent)
            {
                agent = gameObject.AddComponent<NavMeshAgent>();
                agent.enabled = false;
                agent.agentTypeID = 0;
                agent.radius = .08f;
                agent.height = .5f;
            }
            agent.enabled = false;
            agent.speed = walkSpeed;
            agent.acceleration = 9f;
            agent.angularSpeed = turnSpeed;
            agent.stoppingDistance = .08f;
            path = new NavMeshPath();
            if (animator) animator.applyRootMotion = false;

            gameObject.layer = 18;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

            GameObject squashColliderObj = new GameObject("SquashCollider");
            squashColliderObj.transform.SetParent(transform, false);
            squashColliderObj.layer = gameObject.layer;
            BoxCollider squashCollider = squashColliderObj.AddComponent<BoxCollider>();
            squashCollider.isTrigger = true;
            if (bodyCollider is SphereCollider bodySphere)
            {
                squashCollider.size = new Vector3(bodySphere.radius * 2f, bodySphere.radius * 1.5f, bodySphere.radius * 2f);
                squashCollider.center = bodySphere.center;
            }
            squashColliderObj.AddComponent<SquashCollider>().roach = this;

            PlayAnimation("roach_idle");
            base.InitializeGNPC();
        }

        protected override void Think()
        {
            if (isDead)
                return;

            if (Time.time < nextBehavior) return;
            nextBehavior = Time.time + .2f;
            if (!EnsureOnNavMesh()) return;

            ObserveLighting();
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

        }

        private void HandleIdleOrEating()
        {
            if (currentState == State.Eating && Time.time >= eatEndTime)
            {
                ChangeState(State.Idle);
                return;
            }

            if (Time.time >= lastLookTime + LookInterval && Random.value < 0.25f)
            {
                LookForThreats();
                lastLookTime = Time.time;
            }

            if (currentState == State.Idle)
            {
                if (Time.time >= nextSmellTime)
                {
                    CheckForFood();
                    nextSmellTime = Time.time + SmellInterval;
                }

                if (!hasDestination && Random.value < 0.007f)
                {
                    ChangeState(State.Bored);
                    SetRandomDestination(State.Bored);
                }
            }
        }

        private void ObserveLighting()
        {
            bool sampledMap = TrySampleMapBrightness(transform.position, out float brightness);
            if (!sampledMap) brightness = GetCurrentLightLevel();
            if (currentState == State.ScaredByLight)
            {
                if (sampledMap ? brightness < brightLightThreshold - .1f : brightness <= lastLightLevel)
                {
                    StopMoving();
                    ChangeState(State.Idle);
                    lastLightLevel = brightness;
                }
                return;
            }

            if (sampledMap ? brightness >= brightLightThreshold : lastLightLevel >= 0f && brightness > lastLightLevel + lightSensitivity)
            {
                StopMoving();
                ChangeState(State.ScaredByLight);
                nextLightRoute = 0f;
            }
            else lastLightLevel = brightness;
        }

        private void HandleScaredByLight()
        {
            if (IsMoving() || Time.time < nextLightRoute) return;
            nextLightRoute = Time.time + .8f;
            SetRandomDestination(State.ScaredByLight);
        }

        private void HandleMovingStates()
        {
            if (IsMoving()) return;
            bool reached = hasDestination && agent.pathStatus == NavMeshPathStatus.PathComplete &&
                agent.remainingDistance <= agent.stoppingDistance + .05f;
            StopMoving();
            if (reached && currentState == State.SmellFood)
            {
                ChangeState(State.Eating);
                eatEndTime = Time.time + Random.Range(3f, 8f);
                nextSmellTime = Time.time + Random.Range(30f, 45f);
            }
            else ChangeState(State.Idle);
        }

        private bool IsMoving() => hasDestination &&
            (agent.pathPending || agent.hasPath && agent.pathStatus == NavMeshPathStatus.PathComplete &&
                agent.remainingDistance > agent.stoppingDistance + .05f);

        private void StopMoving()
        {
            hasDestination = false;
            if (agent && agent.isOnNavMesh) agent.ResetPath();
        }

        private bool EnsureOnNavMesh()
        {
            if (agent.isOnNavMesh) return true;
            var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
            if (!NavMesh.SamplePosition(transform.position, out var hit, .65f, filter) ||
                Mathf.Abs(hit.position.y - transform.position.y) > .4f) return false;
            rb.collisionDetectionMode = CollisionDetectionMode.Discrete;
            rb.isKinematic = true;
            rb.position = hit.position;
            transform.position = hit.position;
            agent.enabled = true;
            return agent.isOnNavMesh || agent.Warp(hit.position);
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
                nextSmellTime = Time.time + Random.Range(30f, 45f);
            }
        }

        private void CheckForFood()
        {
            if (ScentManager.cachedScents == null) return;
            foreach (var scent in ScentManager.cachedScents)
            {
                if (!scent || scent.ScentKind is not (ScentManager.Scents.Meat or ScentManager.Scents.SmellFood or ScentManager.Scents.Gib))
                    continue;
                Vector3 offset = scent.transform.position - transform.position;
                if (offset.sqrMagnitude > foodDetectionRange * foodDetectionRange || Mathf.Abs(offset.y) > 1f ||
                    !SetDestination(scent.transform.position)) continue;
                ChangeState(State.SmellFood);
                return;
            }
        }

        public override void HandleForceChangeState(string newState)
        {
            if (Enum.TryParse<State>(newState, out State parsedState))
            {
                ChangeState(parsedState);
            }
        }

        private void SetRandomDestination(State reason)
        {
            Vector3 best = default;
            float bestBrightness = float.PositiveInfinity;
            bool seekShade = reason == State.ScaredByLight && TrySampleMapBrightness(transform.position, out _);
            for (int attempt = 0; attempt < 10; attempt++)
            {
                var direction = Random.insideUnitCircle.normalized;
                float distance = Random.Range(MinDestinationDistance, MaxDestinationDistance);
                Vector3 candidate = transform.position + new Vector3(direction.x, 0f, direction.y) * distance;
                if (!TryPath(candidate, out var point)) continue;
                if (!seekShade)
                {
                    hasDestination = agent.SetPath(path);
                    break;
                }
                if (!TrySampleMapBrightness(point, out float brightness) || brightness >= bestBrightness) continue;
                best = point;
                bestBrightness = brightness;
                if (brightness < brightLightThreshold - .1f) break;
            }
            if (bestBrightness < float.PositiveInfinity) SetDestination(best);
            if (hasDestination && Random.value < .1f) PlaySound(walkSounds);
        }

        private bool TryPath(Vector3 destination, out Vector3 point)
        {
            point = destination;
            if (!agent.isOnNavMesh || !NavMesh.SamplePosition(destination, out var hit, .75f, agent.areaMask) ||
                !agent.CalculatePath(hit.position, path) || path.status != NavMeshPathStatus.PathComplete) return false;
            point = hit.position;
            return true;
        }

        private bool SetDestination(Vector3 destination) =>
            TryPath(destination, out _) && (hasDestination = agent.SetPath(path));

        protected internal override float PossessedGroundSpeed(float speed, bool sprint) => walkSpeed;

        protected override void Update()
        {
            base.Update();
            if (!agent || !agent.isOnNavMesh || isDead) return;
            agent.isStopped = !canThink;
            PlayAnimation(agent.velocity.sqrMagnitude > .01f ? "roach_walk" : "roach_idle");
        }

        private bool TrySampleMapBrightness(Vector3 position, out float brightness)
        {
            brightness = 0f;
            return mapLighting && mapLighting.TrySampleGroundBrightness(position, out brightness);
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
            if (Time.time - lastNPCCacheTime > NpcCacheInterval)
            {
                cachedNPCs.Clear();
                var npcs = GNPC.TargetableNPCs;
                cachedNPCs.AddRange(npcs);
                lastNPCCacheTime = Time.time;
            }
        }

        private void ChangeState(State newState)
        {
            if (currentState == newState)
                return;

            currentState = newState;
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

            if (Time.time - lastSoundTime > SoundInterval)
            {
                AudioClip clip = clips[Random.Range(0, clips.Length)];
                if (clip != null)
                {
                    audioSource.pitch = Random.Range(0.8f, 1.2f);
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
            StopMoving();
            if (agent) agent.enabled = false;

            PlaySound(smashSounds);

            if (bodyCollider != null)
                bodyCollider.enabled = false;

            if (rb != null)
            {
                if (!rb.isKinematic) rb.linearVelocity = Vector3.zero;
                rb.isKinematic = true;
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

            public void Explode(GameObject other)
            {
                if (roach != null && !roach.isDead)
                {
                    if (GlobalGorillaTransform && other.transform.root == GlobalGorillaTransform.root)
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
