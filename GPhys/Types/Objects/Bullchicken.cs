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
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.AI;
using GPhys.Types.Maps.GoldSrc;

namespace GPhys.Types.Objects
{
    public class Bullchicken : GNPC
    {
        public class SquidSpit : TempEntity
        {
            public Rigidbody body;
            public ParticleSystem loop;
            public ParticleSystem hit;
            public Vector3 velocity;
            public Vector3 targetPosition;
            public bool didMiss = false;
            private float initialDistanceToTarget;
            private float timeAlive;
            private bool hasHit;

            private Bullchicken possessedOwner;

            public static void SpawnSpit(bool big, Vector3 position, Vector3 velocity, bool useAddVelocity = false, Vector3 targetPosition = default, Bullchicken possessedOwner = null)
            {
                Quaternion randomRotation = Quaternion.Euler(UnityEngine.Random.Range(0f, 360f), UnityEngine.Random.Range(0f, 360f), UnityEngine.Random.Range(0f, 360f));
                GameObject preCache = Instantiate(PrecacheAsset<GameObject>("Spitball_P"), position, randomRotation);
                SquidSpit spit = preCache.AddComponent<SquidSpit>();
                spit.possessedOwner = possessedOwner;
                if (big)
                {
                    preCache.transform.FindBone("spitball_small").gameObject.SetActive(false);
                    spit.loop = preCache.transform.FindBone("big").GetComponent<ParticleSystem>();
                }
                else
                {
                    preCache.transform.FindBone("spitball_large").gameObject.SetActive(false);
                    spit.loop = preCache.transform.FindBone("small").GetComponent<ParticleSystem>();
                }
                spit.hit = preCache.transform.FindBone("boom").GetComponent<ParticleSystem>();
                spit.body = preCache.GetComponent<Rigidbody>();
                if (!useAddVelocity)
                {
                    spit.body.velocity = velocity;
                }
                else
                {
                    spit.body.AddForce(velocity, ForceMode.VelocityChange); // alternative if velocity stops working, somehow.
                }
                spit.velocity = velocity;
                spit.targetPosition = targetPosition;
                spit.Spawn();
                spit.initialDistanceToTarget = Vector3.Distance(spit.transform.position, targetPosition);
                spit.timeAlive = 0f;
            }

            public override void Start()
            {
                ActiveTempEntities.Add(this);
            }

            public void LateUpdate()
            {
                timeAlive += Time.deltaTime;

                Vector3 toTarget = targetPosition - transform.position;
                float distanceToTarget = toTarget.magnitude;

                bool passedTarget = Vector3.Dot(velocity, toTarget) < 0f;

                didMiss = passedTarget || timeAlive > 5f || distanceToTarget > initialDistanceToTarget + 2f;

                if (!didMiss)
                {
                    float speed = velocity.magnitude;
                    Vector3 toTargetXZ = new Vector3(toTarget.x, 0, toTarget.z);
                    float xz = toTargetXZ.magnitude;
                    float y = toTarget.y;
                    float gravity = Mathf.Abs(Physics.gravity.y);

                    float time = xz / speed;

                    if (time > 0.01f)
                    {
                        Vector3 velocityXZ = toTargetXZ / time;
                        float velocityY = (y + 0.5f * gravity * time * time) / time;
                        velocity = velocityXZ + Vector3.up * velocityY;
                    }
                }
                else
                {
                    velocity += Physics.gravity * Time.deltaTime;
                }
                if (body != null)
                {
                    body.velocity = velocity;
                }
                else
                {
                    Log.Warn($"{nameof(SquidSpit)}: Rigidbody 'body' is null in LateUpdate! This should not happen.");
                }
            }

            public override void Spawn()
            {
                loop.Play();
                base.Spawn();
            }

            public override void Expire()
            {
                Hit();
            }

            public void OnCollisionEnter(Collision collision)
            {
                Hit();
            }

            public void Hit()
            {
                if (hasHit) return;
                hasHit = true;
                loop.transform.parent = null;
                hit.transform.parent = null;
                loop.Stop();
                hit.Play();
                Destroy(gameObject, 0.001f);
                Destroy(loop.gameObject, 5f);
                Destroy(hit.gameObject, 5f);

                float iPitch = RandomFloat(0.9f, 1.10f);

                EmitSound(transform.position, "bc_acid1", 1f, iPitch);

                switch (RandomInt(0, 1))
                {
                    case 0:
                        EmitSound(transform.position, "bc_spithit1", 1f, iPitch);
                        break;
                    case 1:
                        EmitSound(transform.position, "bc_spithit2", 1f, iPitch);
                        break;
                }

                // damage any npcs or the player in a 5 unit radius
                GNPC[] allGNPCs = Plugin.SpawnedGNPCs_GNPCType.ToArray();
                for (int i = 0; i < allGNPCs.Length; i++)
                {
                    GNPC npc = allGNPCs[i];
                    if (npc == null || npc.GetType() == typeof(Bullchicken) || npc.IsDead)
                        continue;
                    float distance = Vector3.Distance(npc.transform.position, transform.position);
                    if (distance <= 5f)
                    {
                        npc.TakeDamage(10f, "Bullchicken");
                    }
                }
                if (possessedOwner)
                    foreach (var head in RetroPlayerTargets.RemoteHeads())
                        if (head && head.position.isCloseTo(transform.position, 5f))
                            RetroPlayerTargets.DamageRemote(head, 10f, "Bullchicken", possessedOwner, GTHealth.DamageType.Acid);
                var player = GlobalGorillaTransform;
                var localPlayer = GorillaLocomotion.GTPlayer.Instance;
                if (player && localPlayer && localPlayer.headCollider) player = localPlayer.headCollider.transform;
                if (player && GTHealth.Instance && player.position.isCloseTo(transform.position, 5f))
                {
                    GTHealth.Instance.Damage(10, GTHealth.DamageType.Acid, "Bullchicken");
                }
            }
        }
        public struct BullchickenSniff
        {
            public ScentManager.Scent scent;
            public Vector3 position;
            public int priority;
        }
        // anything that could feed us
        public ScentManager.Scents[] ScentsWeLike = new ScentManager.Scents[]
        {
            ScentManager.Scents.Meat,
            ScentManager.Scents.Garbage,
            ScentManager.Scents.HumanBlood,
            ScentManager.Scents.AlienBlood,
            ScentManager.Scents.Sweat,
            ScentManager.Scents.DeadBody,
            ScentManager.Scents.SmellFood,
            ScentManager.Scents.DogPheromone,
            ScentManager.Scents.BloodHuman,
            ScentManager.Scents.BloodAlien,
            ScentManager.Scents.Gib
        };

        public override string NpcClass => "Xen-DangerousAll";
        private GoldSrcNpcNavigation mapNavigation;
        private int attackVersion;
        internal bool IsMapPrisoner { get; private set; }
        internal bool MapAIEnabled { get; private set; } = true;

        internal void ConfigureMap(bool prisoner)
        {
            mapNavigation = new GoldSrcNpcNavigation();
            IsMapPrisoner = prisoner;
            isDangerous = !prisoner;
        }

        internal void SetMapAI(bool enabled)
        {
            MapAIEnabled = enabled;
            if (!enabled) InterruptMapCombat();
            else lastLookCheck = Time.time - lookDelay;
        }

        internal void InterruptMapCombat()
        {
            attackVersion++;
            if (sniffCoroutine != null) StopCoroutine(sniffCoroutine);
            if (eatCoroutine != null) StopCoroutine(eatCoroutine);
            sniffCoroutine = eatCoroutine = null;
            currentTarget = null;
            currentState = State.Patrol;
            isFlanking = false;
            currentTargetLookAt = Vector3.zero;
            canMove = true;
            if (agent && agent.isOnNavMesh) agent.ResetPath();
        }

        private bool CanAct => !IsDead && !disableThinking && MapAIEnabled && !IsMapPrisoner;

        private static bool IsLocalPlayer(Transform target) =>
            target && (GameBindings.IsPlayer(target.gameObject) || target == GlobalGorillaTransform);

        private static Vector3 TargetPoint(Transform target, bool map) =>
            map && target.GetComponent<GNPC>() ? target.position + Vector3.up * .45f : target.position;

        private Vector3 SpitOrigin => NPCModelData?.GetPointPosition("spit") ?? (transform.position + Vector3.up * .65f);

        public enum State
        {
            Patrol,
            Investigate,
            Eating,
            Hunt, // has a target, chasing it
        }
        public State currentState = State.Patrol;

        public Animator animator;
        public NavMeshAgent agent;
        public bool canMove = true;

        public float walkSpeed = 3f;
        public float runSpeed = 4f;
        public bool isRunning = false;

        public bool canRotate = true;

        public Transform currentTarget;

        public enum FollowPathType
        {
            Default,
            LookAtTarget,
            LookAtDestination,
            HandledElsewhere
        }
        public FollowPathType followPathType = FollowPathType.Default;
        private float guardCurrentYaw;
        private float guardTargetYaw;
        private float guardTurnVelocity;
        public AnimationCurve turnSpeedCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);
        public float turnSpeed = 3.2f;
        public Vector3 targetLookat;
        public AudioSource source;

        public BullchickenSniff highestPrioritySniff;
        public BullchickenSniff[] otherSniffs;

        protected override void Start()
        {
            CreateData(
                new NPCModelData(
                    "bullchicken",
                    new NPCModelData.AttachPoint[]
                    {
                        new NPCModelData.AttachPoint("spit", "Bullsquid.Head_Bone1", new Vector3(-0.2047f, 0.0201f, 0f), Vector3.zero)
                    },
                    transform.GetChild(0)
                )
            );
            maxHealth = 40f;
            currentHealth = maxHealth;

            animator = GetComponentInChildren<Animator>();
            agent = GetComponent<NavMeshAgent>();
            agent.updateRotation = false;
            agent.autoBraking = false;
            agent.stoppingDistance = 0.5f;
            if (mapNavigation != null && !agent.isOnNavMesh &&
                NavMesh.SamplePosition(transform.position, out var ground, 1.5f, NavMesh.AllAreas))
                agent.Warp(ground.position);
            source = GetComponent<AudioSource>();
            this.RagdollCounterpart = Plugin.Instance.BullsquidCounterpart;
            this.CustomRagdollManag += (gameobject) =>
            {
                GameObject obj = (GameObject)gameobject;
                Rigidbody baseRB = transform.FindBone("Bullsquid.Body_bone", obj.transform)?.GetComponent<Rigidbody>();
                baseRB.AddForce(agent.velocity, ForceMode.VelocityChange);

                obj.GetComponentsInChildren<SkinnedMeshRenderer>().ForEach((renderer) =>
                {
                    renderer.updateWhenOffscreen = true;
                });
                this.gameObject.GetComponentsInChildren<SkinnedMeshRenderer>().ForEach((renderer) =>
                {
                    renderer.enabled = false;
                });
                Vector3 localVelocity = transform.InverseTransformDirection(agent.velocity);
                float moveX = localVelocity.x / agent.speed;
                float moveZ = localVelocity.z / agent.speed;
                obj.GetComponentInChildren<Animator>().SetFloat("MoveX", moveX);
                obj.GetComponentInChildren<Animator>().SetFloat("MoveZ", moveZ);
                obj.GetComponentInChildren<Animator>().Play(isRunning ? "RunMovement" : "Movement");
                // stay in time with the animator
                obj.GetComponentInChildren<Animator>().playbackTime = animator.playbackTime;
                this.DelayedAction(0.01f, () =>
                {
                    obj.GetComponentInChildren<Animator>().enabled = false;
                });

                Destroy(obj.GetComponent<CapsuleCollider>());
                Destroy(obj.GetComponent<Rigidbody>());
                Destroy(obj.GetComponent<NavMeshAgent>());
            };
            base.Start();
        }

        public override void Gib()
        {
            ForceKill("Explosion");
        }

        protected override void Update()
        {
            base.Update();
            if (!CanAct || !agent || !agent.isOnNavMesh) return;
            if (currentTarget != null)
            {
                targetLookat = currentTarget.position + new Vector3(0, currentTarget.GetComponent<GNPC>() != null ? 0f : -1.15f, 0);
            }

            if (!canMove)
            {
                agent.isStopped = true;
                agent.velocity = Vector3.zero;
                agent.ResetPath();
                agent.destination = transform.position;
            }

            if (canRotate)
            {
                if (followPathType != FollowPathType.HandledElsewhere)
                    agent.updateRotation = false;
                switch (followPathType)
                {
                    case FollowPathType.LookAtTarget:
                        if (currentTarget != null)
                            LookAt(targetLookat, turnSpeed);
                        break;

                    case FollowPathType.LookAtDestination:
                        LookAt(agent.destination, turnSpeed);
                        break;

                    case FollowPathType.HandledElsewhere:
                        agent.updateRotation = true;
                        break;
                }
            }
            UpdateAnimation();
        }

        public void UpdateAnimation()
        {
            if (animator == null || agent == null)
                return;
            Vector3 localVelocity = transform.InverseTransformDirection(agent.velocity);
            float moveX = localVelocity.x / agent.speed;
            float moveZ = localVelocity.z / agent.speed;
            animator.SetFloat("MoveX", moveX, 0.1f, Time.deltaTime);
            animator.SetFloat("MoveZ", moveZ, 0.1f, Time.deltaTime);
        }

        protected internal override float PossessedAttackInterval => 1.2f;

        protected internal override float PossessedGroundSpeed(float speed, bool sprint) => sprint ? runSpeed : walkSpeed;

        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            if (reload || Time.time < possessedAttackUntil) return false;
            var point = PossessionAimPoint(aim, 24f);
            PossessedAttack("Spit", .25f, 1.17f, () =>
            {
                var origin = SpitOrigin;
                float speed = mapNavigation != null ? 25f : 10f;
                if (!CalculateProjectileVelocity(origin, point, speed, out var velocity)) velocity = (point - origin).normalized * speed;
                AttackSound();
                SquidSpit.SpawnSpit(true, origin, velocity, false, point, this);
            });
            return true;
        }

        float possessedAttackUntil;
        protected internal override bool PossessedMovementLocked => Time.time < possessedAttackUntil;

        // teeth or tail, whichever it feels like.
        protected internal override bool UsePossessedSecondary(Vector3 aim)
        {
            if (Time.time < possessedAttackUntil) return true;
            bool tail = UnityEngine.Random.value < .5f;
            PossessedAttack(tail ? "Tailwhip" : "Spit", tail ? .35f : .25f, tail ? 1.05f : 1.17f, () =>
            {
                AttackGrowlSound();
                DamageWhilePossessed(PossessionAimVictim(PossessionAimDirection, 2.5f), tail ? 35f : 25f, GTHealth.DamageType.Slash);
            });
            return true;
        }

        void PossessedAttack(string clip, float hit, float length, Action land)
        {
            possessedAttackUntil = Time.time + length;
            if (animator) animator.CrossFade(clip, .07f);
            this.DelayedAction(hit, () => { if (isBeingMindControlled && !IsDead) land(); });
        }

        public void Spit(int maxSpits = 4)
        {
            if (!CanAct || !canMove || !currentTarget)
                return;
            canMove = false;
            int version = ++attackVersion;
            var target = currentTarget;

            animator.CrossFade("Spit", 0.08f);
            this.DelayedAction(0.25f, () =>
            {
                if (version != attackVersion || !CanAct || !target || (mapNavigation != null && !CanSee(target))) return;
                AttackSound();

                Vector3 spitPosition = SpitOrigin;
                Vector3 targetPosition = TargetPoint(target, mapNavigation != null);
                float spitSpeed = mapNavigation != null ? 25f : 10f;
                int rounds = UnityEngine.Random.Range(2, maxSpits);
                bool hasABigOneSpawned = false;
                for (int i = 0; i < rounds; i++)
                {
                    Vector3 randomOffset = new Vector3(
                        UnityEngine.Random.Range(-0.3f, 0.3f),
                        UnityEngine.Random.Range(-0.3f, 0.3f),
                        UnityEngine.Random.Range(-0.3f, 0.3f)
                    );
                    Vector3 finalTarget = targetPosition + randomOffset;
                    Vector3 spitVelocity;
                    if (!CalculateProjectileVelocity(spitPosition + randomOffset, finalTarget, spitSpeed, out spitVelocity))
                    {
                        spitVelocity = (finalTarget - (spitPosition + randomOffset)).normalized * spitSpeed;
                    }
                    SquidSpit.SpawnSpit(hasABigOneSpawned ? false : true, spitPosition + randomOffset, spitVelocity, false, finalTarget);
                    if (!hasABigOneSpawned)
                        hasABigOneSpawned = true;
                }
            });
            this.DelayedAction(1.17f, () => FinishAttack(version));
        }

        private void FinishAttack(int version)
        {
            if (version != attackVersion || !CanAct) return;
            canMove = true;
            if (isRunning) Run();
            else Walk();
        }

        private bool CalculateProjectileVelocity(Vector3 start, Vector3 end, float speed, out Vector3 velocity)
        {
            velocity = Vector3.zero;
            Vector3 toTarget = end - start;
            Vector3 toTargetXZ = new Vector3(toTarget.x, 0, toTarget.z);

            float y = toTarget.y;
            float xz = toTargetXZ.magnitude;

            float gravity = Mathf.Abs(Physics.gravity.y);
            float speed2 = speed * speed;
            float underSqrt = speed2 * speed2 - gravity * (gravity * xz * xz + 2 * y * speed2);

            if (underSqrt < 0)
                return false;

            float sqrt = Mathf.Sqrt(underSqrt);

            float angle = Mathf.Atan2(speed2 - sqrt, gravity * xz);

            Vector3 dirXZ = toTargetXZ.normalized;
            velocity = dirXZ * Mathf.Cos(angle) * speed + Vector3.up * Mathf.Sin(angle) * speed;
            return true;
        }

        public override bool CanSee(Transform pos)
        {
            if (!pos) return false;
            if (mapNavigation != null)
                return mapNavigation.ClearAttack(transform, pos, SpitOrigin, TargetPoint(pos, true));
            RaycastHit hit;
            Vector3 eyePos = EyePosition();
            Vector3 targetPos = pos.position;
            if (Physics.Raycast(eyePos, (targetPos - eyePos).normalized, out hit, Vector3.Distance(eyePos, targetPos), groundLayer))
            {
                if (hit.transform == pos || hit.transform.root == pos.root)
                    return true;
            }
            else
            {
                // yep, saw them
                return true;
            }
            return false;
        }

        public void Walk()
        {
            if (agent == null || !canMove)
                return;
            agent.speed = walkSpeed;
            animator.CrossFade("Movement", 0.2f);
            isRunning = false;
        }

        public void Run()
        {
            if (agent == null || !canMove)
                return;
            agent.speed = runSpeed;
            animator.CrossFade("RunMovement", 0.2f);
            isRunning = true;
        }

        public void GoToDestination(Vector3 destination, bool estimate = false, bool run = false, FollowPathType type = FollowPathType.Default)
        {
            if (!agent || !agent.isOnNavMesh) return;

            Vector3 final = pathCorner != null ? pathCorner.transform.position : destination;
            if (estimate)
            {
                if (NavMesh.SamplePosition(destination, out NavMeshHit hit, mapNavigation != null ? 2f : 30f, NavMesh.AllAreas))
                {
                    final = hit.position;
                }
                else
                {
                    Log.Warn($"Could not find valid NavMesh position near {destination}");
                    return;
                }
            }

            bool needsStateChange = false;

            if (run && !isRunning)
            {
                Run();
                needsStateChange = true;
            }
            else if (!run && isRunning)
            {
                Walk();
                needsStateChange = true;
            }
            else if (!isRunning && !run)
            {
                Walk();
                needsStateChange = true;
            }

            followPathType = type;

            if (canMove)
            {
                agent.isStopped = false;
                agent.SetDestination(final);
            }
        }

        public void OnGUI()
        {
            return;
            if (GUILayout.Button("Set Target To GlobalGorillaTransform"))
            {
                currentTarget = GlobalGorillaTransform;
            }
            if (GUILayout.Button("Go To Player (Run)"))
            {
                GoToDestination(currentTarget.position, true, true, FollowPathType.LookAtTarget);
            }
            if (GUILayout.Button("Go To Player (Walk)"))
            {
                GoToDestination(currentTarget.position, true, false, FollowPathType.LookAtTarget);
            }
            if (GUILayout.Button("Spit At Player"))
            {
                Spit();
            }
            if (GUILayout.Button("Sniff For Food"))
            {
                Sniff();
            }
            if (GUILayout.Button("Bite"))
            {
                Bite();
            }
            if (GUILayout.Button("Tailwhip"))
            {
                TailWhip();
            }
            if (GUILayout.Button("Hop"))
            {
                Hop();
            }
        }

        public float lastLookCheck = 0f;
        public float lookDelay = 1f;
        public float lastSeenAnyTargets = 0f;
        public float alertSoundDelay = 40f;

        public override Transform Look()
        {
            if (Time.time - lastLookCheck < lookDelay)
                return null;
            lastLookCheck = Time.time;
            // looks for any targets to, yeah.
            // npc check first, closest and lowest health wins, dead get ignored.
            GNPC[] allGNPCs = GNPC.TargetableNPCs.ToArray();
            Transform closest = null;
            float closestDistance = float.MaxValue;
            float lowestHealth = float.MaxValue;
            for (int i = 0; i < allGNPCs.Length; i++)
            {
                GNPC npc = allGNPCs[i];
                if (npc == null || npc.GetType() == typeof(Bullchicken) || npc.IsDead || npc.GetType() == typeof(RetroBullsquid) || npc.GetType() == typeof(RetroHoundeye))
                    continue;
                if (!CanSee(npc.transform))
                {
                    continue;
                }
                float distance = Vector3.Distance(transform.position, npc.transform.position);
                if (distance < closestDistance || (distance == closestDistance && npc.CurrentHealth < lowestHealth))
                {
                    closestDistance = distance;
                    lowestHealth = npc.CurrentHealth;
                    closest = npc.transform;
                }
            }
            Transform player = GlobalGorillaTransform;
            var localPlayer = GorillaLocomotion.GTPlayer.Instance;
            if (player && mapNavigation != null && localPlayer && localPlayer.headCollider)
                player = localPlayer.headCollider.transform;
            if (player != null && CanSee(player))
            {
                float distance = Vector3.Distance(transform.position, player.position);
                float health = GTHealth.Instance ? GTHealth.Instance.currentHealth : 100f;
                if (distance < closestDistance || (distance == closestDistance && health < lowestHealth))
                {
                    closestDistance = distance;
                    lowestHealth = health;
                    closest = player;
                }
            }

            // finally, check all players
            var rigs = GlobalPlayerManager.Instance?.ActiveRigs;
            for (int i = 0; rigs != null && i < rigs.Count; i++)
            {
                VRRig rig = rigs[i];
                if (rig == null || rig.isLocal)
                {
                    continue;
                }

                if (rig.headMesh?.transform == null)
                {
                    continue;
                }

                Transform playerHead = rig.headMesh.transform;
                if (playerHead != null)
                {
                    if (CanSee(playerHead))
                    {
                        float distance = Vector3.Distance(transform.position, playerHead.position);
                        float health = 100; // assumption
                        if (distance < closestDistance || (distance == closestDistance && health < lowestHealth))
                        {
                            closestDistance = distance;
                            lowestHealth = health;
                            closest = playerHead;
                        }
                    }
                }
            }

            if (closest == null)
            {
                if (mapNavigation != null && currentState == State.Hunt) currentTarget = null;
                return null;
            }

            if ((currentState == State.Investigate || currentState == State.Eating) && currentTarget != null)
            {
                if (sniffCoroutine != null)
                {
                    StopCoroutine(sniffCoroutine);
                    sniffCoroutine = null;
                }
                if (eatCoroutine != null)
                {
                    StopCoroutine(eatCoroutine);
                    eatCoroutine = null;
                }
                currentState = State.Hunt;
                if (Time.time - lastSeenAnyTargets > alertSoundDelay)
                {
                    AlertSound();
                    lastSeenAnyTargets = Time.time;
                }
                Hop();
            }

            currentTarget = closest;
            return closest;
        }

        public void IdleSound()
        {
            switch (RandomInt(0, 4))
            {
                case 0:
                    source.EmitSound("bc_idle1", 1f);
                    break;
                case 1:
                    source.EmitSound("bc_idle2", 1f);
                    break;
                case 2:
                    source.EmitSound("bc_idle3", 1f);
                    break;
                case 3:
                    source.EmitSound("bc_idle4", 1f);
                    break;
                case 4:
                    source.EmitSound("bc_idle5", 1f);
                    break;
            }
        }

        public void PainSound()
        {
            float iPitch = RandomFloat(0.85f, 1.20f);
            switch (RandomInt(0, 3))
            {
                case 0:
                    source.EmitSound("bc_pain1", 1f, iPitch);
                    break;
                case 1:
                    source.EmitSound("bc_pain2", 1f, iPitch);
                    break;
                case 2:
                    source.EmitSound("bc_pain3", 1f, iPitch);
                    break;
                case 3:
                    source.EmitSound("bc_pain4", 1f, iPitch);
                    break;
            }
        }

        public void AlertSound()
        {
            float iPitch = RandomFloat(1.40f, 1.60f);
            switch (RandomFloat(0, 1))
            {
                case 0:
                    source.EmitSound("bc_idle1", 1f, iPitch);
                    break;
                case 1:
                    source.EmitSound("bc_idle2", 1f, iPitch);
                    break;
            }
        }

        public void AttackSound()
        {
            switch (RandomInt(0, 1))
            {
                case 0:
                    source.EmitSound("bc_attack2", 1f);
                    break;
                case 1:
                    source.EmitSound("bc_attack3", 1f);
                    break;
            }
        }

        public void AttackGrowlSound()
        {
            switch (RandomInt(0, 1))
            {
                case 0:
                    source.EmitSound("bc_attackgrowl3", 1f);
                    break;
                case 1:
                    source.EmitSound("bc_attackgrowl2", 1f);
                    break;
            }
        }

        public float lastSniffTime = 0;
        public float sniffDelay = 3f;

        private Coroutine sniffCoroutine;
        private Coroutine eatCoroutine;

        public BullchickenSniff Sniff()
        {
            if (!canMove || currentTarget != null)
                return default;

            if (Time.time - lastSniffTime < sniffDelay)
                return default;

            // we're already doing it, why do it again?
            if (currentState == State.Investigate || currentState == State.Eating)
                return default;

            lastSniffTime = Time.time;

            ScentManager.Scent[] scents = ScentManager.cachedScents.ToArray();
            // only the bullchickens. closest wins, plus a bit for how much we like it
            BullchickenSniff highest = new BullchickenSniff();
            for (int i = 0; i < scents.Length; i++)
            {
                ScentManager.Scent scent = scents[i];
                if (scent == null)
                    continue;
                int priority = Array.IndexOf(ScentsWeLike, scent.ScentKind);
                if (priority < 0)
                    continue;
                float distance = Vector3.Distance(transform.position, scent.transform.position);
                if (distance > 30f)
                    continue;
                priority += Mathf.RoundToInt(30f - distance);
                if (priority > highest.priority)
                {
                    highest.scent = scent;
                    highest.position = scent.transform.position;
                    highest.priority = priority;
                }
            }
            // found one? drop everything and go sniff it
            if (highest.scent != null)
            {
                highestPrioritySniff = highest;
                if (sniffCoroutine != null) StopCoroutine(sniffCoroutine);
                sniffCoroutine = StartCoroutine(InvestigateStench(highest));
                return highest;
            }
            return default;
        }

        public IEnumerator InvestigateStench(BullchickenSniff sniff) // its an IEnumerator so other actions get to interrupt it
        {
            if (sniff.scent == null)
                yield break;
            if (!canMove)
                yield break;
            if (currentTarget != null)
                yield break;
            currentState = State.Investigate;
            agent.SetDestination(transform.position); // hold still a sec
            agent.updateRotation = false;
            // lets play a sniff animation first.
            animator.CrossFade("Sniff", 0.06f);
            yield return new WaitForSeconds(1.55f);
            GoToDestination(sniff.position, true, false, FollowPathType.HandledElsewhere);
            // while distance is over 1.5f
            while (Vector3.Distance(transform.position, sniff.position) > 1.5f)
            {
                if (!canMove)
                    yield break;
                if (currentTarget != null)
                    yield break;
                yield return null;
            }
            // then, lets see if what we're close to is a gib or a ragdoll, if so then we munch away!
            Collider[] colliders = Physics.OverlapSphere(transform.position, 1.5f);
            Transform tastiest = null; // just closest, actually.
            float closestDistance = float.MaxValue;
            for (int i = 0; i < colliders.Length; i++)
            {
                Collider col = colliders[i];
                if (col.transform.root.GetComponent<Ragdoll>())
                {
                    float distance = Vector3.Distance(transform.position, col.transform.position);
                    if (distance < closestDistance)
                    {
                        closestDistance = distance;
                        tastiest = col.transform.root;
                    }
                }
                // does any activeGib have it in its instances
                if (GibSystem.activeGibs.Exists(g => g.instance != null && g.instance == col.transform.root.gameObject))
                {
                    float distance = Vector3.Distance(transform.position, col.transform.position);
                    if (distance < closestDistance)
                    {
                        closestDistance = distance;
                        tastiest = col.transform.root;
                    }
                }
            }
            if (tastiest != null)
            {
                currentTarget = tastiest;
                if (eatCoroutine != null) StopCoroutine(eatCoroutine);
                eatCoroutine = StartCoroutine(StartEating(tastiest));
            }
            else
            {
                currentState = State.Patrol;
            }
        }

        public IEnumerator StartEating(Transform consume)
        {
            currentState = State.Eating;
            float eatDuration = 15f; // bigger things take longer to eat
            animator.CrossFade("Eat", 0.1f);
            canMove = false;
            float elapsed = 0f;
            while (elapsed < eatDuration)
            {
                if (currentTarget != null)
                {
                    canMove = true;
                    yield break;
                }
                elapsed += Time.deltaTime;
                yield return null;
            }
            // eat it, its gone, play the finished animation. yum
            Destroy(consume.gameObject);
            animator.CrossFade("EatDone", 0.1f);
            yield return new WaitForSeconds(3.6f);
            canMove = true;
            Walk();
            currentState = State.Patrol;
        }

        public void Bite()
        {
            if (!CanAct || !canMove || currentTarget == null)
                return;
            canMove = false;
            int version = ++attackVersion;
            // same anim as spit
            animator.CrossFade("Spit", 0.07f);
            this.DelayedAction(0.25f, () =>
            {
                if (version != attackVersion || !CanAct) return;
                AttackGrowlSound();
                if (currentTarget && (mapNavigation == null || CanSee(currentTarget)))
                {
                    if (currentTarget.transform.position.isCloseTo(transform.position, 2.5f))
                    {
                        GNPC npc = currentTarget.GetComponent<GNPC>();
                        if (npc != null && !npc.IsDead)
                        {
                            npc.TakeDamage(25f, "Bullchicken");
                        }
                        else if (IsLocalPlayer(currentTarget) && GTHealth.Instance)
                        {
                            GTHealth.Instance.Damage(25f, GTHealth.DamageType.Blast, "Bullchicken");
                            Vector3 launch = transform.forward * 6f + Vector3.up * 6f;
                            GTHealth.Instance.DoLaunch(launch);
                        }
                    }
                }
            });
            this.DelayedAction(1.17f, () => FinishAttack(version));
        }

        public void TailWhip()
        {
            // like bite but with the anim "Tailwhip", hits at 0.20, and instantly npcs and does 35 damage to player
            if (!CanAct || !canMove || currentTarget == null) return;
            canMove = false;
            int version = ++attackVersion;
            animator.CrossFade("Tailwhip", 0.07f);
            this.DelayedAction(0.35f, () =>
            {
                if (version != attackVersion || !CanAct) return;
                AttackGrowlSound();
                if (currentTarget && (mapNavigation == null || CanSee(currentTarget)))
                {
                    if (currentTarget.transform.position.isCloseTo(transform.position, 2.5f))
                    {
                        GNPC npc = currentTarget.GetComponent<GNPC>();
                        if (npc != null && !npc.IsDead)
                        {
                            npc.TakeDamage(35f, "Bullchicken");
                        }
                        else if (IsLocalPlayer(currentTarget) && GTHealth.Instance)
                        {
                            GTHealth.Instance.Damage(35f, GTHealth.DamageType.Blast, "Bullchicken");
                            Vector3 launch = transform.right * 8f + Vector3.up * 8f;
                            GTHealth.Instance.DoLaunch(launch);
                        }
                    }
                }
            });
            this.DelayedAction(1.05f, () => FinishAttack(version));
        }

        public void Hop() // AH. oh its you
        {
            if (!CanAct || !canMove)
                return;
            canMove = false;
            int version = ++attackVersion;
            animator.CrossFade("Hop", 0.07f);
            this.DelayedAction(1.24f, () => FinishAttack(version));
        }

        public void DeathSound()
        {
            switch (RandomInt(0, 2))
            {
                case 0:
                    source.EmitSound("bc_die1");
                    break;
                case 1:
                    source.EmitSound("bc_die2");
                    break;
                case 2:
                    source.EmitSound("bc_die3");
                    break;
            }
        }

        public override string GetCurrentState()
        {
            return currentState.ToString();
        }

        public override void HandleForceChangeState(string newState)
        {
            currentState = (State)Enum.Parse(typeof(State), newState);
        }

        protected override void HandleStateChange()
        {

        }

        protected override void OnDie()
        {
            DeathSound();
        }

        public override void TakeDamage(float damage)
        {
            if (IsDead)
            { return; }
            if (agent && agent.isOnNavMesh && !disableThinking) agent.ResetPath();

            OnTakeDamage(damage);
            PainSound();
            base.TakeDamage(damage);
            if (IsDead) Destroy(gameObject, 10f);
        }


        /*int CBullsquid :: TakeDamage( entvars_t *pevInflictor, entvars_t *pevAttacker, float flDamage, int bitsDamageType )
{
	float flDist;
	Vector vecApex;

	// if the squid is running, has an enemy, was hurt by the enemy, hasn't been hurt in the last 3 seconds, and isn't too close to the enemy,
	// it will swerve. (whew).
	if ( m_hEnemy != NULL && IsMoving() && pevAttacker == m_hEnemy->pev && gpGlobals->time - m_flLastHurtTime > 3 )
	{
		flDist = ( pev->origin - m_hEnemy->pev->origin ).Length2D();
		
		if ( flDist > SQUID_SPRINT_DIST )
		{
			flDist = ( pev->origin - m_Route[ m_iRouteIndex ].vecLocation ).Length2D();// reusing flDist. 

			if ( FTriangulate( pev->origin, m_Route[ m_iRouteIndex ].vecLocation, flDist * 0.5, m_hEnemy, &vecApex ) )
			{
				InsertWaypoint( vecApex, bits_MF_TO_DETOUR | bits_MF_DONT_SIMPLIFY );
			}
		}
	}

	if ( !FClassnameIs ( pevAttacker, "monster_headcrab" ) )
	{
		// don't forget about headcrabs if it was a headcrab that hurt the squid.
		m_flLastHurtTime = gpGlobals->time;
	}

	return CBaseMonster :: TakeDamage ( pevInflictor, pevAttacker, flDamage, bitsDamageType );
}*/
        public float lastHurtTime = 0f;
        private const float SQUID_SPRINT_DIST = 4f;
        private const float HURT_TIME_THRESHOLD = 3f;
        public bool isFlanking = false;

        public void OnTakeDamage(float damage)
        {
            if (!CanAct || !agent || !agent.isOnNavMesh) return;
            float flDist;
            Vector3 vecApex;

            if (currentTarget != null && isRunning && Time.time - lastHurtTime > HURT_TIME_THRESHOLD)
            {
                flDist = Vector3.Distance(GetAbsOrigin(), currentTarget.position);

                if (flDist > SQUID_SPRINT_DIST)
                {
                    Vector3 directionAwayFromTarget = (GetAbsOrigin() - currentTarget.position).normalized;
                    Vector3 searchOrigin = GetAbsOrigin() + directionAwayFromTarget * (flDist * 0.5f);

                    NavMeshHit hit;
                    if (NavMesh.SamplePosition(searchOrigin, out hit, flDist * 0.5f, NavMesh.AllAreas))
                    {
                        vecApex = hit.position;
                        GoToDestination(vecApex, true, true, FollowPathType.LookAtTarget);
                        isFlanking = true;
                        float timeTilWeReach = Vector3.Distance(GetAbsOrigin(), vecApex) / agent.speed;
                        this.DelayedAction(timeTilWeReach, () => isFlanking = false);
                    }
                }
            }

            lastHurtTime = Time.time;
        }
        public float lastIdleSound = 0f;
        public float idleSoundDelay = 5f;
        protected override void Think()
        {
            if (!CanAct)
                return;

            // main functions
            Look();
            if (currentTarget == null)
            {
                Sniff();
                if (currentState == State.Patrol && Time.time - lastIdleSound > idleSoundDelay)
                {
                    IdleSound();
                    lastIdleSound = Time.time;
                    idleSoundDelay = RandomFloat(3f, 8f); 
                }
            }

            // now, the AI.
            UpdateAI();
        }

        public Vector3 lastPatrol;
        public float waitAtPatrol = 5f;
        public float lastPatrolTime = 0f;
        public float lastSpitTime = 0f;
        public float spitDelay = 1.80f;

        public void UpdateAI()
        {
            if (!CanAct || !canMove) return;
            switch (currentState)
            {
                case State.Patrol:
                    if (currentTarget != null)
                    {
                        currentState = State.Hunt;
                    }
                    else
                    {
                        // patrol
                        if (Time.time - lastPatrolTime > waitAtPatrol || lastPatrol == Vector3.zero)
                        {
                            // pick a random point on the navmesh within 10 units
                            Vector3 randomDirection = UnityEngine.Random.insideUnitSphere * 10f;
                            randomDirection += transform.position;
                            NavMeshHit hit;
                            if (NavMesh.SamplePosition(randomDirection, out hit, 10f, NavMesh.AllAreas))
                            {
                                lastPatrol = hit.position;
                                GoToDestination(lastPatrol, true, false, FollowPathType.HandledElsewhere);
                                lastPatrolTime = Time.time;
                            }
                        }
                    }
                    break;
                case State.Hunt:
                    if (!isFlanking)
                    {
                        if (currentTarget != null)
                        {
                            float distanceToTarget = Vector3.Distance(transform.position, currentTarget.position);
                            float heightDiff = Mathf.Abs(transform.position.y - currentTarget.position.y);

                            bool canSpit = distanceToTarget > 2f &&
                                          distanceToTarget <= 24f &&
                                          heightDiff <= 8f &&
                                          CanSee(currentTarget) && lastSpitTime + spitDelay < Time.time;

                            if (canSpit)
                            {
                                Spit();
                                lastSpitTime = Time.time;
                            }
                            else if (distanceToTarget < 2.5f && (mapNavigation == null || CanSee(currentTarget)))
                            {
                                // chomping distance
                                if (IsLocalPlayer(currentTarget) && GTHealth.Instance && GTHealth.Instance.currentHealth < 40f ||
                                    currentTarget.GetComponent<GNPC>() != null && currentTarget.GetComponent<GNPC>().CurrentHealth <= currentTarget.GetComponent<GNPC>().maxHealth / 2)
                                {
                                    TailWhip();
                                }
                                else
                                {
                                    Bite();
                                }
                            }
                            else
                            {
                                GoToDestination(currentTarget.position, true, true, FollowPathType.LookAtTarget);
                            }
                        }
                        else
                        {
                            currentState = State.Patrol;
                        }
                    }
                    break;
            }
        }
    }
}
