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

using GorillaLocomotion;
using GorillaTagScripts.AI;
using GPhys.Abstracts;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Numerics;
using System.Text;
using UnityEngine;
using UnityEngine.AI;
using static OVRDisplay;
using static UnityEngine.GraphicsBuffer;
using Debug = UnityEngine.Debug;
using Quaternion = UnityEngine.Quaternion;
using Vector2 = UnityEngine.Vector2;
using Vector3 = UnityEngine.Vector3;

namespace GPhys.Types.Objects
{
    public class AntlionGuard : GNPC
    {
        public override string NpcClass => "Xen-AntlionSpecies";
        public NavMeshAgent agent;
        public Animator animator;
        public ParticleSystem BleedParticle;

        public AntlionGuardFootIK LeftForwardFootIK;
        public AntlionGuardFootIK LeftBackFootIK;
        public AntlionGuardFootIK RightForwardFootIK;
        public AntlionGuardFootIK RightBackFootIK;

        public Vector3 centreOfBounds;
        public float lastBoundCheck = 0f;
        public float boundCheckInterval = 0.012f;

        public enum MoveType
        {
            Walk,
            Run,
        }
        public MoveType moveType;
        public enum FollowPathType
        {
            Default,
            LookAtTarget,
            LookAtDestination,
            HandledElsewhere
        }

        public FollowPathType followPathType = FollowPathType.Default;

        public enum State
        {
            Idle,
            Hunting,
        }
        public State state = State.Idle;

        public bool canMove = true;
        public bool canRotate = true;
        public bool canRotateHead = true;

        public const float WalkSpeed = 7.62f;
        public const float RunSpeed = 9f;
        public const float ChargeSpeed = 15f;

        public float turnSpeed = 3.2f;

        public Transform currentTarget;

        private float guardCurrentYaw;
        private float guardTargetYaw;
        private float guardTurnVelocity;
        public AnimationCurve turnSpeedCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);

        public Vector3 targetLookat;

        public const int ANTLIONGUARD_CHARGE_MIN = 6;
        public const int ANTLIONGUARD_CHARGE_MAX = 51;
        private Coroutine layerWeightCoroutine;

        /*
         "NPC_AntlionGuard.SniffFound"
{
	"channel"		"CHAN_BODY"
	"volume"		"VOL_NORM"
	"pitch"			"100"

	"soundlevel"	"SNDLVL_90db"

	"wave"			"npc/antlion_guard/sniff_found1.wav"
}

"NPC_AntlionGuard.Shove"
{
	"channel"		"CHAN_BODY"
	"volume"		"VOL_NORM"
	"pitch"			"90,100"

	"soundlevel"	"SNDLVL_90db"

	"wave"			"npc/antlion_guard/shove1.wav"
}

"NPC_AntlionGuard.HitHard"
{
	"channel"		"CHAN_BODY"
	"volume"		"VOL_NORM"
	"pitch"			"90,100"

	"soundlevel"	"SNDLVL_90db"

	"wave"			"npc/antlion_guard/shove1.wav"
}

"NPC_AntlionGuard.StepLight"
{
	"channel"		"CHAN_STATIC"
	"volume"		"0.250, 0.500"
	"pitch"			"70, 80"

	"soundlevel"	"SNDLVL_85db"

	"rndwave"
	{
		"wave"	"npc/antlion_guard/foot_light1.wav"
		"wave"	"npc/antlion_guard/foot_light2.wav"
	}
}

"NPC_AntlionGuard.StepHeavy"
{
	"channel"		"CHAN_STATIC"
	"volume"		"0.500, 0.750"
	"pitch"			"70, 85"

	"soundlevel"	"SNDLVL_90db"

	"rndwave"
	{
		"wave"	"npc/antlion_guard/foot_heavy1.wav"
		"wave"	"npc/antlion_guard/foot_heavy2.wav"
	}
}

"NPC_AntlionGuard.Inside.StepLight" 
{
	"channel"		"CHAN_STATIC"
	"volume"		"0.250, 0.500"
	"pitch"			"70, 80"

	"soundlevel"	"SNDLVL_85db"

	"rndwave"
	{
		"wave"	"npc/antlion_guard/foot_light1.wav"
		"wave"	"npc/antlion_guard/foot_light2.wav"
	}
}

"NPC_AntlionGuard.Inside.StepHeavy" 
{
	"channel"		"CHAN_STATIC"
	"volume"		"0.500, 0.750"
	"pitch"			"70, 85"

	"soundlevel"	"SNDLVL_90db"

	"rndwave"
	{
		"wave"	"npc/antlion_guard/foot_heavy1.wav"
		"wave"	"npc/antlion_guard/foot_heavy2.wav"
	}
}

"NPC_AntlionGuard.Anger"
{
	"channel"		"CHAN_VOICE"
	"volume"		"0.850, 1.000"
	"pitch"			"100"

	"soundlevel"	"SNDLVL_100dB"

	"rndwave"
	{
		"wave"	"npc/antlion_guard/angry1.wav"
		"wave"	"npc/antlion_guard/angry2.wav"
		"wave"	"npc/antlion_guard/angry3.wav"
	}
}


"NPC_AntlionGuard.GrowlHigh"
{
	"channel"		"CHAN_VOICE"
	"volume"		"VOL_NORM"
	"pitch"			"100"

	"soundlevel"	"SNDLVL_100db"

	"wave"	"npc/antlion_guard/growl_high.wav"
}

"NPC_AntlionGuard.GrowlIdle"
{
	"channel"		"CHAN_STATIC"
	"volume"		"VOL_NORM"
	"pitch"			"100"

	"soundlevel"	"SNDLVL_80db"

	"wave"	"npc/antlion_guard/growl_idle.wav"
}


"NPC_AntlionGuard.BreathSound"
{
	"channel"		"CHAN_ITEM"
	"volume"		"VOL_NORM"
	"pitch"			"100"

	"soundlevel"	"SNDLVL_75db"

	"wave"	"npc/antlion_guard/growl_high.wav"
}

"NPC_AntlionGuard.Confused"
{
	"channel"		"CHAN_ITEM"
	"volume"		"VOL_NORM"
	"pitch"			"100"

	"soundlevel"	"SNDLVL_90db"

	"wave"	"npc/antlion_guard/confused1.wav"
}

"NPC_AntlionGuard.Roar"
{
	"channel"		"CHAN_VOICE"
	"volume"		"1.000"
	"pitch"			"100"

	"soundlevel"		"SNDLVL_100dB"

	"rndwave"
	{
		"wave"	"npc/antlion_guard/angry1.wav"
		"wave"	"npc/antlion_guard/angry2.wav"
		"wave"	"npc/antlion_guard/angry3.wav"
	}
}


"NPC_AntlionGuard.Die"
{
	"channel"		"CHAN_VOICE"
	"volume"		"1.0"
	"pitch"			"100"

	"soundlevel"		"SNDLVL_100dB"

	"rndwave"
	{
		"wave"	"npc/antlion_guard/antlion_guard_die1.wav"
		"wave"	"npc/antlion_guard/antlion_guard_die2.wav"
	}
}



"NPC_AntlionGuard.Fallover"
{
	"channel"		"CHAN_STATIC"
	"volume"		"1.0"
	"pitch"			"50,60"

	"soundlevel"		"SNDLVL_110dB"

	"wave"	"physics/body/body_medium_break2.wav"
}*/
        public AudioClip SniffFound;
        public AudioClip Shove;
        public AudioClip HitHard;
        public AudioClip[] StepLight;
        public AudioClip[] StepHeavy;
        public AudioClip[] Anger;
        public AudioClip GrowlHigh;
        public AudioClip GrowlIdle;
        public AudioClip Confused;
        public AudioClip[] Roar;
        public AudioClip[] Die;
        public AudioClip Fallover;

        public AudioSource PhysicFX;
        public AudioSource VoiceFX;

        public virtual void Start()
        {
            maxHealth = 950f;

            SniffFound = PrecacheAsset<AudioClip>("alg_sniff_found1");
            Shove = PrecacheAsset<AudioClip>("alg_shove1");
            HitHard = PrecacheAsset<AudioClip>("alg_shove1");
            StepLight = new AudioClip[]
            {
                PrecacheAsset<AudioClip>("alg_foot_light1"),
                PrecacheAsset<AudioClip>("alg_foot_light2")
            };
            StepHeavy = new AudioClip[]
            {
                PrecacheAsset<AudioClip>("alg_foot_heavy1"),
                PrecacheAsset<AudioClip>("alg_foot_heavy2")
            };
            Anger = new AudioClip[]
            {
                PrecacheAsset<AudioClip>("alg_angry1"),
                PrecacheAsset<AudioClip>("alg_angry2"),
                PrecacheAsset<AudioClip>("alg_angry3")
            };
            GrowlHigh = PrecacheAsset<AudioClip>("alg_growl_high");
            GrowlIdle = PrecacheAsset<AudioClip>("alg_growl_idle");
            Confused = PrecacheAsset<AudioClip>("alg_confused1");
            Roar = new AudioClip[]
            {
                PrecacheAsset<AudioClip>("alg_angry1"),
                PrecacheAsset<AudioClip>("alg_angry2"),
                PrecacheAsset<AudioClip>("alg_angry3")
            };
            Die = new AudioClip[]
            {
                PrecacheAsset<AudioClip>("alg_antlion_guard_die1"),
                PrecacheAsset<AudioClip>("alg_antlion_guard_die2")
            };
            Fallover = PrecacheAsset<AudioClip>("alg_fallover");

            PhysicFX = gameObject.GetComponent<AudioSource>();
            if (PhysicFX == null)
            {
                PhysicFX = gameObject.AddComponent<AudioSource>();
                PhysicFX.spatialBlend = 1f;
                PhysicFX.rolloffMode = AudioRolloffMode.Linear;
                PhysicFX.maxDistance = 20f;
                PhysicFX.outputAudioMixerGroup = Plugin.Instance.mainMixer.FindMatchingGroups("Sounds")[0];
            }
            VoiceFX = new GameObject("VoiceFX").AddComponent<AudioSource>();
            VoiceFX.transform.SetParent(transform);
            VoiceFX.transform.localPosition = Vector3.zero;
            VoiceFX.spatialBlend = 1f;
            VoiceFX.rolloffMode = AudioRolloffMode.Linear;
            VoiceFX.maxDistance = 20f;
            VoiceFX.outputAudioMixerGroup = Plugin.Instance.mainMixer.FindMatchingGroups("Sounds")[0];

            agent = GetComponent<NavMeshAgent>();
            if (agent == null)
            {
                Debug.LogError("Strider NavMeshAgent setup failed! No NavMeshAgent component found.");
            }
            agent.acceleration = 2000f;
            agent.updateRotation = false; // We will handle rotation manually
            agent.speed = WalkSpeed;
            agent.stoppingDistance = 0f;
            agent.autoBraking = false;
            animator = GetComponentInChildren<Animator>();

            Transform bleedParticle = transform.FindBone("Bleeding");
            if (bleedParticle != null)
            {
                BleedParticle = bleedParticle.GetComponent<ParticleSystem>();
            }
            Transform lbTarget = transform.FindBone("LBTarget");
            if (lbTarget == null) Debug.LogError("LBTarget bone not found!");
            else LeftBackFootIK = lbTarget.gameObject.AddComponent<AntlionGuardFootIK>();

            Transform lfTarget = transform.FindBone("LFTarget");
            if (lfTarget == null) Debug.LogError("LFTarget bone not found!");
            else LeftForwardFootIK = lfTarget.gameObject.AddComponent<AntlionGuardFootIK>();

            Transform rfTarget = transform.FindBone("RFTarget");
            if (rfTarget == null) Debug.LogError("RFTarget bone not found!");
            else RightForwardFootIK = rfTarget.gameObject.AddComponent<AntlionGuardFootIK>();

            Transform rbTarget = transform.FindBone("RBTarget");
            if (rbTarget == null) Debug.LogError("RBTarget bone not found!");
            else RightBackFootIK = rbTarget.gameObject.AddComponent<AntlionGuardFootIK>();

            if (LeftForwardFootIK == null || LeftBackFootIK == null || RightForwardFootIK == null || RightBackFootIK == null)
            {
                Debug.LogError("Strider foot IK setup failed! One or more foot targets not found.");
            }
            LeftForwardFootIK.Setup(LeftForwardFootIK.footConstraint, LeftForwardFootIK.transform, groundLayer, this, transform.FindBone("claw3_L_ending"));
            LeftBackFootIK.Setup(LeftBackFootIK.footConstraint, LeftForwardFootIK.transform, groundLayer, this, transform.FindBone("Antlion_Guard.foot_L"));
            RightForwardFootIK.Setup(RightForwardFootIK.footConstraint, LeftForwardFootIK.transform, groundLayer, this, transform.FindBone("claw3_R_ending"));
            RightBackFootIK.Setup(RightBackFootIK.footConstraint, LeftForwardFootIK.transform, groundLayer, this, transform.FindBone("Antlion_Guard.foot_R"));

            // setup temp varibles
            SetTempVariable(gameObject.GetInstanceID() + "_fl_chargeTime", 0f);
            SetTempVariable(gameObject.GetInstanceID() + "_i_chargeMisses", 0);
            base.Start();
        }

        public void Update()
        {
            if (currentTarget != null)
            {
                targetLookat = currentTarget.position + new Vector3(0, currentTarget.GetComponent<GNPC>() != null ? 0f : -1.15f, 0);
            }

            if (BleedParticle != null && currentHealth < maxHealth / 2 && !BleedParticle.isPlaying)
            {
                BleedParticle.Play();
            }
            else if (BleedParticle != null && currentHealth >= maxHealth / 2 && BleedParticle.isPlaying)
            {
                BleedParticle.Stop();
            }

            if (Time.time - lastBoundCheck >= boundCheckInterval)
            {
                if (skinnedMeshRenderers != null && skinnedMeshRenderers.Length > 0)
                    centreOfBounds = skinnedMeshRenderers[0].bounds.center;
                else
                {
                    skinnedMeshRenderers = GetComponentsInChildren<SkinnedMeshRenderer>();
                    if (skinnedMeshRenderers != null && skinnedMeshRenderers.Length > 0)
                        centreOfBounds = skinnedMeshRenderers[0].bounds.center;
                }

                lastBoundCheck = Time.time;
            }
            AnimationUpdate();

            if (!canMove && !isCharging)
            {
                agent.SetDestination(transform.position);
            }

            if (followPathType == FollowPathType.LookAtTarget && currentTarget != null && !isCharging)
            {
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

            if (canRotate && !isCharging)
            {
                switch (followPathType)
                {
                    case FollowPathType.LookAtTarget:
                        if (currentTarget != null)
                            LookAt(targetLookat, 1);
                        break;

                    case FollowPathType.LookAtDestination:
                        LookAt(agent.destination, 1);
                        break;

                    case FollowPathType.HandledElsewhere:
                        break;
                }
            }

            ManageSpeed();
        }

        public void ManageSpeed()
        {
            if (moveType == MoveType.Run)
            {
                Vector3 localVelocity = transform.InverseTransformDirection(agent.velocity);
                float forwardAmount = Mathf.Clamp01(localVelocity.z);
                float targetSpeed = (forwardAmount > 0.8f && Mathf.Abs(localVelocity.x) < 0.5f) ? RunSpeed : WalkSpeed;
                agent.speed = Mathf.Lerp(agent.speed, targetSpeed, Time.deltaTime * 8f);
            } // this speed management is mainly for run for now.
        }

        public void AnimationUpdate()
        {
            if (animator == null)
                return;

            if (!isCharging)
            {
                Vector3 localVelocity = transform.InverseTransformDirection(agent.velocity);
                float moveX = localVelocity.x / agent.speed;
                float moveZ = localVelocity.z / agent.speed;

                if (float.IsNaN(moveX) || float.IsInfinity(moveX)) moveX = 0f;
                if (float.IsNaN(moveZ) || float.IsInfinity(moveZ)) moveZ = 0f;

                animator.SetFloat("MoveX", moveX, 0.07f, Time.deltaTime);
                animator.SetFloat("MoveZ", moveZ, 0.07f, Time.deltaTime);
            }
            if (currentTarget != null)
            {
                if (canRotateHead)
                {
                    LookAt(currentTarget.position, 0);
                }
            }
        }

        public void PlaySound(AudioClip clip, bool isVoice = false, bool loop = false) => PlaySounds(new AudioClip[] { clip }, isVoice, loop);
        public void PlaySounds(AudioClip[] clips, bool isVoice = false, bool loop = false)
        {
            if (clips == null || clips.Length == 0)
                return;
            AudioClip clip = clips[UnityEngine.Random.Range(0, clips.Length)];
            if (isVoice)
            {
                VoiceFX.clip = clip;
                VoiceFX.loop = loop;
                VoiceFX.Play();
            }
            else
            {
                PhysicFX.clip = clip;
                PhysicFX.loop = loop;
                PhysicFX.Play();
            }
        }

        public void PlayFootstep(bool rough, AudioSource source)
        {
            AudioClip[] clips = rough ? StepHeavy : StepLight;
            if (clips == null || clips.Length == 0)
                return;
            AudioClip clip = clips[UnityEngine.Random.Range(0, clips.Length)];
            source.clip = clip;
            source.Play();
        }

        public void Gib()
        {
            ForceKill();
        }

        public void OnGUI()
        {
            return;
            if (GUILayout.Button("Set Target To GlobalGorillaTransform"))
            {
                currentTarget = GlobalGorillaTransform;
            }
            if (GUILayout.Button("Go To Player"))
            {
                if (currentTarget != null)
                    SetDestination(currentTarget.position, MoveType.Walk, FollowPathType.LookAtTarget);
            }
            if (GUILayout.Button("Go To Player (Run)"))
            {
                if (currentTarget != null)
                    SetDestination(currentTarget.position, MoveType.Run, FollowPathType.LookAtTarget);
            }
            if (GUILayout.Button("Charge Player"))
            {
                if (currentTarget != null)
                    StartCharging();
            }
            if (GUILayout.Button("Melee Player"))
            {
                if (currentTarget != null)
                    Melee();
            }
        }

        public void SetWalk()
        {
            if (!canMove || isCharging)
                return;
            animator.CrossFade("Walk", 0.2f);
            agent.speed = WalkSpeed;
            moveType = MoveType.Walk;
        }
        public void SetRun()
        {
            if (!canMove || isCharging)
                return;
            animator.CrossFade("Run", 0.2f);
            moveType = MoveType.Run;
        }

        private float yaw;
        private float pitch;

        public void LookAtYawPitch(float yaw, float pitch, int type, float turnSpeed = 0f)
        {
            Vector3 direction = Quaternion.Euler(-pitch, yaw, 0) * Vector3.forward;
            LookInDirection(direction, type, turnSpeed);
        }

        public void LookInDirection(Vector3 direction, int type, float turnSpeed = 0f)
        {
            LookAt(transform.position + direction * 30f, type, turnSpeed);
        }

        public void LookAt(Vector3 position, int type, float turnSpeed = 0f)
        {
            float finalTurn = turnSpeed > 0f ? turnSpeed : this.turnSpeed;
            switch (type)
            {
                case 0: // head
                    float maxYaw = 90f;
                    float maxPitch = 60f;

                    float yawNorm = 0f;
                    float pitchNorm = 0f;
                    Vector3 direction = position - transform.position;
                    direction = Quaternion.Inverse(transform.rotation) * direction;

                    if (direction.sqrMagnitude > 0.001f)
                    {
                        float yaw = -Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
                        float pitch = Mathf.Atan2(direction.y, new Vector2(direction.x, direction.z).magnitude) * Mathf.Rad2Deg;

                        yawNorm = Mathf.Clamp(yaw / maxYaw, -1f, 1f);
                        pitchNorm = Mathf.Clamp(pitch / maxPitch, -1f, 1f);
                    }

                    animator.SetFloat("HeadYaw", yawNorm, 0.1f, Time.deltaTime);
                    animator.SetFloat("HeadPitch", pitchNorm, 0.1f, Time.deltaTime);
                    break;

                case 1: // body
                    base.LookAt(position, finalTurn);
                    break;

                case 2: // both
                    LookAt(position, 1, finalTurn);
                    LookAt(position, 0, finalTurn);
                    break;
            }
        }

        public void SetDestination(Vector3 destination, MoveType moveType = MoveType.Walk, FollowPathType followPathType = FollowPathType.LookAtTarget)
        {
            if (!canMove || isCharging)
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

            if (this.moveType == moveType && this.followPathType == followPathType)
            {
                return;
            }
            if (moveType != this.moveType)
            {
                switch (moveType)
                {
                    case MoveType.Walk:
                        SetWalk();
                        break;

                    case MoveType.Run:
                        SetRun();
                        break;

                    default:
                        break;
                }
            }
            if (moveType != this.moveType)
            {
                this.moveType = moveType;
            }
            if (followPathType != this.followPathType)
            {
                this.followPathType = followPathType;
            }
        }

        public void ResetAnimations()
        {
            if (isCharging) return;
            switch (moveType)
            {
                case MoveType.Walk:
                    SetWalk();
                    break;

                case MoveType.Run:
                    SetRun();
                    break;

                default:
                    break;
            }
        }

        public void StartCharging()
        {
            isCharging = true;
            agent.speed = 0f;
            VoiceFX.PlayOneShot(Anger[RandomInt(0, Anger.Length)]);
            animator.Play("ChargeStart");
            StartCoroutine(ChargeHandler());
        }
        /*
         case TASK_ANTLIONGUARD_CHARGE:
		{
			Activity eActivity = GetActivity();

			// See if we're trying to stop after hitting/missing our target
			if ( eActivity == ACT_ANTLIONGUARD_CHARGE_STOP || eActivity == ACT_ANTLIONGUARD_CHARGE_CRASH ) 
			{
				if ( IsActivityFinished() )
				{
					TaskComplete();
					return;
				}

				// Still in the process of slowing down. Run movement until it's done.
				AutoMovement();
				return;
			}

			// Check for manual transition
			if ( ( eActivity == ACT_ANTLIONGUARD_CHARGE_START ) && ( IsActivityFinished() ) )
			{
				SetActivity( ACT_ANTLIONGUARD_CHARGE_RUN );
			}

			// See if we're still running
			if ( eActivity == ACT_ANTLIONGUARD_CHARGE_RUN || eActivity == ACT_ANTLIONGUARD_CHARGE_START ) 
			{
				if ( HasCondition( COND_NEW_ENEMY ) || HasCondition( COND_LOST_ENEMY ) || HasCondition( COND_ENEMY_DEAD ) )
				{
					SetActivity( ACT_ANTLIONGUARD_CHARGE_STOP );
					return;
				}
				else 
				{
					if ( GetEnemy() != NULL )
					{
						Vector	goalDir = ( GetEnemy()->GetAbsOrigin() - GetAbsOrigin() );
						VectorNormalize( goalDir );

						if ( DotProduct( BodyDirection2D(), goalDir ) < 0.25f )
						{
							if ( !m_bDecidedNotToStop )
							{
								// We've missed the target. Randomly decide not to stop, which will cause
								// the guard to just try and swing around for another pass.
								m_bDecidedNotToStop = true;
								if ( RandomFloat(0,1) > 0.3 )
								{
									m_iChargeMisses++;
									SetActivity( ACT_ANTLIONGUARD_CHARGE_STOP );
								}
							}
						}
						else
						{
							m_bDecidedNotToStop = false;
						}
					}
				}
			}

			// Steer towards our target
			float idealYaw;
			if ( GetEnemy() == NULL )
			{
				idealYaw = GetMotor()->GetIdealYaw();
			}
			else
			{
				idealYaw = CalcIdealYaw( GetEnemy()->GetAbsOrigin() );
			}

			// Add in our steering offset
			idealYaw += ChargeSteer();
			
			// Turn to face
			GetMotor()->SetIdealYawAndUpdate( idealYaw );

			// See if we're going to run into anything soon
			ChargeLookAhead();

			// Let our animations simply move us forward. Keep the result
			// of the movement so we know whether we've hit our target.
			AIMoveTrace_t moveTrace;
			if ( AutoMovement( GetEnemy(), &moveTrace ) == false )
			{
				// Only stop if we hit the world
				if ( HandleChargeImpact( moveTrace.vEndPosition, moveTrace.pObstruction ) )
				{
					// If we're starting up, this is an error
					if ( eActivity == ACT_ANTLIONGUARD_CHARGE_START )
					{
						TaskFail( "Unable to make initial movement of charge\n" );
						return;
					}

					// Crash unless we're trying to stop already
					if ( eActivity != ACT_ANTLIONGUARD_CHARGE_STOP )
					{
						if ( moveTrace.fStatus == AIMR_BLOCKED_WORLD && moveTrace.vHitNormal == vec3_origin )
						{
							SetActivity( ACT_ANTLIONGUARD_CHARGE_STOP );
						}
						else
						{
							SetActivity( ACT_ANTLIONGUARD_CHARGE_CRASH );
						}
					}
				}
				else if ( moveTrace.pObstruction )
				{
					// If we hit an antlion, don't stop, but kill it
					if ( moveTrace.pObstruction->Classify() == CLASS_ANTLION )
					{
						if ( FClassnameIs( moveTrace.pObstruction, "npc_antlionguard" ) )
						{
							// Crash unless we're trying to stop already
							if ( eActivity != ACT_ANTLIONGUARD_CHARGE_STOP )
							{
								SetActivity( ACT_ANTLIONGUARD_CHARGE_STOP );
							}
						}
						else
						{
							ApplyChargeDamage( this, moveTrace.pObstruction, moveTrace.pObstruction->GetHealth() );
						}
					}
				}
			}
		}
		break;*/

        public bool isCharging = false;

        public IEnumerator ChargeHandler()
        {
            float timeToReachFullSpeed = 1.25f;
            float currentSpeed = agent.speed;
            bool shouldStop = false;
            bool hitSomething = false;
            bool hitTarget = false;
            bool exceededRange = false;
            PlaySound(GrowlHigh, true, true);
            float idealYaw = 0f;
            float lastCheckTime = 0f;
            float checkInterval = 0.1f;
            float timeUntilStartCharging = 0.50f;
            float chargeStartTime = Time.time;
            Vector3 currentVelocity = Vector3.zero;
            Vector3 lastPosition = transform.position;
            Quaternion hitRotation = Quaternion.identity;
            chargeStartTime = Time.time;
            agent.ResetPath();
            bool didResetAnim = false;
            while (!shouldStop)
            {
                isCharging = true;
                agent.ResetPath();
                // use time to reach full speed to, well, reach full speed.
                if (currentSpeed < ChargeSpeed) // replaced while with if cuz we still want it to move
                {
                    currentSpeed = Mathf.Lerp(0f, ChargeSpeed, (Time.time - chargeStartTime) / timeToReachFullSpeed);
                    agent.speed = currentSpeed;

                    Debug.Log($"Current Speed: {currentSpeed}");
                }
                else
                {
                    // we reached full speed
                    if(!didResetAnim)
                    {
                       // animator.CrossFade("ChargeLoop", 0.07f);
                        didResetAnim = true;
                    }
                }
                Vector3 toTarget = targetLookat - transform.position;
                #region Checks
                if (Time.time - lastCheckTime >= checkInterval)
                {
                    if (currentTarget != null)
                    {
                        toTarget.y = 0;
                        if (toTarget.sqrMagnitude > 0.01f)
                        {
                            idealYaw = Mathf.Atan2(toTarget.x, toTarget.z) * Mathf.Rad2Deg;
                        }
                    }
                    else
                    {
                        idealYaw = transform.eulerAngles.y;
                    }

                    idealYaw += ChargeSteer();

                    ChargeLookAhead();

                    lastCheckTime = Time.time;

                    currentVelocity = (transform.position - lastPosition) / Time.deltaTime;
                    lastPosition = transform.position;
                }
                #endregion

                #region Checks that can be done every frame without worrying about performance
                // Check for direct collision with target
                if (Vector3.Distance(transform.position, currentTarget.position) < 1.2f)
                {
                    hitSomething = false;
                    hitTarget = true;
                    shouldStop = true;
                    if (!HandleChargeImpact(currentTarget.position, currentTarget)) 
                    {
                        ChargeDamage(currentTarget);
                    }
                    break;
                }

                // If passed the target, slide
                if (Vector3.Dot(transform.forward, toTarget) < 0.2f)
                {
                    exceededRange = true;
                    break;
                }

                // Raycast ahead for obstacles
                Vector3 dir = transform.forward;
                Vector3 rayOrigin = transform.position + new Vector3(0, 1.5f, 0);
                float rayDistance = 1.5f;
                if (Physics.Raycast(rayOrigin, dir, out RaycastHit hit, rayDistance, groundLayer))
                {
                    if (hit.transform != currentTarget && hit.transform.root != currentTarget.root)
                    {
                        if (hit.transform.TryGetComponent(out GNPC npc))
                        {
                            ChargeDamage(npc.transform);
                        }
                        if (hit.transform.TryGetComponent(out Rigidbody rb))
                        {
                            rb.AddForce(transform.forward * 500f, ForceMode.Impulse);
                            hitTarget = true;
                        }
                        else
                        {
                            hitSomething = true;
                        }
                        break;
                    }
                }
                #endregion

                #region Movement
                LookAtYawPitch(idealYaw, 0f, 1, turnSpeed * 0.3f);

                agent.Move(transform.forward * currentSpeed * Time.deltaTime);
                #endregion

                yield return null;
            }
            VoiceFX.Stop();
            VoiceFX.pitch = 1f;
            float startChargeEndTime = Time.time;
            float timeToWaitTilReset = 0f;
            Vector3 theYeah;
            string ChargeCrashBaseName = "ChargeCrash";
            int crashVariationMax = 3;
            string crashAnim = ChargeCrashBaseName + UnityEngine.Random.Range(1, crashVariationMax + 1);
            if (hitSomething && !(exceededRange || hitTarget))
            {
                hitRotation = Quaternion.LookRotation(transform.forward);
                animator.CrossFade(crashAnim, 0.1f);
                agent.velocity = Vector3.zero;
                transform.position = transform.position;
                switch(crashAnim)
                {
                    case "ChargeCrash1":
                        timeToWaitTilReset = 3.22f;
                        break;
                    case "ChargeCrash2":
                        timeToWaitTilReset = 3.17f;
                        break;
                    case "ChargeCrash3":
                        timeToWaitTilReset = 2.0f;
                        break;
                }
                theYeah = transform.position;
                PlaySound(HitHard, false);
                PlaySound(Shove, true);
                while (Time.time - startChargeEndTime < timeToWaitTilReset)
                {
                    agent.Warp(theYeah);
                    LookInDirection(Quaternion.ToEulerAngles(hitRotation), 1, turnSpeed * 33f);
                    yield return null;
                }
                agent.isStopped = false;
                isCharging = false;
                ResetAnimations();
            }
            if (exceededRange || hitTarget)
            {
                if (hitTarget)
                {
                    animator.Play("ChargeHit", 2);
                    animator.SetTrigger("ChargeCancel");
                    this.DelayedAction(2f, () => {
                        agent.isStopped = false;
                        isCharging = false;
                        ResetAnimations();
                    });
                    timeToWaitTilReset = 2f;
                    float hitTime = Time.time;
                    float hitDuration = 2f;
                    Vector3 forward = transform.forward;
                    while (Time.time - hitTime < hitDuration)
                    {
                        agent.Warp(transform.position);
                        LookInDirection(forward * 5, 1, 999f);
                        yield return null;
                    }
                }
                else
                {
                    agent.ResetPath();
                    animator.SetTrigger("ChargeCancel");
                    Vector3 slideDir = transform.forward;
                    float slideTime = 2f;
                    float slideSpeed = ChargeSpeed;
                    float slideStart = Time.time;
                    timeToWaitTilReset = slideTime;
                    PlaySounds(Anger, true, false);
                    this.DelayedAction(slideTime + 0.8f, () => {
                        agent.isStopped = false;
                        isCharging = false;
                        ResetAnimations();
                    });
                    Vector3 forward = transform.forward;
                    while (Time.time - slideStart < slideTime)
                    {
                        transform.position += slideDir * slideSpeed * Time.deltaTime;
                        agent.Warp(transform.position);
                        // get slower, calculate the percentage of slide completed and use that to set speed
                        float t = (Time.time - slideStart) / slideTime;
                        slideSpeed = Mathf.Lerp(ChargeSpeed, 0, t);
                        LookInDirection(slideDir, 1, turnSpeed * 0.3f);

                        // Raycast ahead for obstacles
                        Vector3 dir = transform.forward;
                        Vector3 rayOrigin = transform.position + new Vector3(0, 1.5f, 0);
                        float rayDistance = 1.5f;
                        if (Physics.Raycast(rayOrigin, dir, out RaycastHit hit, rayDistance, groundLayer))
                        {
                            if (hit.transform != currentTarget && hit.transform.root != currentTarget.root)
                            {
                                if (hit.transform.TryGetComponent(out GNPC npc))
                                {
                                    ChargeDamage(npc.transform);
                                }
                                else
                                {
                                    hitSomething = true;
                                }
                            }
                        }
                        if (hitSomething)
                        {
                            animator.CrossFade(crashAnim, 0.1f);
                            agent.velocity = Vector3.zero;
                            transform.position = transform.position;
                            switch (crashAnim)
                            {
                                case "ChargeCrash1":
                                    timeToWaitTilReset = 3.22f;
                                    break;
                                case "ChargeCrash2":
                                    timeToWaitTilReset = 3.17f;
                                    break;
                                case "ChargeCrash3":
                                    timeToWaitTilReset = 2.0f;
                                    break;
                            }
                            theYeah = transform.position;
                            PlaySound(HitHard, false);
                            PlaySound(Shove, true);
                            while (Time.time - startChargeEndTime < timeToWaitTilReset)
                            {
                                agent.Warp(theYeah);
                                LookInDirection(forward * 5, 1, 999f);
                                yield return null;
                            }
                            agent.isStopped = false;
                            isCharging = false;
                            ResetAnimations();
                            break;
                        }
                        yield return null;
                    }
                }
            }
        }

        public bool ShouldCharge(Vector3 startPos, Vector3 endPos, bool useTime, bool checkForCancel)
        {
            if (currentTarget == null) // must have a target
                return false;

            // don't allow use to charge again if it's been too soon
            if (useTime && GetTempVariable<float>(gameObject.GetInstanceID() + "_fl_chargeTime") > Time.time)
                return false;

            float distance = Vector3.Distance(startPos, endPos);

            // Must be within our tolerance range
            if (distance < ANTLIONGUARD_CHARGE_MIN || distance > ANTLIONGUARD_CHARGE_MAX)
                return false;

            // We only need to hit the endpos with the edge of our bounding box
            Vector3 vecDir = endPos - startPos;
            VectorNormalize(ref vecDir);
            float flWidth = WorldAlignSize().x * 0.5f;
            Vector3 vecTargetPos = endPos - (vecDir * flWidth);

            // raycast hit
            RaycastHit hit2;
            if (Physics.Raycast(startPos + new Vector3(0, 1.5f, 0), vecDir, out hit2, distance, groundLayer))
            {
                if (hit2.transform != currentTarget && hit2.transform.root != currentTarget.root)
                {
                    // If we hit something else, don't allow it
                    return false;
                }
            }

            // See if we can directly move there
            NavMeshHit hit;
            bool blocked = !NavMesh.SamplePosition(vecTargetPos, out hit, 1f, NavMesh.AllAreas);
            if (blocked)
            {
                // Don't allow it if it's too close to us
                if (Vector3.Distance(transform.position, hit.position) < ANTLIONGUARD_CHARGE_MIN)
                    return false;
                if (hit.hit)
                    return true;
                return false;
            }
           
            if (useTime)
            {
                SetTempVariable(gameObject.GetInstanceID() + "_fl_chargeTime", Time.time + 4f);
            }

            // If we're not blocked, charge
            return true;
        }

        public override Vector3 EyePosition()
        {
            return transform.position + new Vector3(0, 2.5f, 0);
        }

        /* float CNPC_AntlionGuard::ChargeSteer( void )
{
	trace_t	tr;
	Vector	testPos, steer, forward, right;
	QAngle	angles;
	const float	testLength = m_flGroundSpeed * 0.15f;

	//Get our facing
	GetVectors( &forward, &right, NULL );

	steer = forward;

	const float faceYaw	= UTIL_VecToYaw( forward );

	//Offset right
	VectorAngles( forward, angles );
	angles[YAW] += 45.0f;
	AngleVectors( angles, &forward );

	//Probe out
	testPos = GetAbsOrigin() + ( forward * testLength );

	//Offset by step height
	Vector testHullMins = GetHullMins();
	testHullMins.z += (StepHeight() * 2);

	//Probe
	TraceHull_SkipPhysics( GetAbsOrigin(), testPos, testHullMins, GetHullMaxs(), MASK_SOLID_BRUSHONLY, this, COLLISION_GROUP_NONE, &tr, VPhysicsGetObject()->GetMass() * 0.5f );

	//Debug info
	if ( g_debug_antlionguard.GetInt() == 1 )
	{
		if ( tr.fraction == 1.0f )
		{
  			NDebugOverlay::BoxDirection( GetAbsOrigin(), testHullMins, GetHullMaxs() + Vector(testLength,0,0), forward, 0, 255, 0, 8, 0.1f );
   		}
   		else
   		{
  			NDebugOverlay::BoxDirection( GetAbsOrigin(), testHullMins, GetHullMaxs() + Vector(testLength,0,0), forward, 255, 0, 0, 8, 0.1f );
		}
	}

	//Add in this component
	steer += ( right * 0.5f ) * ( 1.0f - tr.fraction );

	//Offset left
	angles[YAW] -= 90.0f;
	AngleVectors( angles, &forward );

	//Probe out
	testPos = GetAbsOrigin() + ( forward * testLength );

	// Probe
	TraceHull_SkipPhysics( GetAbsOrigin(), testPos, testHullMins, GetHullMaxs(), MASK_SOLID_BRUSHONLY, this, COLLISION_GROUP_NONE, &tr, VPhysicsGetObject()->GetMass() * 0.5f );

	//Debug
	if ( g_debug_antlionguard.GetInt() == 1 )
	{
		if ( tr.fraction == 1.0f )
		{
			NDebugOverlay::BoxDirection( GetAbsOrigin(), testHullMins, GetHullMaxs() + Vector(testLength,0,0), forward, 0, 255, 0, 8, 0.1f );
		}
		else
		{
			NDebugOverlay::BoxDirection( GetAbsOrigin(), testHullMins, GetHullMaxs() + Vector(testLength,0,0), forward, 255, 0, 0, 8, 0.1f );
		}
	}

	//Add in this component
	steer -= ( right * 0.5f ) * ( 1.0f - tr.fraction );

	//Debug
	if ( g_debug_antlionguard.GetInt() == 1 )
	{
		NDebugOverlay::Line( GetAbsOrigin(), GetAbsOrigin() + ( steer * 512.0f ), 255, 255, 0, true, 0.1f );
		NDebugOverlay::Cross3D( GetAbsOrigin() + ( steer * 512.0f ), Vector(2,2,2), -Vector(2,2,2), 255, 255, 0, true, 0.1f );

		NDebugOverlay::Line( GetAbsOrigin(), GetAbsOrigin() + ( BodyDirection3D() * 256.0f ), 255, 0, 255, true, 0.1f );
		NDebugOverlay::Cross3D( GetAbsOrigin() + ( BodyDirection3D() * 256.0f ), Vector(2,2,2), -Vector(2,2,2), 255, 0, 255, true, 0.1f );
	}

	return UTIL_AngleDiff( UTIL_VecToYaw( steer ), faceYaw );
}
        */

        public float ChargeSteer()
        {
            Vector3 testPos, steer, forward, right;
            Quaternion angles;
            const float testLength = ChargeSpeed * 0.15f;

            //Get our facing
            forward = transform.forward;
            right = transform.right;

            steer = forward;

            float faceYaw = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;

            //Offset right
            angles = Quaternion.LookRotation(forward);
            angles *= Quaternion.Euler(0, 45f, 0);

            //Probe out
            testPos = GetAbsOrigin() + (angles * Vector3.forward * testLength);

            //Offset by step height
            Vector3 testHullMins = GetHullMins();
            testHullMins.y += (StepHeight() * 2);

            //Probe
            NavMeshHit hit;
            bool blocked = !NavMesh.SamplePosition(testPos, out hit, 1f, NavMesh.AllAreas);

            //Add in this component
            steer += (right * 0.5f) * (1.0f - (blocked ? 0f : 1f));

            //Offset left
            angles *= Quaternion.Euler(0, -90f, 0);

            //Probe out
            testPos = GetAbsOrigin() + (angles * Vector3.forward * testLength);

            // Probe
            blocked = !NavMesh.SamplePosition(testPos, out hit, 1f, NavMesh.AllAreas);

            //Add in this component
            steer -= (right * 0.5f) * (1.0f - (blocked ? 0f : 1f));

            return Mathf.DeltaAngle(Mathf.Atan2(steer.x, steer.z) * Mathf.Rad2Deg, faceYaw);
        }

        /*void CNPC_AntlionGuard::ChargeLookAhead( void )
{
	trace_t	tr;
	Vector vecForward;
	GetVectors( &vecForward, NULL, NULL );
	Vector vecTestPos = GetAbsOrigin() + ( vecForward * m_flGroundSpeed * 0.75 );
	Vector testHullMins = GetHullMins();
	testHullMins.z += (StepHeight() * 2);
	TraceHull_SkipPhysics( GetAbsOrigin(), vecTestPos, testHullMins, GetHullMaxs(), MASK_SHOT_HULL, this, COLLISION_GROUP_NONE, &tr, VPhysicsGetObject()->GetMass() * 0.5 );

	//NDebugOverlay::Box( tr.startpos, testHullMins, GetHullMaxs(), 0, 255, 0, true, 0.1f );
	//NDebugOverlay::Box( vecTestPos, testHullMins, GetHullMaxs(), 255, 0, 0, true, 0.1f );

	if ( tr.fraction != 1.0 )
	{
		// Start playing the hit animation
		AddGesture( ACT_ANTLIONGUARD_CHARGE_ANTICIPATION );
	}
}
        */
        public void  ChargeLookAhead()
        {
            Vector3 vecForward = transform.forward;
            Vector3 vecTestPos = GetAbsOrigin() + (vecForward * ChargeSpeed * 0.75f);
            Vector3 testHullMins = GetHullMins();
            testHullMins.y += (StepHeight() * 2);
            NavMeshHit hit;
            bool blocked = !NavMesh.SamplePosition(vecTestPos, out hit, 1f, NavMesh.AllAreas);
            bool blockedByPhysObject = TraceHull(GetAbsOrigin(), vecTestPos, testHullMins, out RaycastHit hitInfo, groundLayer);
            if (blocked || blockedByPhysObject)
            {
                animator.Play("Anticipate", 2);
            }
        }
        /* bool CNPC_AntlionGuard::HandleChargeImpact( Vector vecImpact, CBaseEntity *pEntity )
{
	// Cause a shock wave from this point which will disrupt nearby physics objects
	ImpactShock( vecImpact, 128, 350 );

	// Did we hit anything interesting?
	if ( !pEntity || pEntity->IsWorld() )
	{
		// Robin: Due to some of the finicky details in the motor, the guard will hit
		//		  the world when it is blocked by our enemy when trying to step up 
		//		  during a moveprobe. To get around this, we see if the enemy's within
		//		  a volume in front of the guard when we hit the world, and if he is,
		//		  we hit him anyway.
		EnemyIsRightInFrontOfMe( &pEntity );

		// Did we manage to find him? If not, increment our charge miss count and abort.
		if ( pEntity->IsWorld() )
		{
			m_iChargeMisses++;
			return true;
		}
	}

	// Hit anything we don't like
	if ( IRelationType( pEntity ) == D_HT && ( GetNextAttack() < gpGlobals->curtime ) )
	{
		EmitSound( "NPC_AntlionGuard.Shove" );

		if ( !IsPlayingGesture( ACT_ANTLIONGUARD_CHARGE_HIT ) )
		{
			RestartGesture( ACT_ANTLIONGUARD_CHARGE_HIT );
		}
		
		ChargeDamage( pEntity );
		
		pEntity->ApplyAbsVelocityImpulse( ( BodyDirection2D() * 400 ) + Vector( 0, 0, 200 ) );

		if ( !pEntity->IsAlive() && GetEnemy() == pEntity )
		{
			SetEnemy( NULL );
		}

		SetNextAttack( gpGlobals->curtime + 2.0f );
		SetActivity( ACT_ANTLIONGUARD_CHARGE_STOP );

		// We've hit something, so clear our miss count
		m_iChargeMisses = 0;
		return false;
	}

	// Hit something we don't hate. If it's not moveable, crash into it.
	if ( pEntity->GetMoveType() == MOVETYPE_NONE || pEntity->GetMoveType() == MOVETYPE_PUSH )
		return true;

	// If it's a vphysics object that's too heavy, crash into it too.
	if ( pEntity->GetMoveType() == MOVETYPE_VPHYSICS )
	{
		IPhysicsObject *pPhysics = pEntity->VPhysicsGetObject();
		if ( pPhysics )
		{
			// If the object is being held by the player, knock it out of his hands
			if ( pPhysics->GetGameFlags() & FVPHYSICS_PLAYER_HELD )
			{
				Pickup_ForcePlayerToDropThisObject( pEntity );
				return false;
			}

			if ( (!pPhysics->IsMoveable() || pPhysics->GetMass() > VPhysicsGetObject()->GetMass() * 0.5f ) )
				return true;
		}
	}

	return false;
}*/

        public bool HandleChargeImpact(Vector3 vecImpact, Transform entity)
        {
            if (entity == null || entity.gameObject.layer == groundLayer)
            {
                // Robin: Due to some of the finicky details in the motor, the guard will hit
                //		  the world when it is blocked by our enemy when trying to step up 
                //		  during a moveprobe. To get around this, we see if the enemy's within
                //		  a volume in front of the guard when we hit the world, and if he is,
                //		  we hit him anyway.
                EnemyIsRightInFrontOfMe(ref entity);

                // Did we manage to find him? If not, increment our charge miss count and abort.
                if (entity == null || entity.gameObject.layer == groundLayer)
                {
                    SetTempVariable(gameObject.GetInstanceID() + "_i_chargeMisses", GetTempVariable<int>(gameObject.GetInstanceID() + "_i_chargeMisses") + 1);
                    return true;
                }
            }

            // Hit anything we don't like
            GNPC gnpc = entity.GetComponent<GNPC>();
            if (gnpc != null || entity.transform.root == GlobalGorillaTransform.root)
            {
                PlaySound(Shove, false, false);

                animator.Play("ChargeHit", 2);

                ChargeDamage(entity);

                if (entity.transform.root == GlobalGorillaTransform.root)
                {
                    GTHealth.Instance.DoLaunch(transform.forward * 8f + Vector3.up * 12f);
                }
                else
                {
                    Rigidbody rb = entity.GetComponent<Rigidbody>();
                    if (rb != null)
                    {
                        Vector3 impulse = new Vector3(BodyDirection2D().x, 2f, BodyDirection2D().y) * 2f;
                        rb.AddForce(impulse, ForceMode.Impulse);
                    }
                    else
                    {
                        NavMeshAgent navAgent = entity.GetComponent<NavMeshAgent>();
                        if (navAgent != null)
                        {
                            navAgent.velocity += new Vector3(BodyDirection2D().x, 2f, BodyDirection2D().y) * 2f;
                        }
                    }
                }

                if ((gnpc != null && gnpc.IsDead) || (entity.transform.root == GlobalGorillaTransform.root && GTHealth.Instance.currentHealth <= 0))
                {
                    if (currentTarget != null && (entity == currentTarget || entity.transform.root == currentTarget))
                    {
                        currentTarget = null;
                    }
                }

                SetTempVariable(gameObject.GetInstanceID() + "_i_chargeMisses", 0);
                return false;
            }

            if (entity.gameObject.layer == groundLayer)
                return true;

            // Hit something we don't hate. If it's not moveable, crash into it.
            Rigidbody entityRb = entity.GetComponent<Rigidbody>();
            if (entityRb == null || entityRb.isKinematic)
                return true;

            // If it's a vphysics object that's too heavy, crash into it too.
            if (entityRb.mass > 50)
                return true;

            return false;
        }

        public void Melee()
        {
            if (currentTarget == null)
                return;
            if (!canMove)
                return;
            canMove = false;
            canRotateHead = false;
            canRotate = false;

            PlaySounds(Anger, true);
            animator.CrossFade("Shove", 0.09f);

            if (layerWeightCoroutine != null)
                StopCoroutine(layerWeightCoroutine);
            layerWeightCoroutine = StartCoroutine(FadeLayerWeight(1, 0f, 0.1f));

            this.DelayedAction(0.30f, () => {
                if (currentTarget != null && currentTarget.transform.position.isCloseTo(transform.position, 1.8f))
                {
                    PlaySound(Shove, false, false);
                    ChargeDamage(currentTarget);
                }
                if (layerWeightCoroutine != null)
                    StopCoroutine(layerWeightCoroutine);
                layerWeightCoroutine = StartCoroutine(FadeLayerWeight(1, 1f, 2f));
            });

            this.DelayedAction(1.77f, () =>
            {
                canMove = true;
                canRotateHead = true;
                canRotate = true;

                ResetAnimations();
            });
        }


        private IEnumerator FadeLayerWeight(int layerIndex, float targetWeight, float duration)
        {
            float startWeight = animator.GetLayerWeight(layerIndex);
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                animator.SetLayerWeight(layerIndex, Mathf.Lerp(startWeight, targetWeight, t));
                yield return null;
            }
            animator.SetLayerWeight(layerIndex, targetWeight);
        }

        public void ChargeDamage(Transform entity)
        {
            if (entity == null)
                return;

            bool areWeAnNPC = entity.GetComponent<GNPC>() != null;

            if (areWeAnNPC)
            {
                GNPC gnpc = entity.GetComponent<GNPC>();
                gnpc.TakeDamage(250f, "Antlion Guard");
            }
            else
            {
                GTHealth.Instance.Damage(70f, GTHealth.DamageType.Slash, "Antlion Guard");
                GTHealth.Instance.DoLaunch(transform.forward * 8f + Vector3.up * 12f);
            }
        }

        bool EnemyIsRightInFrontOfMe(ref Transform pEntity)
        {
            if (currentTarget == null)
                return false;
            // simple dot product check to see if the enemy is in front of us
            Vector3 toEnemy = (currentTarget.position - transform.position).normalized;
            float dot = Vector3.Dot(transform.forward, toEnemy);
            if (dot > 0.5f) 
            {
                pEntity = currentTarget;
                return true;
            }

            return false;
        }


        /* void CNPC_AntlionGuard::ImpactShock( const Vector &origin, float radius, float magnitude, CBaseEntity *pIgnored )
{
	// Also do a local physics explosion to push objects away
	float	adjustedDamage, flDist;
	Vector	vecSpot;
	float	falloff = 1.0f / 2.5f;

	CBaseEntity *pEntity = NULL;

	// Find anything within our radius
	while ( ( pEntity = gEntList.FindEntityInSphere( pEntity, origin, radius ) ) != NULL )
	{
		// Don't affect the ignored target
		if ( pEntity == pIgnored )
			continue;
		if ( pEntity == this )
			continue;

		// UNDONE: Ask the object if it should get force if it's not MOVETYPE_VPHYSICS?
		if ( pEntity->GetMoveType() == MOVETYPE_VPHYSICS || ( pEntity->VPhysicsGetObject() && pEntity->IsPlayer() == false ) )
		{
			vecSpot = pEntity->BodyTarget( GetAbsOrigin() );
			
			// decrease damage for an ent that's farther from the bomb.
			flDist = ( GetAbsOrigin() - vecSpot ).Length();

			if ( radius == 0 || flDist <= radius )
			{
				adjustedDamage = flDist * falloff;
				adjustedDamage = magnitude - adjustedDamage;
		
				if ( adjustedDamage < 1 )
				{
					adjustedDamage = 1;
				}

				CTakeDamageInfo info( this, this, adjustedDamage, DMG_BLAST );
				CalculateExplosiveDamageForce( &info, (vecSpot - GetAbsOrigin()), GetAbsOrigin() );

				pEntity->VPhysicsTakeDamage( info );
			}
		}
	}
}
*/
        public void ImpactShock(Vector3 origin, float radius, float magnitude, Transform ignored)
        {
            Collider[] colliders = Physics.OverlapSphere(origin, radius, groundLayer);
            foreach (Collider collider in colliders)
            {
                if (collider.transform == ignored || collider.transform == transform)
                    continue;
                Rigidbody rb = collider.attachedRigidbody;
                if (rb != null && !rb.isKinematic)
                {
                    Vector3 vecSpot = collider.ClosestPoint(origin);
                    float flDist = Vector3.Distance(origin, vecSpot);
                    if (radius == 0 || flDist <= radius)
                    {
                        float falloff = 1.0f / 2.5f;
                        float adjustedDamage = magnitude - (flDist * falloff);
                        adjustedDamage = Mathf.Max(adjustedDamage, 1f);
                        Vector3 forceDirection = (vecSpot - origin).normalized;
                        Vector3 force = forceDirection * adjustedDamage;
                        rb.AddForce(force, ForceMode.Impulse);
                    }
                }
            }
        }

        public float lastLookCheck = 0f;
        public float lookDelay = 1f;

        public override Transform Look()
        {
            if (Time.time - lastLookCheck < lookDelay)
                return null;
            lastLookCheck = Time.time;

            if (isCharging)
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
            // also check for player, player is mainly a priority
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

        public override string GetCurrentState()
        {
            return state.ToString();
        }

        public override void HandleForceChangeState(string newState)
        {
            state = (State)Enum.Parse(typeof(State), newState);
        }

        protected override void HandleStateChange()
        {

        }

        protected override void OnDie()
        {
            StopAllCoroutines();
            PlaySounds(Die, true, false);
            animator.CrossFade("Death", 0.1f);
            // fade out the layer weight
            if (layerWeightCoroutine != null)
                StopCoroutine(layerWeightCoroutine);
            layerWeightCoroutine = StartCoroutine(FadeLayerWeight(1, 0f, 2f));
        }

        protected override void Think()
        {
            if (isCharging)
                return;
            Look();

            AIUpdate();
        }

        public float lastCharge = 0f;
        public float chargeCooldown = 3f;

        public void AIUpdate()
        {
            switch(state)
            {
                case State.Idle:
                    if (currentTarget != null)
                    {
                        state = State.Hunting;
                    }
                    break;
                case State.Hunting:
                    if (currentTarget != null)
                    {
                        if (!canMove || isCharging)
                            return;
                        float distance = Vector3.Distance(transform.position, currentTarget.position);
                        if (distance < 1.8f)
                        {
                            Melee();
                        }
                        else if ((distance < ANTLIONGUARD_CHARGE_MIN || distance > ANTLIONGUARD_CHARGE_MAX) && Time.time - lastCharge > chargeCooldown)
                        {
                            SetDestination(currentTarget.position, MoveType.Run, FollowPathType.LookAtTarget);
                        }
                        else
                        {
                            // within charge range, check if we can charge
                            if (ShouldCharge(transform.position, currentTarget.position, true, true) && EnemyIsRightInFrontOfMe(ref currentTarget))
                            {
                                lastCharge = Time.time;
                                StartCharging();
                            }
                            else
                            {
                                SetDestination(currentTarget.position, MoveType.Run, FollowPathType.LookAtTarget);
                            }
                        }
                    }
                    else
                    {
                        state = State.Idle;
                    }
                    break;
            }
        }

        public override void TakeDamage(float damage)
        {
            OnTakeDamage(damage);
            base.TakeDamage(damage);
        }

        public override void TakeDamage(float damage, string damager)
        {
            OnTakeDamage(damage);
            base.TakeDamage(damage, damager);
        }

        public override void TakeDamage(float damage, GTHealth.DamageType type, string damager)
        {
            OnTakeDamage(damage);
            base.TakeDamage(damage, type, damager);
        }

        public override void TakeDamage(float damage, GTHealth.DamageType type, Vector3 hitPoint, Vector3 normalHit)
        {
            OnTakeDamage(damage);
            base.TakeDamage(damage, type, hitPoint, normalHit);
        }

        public override void TakeDamage(float damage, GTHealth.DamageType type)
        {
            OnTakeDamage(damage);
            base.TakeDamage(damage, type);
        }

        public override void TakeDamage(float damage, GTHealth.DamageType type, Vector3 hitPoint, Vector3 normalHit, string damager)
        {
            OnTakeDamage(damage);
            base.TakeDamage(damage, type, hitPoint, normalHit, damager);
        }

        public void OnTakeDamage(float damage)
        {
            if (isDead)
            {
                return;
            }
            if(damage > 40)
            {
                PlaySounds(Die, true); // dont ask why its die, idk
                // if charging, stop
                if (isCharging)
                {
                    isCharging = false;
                    StopCoroutine(ChargeHandler());
                }
                canMove = false;
                string[] animNames = new string[] { "PhysHitFL", "PhysHitFR", "PhysHitRL", "PhysHitRR" };
                string animName = animNames[UnityEngine.Random.Range(0, animNames.Length)];
                animator.CrossFade(animName, 0.07f);
                this.DelayedAction(2.33f, () =>
                {
                    canMove = true;
                });
            }
        }

        public override Color GetBloodColor()
        {
            // B5FF00
            return new Color(0.71f, 1f, 0f);
        }
    }
}
