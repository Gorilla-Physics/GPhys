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
using TMPro;
using UnityEngine;
using UnityEngine.AI;
using static GPhys.Types.Objects.FloorTurret;
using static UnityEngine.GraphicsBuffer;
using Random = UnityEngine.Random;

namespace GPhys.Types.Objects
{
    public class CrabSynth : GNPC
    {
        public override string NpcClass => "Combine";

        public NavMeshAgent agent;
        public Animator animator;

        public enum MovementType
        {
            Walk,
            Run
        }
        public MovementType movementType = MovementType.Walk;

        public enum LookAtType
        {
            BaseAgentRotation,
            ForceLookAt, // mainly just when shooting or charging
        }
        public LookAtType lookAtType = LookAtType.BaseAgentRotation;

        public float walkSpeed = 1.1f;
        public float runSpeed = 4f;
        public float chargeSpeed = 5f;
        public float lookAtSpeed = 45f;

        private Vector3 currentLookAt; // we use moveto

        public Transform currentTarget;

        public bool canMove = true;
        public bool isCharging;

        /*NPC.FootStepSoundDelay_Walk = 0.8 -- Step cooldown when walking
NPC.FootStepSoundDelay_Run = 0.3 -- Step cooldown when running
NPC.FootStepSoundDelay_Charge = 0.3*/
        public float footStepDelayWalk = 0.8f;
        public float footStepDelayRun = 0.3f;
        public float footStepDelayCharge = 0.3f;

        protected override void Start()
        {
            maxHealth = 12000; // a lot of health.
            CreateData(
                new NPCModelData(
                    "crabsynth",
                        new NPCModelData.AttachPoint[]
                        {
                            new NPCModelData.AttachPoint("muzzle", "Box05", new Vector3(0.13f, 0f, 0f), Vector3.zero)
                        },
                    transform.GetChild(0)
                )
            );
            RegisterBodyGroup(
                "studio", 
                    new BodyGroup(new Renderer[]
                    {
                        transform.FindBone("halfcrab1").GetComponent<Renderer>(),
                        transform.FindBone("halfcrab2").GetComponent<Renderer>()
                    }, 
                    null
                )
            );
            agent = GetComponent<NavMeshAgent>();
            agent.angularSpeed = 720; // fast turner, turn faster? idfk
            animator = GetComponentInChildren<Animator>();

            this.RagdollCounterpart = PrecacheAsset<GameObject>("CrabSynthRagdoll_P");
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
            };
            base.Start();
        }

        public void Update()
        {
            if (isBeingMindControlled)
            {
                AnimationUpdate();
                return;
            }
            if(!canMove)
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
            AnimationUpdate();
            if (lookAtType == LookAtType.ForceLookAt)
            {
                if(agent.updateRotation)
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
                if(currentTarget != null && !isCharging)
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
        }

        /*
function NPC:FootStepTimer()
    local seqName = self:GetSequenceName(self:GetSequence())
    local moveact = self:GetMovementActivity()

    -- Checks
    if !self:IsMoving() 
    && seqName != "charge_loop" then return end

    -- Foot step sound
    self:EmitFootStepSound()
    util.ScreenShake(self:GetPos(), 4, 200, 0.4, 800)

    if seqName == "charge_loop" then
        self.NextFootStepTimer = CurTime()+self.FootStepSoundDelay_Charge
    elseif moveact == ACT_RUN then
        self.NextFootStepTimer = CurTime()+self.FootStepSoundDelay_Run
    elseif moveact == ACT_WALK then
        self.NextFootStepTimer = CurTime()+self.FootStepSoundDelay_Walk
    end
end*/

        public float currentStepTime = 0f;
        public void FootstepTimer()
        {
            string seqName = animator.GetCurrentAnimatorClipInfo(0)[0].clip.name;

            if (agent.velocity.magnitude < 0.1f) return;
            if (currentStepTime > Time.time) return;

            this.GetComponent<AudioSource>().EmitSound("cs_step0" + RandomInt(1, 3), 1f, Random.Range(0.8f, 1.5f));

            float nextFootStepDelay = footStepDelayWalk;
            if (seqName == "ChargeLoop")
            {
                nextFootStepDelay = footStepDelayCharge;
            }
            else if (movementType == MovementType.Run)
            {
                nextFootStepDelay = footStepDelayRun;
            }

            currentStepTime = Time.time + nextFootStepDelay;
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
                    agent.autoBraking = true;
                    animator.CrossFade("Movement", 0.2f);
                    break;
                case MovementType.Run:
                    agent.speed = runSpeed;
                    agent.stoppingDistance = 0f;
                    agent.acceleration = 16f;
                    agent.autoBraking = false;
                    animator.CrossFade("Run_Movement", 0.2f);
                    break;
            }
        }

        public void SetDestination(Vector3 destination, MovementType type = MovementType.Walk, LookAtType lookAt = LookAtType.BaseAgentRotation)
        {
            if (destination == null) return;
            if (isCharging) return;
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

        public void AnimationUpdate()
        {
            Vector3 localVelocity = transform.InverseTransformDirection(agent.velocity);
            float moveX = localVelocity.x / agent.speed;
            float moveZ = localVelocity.z / agent.speed;
            animator.SetFloat("MoveX", moveX, 0.1f, Time.deltaTime);
            animator.SetFloat("MoveZ", moveZ, 0.1f, Time.deltaTime);

            FootstepTimer();
        }

        public void Melee()
        {
            if (!canMove) return;
            canMove = false;
            animator.CrossFade("Melee" + RandomInt(1,2), 0.1f);
            SetLookAtType(LookAtType.ForceLookAt);
            this.DelayedAction(0.98f, () => {
                
                if(currentTarget.position.isCloseTo(transform.position, 3f))
                {
                    this.EmitSound("cs_skewer");
                    DamageTarget(20f, GTHealth.DamageType.Slash);
                    if (currentTarget.root == GlobalGorillaTransform.root)
                    {
                        // launch transform.forward * 3 plus a lil upwards force, aswell as a left force to us * 2
                        Vector3 launchDirection = (transform.forward * 3f) + (Vector3.up * 6f) + (-transform.right * 2f);
                        GTHealth.Instance.DoLaunch(launchDirection * 2f);
                    }
                    else if (currentTarget.GetComponent<GNPC>())
                    {
                        currentTarget.GetComponent<GNPC>().TakeDamage(20f, GTHealth.DamageType.Slash, "Crab Synth");
                    }
                }
            });
            this.DelayedAction(3.083f, () => {
                canMove = true;
                ResetAnimations();
                SetLookAtType(LookAtType.BaseAgentRotation);
            });
        }

        public void ResetAnimations() => SetMovementType(movementType, true); // resets anims

        public void DamageTarget(float damage, GTHealth.DamageType type)
        {
            if (currentTarget == null) return;
            if(currentTarget.root == GlobalGorillaTransform.root)
            {
                GTHealth.Instance.Damage(damage, type, "Crab Synth");
            }
            else if (currentTarget.GetComponent<GNPC>())
            {
                currentTarget.GetComponent<GNPC>().TakeDamage(damage, type, "Crab Synth");
            }
        }

        public void Charge()
        {
            if (currentTarget == null) return;
            if (isCharging) return;
            isCharging = true;
            StartCoroutine(HandleCharge());
        }

        public IEnumerator HandleCharge()
        {
            animator.CrossFade("ChargeStart", 0.1f);
            this.EmitSound("cs_pissed01");
            yield return new WaitForSeconds(0.667f);
            animator.CrossFade("ChargeLoop", 0.1f);
            // go to full speed over 0.15 seconds
            float chargeDuration = 10f; // as fast as it goes
            float startTime = Time.time;
            while (Time.time - startTime < chargeDuration)
            {
                Vector3 toTarget = (currentTarget.position - transform.position).normalized;
                agent.velocity = transform.forward * chargeSpeed;
                agent.destination = transform.position + transform.forward * 3.5f; // keep crabbing forwards
                // if the path 

                if (Vector3.Dot(transform.forward, toTarget) < 0.2f)
                {
                    break;
                }

                Vector3 rayOrigin = transform.position + new Vector3(0, 1.5f, 0);
                float rayDistance = 3.5f;
                if (Physics.Raycast(rayOrigin, transform.forward, out RaycastHit hit, rayDistance, groundLayer))
                {
                    if (hit.collider.transform.root == currentTarget.root)
                    {
                        DamageTarget(90, GTHealth.DamageType.Blast);
                        // players get YEETED
                        if (currentTarget.root == GlobalGorillaTransform.root)
                        {
                            Vector3 launchDirection = (transform.forward * 6f) + (Vector3.up * 6f);
                            GTHealth.Instance.DoLaunch(launchDirection * 2f);
                        }
                    }
                    break;
                }

                if (currentTarget.position.isCloseTo(transform.position, 3f))
                {
                    DamageTarget(90, GTHealth.DamageType.Blast);
                    // players get yeeted here too
                    if (currentTarget.root == GlobalGorillaTransform.root)
                    {
                        Vector3 launchDirection = (transform.forward * 6f) + (Vector3.up * 6f);
                        GTHealth.Instance.DoLaunch(launchDirection * 2f);
                    }
                    break;
                }

                yield return null;
            }
            animator.CrossFade("ChargeEnd", 0.1f);
            isCharging = false;
            agent.destination = transform.position;
            canMove = false;
            yield return new WaitForSeconds(0.542f);
            canMove = true;
            ResetAnimations();
        }

        private Vector3 possessedMinigunAim;
        protected internal override bool UsesNativePossessedGait => true;
        protected internal override bool PossessedMovementLocked => !canMove;
        protected internal override float PossessedAttackInterval => .15f;

        protected internal override float PossessedGroundSpeed(float speed, bool sprint) => sprint ? runSpeed : walkSpeed;

        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            if (reload || !ShootLibrary.Instance) return false;
            possessedMinigunAim = PossessionAimPoint(aim, 80f);
            if (canMove)
            {
                canMove = false;
                StartCoroutine(MinigunHandler(true));
            }
            return true;
        }

        public void MinigunAttack()
        {
            if (!canMove) return;
            if (currentTarget == null) return;
            canMove = false;
            SetLookAtType(LookAtType.ForceLookAt);
            StartCoroutine(MinigunHandler());
        }

        private IEnumerator MinigunHandler(bool possessed = false)
        {
            this.EmitSound("minigun_start");
            animator.CrossFade("StartupAttack", 0.1f);
            yield return new WaitForSeconds(PrecacheAsset<AudioClip>("minigun_start").length);

            var audio = GetComponent<AudioSource>();
            audio.clip = PrecacheAsset<AudioClip>("minigun_loop");
            audio.loop = true;
            audio.Play();

            float attackDuration = RandomFloat(5, 10);
            float startTime = Time.time;

            while (!IsDead && Time.time - startTime < attackDuration &&
                (possessed ? isBeingMindControlled : currentTarget != null))
            {
                Vector3 muzzlePoint = NPCModelData.GetPointPosition("muzzle");
                Vector3 targetPos = possessed ? possessedMinigunAim : currentTarget.position;
                Vector3 baseDir = (targetPos - muzzlePoint).normalized;

                for (int i = 0; i < 5; i++)
                {
                    float angle = (360f / 5f) * i;
                    float radians = angle * Mathf.Deg2Rad;

                    Vector3 right = Vector3.Cross(baseDir, Vector3.up).normalized;
                    Vector3 up = Vector3.Cross(right, baseDir).normalized;

                    float offsetAmount = 0.05f;
                    Vector3 circleOffset = (right * Mathf.Cos(radians) + up * Mathf.Sin(radians)) * offsetAmount;

                    Vector3 fireDir = (baseDir + circleOffset).normalized;

                    Vector3 spread = new Vector3(
                        UnityEngine.Random.Range(-0.02f, 0.02f),
                        UnityEngine.Random.Range(-0.02f, 0.02f),
                        0f
                    );
                    fireDir += spread;
                    fireDir.Normalize();

                    ShootLibrary.Instance.FireShot(BulletType.AR2, muzzlePoint, muzzlePoint + fireDir * 1000f, transform,
                        damageMultiplier: ShootLibrary.Instance.ShotDamageMultiplier(BulletType.AR2, 25f));
                }

                yield return new WaitForSeconds(0.05f);
            }

            audio.Stop();
            audio.loop = false;
            this.EmitSound("minigun_stop");
            animator.CrossFade("EndAttack", 0.1f);
            yield return new WaitForSeconds(2.645f);
            canMove = true;
            ResetAnimations();
            SetLookAtType(LookAtType.BaseAgentRotation);
        }

        public void OnGUI()
        {
            return;
            if(GUILayout.Button("Set Target To Player"))
            {
                currentTarget = GlobalGorillaTransform;
            }
            if (GUILayout.Button("Walk To Target"))
            {
                if (currentTarget != null)
                {
                    SetDestination(currentTarget.position, MovementType.Walk, LookAtType.BaseAgentRotation);
                }
            }
            if (GUILayout.Button("Run To Target"))
            {
                if (currentTarget != null)
                {
                    SetDestination(currentTarget.position, MovementType.Run, LookAtType.BaseAgentRotation);
                }
            }
            if (GUILayout.Button("Force Look At Target"))
            {
                if (currentTarget != null)
                {
                    SetLookAtType(LookAtType.ForceLookAt);
                    LookAt(currentTarget.position);
                }
            }
            if (GUILayout.Button("Stop Force Look At"))
            {
                SetLookAtType(LookAtType.BaseAgentRotation);
            }
            if (GUILayout.Button("Melee Attack"))
            {
                Melee();
            }
            if (GUILayout.Button("Minigun Attack"))
            {
                MinigunAttack();
            }
            if (GUILayout.Button("Charge Attack"))
            {
                Charge();
            }
        }

        public override string GetCurrentState()
        {
            return currentTarget != null ? "Engaged" : "Idle";
        }

        public override void HandleForceChangeState(string newState)
        {

        }

        protected override void HandleStateChange()
        {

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


        protected override void OnDie()
        {
            GetComponent<AudioSource>().loop = false;
            GetComponent<AudioSource>().Stop();
            StopAllCoroutines();
            this.EmitSound("cs_die");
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
                if (npc == null || npc.IsDead || !(SourceMapCanTarget?.Invoke(npc.transform) ?? npc.NpcClass != "Combine"))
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
            if (player != null && SourceMapCanTarget?.Invoke(player) != false && CanSee(player))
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

        protected override void Think()
        {
            if (currentTarget != null && canMove && !isCharging)
            {
                if (CanSee(currentTarget))
                {
                    float distance = Vector3.Distance(transform.position, currentTarget.position);
                    if (distance < 3f)
                    {
                        Melee();
                        return;
                    }
                    else if (distance < 10f)
                    {
                        MinigunAttack();
                        return;
                    }
                    else if (distance < 20f)
                    {
                        Vector3 toTarget = (currentTarget.position - transform.position).normalized;
                        RaycastHit hit;
                        if (TraceLine(EyePosition(), currentTarget.position, out RaycastHit i, groundLayer))
                        {
                            if (i.collider.transform.root == currentTarget.root && Vector3.Dot(transform.forward, toTarget) > 0.5f)
                            {
                                Charge();
                                return;
                            }
                        }
                        else if (Vector3.Dot(transform.forward, toTarget) > 0.5f)
                        {
                            Charge();
                            return;
                        }
                    }
                    else
                    {
                        SetDestination(currentTarget.position, MovementType.Run, LookAtType.BaseAgentRotation);
                    }
                }
                else
                {
                    // walk instead
                    SetDestination(currentTarget.position, MovementType.Walk, LookAtType.BaseAgentRotation);
                }
            }
            else if (currentTarget == null)
            {
                Look();
            }
        }
    }
}
