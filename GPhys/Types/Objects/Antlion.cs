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
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem.Utilities;
using UnityEngine.UIElements;
using static GPhys.Types.Objects.Bullchicken;
using static GPhys.Types.Objects.ClassicAntlion;
using Random = UnityEngine.Random;

namespace GPhys.Types.Objects
{
    public class Antlion : GNPC
    {
        public class AntlionSkin : INPCSkin
        {
            public string Name { get; }
            private Material material;
            public AntlionSkin(string name, Material material)
            {
                Name = name;
                this.material = material;
            }

            public void ApplyTo(GameObject npc) => npc.transform.GetChild(0).GetChild(1).GetComponent<SkinnedMeshRenderer>().material = material;

            [ExtremelyDeprecated]
            public void RemoveFrom(GameObject npc) => throw new NotImplementedException("This skin does not support removal. It is meant to be a permanent replacement for the original materials.");
        }

        public class LionSpit : TempEntity
        {
            public Rigidbody body;
            public ParticleSystem loop;
            public ParticleSystem hit;
            public Vector3 velocity;
            public Vector3 targetPosition;
            public bool didMiss = false;
            private float initialDistanceToTarget;
            private float timeAlive;

            public static void SpawnSpit(int type, Vector3 position, Vector3 velocity, bool useAddVelocity = false, Vector3 targetPosition = default)
            {
                Quaternion randomRotation = Quaternion.Euler(UnityEngine.Random.Range(0f, 360f), UnityEngine.Random.Range(0f, 360f), UnityEngine.Random.Range(0f, 360f));
                GameObject preCache = Instantiate(PrecacheAsset<GameObject>("AcidSpit_P"), position, randomRotation);
                LionSpit spit = preCache.AddComponent<LionSpit>();
                if (type == 3)
                {
                    preCache.transform.FindBone("spitball_small").gameObject.SetActive(false);
                    preCache.transform.FindBone("spitball_medium").gameObject.SetActive(false);
                    spit.loop = preCache.transform.FindBone("big").GetComponent<ParticleSystem>();
                }
                else if (type == 2)
                {
                    preCache.transform.FindBone("spitball_small").gameObject.SetActive(false);
                    preCache.transform.FindBone("spitball_large").gameObject.SetActive(false);
                    spit.loop = preCache.transform.FindBone("medium").GetComponent<ParticleSystem>();
                }
                else
                {
                    preCache.transform.FindBone("spitball_medium").gameObject.SetActive(false);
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
                    Debug.LogWarning($"{nameof(SquidSpit)}: Rigidbody 'body' is null in LateUpdate! This should not happen.");
                }
            }

            public override void Spawn()
            {
                loop.Play();
                this.GetComponent<AudioSource>().clip = PrecacheAsset<AudioClip>("antlion_poisonball" + Random.Range(1, 2));
                this.GetComponent<AudioSource>().Play();
                base.Spawn();
            }

            public override void Expire()
            {
                Hit();
            }

            public void OnCollisionEnter(Collision collision)
            {
                if (collision.gameObject.GetComponent<Antlion>() != null || collision.gameObject.GetComponent<LionSpit>() || collision.gameObject.GetComponent<AntlionGuard>() != null)
                {
                    return;
                }
                Hit();
            }

            public void Hit()
            {
                // set parents of both particle systems to null so they don't get destroyed with the spitball
                loop.transform.parent = null;
                hit.transform.parent = null;
                loop.Stop();
                hit.Play();
                Destroy(gameObject, 0.001f);
                Destroy(loop.gameObject, 5f);
                Destroy(hit.gameObject, 5f);

                float iPitch = RandomFloat(0.95f, 1.05f);

                string soundBase = "antlion_shoot";
                EmitSound(transform.position, soundBase + Random.Range(1, 3), 1f, iPitch);

                // damage any npcs or the player in a 5 unit radius
                GNPC[] allGNPCs = Plugin.SpawnedGNPCs_GNPCType.ToArray();
                for (int i = 0; i < allGNPCs.Length; i++)
                {
                    GNPC npc = allGNPCs[i];
                    if (npc == null || npc.GetType() == typeof(Antlion) || npc.GetType() == typeof(AntlionGuard) || npc.IsDead)
                        continue;
                    float distance = Vector3.Distance(npc.transform.position, transform.position);
                    if (distance <= 3f)
                    {
                        npc.TakeDamage(50f, "Antlion");
                    }
                }
                if (GlobalGorillaTransform.position.isCloseTo(transform.position, 3f))
                {
                    GTHealth.Instance.Damage(50f, GTHealth.DamageType.Acid, "Antlion");
                }
            }
        }

        public override string NpcClass => "Xen-AntlionSpecies";
        internal static List<Antlion> allAntlions = new List<Antlion>();

        public Animator animator;
        public NavMeshAgent agent;

        public bool isWorker = false;
        public bool isRunning = false;

        public float walkSpeed = 3f;
        public float runSpeed = 5f;
        public float glideSpeed = 8f;

        public bool canMove = true;
        public bool canRotate = true;

        public Transform currentTarget;
        public Vector3 targetLookat;

        public float turnSpeed = 3.2f;

        public bool isGliding = false;
        public AudioSource audioSource;

        public bool isFleeing = false;
        public bool unBorrowWhenSpawned = false;

        public enum FollowPathType
        {
            Default,
            LookAtTarget,
            LookAtDestination,
            HandledElsewhere
        }
        public FollowPathType followPathType = FollowPathType.Default;

        private Transform lastLeaderTarget = null;

        public enum State
        {
            Unborrowing, // only really used when we spawn in, we unborrow from the ground and then go to idle
            Idle, // we dont really, do anything when we're idle, we're just really vurnable.
            Hunt, // we have a target and we're hunting it down
            Flee, // we are fleeing from a thumper or something else
        }
        public State currentState = State.Idle;

        private string squadName = "";
        private bool silentMember = false;
        private float squadAvoidRadius = 2.0f;
        private float squadSeparationForce = 8.0f;
        private float squadMemberUpdateInterval = 0.25f;

        private float lastSquadUpdateTime = 0f;
        private float lastSquadAttackTime = 0f;
        private Antlion squadLeader;
        private readonly List<Antlion> squadMembers = new List<Antlion>();

        public Transform sharedEnemyTarget;
        public Vector3 sharedEnemyLastKnownPosition;

        public bool IsSilentMember => silentMember || agent == null;
        public bool HasSquad => !string.IsNullOrEmpty(squadName);
        public bool IsLeader => squadLeader == this;

        public bool controlledByPlayer = false;

        protected override void Start()
        {
            maxHealth = !isWorker ? 100f : 250f; // workers are stronger

            animator = GetComponentInChildren<Animator>();
            agent = GetComponent<NavMeshAgent>();
            audioSource = GetComponent<AudioSource>();
            agent.updateRotation = true;
            agent.angularSpeed = 920;
            agent.acceleration = 1200; // almost instant accel

            allAntlions.RemoveAll(a => a == null);
            allAntlions.Add(this);

            if (string.IsNullOrEmpty(squadName))
            {
                var nearbyAntlions = allAntlions
                    .Where(a => a != null && Vector3.Distance(a.transform.position, transform.position) <= 30f)
                    .ToList();

                if (nearbyAntlions.Count > 1)
                {
                    string autoSquadName = $"AutoSquad_{Mathf.RoundToInt(nearbyAntlions[0].transform.position.x)}_{Mathf.RoundToInt(nearbyAntlions[0].transform.position.z)}";
                    foreach (var antlion in nearbyAntlions)
                    {
                        antlion.squadName = autoSquadName;
                    }
                }
            }

            if (!isWorker)
            {
                Plugin.Instance.antlionSkins.ForEach(
    (antlionskin) =>
        availableSkins.Add(new AntlionSkin(
            antlionskin.name,
                antlionskin
        )
    )
);

                // random skin
                ApplySkin(availableSkins[UnityEngine.Random.Range(0, availableSkins.Count)]);
                if (unBorrowWhenSpawned)
                {
                    currentState = State.Unborrowing;
                    canMove = false;
                    animator.CrossFade("DigOut_antlion", 0.1f);
                    audioSource.EmitSound("antlion_digup1", 1f, 1f);
                    this.DelayedAction(1.5f, () =>
                    {
                        currentState = State.Idle;
                        canMove = true;
                        Walk();
                    });
                }
            }
            else
            {
                CreateData(
    new NPCModelData(
        "workerlion",
        new NPCModelData.AttachPoint[]
        {
                        new NPCModelData.AttachPoint("spit", "Antlion.Head_Bone", Vector3.zero, Vector3.zero)
        },
        transform.GetChild(0)
    )
);
            }

            ToggleWings(false);

            Vector3 closestPoint = NavMesh.SamplePosition(transform.position, out NavMeshHit hit, int.MaxValue, NavMesh.AllAreas) ? hit.position : transform.position;
            agent.Warp(closestPoint);

            if (!isWorker)
            {
                this.RagdollCounterpart = Plugin.Instance.AntlionCounterpart;
                this.CustomRagdollManag += (gameobject) =>
                {
                    GameObject obj = (GameObject)gameobject;
                    Rigidbody baseRB = transform.FindBone("Antlion.Body_Bone", obj.transform)?.GetComponent<Rigidbody>();
                    baseRB.AddForce(agent.velocity, ForceMode.VelocityChange);

                    transform.FindBone("AntLion_reference").gameObject.SetActive(false); // Disable original model
                    transform.FindBone("wings_reference").gameObject.SetActive(false); // Disable original model

                    obj.GetComponentsInChildren<SkinnedMeshRenderer>().ForEach((renderer) =>
                    {
                        renderer.updateWhenOffscreen = true;
                    });
                    Vector3 localVelocity = transform.InverseTransformDirection(agent.velocity);
                    float moveX = localVelocity.x / agent.speed;
                    float moveZ = localVelocity.z / agent.speed;
                    obj.GetComponentInChildren<Animator>().SetFloat("MoveX", moveX);
                    obj.GetComponentInChildren<Animator>().SetFloat("MoveZ", moveZ);
                    // play the clip at the same time as our animator
                    obj.GetComponentInChildren<Animator>().Play(animator.GetCurrentAnimatorStateInfo(0).fullPathHash, 0, animator.GetCurrentAnimatorStateInfo(0).normalizedTime);
                    // set the time to our animator
                    obj.GetComponentInChildren<Animator>().playbackTime = animator.playbackTime;
                    Destroy(obj.GetComponentInChildren<Animator>(), 0.01f);
                    this.DelayedAction(0.01f, () =>
                    {
                        obj.GetComponentInChildren<Animator>().enabled = false;
                    });
                    Destroy(obj.GetComponent<CapsuleCollider>());
                    Destroy(obj.GetComponent<Rigidbody>());

                    Destroy(this.gameObject.GetComponent<Rigidbody>());
                    Destroy(this.gameObject.GetComponent<CapsuleCollider>());
                };
            }

            allAntlions.RemoveAll(a => a == null);
            allAntlions.Add(this);
            UpdateSquad();
            base.Start();
        }

        public void Update()
        {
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
                    agent.updateRotation = true;
                switch (followPathType)
                {
                    case FollowPathType.LookAtTarget:
                        // if (currentTarget != null)
                        //  LookAt(targetLookat, turnSpeed);
                        agent.updateRotation = true;
                        break;

                    case FollowPathType.LookAtDestination:
                        //LookAt(agent.destination, turnSpeed);
                        agent.updateRotation = true;
                        break;

                    case FollowPathType.HandledElsewhere:
                        agent.updateRotation = true;
                        break;
                }
            }
            AnimationUpdate();
            if (agent.enabled && canMove && !isGliding && agent.hasPath)
            {
                CheckForDropAndGlide();
            }
        }

        internal void CheckForDropAndGlide()
        {
            if (agent == null || !agent.enabled || !agent.hasPath || isGliding || !canMove)
                return;

            NavMeshPath path = agent.path;
            if (path == null)
                return;

            if (path.status == NavMeshPathStatus.PathComplete)
                return;

            Vector3 target = agent.destination;
            Vector3 current = transform.position;

            float remainingDistance = Vector3.Distance(current, target);

            if (path.status == NavMeshPathStatus.PathPartial || remainingDistance <= 8f)
            {
                if (TryGlideToDestination(target))
                {
                    agent.ResetPath();
                }
            }
        }

        public void AnimationUpdate()
        {
            if (animator == null || agent == null)
                return;
            Vector3 localVelocity = transform.InverseTransformDirection(agent.velocity);
            float moveX = localVelocity.x / agent.speed;
            float moveZ = localVelocity.z / agent.speed;
            animator.SetFloat("MoveX", moveX, 0.1f, Time.deltaTime);
            animator.SetFloat("MoveZ", moveZ, 0.1f, Time.deltaTime);
        }

        public void ToggleWings(bool enable)
        {
            transform.FindBone("wings_reference").gameObject.SetActive(enable);
        }

        public Vector3 fleePos;

        public void FleeFromThumper(Vector3 thumperPos)
        {
            if (isMeleeAttacking)
            {
                StopNamedCoroutine(MeleeCoroutineName);
                isMeleeAttacking = false;
                canMove = true;
                Walk();
            }

            if (!canMove || isFleeing)
                return;

            currentState = State.Flee;
            isFleeing = true;
            // get direction away from thumper
            Vector3 fleeDir = (transform.position - thumperPos).normalized;
            // get a point 20 units away in that direction
            Vector3 fleePoint = transform.position + fleeDir * 20f;
            // now we need to find a valid navmesh point near that fleePoint
            NavMeshHit hit;
            bool found = NavMesh.SamplePosition(fleePoint, out hit, 10f, NavMesh.AllAreas);

            // If not found, try random points within 20 units
            if (!found)
            {
                const int maxAttempts = 8;
                for (int i = 0; i < maxAttempts; i++)
                {
                    Vector3 randomDir = Random.insideUnitSphere;
                    randomDir.y = 0f;
                    randomDir.Normalize();
                    Vector3 randomPoint = transform.position + randomDir * Random.Range(5f, 20f);
                    if (NavMesh.SamplePosition(randomPoint, out hit, 5f, NavMesh.AllAreas))
                    {
                        found = true;
                        break;
                    }
                }
            }

            if (found)
            {
                PainSound();
                fleePos = hit.position;
                GoToDestination(fleePos, false, false, FollowPathType.HandledElsewhere);
                float fleeDuration = Vector3.Distance(transform.position, hit.position) / runSpeed;
                this.DelayedAction(fleeDuration, () =>
                {
                    isFleeing = false;
                    currentState = State.Idle;
                });
            }
            else
            {
                Debug.LogWarning($"Could not find valid NavMesh position near {fleePoint} or any random point within 20 units.");
                isFleeing = false;
            }
        }


        public void FleeDamage()
        {
            if (!canMove || isFleeing)
                return;

            currentState = State.Flee;
            isFleeing = true;

            Hint[] burrowHints = Hint.activeHints
                .Select(h => h as Hint)
                .Where(h => h != null && h.hintType == Hint.Hint_e.HINT_ANTLION_BURROW_POINT)
                .ToArray();

            Vector3 fleeTarget = Vector3.zero;
            bool foundTarget = false;

            if (burrowHints.Length > 0)
            {
                Hint closest = burrowHints.OrderBy(h => Vector3.Distance(transform.position, h.transform.position)).First();
                fleeTarget = closest.transform.position;
                foundTarget = true;
            }
            else
            {
                const int sampleCount = 16;
                const float sampleRadius = 32f;
                float currentY = transform.position.y;
                float minY = currentY;
                float maxY = currentY;
                Vector3 lowest = transform.position;
                Vector3 highest = transform.position;

                for (int i = 0; i < sampleCount; i++)
                {
                    float angle = (360f / sampleCount) * i;
                    Vector3 dir = Quaternion.Euler(0, angle, 0) * Vector3.forward;
                    Vector3 samplePos = transform.position + dir * sampleRadius;

                    if (NavMesh.SamplePosition(samplePos, out NavMeshHit hit, 8f, NavMesh.AllAreas))
                    {
                        float y = hit.position.y;
                        if (y < minY)
                        {
                            minY = y;
                            lowest = hit.position;
                        }
                        if (y > maxY)
                        {
                            maxY = y;
                            highest = hit.position;
                        }
                    }
                }

                float lowThreshold = currentY - 3.5f;
                float highThreshold = currentY + 3.5f;

                if (currentY - minY < 1.0f)
                {
                    if (maxY - currentY > 1.0f && highest != transform.position)
                    {
                        fleeTarget = highest;
                        foundTarget = true;
                    }
                }
                else
                {
                    if (minY < currentY && lowest != transform.position)
                    {
                        fleeTarget = lowest;
                        foundTarget = true;
                    }
                }

                if (!foundTarget)
                {
                    int hash = Mathf.Abs(transform.position.GetHashCode());
                    float angle = (hash % 360);
                    Vector3 dir = Quaternion.Euler(0, angle, 0) * Vector3.forward;
                    Vector3 candidate = transform.position + dir * 40f;

                    if (NavMesh.SamplePosition(candidate, out NavMeshHit hit, 12f, NavMesh.AllAreas))
                    {
                        fleeTarget = hit.position;
                        foundTarget = true;
                    }
                }
            }

            if (foundTarget)
            {
                fleePos = fleeTarget;
                GoToDestination(fleePos, true, true, FollowPathType.HandledElsewhere);
                float fleeDuration = Vector3.Distance(transform.position, fleeTarget) / runSpeed;
                this.DelayedAction(fleeDuration, () =>
                {
                    isFleeing = false;
                    currentState = State.Idle;
                });
            }
            else
            {
                Debug.LogWarning("Antlion FleeDamage: Could not find a valid flee target.");
                isFleeing = false;
                currentState = State.Idle;
            }
        }

        public void WorkerScream()
        {

        }

        public void Scream()
        {
            if (!isWorker)
                return;
            switch (RandomInt(0, 1))
            {
                case 0:
                    audioSource.EmitSound("antlion_preburst_scream1");
                    break;
                case 1:
                    audioSource.EmitSound("antlion_preburst_scream2");
                    break;
            }
        }

        public bool ScreamKill = false;

        public override void Gib()
        {
            if (isWorker && ScreamKill)
            {
                Scream();
                animator.CrossFade("Explode", 0.06f);
                this.DelayedAction(0.72f, () =>
                {
                    Boom();
                });
            }
            else
            {
                Boom();
            }
        }
        public void Boom()
        {
            if (isWorker)
            {
                switch (RandomInt(0, 1))
                {
                    case 0:
                        EmitSound(transform.position, "antlion_burst1");
                        break;
                    case 1:
                        EmitSound(transform.position, "antlion_burst2");
                        break;
                }
            }
            else
            {
                // random pain sound
                switch (RandomInt(0, 2))
                {
                    case 0:
                        EmitSound(transform.position, "antlion_pain1");
                        break;
                    case 1:
                        EmitSound(transform.position, "antlion_pain2");
                        break;
                }
            }
            this.transform.FindBone("Antgibbies").gameObject.SetActive(true);
            Plugin.Instance.createdObjects.Add(this.transform.FindBone("Antgibbies").gameObject);
            this.transform.FindBone("Antgibbies").gameObject.AddComponent<Ragdoll>();
            Rigidbody[] rigidbodies = this.transform.FindBone(!isWorker ? "Antgibbies" : "gibblines").GetComponentsInChildren<Rigidbody>();
            for (int i = 0; i < rigidbodies.Length; i++)
            {
                Rigidbody rb = rigidbodies[i];
                rb.AddExplosionForce(isWorker ? 1200f : 10f, this.transform.position, 5f);
            }
            this.transform.FindBone("Antgibbies").parent = null;
            Destroy(this.gameObject, 0.001f);
        }

        public void Walk()
        {
            if (!canMove)
                return;

            isRunning = false;
            agent.speed = walkSpeed;
            animator.CrossFade("Walk_antlion", 0.2f);
        }

        public void Run()
        {
            if (!canMove)
                return;
            isRunning = true;
            agent.speed = runSpeed;
            animator.CrossFade("Run_antlion", 0.2f);
        }

        private const string MeleeCoroutineName = "MeleeAttack";
        private bool isMeleeAttacking = false;

        public void Melee()
        {
            if (HasSquad)
            {
                if (!CanSquadAttackNow())
                    return;

                lastSquadAttackTime = Time.time;
            }

            // Stop any existing melee coroutine before starting a new one
            StopNamedCoroutine(MeleeCoroutineName);
            StartNamedCoroutine(MeleeCoroutineName, MeleeCoroutine());
        }

        private IEnumerator MeleeCoroutine()
        {
            isMeleeAttacking = true;

            string meleeBase = "attack";
            int meleeCount = 6;
            int meleeIndex = UnityEngine.Random.Range(1, meleeCount + 1);
            string meleeAnimation = $"{meleeBase}{meleeIndex}"; // max is 6
            canMove = false;

            string[] singleAttackSounds = new string[] { "antlion_attack_single1", "antlion_attack_single2", "antlion_attack_single3" };
            string[] doubleAttackSounds = new string[] { "antlion_attack_double1", "antlion_attack_double2", "antlion_attack_double3" };

            if (meleeIndex == 2 || meleeIndex == 6)
            {
                string randomDouble = doubleAttackSounds[UnityEngine.Random.Range(0, doubleAttackSounds.Length)];
                audioSource.EmitSound(randomDouble);
            }
            else
            {
                string randomSingle = singleAttackSounds[UnityEngine.Random.Range(0, singleAttackSounds.Length)];
                audioSource.EmitSound(randomSingle);
            }

            animator.CrossFade(meleeAnimation, 0.1f);

            yield return new WaitForSeconds(0.65f);

            if (currentTarget != null && currentTarget.transform.position.isCloseTo(transform.position, 1.8f))
            {
                GNPC npc = currentTarget.GetComponent<GNPC>();
                if (npc != null && !npc.IsDead)
                {
                    npc.TakeDamage(25f, "Antlion");
                }
                else if (currentTarget == GlobalGorillaTransform)
                {
                    GTHealth.Instance.Damage(25f, GTHealth.DamageType.Slash, "Antlion");
                }
            }

            yield return new WaitForSeconds(0.95f);

            canMove = true;
            if (isRunning)
                Run();
            else
                Walk();

            isMeleeAttacking = false;
        }

        // if we're on a simple plane compared to the target and we can just go straight for it, but make sure we dont directly hit the target and instead fly 3 units around it
        public Vector3 GetSimpleBestGlidePos(Vector3 targetPos)
        {
            Vector3 direction = (targetPos - transform.position).normalized;
            Vector3 candidate = targetPos - direction * 3f; // 3 units away from target
            if (NavMesh.SamplePosition(candidate, out NavMeshHit hit, 2f, NavMesh.AllAreas))
                return hit.position;
            return targetPos;
        }

        public Vector3 GetBestGlidePos(Vector3 targetPos)
        {
            // first, check for any Hint nodes that are HINT_ANTLION_FLIGHT
            Hint[] nodes = Hint.activeHints.Select(h => h as Hint).Where(h => h != null && h.hintType == Hint.Hint_e.HINT_ANTLION_FLIGHT).ToArray();
            if (nodes.Length > 0)
            {
                // find the closest node to the targetPos
                Hint closestNode = nodes.OrderBy(h => Vector3.Distance(h.transform.position, targetPos)).FirstOrDefault();
                if (closestNode != null)
                {
                    return closestNode.transform.position;
                }
            }

            const float circleRadius = 8f;
            const int attempts = 12;
            const float checkHeight = 3f;
            const float ledgeCheckHeight = 12f;
            const float ledgeCheckDown = 16f;

            for (int i = 0; i < attempts; i++)
            {
                float angle = (360f / attempts) * i + UnityEngine.Random.Range(-10f, 10f);
                Vector3 dir = Quaternion.Euler(0, angle, 0) * Vector3.forward;
                Vector3 candidate = targetPos + dir * circleRadius;

                Vector3 start = transform.position + Vector3.up * checkHeight;
                Vector3 end = candidate + Vector3.up * checkHeight;
                Vector3 mid = CalculateGlide(candidate);

                /*if (IsGlidePathClear(start, mid, end))
                {
                    if (NavMesh.SamplePosition(candidate, out NavMeshHit hit, 2f, NavMesh.AllAreas))
                        return hit.position;
                }*/
                // simple cast instead, +3 units in air base
                if (!Physics.Raycast(start, candidate - transform.position, Vector3.Distance(transform.position, candidate)))
                {
                    if (NavMesh.SamplePosition(candidate, out NavMeshHit hit, 2f, NavMesh.AllAreas))
                        return hit.position;
                }
            }

            RaycastHit ledgeHit;
            Vector3 ledgeOrigin = targetPos + Vector3.up * ledgeCheckHeight;
            if (Physics.Raycast(ledgeOrigin, Vector3.down, out ledgeHit, ledgeCheckDown))
            {
                Vector3 ledgePoint = ledgeHit.point + Vector3.up * 0.5f;
                if (NavMesh.SamplePosition(ledgePoint, out NavMeshHit hit, 2f, NavMesh.AllAreas))
                    return hit.position;
            }

            if (NavMesh.SamplePosition(targetPos, out NavMeshHit fallbackHit, 3f, NavMesh.AllAreas))
                return fallbackHit.position;

            return targetPos;
        }


        public void GlideTo(Vector3 pos)
        {
            if (!canMove || isGliding)
                return;

            // first, lets get the closest navmesh point to there
            NavMeshHit hit;
            if (NavMesh.SamplePosition(pos, out hit, 30f, NavMesh.AllAreas))
            {
                // make sure there arent any thumpers in a 20 unit radius
                Thumper[] thumper = Thumper.thumpers.ToArray();
                foreach (Thumper t in thumper)
                {
                    if (Vector3.Distance(t.transform.position, hit.position) < 20f)
                    {
                        Debug.LogWarning($"Cannot glide to {hit.position} because a thumper is too close at {t.transform.position}");
                        return;
                    }
                }

                Vector3 final = hit.position;
                Vector3 glidePoint = CalculateGlide(final);

                RaycastHit rayHit;
                if (Physics.Raycast(transform.position + new Vector3(0, 3f, 0), glidePoint - transform.position, out rayHit, Vector3.Distance(transform.position, glidePoint)))
                {
                    Debug.LogWarning($"Glide path from {transform.position} to {glidePoint} is obstructed by {rayHit.collider.name}");
                    return;
                }

                StartCoroutine(Glide(final, glidePoint));
            }
            else
            {
                Debug.LogWarning($"Could not find valid NavMesh position near {pos}");
            }
        }

        // not like a crazy arch, but more straight but still archy? you understand? yes?
        public Vector3 CalculateGlide(Vector3 targ)
        {
            Vector3 start = transform.position;
            Vector3 end = targ;
            float distance = Vector3.Distance(start, end);
            float height = Mathf.Max(3f, distance / 2f); // at least 5 units high, or half the distance
            Vector3 midPoint = (start + end) / 2f + Vector3.up * height;
            return midPoint;
        }

        private bool IsGlidePathClear(Vector3 start, Vector3 mid, Vector3 end, float radius = 0.5f, int steps = 20)
        {
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                Vector3 pos = Mathf.Pow(1 - t, 2) * start +
                              2 * (1 - t) * t * mid +
                              Mathf.Pow(t, 2) * end;
                Vector3 checkPos = pos + new Vector3(0, 1f, 0);

                if (Physics.CheckSphere(checkPos, radius))
                {
                    Debug.LogWarning($"Glide path blocked at {checkPos}");
                    return false;
                }
            }
            return true;
        }

        public static Antlion CreateAntlionBurrow(Vector3 pos)
        {
            Antlion antlion = (Antlion)Plugin.Instance.SpawnAntlion(pos, Quaternion.identity, true);
            return antlion;
        }
        private struct AntlionDistance
        {
            public readonly Antlion Antlion;
            public readonly float DistanceSqr;

            public AntlionDistance(Antlion antlion, float distanceSqr)
            {
                Antlion = antlion;
                DistanceSqr = distanceSqr;
            }
        }

        public Vector3 yeah;

        public static Antlion[] BugbaitHit(Vector3 bugPos)
        {
            const float maxDistance = 30f;
            float maxDistanceSqr = maxDistance * maxDistance;

            Antlion[] antlions = GameObject.FindObjectsOfType<Antlion>();
            List<AntlionDistance> validAntlions = new List<AntlionDistance>(antlions.Length);

            for (int i = 0; i < antlions.Length; i++)
            {
                Antlion antlion = antlions[i];
                if (antlion == null || antlion.IsDead || !antlion.canMove)
                    continue;

                if (antlion.currentState == State.Flee)
                    continue;

                Vector3 delta = antlion.transform.position - bugPos;
                float distanceSqr = delta.sqrMagnitude;

                if (distanceSqr > maxDistanceSqr)
                    continue;

                validAntlions.Add(new AntlionDistance(antlion, distanceSqr));
            }

            if (validAntlions.Count > 0)
            {
                validAntlions.Sort((a, b) => a.DistanceSqr.CompareTo(b.DistanceSqr));

                Antlion[] selected = new Antlion[validAntlions.Count];
                for (int i = 0; i < validAntlions.Count; i++)
                {
                    selected[i] = validAntlions[i].Antlion;
                    Vector3 commandPoint = bugPos;

                    if (selected[i].HasSquad)
                    {
                        selected[i].sharedEnemyTarget = null;
                        selected[i].sharedEnemyLastKnownPosition = commandPoint;
                        selected[i].GoToDestination(commandPoint, true, true, Antlion.FollowPathType.HandledElsewhere);
                    }
                    else
                    {
                        selected[i].currentTarget = null;
                        selected[i].GoToDestination(commandPoint, true, true, Antlion.FollowPathType.HandledElsewhere);
                    }
                    selected[i].audioSource.EmitSound("antlion_distract1", 1f, RandomFloat(0.95f, 1.05f));
                    selected[i].controlledByPlayer = true;
                    selected[i].yeah = commandPoint;
                }

                return selected;
            }
            return CreateBaitlions(bugPos);
        }

        public static Antlion[] CreateBaitlions(Vector3 bugPos)
        {
            const int numAntlions = 3;
            Antlion[] spawnedAntlions = new Antlion[numAntlions];

            for (int i = 0; i < numAntlions; i++)
            {
                Vector3 spawnPos = bugPos + Random.insideUnitSphere * 5f;
                spawnPos.y += 1f;

                if (NavMesh.SamplePosition(spawnPos, out NavMeshHit hit, 5f, NavMesh.AllAreas))
                {
                    Antlion antlion = CreateAntlionBurrow(hit.position);
                    spawnedAntlions[i] = antlion;

                    Vector3 commandPoint = bugPos;
                    antlion.controlledByPlayer = true;
                    antlion.yeah = commandPoint;
                    antlion.currentTarget = null;
                    antlion.GoToDestination(commandPoint, true, true, Antlion.FollowPathType.HandledElsewhere);
                    antlion.audioSource.EmitSound("antlion_distract1", 1f, RandomFloat(0.95f, 1.05f));
                }
            }

            return spawnedAntlions;
        }

        internal IEnumerator Glide(Vector3 target, Vector3 glide)
        {
            agent.enabled = false;
            canMove = false;
            isGliding = true;

            // Start jump animation
            animator.CrossFade("jump_start", 0.06f);
            yield return new WaitForSeconds(0.08f);

            ToggleWings(true);

            if (audioSource != null)
            {
                audioSource.clip = PrecacheAsset<AudioClip>("antlion_fly1");
                audioSource.loop = true;
                audioSource.Play();
            }

            // animator handles glide anim

            Vector3 start = transform.position;
            Vector3 mid = glide;
            Vector3 end = target;

            float duration = Vector3.Distance(start, end) / glideSpeed;
            float elapsed = 0f;

            bool hitSomethin = false;

            while (elapsed < duration)
            {
                float t = elapsed / duration;
                Vector3 pos = Mathf.Pow(1 - t, 2) * start +
                              2 * (1 - t) * t * mid +
                              Mathf.Pow(t, 2) * end;

                transform.position = pos;
                LookAt(target, turnSpeed);

                elapsed += Time.deltaTime;
                yield return null;
            }


            transform.position = end;
            currentTargetLookAt = Vector3.zero;

            if (audioSource != null)
            {
                audioSource.Stop();
                audioSource.loop = false;
                audioSource.EmitSound("antlion_land1");
            }

            ToggleWings(false);

            animator.CrossFade("jump_stop", 0.1f);

            yield return new WaitForSeconds(0.65f);

            isGliding = false;
            canMove = true;
            agent.enabled = true;
            agent.Warp(target);

            if (isRunning)
                Run();
            else
                Walk();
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
                GoToDestination(currentTarget.position, true, true, FollowPathType.HandledElsewhere);
            }
            if (GUILayout.Button("Go To Player (Walk)"))
            {
                GoToDestination(currentTarget.position, true, false, FollowPathType.HandledElsewhere);
            }
            if (GUILayout.Button("Melee Attack"))
            {
                Melee();
            }
            if (GUILayout.Button("Glide To Player"))
            {
                GlideTo(currentTarget.position);
            }
            if (GUILayout.Button("Glide To Best Position Near Player"))
            {
                Vector3 bestPos = GetBestGlidePos(currentTarget.position);
                GlideTo(bestPos);
            }
            if (GUILayout.Button("Glide To Simple Best Position Near Player"))
            {
                Vector3 bestPos = GetSimpleBestGlidePos(currentTarget.position);
                GlideTo(bestPos);
            }
            if (GUILayout.Button("Flee From Thumper"))
            {
                if (Thumper.thumpers.Count > 0)
                {
                    FleeFromThumper(Thumper.thumpers[0].transform.position);
                }
            }
            if (GUILayout.Button("Flee From Player"))
            {
                FleeFromThumper(currentTarget.position);
            }
            if (GUILayout.Button("Gib"))
            {
                Gib();
            }
            if (isWorker)
            {
                if (GUILayout.Button("Scream"))
                {
                    Scream();
                }
                if (GUILayout.Button("Spit"))
                {
                    Spit(currentTarget.position);
                }
            }
        }

        public void GoToDestination(Vector3 destination, bool estimate = false, bool run = false, FollowPathType type = FollowPathType.Default)
        {
            if (agent == null)
            {
                Debug.LogError("NavMeshAgent is null!");
                return;
            }

            Vector3 final = pathCorner != null ? pathCorner.transform.position : destination;
            if (estimate)
            {
                if (NavMesh.SamplePosition(destination, out NavMeshHit hit, 30f, NavMesh.AllAreas))
                {
                    final = hit.position;
                }
                else
                {
                    Debug.LogWarning($"Could not find valid NavMesh position near {destination}");
                    return;
                }
            }

            if (HasSquad)
            {
                final = ApplySquadAvoidance(final);
            }

            bool canWeReachThePoint = agent.CalculatePath(final, new NavMeshPath());
            if (!canWeReachThePoint)
            {
                // see if we can glide there
                RaycastHit rayHit;
                if (Physics.Raycast(transform.position + new Vector3(0, 3f, 0), final - transform.position, out rayHit, Vector3.Distance(transform.position, final)))
                {
                    Debug.LogWarning($"Cannot reach {final} because of obstruction by {rayHit.collider.name}");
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


            if (!canMove)
                return;

            NavMeshPath path = new NavMeshPath();
            bool hasPath = agent.CalculatePath(final, path);

            if (!hasPath || path.status == NavMeshPathStatus.PathInvalid)
            {
                if (TryGlideToDestination(final))
                    return;

                Debug.LogWarning($"Cannot reach {final} because path is invalid and glide fallback failed.");
                return;
            }

            if (path.status == NavMeshPathStatus.PathComplete)
            {
                agent.SetPath(path);
                return;
            }

            if (!isFleeing) // if we're fleeing, we dont want to try to glide, we just want to run away
            {
                if (path.status == NavMeshPathStatus.PathPartial)
                {
                    if (TryGlideToDestination(final))
                        return;

                    Vector3 lastCorner = path.corners != null && path.corners.Length > 0 ? path.corners[path.corners.Length - 1] : final;
                    Debug.LogWarning($"Path to {final} is partial. Last reachable point: {lastCorner}");

                    // lets try to walk to the next point we can reach instead, then glide
                    if (path.corners.Length > 1)
                    {
                        Vector3 nextCorner = path.corners[path.corners.Length - 1];
                        agent.SetDestination(nextCorner);
                        float distanceToNextCorner = Vector3.Distance(transform.position, nextCorner);
                        float timetoNextCorner = distanceToNextCorner / agent.speed;
                        this.DelayedAction(timetoNextCorner, () =>
                        {
                            if (canMove)
                                TryGlideToDestination(final);
                        });
                    }
                    else
                    {
                        Debug.LogWarning($"No reachable corners in path to {final}. Cannot proceed.");
                    }

                    return;
                }
            }

            agent.SetPath(path);
        }

        private Vector3 avoidanceVelocity = Vector3.zero;
        private float avoidanceSmoothTime = 0.18f;
        private float avoidancePredictTime = 0.7f;

        private Vector3 ApplySquadAvoidance(Vector3 desiredDestination)
        {
            if (!HasSquad)
                return desiredDestination;

            Vector3 myFuturePos = transform.position + agent.velocity * avoidancePredictTime;
            Vector3 push = Vector3.zero;
            int nearbyCount = 0;

            foreach (var other in squadMembers)
            {
                if (other == null || other == this || other.isDead)
                    continue;

                Vector3 otherFuturePos = other.transform.position + other.agent.velocity * avoidancePredictTime;
                Vector3 delta = myFuturePos - otherFuturePos;
                float dist = delta.magnitude;

                if (dist <= 0.001f || dist > squadAvoidRadius)
                    continue;

                Vector3 avoidanceDir = delta.normalized * ((squadAvoidRadius - dist) / squadAvoidRadius);
                push += avoidanceDir;
                nearbyCount++;
            }

            if (currentTarget != null && squadMembers.Count > 1)
            {
                int myIndex = squadMembers.IndexOf(this);
                float angleStep = 360f / squadMembers.Count;
                float angle = angleStep * myIndex;
                Vector3 toTarget = (currentTarget.position - transform.position).normalized;
                Vector3 sideDir = Quaternion.Euler(0, angle, 0) * toTarget;
                Vector3 tacticalOffset = sideDir * 2.5f;

                desiredDestination = currentTarget.position - toTarget * 2.5f + tacticalOffset;
            }

            if (nearbyCount > 0)
            {
                avoidanceVelocity = Vector3.Lerp(avoidanceVelocity, push.normalized * squadSeparationForce, avoidanceSmoothTime);
                desiredDestination += avoidanceVelocity;
            }
            else
            {
                avoidanceVelocity = Vector3.Lerp(avoidanceVelocity, Vector3.zero, avoidanceSmoothTime);
            }

            // amke sure we navmesh on
            if (NavMesh.SamplePosition(desiredDestination, out NavMeshHit finalHit, int.MaxValue, NavMesh.AllAreas))
            {
                desiredDestination = finalHit.position;
            }
            else
            {
                Debug.LogWarning($"Could not find valid NavMesh position near {desiredDestination} after squad avoidance.");
            }

            return desiredDestination;
        }

        private bool CanSquadAttackNow()
        {
            if (!HasSquad)
                return true;

            if (IsLeader)
                return true;

            if (Time.time - lastSquadAttackTime < 1.0f)
                return false;

            return true;
        }

        private bool TryGlideToDestination(Vector3 destination)
        {
            GlideTo(destination);
            return true;
        }

        public override Color GetBloodColor()
        {
            // bright green with a hint of white
            return new Color(0.5f, 1f, 0.5f, 1f);
        }

        public override string GetCurrentState()
        {
            return currentState.ToString();
        }

        public override void HandleForceChangeState(string newState)
        {
            if (Enum.TryParse(newState, out State parsedState))
            {
                currentState = parsedState;
                HandleStateChange();
            }
            else
            {
                Debug.LogWarning($"Invalid state: {newState}");
            }
        }

        protected override void HandleStateChange()
        {
            // idfk
        }
        public float lastDamageSound = 0f;
        public float damageSoundDelay = 0.05f;
        public void PainSound()
        {
            if (Time.time - lastDamageSound < damageSoundDelay)
                return;
            switch (RandomInt(0, 1))
            {
                case 0:
                    audioSource.EmitSound("antlion_pain1");
                    break;
                case 1:
                    audioSource.EmitSound("antlion_pain2");
                    break;
            }
        }

        protected override void OnDie()
        {
            PainSound();
            if (isWorker)
            {
                Gib();
            }
            // remove from allAntlions list
            allAntlions.Remove(this);
        }

        public void OnDestroy()
        {
            allAntlions.Remove(this);
        }

        public override void TakeDamage(float damage)
        {
            OnTakeDamage();
            base.TakeDamage(damage);
        }

        public override void TakeDamage(float damage, string damager)
        {
            OnTakeDamage();
            base.TakeDamage(damage, damager);
        }

        public override void TakeDamage(float damage, GTHealth.DamageType type, string damager)
        {
            OnTakeDamage();
            base.TakeDamage(damage, type, damager);
        }

        public override void TakeDamage(float damage, GTHealth.DamageType type, Vector3 hitPoint, Vector3 normalHit)
        {
            OnTakeDamage();
            base.TakeDamage(damage, type, hitPoint, normalHit);
        }

        public override void TakeDamage(float damage, GTHealth.DamageType type)
        {
            OnTakeDamage();
            base.TakeDamage(damage, type);
        }

        public override void TakeDamage(float damage, GTHealth.DamageType type, Vector3 hitPoint, Vector3 normalHit, string damager)
        {
            OnTakeDamage();
            base.TakeDamage(damage, type, hitPoint, normalHit, damager);
        }

        public void OnTakeDamage()
        {
            if (isDead)
            {
                return;
            }
            PainSound();
            if (currentTarget == null) // MUSNT BE IN COMBAT!
            {
                FleeDamage();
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

            if (isFleeing)
                return null;

            // looks for any targets to, yeah.
            // npc check first, closest and lowest health wins, dead get ignored.
            GNPC[] allGNPCs = Plugin.SpawnedGNPCs_GNPCType.ToArray();
            Transform closest = null;
            float closestDistance = float.MaxValue;
            float lowestHealth = float.MaxValue;
            for (int i = 0; i < allGNPCs.Length; i++)
            {
                GNPC npc = allGNPCs[i];
                if (npc == null || npc.NpcClass == NpcClass || npc.IsDead)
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

            if (!controlledByPlayer)
            {
                // also check for player, player is mainly a priority
                Transform player = GlobalGorillaTransform;
                if (player != null && CanSee(player) && !controlledByPlayer)
                {
                    float distance = Vector3.Distance(transform.position, player.position);
                    float health = GTHealth.Instance.currentHealth;
                    if (distance < closestDistance || (distance == closestDistance && health < lowestHealth))
                    {
                        closestDistance = distance;
                        lowestHealth = health;
                        closest = player;
                    }
                }
            }

            if (!controlledByPlayer)
            {
                // finally, check all players
                for (int i = 0; i < GlobalPlayerManager.Instance.ActiveRigs.Count; i++)
                {
                    VRRig rig = GlobalPlayerManager.Instance.ActiveRigs[i];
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
            }

            if (closest == null)
                return null;

            currentTarget = closest;

            if (HasSquad)
            {
                sharedEnemyTarget = closest;
                sharedEnemyLastKnownPosition = closest.position;

                ShareEnemyToSquad(closest);
            }
            return closest;
        }

        public bool CanSee(Transform pos)
        {
            RaycastHit hit;
            Vector3 eyePos = EyePosition();
            Vector3 targetPos = pos.position;
            if (Physics.Raycast(eyePos, (targetPos - eyePos).normalized, out hit, Vector3.Distance(eyePos, targetPos), groundLayer))
            {
                // If we hit the target directly or its root, we can see it
                if (hit.transform == pos || hit.transform.root == pos.root)
                    return true;
            }
            else
            {
                // we could see it
                return true;
            }
            return false;
        }

        public void Spit(Vector3 target)
        {
            if (!canMove || !isWorker) // workers are the only ones that spit
                return; // Already unable to move, probably already spitting
            canMove = false;

            Scream();

            animator.CrossFade("Spit", 0.08f);
            this.DelayedAction(1.41f, () =>
            {
                // spit sound
                string soundBase = "antlion_shoot";
                audioSource.EmitSound(soundBase + Random.Range(1, 3)); // antlion_shoot1 or antlion_shoot2 or antlion_shoot3

                Vector3 spitPosition = NPCModelData.GetPointPosition("spit");
                Vector3 targetPosition = currentTarget.position;
                float spitSpeed = 10f;
                int rounds = UnityEngine.Random.Range(2, 4);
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
                    LionSpit.SpawnSpit(hasABigOneSpawned ? Random.Range(1, 2) : 3, spitPosition + randomOffset, spitVelocity, false, finalTarget);
                    if (!hasABigOneSpawned)
                        hasABigOneSpawned = true;
                }
            });
            this.DelayedAction(2.00f, () =>
            {
                canMove = true;
                if (isRunning)
                    Run();
                else
                    Walk();
            });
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

            float arcMultiplier = Mathf.Clamp01(xz / 10f);
            float extraArc = Mathf.Lerp(0f, 6f, arcMultiplier);
            float adjustedY = y + extraArc;

            float underSqrt = speed2 * speed2 - gravity * (gravity * xz * xz + 2 * adjustedY * speed2);

            if (underSqrt < 0)
                return false; // No solution

            float sqrt = Mathf.Sqrt(underSqrt);

            float angle = Mathf.Atan2(speed2 - sqrt, gravity * xz);

            Vector3 dirXZ = toTargetXZ.normalized;
            velocity = dirXZ * Mathf.Cos(angle) * speed + Vector3.up * Mathf.Sin(angle) * speed;
            return true;
        }

        private IEnumerable<Antlion> GetSquadCandidates()
        {
            if (!HasSquad)
                yield break;

            for (int i = 0; i < allAntlions.Count; i++)
            {
                var a = allAntlions[i];
                if (a == null || a == this)
                    continue;

                if (a.HasSquad && a.squadName == squadName)
                    yield return a;
            }
        }

        private void ShareEnemyToSquad(Transform enemy)
        {
            if (!HasSquad || enemy == null)
                return;

            for (int i = 0; i < squadMembers.Count; i++)
            {
                var member = squadMembers[i];
                if (member == null || member == this || member.isDead)
                    continue;

                if (member.currentTarget == null || member.currentTarget == sharedEnemyTarget)
                {
                    member.currentTarget = enemy;
                    member.sharedEnemyTarget = enemy;
                    member.sharedEnemyLastKnownPosition = enemy.position;
                }
            }
        }

        private void PropagateLeaderTarget()
        {
            if (!HasSquad || squadLeader == null)
                return;

            if (squadLeader.currentTarget != null)
            {
                foreach (var member in squadMembers)
                {
                    if (member != null && member != squadLeader && !member.isDead && member.currentTarget != squadLeader.currentTarget)
                    {
                        member.currentTarget = squadLeader.currentTarget;
                        member.sharedEnemyTarget = squadLeader.currentTarget;
                        member.sharedEnemyLastKnownPosition = squadLeader.currentTarget.position;
                    }
                }
            }
        }

        private void UpdateSquad()
        {
            if (!HasSquad)
            {
                squadLeader = null;
                squadMembers.Clear();
                return;
            }

            squadMembers.Clear();
            foreach (var a in GetSquadCandidates())
            {
                if (a != null && !a.isDead)
                    squadMembers.Add(a);
            }
            squadMembers.Add(this);

            squadLeader = null;
            for (int i = 0; i < squadMembers.Count; i++)
            {
                if (!squadMembers[i].IsSilentMember)
                {
                    squadLeader = squadMembers[i];
                    break;
                }
            }

            if (squadLeader == null)
                squadLeader = null;
        }

        public void IdleSound()
        {
            if (audioSource == null)
            {
                return;
            }
            switch (RandomInt(0, 4))
            {
                case 0:
                    audioSource.EmitSound("antlion_idle1", 1f, 1f);
                    break;
                case 1:
                    audioSource.EmitSound("antlion_idle2", 1f, 1f);
                    break;
                case 2:
                    audioSource.EmitSound("antlion_idle3", 1f, 1f);
                    break;
                case 3:
                    audioSource.EmitSound("antlion_idle4", 1f, 1f);
                    break;
                case 4:
                    audioSource.EmitSound("antlion_idle5", 1f, 1f);
                    break;
            }
        }

        protected override void Think()
        {
            if (Time.time - lastSquadUpdateTime > squadMemberUpdateInterval)
            {
                lastSquadUpdateTime = Time.time;
                UpdateSquad();
            }

            if (IsLeader)
            {
                if (currentTarget != lastLeaderTarget)
                {
                    lastLeaderTarget = currentTarget;
                    PropagateLeaderTarget();
                }
            }

            Look();

            UpdateAI();
        }

        public float lastIdleSound = 0f;
        public float idleSoundDelay = 7f;
        public float lastSpit = 0f;
        public float spitDelay = 3f;

        public void UpdateAI()
        {
            for (int i = 0; i < allAntlions.Count; i++)
            {
                Antlion other = allAntlions[i];
                if (other == null || other == this || other.isDead)
                    continue;

                float dist = Vector3.Distance(transform.position, other.transform.position);
                if (dist < 0.8f)
                {
                    // pick a random direction to fly away
                    Vector3 awayDir = (transform.position - other.transform.position).normalized;
                    if (awayDir == Vector3.zero)
                        awayDir = Random.onUnitSphere;
                    Vector3 flyTarget = transform.position + awayDir * 8f;

                    GlideTo(flyTarget);
                    return; // only fly away from one at a time
                }
            }

            switch (currentState)
            {
                case State.Unborrowing:
                    break;
                case State.Idle:
                    if (currentTarget != null)
                    {
                        currentState = State.Hunt;
                        Run();
                    }
                    if (Time.time - lastIdleSound > idleSoundDelay)
                    {
                        IdleSound();
                        lastIdleSound = Time.time;
                    }
                    break;
                case State.Flee:
                    GoToDestination(fleePos, true, true, FollowPathType.HandledElsewhere);
                    break;
                case State.Hunt:
                    if (currentTarget == null)
                    {
                        currentState = State.Idle;
                        if (!controlledByPlayer)
                        {
                            Walk();
                        }
                    }
                    else
                    {
                        if (isGliding || !canMove || isFleeing)
                            return;
                        GoToDestination(currentTarget.position, true, true, FollowPathType.HandledElsewhere);
                        if (isWorker)
                        {
                            if (Vector3.Distance(transform.position, currentTarget.position) < 15f && Vector3.Distance(transform.position, currentTarget.position) > 1.8f && Time.time - lastSpit > spitDelay)
                            {
                                Spit(currentTarget.position);
                                lastSpit = Time.time;
                            }
                        }
                        if (Vector3.Distance(transform.position, currentTarget.position) < 1.8f)
                        {
                            Melee();
                        }
                        if (Vector3.Distance(transform.position, currentTarget.position) > 20f)
                        {
                            // glide
                            Vector3 bestPos = GetBestGlidePos(currentTarget.position);
                            GlideTo(bestPos);
                        }
                    }
                    break;
            }
        }
    }
}
