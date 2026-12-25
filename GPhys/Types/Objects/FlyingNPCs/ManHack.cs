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
using Photon.Voice;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using UnityEngine;
using static GPhys.Types.Objects.FloorTurret;
using Quaternion = UnityEngine.Quaternion;
using Vector3 = UnityEngine.Vector3;

namespace GPhys.Types.Objects.FlyingNPCs
{
    public class ManHack : GNPC
    {
        public override string NpcClass => "Combine";
        public Transform currentTarget;

        public ParticleLight Eye1;
        public ParticleLight Eye2;

        public const float pitch_dist1 = 512 * 0.019f; // 9.728
        public const float min_pitch1 = 1;
        public const float max_pitch1 = 1.60f;
        public const float water_pitch1 = 0.85f;
        public const float volume1 = 0.55f;

        public const float pitch_dist2 = 400 * 0.019f; // 7.6
        public const float min_pitch2 = 0.85f;
        public const float max_pitch2 = 1.90f;
        public const float water_pitch2 = 0.90f;

        public const float manhack_max_speed = 500 * 0.019f; // 9.5
        public const float manhack_burst_speed = 650 * 0.019f; // 12.35
        public const float manhack_npc_burst_speed = 800 * 0.019f; // 15.2

        public const float charge_min_dist = 200 * 0.019f; // 3.8

        public const float manhack_smash_time = 0.35f; // seconds after a physcannon throw during which an impact can still kill it

        public const float max_loiter_dist_sqr = 144; // 12 units

        public Vector3 m_vForceVelocity = Vector3.zero;

        public Vector3 m_vTargetBanking = Vector3.zero;
        public Vector3 m_vForceMoveTarget = Vector3.zero;
        public float m_fForceMoveTime = 0f;
        public Vector3 m_vSwarmMoveTarget = Vector3.zero;
        public float m_fSwarmMoveTime = 0f;
        public float m_fEnginePowerScale = 1f;

        public float m_flNextEngineSoundTime = 0f;
        public float m_flEngineStallTime = 0f;
        public float m_flNextBurstTime = 0f;
        public float m_flWaterSuspendTime = 0f;
        public int m_nLastSpinSound = 0;

        // death
        public float m_fSparkTime = 0f;
        public float m_fSmokeTime = 0f;

        public bool m_bDirtyPitch = false;
        public bool m_bGib = false;
        public bool m_bHeld = false;

        public bool m_bHeldByPhyscannon = false;

        public bool m_bHackedByAlyx = false;
        public Vector3 m_vecLoiterPosition = Vector3.zero;
        public float m_fTimeNextLoiterPulse = 0f;

        public float m_flBumpSuppressTime = 0f;

        public bool m_bBladesActive = false;
        public float m_flBladeSpeed = 0f;
        public bool m_bIgnoreClipbrushes = false;
        public GameObject m_hSmokeTrail = null;

        public int m_iPanel;

        public int m_nLastWaterLevel = 0;
        public bool m_bDoSwarmBehavior = false;
        public float m_nEnginePitch1 = 1f;
        public float m_nEnginePitch2 = 1f;
        public float m_flEnginePitch1Time = 0f;

        public float m_flEnginePitch2Time = 0f;

        // physics influence
        public GameObject m_hPhysicsAttacker = null;
        public float m_flLastPhysicsInfluenceTime = 0f;

        public float m_flBurstDuration = 0f;
        public Vector3 m_vecBurstDirection = Vector3.zero;
        public bool m_bShowingHostile = false;

        public Animator animator = null;
        public Rigidbody rb = null;

        public AudioSource flyLoop1;
        public AudioSource flyLoop2;

        public Vector3 m_vCurrentBanking = Vector3.zero;
        public Vector3 m_vNoiseMod = Vector3.zero;

        public float m_fHeadYaw;

        private float bankResponse = 8f;
        private float maxBankRoll = 35f;   // around forward axis (z in local euler when looking forward)
        private float maxBankPitch = 20f;  // nose up/down
        private float rotLerpSpeed = 5f;
        private float minSpeedForBank = 0.15f;

        private float _sliceTrackUntil = 0f;

        private AnimationCurve turnOvershootCurve = new AnimationCurve(
            new Keyframe(0f, 0f, 1.8f, 1.8f),
            new Keyframe(0.60f, 1.08f, 0f, 0f),
            new Keyframe(1f, 1f, 0f, 0f)
        );
        private float turnResponse = 80f;
        private float turnOvershootDegrees = 25f;
        private Vector3 _bankSmoothed;
        private float _turnProgress01;
        private float _turnStartYaw;
        private float _turnTargetYaw;
        private bool _turnActive;

        protected override void Start()
        {
            maxHealth = 25f;
            currentHealth = maxHealth;

            m_vForceVelocity = Vector3.zero;
            m_vTargetBanking = Vector3.zero;
            m_bDirtyPitch = true;
            m_nLastWaterLevel = 0;
            m_nEnginePitch1 = -1;
            m_nEnginePitch2 = -1;
            m_flEnginePitch1Time = 0;
            m_flEnginePitch1Time = 0;
            m_bDoSwarmBehavior = true;
            m_flBumpSuppressTime = 0;
            m_fSmokeTime = 0;
            m_fSparkTime = 0;
            m_flNextEngineSoundTime = Time.time;
            m_flWaterSuspendTime = Time.time;
            m_flEngineStallTime = Time.time;
            m_fForceMoveTime = Time.time;
            m_vForceMoveTarget = transform.position;
            m_fSwarmMoveTime = Time.time;
            m_vSwarmMoveTarget = transform.position;
            m_nLastSpinSound = -1;
            m_flNextBurstTime = Time.time;
            ToggleBladeBlur(true);
            m_bHeld = false;
            m_bHackedByAlyx = false;

            m_fHeadYaw = transform.eulerAngles.y;
            _turnStartYaw = m_fHeadYaw;
            _turnTargetYaw = m_fHeadYaw;
            _turnProgress01 = 1f;
            _turnActive = false;

            animator = GetComponentInChildren<Animator>();
            rb = GetComponent<Rigidbody>();
            rb.constraints = RigidbodyConstraints.FreezeRotation;
            var child = transform.GetChild(0);
            var audio = child.gameObject.SplitEmitters();
            flyLoop1 = audio.Length > 0 ? audio[0] : null;
            flyLoop2 = audio.Length > 1 ? audio[1] : null;

            if (flyLoop1 != null)
            {
                flyLoop1.clip = PrecacheAsset<AudioClip>("mh_engine_loop1");
                flyLoop1.loop = true;
                flyLoop1.playOnAwake = false;
                flyLoop1.spatialBlend = 1f;
                flyLoop1.volume = volume1;
                if (flyLoop1.clip != null && !flyLoop1.isPlaying) flyLoop1.Play();
            }

            if (flyLoop2 != null)
            {
                flyLoop2.clip = PrecacheAsset<AudioClip>("mh_engine_loop2");
                flyLoop2.loop = true;
                flyLoop2.playOnAwake = false;
                flyLoop2.spatialBlend = 1f;
                flyLoop2.volume = 0f;
                if (flyLoop2.clip != null && !flyLoop2.isPlaying) flyLoop2.Play();
            }

            StartEngine(true);
            base.Start();

            Eye1 = this.FindBone("Light").AddComponent<ParticleLight>();
            Eye2 = this.FindBone("Light2").AddComponent<ParticleLight>();
            SetColourOfEyes(Color.red);
        }

        public override Color GetBloodColor()
        {
            return Color.white;
        }

        public override float GetBloodAlpha()
        {
            return 0f;
        }

        public void SetColourOfEyes(Color colour)
        {
            if (Eye1 == null || Eye2 == null)
                return;
            Eye1.SetColour(colour);
            Eye2.SetColour(colour);
            Eye1.SetIntensity(1.0f);
            Eye2.SetIntensity(1.0f);
        }

        public void ToggleBladeBlur(bool enabled)
        {
            // flip
            this.FindBone("ManhackBladeBlur_Reference").gameObject.SetActive(enabled);
            this.FindBone("ManhackBladeBlur_Reference").gameObject.GetComponent<AudioSource>().enabled = enabled;
            this.FindBone("ManhackBlade_Reference").gameObject.SetActive(!enabled);
        }

        public override string GetCurrentState()
        {
            return currentTarget != null ? "Chasing" : "Idle";
        }

        public override void HandleForceChangeState(string newState)
        {

        }

        protected override void HandleStateChange()
        {
        }

        public void OnCollisionEnter(Collision col)
        {
            if (IsNetworkReplica) return;
            Log.Info("Manhack collided with: " + col.gameObject.name);
            if (col.gameObject.transform.root == GlobalGorillaTransform.root)
            {
                Slice(GlobalGorillaTransform, 1.0f);
                return;
            }
            if (col.transform.root.gameObject.TryGetComponent<GNPC>(out GNPC g))
            {
                Slice(g.transform, 1.0f);
                return;
            }

            if ((groundLayer.value & (1 << col.gameObject.layer)) == 0)
                return;

            if (rb == null)
                return;

            Log.Info("Manhack collided with ground: " + col.gameObject.name);

            ContactPoint contact = col.contacts[0];
            Vector3 normal = contact.normal;

            Quaternion rotation = Quaternion.LookRotation(normal);
            this.EmitSound("grind" + RandomInt(1, 5));
            if (HL2FXLibrary.Ready) HL2FXLibrary.Instance.SparkFan(contact.point, ((normal + rb.velocity.normalized) * .5f).normalized);
            else SpawnRic(transform.position, rotation, false);

            // how fast we're going
            Vector3 currentVelocity = rb.velocity;
            float speed = currentVelocity.magnitude;
            if (speed <= 0.001f)
                return;

            Vector3 moveDir = currentVelocity.normalized;
            Vector3 reflected = Vector3.Reflect(moveDir, normal);
            rb.velocity = reflected * speed * 0.5f;
        }

        public void Slice(Transform target, float flInterval)
        {
            if (target.GetComponent<ManHack>() != null) return;
            if (isInWater() && target == GlobalGorillaTransform)
                return;

            if (IsHeldByPhyscannon())
            {
                if (target == GlobalGorillaTransform)
                    return;
            }

            float flDamage = 20f * flInterval;
            if (target == GlobalGorillaTransform) flDamage *= 2f;

            // held manhacks do more damage. dont hold the manhack
            if (IsHeldByPhyscannon())
            {
                flDamage = 100.0f * flInterval;
            }
            else if (target.TryGetComponent<GNPC>(out GNPC g) && HasPhysicsAttacker(manhack_smash_time))
            {
                flDamage = 70.0f;
            }
            else if (target.TryGetComponent<GNPC>(out GNPC g2) && g2.NpcClass == "Combine")
            {
                flDamage *= 6.0f;
            }

            if (flDamage < 1.0f)
            {
                flDamage = 1.0f;
            }

            if (target.TryGetComponent<GNPC>(out GNPC npc))
            {
                npc.TakeDamage(flDamage, "ManHack");
            }
            else if (target == GlobalGorillaTransform)
            {
                GTHealth.Instance.Damage(flDamage, "ManHack");
            }

            // no blood in a turret.
            if (npc && !BulletDecals.CanBleed(npc) && HL2FXLibrary.Ready)
                HL2FXLibrary.Instance.SparkFan(transform.position, (transform.position - target.position).normalized);
            else BloodSystem.SplashBlood(transform.position, 1f);
            this.EmitSound("grind_flesh" + RandomInt(1, 3));

            ComputeSliceBounceVelocity(target, target.position);
            _sliceTrackUntil = Time.time + 0.35f; // keep tracking for a moment after a bounce
            // look a little bit to our right so we swing back
            LookAt(transform.position + transform.right * 0.5f);
            StopBurst(true);
        }

        public void ComputeSliceBounceVelocity(Transform hitEntity, Vector3 hitPoint)
        {
            Vector3 away = (transform.position - hitEntity.position).normalized;
            Vector3 currentVelocity = rb.velocity;
            float speed = currentVelocity.magnitude;
            Vector3 newVelocity = away * speed * 3f;
            // flatten
            newVelocity.y = 0f;
            rb.AddForce(newVelocity, ForceMode.VelocityChange);
        }

        public override bool DeflectProjectiles() => true;

        protected override void OnDie()
        {
            EmitSound(transform.position, "mh_gib");
            SpawnRic(transform.position, default, false);
            Gib();
        }

        public override void Gib()
        {
            Transform form = transform.FindBone("giblets");
            form.gameObject.SetActive(true);
            form.SetParent(null);
            Rigidbody[] rb = form.GetComponentsInChildren<Rigidbody>();
            for (int i = 0; i < rb.Length; i++)
            {
                rb[i].linearVelocity = this.rb.linearVelocity;
                SpawnRic(rb[i].position, default, false);
            }
            Destroy(gameObject);
        }

        public void PlayFlySound()
        {
            float flEnemyDist = currentTarget != null
                ? (GetAbsOrigin() - currentTarget.position).magnitude
                : float.MaxValue;

            if (m_flWaterSuspendTime > Time.time)
            {
                if (m_bDirtyPitch)
                {
                    m_nEnginePitch1 = water_pitch1;
                    m_flEnginePitch1Time = Time.time + 0.5f;
                    m_nEnginePitch2 = water_pitch2;
                    m_flEnginePitch2Time = Time.time + 0.5f;
                    m_bDirtyPitch = false;
                }
            }
            else if (currentTarget != null && !IsDead)
            {
                if (flEnemyDist < pitch_dist1)
                {
                    float distFactor1 = Mathf.Min(1f, 1f - flEnemyDist / pitch_dist1);
                    float distFactor2 = Mathf.Min(1f, 1f - flEnemyDist / pitch_dist2);

                    m_nEnginePitch1 = min_pitch1 + ((max_pitch1 - min_pitch1) * distFactor1);
                    m_flEnginePitch1Time = Time.time + 0.1f;
                    m_nEnginePitch2 = min_pitch2 + ((max_pitch2 - min_pitch2) * distFactor2);
                    m_flEnginePitch2Time = Time.time + 0.1f;

                    m_bDirtyPitch = true;
                }
                else if (m_bDirtyPitch)
                {
                    m_nEnginePitch1 = min_pitch1;
                    m_flEnginePitch1Time = Time.time + 0.1f;
                    m_nEnginePitch2 = min_pitch2;
                    m_flEnginePitch2Time = Time.time + 0.2f;
                    m_bDirtyPitch = false;
                }
            }
            else if (!IsDead && m_bDirtyPitch)
            {
                m_nEnginePitch1 = min_pitch1;
                m_flEnginePitch1Time = Time.time + 0.1f;
                m_nEnginePitch2 = min_pitch2;
                m_flEnginePitch2Time = Time.time + 0.2f;
                m_bDirtyPitch = false;
            }

            if (flyLoop1 != null)
            {
                flyLoop1.pitch = m_nEnginePitch1;
                if (!flyLoop1.isPlaying && flyLoop1.clip != null) flyLoop1.Play();
            }

            if (flyLoop2 != null)
            {
                flyLoop2.pitch = m_nEnginePitch2;
                if (!flyLoop2.isPlaying && flyLoop2.clip != null) flyLoop2.Play();
            }
        }

        protected override void Think()
        {
            if (m_flWaterSuspendTime > Time.time)
            {
                // stuck in water!

                // reduce engine power so it lifts out of the water slowly
                m_fEnginePowerScale = 0.75f;
            }

            if (isInWater())
            {
                if (!isDead)
                {
                    if (Time.time - m_flWaterSuspendTime > 2.0)
                    {
                        m_flWaterSuspendTime = Time.time + 1.0f;
                    }
                }
            }
            else
            {
                m_flWaterSuspendTime = 0.0f;
            }

            Look();
        }

        public void UpdatePanels()
        {
            float panelPosition = animator.GetFloat("Panels");

            if (m_bShowingHostile)
            {
                panelPosition = 1f;
            }
            else
            {
                panelPosition = Mathf.MoveTowards(panelPosition, 0.0f, Time.deltaTime * 25.0f);
            }

            // TODO TAKEN: From the hl2 source code it says "If we're going to have all these be equal, there's no need for 4 poses.."
            // I took that into accountability and merged all of them into one! Yay :3
        }

        public void ShowHostile(bool hostile)
        {
            if (m_bShowingHostile == hostile)
                return;

            m_bShowingHostile = hostile;

            if (hostile)
            {
                this.EmitSound("rm_rmine_blades_out" + RandomInt(1, 3));
                m_iPanel = 1;
            }
            else
            {
                this.EmitSound("rm_rmine_blades_in" + RandomInt(1, 3));
                m_iPanel = 0;
            }
        }

        public void StartBurst(Vector3 vecDirection)
        {
            if (m_flBurstDuration > Time.time)
            {
                return;
            }

            Log.Info("Manhack starting burst towards: " + vecDirection);

            ShowHostile(true);

            // no more burst attacks for a couple of seconds
            m_flNextBurstTime = Time.time + 2f;
            m_flBurstDuration = Time.time + 1f;

            // remember where we were headed and for how long
            m_vecBurstDirection = vecDirection;
        }

        public void StopBurst(bool bInterruptSchedule = false)
        {
            if (m_flBurstDuration < Time.time)
            {
                return;
            }

            Log.Info("Manhack stopping burst");

            ShowHostile(false);

            // stop the burst timers
            m_flNextBurstTime = Time.time + 2f;
            m_flBurstDuration = Time.time - 0.1f;

            if (bInterruptSchedule)
            {
                // we dont have a schedule system sooo lets just wait it out >:3
                //SetNextThink(Time.time + 0.1f);
                // wait, im too nervous to do tat >.<
            }
        }

        public int MeleeAttack1Conditions(float flDot, float flDist)
        {
            if (currentTarget == null) return 0;

            float flMaxDist = 45;
            float flMinDist = 24;
            bool isEnemyInVehicle = currentTarget == GlobalGorillaTransform ? GPhysGorTag.isInVehicle : false;

            if (currentTarget == globalDisableThinking && isEnemyInVehicle)
            {
                flMaxDist = 0;
                flMinDist = 200.0f * 0.019f; // 3.8
            }

            if (flDist > flMaxDist)
            {
                return 45; // COND_TOO_FAR_TO_ATTACK
            }

            if (flDist < flMinDist)
            {
                return 44; // COND_TOO_CLOSE_TO_ATTACK
            }


            // ignore z when the enemy is in a vehicle
            if (isEnemyInVehicle)
            {
                return 26; // COND_CAN_MELEE_ATTACK1
            }

            // assumes this check is about the current enemy
            // for the manhack's special condition
            float deltaZ = GetAbsOrigin().z - currentTarget.position.z;
            if ((deltaZ > 12.0f) || (deltaZ < -24.0f))
            {
                return 44; // COND_TOO_CLOSE_TO_ATTACK
            }

            return 26; // COND_CAN_MELEE_ATTACK1
        }

        public void SetEyeState(int state)
        {
            switch (state)
            {
                case 0:
                    SetColourOfEyes(new Color(255, 128, 0));

                    this.EmitSound("scanner_siren2", 0.80f, RandomFloat(1.45f, 1.50f));
                    break;
                case 1:
                    if (m_bHackedByAlyx)
                    {
                        SetColourOfEyes(new Color(0, 255, 0));
                    }
                    else
                    {
                        SetColourOfEyes(new Color(255, 0, 0));
                    }
                    break;
                default:
                    Eye1.SetIntensity(0.0f);
                    Eye2.SetIntensity(0.0f);
                    break;
            }
        }

        public void Update()
        {
            if (IsNetworkReplica) return;
            // update the panels
            if (animator != null)
            {
                // move towards
                float target = m_iPanel;
                float current = animator.GetFloat("Panels");
                animator.SetFloat("Panels", Mathf.MoveTowards(current, target, Time.deltaTime * 5f));
            }
        }

        public bool isInWater()
        {
            GPhysWaterVolume[] waterVols = Plugin.Instance.allWaterVolumes.ToArray();
            for (int i = 0; i < waterVols.Length; i++)
            {
                if (waterVols[i].IsPointInsideXZ(transform.position))
                {
                    m_nLastWaterLevel = waterVols[i].GetSurfaceY() - transform.position.y > 0 ? 1 : 0;
                    return true;
                }
            }
            return false;
        }
        public float GetMaxEnginePower()
        {
            if (m_bHackedByAlyx)
            {
                return 2.0f;
            }

            return 1.0f;
        }
        // valve never let you BE the manhack. so here, little treat
        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            if (reload) return false;
            var target = PossessionAimVictim(aim, 1.6f);
            if (!target) return false;
            RetroPlayerTargets.DamageTarget(target, 20f, GTHealth.DamageType.Slash, "Manhack", this);
            return true;
        }

        private void FixedUpdate()
        {
            if (IsNetworkReplica) return;
            if (IsDead || isBeingMindControlled) return;
            OverrideMove(Time.fixedDeltaTime);
            Vector3 lookTargetPos =
    (currentTarget != null && Time.time < _sliceTrackUntil)
        ? currentTarget.position
        : (currentTarget != null
            ? currentTarget.position
            : transform.position + rb.linearVelocity * 10f);

            UpdateTargetBanking(lookTargetPos);
            ApplyBankedRotation(Time.fixedDeltaTime);
        }

        protected internal override bool DrivePossessedFlight(Vector3 input, Vector3 forward, bool sprint)
        {
            if (!rb) return false;
            float dt = Time.fixedDeltaTime;
            if (Time.time >= m_flEngineStallTime)
            {
                float acceleration = (sprint ? 8.5f : 5.7f) * m_fEnginePowerScale;
                MoveInDirection(dt, input, acceleration, acceleration, .3f);
                TurnHeadToTarget(dt, transform.position + forward);
            }
            UpdateTargetBanking(transform.position + forward);
            ApplyBankedRotation(dt);
            return true;
        }
        private void ApplyBankedRotation(float dt)
        {
            Vector3 v = rb.linearVelocity;
            Vector3 planarV = new Vector3(v.x, 0f, v.z);

            Vector3 forward = planarV.sqrMagnitude > (minSpeedForBank * minSpeedForBank)
                ? planarV.normalized
                : transform.forward;


            if(currentTarget != null)
            {
                // foward to target
                forward = (currentTarget.position - transform.position).normalized;
            }

            Quaternion baseRot = Quaternion.LookRotation(forward, Vector3.up);

            Vector3 localVelocity = transform.InverseTransformDirection(rb.velocity);
            float forwardPitch = Mathf.Clamp(localVelocity.z * maxBankPitch, -maxBankPitch, maxBankPitch);
            float desiredPitch = forwardPitch;
            float desiredRoll = Mathf.Clamp(-m_vTargetBanking.z, -maxBankRoll, maxBankRoll);

            _bankSmoothed.x = Mathf.Lerp(_bankSmoothed.x, desiredPitch, 1f - Mathf.Exp(-bankResponse * dt));
            _bankSmoothed.z = Mathf.Lerp(_bankSmoothed.z, desiredRoll, 1f - Mathf.Exp(-bankResponse * dt));

            Quaternion bankOffset = Quaternion.Euler(_bankSmoothed.x, 0f, _bankSmoothed.z);
            Quaternion targetRot = baseRot * bankOffset;

            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, 1f - Mathf.Exp(-rotLerpSpeed * dt));
        }

        private void UpdateTargetBanking(Vector3 targetWorldPos)
        {
            Vector3 toTarget = targetWorldPos - transform.position;
            Vector3 toTargetPlanar = new Vector3(toTarget.x, 0f, toTarget.z).normalized;

            Vector3 fwd = transform.forward;
            Vector3 fwdPlanar = new Vector3(fwd.x, 0f, fwd.z).normalized;

            if (toTargetPlanar.sqrMagnitude < 0.0001f || fwdPlanar.sqrMagnitude < 0.0001f)
            {
                m_vTargetBanking = Vector3.zero;
                return;
            }

            float signed = Vector3.SignedAngle(fwdPlanar, toTargetPlanar, Vector3.up);

            float t = Mathf.Clamp(signed / 60f, -1f, 1f);

            m_vTargetBanking.z = t * maxBankRoll;           // roll
            m_vTargetBanking.x = -Mathf.Abs(t) * 0.35f * maxBankPitch; // pitch
            m_vTargetBanking.y = 0f;
        }
        public bool IsInEffectiveTargetZone(Transform target)
        {
            if (target == null) return false;

            float ourHeight = WorldSpaceCenter().y;

            float targetBottom = target.position.y;
            float targetTop = target.position.y + 1.0f;

            if (target == GlobalGorillaTransform && GPhysGorTag.isInVehicle)
            {
                targetTop = target.position.y + 1.0f;
            }

            Log.Info($"Manhack height: {ourHeight}, Target bottom: {targetBottom}, Target top: {targetTop}");

            return ourHeight > targetBottom && ourHeight < targetTop;
        }

        public void Loiter()
        {
            if (!m_bHeld)
            {
                // turn m_vecLoiterPosition ffrom dist to sqr
                float distSqr = (GetAbsOrigin() - m_vecLoiterPosition).sqrMagnitude;
                if (distSqr > max_loiter_dist_sqr)
                {
                    Vector3 vecDir = (m_vecLoiterPosition - GetAbsOrigin()).normalized;

                    if (Time.time > m_fTimeNextLoiterPulse)
                    {
                        // apply a pulse of force if we're allowed one right now
                        if (distSqr > max_loiter_dist_sqr * 4.0f)
                        {
                            m_vForceVelocity = vecDir * 12.0f;
                        }
                        else
                        {
                            m_vForceVelocity = vecDir * 6.0f;
                        }
                    }
                    else
                    {
                        m_vForceVelocity = Vector3.zero;
                    }
                }
                else
                {
                    // counteract velocity to slow down
                    m_vForceVelocity = -rb.velocity * 0.5f;
                }
            }
        }
        public void MaintainGroundHeight()
        {
            float ySpeed = rb.velocity.y;
            if (ySpeed > 32.0f) return;

            const float minGroundHeight = 52.0f * 0.019f;
            if (!Physics.Raycast(GetAbsOrigin(), Vector3.down, out RaycastHit hit, minGroundHeight, groundLayer))
                return;

            float speedAdj = Mathf.Max(2f, -ySpeed * 0.12f);
            float heightFactor = 1.0f - (hit.distance / minGroundHeight);
            float weakMultiplier = 0.35f;

            m_vForceVelocity += Vector3.up * (speedAdj * heightFactor * weakMultiplier);
        }

        void StopLoitering() { m_vecLoiterPosition = Vector3.zero; m_fTimeNextLoiterPulse = Time.time; }
        bool IsLoitering() { return m_vecLoiterPosition != Vector3.zero; }
        public bool OverrideMove(float flInterval)
        {
            if (IsLoitering()) Loiter();
            else MaintainGroundHeight();

            bool didSteer = false;

            if (m_fForceMoveTime > Time.time)
            {
                MoveToTarget(flInterval, m_vForceMoveTarget);
                didSteer = true;
            }
            else if (MapPath is { Steering: true })
            {
                FollowAirCorner(flInterval);
                didSteer = true;
            }
            else if (currentTarget != null)
            {
                Vector3 from = WorldSpaceCenter();
                Vector3 to = currentTarget.position - new Vector3(0f, 0.5f, 0f);
                Vector3 dir = to - from;
                float dist = dir.magnitude;

                bool blocked = false;
                if (dist > 0.01f)
                {
                    if (Physics.Raycast(from, dir / dist, out RaycastHit hit, dist, groundLayer))
                    {
                        if (hit.transform != currentTarget)
                        {
                            blocked = true;
                        }
                    }
                    else
                    {
                        blocked = false;
                    }
                }

                MoveToTarget(flInterval, to);
                didSteer = true;
            }
            else if (m_fSwarmMoveTime > Time.time)
            {
                MoveToTarget(flInterval, m_vSwarmMoveTarget);
                didSteer = true;
            }
            else
            {
                var node = GPhys.Types.PathFinder.GetRandomGroundNode();
                if (node != null)
                {
                    Vector3 aboveNode = node.Position + Vector3.up * 5f;
                    if (CanSeePosition(aboveNode))
                    {
                        MoveToTarget(flInterval, aboveNode);
                        didSteer = true;
                    }
                    else
                    {
                        Decelerate(flInterval, 9.5f);
                        m_vTargetBanking = Vector3.zero;
                    }
                }
                else
                {
                    Decelerate(flInterval, 9.5f);
                    m_vTargetBanking = Vector3.zero;
                }
            }

            if (!IsDead)
                MoveExecute(flInterval);

            return didSteer;
        }

        private PathFinder.BestPathResult mapRoute;
        private Transform routeCorner;
        private int routeStep;
        private float nextRouteSearch;

        private readonly RaycastHit[] flightHits = new RaycastHit[32];

        private bool ClearFlight(Vector3 from, Vector3 to)
        {
            if (!Maps.Source.SourceEntityIO.NodeLinkAllows(this, from, to, true)) return false;
            Vector3 delta = to - from;
            if (delta.sqrMagnitude < .0001f) return true;
            var hull = new Vector3(8, 4, 8) * Maps.Source.SourceBsp.Units;
            int hits = Physics.BoxCastNonAlloc(from, hull, delta.normalized, flightHits, Quaternion.identity,
                delta.magnitude, groundLayer, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits; i++)
            {
                var collider = flightHits[i].collider;
                if (collider.transform.IsChildOf(transform)) continue;
                if (SourceMapCanTarget == null || Maps.Source.SourceNavIgnore.Blocks(collider)) return false;
            }
            return true;
        }

        private void FollowAirCorner(float dt)
        {
            if (MapPath.Waiting)
            {
                Decelerate(dt, 9.5f);
                return;
            }
            var from = transform.position;
            var goal = MapPath.Goal;
            if (ClearFlight(from, goal))
            {
                mapRoute = null;
                MoveToTarget(dt, goal);
                return;
            }
            if (routeCorner != MapPath.Node || Time.time >= nextRouteSearch &&
                (mapRoute == null || routeStep >= mapRoute.Path.Count || !ClearFlight(from, mapRoute.Path[routeStep].Position)))
            {
                routeCorner = MapPath.Node;
                nextRouteSearch = Time.time + .5f;
                mapRoute = PathFinder.FindAirRoute(from, goal, ClearFlight);
                routeStep = 0;
            }
            if (mapRoute != null)
            {
                while (routeStep < mapRoute.Path.Count &&
                    (mapRoute.Path[routeStep].Position - from).sqrMagnitude <= MapPath.Tolerance * MapPath.Tolerance)
                    routeStep++;
                if (routeStep < mapRoute.Path.Count &&
                    Maps.Source.SourceEntityIO.NodeLinkAllows(this, from, mapRoute.Path[routeStep].Position, true))
                {
                    MoveToTarget(dt, mapRoute.Path[routeStep].Position);
                    return;
                }
            }
            Decelerate(dt, 9.5f);
        }

        private bool CanSeePosition(Vector3 pos)
        {
            Vector3 from = WorldSpaceCenter();
            Vector3 dir = pos - from;
            float dist = dir.magnitude;
            if (dist < 0.01f) return true;
            if (Physics.Raycast(from, dir / dist, out RaycastHit hit, dist, groundLayer))
            {
                return false;
            }
            return true;
        }

        public void Decelerate(float flInterval, float decay)
        {
            decay = Mathf.Pow(decay, flInterval);
            Vector3 currentVelocity = rb.velocity;
            currentVelocity.x = (decay * currentVelocity.x);
            currentVelocity.y = (decay * currentVelocity.y);
            currentVelocity.z = (decay * currentVelocity.z);
            rb.velocity = currentVelocity;
        }

        public void MoveToTarget(float flInterval, Vector3 vMoveTarget)
        {
            if (flInterval <= 0f || Time.time < m_flEngineStallTime || currentHealth <= 0f)
                return;

            TurnHeadToTarget(flInterval, vMoveTarget);

            Vector3 toTarget = vMoveTarget - transform.position;
            float dist = toTarget.magnitude;
            Vector3 targetDir = dist > 0.0001f ? toTarget / dist : Vector3.zero;

            float myAccel = 300f * 0.019f;
            float myZAccel = myAccel;
            float myDecay = 0.3f;

            float maxAccelThisFrame = dist / flInterval;
            myAccel = Mathf.Min(myAccel, maxAccelThisFrame);
            myZAccel = Mathf.Min(myZAccel, maxAccelThisFrame);

            myAccel *= m_fEnginePowerScale;
            myZAccel *= m_fEnginePowerScale;

            MoveInDirection(flInterval, targetDir, myAccel, myZAccel, myDecay);
        }

        public void MoveInDirection(float flInterval, Vector3 targetDir, float accelXY, float accelZ, float decay)
        {
            decay = Mathf.Pow(decay, flInterval);
            accelXY *= flInterval;
            accelZ *= flInterval;
            Vector3 currentVelocity = rb.velocity;
            currentVelocity.x = (decay * currentVelocity.x + accelXY * targetDir.x);
            currentVelocity.y = (decay * currentVelocity.y + accelXY * targetDir.y);
            currentVelocity.z = (decay * currentVelocity.z + accelZ * targetDir.z);
            rb.velocity = currentVelocity;
        }

        public void TurnHeadToTarget(float flInterval, Vector3 moveTarget)
        {
            Vector3 toTarget = moveTarget - transform.position;
            toTarget.y = 0f;
            if (toTarget.sqrMagnitude < 0.000001f) return;

            float destYaw = VecToYaw(toTarget);
            float deltaToDest = Mathf.DeltaAngle(m_fHeadYaw, destYaw);

            if (!_turnActive || Mathf.Abs(Mathf.DeltaAngle(_turnTargetYaw, destYaw)) > 0.75f)
            {
                _turnStartYaw = m_fHeadYaw;
                _turnTargetYaw = destYaw;
                _turnProgress01 = 0f;
                _turnActive = true;
            }

            float startToTarget = Mathf.DeltaAngle(_turnStartYaw, _turnTargetYaw);
            float maxAbsDelta = Mathf.Max(0.001f, Mathf.Abs(startToTarget));
            float normDelta = Mathf.Clamp01(Mathf.Abs(deltaToDest) / maxAbsDelta);

            _turnProgress01 = Mathf.MoveTowards(_turnProgress01, 1f, turnResponse * flInterval);

            float curve01 = turnOvershootCurve.Evaluate(_turnProgress01);
            float overshoot = Mathf.Sign(startToTarget) * turnOvershootDegrees * normDelta * (1f - _turnProgress01);
            float curvedTarget = Mathf.LerpAngle(_turnStartYaw, _turnTargetYaw, curve01) + overshoot;

            m_fHeadYaw = Mathf.LerpAngle(m_fHeadYaw, curvedTarget, 1f - Mathf.Exp(-60f * flInterval));

            if (_turnProgress01 >= 1f && Mathf.Abs(Mathf.DeltaAngle(m_fHeadYaw, _turnTargetYaw)) < 0.1f)
            {
                m_fHeadYaw = _turnTargetYaw;
                _turnActive = false;
            }
        }

        public float VecToYaw(Vector3 vec)
        {
            if (vec.sqrMagnitude < 0.000001f) return m_fHeadYaw;
            return Mathf.Atan2(vec.x, vec.z) * Mathf.Rad2Deg;
        }

        public float GetHeadTurnRate()
        {
            return currentTarget != null
                ? 1200.0f * 0.019f
                : 700.0f * 0.019f;
        }

        public void MoveExecute(float flInterval)
        {
            Vector3 vCurrentVelocity = rb.velocity;

            if (m_fEnginePowerScale < GetMaxEnginePower() && m_flWaterSuspendTime > Time.time)
            {
                m_fEnginePowerScale += 0.05f;
            }

            float noiseScale = 7.0f;

            if (currentTarget != null)
            {
                float flDist = (GetAbsOrigin() - currentTarget.position).magnitude;

                if (flDist < charge_min_dist)
                {
                    noiseScale = 2.0f;
                }

                if (currentTarget != null && flDist < charge_min_dist * 1.5f && Time.time > m_flNextBurstTime)
                {
                    Vector3 vecCurrentDir = vCurrentVelocity.normalized;
                    Vector3 vecToEnemy = (currentTarget.position - WorldSpaceCenter()).normalized;

                    float flDot = Vector3.Dot(vecCurrentDir, vecToEnemy);

                    if (flDot > 0.5f) 
                    {
                        Vector3 offsetDir = vecToEnemy;
                        Vector3 offsetSpeed = vCurrentVelocity * flDot;

                        offsetDir.z = 0.0f;
                        m_vForceVelocity += (offsetDir * (offsetSpeed.magnitude * 0.45f));

                        StartBurst(vecToEnemy);
                        SetEyeState(1);
                    }
                }

                if (Time.time > m_flBurstDuration)
                {
                    ShowHostile(false);
                }
            }

            rb.linearVelocity = vCurrentVelocity + m_vForceVelocity;
            m_vForceVelocity = Vector3.zero;

            if (!m_bHackedByAlyx || currentTarget != null)
            {
                AddNoiseToVelocity(noiseScale);
            }

            LimitSpeed(200 * 0.019f, ManhackMaxSpeed());

            if (m_flWaterSuspendTime > Time.time)
            {
                rb.velocity = new Vector3(rb.velocity.x, 20.0f * 0.019f, rb.velocity.z);
            }

            // blend out the desired velocity after a physcannon launch
            if (HasPhysicsAttacker(manhack_smash_time) && (!IsHeldByPhyscannon()))
            {
                Vector3 vecCurrentVelocity;
                vecCurrentVelocity = rb.velocity;
                float flLerpFactor = (Time.time - m_flLastPhysicsInfluenceTime) / manhack_smash_time;
                flLerpFactor = Mathf.Clamp(flLerpFactor, 0.0f, 1.0f);
                rb.velocity = Vector3.Lerp(vecCurrentVelocity, m_vForceVelocity, flLerpFactor);
            }

            Quaternion angles = transform.localRotation;
            if (Time.time < m_flEngineStallTime)
            {
                // nothing
            }
            else
            {
                float iRate = 0.5f;
                float timeToUse = flInterval;
                while (timeToUse > 0.0f)
                {
                    m_vCurrentBanking.x = (iRate * m_vCurrentBanking.x) + ((1.0f - iRate) * m_vTargetBanking.x);
                    m_vCurrentBanking.z = (iRate * m_vCurrentBanking.z) + ((1.0f - iRate) * m_vTargetBanking.z);
                    timeToUse -= 0.1f;
                }
                angles.x = m_vCurrentBanking.x;
                angles.z = m_vCurrentBanking.z;
                angles.y = 0.0f;
            }

            if (!IsDead)
            {
                PlayFlySound();
            }
        }

        public void AddNoiseToVelocity(float noiseScale = 1.0f)
        {
            if (m_vNoiseMod.x != 0)
            {
                rb.velocity += new Vector3(noiseScale * Mathf.Sin(m_vNoiseMod.x * Time.time + m_vNoiseMod.x), 0, 0);
            }
            if (m_vNoiseMod.y != 0)
            {
                rb.velocity += new Vector3(0, noiseScale * Mathf.Cos(m_vNoiseMod.y * Time.time + m_vNoiseMod.y), 0);
            }
            if (m_vNoiseMod.z != 0)
            {
                rb.velocity -= new Vector3(0, 0, noiseScale * Mathf.Cos(m_vNoiseMod.z * Time.time + m_vNoiseMod.z));
            }
        }

        public void LimitSpeed(float yFallLimit, float maxSpeed = -1)
        {
            if (maxSpeed < 0f) maxSpeed = m_flBladeSpeed;

            Vector3 v = rb.velocity;
            float mag = v.magnitude;
            if (mag > maxSpeed)
            {
                v = v / mag * maxSpeed;
            }

            if (yFallLimit > 0f && v.y < -yFallLimit)
            {
                v.y = -yFallLimit;
            }

            rb.velocity = v;
        }

        public void ClampMotorForces(ref Vector3 linear, ref Quaternion angular)
        {
            float scale = m_flBladeSpeed / 100f;
            float fscale = 3000 * scale;

            if (m_flEngineStallTime > Time.time)
            {
                linear.x = 0.0f;
                linear.y = 0.0f;
                linear.z = Mathf.Clamp(linear.z, -fscale, fscale < 1200 ? 1200 : fscale);
            }
            else
            {
                linear.x = Mathf.Clamp(linear.x, -fscale, fscale);
                linear.y = Mathf.Clamp(linear.y, -fscale, fscale);
                linear.z = Mathf.Clamp(linear.z, -fscale, fscale < 1200 ? 1200 : fscale);
            }

            angular.x *= scale;
            angular.y *= scale;
            angular.z *= scale;
        }

        public void StartEngine(bool fStartSound)
        {
            if (fStartSound)
            {
                m_nEnginePitch1 = min_pitch1;
                m_flEnginePitch1Time = Time.time;
                m_nEnginePitch2 = min_pitch2;
                m_flEnginePitch2Time = Time.time;
            }

            ToggleBladeBlur(true);

            Vector3 vecVelocity;
            vecVelocity = rb.linearVelocity;
        }

        public float ManhackMaxSpeed()
        {
            if (m_flWaterSuspendTime > Time.time)
            {
                // slower in water!
                return manhack_max_speed * 0.1f;
            }

            if (HasPhysicsAttacker(manhack_smash_time) != null)
            {
                return manhack_npc_burst_speed;
            }

            return SourcePathSpeed > 0 ? SourcePathSpeed : manhack_max_speed;
        }

        public Transform HasPhysicsAttacker(float dt)
        {
            if (IsHeldByPhyscannon() || (Time.time - dt <= m_flLastPhysicsInfluenceTime))
            {
                return GlobalGorillaTransform;
            }
            return null;
        }

        public bool IsHeldByPhyscannon()
        {
            return m_bHeldByPhyscannon;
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
    }
}
