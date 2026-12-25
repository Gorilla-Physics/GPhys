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

using GorillaExtensions;
using GPhys.Abstracts;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace GPhys.Types.Objects.FlyingNPCs
{
    public class MortarSynth : GNPC
    {
        public override string NpcClass => "Combine";

        public enum RangeAttackType
        {
            Mortar = 1,
            Bolt = 2
        }

        public const float flySpeed = 350 * 0.019f; // = 6.65 m/s
        public const float flyAcceleration = 10; // no idea
        public const float flyDeceleration = 15; // no idea again
        public const float flyDistanceFromGround = 80 * 0.019f; // = 1.52 m
        public Vector3 flyVelocity; // i wanted a comment here :3
        public const float flyTurnSpeed = 10; // = 5 degrees per second
        private float flightTime = 0f;

        public Animator animator;
        public AudioSource audioSource;
        public AudioSource loop;

        public Transform currentTarget;

        public Rigidbody rb;

        public bool hasAttacked = false;

        private float nextMortarAttackTime = 0f;
        private float mortarCooldown = 0f;
        private float nextBoltAttackTime = 0f;
        private float boltCooldown = 0f;

        private LaserController leftLaser;
        private LaserController rightLaser;

        public enum State
        {
            Idle,
            Hunt,
            Attack1,
            Attack2,
            Shockwave,
            Dying
        }
        public State currentState = State.Idle;

        protected override void Start()
        {
            isCombine = true;
            maxHealth = 450f;
            base.Start();
            animator = GetComponentInChildren<Animator>();
            audioSource = GetComponent<AudioSource>();
            rb = GetComponent<Rigidbody>();
            loop = transform.FindBone("Loop").GetComponent<AudioSource>();
            rb.constraints = RigidbodyConstraints.FreezeRotation;
        }

        public override string GetCurrentState() => currentState.ToString();

        public override void HandleForceChangeState(string newState)
        {
        }

        protected override void HandleStateChange()
        {
        }

        public void RangeAttack(RangeAttackType type) => currentState = type == RangeAttackType.Mortar ? State.Attack1 : State.Attack2;

        public void RangeAttackFire(RangeAttackType type) => RangeAttackFire(type, null);

        private void RangeAttackFire(RangeAttackType type, Vector3? possessedAim)
        {
            hasAttacked = true;
            float animLength = 2.500f;
            switch (type)
            {
                case RangeAttackType.Mortar:
                    animator.Play("Kerplunk");
                    this.DelayedAction(.69f, () =>
                    {
                        if (!possessedAim.HasValue) FireMortar();
                        else if (isBeingMindControlled && !IsDead) FireMortarAt(possessedAim.Value, true);
                    });
                    break;
                case RangeAttackType.Bolt:
                    string bolt = RandomBool() ? "Zap1" : "Zap2";
                    float boltDelay = bolt == "Zap1" ? 0.07f : 0.1f;
                    animator.CrossFade(bolt, 0.2f);
                    this.DelayedAction(boltDelay, () =>
                    {
                        if (!possessedAim.HasValue) FireBolt();
                        else if (isBeingMindControlled && !IsDead) StartCoroutine(Bolt(possessedAim));
                    });
                    break;
            }
            this.DelayedAction(animLength, () =>
            {
                if (IsDead) return;
                animator.CrossFade("Idle", .2f);
                if (possessedAim.HasValue) hasAttacked = false;
            });
        }

        protected internal override float PossessedAttackInterval => 1.35f;

        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            if (reload) return false;
            if (!hasAttacked) RangeAttackFire(RangeAttackType.Mortar, PossessionAimPoint(aim, 30f));
            return true;
        }

        protected internal override bool UsePossessedSecondary(Vector3 aim)
        {
            if (!hasAttacked) RangeAttackFire(RangeAttackType.Bolt, PossessionAimPoint(aim, 30f));
            return true;
        }

        public void FireMortar()
        {
            if (currentTarget) FireMortarAt(currentTarget.position);
        }

        private void FireMortarAt(Vector3 point, bool possessed = false)
        {

            this.EmitSound("mortar_fire");
            Vector3 spawnPos = transform.FindBone("project").position;
            Vector3 direction = (point - spawnPos).normalized;
            float power = 20f;
            CombineBall mortar = Plugin.Instance.SpawnCombineBall(spawnPos, Quaternion.identity, direction * power);
            if(mortar != null)
            {
                Physics.IgnoreCollision(mortar.GetComponent<Collider>(), GetComponent<Collider>());
                mortar.MakeMortar(this);
            }
            currentState = State.Hunt;
            if (!possessed) this.DelayedAction(2.500f - 0.19f, () => hasAttacked = false);
        }

        public void Shockwave()
        {
            if (currentTarget == null) return;

            this.EmitSound("energy_sing_explosion2");

            ParticleSystem shockwave = transform.FindBone("MortarSynthShockwave").GetComponent<ParticleSystem>();
            shockwave.Play();

            GNPC[] allGNPCs = Plugin.SpawnedGNPCs_GNPCType.ToArray();
            Transform player = GlobalGorillaTransform;
            List<Transform> targets = new List<Transform>();
            targets.AddRange(allGNPCs.Select(npc => npc.transform));
            targets.Add(player);

            for (int i = 0; i < targets.Count; i++)
            {
                Transform target = targets[i];
                if (target == null || target == transform)
                    continue;

                float distance = Vector3.Distance(transform.position, target.position);
                if (distance < 5f)
                {
                    if (target.TryGetComponent(out GNPC npc))
                    {
                        if (npc.NpcClass == "Combine") continue;
                        npc.TakeDamage(5000f, "Mortar Synth");
                    }
                    else if (target == player)
                    {
                        GTHealth.Instance.Damage(5000f, GTHealth.DamageType.Blast, "Mortar Synth");
                    }
                }
            }
        }

        public override Color GetBloodColor()
        {
            return Color.white;
        }

        public void FireBolt() => StartCoroutine(Bolt());

        public IEnumerator Bolt() => Bolt(null);

        private IEnumerator Bolt(Vector3? possessedAim)
        {
            if (!possessedAim.HasValue && currentTarget == null) yield break;
            Transform leftHand = transform.FindBone("LArm Tip Bone").GetChild(1);
            Transform rightHand = transform.FindBone("RArm Tip Bone").GetChild(1);
            ParticleSystem leftGlow = leftHand.GetComponent<ParticleSystem>();
            ParticleSystem rightGlow = rightHand.GetComponent<ParticleSystem>();
            leftGlow.Play();
            rightGlow.Play();
            leftLaser = ShootLibrary.Instance.FireLaser(BulletType.Laser, leftHand.position, possessedAim ?? currentTarget.position, transform, null, 0.2f);
            rightLaser = ShootLibrary.Instance.FireLaser(BulletType.Laser, rightHand.position, possessedAim ?? currentTarget.position, transform, null, 0.2f);
            var l = leftLaser;
            var r = rightLaser;
            float duration = 0.5f;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                if (IsDead || (possessedAim.HasValue ? !isBeingMindControlled : currentTarget == null))
                    break;
                Vector3 point = possessedAim ?? currentTarget.position;
                if (l != null && r != null)
                {
                    l.SetOrigin(leftHand.position);
                    l.SetTarget(point);
                    r.SetOrigin(rightHand.position);
                    r.SetTarget(point);
                }
                elapsed += Time.deltaTime;
                yield return null;
            }
            l?.Deactivate();
            r?.Deactivate();
            leftGlow.Stop();
            rightGlow.Stop();
            currentState = State.Hunt;
            if (!possessedAim.HasValue) hasAttacked = false;
        }

        public void FixedUpdate() => UpdateMovement();

        public Vector3 randomPath;

        protected internal override bool DrivePossessedFlight(Vector3 input, Vector3 forward, bool sprint)
        {
            if (!rb) return false;
            flightTime += Time.fixedDeltaTime;
            transform.GetChild(0).localPosition = new Vector3(0f, Mathf.Sin(flightTime * 1.5f) * .5f, 0f);
            SteerFlight(input * flySpeed * (sprint ? 1.5f : 1f), forward);
            return true;
        }

        public void UpdateMovement()
        {
            int iPitch = 110;
            Vector3 velocity = rb?.linearVelocity ?? Vector3.zero;
            float dopplerFactor = 1f + Vector3.Dot(velocity, (Camera.main.transform.position - transform.position).normalized) / 343f;
            float pitch = Mathf.Clamp(iPitch / 100f * dopplerFactor, 0.5f, 2.5f);
            loop.pitch = Mathf.Lerp(loop.pitch, pitch, 1f - Mathf.Exp(-10f * Time.deltaTime));

            if (HoldsNetworkedFlight(rb))
                return;

            if (currentState == State.Dying)
                return;

            flightTime += Time.deltaTime;
            float sinOffset = Mathf.Sin(flightTime * 1.5f) * 0.5f;

            if (randomPath == Vector3.zero || Vector3.Distance(transform.position, randomPath) < 5f)
            {
                randomPath = PathFinder.GetRandomAirNode(transform.position.y).Position + Vector3.up * flyDistanceFromGround;
            }

            RaycastHit hit;
            Vector3 desiredTarget = currentTarget != null ? currentTarget.position : randomPath;
            float desiredHeight = flyDistanceFromGround;
            if (Physics.Raycast(transform.position, Vector3.down, out hit, 100f, groundLayer))
            {
                float groundDist = hit.distance;
                float heightDiff = desiredHeight - groundDist;
                desiredTarget.y = transform.position.y + heightDiff;
            }

            transform.GetChild(0).localPosition = new Vector3(0, sinOffset, 0);

            Vector3 toTarget = (desiredTarget - transform.position);
            Vector3 flatToTarget = new Vector3(toTarget.x, 0, toTarget.z);
            float distance = flatToTarget.magnitude;
            if (distance > (currentTarget ? 2f : 0.1f))
            {
                Vector3 desiredDir = toTarget.normalized;
                Vector3 desiredVel = desiredDir * flySpeed;

                SteerFlight(desiredVel, Vector3.zero);
                if (flyVelocity.sqrMagnitude > 0.1f)
                {
                    Quaternion targetRot = currentTarget != null
    ? Quaternion.LookRotation((currentTarget.position - transform.position).normalized, Vector3.up)
    : Quaternion.LookRotation(flyVelocity.normalized, Vector3.up);
                    // lock pitch and roll
                    targetRot = Quaternion.Euler(0, targetRot.eulerAngles.y, 0);
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRot, flyTurnSpeed * Time.deltaTime * 60f);
                }
            }
            else
            {
                flyVelocity = Vector3.MoveTowards(flyVelocity, Vector3.zero, flyDeceleration * Time.deltaTime);
                rb.velocity = flyVelocity;

                // too close!! shockwave them

            }
        }

        private void SteerFlight(Vector3 desiredVelocity, Vector3 heading)
        {
            float acceleration = flyVelocity.sqrMagnitude < desiredVelocity.sqrMagnitude ? flyAcceleration : flyDeceleration;
            flyVelocity = Vector3.MoveTowards(flyVelocity, desiredVelocity, acceleration * Time.deltaTime);
            rb.velocity = flyVelocity;
            if (heading.sqrMagnitude > .001f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(heading), flyTurnSpeed * Time.deltaTime * 60f);
        }

        public override void Gib()
        {
            EmitSound(transform.position, "mortsynth_die");
            Transform gibs = this.FindBone("Gibs");
            ParticleSystem explosion = this.FindBone("Explosion").GetComponent<ParticleSystem>();
            if (gibs != null)
            {
                gibs.gameObject.SetActive(true);
                gibs.SetParent(null);

                Rigidbody[] gibRigidbodies = gibs.GetComponentsInChildren<Rigidbody>();
                for(int i = 0; i < gibRigidbodies.Length; i++)
                {
                    Rigidbody gibRb = gibRigidbodies[i];
                    gibRb.isKinematic = false;
                    gibRb.AddExplosionForce(500f, transform.position, 5f);
                }
                explosion.Play();
            }
            leftLaser?.Deactivate();
            rightLaser?.Deactivate();
            Destroy(gameObject, 0.001f);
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
                if (npc == null || npc.IsDead || !(SourceMapCanTarget?.Invoke(npc.transform) ?? npc.NpcClass != NpcClass))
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

        protected override void OnDie() => Gib();

        protected override void Think()
        {
            Look();
            switch (currentState)
            {
                case State.Idle:
                    if (currentTarget != null)
                    {
                        currentState = State.Hunt;
                    }
                    break;
                case State.Hunt:
                    if (currentTarget == null)
                    {
                        currentState = State.Idle;
                    }
                    else
                    {
                        float distance = Vector3.Distance(transform.position, currentTarget.position);

                        if(distance < 5f)
                        {
                            currentState = State.Shockwave;
                            return;
                        }

                        bool canDoMortar = Time.time >= nextMortarAttackTime && distance < 15f;
                        bool canDoBolt = Time.time >= nextBoltAttackTime && distance < 20f;

                        if ((canDoMortar || canDoBolt) && UnityEngine.Random.value < 0.2f)
                        {
                            if (canDoMortar)
                            {
                                RangeAttack(RangeAttackType.Mortar);
                                mortarCooldown = UnityEngine.Random.Range(1f, 3f); 
                                nextMortarAttackTime = Time.time + mortarCooldown;
                            }
                            if (canDoBolt)
                            {
                                RangeAttack(RangeAttackType.Bolt);
                                boltCooldown = UnityEngine.Random.Range(1f, 3f);
                                nextBoltAttackTime = Time.time + boltCooldown;
                            }
                            return;
                        }

                        if (canDoMortar)
                        {
                            RangeAttack(RangeAttackType.Mortar);
                            mortarCooldown = UnityEngine.Random.Range(1f, 3f); 
                            nextMortarAttackTime = Time.time + mortarCooldown;
                            return;
                        }
                        else if (canDoBolt)
                        {
                            RangeAttack(RangeAttackType.Bolt);
                            boltCooldown = UnityEngine.Random.Range(1f, 3f); 
                            nextBoltAttackTime = Time.time + boltCooldown;
                            return;
                        }
                    }
                    break;
                case State.Attack1:
                    if (!hasAttacked)
                    {
                        RangeAttackFire(RangeAttackType.Mortar);
                    }
                    break;
                case State.Attack2:
                    if (!hasAttacked)
                    {
                        RangeAttackFire(RangeAttackType.Bolt);
                    }
                    break;
                case State.Shockwave:
                    Shockwave();
                    currentTarget = null;
                    currentState = State.Idle;
                    break;
            }
        }
    }
}
