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
using Random = UnityEngine.Random;

namespace GPhys.Types.Objects
{
    public class Stalker : GNPC
    {
        public override string NpcClass => "Combine";
        public static List<Stalker> allStalkers = new List<Stalker>();

        public NavMeshAgent agent;

        public enum FollowPathType
        {
            Default,
            LookAtTarget,
            LookAtDestination,
            HandledElsewhere
        }

        public Transform headRotation;
        public StalkerFootIK leftIK;
        public StalkerFootIK rightIK;

        public FollowPathType followPathType = FollowPathType.Default;
        public bool canMove = true;

        public Transform currentTarget;

        private float guardCurrentYaw;
        private float guardTargetYaw;
        private float guardTurnVelocity;
        public AnimationCurve turnSpeedCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);
        public Vector3 targetLookat;
        public float turnSpeed = 3.2f;

        public float walkSpeed = 0.35f;

        public float lastBoundCheck = 0f;
        public float boundCheckInterval = 0.012f;
        public Vector3 centreOfBounds;

        public bool isAggroed = false;

        public ParticleSystem glowingEye;
        public Transform eyeTransform;
        public LaserController laser;
        public Vector3 m_vLaserDir;
        public Vector3 m_vLaserTargetPos;

        public Vector3 patrolPoint;

        public Animator animator;

        public AudioSource audioSource;

        public virtual void Start()
        {
            skinnedMeshRenderers = GetComponentsInChildren<SkinnedMeshRenderer>();
            if (skinnedMeshRenderers == null || skinnedMeshRenderers.Length == 0)
                Log.Error("No SkinnedMeshRenderers found on Stalker!");

            maxHealth = 50f;
            currentHealth = maxHealth;
            agent = GetComponent<NavMeshAgent>();
            agent.speed = walkSpeed;
            agent.updateRotation = false;
            agent.updateUpAxis = false;
            agent.angularSpeed = 0;
            agent.autoBraking = false;
            animator = GetComponentInChildren<Animator>();
            allStalkers.Add(this);

            audioSource = gameObject.GetComponent<AudioSource>();

            leftIK = transform.FindBone("LTarget").gameObject.AddComponent<StalkerFootIK>();
            rightIK = transform.FindBone("RTarget").gameObject.AddComponent<StalkerFootIK>();
            if (leftIK == null || rightIK == null)
            {
                Log.Error("Stalker foot IK setup failed! One or more foot targets not found.");
            }
            leftIK.Setup(leftIK.footConstraint, groundLayer, this, transform.FindBone("ValveBiped.Bip01_L_Foot"), Vector3.zero);
            rightIK.Setup(rightIK.footConstraint, groundLayer, this, transform.FindBone("ValveBiped.Bip01_R_Foot"), Vector3.zero);
            leftIK.isLeftFoot = true;

            glowingEye = transform.FindBone("Bloom").GetComponent<ParticleSystem>();
            eyeTransform = transform.FindBone("Laser");

            headRotation = transform.FindBone("HeadTarget").GetChild(0);

            this.RagdollCounterpart = PrecacheAsset<GameObject>("StalkerRagdoll_P");
            this.CustomRagdollManag += (gameobject) =>
            {
                GameObject obj = (GameObject)gameobject;
                Rigidbody baseRB = transform.FindBone("ValveBiped.Bip01_Pelvis", obj.transform)?.GetComponent<Rigidbody>();
                baseRB.AddForce(agent.velocity, ForceMode.VelocityChange);

                obj.GetComponentsInChildren<SkinnedMeshRenderer>().ForEach((renderer) =>
                {
                    renderer.updateWhenOffscreen = true;
                });
                this.gameObject.GetComponentsInChildren<SkinnedMeshRenderer>().ForEach((renderer) =>
                {
                    renderer.enabled = false;
                });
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

        public void OnGUI()
        {
            return;
            if(GUILayout.Button("Set Destination"))
            {
                SetDestination(GlobalGorillaTransform.position, FollowPathType.LookAtDestination);
            }
        }

        public void NotifyDeadFriend()
        {
            isAggroed = true;
        }

        public static void OnStalkerDieNear(Vector3 p)
        {
            allStalkers.ForEach((stalker) =>
            {
                if (stalker == null || stalker.gameObject == null)
                    return;
                if (Vector3.Distance(stalker.transform.position, p) < 25f)
                {
                    stalker.NotifyDeadFriend();
                }
            });
        }


        public void SetDestination(Vector3 destination, FollowPathType followPathType = FollowPathType.LookAtTarget)
        {
            if (!canMove)
                return;

            Vector3 targe = destination;

            // use a navmesh thingy so we get the closest point instead of just setting it and having them get stuck on walls and stuff
            if (NavMesh.SamplePosition(destination, out NavMeshHit hit, int.MaxValue, NavMesh.AllAreas))
            {
                agent.SetDestination(hit.position);
                targe = hit.position;
            }
            else
            {
                agent.SetDestination(destination);
                targe = destination;
            }

            if (followPathType != this.followPathType)
            {
                this.followPathType = followPathType;
            }
        }

        public void AnimationUpdate()
        {
            if (animator == null)
                return;

            Vector3 localVelocity = transform.InverseTransformDirection(agent.velocity);
            float moveX = localVelocity.x / agent.speed * 4f;
            float moveZ = localVelocity.z / agent.speed * 4f;
            animator.SetFloat("MoveX", moveX, 0.02f, Time.deltaTime);
            animator.SetFloat("MoveZ", moveZ, 0.02f, Time.deltaTime);
        }

        public void ResetHead(float smoothing)
        {
            if (headRotation == null)
                return;
            headRotation.localRotation = Quaternion.Slerp(headRotation.localRotation, Quaternion.identity, smoothing * Time.deltaTime);
        }

        public void LookAtWithHead(Vector3 pos, float smoothing, float weight = 1f, float maxAngle = 60f)
        {
            if (headRotation == null)
                return;

            Vector3 dir = pos - headRotation.position;
            Quaternion targetRot = Quaternion.LookRotation(dir);

            // limit the angle
            float angle = Quaternion.Angle(transform.rotation, targetRot);
            if (angle > maxAngle)
            {
                targetRot = Quaternion.RotateTowards(transform.rotation, targetRot, maxAngle);
            }

            headRotation.localRotation = Quaternion.Slerp(headRotation.localRotation, targetRot * Quaternion.Inverse(transform.rotation), smoothing * Time.deltaTime * weight);
        }

        public void LookAtDirWithHead(Vector3 dir, float smoothing, float weight = 1f, float maxAngle = 60f)
        {
            if (headRotation == null)
                return;
            // yaw and pitch only, no roll, he gets dizzy
            Quaternion targetRot = Quaternion.LookRotation(dir);
            Vector3 euler = targetRot.eulerAngles;
            euler.z = 0f; // zero out roll
            targetRot = Quaternion.Euler(euler);

            // limit the angle
            float angle = Quaternion.Angle(transform.rotation, targetRot);
            if (angle > maxAngle)
            {
                targetRot = Quaternion.RotateTowards(transform.rotation, targetRot, maxAngle);
            }
            headRotation.localRotation = Quaternion.Slerp(headRotation.localRotation, targetRot * Quaternion.Inverse(transform.rotation), smoothing * Time.deltaTime * weight);
        }

        public void UpdateBeam()
        {
            if (currentTarget != null && laser != null)
            {
                m_vLaserTargetPos = currentTarget.position;
                CalcBeamPosition();
                LookAtDirWithHead(m_vLaserDir, 5f, 0.8f);
            }
            else
            {
                ResetHead(5f);
            }
        }

        public void OnDestroy()
        {
            if(laser != null)
            {
                laser.Deactivate();
            }
            allStalkers.Remove(this);
        }

        public void LateUpdate() => UpdateBeam();

        public void Update()
        {
            if (isBeingMindControlled) return;
            UpdateBeam();

            if (Time.time - lastBoundCheck >= boundCheckInterval)
            {
                CapsuleCollider collider = GetComponent<CapsuleCollider>();
                centreOfBounds = skinnedMeshRenderers[0].bounds.center;
                lastBoundCheck = Time.time;
            }

            AnimationUpdate();
            if (followPathType == FollowPathType.LookAtTarget && currentTarget != null)
            {
                agent.updateRotation = false;
                agent.updateUpAxis = false;
                agent.angularSpeed = 0;
                Vector3 toTarget = targetLookat - transform.position;
                toTarget.y = 0;
                if (toTarget.sqrMagnitude > 0.01f)
                {
                    guardTargetYaw = Mathf.Atan2(toTarget.x, toTarget.z) * Mathf.Rad2Deg;
                    float currentYaw = transform.eulerAngles.y;
                    float delta = Mathf.DeltaAngle(currentYaw, guardTargetYaw);

                    float t = Mathf.Clamp01(Mathf.Abs(delta) / 180f);
                    float curveValue = turnSpeedCurve.Evaluate(t);

                    float maxStep = turnSpeed * curveValue * Time.deltaTime * 100f;
                    float step = Mathf.Clamp(delta, -maxStep, maxStep);

                    transform.rotation = Quaternion.Euler(0, currentYaw + step, 0);
                }
            }
            else if (followPathType == FollowPathType.LookAtDestination)
            {
                agent.updateRotation = true;
                agent.updateUpAxis = true;
                agent.angularSpeed = 120;
            }
        }

        protected internal override float PossessedAttackInterval => .5f;

        protected internal override float PossessedGroundSpeed(float speed, bool sprint) => walkSpeed;

        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            if (reload || !eyeTransform || !ShootLibrary.Instance) return false;
            var start = eyeTransform.position;
            var beam = ShootLibrary.Instance.FireLaser(BulletType.Laser, start, PossessionAimPoint(aim, 45f), transform, null, .1f);
            if (beam != null) this.DelayedAction(.35f, beam.Deactivate);
            return true;
        }

        public void StartAttackBeam()
        {
            Scream();
            glowingEye.Play();
            laser = ShootLibrary.Instance.FireLaser(BulletType.Laser, eyeTransform.position, eyeTransform.position, transform, null, 0.1f);
        }

        public void StopAttackBeam()
        {
            glowingEye.Stop();
            if (laser != null)
            {
                laser.Deactivate();
            }
        }

        /*
         * void CNPC_Stalker::CalcBeamPosition(void)
{
	Vector targetDir = m_vLaserTargetPos - LaserStartPosition(GetAbsOrigin());
	VectorNormalize(targetDir);

	// ---------------------------------------
	//  Otherwise if burning towards an enemy
	// ---------------------------------------
	if ( GetEnemy() )
	{
		// ---------------------------------------
		//  Integrate towards target position
		// ---------------------------------------
		float	iRate = 0.95;

		if( GetEnemy()->Classify() == CLASS_BULLSEYE )
		{
			// Seek bullseyes faster
			iRate = 0.8;
		}

		m_vLaserDir.x = (iRate * m_vLaserDir.x + (1-iRate) * targetDir.x);
		m_vLaserDir.y = (iRate * m_vLaserDir.y + (1-iRate) * targetDir.y);
		m_vLaserDir.z = (iRate * m_vLaserDir.z + (1-iRate) * targetDir.z);
		VectorNormalize( m_vLaserDir );

		// -----------------------------------------
		// Add time-coherent noise to the position
		// Must be scaled with distance 
		// -----------------------------------------
		float fTargetDist = (GetAbsOrigin() - m_vLaserTargetPos).Length();
		float noiseScale		= atan(0.2/fTargetDist);
		float m_fNoiseModX		= 5;
		float m_fNoiseModY		= 5;
		float m_fNoiseModZ		= 5;

		m_vLaserDir.x += 5*noiseScale*sin(m_fNoiseModX * gpGlobals->curtime + m_fNoiseModX);
		m_vLaserDir.y += 5*noiseScale*sin(m_fNoiseModY * gpGlobals->curtime + m_fNoiseModY);
		m_vLaserDir.z += 5*noiseScale*sin(m_fNoiseModZ * gpGlobals->curtime + m_fNoiseModZ);
	}
}
*/

        public void CalcBeamPosition()
        {
            if (laser != null && currentTarget != null)
            {
                // laser starts between the eyes
                laser.SetOrigin(eyeTransform.position);

                float iRate = 0.95f;
                Vector3 targetDir = m_vLaserTargetPos - eyeTransform.position;
                targetDir.Normalize();

                // ----------------------------------------
                // wobble has to grow with distance
                // ----------------------------------------
                float targetDist = (GetAbsOrigin() - m_vLaserTargetPos).magnitude;
                float noiseScale = Mathf.Atan(0.15f / targetDist);
                float noiseModX = 5f;
                float noiseModY = 5f;
                float noiseModZ = 5f;

                m_vLaserDir.x = iRate * m_vLaserDir.x + (1 - iRate) * targetDir.x;
                m_vLaserDir.y = iRate * m_vLaserDir.y + (1 - iRate) * targetDir.y;
                m_vLaserDir.z = iRate * m_vLaserDir.z + (1 - iRate) * targetDir.z;
                m_vLaserDir.Normalize();

                m_vLaserDir.x += 0.5f * noiseScale * Mathf.Sin(noiseModX * Time.time + noiseModX); 
                m_vLaserDir.y += 0.5f * noiseScale * Mathf.Sin(noiseModY * Time.time + noiseModY);
                m_vLaserDir.z += 0.5f * noiseScale * Mathf.Sin(noiseModZ * Time.time + noiseModZ);

                // point the laser the new way
                laser.SetTarget(eyeTransform.position + m_vLaserDir * 15f);
            }
        }

        public override string GetCurrentState()
        {
            if (!isAggroed)
                return "Patrol";
            else
                return "Aggroed";
        }

        public override void HandleForceChangeState(string newState)
        {
            if (newState == "Aggroed")
            {
                isAggroed = true;
            }
            if (newState == "Patrol")
            {
                isAggroed = false;
                currentTarget = null;
            }
        }

        protected override void HandleStateChange()
        {

        }

        public void Ambient() => audioSource.PlayOneShot(PrecacheAsset<AudioClip>("stalker_ambient01"));
        public void Scream() => audioSource.PlayOneShot(PrecacheAsset<AudioClip>($"stalker_pain{RandomInt(1, 3)}"));

        protected override void OnDie()
        {
            if (laser != null)
            {
                laser.Deactivate();
            }
            allStalkers.Remove(this);
            OnStalkerDieNear(transform.position);
            audioSource.PlayOneShot(PrecacheAsset<AudioClip>($"stalker_die{RandomInt(1,2)}"));
        }

        public override Vector3 EyePosition()
        {
            if (eyeTransform != null)
                return eyeTransform.position;
            return base.EyePosition();
        }

        public bool CanSee(Transform target)
        {
            if (target == null) return false;

            Vector3 targetPos = target.position;
            Vector3[] origins = new Vector3[]
            {
                centreOfBounds,
                GetAbsOrigin(),
                EyePosition()
            };

            bool didHit = false;

            for (int i = 1; i < origins.Length; i++)
            {
                Vector3 origin = origins[i];
                Vector3 dir = (targetPos - origin).normalized;
                float rayDist = Vector3.Distance(origin, targetPos);

                if (Physics.Raycast(origin, dir, out RaycastHit hit, rayDist, groundLayer))
                {
                    if (hit.transform.root == target.root)
                    {
                        didHit = true;
                        break;
                    }
                }
                else
                {
                    didHit = true;
                    break;
                }
            }

            return didHit;
        }

        public float nextAmbientTime = 0f;
        public void UpdateAmbient()
        {
            if (Time.time >= nextAmbientTime)
            {
                Ambient();
                nextAmbientTime = Time.time + 3 + Random.Range(0f, 5f);
            }
        }

        protected override void Think()
        {
            if (!isAggroed)
            {
                canMove = true;
                Patrol();
                UpdateAmbient();
            }
            else
            {
                if (currentTarget != null && SourceMapCanTarget?.Invoke(currentTarget) != false && CanSee(currentTarget))
                {
                    if(laser == null)
                    {
                        StartAttackBeam();
                    }
                    followPathType = FollowPathType.LookAtTarget;
                    agent.SetDestination(transform.position);
                    targetLookat = currentTarget.position;
                    canMove = false;
                }
                else
                {
                    if (laser != null)
                    {
                        StopAttackBeam();
                    }
                    canMove = true;
                    Patrol();

                    CheckForAnyTargetsThatArentCombine();
                }
            }
        }

        public float lastCheckTime = 0f;
        public float checkInterval = 0.05f;

        public void CheckForAnyTargetsThatArentCombine()
        {
            if (Time.time - lastCheckTime < checkInterval)
                return;
            List<GNPC> npcs = GNPC.TargetableNPCs;
            if (npcs != null)
            {
                lastCheckTime = Time.time;

                Transform closest = null;
                float closestDist = float.MaxValue;
                for (int i = 0; i < npcs.Count; i++)
                {
                    if (npcs[i] != this && (SourceMapCanTarget?.Invoke(npcs[i].transform) ?? npcs[i].NpcClass != "Combine") && CanSee(npcs[i].transform) && !npcs[i].IsDead)
                    {
                        float dist = Vector3.Distance(transform.position, npcs[i].transform.position);
                        if (dist < closestDist)
                        {
                            closestDist = dist;
                            closest = npcs[i].transform;
                        }
                    }
                }

                // lets also check GlobalGorillaTransform just in case
                if (SourceMapCanTarget?.Invoke(GlobalGorillaTransform) != false && CanSee(GlobalGorillaTransform))
                {
                    float dist = Vector3.Distance(transform.position, GlobalGorillaTransform.position);
                    if (dist < closestDist)
                    {
                        closestDist = dist;
                        closest = GlobalGorillaTransform;
                    }
                }

                if (closest != null)
                {
                    currentTarget = closest.transform;
                }
            }
        }

        public void Patrol()
        {
            if (patrolPoint == Vector3.zero || Vector3.Distance(transform.position, patrolPoint) < 1.5f)
            {
                float searchRadius = 40f;
                Vector3 farthestPoint = transform.position;
                float maxDist = 0f;
                NavMeshHit hit;
                int sampleCount = 24;
                for (int i = 0; i < sampleCount; i++)
                {
                    float angle = (360f / sampleCount) * i;
                    Vector3 dir = Quaternion.Euler(0, angle, 0) * Vector3.forward;
                    Vector3 candidate = transform.position + dir * searchRadius;
                    if (NavMesh.SamplePosition(candidate, out hit, 3f, NavMesh.AllAreas))
                    {
                        float dist = Vector3.Distance(transform.position, hit.position);
                        if (dist > maxDist)
                        {
                            maxDist = dist;
                            farthestPoint = hit.position;
                        }
                    }
                }
                if (maxDist > 2f)
                {
                    SetDestination(farthestPoint, FollowPathType.LookAtDestination);
                    patrolPoint = farthestPoint;
                }
            }
        }
    }
}
