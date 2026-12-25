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
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.AI;
using static GPhys.Types.Objects.CrabSynth;
using static GPhys.Types.Objects.FloorTurret;

namespace GPhys.Types.Objects.BossNPCs
{
    public class BigMama : GNPC
    {
        public class Mortar : TempEntity
        {
            public Rigidbody body;
            public Vector3 velocity;
            public Vector3 targetPosition;
            public bool didHit = false;

            private float timeAlive;
            private Vector3 startPosition;
            private Vector3 controlPoint;
            private float curveDuration = 0f;
            private float curveT = 0f;

            private BigMama possessedOwner;

            public static void SpawnSpit(Vector3 position, Vector3 velocity, bool useAddVelocity = false, Vector3 targetPosition = default, Collider ignoreCollider = null, BigMama possessedOwner = null)
            {
                Quaternion randomRotation = Quaternion.Euler(UnityEngine.Random.Range(0f, 360f), UnityEngine.Random.Range(0f, 360f), UnityEngine.Random.Range(0f, 360f));
                GameObject preCache = Instantiate(Plugin.Instance.mortarPrefab, position, randomRotation);
                preCache.transform.localScale *= 2.5f;
                Physics.IgnoreCollision(preCache.GetComponent<Collider>(), ignoreCollider);

                Mortar spit = preCache.AddComponent<Mortar>();
                spit.possessedOwner = possessedOwner;
                spit.body = preCache.GetComponent<Rigidbody>();
                spit.velocity = velocity;
                spit.targetPosition = targetPosition;
                spit.Spawn();
                spit.timeAlive = 0f;

                spit.startPosition = position;

                Vector3 toTarget = targetPosition - position;
                Vector3 toTargetXZ = new Vector3(toTarget.x, 0f, toTarget.z);
                float horizontalDistance = toTargetXZ.magnitude;
                float arcHeight = Mathf.Max(3f, horizontalDistance * 0.4f + 2f);

                Vector3 mid = Vector3.Lerp(position, targetPosition, 0.5f);
                spit.controlPoint = mid + Vector3.up * arcHeight;

                float distance = CalculateBezierLength(position, spit.controlPoint, targetPosition, 24);
                spit.curveDuration = Mathf.Max(0.1f, distance / 10f);
                spit.curveT = 0f;

                if (spit.body != null)
                {
                    spit.body.useGravity = false;
                }
            }

            public override void Start()
            {
                ActiveTempEntities.Add(this);
            }

            public void FixedUpdate()
            {
                if (didHit)
                    return;

                timeAlive += Time.fixedDeltaTime;

                if (curveT < 1f)
                {
                    float deltaTime = Mathf.Max(Time.fixedDeltaTime, 0.0001f);
                    curveT += deltaTime / Mathf.Max(0.0001f, curveDuration);
                    curveT = Mathf.Clamp01(curveT);

                    Vector3 currentPos = body != null ? body.position : transform.position;
                    Vector3 newPos = CalculateBezierPoint(curveT, startPosition, controlPoint, targetPosition);

                    if (body != null)
                    {
                        Vector3 moveDelta = newPos - currentPos;
                        Vector3 moveVelocity = moveDelta / deltaTime;
                        body.MovePosition(newPos);
                        body.velocity = moveVelocity;
                    }
                    else
                    {
                        transform.position = newPos;
                    }

                    if (curveT >= 1f && body != null)
                    {
                        body.useGravity = true;
                        body.velocity = CalculateBezierVelocity(1f, startPosition, controlPoint, targetPosition);
                    }
                }
                else if (body != null)
                {
                    body.useGravity = true;
                }
            }

            public override void Spawn()
            {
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
                GetComponentInChildren<ParticleSystem>().Stop();
                Instantiate(Plugin.Instance.mortarBoomPrefab, transform.position, Quaternion.identity);
                this.GetComponent<Collider>().enabled = false;
                this.GetComponent<Rigidbody>().useGravity = true;
                Destroy(gameObject, 8f);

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

                GNPC[] allGNPCs = Plugin.SpawnedGNPCs_GNPCType.ToArray();
                for (int i = 0; i < allGNPCs.Length; i++)
                {
                    GNPC npc = allGNPCs[i];
                    if (npc == null || npc.NpcClass == "Xen-Headcrab" || npc.IsDead)
                        continue;

                    float distance = Vector3.Distance(npc.transform.position, transform.position);
                    if (distance <= 5f)
                    {
                        npc.TakeDamage(120f, "Big Mama");
                    }
                }

                if (possessedOwner)
                    foreach (var head in RetroPlayerTargets.RemoteHeads())
                        if (head && head.position.isCloseTo(transform.position, 5f))
                            RetroPlayerTargets.DamageRemote(head, 120f, "Big Mama", possessedOwner, GTHealth.DamageType.Acid);

                if (GlobalGorillaTransform.position.isCloseTo(transform.position, 5f))
                {
                    GTHealth.Instance.Damage(120f, GTHealth.DamageType.Acid, "Big Mama");
                }
            }

            private static Vector3 CalculateBezierPoint(float t, Vector3 p0, Vector3 p1, Vector3 p2)
            {
                float u = 1 - t;
                return u * u * p0 + 2 * u * t * p1 + t * t * p2;
            }

            private static Vector3 CalculateBezierVelocity(float t, Vector3 p0, Vector3 p1, Vector3 p2)
            {
                t = Mathf.Clamp01(t);
                return 2f * ((1f - t) * (p1 - p0) + t * (p2 - p1));
            }

            private static float CalculateBezierLength(Vector3 p0, Vector3 p1, Vector3 p2, int segments)
            {
                float length = 0f;
                Vector3 prev = p0;
                for (int i = 1; i <= segments; i++)
                {
                    float t = i / (float)segments;
                    Vector3 pt = CalculateBezierPoint(t, p0, p1, p2);
                    length += Vector3.Distance(prev, pt);
                    prev = pt;
                }
                return length;
            }
        }
        public override string NpcClass => "Xen-Headcrab";

        public enum State
        {
            Idle,
            Hunt, // got somebody to be angry at
        }
        public State currentState = State.Idle;

        // important stuffs
        public NavMeshAgent agent;
        public Animator animator;

        // anim events
        public const string BIG_AE_STEP1 = "BIG_AE_STEP1";
        public const string BIG_AE_STEP2 = "BIG_AE_STEP2";
        public const string BIG_AE_STEP3 = "BIG_AE_STEP3";
        public const string BIG_AE_STEP4 = "BIG_AE_STEP4";
        public const string BIG_AE_SACK = "BIG_AE_SACK"; // sloshing of the testicle
        public const string BIG_AE_BIRTH = "BIG_AE_BIRTH"; // birth
        public const string BIG_AE_MORTAR = "BIG_AE_MORTAR"; // mortar attack

        // anim delays
        public float StepSoundDelay = 0.1f;
        public float SackSoundDelay = 0.1f;
        public float BirthDelay = 0.1f;
        public float MortarDelay = 0.1f;

        private float lastStep1SoundTime = 0f;
        private float lastStep2SoundTime = 0f;
        private float lastStep3SoundTime = 0f;
        private float lastStep4SoundTime = 0f;

        private float lastSackSoundTime = 0f;
        public float lastBirthTime = 0f;
        public float lastMortarTime = 0f;

        // movement
        public bool CanMove = true;

        public enum MoveType
        {
            Walk,
            Run
        }
        public MoveType moveType = MoveType.Walk;

        public float WalkSpeed = 2f;
        public float RunSpeed = 6f;

        // other
        public Transform currentTarget;

        public bool OverrideMusic = false;
        internal bool BspEncounter { get; set; }
        internal bool BspTravelling { get; set; }
        internal Action BspDamageApplied { get; set; }

        public string[] FootSounds = new string[]{
            "bigmama_step1",
            "bigmama_step2",
            "bigmama_step3",
            "bigmama_step4"
        };
        public string[] BirthSounds = new string[]{
            "bigmama_birth1",
            "bigmama_birth2",
            "bigmama_birth3"
        };
        public string[] ChildDieSounds = new string[]{
            "bigmama_childdie1",
            "bigmama_childdie2",
            "bigmama_childdie3"
        };
        public string[] DeathSounds = new string[]{
            "bigmama_die1"
        };
        public string[] AttackSounds = new string[]{
            "bigmama_attack1",
            "bigmama_attack2",
            "bigmama_attack3"
        };
        public string[] AttackHitSounds = new string[]{
            "claw_strike1",
            "claw_strike2",
            "claw_strike3"
        };
        public string[] AlertSounds = new string[]{
            "bigmama_alert1",
            "bigmama_alert2",
            "bigmama_alert3"
        };
        public string[] PainSounds = new string[]{
            "bigmama_pain2",
            "bigmama_pain4",
            "bigmama_pain5"
        };

        public int m_crabCount = 0;

        protected override void Start()
        {
            maxHealth = 225;
            agent = GetComponent<NavMeshAgent>();
            animator = GetComponentInChildren<Animator>();
            agent.acceleration = 999;
            agent.stoppingDistance = 3f;
            agent.autoBraking = false;
            agent.avoidancePriority = 0;
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.NoObstacleAvoidance;

            if (!MusicPlayer.IsPlaying() && OverrideMusic)
            {
                MusicPlayer.PlayMusic(2);
            }

            this.RagdollCounterpart = PrecacheAsset<GameObject>("BigMamaRagdoll_P");
            this.CustomRagdollManag += (gameobject) =>
            {
                GameObject obj = (GameObject)gameobject;

                obj.GetComponentsInChildren<SkinnedMeshRenderer>().ForEach((renderer) =>
                {
                    renderer.updateWhenOffscreen = true;
                });
                this.gameObject.GetComponentsInChildren<SkinnedMeshRenderer>().ForEach((renderer) =>
                {
                    renderer.enabled = false;
                });
                bool isMoving = agent.velocity.magnitude > 0.2f && CanMove;
                bool isRunning = isBeingMindControlled ? agent.speed == RunSpeed : moveType == MoveType.Run;
                obj.GetComponentInChildren<Animator>().SetFloat("BIG_AE_MOVE", isMoving ? (isRunning ? 2f : 1f) : 0f);
                obj.GetComponentInChildren<Animator>().Play(animator.GetCurrentAnimatorStateInfo(0).fullPathHash, 0, animator.GetCurrentAnimatorStateInfo(0).normalizedTime);
                obj.GetComponentInChildren<Animator>().playbackTime = animator.playbackTime;
                Destroy(obj.GetComponentInChildren<Animator>(), 0.01f);
                this.DelayedAction(0.01f, () =>
                {
                    obj.GetComponentInChildren<Animator>().enabled = false;
                });
            };
            base.Start();
        }

        public override Vector3 EyePosition()
        {
            return transform.position + Vector3.up * 2f;
        }

        public void Update()
        {
            if (IsDead)
                return;

            // animations
            bool isMoving = BspEncounter ? BspTravelling : agent.velocity.magnitude > 0.2f && CanMove;
            bool isRunning = moveType == MoveType.Run;
            animator.SetFloat("BIG_AE_MOVE", isMoving ? (isRunning ? 2f : 1f) : 0f, 0.25f, Time.deltaTime);

            // noises
            float f1 = animator.GetFloat(BIG_AE_STEP1);
            float f2 = animator.GetFloat(BIG_AE_STEP2);
            float f3 = animator.GetFloat(BIG_AE_STEP3);
            float f4 = animator.GetFloat(BIG_AE_STEP4);
            float fSack = animator.GetFloat(BIG_AE_SACK);

            if (f1 > 0.5f) PlayFootstepSound(0);
            if (f2 > 0.5f) PlayFootstepSound(1);
            if (f3 > 0.5f) PlayFootstepSound(2);
            if (f4 > 0.5f) PlayFootstepSound(3);
            if (fSack > 0.5f)
            {
                float currentTime = Time.time;
                if (currentTime - lastSackSoundTime >= SackSoundDelay && RandomInt(0, 100) < 30)
                {
                    this.EmitSound("bigmama_sack"+RandomInt(1,3), 0.4f);
                    lastSackSoundTime = currentTime;
                }
            }

            if (isBeingMindControlled || BspEncounter || !agent.isOnNavMesh) return;
            if (!CanMove)
            {
                agent.SetDestination(transform.position);
                agent.destination = transform.position;
                agent.isStopped = true;
                agent.velocity = Vector3.zero;
            }
            else
            {
                agent.isStopped = false;
            }
        }

        public void Spawn()
        {
            if (!CanMove)
                return;
            CanMove = false;
            animator.CrossFade("Spawn", 0.1f);
            this.DelayedAction(0.08f, () => { Birth(); });
            this.DelayedAction(1.250f, () => { CanMove = true; ResetAnims(); agent.enabled = true; });
        }

        public void Melee() => Melee(null);

        private void Melee(Vector3? possessedAim)
        {
            if (!CanMove)
                return;
            CanMove = false;
            int meleeType = RandomInt(1,3);
            switch (meleeType)
            {
                case 1:
                    animator.CrossFade("Melee1", 0.1f);
                    this.DelayedAction(0.08f, () => { 
                        this.EmitSound(AttackSounds[RandomInt(0, AttackSounds.Length - 1)]); 
                        this.EmitSound(AlertSounds[RandomInt(0, AlertSounds.Length - 1)]);
                        MeleeDamage(1, possessedAim);
                    });
                    this.DelayedAction(0.792f, () => { CanMove = true; ResetAnims(); });
                    break;
                case 2:
                    animator.CrossFade("Melee2", 0.1f);
                    this.DelayedAction(0.08f, () =>
                    {
                        this.EmitSound(AlertSounds[RandomInt(0, AlertSounds.Length - 1)]);
                        MeleeDamage(2, possessedAim);
                    });
                    this.DelayedAction(0.917f, () => { CanMove = true; ResetAnims(); });
                    break;
                case 3:
                    animator.CrossFade("Melee3", 0.1f);
                    this.DelayedAction(0.15f, () =>
                    {
                        this.EmitSound(AttackSounds[RandomInt(0, AttackSounds.Length - 1)]);
                    });
                    this.DelayedAction(0.20f, () =>
                    {
                        MeleeDamage(3, possessedAim);
                    });
                    this.DelayedAction(0.30f, () =>
                    {
                        // ballsack slosh
                        this.EmitSound("bigmama_sack" + RandomInt(1, 3), 0.4f);
                    });
                    this.DelayedAction(1.667f, () => { CanMove = true; ResetAnims(); }); // hehe 67
                    break;
            }
        }

        public void MeleeDamage(int meleeType) => MeleeDamage(meleeType, null);

        private void MeleeDamage(int meleeType, Vector3? possessedAim)
        {
            Transform victim = possessedAim.HasValue
                ? isBeingMindControlled ? PossessionAimVictim(possessedAim.Value, 4f) : null
                : currentTarget;
            if (IsDead || !victim || !victim.position.isCloseTo(transform.position, 4f))
                return;

            Vector3 velocity = Vector3.zero;
            float damage = 0f;
            switch (meleeType)
            {
                case 1:
                    velocity = (victim.position - transform.position).normalized * 15f + Vector3.up * 5f;
                    damage = 60f;
                    break;
                case 2:
                    velocity = (victim.position - transform.position).normalized * 15f + Vector3.up * 5f;
                    damage = 60f;
                    break;
                case 3:
                    velocity = (victim.position - transform.position).normalized * 15f + Vector3.up * 5f;
                    damage = 60f;
                    break;
            }

            if (GlobalGorillaTransform && victim.root == GlobalGorillaTransform.root)
            {
                GTHealth.Instance.Damage(damage, "Big Mama");
                GTHealth.Instance.DoLaunch(velocity);
            }
            else
            {
                GPhys.PhysNetwork.PhysNetworking.DamageFromPossession(this, victim.GetComponentInParent<VRRig>(), damage, GTHealth.DamageType.Slash);
                GNPC npc = victim.GetComponentInParent<GNPC>();
                if (npc != null)
                {
                    npc.TakeDamage(damage, "Big Mama");
                }
            }
            this.EmitSound(AttackHitSounds[RandomInt(0, AttackHitSounds.Length - 1)]);
        }

        public void Birth()
        {
            if (m_crabCount > 20)
                return; // no crabs allowed!
            Headcrab crab = (Headcrab)Plugin.Instance.SpawnHeadcrab(transform.position, Quaternion.identity, HeadcrabType.Baby);
            m_crabCount++;
            Physics.IgnoreCollision(crab.GetComponent<Collider>(), transform.FindBone("Bone03").GetComponent<Collider>());
            crab.onDeathOrDestroyed += () => { m_crabCount--; Mourn(); }; // we decrement the count when the crab dies or is destroyed, and then cry out in mourning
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
                return false; // no arc works, sorry mama

            float sqrt = Mathf.Sqrt(underSqrt);

            float angle = Mathf.Atan2(speed2 - sqrt, gravity * xz);

            Vector3 dirXZ = toTargetXZ.normalized;
            velocity = dirXZ * Mathf.Cos(angle) * speed + Vector3.up * Mathf.Sin(angle) * speed;
            return true;
        }

        public void MortarSpit()
        {
            if (currentTarget) MortarSpitAt(currentTarget.position);
        }

        protected internal override float PossessedAttackInterval => .8f;

        protected internal override bool UsesNativePossessedGait => true;
        protected internal override bool PossessedMovementLocked => !CanMove;
        protected internal override float PossessedGroundSpeed(float speed, bool sprint) => sprint ? RunSpeed : WalkSpeed;

        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            if (reload) return false;
            Spit(PossessionAimPoint(aim, 25f));
            return true;
        }

        protected internal override bool UsePossessedSecondary(Vector3 aim)
        {
            Melee(aim);
            return true;
        }

        private void MortarSpitAt(Vector3 targetPos)
        {
            Log.Info("MortarSpit called");
            Vector3 basePos = transform.FindBone("Bip01 Spine").GetComponent<Collider>().bounds.center;
            Vector3 spitVelocity;
            if (!CalculateProjectileVelocity(basePos, targetPos, 5, out spitVelocity))
            {
                spitVelocity = (targetPos - basePos).normalized * 5f;
            }
            Mortar.SpawnSpit(basePos, spitVelocity, false, targetPos, transform.FindBone("Bip01 Spine").GetComponent<Collider>(), isBeingMindControlled ? this : null);
            // squelch, pick any
            this.EmitSound("bigmama_sack" + RandomInt(1, 3));
            // and attack sound
            this.EmitSound(AttackSounds[RandomInt(0, AttackSounds.Length - 1)]);
        }

        public void Spit() => Spit(null);

        private void Spit(Vector3? possessedAim)
        {
            if (!CanMove)
                return;
            CanMove = false;
            animator.CrossFade("Mortar", 0.1f);
            this.DelayedAction(0.10f, () =>
            {
                if (IsDead) return;
                if (!possessedAim.HasValue) MortarSpit();
                else if (isBeingMindControlled) MortarSpitAt(possessedAim.Value);
            });
            this.DelayedAction(0.667f, () => { CanMove = true; ResetAnims(); }); // 67
        }

        public void Mourn() => this.EmitSound(ChildDieSounds[RandomInt(0, ChildDieSounds.Length - 1)]);

        public void PlayFootstepSound(int stepIndex)
        {
            if (stepIndex < 0 || stepIndex >= FootSounds.Length) return;
            float currentTime = Time.time;
            float lastSoundTime = 0f;
            switch (stepIndex)
            {
                case 0: lastSoundTime = lastStep1SoundTime; break;
                case 1: lastSoundTime = lastStep2SoundTime; break;
                case 2: lastSoundTime = lastStep3SoundTime; break;
                case 3: lastSoundTime = lastStep4SoundTime; break;
            }
            if (currentTime - lastSoundTime >= StepSoundDelay)
            {
                this.EmitSound(FootSounds[stepIndex]);
                switch (stepIndex)
                {
                    case 0: lastStep1SoundTime = currentTime; break;
                    case 1: lastStep2SoundTime = currentTime; break;
                    case 2: lastStep3SoundTime = currentTime; break;
                    case 3: lastStep4SoundTime = currentTime; break;
                }
            }
        }

        public void SetDestination(Vector3 destination, MoveType moveType = MoveType.Walk)
        {
            if (!CanMove || BspEncounter) return;
            NavMeshHit hit;
            if (NavMesh.SamplePosition(destination, out hit, 1.0f, NavMesh.AllAreas))
            {
                agent.SetDestination(hit.position);
            }
            SetMoveType(moveType);
            ResetAnims();
        }

        public void SetMoveType(MoveType type)
        {
            if (!CanMove) return;
            this.moveType = type;
            agent.speed = (moveType == MoveType.Run) ? RunSpeed : WalkSpeed;
        }

        public void ResetAnims()
        {
            animator.CrossFade("Movement", 0.1f);
        }

        public override bool DeflectProjectiles()
        {
            return true;
        }

        public override Color GetBloodColor()
        {
            return Color.green;
        }

        public float lastPainSoundTime = 0f;
        public float painSoundDelay = 0.5f;

        protected override void OnTakeDamage(float damage)
        {
            BspDamageApplied?.Invoke();
            // ow
            if (Time.time - lastPainSoundTime > painSoundDelay || RandomInt(0, 100) < 10) // 10% chance to play pain sound even if delay hasn't passed
            {
                this.EmitSound(PainSounds[RandomInt(0, PainSounds.Length - 1)]);
                lastPainSoundTime = Time.time;
                painSoundDelay = RandomFloat(0.5f, 3.5f);
            }
            base.OnTakeDamage(damage);
        }

        public void OnGUI()
        {
            return;
            if (GUILayout.Button("Set Target To Player"))
            {
                currentTarget = GlobalGorillaTransform;
            }
            if (GUILayout.Button("Go To Target (Walk)"))
            {
                if (currentTarget != null)
                {
                    SetDestination(currentTarget.position, MoveType.Walk);
                }
            }
            if (GUILayout.Button("Go To Target (Run)"))
            {
                if (currentTarget != null)
                {
                    SetDestination(currentTarget.position, MoveType.Run);
                }
            }
            if (GUILayout.Button("Spit Mortar"))
            {
                Spit();
            }
            if (GUILayout.Button("Spawn"))
            {
                Spawn();
            }
            if(GUILayout.Button("Melee"))
            {
                Melee();
            }
        }

        public float lastLookCheck = 0f;
        public float lookDelay = 1f;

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
                if (npc == null || npc.NpcClass == this.NpcClass || npc.IsDead)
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
            // the player counts too. the player counts MOST
            Transform player = GlobalGorillaTransform;
            if (player != null && CanSee(player))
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

            if (closest == null)
                return null;

            currentTarget = closest;
            return closest;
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
            this.EmitSound(DeathSounds[RandomInt(0, DeathSounds.Length - 1)]);
            CanMove = false;
        }

        protected override void Think()
        {
            if (IsDead)
                return;
            Look();
            UpdateAI();
        }

        public Vector3 pPoint;
        public float pTime;
        public float pDelay = 15f;

        public float lastSpit = 0f;
        public float spitDelay = 5f;
        public float lastBirth = 0f;
        public float birthDelay = 10f;

        public void UpdateAI()
        {
            if (CanMove)
            {
                // 1 in 100 chance every second to just. give birth. in the middle of a fight
                if (RandomInt(0, 25) < 15 && Time.time - lastBirth > birthDelay)
                {
                    Spawn();
                    lastBirth = Time.time;
                    birthDelay = RandomFloat(1f, 7f);
                    return;
                }
            }
            switch (currentState)
            {
                case State.Idle:
                    if (currentTarget != null)
                    {
                        currentState = State.Hunt;
                    }
                    else
                    {
                        // every 15 seconds she wanders off to a random bit of navmesh
                        if (Time.time - pTime > pDelay)
                        {
                            pTime = Time.time;
                            Vector3 randomPoint = transform.position + UnityEngine.Random.insideUnitSphere * 20f;
                            NavMeshHit hit;
                            if (NavMesh.SamplePosition(randomPoint, out hit, 20f, NavMesh.AllAreas))
                            {
                                pPoint = hit.position;
                                SetDestination(pPoint, MoveType.Walk);
                            }
                        }
                    }
                    break;
                case State.Hunt:
                    if (currentTarget == null)
                    {
                        currentState = State.Idle;
                    }
                    else
                    {
                        if (CanMove)
                        {

                            SetDestination(currentTarget.position, MoveType.Run);
                            SetMoveType(MoveType.Run);
                            float distance = Vector3.Distance(transform.position, currentTarget.position);

                            if (distance < 4f)
                            {
                                Melee();
                                return;
                            }
                            else if (distance < 15f && Time.time - lastSpit > spitDelay)
                            {
                                Spit();
                                lastSpit = Time.time;
                                spitDelay = RandomFloat(2f, 10f);
                                return;
                            }
                        }
                    }
                    break;
            }
        }
    }
}
