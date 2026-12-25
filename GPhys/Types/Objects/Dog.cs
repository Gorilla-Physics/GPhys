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
using GPhys.PhysNetwork;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.AI;
using static GPhys.Types.Objects.CrabSynth;

namespace GPhys.Types.Objects
{
    public class Dog : GNPC
    {
        public override string NpcClass => "Friendly";

        public enum State
        {
            Idle,
            FollowLeader,
            PlayingFetch,
            Hunt, // we're fighting combine
            Flee, // fuck this its useless to fight (mainly when we fight a ministrider and we're low on health)
        }
        public State currentState = State.Idle;

        public enum MovementType
        {
            Walk,
            Run
        }
        public MovementType movementType = MovementType.Walk;

        public DogFootIK LeftForwardFootIK;
        public DogFootIK LeftBackFootIK;
        public DogFootIK RightForwardFootIK;
        public DogFootIK RightBackFootIK;

        public enum LookAtType
        {
            BaseAgentRotation,
            ForceLookAt, 
        }
        public LookAtType lookAtType = LookAtType.BaseAgentRotation;

        private Vector3 currentLookAt; // we use moveto

        public Transform currentTarget;

        public Animator animator;
        public NavMeshAgent agent;

        public float walkSpeed = 1.3f;
        public float runSpeed = 6.9f;

        public bool canMove = true;

        public float lookAtSpeed = 45f;

        public PhysicObject fetchTarget;

        // if not we use the cmatrix and then check if "Dog_Model.Hand_R" is 2 units away and then if it is set the rb of the physics object
        // to kinematic and parent it to "Dog_Model.Hand_R"
        public bool isHoldingFetchTarget = false;

        public ParticleSystem holdingParticle;
        public ParticleSystem lauchFetchedObjectParticle;

        public bool followLeader = false;
                public Vector3 centreOfBounds;
        protected override void Start()
        {
            maxHealth = 5000;
            currentHealth = maxHealth;

            base.Start();
            StartThinking();
            this.DelayedAction(3f, () => StartThinking()); // weird fix

            animator = GetComponentInChildren<Animator>();
            agent = GetComponent<NavMeshAgent>();
            if (agent == null)
            {
                agent = gameObject.AddComponent<NavMeshAgent>();
            }

            try
            {
                Transform lbTarget = transform.FindBone("LBTarget");
                if (lbTarget == null) Log.Error("LBTarget bone not found!");
                else LeftBackFootIK = lbTarget.gameObject.AddComponent<DogFootIK>();

                Transform lfTarget = transform.FindBone("LFTarget");
                if (lfTarget == null) Log.Error("LFTarget bone not found!");
                else LeftForwardFootIK = lfTarget.gameObject.AddComponent<DogFootIK>();

                Transform rfTarget = transform.FindBone("RFTarget");
                if (rfTarget == null) Log.Error("RFTarget bone not found!");
                else RightForwardFootIK = rfTarget.gameObject.AddComponent<DogFootIK>();

                Transform rbTarget = transform.FindBone("RBTarget");
                if (rbTarget == null) Log.Error("RBTarget bone not found!");
                else RightBackFootIK = rbTarget.gameObject.AddComponent<DogFootIK>();

                if (LeftForwardFootIK == null || LeftBackFootIK == null || RightForwardFootIK == null || RightBackFootIK == null)
                {
                    Log.Error("Strider foot IK setup failed! One or more foot targets not found.");
                }
                LeftForwardFootIK.Setup(LeftForwardFootIK.footConstraint, LeftForwardFootIK.transform, groundLayer, this, "f1", 0.03f);
                LeftBackFootIK.Setup(LeftBackFootIK.footConstraint, LeftBackFootIK.transform, groundLayer, this, "f3", 0.01f);
                RightForwardFootIK.Setup(RightForwardFootIK.footConstraint, RightForwardFootIK.transform, groundLayer, this, "f2", 0.025f);
                RightBackFootIK.Setup(RightBackFootIK.footConstraint, RightBackFootIK.transform, groundLayer, this, "f4", 0.01f);
            }
            catch (Exception e)
            {
                Log.Error("Error setting up DogFootIK: " + e.Message);
            }

            this.RagdollCounterpart = PrecacheAsset<GameObject>("DogRagdoll_P");
            this.CustomRagdollManag += (gameobject) =>
            {
                GameObject obj = (GameObject)gameobject;
                Rigidbody baseRB = transform.FindBone("Dog_Model.Pelvis", obj.transform)?.GetComponent<Rigidbody>();
                baseRB.AddForce(agent.velocity, ForceMode.VelocityChange);

                obj.GetComponentsInChildren<SkinnedMeshRenderer>().ForEach((renderer) =>
                {
                    renderer.updateWhenOffscreen = true;
                });
                this.gameObject.GetComponentsInChildren<SkinnedMeshRenderer>().ForEach((renderer) =>
                {
                    renderer.enabled =
                    false;
                });
                Vector3 localVelocity = transform.InverseTransformDirection(agent.velocity);
                float moveX = localVelocity.x / agent.speed;
                float moveZ = localVelocity.z / agent.speed;
                obj.GetComponentInChildren<Animator>().SetFloat("MoveX", moveX);
                obj.GetComponentInChildren<Animator>().SetFloat("MoveZ", moveZ);
                obj.GetComponentInChildren<Animator>().Play(animator.GetCurrentAnimatorStateInfo(0).fullPathHash, 0, animator.GetCurrentAnimatorStateInfo(0).normalizedTime);
                obj.GetComponentInChildren<Animator>().playbackTime = animator.playbackTime;
                Destroy(obj.GetComponentInChildren<Animator>(), 0.01f);
                this.DelayedAction(0.01f, () =>
                {
                    obj.GetComponentInChildren<Animator>().enabled = false;
                });

                Destroy(obj.GetComponent<CapsuleCollider>());
                Destroy(obj.GetComponent<Rigidbody>());
                Destroy(obj.GetComponent<NavMeshAgent>());
            };
        }

        public void SetDestination(Vector3 destination, MovementType type = MovementType.Walk, LookAtType lookAt = LookAtType.BaseAgentRotation)
        {
            if (destination == null) return;
            if (!canMove) return;
            if (movementType != type)
            {
                SetMovementType(type);
            }
            if (lookAtType != lookAt)
            {
                SetLookAtType(lookAt);
            }
            // estimate
            NavMeshHit hit;
            if (NavMesh.SamplePosition(destination, out hit, int.MaxValue, NavMesh.AllAreas))
            {
                agent.destination = hit.position; // avoid that little hick where it stops for a second
            }
            else
            {
                agent.destination = destination; // same here
            }
        }

        public override Vector3 EyePosition()
        {
            return centreOfBounds;
        }

        public override void HandleFindSquad()
        {
            if (currentSquad != null) 
                return;

            // look for the player
            if(CanSee(GlobalGorillaTransform))
            {
                if(HEVSuit.Instance.currentSquad != null)
                {
                    JoinSquad(HEVSuit.Instance.currentSquad);
                }
                else
                {
                    Squad newSquad = Squad.CreateSquad(Squad.SquadType.HostedByPlayer, new Squad.Member(GlobalGorillaTransform, HEVSuit.Instance));
                    JoinSquad(newSquad);
                    HEVSuit.Instance.currentSquad = newSquad;
                }
                this.EmitSound("dog_playfull" + RandomInt(3, 5));
                if(currentState != State.Hunt)
                {
                    canMove = false;
                    SetLookAtType(LookAtType.ForceLookAt);
                    animator.CrossFade("Excited", 0.2f);
                    LookAt(GlobalGorillaTransform.position);
                    this.DelayedAction(3.333f, () => { canMove = true; SetMovementType(MovementType.Run, true); });
                }
            }
        }

        public override void FollowCommand(string action, string[] param)
        {
            // is he busy? check that first
            if (currentState == State.PlayingFetch || currentState == State.Hunt || currentState == State.Flee)
            {
                return;
            }

            switch (action)
            {
                case "goto":
                    if (param.Length < 3) return;

                    float x, y, z;
                    if (float.TryParse(param[0], out x) && float.TryParse(param[1], out y) && float.TryParse(param[2], out z))
                    {
                        Vector3 destination = new Vector3(x, y, z);
                        SetDestination(destination, MovementType.Run, LookAtType.BaseAgentRotation);
                    }
                    this.EmitSound("dog_playfull" + RandomInt(3, 5));
                    break;
                case "follow":
                    if (currentState != State.FollowLeader)
                    {
                        followLeader = true;
                        currentState = State.FollowLeader;
                        canMove = false;
                        this.EmitSound("dog_servo12");
                        this.EmitSound("dog_playfull" + RandomInt(3, 5));
                        animator.CrossFade("ExcitedPound", 0.2f);
                        this.DelayedAction(5f, () => { canMove = true; SetMovementType(MovementType.Run, true); });
                    }
                    else
                    {
                        followLeader = false;
                        currentState = State.Idle;
                        canMove = false;
                        animator.CrossFade("Disappointed", 0.2f);
                        this.EmitSound("dog_disappointed");
                        this.DelayedAction(6.250f, () => { canMove = true; SetMovementType(MovementType.Run, true); });
                    }
                        break;
            }
        }

        public void LookAt(Vector3 target) => currentLookAt = (target - transform.position).normalized;
        public void SetLookAtType(LookAtType type) => lookAtType = type;

        public void SetMovementType(MovementType type, bool force = false)
        {
            if (!canMove) return;
            if (movementType == type && !force) return;
            movementType = type;
            switch (movementType)
            {
                case MovementType.Walk:
                    agent.speed = walkSpeed;
                    agent.stoppingDistance = 0.5f;
                    agent.acceleration = 8f;
                    agent.angularSpeed = 120f;
                    agent.autoBraking = true;
                    animator.CrossFade("Movement", 0.2f);
                    animator.SetFloat("Run", 0f, walkSpeed, Time.deltaTime);
                    break;
                case MovementType.Run:
                    agent.speed = runSpeed;
                    agent.stoppingDistance = 0.5f;
                    agent.acceleration = 32f;
                    agent.angularSpeed = 900f;
                    agent.autoBraking = true;
                    animator.CrossFade("Movement", 0.2f);
                    animator.SetFloat("Run", 1f, runSpeed, Time.deltaTime);
                    break;
            }
        }
        public float lastBoundCheck = 0f;
        public float boundCheckInterval = 0.012f;
        public void Update()
        {
            if (isBeingMindControlled)
            {
                animator.SetFloat("Run", agent.speed == runSpeed ? 1f : 0f, .1f, Time.deltaTime);
                AnimationUpdate();
                return;
            }
            if (!canMove)
            {
                SetDestination(transform.position, movementType, lookAtType);
                agent.destination = transform.position;
                agent.isStopped = true;
                agent.velocity = Vector3.zero;
            }
            else
            {
                agent.isStopped = false;
            }

            if(movementType == MovementType.Walk)
            {
                animator.SetFloat("Run", 0f, 0.1f, Time.deltaTime);
            }
            else
            {
                animator.SetFloat("Run", 1f, 0.1f, Time.deltaTime);
            }

            AnimationUpdate();
            if (lookAtType == LookAtType.ForceLookAt)
            {
                if (agent.updateRotation)
                {
                    agent.updateRotation = false;
                }
                Vector3 targetDirection = currentLookAt;
                Quaternion targetRotation = Quaternion.LookRotation(targetDirection);
                transform.rotation = Quaternion.RotateTowards(
                    transform.rotation,
                    targetRotation,
                    lookAtSpeed * Time.deltaTime
                );
                if (currentTarget != null)
                {
                    LookAt(currentTarget.position);
                }
            }
            else if (lookAtType == LookAtType.BaseAgentRotation)
            {
                if (!agent.updateRotation)
                {
                    agent.updateRotation = true;
                }
            }
            if (Time.time - lastBoundCheck >= boundCheckInterval)
            {
                centreOfBounds = skinnedMeshRenderers[0].bounds.center;
                lastBoundCheck = Time.time;
            }
        }
        public void AnimationUpdate()
        {
            Vector3 localVelocity = transform.InverseTransformDirection(agent.velocity);
            float moveX = localVelocity.x / agent.speed;
            float moveZ = localVelocity.z / agent.speed;
            animator.SetFloat("MoveX", moveX, 0.1f, Time.deltaTime);
            animator.SetFloat("MoveZ", moveZ, 0.1f, Time.deltaTime);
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
            }
            else
            {
                Log.Warn($"Invalid state: {newState}");
            }
        }

        protected override void HandleStateChange()
        {
        }

        protected override void OnDie()
        {
            this.EmitSound("dog_scared1");
        }

        public float lastRollAttack = 0f;
        public float lastRollDelay = 15f;

        public float lastPatrolTime = 0f;
        public float patrolDelay = 10f;
        public Vector3 patrolDestination;

        protected override void Think()
        {
            switch (currentState)
            {
                case State.Idle:
                    Look();
                    if (followLeader)
                    {
                        currentState = State.FollowLeader;
                    }
                    // patrol for a bit
                    if (Time.time - lastPatrolTime > patrolDelay)
                    {
                        lastPatrolTime = Time.time;
                        Vector3 randomDirection = UnityEngine.Random.insideUnitSphere * 5f;
                        randomDirection += transform.position;
                        NavMeshHit hit;
                        if (NavMesh.SamplePosition(randomDirection, out hit, 5f, NavMesh.AllAreas))
                        {
                            patrolDestination = hit.position;
                            SetDestination(patrolDestination, MovementType.Walk, LookAtType.BaseAgentRotation);
                        }
                    }
                    break;
                case State.PlayingFetch:
                    Look();
                    break;
                case State.FollowLeader:
                    if (currentSquad != null)
                    {
                        if (!GlobalGorillaTransform.position.isCloseTo(transform.position, 3))
                        {
                            SetDestination(GlobalGorillaTransform.position, Vector3.Distance(transform.position, GlobalGorillaTransform.position) > 9f ? MovementType.Run : MovementType.Walk, LookAtType.BaseAgentRotation);
                        }
                        else
                        {
                            SetDestination(transform.position, MovementType.Walk, LookAtType.ForceLookAt);
                            LookAt(GlobalGorillaTransform.position);
                        }
                    }
                    else
                    {
                        currentState = State.Idle;
                    }
                    Look();
                    break;
                case State.Hunt:
                    if(currentTarget != null && currentTarget.TryGetComponent<GNPC>(out GNPC n) != null)
                    {
                        if(n.IsDead)
                        {
                            currentTarget = null;
                            currentState = State.Idle;
                            return;
                        }
                        if (canMove)
                        {
                            SetDestination(currentTarget.position, MovementType.Run, LookAtType.BaseAgentRotation);
                            if (!currentTarget.transform.position.isCloseTo(transform.position, 15f))
                            {
                                SetLookAtType(LookAtType.ForceLookAt);
                                RollOver();
                                LookAt(currentTarget.position);
                                this.EmitSound("dog_alarmed3");
                                return;
                            }
                            if (currentTarget.transform.position.isCloseTo(transform.position, 2f))
                            {
                                Melee();
                                SetLookAtType(LookAtType.ForceLookAt);
                                LookAt(currentTarget.position);
                                return;
                            }
                            if(currentTarget.transform.position.isCloseTo(transform.position, 4.74f) && RandomBool() && Time.time - lastRollAttack > lastRollDelay)
                            {
                                RollOver();
                                SetLookAtType(LookAtType.ForceLookAt);
                                LookAt(currentTarget.position);
                                lastRollAttack = Time.time;
                                lastRollDelay = RandomFloat(5, 20);
                                this.EmitSound("dog_laugh1");
                                return;
                            }
                        }
                    }
                    else
                    {
                        currentState = State.Idle;
                    }
                    break;
                case State.Flee:
                    Look();
                    break;
            }
            HandleFindSquad();
        }

        protected internal override float PossessedAttackInterval => 1.2f;
        protected internal override bool PossessedMoveExternally => !canMove;

        protected internal override bool UsesNativePossessedGait => true;
        protected internal override float PossessedGroundSpeed(float speed, bool sprint) => sprint ? runSpeed : walkSpeed;

        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            if (reload || !canMove) return false;
            var victim = PossessionAimVictim(aim, 4f);
            if (!victim) return false;
            MeleeAt(victim);
            return true;
        }

        public void Melee() => MeleeAt(currentTarget);

        private void MeleeAt(Transform victim)
        {
            if (!canMove) return;
            if (!victim) return;
            this.EmitSound("dog_angry" +RandomInt(1,3));
            canMove = false;
            animator.CrossFade("Throw", 0.1f);
            RightForwardFootIK.stopConstraintMovement = true;
            this.DelayedAction(0.45f, () => {
            
                if (victim && victim.position.isCloseTo(transform.position, 2f))
                {
                    // do damage to the target
                    if (isBeingMindControlled && RetroPlayerTargets.DamageRemote(
                        victim, 500f, "Dog", this, GTHealth.DamageType.Slash)) return;
                    if (victim.TryGetComponent<GNPC>(out GNPC npc) && !GNPC.AreFriendlyAllies(this, npc))
                    {
                        if (isBeingMindControlled && PhysNetworking.RouteDamageToPossession(
                            npc, npc.CurrentHealth + 1f, GTHealth.DamageType.Slash)) return;
                        this.EmitSound("body_medium_impact_hard"+RandomInt(1, 6));
                        if (npc.RagdollCounterpart != null)
                        {
                            npc.KillWithVelocity(transform.forward * 15f);
                        }
                        else
                        {
                            npc.Gib();
                        }
                    }
                }

            });
            this.DelayedAction(1.17f, () => { canMove = true; SetLookAtType(LookAtType.BaseAgentRotation); SetMovementType(MovementType.Run, true); RightForwardFootIK.stopConstraintMovement = false; });
        }

        public void RollOver(bool agressive = true) // agressive means we'll deal damage to anything that touches us as if we rolled over them
        {
            if (!canMove) return;
            canMove = false;
            animator.CrossFade("RollOver", 0.1f);
            StartCoroutine(RollOverCoroutine(agressive));
        }

        public IEnumerator RollOverCoroutine(bool agressive = false)
        {
            yield return new WaitForSeconds(1.10f);
            LeftForwardFootIK.rigBuilder.enabled = false;
            float duration = 2f;
            float elapsed = 0f;
            float startSpeed = 0.01f;
            float middleSpeed = walkSpeed + 2f; // rolling rolling rolling
            float endSpeed = 0.001f; // back to slowing down
            // curve to simulate acceleration and deceleration
            AnimationCurve speedCurve = new AnimationCurve(
                new Keyframe(0f, startSpeed),
                new Keyframe(0.2f, middleSpeed),
                new Keyframe(0.8f, middleSpeed * 0.6f),
                new Keyframe(1f, endSpeed)
            );
            while (elapsed < duration)
            {
                float t = elapsed / duration;
                float speed = speedCurve.Evaluate(t);
                agent.Move(transform.forward * speed * Time.deltaTime);
                elapsed += Time.deltaTime;
                RaycastHit[] hits = Physics.BoxCastAll(transform.position, new Vector3(0.5f, 0.5f, 0.5f), transform.forward, transform.rotation, 2f);
                // did we run anybody over
                for (int i = 0; i < hits.Length; i++)
                {
                    RaycastHit hit = hits[i];
                    if (hit.collider.transform.root.GetComponent<Ragdoll>())
                        continue;
                    if (hit.collider.transform.root == transform.root)
                        continue;
                    if (hit.collider.transform.root.TryGetComponent<GNPC>(out GNPC npc))
                    {
                        if (agressive)
                        {
                            if (GNPC.AreFriendlyAllies(this, npc))
                                continue;
                            this.EmitSound("body_medium_impact_hard" + RandomInt(1, 6));
                            if (npc.RagdollCounterpart != null)
                            {
                                npc.KillWithVelocity(-transform.up * 5f);
                            }
                            else
                            {
                                npc.Gib();
                            }
                        }
                    }
                }
                yield return null;
            }
            animator.CrossFade("Movement", 2f);
            yield return new WaitForSeconds(2f);
            SetMovementType(MovementType.Run, true);
            canMove = true;
            LeftForwardFootIK.rigBuilder.enabled = true;
            SetLookAtType(LookAtType.BaseAgentRotation);
        }

        public override bool DeflectProjectiles()
        {
            return true;
        }

        public override bool CanTakeDamageOfType(GTHealth.DamageType type)
        {
            return type == GTHealth.DamageType.Blast;
        }

        protected override void OnTakeDamage(float damage)
        {
            base.OnTakeDamage(damage);
        }

        public override void TakeDamage(float damage, GTHealth.DamageType type)
        {
            if (CanTakeDamageOfType(type))
            {
                base.TakeDamage(damage, type);
            }
            else
            {
            }
        }

        public override void TakeDamage(float damage, GTHealth.DamageType type, Vector3 hitPoint, Vector3 normalHit)
        {
            if (CanTakeDamageOfType(type))
            {
                base.TakeDamage(damage, type, hitPoint, normalHit);
            }
            else
            {
                Quaternion ricRotation = Quaternion.LookRotation(normalHit); // make the ricochet face away from the hit surface
                // ping!
                SpawnRic(hitPoint, ricRotation);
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
                if (npc == null || npc.IsDead || !(SourceMapCanTarget?.Invoke(npc.transform) ?? npc.NpcClass != "Friendly"))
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
            if (closest == null)
                return null;

            currentTarget = closest;
            currentState = State.Hunt;
            this.EmitSound("dog_angry" + RandomInt(1, 3));
            return closest;
        }
    }
}
