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
using UnityEngine;
using GPhys.Abstracts;
using GPhys.PhysNetwork;
using GPhys.Types.Objects.Extensions;
using System.Collections.Generic;
using UnityEngine.InputSystem;
using UnityEngine.XR;

namespace GPhys.Types.Objects.Vehicles
{
    public class ScoutCar : GVehicle, PhysNetwork.IGPhysObservable
    {
        private const float HU = 0.019f;
        private const float MPS_TO_MPH = 2.2369363f;
        private const float MPH_TO_MPS = 0.44704f;
        private const float LOCK_SPEED = 10f * HU;
        private const float MAX_TRACE_LENGTH = 8192f;
        private const float MAX_GAUSS_CHARGE_TIME = 3f;
        private const float OVERTURNED_EXIT_WAITTIME = 2f;
        private const float JEEP_GUN_SPIN_RATE = 20f;
        private const float CANNON_MAX_UP_PITCH = 20f;
        private const float CANNON_MAX_DOWN_PITCH = 20f;
        private const float CANNON_MAX_LEFT_YAW = 90f;
        private const float CANNON_MAX_RIGHT_YAW = 90f;

        private const float BODY_MASS = 1000f;
        private const float ADD_GRAVITY = 0.5f;
        private const float COUNTER_TORQUE_FACTOR = 0.9f;
        private const float MAX_ANGULAR_VELOCITY = 720f;
        private const float CENTER_X = 0f;
        private const float CENTER_Y = -30f * HU;
        private const float CENTER_Z = 12f * HU;

        private const float ENGINE_HORSEPOWER = 350f;
        private const float ENGINE_MAX_RPM = 4200f;
        private const float ENGINE_MAX_SPEED = 35f;
        private const float ENGINE_MAX_REVERSE_SPEED = 14f;
        private const float AUTOBRAKE_SPEED_GAIN = 1.1f;
        private const float AUTOBRAKE_SPEED_FACTOR = 3.0f;
        private const float AXLE_RATIO = 4.56f;
        private const float SHIFT_UP_RPM = 3800f;
        private const float SHIFT_DOWN_RPM = 1600f;
        private const float BOOST_FORCE = 1.5f;
        private const float BOOST_DURATION = 3.0f;
        private const float BOOST_DELAY = 3.0f;
        private const float BOOST_MAX_SPEED = 50f;

        private const float STEER_DEGREES_SLOW = 50f;
        private const float STEER_DEGREES_FAST = 18f;
        private const float STEER_DEGREES_BOOST = 11f;
        private const float STEER_EXPONENT = 1.4f;
        private const float SLOW_CAR_SPEED = 14f;
        private const float FAST_CAR_SPEED = 20f;
        private const float SLOW_STEERING_RATE = 4.0f;
        private const float FAST_STEERING_RATE = 2.0f;
        private const float STEERING_REST_RATE_SLOW = 4.0f;
        private const float STEERING_REST_RATE_FAST = 2.0f;
        private const float TURN_THROTTLE_REDUCE_SLOW = 0.01f;
        private const float TURN_THROTTLE_REDUCE_FAST = 2.0f;
        private const float BRAKE_STEERING_RATE_FACTOR = 6f;
        private const float THROTTLE_STEERING_REST_RATE_FACTOR = 2f;
        private const float BOOST_STEERING_REST_RATE_FACTOR = 1.7f;
        private const float BOOST_STEERING_RATE_FACTOR = 1.7f;
        private const float POWER_SLIDE_ACCEL = 250f * HU;

        private const float FRONT_WHEEL_RADIUS = 18f * HU;
        private const float REAR_WHEEL_RADIUS = 22f * HU;
        private const float WHEEL_MASS = 100f;
        private const float SPRING_CONSTANT = 40f;
        private const float SPRING_DAMPING = 0.7f;
        private const float STABILIZER_CONSTANT = 10f;
        private const float SPRING_DAMPING_COMPRESSION = 9f;
        private const float MAX_BODY_FORCE = 9f;
        private const float FRONT_TORQUE_FACTOR = 0.3f;
        private const float REAR_TORQUE_FACTOR = 0.7f;
        private const float FRONT_BRAKE_FACTOR = 0.4f;
        private const float REAR_BRAKE_FACTOR = 0.6f;

        private static readonly float[] GearRatios = { 3.2f, 2.4f, 1.5f, 1.0f, 0.84f };

        public WheelCollider frontLeftWheel;
        public WheelCollider frontRightWheel;
        public WheelCollider rearLeftWheel;
        public WheelCollider rearRightWheel;

        public Transform frontLeftWheelTransform;
        public Transform frontRightWheelTransform;
        public Transform rearLeftWheelTransform;
        public Transform rearRightWheelTransform;

        public Transform steeringWheel;
        public ParticleSystem[] boostParticles;

        public float boostMultiplier = 1.5f;
        public float boostDuration = BOOST_DURATION;
        public float boostCooldown = BOOST_DELAY;

        public Transform WeaponAim;
        public Transform Crosshair;
        public TauCannon tauCannon;

        public bool isShooting = false;
        public bool isShootingAlternative = false;
        public Vector3 baseControllerPos;
        public Vector3 aimDirection;
        public bool isInsideOfMe = false;

        private Rigidbody rb;
        private Transform frameBone;
        private Transform viewBone;
        private Transform gunBone;
        private Transform gunParentBone;
        private Transform steerWheelBone;
        private Transform speedoBone;
        private Transform speedo2Bone;
        private Transform muzzleAttachment;
        private Transform eyeAttachment;
        private Transform headlightAttachment;
        private Transform[] spinBones = new Transform[4];
        private Quaternion[] spinRest = new Quaternion[4];
        private Transform[] steerBones = new Transform[2];
        private Quaternion[] steerRest = new Quaternion[2];
        private Quaternion gunRest = Quaternion.identity;
        private Quaternion steerWheelRest = Quaternion.identity;
        private Quaternion speedoRest = Quaternion.identity;
        private Quaternion speedo2Rest = Quaternion.identity;
        private bool hasGunRest;
        private bool hasSteerWheelRest;
        private bool hasSpeedoRest;
        private bool hasSpeedo2Rest;

        private float steerInput;
        private float motorInput;
        private float throttleInput;
        private float m_steerValue;
        private int m_nGear;
        private float m_nRPM;
        private float m_flMaxSpeed;
        private float m_nSpeed;
        private float m_flThrottleDisableTime;
        private float m_flOverturnedTime;
        private float m_flCannonTime;
        private bool m_bCannonCharging;
        private float m_flCannonChargeStartTime;
        private int m_nSpinPos;
        private float m_aimYaw;
        private float m_aimPitch;
        private float m_flDangerSoundTime;
        private float m_flLastEngineSoundTime;
        private float m_flLastImpactEffectTime;
        private bool m_bInitialHandbrake;

        private bool m_bBoostActive;
        private float m_flBoostTime;
        private float m_flBoostDelay;
        private bool m_bBoostParticlesOn;

        private readonly float[] m_wheelSpin = new float[4];
        private readonly bool[] m_bWheelInWater = new bool[4];
        private readonly bool[] m_bWheelWasInWater = new bool[4];
        private readonly Vector3[] m_vecWheelContactPoints = new Vector3[4];
        private readonly float[] m_flNextRippleTime = new float[4];
        private bool m_bBodyInWater;
        private bool m_bBodyWasInWater;
        private bool m_bWasOverturned;
        private float m_flWaterLevel;
        private float m_flLastSkidTime;
        private bool m_bSkidPlaying;

        private readonly RaycastHit[] aimHits = new RaycastHit[32];

        public bool IsOverturned()
        {
            return Vector3.Dot(transform.up, Vector3.up) < 0.35f;
        }

        protected override void Start()
        {
            base.Start();
            rb = GetComponent<Rigidbody>();
            ResolveModelTransforms();
            ResolveWheelColliders();
            ConfigureRigidbody();
            SetupAllWheelColliders();
            SetupAudio();
            SetupTauCannon();
            CacheBoneRestPoses();
            seatTransform = transform.FindBone("Seat") ?? seatTransform;
            if (seatTransform == null && transform.childCount > 1)
                seatTransform = transform.GetChild(1);
            leavePoint = transform.FindBone("leavePoint") ?? leavePoint;
            WeaponAim = transform.FindBone("WeaponAim") ?? WeaponAim;
            Crosshair = transform.FindBone("Aim") ?? Crosshair;
            steeringWheel = steerWheelBone ?? steeringWheel;
            m_nGear = 1;
            m_flMaxSpeed = ENGINE_MAX_SPEED * MPH_TO_MPS;
            m_bInitialHandbrake = false;
            m_flLastEngineSoundTime = Time.time;
        }

        private void ResolveModelTransforms()
        {
            frameBone = transform.FindBone("Rig_Buggy.Frame") ?? transform.FindBone("buggy_reference");
            viewBone = transform.FindBone("Rig_Buggy.view") ?? transform.FindBone("vehicle_driver_eyes");
            gunBone = transform.FindBone("Rig_Buggy.Gun");
            gunParentBone = transform.FindBone("Rig_Buggy.Gun_Parent") ?? transform.FindBone("Rig_Buggy.Gun") ?? transform.FindBone("GunParent");
            steerWheelBone = transform.FindBone("Rig_Buggy.Steer_Wheel");
            speedoBone = transform.FindBone("Rig_Buggy.Speedo");
            speedo2Bone = transform.FindBone("Rig_Buggy.Speedo2");
            muzzleAttachment = transform.FindBone("Muzzle") ?? transform.FindBone("muzzle") ?? transform.FindBone("LR") ?? transform.FindBone("PewPewPoint");
            eyeAttachment = transform.FindBone("vehicle_driver_eyes") ?? viewBone;
            headlightAttachment = transform.FindBone("headlight") ?? transform.FindBone("headlight_l") ?? transform.FindBone("Rig_Buggy.Frame");

            spinBones[0] = transform.FindBone("Rig_Buggy.Wheel_FL_Rotate") ?? transform.FindBone("wheel_fl") ?? transform.FindBone("wheel_fl_rotate");
            spinBones[1] = transform.FindBone("Rig_Buggy.Wheel_FR_Rotate") ?? transform.FindBone("wheel_fr") ?? transform.FindBone("wheel_fr_rotate");
            spinBones[2] = transform.FindBone("Rig_Buggy.Wheel_RL") ?? transform.FindBone("wheel_rl");
            spinBones[3] = transform.FindBone("Rig_Buggy.Wheel_RR") ?? transform.FindBone("wheel_rr");

            steerBones[0] = transform.FindBone("Rig_Buggy.Wheel_FL_Turn") ?? transform.FindBone("Rig_Buggy.Wheel_FL_Turn_parent");
            steerBones[1] = transform.FindBone("Rig_Buggy.Wheel_FR_Turn") ?? transform.FindBone("Rig_Buggy.Wheel_FR_Turn_parent");
        }

        private void ResolveWheelColliders()
        {
            if (frontLeftWheel && frontRightWheel && rearLeftWheel && rearRightWheel)
                return;

            WheelCollider[] wheels = GetComponentsInChildren<WheelCollider>(true);
            if (wheels.Length == 0)
                return;

            for (int i = 0; i < wheels.Length; i++)
            {
                WheelCollider w = wheels[i];
                Vector3 local = transform.InverseTransformPoint(w.transform.position);
                bool left = local.x <= 0f;
                bool front = local.z >= 0f;
                if (front && left && !frontLeftWheel) frontLeftWheel = w;
                else if (front && !left && !frontRightWheel) frontRightWheel = w;
                else if (!front && left && !rearLeftWheel) rearLeftWheel = w;
                else if (!front && !left && !rearRightWheel) rearRightWheel = w;
            }

            if (!frontLeftWheel) frontLeftWheel = wheels[0];
            if (!frontRightWheel) frontRightWheel = wheels[wheels.Length > 1 ? 1 : 0];
            if (!rearLeftWheel) rearLeftWheel = wheels[wheels.Length > 2 ? 2 : 0];
            if (!rearRightWheel) rearRightWheel = wheels[wheels.Length > 3 ? 3 : wheels.Length - 1];

            if (frontLeftWheelTransform == null || frontLeftWheelTransform == (frontLeftWheel ? frontLeftWheel.transform : null))
                frontLeftWheelTransform = spinBones[0] ?? (frontLeftWheel ? frontLeftWheel.transform : null);
            if (frontRightWheelTransform == null || frontRightWheelTransform == (frontRightWheel ? frontRightWheel.transform : null))
                frontRightWheelTransform = spinBones[1] ?? (frontRightWheel ? frontRightWheel.transform : null);
            if (rearLeftWheelTransform == null || rearLeftWheelTransform == (rearLeftWheel ? rearLeftWheel.transform : null))
                rearLeftWheelTransform = spinBones[2] ?? (rearLeftWheel ? rearLeftWheel.transform : null);
            if (rearRightWheelTransform == null || rearRightWheelTransform == (rearRightWheel ? rearRightWheel.transform : null))
                rearRightWheelTransform = spinBones[3] ?? (rearRightWheel ? rearRightWheel.transform : null);
        }

        private void ConfigureRigidbody()
        {
            if (rb == null)
                return;
            rb.mass = BODY_MASS;
            rb.maxAngularVelocity = MAX_ANGULAR_VELOCITY * Mathf.Deg2Rad;
            rb.centerOfMass = new Vector3(CENTER_X, CENTER_Z, CENTER_Y);
            rb.drag = 0.05f;
            rb.angularDrag = 1.0f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        }

        private void SetupAudio()
        {
            if (engineAudio == null)
                engineAudio = GetComponent<AudioSource>();
            if (engineAudio == null)
                engineAudio = gameObject.AddComponent<AudioSource>();
            AudioClip idle = GSounds.Get("v8_idle_loop1");
            if (idle != null)
                engineAudio.clip = idle;
            engineAudio.loop = true;
            engineAudio.playOnAwake = false;
            engineAudio.spatialBlend = 1f;
            engineAudio.minDistance = 2f;
            engineAudio.maxDistance = 60f;
        }

        private void SetupTauCannon()
        {
            Transform mount = gunParentBone ?? transform.FindBone("Rig_Buggy.Gun_Parent") ?? transform.FindBone("Rig_Buggy.Gun") ?? transform;
            TauCannon cannon = mount.GetComponent<TauCannon>();
            if (cannon == null)
                cannon = mount.gameObject.AddComponent<TauCannon>();
            cannon.isVehicleCannon = true;
            cannon.carParent = this;
            cannon.primaryDamage = 15f;
            cannon.chargeTime = MAX_GAUSS_CHARGE_TIME;
            cannon.chargeSounds = Plugin.Instance != null && Plugin.Instance.TauCannonchargeSounds != null
                ? (AudioClip[])Plugin.Instance.TauCannonchargeSounds.Clone()
                : cannon.chargeSounds;
            cannon.fireSounds = Plugin.Instance != null && Plugin.Instance.TauCannonfireSounds != null
                ? (AudioClip[])Plugin.Instance.TauCannonfireSounds.Clone()
                : cannon.fireSounds;
            cannon.aftershockSounds = Plugin.Instance != null && Plugin.Instance.TauCannonaftershockSounds != null
                ? (AudioClip[])Plugin.Instance.TauCannonaftershockSounds.Clone()
                : cannon.aftershockSounds;
            if (Plugin.Instance != null)
            {
                cannon.overchargeSound = Plugin.Instance.TauCannonoverchargeSound;
                cannon.spinUpSound = Plugin.Instance.TauCannonspinUpSound;
            }
            if (muzzleAttachment != null)
                cannon.shootPoint = muzzleAttachment;
            tauCannon = cannon;
        }

        private void CacheBoneRestPoses()
        {
            for (int i = 0; i < spinBones.Length; i++)
                spinRest[i] = spinBones[i] != null ? spinBones[i].localRotation : Quaternion.identity;
            for (int i = 0; i < steerBones.Length; i++)
                steerRest[i] = steerBones[i] != null ? steerBones[i].localRotation : Quaternion.identity;
            if (gunParentBone != null)
            {
                gunRest = gunParentBone.localRotation;
                hasGunRest = true;
            }
            if (steerWheelBone != null)
            {
                steerWheelRest = steerWheelBone.localRotation;
                hasSteerWheelRest = true;
            }
            if (speedoBone != null)
            {
                speedoRest = speedoBone.localRotation;
                hasSpeedoRest = true;
            }
            if (speedo2Bone != null)
            {
                speedo2Rest = speedo2Bone.localRotation;
                hasSpeedo2Rest = true;
            }
        }

        protected override void FixedUpdate()
        {
            UpdateWater(Time.fixedDeltaTime);
            UpdateOverturned(Time.fixedDeltaTime);
            if (m_flBoostDelay > 0f)
                m_flBoostDelay -= Time.fixedDeltaTime;
            if (m_bBoostActive)
            {
                m_flBoostTime -= Time.fixedDeltaTime;
                if (m_flBoostTime <= 0f)
                    EndBoost();
            }
            if (rb != null)
            {
                rb.AddForce(Physics.gravity * (ADD_GRAVITY * rb.mass), ForceMode.Force);
                ApplyUprightTorque();
            }
            if (!isPlayerControlling && drivingGNPC == null)
                ApplyIdleControls();
            base.FixedUpdate();
            UpdateEngineState();
        }

        public void Update()
        {
            UpdateShoothair();
            bool charging = tauCannon != null && tauCannon.IsCharging();
            if (charging)
            {
                m_bCannonCharging = true;
                m_nSpinPos += Mathf.RoundToInt(JEEP_GUN_SPIN_RATE);
            }
            else
            {
                if (m_bCannonCharging && !charging)
                    m_bCannonCharging = false;
            }
            if (m_bSkidPlaying && !IsOverturned() && isPlayerControlling)
            {
                if (rb != null && rb.velocity.magnitude < 1f)
                {
                    m_bSkidPlaying = false;
                }
            }
        }

        public void LateUpdate()
        {
            UpdateWheelVisuals();
            UpdateGunPose();
            UpdateSteeringWheelPose();
            UpdateGaugePose();
        }

        public void UpdateShoothair()
        {
            if (WeaponAim == null || Crosshair == null)
                return;

            if (SimulatesVehicle)
            {
                if (!isInsideOfMe && isPlayerControlling)
                    isInsideOfMe = true;
                else if (isInsideOfMe && !isPlayerControlling)
                    isInsideOfMe = false;
            }

            if (!isPlayerControlling)
            {
                if (Crosshair.gameObject.activeSelf)
                    Crosshair.gameObject.SetActive(false);
                if (WeaponAim.gameObject.activeSelf)
                    WeaponAim.gameObject.SetActive(false);
                return;
            }

            if (!Crosshair.gameObject.activeSelf)
                Crosshair.gameObject.SetActive(true);
            if (!WeaponAim.gameObject.activeSelf)
                WeaponAim.gameObject.SetActive(true);

            Transform baseTransform = XRSettings.isDeviceActive && HEVSuit.Instance != null && HEVSuit.Instance.rightHEVHand != null
                ? HEVSuit.Instance.rightHEVHand.handTransform
                : (Camera.main != null ? Camera.main.transform : null);

            if (baseTransform == null)
                return;

            baseControllerPos = baseTransform.position;
            aimDirection = baseTransform.forward;
            if (isInsideOfMe)
            {
                WeaponAim.position = baseControllerPos + aimDirection * 0.5f;
                WeaponAim.rotation = baseTransform.rotation * Quaternion.Euler(-90f, 90f, 0f);
            }
            if (tauCannon != null)
                tauCannon.SetAimDirection(aimDirection);
            float centreOffset = 6f;
            Crosshair.position = baseControllerPos + aimDirection * centreOffset;
            if (Camera.main != null)
                Crosshair.LookAt(Camera.main.transform);

            Vector3 endPos = TraceAim(baseControllerPos, aimDirection);
            AimGunAt(endPos, Time.deltaTime);
        }

        private Vector3 TraceAim(Vector3 origin, Vector3 direction)
        {
            int count = Physics.RaycastNonAlloc(origin, direction, aimHits, MAX_TRACE_LENGTH, ~0, QueryTriggerInteraction.Ignore);
            float best = MAX_TRACE_LENGTH;
            bool hit = false;
            Vector3 point = origin + direction * MAX_TRACE_LENGTH;
            for (int i = 0; i < count; i++)
            {
                Collider c = aimHits[i].collider;
                if (c == null || c.transform.IsChildOf(transform))
                    continue;
                if (aimHits[i].distance < best)
                {
                    best = aimHits[i].distance;
                    point = aimHits[i].point;
                    hit = true;
                }
            }
            return hit ? point : origin + direction * MAX_TRACE_LENGTH;
        }

        public void AimGunAt(Vector3 endPos, float flInterval)
        {
            if (IsOverturned() || m_flThrottleDisableTime > Time.time)
            {
                m_aimYaw = Mathf.MoveTowards(m_aimYaw, 0f, 8f * 60f * Mathf.Max(0f, flInterval));
                m_aimPitch = Mathf.MoveTowards(m_aimPitch, 0f, 8f * 60f * Mathf.Max(0f, flInterval));
                return;
            }

            Vector3 gunOrigin = GetGunOrigin();
            Vector3 aimPos = endPos;
            Vector3 local = transform.InverseTransformPoint(aimPos);
            Vector3 origin = transform.InverseTransformPoint(gunOrigin);
            Vector3 localDir = local - origin;
            if (localDir.sqrMagnitude < 0.0001f)
                return;

            float targetYaw = Mathf.Atan2(localDir.x, localDir.z) * Mathf.Rad2Deg;
            float targetPitch = Mathf.Asin(Mathf.Clamp(localDir.normalized.y, -1f, 1f)) * Mathf.Rad2Deg;

            float newTargetYaw = Mathf.Clamp(targetYaw, -CANNON_MAX_LEFT_YAW, CANNON_MAX_RIGHT_YAW);
            float newTargetPitch = Mathf.Clamp(targetPitch, -CANNON_MAX_DOWN_PITCH, CANNON_MAX_UP_PITCH);
            if (Mathf.Abs(newTargetYaw - targetYaw) > 0.0001f || Mathf.Abs(newTargetPitch - targetPitch) > 0.0001f)
                m_bCannonUnableToFire = true;
            else
                m_bCannonUnableToFire = false;
            targetYaw = newTargetYaw;
            targetPitch = newTargetPitch;

            float yawSpeed = 8f * 60f;
            float pitchSpeed = 8f * 60f;
            float step = Mathf.Max(0f, flInterval);
            m_aimYaw = Mathf.MoveTowards(m_aimYaw, targetYaw, yawSpeed * step);
            m_aimPitch = Mathf.MoveTowards(m_aimPitch, targetPitch, pitchSpeed * step);
        }

        private bool m_bCannonUnableToFire;
        private bool m_bHasGun = true;

        // no gun, no gun bones. the whole car is one mesh so shrinking it is the polite way.
        internal bool HasGun
        {
            get => m_bHasGun;
            set
            {
                m_bHasGun = value;
                m_bCannonUnableToFire = !value;
                if (tauCannon != null)
                {
                    if (!value && tauCannon.IsCharging()) tauCannon.StopCharging();
                    tauCannon.enabled = value;
                }
                var gun = gunParentBone ?? gunBone;
                if (gun != null) gun.localScale = value ? Vector3.one : Vector3.one * 1e-4f;
            }
        }
        private bool m_bUnableToFire;

        public void GetCannonAim(out Vector3 resultDir)
        {
            if (aimDirection.sqrMagnitude > 0.001f)
                resultDir = aimDirection.normalized;
            else
                resultDir = transform.forward;
        }

        public Vector3 GetGunOrigin()
        {
            if (muzzleAttachment != null)
                return muzzleAttachment.position;
            if (tauCannon != null && tauCannon.shootPoint != null)
                return tauCannon.shootPoint.position;
            if (gunBone != null)
                return gunBone.position;
            if (gunParentBone != null)
                return gunParentBone.position;
            return transform.position + transform.up * 1.2f;
        }

        public void FireCannon()
        {
            if (m_flCannonTime > Time.time || m_bUnableToFire || IsOverturned())
                return;
            m_flCannonTime = Time.time + 0.2f;
            m_bCannonCharging = false;
            PlayVehicleSound("v8_first");
            if (rb != null)
            {
                GetCannonAim(out Vector3 aimDir);
                Vector3 origin = GetGunOrigin();
                rb.AddForceAtPosition(-aimDir * (15f * 500f * HU), origin, ForceMode.Impulse);
            }
        }

        public void ChargeCannon()
        {
            if (m_flCannonTime > Time.time)
                return;
            if (!m_bCannonCharging)
            {
                m_flCannonChargeStartTime = Time.time;
                m_bCannonCharging = true;
            }
        }

        public void FireChargedCannon()
        {
            if (IsOverturned())
                return;
            m_bCannonCharging = false;
            m_flCannonTime = Time.time + 0.5f;
            float charge = Mathf.Clamp01((Time.time - m_flCannonChargeStartTime) / MAX_GAUSS_CHARGE_TIME);
            float damage = 15f + (250f - 15f) * charge;
            GetCannonAim(out Vector3 aimDir);
            Vector3 origin = GetGunOrigin();
            Vector3 endPos = Physics.Raycast(origin, aimDir, out RaycastHit hit, MAX_TRACE_LENGTH, ~0, QueryTriggerInteraction.Ignore)
                ? hit.point
                : origin + aimDir * MAX_TRACE_LENGTH;
            DrawBeam(origin, endPos, 9.6f);
            if (hit.collider && !hit.collider.GetComponentInParent<GNPC>())
                ShootLibrary.PlaySurfaceImpact(hit.point, hit.normal, BulletDecals.GetSurface(hit.collider), 2);
            if (rb != null)
                rb.AddForceAtPosition(aimDir * -(damage * 500f * HU), origin, ForceMode.Impulse);
            PlayVehicleSound("v8_second");
        }

        public void DrawBeam(Vector3 startPos, Vector3 endPos, float width)
        {
            if (HL2FXLibrary.Ready)
            {
                HL2FXLibrary.Instance.GaussTracer(startPos, endPos, 6500f);
                HL2FXLibrary.Instance.GaussExplosion(endPos, (startPos - endPos).normalized);
            }
        }

        private void PlayVehicleSound(string clipName)
        {
            if (engineAudio == null)
                return;
            AudioClip clip = GSounds.Get(clipName);
            if (clip != null)
                engineAudio.PlayOneShot(clip);
        }

        protected override void ApplyVehiclePhysics(Vector2 movementInput, bool primaryAction, bool secondaryAction)
        {
            steerInput = Mathf.Clamp(movementInput.x, -1f, 1f);
            motorInput = Mathf.Clamp(movementInput.y, -1f, 1f);
            throttleInput = motorInput;

            if (rb == null)
                return;

            float forwardSpeed = Vector3.Dot(rb.velocity, transform.forward);
            float mph = Mathf.Abs(forwardSpeed) * MPS_TO_MPH;

            bool overturned = IsOverturned();
            if (overturned || Time.time < m_flThrottleDisableTime)
            {
                throttleInput = 0f;
                steerInput *= 0.25f;
                m_bUnableToFire = true;
            }
            else
                m_bUnableToFire = m_bCannonUnableToFire;

            HandleBoost(primaryAction, throttleInput);
            UpdateTransmission(forwardSpeed, throttleInput);

            float maxSpeed = (m_bBoostActive ? BOOST_MAX_SPEED : ENGINE_MAX_SPEED) * MPH_TO_MPS;
            float reverseMax = ENGINE_MAX_REVERSE_SPEED * MPH_TO_MPS;
            if (forwardSpeed > maxSpeed && throttleInput > 0f)
                throttleInput = 0f;
            if (forwardSpeed < -reverseMax && throttleInput < 0f)
                throttleInput = 0f;

            bool handbrake = secondaryAction;
            if (!m_bInitialHandbrake)
            {
                m_bInitialHandbrake = true;
                handbrake = true;
            }

            ApplySteering(mph, throttleInput, handbrake);
            ApplyDriveAndBrakes(forwardSpeed, throttleInput, handbrake);
            ApplySkidEffects(forwardSpeed);
        }

        private void ApplyIdleControls()
        {
            throttleInput = 0f;
            steerInput = 0f;
            m_steerValue = Mathf.MoveTowards(m_steerValue, 0f, STEERING_REST_RATE_SLOW * Time.fixedDeltaTime);
            m_nRPM = Mathf.MoveTowards(m_nRPM, 0f, 2000f * Time.fixedDeltaTime);
            if (frontLeftWheel) { frontLeftWheel.motorTorque = 0f; frontLeftWheel.brakeTorque = FRONT_BRAKE_FACTOR * 6000f; frontLeftWheel.steerAngle = 0f; }
            if (frontRightWheel) { frontRightWheel.motorTorque = 0f; frontRightWheel.brakeTorque = FRONT_BRAKE_FACTOR * 6000f; frontRightWheel.steerAngle = 0f; }
            if (rearLeftWheel) { rearLeftWheel.motorTorque = 0f; rearLeftWheel.brakeTorque = REAR_BRAKE_FACTOR * 6000f; }
            if (rearRightWheel) { rearRightWheel.motorTorque = 0f; rearRightWheel.brakeTorque = REAR_BRAKE_FACTOR * 6000f; }
        }

        private void UpdateTransmission(float forwardSpeed, float throttle)
        {
            if (frontLeftWheel == null || frontRightWheel == null || rearLeftWheel == null || rearRightWheel == null)
                return;

            float wheelRpm = (frontLeftWheel.rpm + frontRightWheel.rpm + rearLeftWheel.rpm + rearRightWheel.rpm) * 0.25f;
            float absSpeed = Mathf.Abs(forwardSpeed);
            if (absSpeed < 0.2f && Mathf.Abs(throttle) > 0.05f)
            {
                m_nRPM = Mathf.MoveTowards(m_nRPM, ENGINE_MAX_RPM * Mathf.Abs(throttle), 3500f * Time.fixedDeltaTime);
                return;
            }

            float gear = GearRatios[Mathf.Clamp(m_nGear, 0, GearRatios.Length - 1)];
            float targetRpm = Mathf.Abs(wheelRpm) * gear * AXLE_RATIO * 2f;
            if (throttle < 0f && forwardSpeed <= 0.2f)
                targetRpm *= 1.2f;
            m_nRPM = Mathf.Lerp(m_nRPM, Mathf.Clamp(targetRpm, 0f, ENGINE_MAX_RPM * 1.1f), Time.fixedDeltaTime * 8f);

            if (m_nRPM > SHIFT_UP_RPM && m_nGear < GearRatios.Length - 1)
                m_nGear++;
            else if (m_nRPM < SHIFT_DOWN_RPM && m_nGear > 0)
                m_nGear--;
        }

        private void ApplySteering(float mph, float throttle, bool handbrake)
        {
            float steerDegrees;
            if (mph <= SLOW_CAR_SPEED)
                steerDegrees = STEER_DEGREES_SLOW;
            else if (mph >= FAST_CAR_SPEED)
                steerDegrees = m_bBoostActive ? STEER_DEGREES_BOOST : STEER_DEGREES_FAST;
            else
                steerDegrees = Mathf.Lerp(STEER_DEGREES_SLOW, m_bBoostActive ? STEER_DEGREES_BOOST : STEER_DEGREES_FAST,
                    Mathf.InverseLerp(SLOW_CAR_SPEED, FAST_CAR_SPEED, mph));

            float targetSteer = Mathf.Sign(steerInput) * Mathf.Pow(Mathf.Abs(steerInput), STEER_EXPONENT);
            float steerRate = mph <= SLOW_CAR_SPEED
                ? SLOW_STEERING_RATE
                : Mathf.Lerp(SLOW_STEERING_RATE, FAST_STEERING_RATE, Mathf.InverseLerp(SLOW_CAR_SPEED, FAST_CAR_SPEED, mph));
            float restRate = mph <= SLOW_CAR_SPEED
                ? STEERING_REST_RATE_SLOW
                : Mathf.Lerp(STEERING_REST_RATE_SLOW, STEERING_REST_RATE_FAST, Mathf.InverseLerp(SLOW_CAR_SPEED, FAST_CAR_SPEED, mph));

            if (Mathf.Abs(steerInput) < 0.01f)
                steerRate = restRate;
            if (handbrake)
                steerRate *= BRAKE_STEERING_RATE_FACTOR;
            if (Mathf.Abs(throttle) > 0.01f)
                steerRate *= THROTTLE_STEERING_REST_RATE_FACTOR;
            if (m_bBoostActive)
                steerRate *= BOOST_STEERING_RATE_FACTOR;
            if (m_steerValue * targetSteer < 0f)
                steerRate = Mathf.Max(steerRate, restRate);

            m_steerValue = Mathf.MoveTowards(m_steerValue, targetSteer, steerRate * Time.fixedDeltaTime);
            float angle = m_steerValue * steerDegrees;
            if (frontLeftWheel) frontLeftWheel.steerAngle = angle;
            if (frontRightWheel) frontRightWheel.steerAngle = angle;
        }

        private void ApplyDriveAndBrakes(float forwardSpeed, float throttle, bool handbrake)
        {
            float engineRpm = Mathf.Clamp(m_nRPM, 0f, ENGINE_MAX_RPM);
            float rpmNorm = engineRpm / ENGINE_MAX_RPM;
            float torqueCurve = Mathf.Clamp01(1.15f - Mathf.Abs(rpmNorm - 0.72f) * 1.4f);
            float maxEngineTorque = ENGINE_HORSEPOWER * 745.7f / (ENGINE_MAX_RPM * Mathf.PI * 2f / 60f);
            float gearRatio = GearRatios[Mathf.Clamp(m_nGear, 0, GearRatios.Length - 1)];
            if (throttle < 0f && forwardSpeed <= 0.2f)
                gearRatio = 3.2f;
            float driveTorque = maxEngineTorque * torqueCurve * gearRatio * AXLE_RATIO * throttle;
            if (m_bBoostActive)
                driveTorque *= 1.25f;

            float frontTorque = driveTorque * FRONT_TORQUE_FACTOR * 0.5f;
            float rearTorque = driveTorque * REAR_TORQUE_FACTOR * 0.5f;

            float brakeAmount = 0f;
            if (handbrake)
                brakeAmount = 1f;
            else if (Mathf.Abs(throttle) < 0.05f)
                brakeAmount = Mathf.Clamp01(AUTOBRAKE_SPEED_GAIN * 0.08f + Mathf.Abs(forwardSpeed) / Mathf.Max(0.1f, m_flMaxSpeed) * 0.12f * AUTOBRAKE_SPEED_FACTOR);
            else if (forwardSpeed * throttle < -0.1f)
                brakeAmount = 1f;
            else if (m_bBoostActive && rb != null)
                rb.AddForce(transform.forward * (BOOST_FORCE * rb.mass * -Physics.gravity.y * throttle), ForceMode.Force);

            float frontBrake = brakeAmount * FRONT_BRAKE_FACTOR * 5000f;
            float rearBrake = brakeAmount * REAR_BRAKE_FACTOR * 5000f;
            if (handbrake)
                rearBrake = 10000f;

            if (frontLeftWheel) { frontLeftWheel.motorTorque = frontTorque; frontLeftWheel.brakeTorque = frontBrake; }
            if (frontRightWheel) { frontRightWheel.motorTorque = frontTorque; frontRightWheel.brakeTorque = frontBrake; }
            if (rearLeftWheel) { rearLeftWheel.motorTorque = rearTorque; rearLeftWheel.brakeTorque = rearBrake; }
            if (rearRightWheel) { rearRightWheel.motorTorque = rearTorque; rearRightWheel.brakeTorque = rearBrake; }

            if (rb != null)
            {
                Vector3 localVel = transform.InverseTransformDirection(rb.velocity);
                Vector3 lateral = transform.right * localVel.x;
                rb.AddForce(-lateral * rb.mass * Mathf.Lerp(2.5f, 5f, Mathf.Clamp01(Mathf.Abs(forwardSpeed) / 10f)), ForceMode.Force);
                if (Mathf.Abs(steerInput) > 0.5f && Mathf.Abs(forwardSpeed) > 5f && !handbrake)
                    rb.AddForce(-lateral * rb.mass * POWER_SLIDE_ACCEL * 0.02f, ForceMode.Force);
            }
        }

        private void HandleBoost(bool pressed, float throttle)
        {
            if (pressed && !m_bBoostActive && m_flBoostDelay <= 0f && throttle > 0.05f)
            {
                m_bBoostActive = true;
                m_flBoostTime = boostDuration;
                m_flBoostDelay = boostDuration + boostCooldown;
                SetBoostParticles(true);
                PlayVehicleSound("v8_turbo_on_loop1");
            }
            if (m_bBoostActive && throttle <= 0.01f)
                EndBoost();
        }

        private void EndBoost()
        {
            if (!m_bBoostActive)
                return;
            m_bBoostActive = false;
            m_flBoostTime = 0f;
            m_flBoostDelay = Mathf.Max(m_flBoostDelay, boostCooldown);
            SetBoostParticles(false);
        }

        private void SetBoostParticles(bool on)
        {
            if (m_bBoostParticlesOn == on)
                return;
            m_bBoostParticlesOn = on;
            if (boostParticles == null)
                return;
            for (int i = 0; i < boostParticles.Length; i++)
            {
                ParticleSystem p = boostParticles[i];
                if (p == null)
                    continue;
                if (on) p.Play(); else p.Stop();
            }
        }

        private void ApplyUprightTorque()
        {
            if (rb == null)
                return;
            Vector3 tilt = Vector3.Cross(transform.up, Vector3.up);
            rb.AddTorque(tilt * (COUNTER_TORQUE_FACTOR * rb.mass * 1.5f) - rb.angularVelocity * (rb.mass * 0.15f), ForceMode.Force);
        }

        private void UpdateOverturned(float dt)
        {
            bool overturned = IsOverturned();
            if (overturned)
            {
                m_flOverturnedTime += dt;
                if (!m_bWasOverturned)
                {
                    PlayVehicleSound("vehicle_rollover1");
                    m_bWasOverturned = true;
                }
            }
            else
            {
                m_flOverturnedTime = 0f;
                m_bWasOverturned = false;
            }
        }

        private void UpdateEngineState()
        {
            if (rb == null)
                return;
            m_nSpeed = Vector3.Dot(rb.velocity, transform.forward) / HU;
            float forwardSpeed = Vector3.Dot(rb.velocity, transform.forward);
            float mph = Mathf.Abs(forwardSpeed) * MPS_TO_MPH;
            if (frontLeftWheel != null)
            {
                for (int i = 0; i < 4; i++)
                {
                    WheelCollider wheel = i == 0 ? frontLeftWheel : i == 1 ? frontRightWheel : i == 2 ? rearLeftWheel : rearRightWheel;
                    if (wheel == null)
                        continue;
                    m_wheelSpin[i] += wheel.rpm * 6f * Time.fixedDeltaTime;
                    if (m_wheelSpin[i] > 180f) m_wheelSpin[i] -= 360f;
                    if (m_wheelSpin[i] < -180f) m_wheelSpin[i] += 360f;
                }
            }
            if (isPlayerControlling && rb.velocity.magnitude > 10f)
                EZBHaptic.GPhysHaptics.PlayVehicleHaptic("scoutcar", "engine");
            if (Time.time > m_flDangerSoundTime)
                m_flDangerSoundTime = Time.time + 0.1f;
        }

        protected override void UpdateVehicleAudio()
        {
            if (engineAudio == null)
                return;
            if (!isPlayerControlling)
            {
                if (engineAudio.isPlaying && engineAudio.clip != null && engineAudio.loop)
                    engineAudio.pitch = Mathf.Lerp(engineAudio.pitch, 0.8f, Time.fixedDeltaTime * 4f);
                return;
            }
            float rpmFraction = Mathf.Clamp01(m_nRPM / ENGINE_MAX_RPM);
            float targetPitch = Mathf.Lerp(0.65f, 1.75f, rpmFraction) * (m_bBoostActive ? 1.12f : 1f);
            engineAudio.pitch = Mathf.Lerp(engineAudio.pitch, targetPitch, Time.fixedDeltaTime * 8f);
            engineAudio.volume = Mathf.Lerp(engineAudio.volume, 0.45f + Mathf.Abs(throttleInput) * 0.35f, Time.fixedDeltaTime * 6f);
            if (!engineAudio.isPlaying && engineAudio.clip != null)
                engineAudio.Play();
        }

        public void SetupWheelCollider(WheelCollider wheel)
        {
            if (wheel == null)
                return;
            bool front = wheel == frontLeftWheel || wheel == frontRightWheel;
            float radius = front ? FRONT_WHEEL_RADIUS : REAR_WHEEL_RADIUS;
            wheel.radius = radius;
            wheel.mass = WHEEL_MASS;
            wheel.suspensionDistance = 0.25f;
            wheel.forceAppPointDistance = 0.08f;

            JointSpring spring = wheel.suspensionSpring;
            spring.spring = Mathf.Max(15000f, SPRING_CONSTANT * 900f + STABILIZER_CONSTANT * 200f);
            spring.damper = Mathf.Max(1200f, SPRING_DAMPING * 1400f + SPRING_DAMPING_COMPRESSION * 180f);
            spring.targetPosition = 0.5f;
            wheel.suspensionSpring = spring;

            WheelFrictionCurve forward = wheel.forwardFriction;
            forward.extremumValue = 1.1f;
            forward.extremumSlip = 0.35f;
            forward.asymptoteValue = 0.65f;
            forward.asymptoteSlip = 0.9f;
            forward.stiffness = 1.2f;
            wheel.forwardFriction = forward;

            WheelFrictionCurve sideways = wheel.sidewaysFriction;
            sideways.extremumValue = front ? 1.8f : 1.6f;
            sideways.extremumSlip = 0.25f;
            sideways.asymptoteValue = front ? 1.1f : 0.9f;
            sideways.asymptoteSlip = 0.8f;
            sideways.stiffness = 1.4f;
            wheel.sidewaysFriction = sideways;
        }

        private const float ModelFrontTyreRadius = .5433f, ModelRearTyreRadius = .5851f;

        private void FitWheelsToModel()
        {
            FitWheelToModel(frontLeftWheel, spinBones[0], ModelFrontTyreRadius);
            FitWheelToModel(frontRightWheel, spinBones[1], ModelFrontTyreRadius);
            FitWheelToModel(rearLeftWheel, spinBones[2], ModelRearTyreRadius);
            FitWheelToModel(rearRightWheel, spinBones[3], ModelRearTyreRadius);
            KeepHullClear(new[] { frontLeftWheel, frontRightWheel, rearLeftWheel, rearRightWheel }, HullClearance);
        }

        private void SetupAllWheelColliders()
        {
            SetupWheelCollider(frontLeftWheel);
            SetupWheelCollider(frontRightWheel);
            SetupWheelCollider(rearLeftWheel);
            SetupWheelCollider(rearRightWheel);
        }

        private int wheelFitFrames;

        private void UpdateWheelVisuals()
        {
            if (wheelFitFrames < 3)
            {
                FitWheelsToModel();
                wheelFitFrames++;
            }
            float[] speeds = new float[4];
            bool[] grounded = new bool[4];
            for (int i = 0; i < 4; i++)
            {
                WheelCollider wheel = i == 0 ? frontLeftWheel : i == 1 ? frontRightWheel : i == 2 ? rearLeftWheel : rearRightWheel;
                if (wheel == null)
                    continue;
                grounded[i] = wheel.GetGroundHit(out WheelHit hit);
                if (grounded[i])
                    speeds[i] = hit.forwardSlip;
            }

            for (int i = 0; i < 4; i++)
            {
                Transform bone = spinBones[i];
                if (bone != null)
                {
                    Transform parent = bone.parent;
                    Vector3 axis = parent != null
                        ? parent.InverseTransformDirection(transform.right)
                        : transform.right;
                    bone.localRotation = Quaternion.AngleAxis(-m_wheelSpin[i], axis) * spinRest[i];
                }
            }

            for (int i = 0; i < 2; i++)
            {
                Transform bone = steerBones[i];
                if (bone == null)
                    continue;
                Transform parent = bone.parent;
                Vector3 axis = parent != null
                    ? parent.InverseTransformDirection(transform.up)
                    : transform.up;
                WheelCollider wheel = i == 0 ? frontLeftWheel : frontRightWheel;
                float angle = wheel != null ? wheel.steerAngle : m_steerValue * STEER_DEGREES_SLOW;
                bone.localRotation = Quaternion.AngleAxis(angle, axis) * steerRest[i];
            }

            if (spinBones[0] == null) UpdateFallbackWheel(frontLeftWheel, frontLeftWheelTransform);
            if (spinBones[1] == null) UpdateFallbackWheel(frontRightWheel, frontRightWheelTransform);
            if (spinBones[2] == null) UpdateFallbackWheel(rearLeftWheel, rearLeftWheelTransform);
            if (spinBones[3] == null) UpdateFallbackWheel(rearRightWheel, rearRightWheelTransform);
            SeatWheelBone(frontLeftWheel, spinBones[0]);
            SeatWheelBone(frontRightWheel, spinBones[1]);
            SeatWheelBone(rearLeftWheel, spinBones[2]);
            SeatWheelBone(rearRightWheel, spinBones[3]);
        }

        private void UpdateFallbackWheel(WheelCollider collider, Transform wheelTransform)
        {
            if (collider == null || wheelTransform == null || wheelTransform == collider.transform)
                return;
            collider.GetWorldPose(out Vector3 pos, out Quaternion rot);
            wheelTransform.position = pos;
            wheelTransform.rotation = rot * Quaternion.Euler(0f, 0f, 90f);
        }

        private void UpdateGunPose()
        {
            if (gunParentBone == null || !hasGunRest)
                return;
            Transform parent = gunParentBone.parent;
            Vector3 axisY = parent != null ? parent.InverseTransformDirection(transform.up) : Vector3.up;
            Vector3 axisX = parent != null ? parent.InverseTransformDirection(transform.right) : Vector3.right;
            Quaternion yawRot = Quaternion.AngleAxis(m_aimYaw, axisY);
            Quaternion pitchRot = Quaternion.AngleAxis(-m_aimPitch, axisX);
            gunParentBone.localRotation = yawRot * pitchRot * gunRest;
        }

        private void UpdateSteeringWheelPose()
        {
            if (steerWheelBone == null || !hasSteerWheelRest)
                return;
            Transform parent = steerWheelBone.parent;
            Vector3 axis = parent != null ? parent.InverseTransformDirection(transform.forward) : Vector3.forward;
            steerWheelBone.localRotation = Quaternion.AngleAxis(-m_steerValue * 180f, axis) * steerWheelRest;
        }

        private void UpdateGaugePose()
        {
            float mph = Mathf.Clamp01(Mathf.Abs(m_nSpeed) * HU * MPS_TO_MPH / 100f);
            if (speedoBone != null && hasSpeedoRest)
            {
                Transform parent = speedoBone.parent;
                Vector3 axis = parent != null ? parent.InverseTransformDirection(transform.right) : Vector3.right;
                speedoBone.localRotation = Quaternion.AngleAxis(mph * 180f, axis) * speedoRest;
            }
            if (speedo2Bone != null && hasSpeedo2Rest)
            {
                Transform parent = speedo2Bone.parent;
                Vector3 axis = parent != null ? parent.InverseTransformDirection(transform.right) : Vector3.right;
                float rpm = Mathf.Clamp01(m_nRPM / ENGINE_MAX_RPM);
                speedo2Bone.localRotation = Quaternion.AngleAxis(rpm * 180f, axis) * speedo2Rest;
            }
        }

        private void UpdateWater(float dt)
        {
            if (rb == null)
                return;
            bool anyWheel = false;
            for (int i = 0; i < 4; i++)
            {
                Transform point = i == 0 ? (spinBones[0] ?? frontLeftWheelTransform) :
                    i == 1 ? (spinBones[1] ?? frontRightWheelTransform) :
                    i == 2 ? (spinBones[2] ?? rearLeftWheelTransform) :
                    (spinBones[3] ?? rearRightWheelTransform);
                Vector3 p = point != null ? point.position : transform.position + transform.right * (i % 2 == 0 ? -0.8f : 0.8f) + transform.forward * (i < 2 ? 1f : -1f);
                m_vecWheelContactPoints[i] = p;
                bool inWater = IsPointUnderWater(p, out float surface);
                m_bWheelWasInWater[i] = m_bWheelInWater[i];
                m_bWheelInWater[i] = inWater;
                if (inWater)
                {
                    anyWheel = true;
                    float depth = Mathf.Clamp01((surface - p.y) / Mathf.Max(0.1f, FRONT_WHEEL_RADIUS));
                    if (depth > 0f)
                    {
                        Vector3 velocity = rb.GetPointVelocity(p);
                        Vector3 force = Vector3.up * (BODY_MASS * 9.81f * depth * 0.12f) - velocity * (BODY_MASS * 0.35f);
                        rb.AddForceAtPosition(force, p, ForceMode.Force);
                    }
                    if (!m_bWheelWasInWater[i] && Time.time >= m_flNextRippleTime[i])
                    {
                        CreateSplash(p);
                        m_flNextRippleTime[i] = Time.time + 0.25f;
                    }
                }
            }

            Vector3 enginePos = transform.position + transform.up * 0.5f;
            m_bBodyWasInWater = m_bBodyInWater;
            m_bBodyInWater = IsPointUnderWater(enginePos, out float waterSurface);
            if (m_bBodyInWater && !m_bBodyWasInWater)
                CreateSplash(enginePos);
            if (m_bBodyInWater)
            {
                rb.AddForce(Vector3.up * (BODY_MASS * 9.81f * 0.7f) - rb.velocity * (BODY_MASS * 2.2f), ForceMode.Force);
                rb.angularVelocity *= Mathf.Clamp01(1f - 1.5f * dt);
            }
            if (anyWheel && !m_bBodyInWater)
            {
                float depth = 0f;
                for (int i = 0; i < 4; i++)
                    if (m_bWheelInWater[i]) depth += 1f;
                rb.AddForce(-rb.velocity * (BODY_MASS * 0.25f * (depth / 4f)), ForceMode.Force);
            }
        }

        private bool IsPointUnderWater(Vector3 p, out float surface)
        {
            surface = MapWater?.Invoke(p) ?? float.MinValue;
            if (surface > float.MinValue) return true;
            if (Plugin.Instance == null || Plugin.Instance.allWaterVolumes == null)
                return false;
            bool found = false;
            float highest = float.MinValue;
            for (int i = 0; i < Plugin.Instance.allWaterVolumes.Count; i++)
            {
                GPhysWaterVolume water = Plugin.Instance.allWaterVolumes[i];
                if (water == null)
                    continue;
                if (!water.IsPointInsideXZ(p))
                    continue;
                float y = water.GetSurfaceY();
                if (y > highest)
                {
                    highest = y;
                    found = true;
                }
            }
            if (!found || p.y > highest)
                return false;
            surface = highest;
            return true;
        }

        private void CreateSplash(Vector3 position)
        {
            if (Time.time - m_flLastImpactEffectTime < 0.08f)
                return;
            m_flLastImpactEffectTime = Time.time;
            if (HL2FXLibrary.Ready)
                HL2FXLibrary.Instance.EnergySplash(position, Vector3.up);
        }

        private void ApplySkidEffects(float forwardSpeed)
        {
            if (!isPlayerControlling || Time.time - m_flLastSkidTime < 0.25f)
                return;
            bool sliding = false;
            Vector3 contact = transform.position;
            for (int i = 0; i < 4; i++)
            {
                WheelCollider wheel = i == 0 ? frontLeftWheel : i == 1 ? frontRightWheel : i == 2 ? rearLeftWheel : rearRightWheel;
                if (wheel == null)
                    continue;
                if (!wheel.GetGroundHit(out WheelHit hit))
                    continue;
                if (Mathf.Abs(hit.sidewaysSlip) > 0.25f || (secondaryActionInput && Mathf.Abs(forwardSpeed) > 1f))
                {
                    sliding = true;
                    contact = hit.point;
                    break;
                }
            }
            if (sliding)
            {
                m_flLastSkidTime = Time.time;
                if (HL2FXLibrary.Ready)
                    HL2FXLibrary.Instance.Dust(contact, SurfaceNormal(contact), 1.2f, Mathf.Abs(forwardSpeed) * 0.2f);
                if (!m_bSkidPlaying)
                {
                    m_bSkidPlaying = true;
                    PlayVehicleSound("skid_lowfriction");
                }
            }
        }

        private Vector3 SurfaceNormal(Vector3 point)
        {
            if (Physics.Raycast(point + Vector3.up * 0.2f, Vector3.down, out RaycastHit hit, 0.6f, ~0, QueryTriggerInteraction.Ignore))
                return hit.normal;
            return Vector3.up;
        }

        protected override bool CanPlayerEnter()
        {
            if (rb != null && Mathf.Abs(Vector3.Dot(rb.velocity, transform.forward)) > LOCK_SPEED)
                return false;
            return base.CanPlayerEnter();
        }

        protected override void OnVehicleEntered()
        {
            m_bInitialHandbrake = false;
            m_flCannonChargeStartTime = 0f;
            m_bCannonCharging = false;
            if (eyeAttachment != null)
            {
                m_vecLastEyePos = eyeAttachment.position;
                m_vecLastEyeTarget = eyeAttachment.position;
                m_vecEyeSpeed = Vector3.zero;
            }
            PlayVehicleSound("v8_start_loop1");
        }

        protected override void OnVehicleExited()
        {
            EndBoost();
            if (tauCannon != null && tauCannon.IsCharging())
                tauCannon.StopCharging();
            m_bCannonCharging = false;
            PlayVehicleSound("v8_stop1");
            if (engineAudio != null)
                engineAudio.Stop();
        }

        private Vector3 m_vecLastEyePos;
        private Vector3 m_vecLastEyeTarget;
        private Vector3 m_vecEyeSpeed;

        protected override Vector3 SeatEyePosition(GTPlayer player)
        {
            if (eyeAttachment != null)
                return eyeAttachment.position;
            return base.SeatEyePosition(player);
        }

        public void OnGPhysSerializeView(Dictionary<string, object> data)
        {
            data["isShooting"] = isShooting;
            data["baseControllerPos"] = baseControllerPos.ToString();
            data["aimDirection"] = aimDirection.ToString();
            data["isInsideOfMe"] = isInsideOfMe;
            data["boost"] = m_bBoostActive;
            data["gear"] = m_nGear;
            data["rpm"] = m_nRPM;
            data["speed"] = m_nSpeed;
        }

        public void OnGPhysDeserializeView(Dictionary<string, object> data)
        {
            if (data.TryGetValue("isShooting", out object isShootingObj) && isShootingObj is bool)
                isShooting = (bool)isShootingObj;
            if (data.TryGetValue("baseControllerPos", out object baseControllerPosObj) && baseControllerPosObj is string)
                baseControllerPos = ParseV3FromString((string)baseControllerPosObj);
            if (data.TryGetValue("aimDirection", out object aimDirectionObj) && aimDirectionObj is string)
                aimDirection = ParseV3FromString((string)aimDirectionObj);
            if (data.TryGetValue("isInsideOfMe", out object isInsideOfMeObj) && isInsideOfMeObj is bool)
                isInsideOfMe = (bool)isInsideOfMeObj;
            if (data.TryGetValue("boost", out object boostObj) && boostObj is bool)
                m_bBoostActive = (bool)boostObj;
            if (data.TryGetValue("gear", out object gearObj) && gearObj is int)
                m_nGear = Mathf.Clamp((int)gearObj, 0, GearRatios.Length - 1);
            if (data.TryGetValue("rpm", out object rpmObj) && rpmObj is float)
                m_nRPM = (float)rpmObj;
            if (data.TryGetValue("speed", out object speedObj) && speedObj is float)
                m_nSpeed = (float)speedObj;
        }

        public Vector3 ParseV3FromString(string t)
        {
            string[] parts = t.Trim('(', ')').Split(',');
            if (parts.Length != 3) return Vector3.zero;
            if (float.TryParse(parts[0], out float x) &&
                float.TryParse(parts[1], out float y) &&
                float.TryParse(parts[2], out float z))
            {
                return new Vector3(x, y, z);
            }
            return Vector3.zero;
        }
    }
}
