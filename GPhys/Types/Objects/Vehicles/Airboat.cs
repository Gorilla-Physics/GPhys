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
using GorillaTagScripts.CustomMapSupport;
using GPhys.Abstracts;
using GPhys.PhysNetwork;
using GPhys.Types.Objects.Extensions;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

namespace GPhys.Types.Objects.Vehicles
{
    public class Airboat : GVehicle
    {
        internal static AudioClip ShootLoop => GSounds.Get("airboat_gun_loop2");
        private static AudioClip[] _LastShootClips;
        internal static AudioClip[] LastShoot => _LastShootClips ??= new AudioClip[]
        {
            GSounds.Get("airboat_gun_lastshot1"),
            GSounds.Get("airboat_gun_lastshot2")
        };

        public class AirboatPlatoon : MonoBehaviour
        {
            public Airboat thisBoat;
            public AudioClip[] Splash;
            public AudioClip[] ImpactHard;
            public AudioClip[] ScrapeRough;
            public AudioClip[] ScrapeSmooth;
            public AudioClip FastWaterLoop;
            public AudioClip StoppedWaterLoop;
            public AudioSource MainSource;
            public AudioSource LoopSource;

            private void Start()
            {
                MainSource = GetComponent<AudioSource>();
                if (transform.childCount > 0)
                    LoopSource = transform.GetChild(0).GetComponent<AudioSource>();
                Splash = new[] { GSounds.Get("pontoon_splash1"), GSounds.Get("pontoon_splash2") };
                ImpactHard = new[] { GSounds.Get("pontoon_impact_hard1"), GSounds.Get("pontoon_impact_hard2") };
                ScrapeRough = new[]
                {
                    GSounds.Get("pontoon_scrape_rough1"),
                    GSounds.Get("pontoon_scrape_rough2"),
                    GSounds.Get("pontoon_scrape_rough3")
                };
                ScrapeSmooth = new[]
                {
                    GSounds.Get("pontoon_scrape_smooth1"),
                    GSounds.Get("pontoon_scrape_smooth2"),
                    GSounds.Get("pontoon_scrape_smooth3")
                };
                FastWaterLoop = GSounds.Get("pontoon_fast_water_loop2");
                StoppedWaterLoop = GSounds.Get("pontoon_stopped_water_loop1");
            }

            public void OnSplashWater()
            {
                if (MainSource != null && Splash != null && Splash.Length > 0)
                {
                    AudioClip clip = Splash[Random.Range(0, Splash.Length)];
                    if (clip != null) MainSource.PlayOneShot(clip);
                }
            }

            public void OnImpactHard()
            {
                if (MainSource != null && ImpactHard != null && ImpactHard.Length > 0)
                {
                    AudioClip clip = ImpactHard[Random.Range(0, ImpactHard.Length)];
                    if (clip != null) MainSource.PlayOneShot(clip);
                }
            }

            public void OnCollisionEnter(Collision collision)
            {
                if (thisBoat == null || thisBoat.rb == null || collision == null) return;
                float impactVelocity = collision.relativeVelocity.magnitude;
                if (impactVelocity > 5f)
                {
                    if (collision.gameObject.GetComponent<GPhysWaterVolume>() != null)
                        OnSplashWater();
                    else
                        OnImpactHard();
                }
                else if (impactVelocity > 1f)
                {
                    if (collision.gameObject.GetComponent<GPhysWaterVolume>() != null)
                    {
                        OnSplashWater();
                    }
                    else if (ImpactSoundManager.Instance != null)
                    {
                        var surfaceType = ImpactSoundManager.Instance.GTagSurfaceTypeToGPhysSurfaceType(
                            collision.GetSurfaceOverrideIndex()
                        );
                        AudioClip[] clips = surfaceType != ImpactSoundManager.SurfaceType.Metal ? ScrapeSmooth : ScrapeRough;
                        if (MainSource != null && clips != null && clips.Length > 0)
                        {
                            AudioClip clip = clips[Random.Range(0, clips.Length)];
                            if (clip != null) MainSource.PlayOneShot(clip);
                        }
                    }
                }
            }

            private void Update()
            {
                if (thisBoat == null || thisBoat.rb == null || LoopSource == null) return;
                if (thisBoat.isOnWater)
                {
                    AudioClip wanted = thisBoat.rb.velocity.magnitude > 1f ? FastWaterLoop : StoppedWaterLoop;
                    if (wanted != null && LoopSource.clip != wanted)
                    {
                        LoopSource.clip = wanted;
                        LoopSource.loop = true;
                        LoopSource.Play();
                    }
                }
                else if (LoopSource.isPlaying)
                {
                    LoopSource.Stop();
                }
            }
        }

        private const float HU = 0.019f;
        private const float AIRBOAT_LOCK_SPEED = 10f * HU;
        private const float AIRBOAT_DELTA_LENGTH_MAX = 12f;
        private const float AIRBOAT_FRAMETIME_MIN = 1e-6f;
        private const float CANNON_MAX_UP_PITCH = 60f;
        private const float CANNON_MAX_DOWN_PITCH = 30f;
        private const float CANNON_MAX_RIGHT_YAW = 165f;
        private const float CANNON_MAX_LEFT_YAW = 75f;
        private const float CANNON_HEAVY_SHOT_INTERVAL = 0.2f;
        private const float CANNON_SHAKE_INTERVAL = 1.0f;
        private const float GUN_WINDUP_TIME = 1.5f;
        private const float FIRING_DISCHARGE_RATE = 1f / 3f;
        private const float SMOOTHED_MIN_VELOCITY = 75f * HU;
        private const float SMOOTHED_MAX_VELOCITY = 150f * HU;
        private const float MAX_SPEED_MPH = 34f;
        private const float MPH_TO_MPS = 0.44704f;
        private const float MAX_SPEED = MAX_SPEED_MPH * MPH_TO_MPS;
        private const float MAX_AMMO = 100f;
        private const float RECHARGE_RATE = 15f;
        private const float DRAIN_RATE = 10f;
        private const float AIRBOAT_FATAL_STRESS = 5000f;
        private const float MASS = 500f;
        private const float ENGINE_IDLE_VOLUME = 0.22f;
        private const float ENGINE_MAX_VOLUME = 0.62f;
        private const float ENGINE_MIN_PITCH = 0.8f;
        private const float ENGINE_MAX_PITCH = 1.4f;
        private const float ENGINE_DUCK_TIME = 4f;
        private const float FAN_MIN_VOLUME = 0.0f;
        private const float FAN_MAX_VOLUME = 0.82f;
        private const float FAN_DUCK_VOLUME = 0.22f;
        private const float FAN_CHANGE_VOLUME_TIME = 1f;
        private const float FAN_DUCK_TIME = 2f;
        private const float FRONT_WHEEL_RADIUS = 10f * HU;
        private const float WHEEL_SPRING = 60f;
        private const float WHEEL_SPRING_DAMPING = 4f;
        private const float MAX_BODY_FORCE = 625f;
        private const float ENGINE_POWER = 10f;
        private const float REVERSE_POWER = 7.5f;
        private const float PROP_SPIN_MED = 0.2f;
        private const float PROP_SPIN_HIGH = 0.6f;
        private const float GRAVITY = 9.81f;

        public Rigidbody rb;
        public float enginePower = ENGINE_POWER;
        public float turnPower = 900f;
        public float hoverHeight = 0.7f;
        public float hoverForce = 250f;
        public float buoyancyPointOffset = 1.5f;
        public Transform WeaponAim;
        public Transform Crosshair;
        public Transform ShootPoint;
        public AudioClip shootLoop;
        public AudioClip[] lastShoot;
        public AudioSource weaponAudio;
        public ParticleSystem muzzleFlash;
        public Animator animator;
        public float shootCooldown = 0.08f;
        public bool isShooting = false;
        public Vector3 baseControllerPos;
        public Vector3 aimDirection;
        public bool isInsideOfMe = false;
        public bool canPlayEngineAudio = true;
        public bool hasPlayedStartAudio = false;
        public AudioSource fanAudio;
        public AudioClip FanIdle;
        public AudioClip FanMoving;
        public AudioClip EngineIdle;
        public AudioClip EngineMoving;
        public AirboatPlatoon leftPlatoon;
        public AirboatPlatoon rightPlatoon;
        public bool isOnWater;
        public int ammoCount = 0;
        public bool headlightIsOn;
        public float lastShootTime = 0f;
        public bool didPlayLastSound = false;
        private bool m_bHasGun = true;
        private bool m_bUnableToFire = true;
        private bool m_bFadeOutFan;
        private bool m_bForcedExit;
        internal override void ForceExit() => m_bForcedExit = isPlayerControlling;

        // vehicle_airboat.cpp InputEnableGun. a fresh gun shows up fully loaded.
        internal bool HasGun
        {
            get => m_bHasGun;
            set
            {
                m_bHasGun = value;
                ammoCount = value ? (int)MAX_AMMO : -1;
                if (!value) m_nGunState = 0;
                foreach (var part in GetComponentsInChildren<Renderer>(true))
                    if (part.name.StartsWith("Weapon_reference")) part.enabled = value;
            }
        }
        private bool m_bEnterAnimCompleted = true;
        private int m_nGunState;
        private int m_nPrevWaterLevel;
        private int m_nSplashAttachment;
        private int m_iNumberOfEntries;
        private float m_flThrottle;
        private float m_flSpinRate;
        private float m_flTargetSpinRate;
        private float m_flPropTime;
        private float m_flBlurTime;
        private float m_flChargeRemainder;
        private float m_flDrainRemainder;
        private float m_flNextHeavyShotTime;
        private float m_flNextGunShakeTime;
        private float m_flLastImpactEffectTime = -1f;
        private float m_flEngineIdleTime;
        private float m_flEngineDuckTime;
        private float m_flWaterStoppedPitchTime;
        private float m_flAimYaw;
        private float m_flAimPitch;
        private float m_flSteering;
        private float m_flForwardInput;
        private float m_flTurnInput;
        private float m_flSpeed;
        private float m_flPrevThrottle;
        private float m_flNextFireTime;
        private float m_flEngineVolume = ENGINE_IDLE_VOLUME;
        private float m_flEnginePitch = ENGINE_MIN_PITCH;
        private float m_flFanVolume;
        private float m_flFanPitch = 1f;
        private float m_flWaterVolume;
        private Vector3 m_vecLastEyePos;
        private Vector3 m_vecLastEyeTarget;
        private Vector3 m_vecEyeSpeed;
        private Transform muzzleAttachment;
        private Transform gunRefAttachment;
        private Transform splashAttachment;
        private Transform yawBone;
        private Transform pitchBone;
        private Transform viewBone;
        private Transform propellerSolid;
        private Transform propellerBlur;
        private Quaternion yawRest;
        private Quaternion pitchRest;
        private Renderer propellerSolidRenderer;
        private Renderer propellerBlurRenderer;
        private AudioSource splashAudio;
        private AudioSource waterStoppedAudio;
        private AudioSource waterFastAudio;
        private AudioSource fanMaxAudio;
        private Light headlight;
        private bool hasRestPose;
        private int velocityParam = -1;
        private int rightVelocityParam = -1;
        private int gaugeParam = -1;

        // before the animator gets a look in.
        private void Awake() => StraightenModel();

        protected override void Start()
        {
            base.Start();
            if (rb == null) rb = GetComponent<Rigidbody>();
            useBuiltInAudio = false;
            if (rb != null)
            {
                rb.mass = MASS;
                rb.useGravity = true;
                rb.drag = 0f;
                rb.angularDrag = 0.15f;
                rb.centerOfMass = new Vector3(0f, -10f, 5f) * HU;
                rb.maxAngularVelocity = 720f * Mathf.Deg2Rad;
                rb.interpolation = RigidbodyInterpolation.Interpolate;
            }

            Transform engineTransform = FindNode("EngineAudio");
            engineAudio = engineTransform != null ? engineTransform.GetComponent<AudioSource>() : GetComponent<AudioSource>();
            if (engineAudio == null) engineAudio = gameObject.AddComponent<AudioSource>();
            engineAudio.playOnAwake = false;
            engineAudio.loop = true;
            engineAudio.spatialBlend = 1f;
            engineAudio.rolloffMode = AudioRolloffMode.Logarithmic;
            engineAudio.minDistance = 2f;
            engineAudio.maxDistance = 45f;
            fanAudio = FindNode("Fan")?.GetComponent<AudioSource>();
            if (fanAudio == null && engineTransform != null && engineTransform.childCount > 0)
                fanAudio = engineTransform.GetChild(0).GetComponent<AudioSource>();
            if (fanAudio == null)
            {
                var fanGo = new GameObject("Fan");
                fanGo.transform.SetParent(transform, false);
                fanAudio = fanGo.AddComponent<AudioSource>();
            }
            fanAudio.playOnAwake = false;
            fanAudio.loop = true;
            fanAudio.spatialBlend = 1f;
            fanAudio.minDistance = 2f;
            fanAudio.maxDistance = 45f;

            FanIdle = GSounds.Get("fan_blade_idle_loop1");
            FanMoving = GSounds.Get("fan_blade_fullthrottle_loop1");
            EngineIdle = GSounds.Get("fan_motor_idle_loop1");
            EngineMoving = GSounds.Get("fan_motor_fullthrottle_loop1");
            if (shootLoop == null) shootLoop = ShootLoop;
            if (lastShoot == null || lastShoot.Length == 0) lastShoot = LastShoot;

            Transform left = FindNode("Left");
            Transform right = FindNode("Right");
            if (left != null)
            {
                leftPlatoon = left.GetComponent<AirboatPlatoon>();
                if (leftPlatoon == null) leftPlatoon = left.gameObject.AddComponent<AirboatPlatoon>();
                leftPlatoon.thisBoat = this;
            }
            if (right != null)
            {
                rightPlatoon = right.GetComponent<AirboatPlatoon>();
                if (rightPlatoon == null) rightPlatoon = right.gameObject.AddComponent<AirboatPlatoon>();
                rightPlatoon.thisBoat = this;
            }

            Transform modelRoot = FindNode("airboat (1)") ?? FindNode("airboat");
            if (modelRoot != null) animator = modelRoot.GetComponent<Animator>();
            if (animator == null) animator = GetComponentInChildren<Animator>();
            if (animator != null)
            {
                velocityParam = FindAnimParam(animator, "Velocity");
                rightVelocityParam = FindAnimParam(animator, "RightVelocity");
                gaugeParam = FindAnimParam(animator, "Gauge");
            }

            seatTransform = FindNode("Seat") ?? seatTransform;
            if (seatTransform == null && transform.childCount > 2) seatTransform = transform.GetChild(2);
            WeaponAim = FindNode("WeaponAim");
            Crosshair = FindNode("Aim");
            ShootPoint = ResolveMuzzle();

            weaponAudio = FindNode("WeaponAudio")?.GetComponent<AudioSource>();
            if (weaponAudio == null) weaponAudio = FindNode("Airboat.Pontoon_R")?.GetComponent<AudioSource>();
            if (weaponAudio == null)
            {
                var wa = new GameObject("WeaponAudio");
                wa.transform.SetParent(transform, false);
                weaponAudio = wa.AddComponent<AudioSource>();
            }
            weaponAudio.playOnAwake = false;
            weaponAudio.loop = true;
            weaponAudio.spatialBlend = 1f;
            weaponAudio.minDistance = 3f;
            weaponAudio.maxDistance = 55f;

            muzzleFlash = FindNode("vfx_MuzzleFlash_01")?.GetComponent<ParticleSystem>();
            if (muzzleFlash == null) muzzleFlash = FindNode("AirboatMuzzleFlash")?.GetComponent<ParticleSystem>();

            yawBone = FindNode("Airboat.Weapon_Yaw", "Airboat.Weapon_Pitch");
            pitchBone = FindNode("Airboat.Weapon_Pitch");
            if (yawBone != null && pitchBone != null)
            {
                yawRest = yawBone.localRotation;
                pitchRest = pitchBone.localRotation;
                hasRestPose = true;
            }
            viewBone = FindNode("Airboat.view", "vehicle_driver_eyes");
            propellerSolid = FindNode("Airboat.Propeller_Solid", "PropellerSolid_reference");
            propellerBlur = FindNode("Airboat.Propeller_Blur2", "PropellerBlur2_reference");
            if (propellerSolid != null) propellerSolidRenderer = propellerSolid.GetComponent<Renderer>();
            if (propellerBlur != null) propellerBlurRenderer = propellerBlur.GetComponent<Renderer>();
            if (propellerBlurRenderer != null) propellerBlurRenderer.enabled = false;

            headlight = FindNode("Headlight")?.GetComponent<Light>();
            EnsureWaterAudio(out waterStoppedAudio, out waterFastAudio);
            splashAudio = rightPlatoon != null && rightPlatoon.MainSource != null ? rightPlatoon.MainSource : weaponAudio;

            if (engineAudio != null)
            {
                engineAudio.clip = EngineIdle;
                engineAudio.volume = 0f;
                engineAudio.pitch = ENGINE_MIN_PITCH;
            }
            if (fanAudio != null)
            {
                fanAudio.clip = FanIdle;
                fanAudio.volume = 0f;
                fanAudio.pitch = 1f;
            }
            ammoCount = m_bHasGun ? 0 : -1;
            m_nGunState = 0;
            m_vecLastEyePos = transform.position;
            m_vecLastEyeTarget = transform.position;
            m_flNextFireTime = 0f;
            m_flNextHeavyShotTime = 0f;
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            if (engineAudio != null) engineAudio.Stop();
            if (fanAudio != null) fanAudio.Stop();
            if (weaponAudio != null) weaponAudio.Stop();
        }

        private Transform FindNode(params string[] names)
        {
            for (int i = 0; i < names.Length; i++)
            {
                if (string.IsNullOrEmpty(names[i])) continue;
                Transform t = transform.FindBone(names[i]);
                if (t != null) return t;
            }
            return null;
        }

        private Transform ResolveMuzzle()
        {
            muzzleAttachment = FindNode("muzzle", "ShootPoint", "Airboat.Weapon_Pitch_end", "PewPewPoint");
            return muzzleAttachment;
        }

        private Transform ResolveGunRef()
        {
            if (gunRefAttachment == null)
                gunRefAttachment = FindNode("gun", "Airboat.Weapon_Yaw", "Airboat.Weapon_Pitch", "ShootPoint");
            return gunRefAttachment;
        }

        private Transform ResolveSplash()
        {
            if (splashAttachment == null)
                splashAttachment = FindNode("splash_pt", "Airboat.Hull", "Airboat.Pontoon_L", "Airboat.Pontoon_R");
            return splashAttachment;
        }

        private static int FindAnimParam(Animator a, string name)
        {
            if (a == null || a.runtimeAnimatorController == null) return -1;
            var parameters = a.parameters;
            for (int i = 0; i < parameters.Length; i++)
                if (parameters[i].name == name) return parameters[i].nameHash;
            return -1;
        }

        private void EnsureWaterAudio(out AudioSource stopped, out AudioSource fast)
        {
            stopped = null;
            fast = null;
            Transform audioRoot = FindNode("WaterAudio");
            if (audioRoot == null)
            {
                var go = new GameObject("WaterAudio");
                go.transform.SetParent(transform, false);
                audioRoot = go.transform;
            }
            stopped = audioRoot.Find("Stopped")?.GetComponent<AudioSource>();
            if (stopped == null)
            {
                var go = new GameObject("Stopped");
                go.transform.SetParent(audioRoot, false);
                stopped = go.AddComponent<AudioSource>();
            }
            fast = audioRoot.Find("Fast")?.GetComponent<AudioSource>();
            if (fast == null)
            {
                var go = new GameObject("Fast");
                go.transform.SetParent(audioRoot, false);
                fast = go.AddComponent<AudioSource>();
            }
            stopped.playOnAwake = false;
            stopped.loop = true;
            stopped.clip = GSounds.Get("pontoon_stopped_water_loop1");
            stopped.volume = 0f;
            stopped.spatialBlend = 1f;
            stopped.minDistance = 2f;
            stopped.maxDistance = 40f;
            fast.playOnAwake = false;
            fast.loop = true;
            fast.clip = GSounds.Get("pontoon_fast_water_loop2");
            fast.volume = 0f;
            fast.spatialBlend = 1f;
            fast.minDistance = 2f;
            fast.maxDistance = 40f;
        }

        protected override void OnVehicleEntered()
        {
            base.OnVehicleEntered();
            if (engineAudio != null)
            {
                AudioClip start = GSounds.Get("fan_motor_start1");
                if (start != null)
                {
                    engineAudio.PlayOneShot(start, 0.8f);
                    m_flEngineIdleTime = Time.time + start.length - 0.1f;
                }
                else
                {
                    m_flEngineIdleTime = Time.time;
                }
            }
            m_iNumberOfEntries++;
            isShooting = false;
            m_bEnterAnimCompleted = true;
        }

        protected override void OnVehicleExited()
        {
            base.OnVehicleExited();
            if (engineAudio != null)
            {
                AudioClip stop = GSounds.Get("fan_motor_shut_off1");
                if (stop != null) engineAudio.PlayOneShot(stop, 0.8f);
                engineAudio.volume = 0f;
                engineAudio.Stop();
            }
            if (fanAudio != null)
            {
                fanAudio.volume = 0f;
                fanAudio.Stop();
            }
            if (weaponAudio != null) weaponAudio.Stop();
            if (waterStoppedAudio != null) waterStoppedAudio.volume = 0f;
            if (waterFastAudio != null) waterFastAudio.volume = 0f;
            m_flEngineVolume = ENGINE_IDLE_VOLUME;
            m_flEnginePitch = ENGINE_MIN_PITCH;
            m_flEngineDuckTime = 0f;
            m_flFanVolume = 0f;
            m_flFanPitch = 1f;
            if (headlightIsOn) HeadlightTurnOff();
            if (m_nGunState != 0)
            {
                m_nGunState = 0;
                EmitSound("Airboat.FireGunRevDown");
            }
            isShooting = false;
        }

        public override void OnPlayerExit()
        {
            if (!CanExitVehicle() && gameObject.activeInHierarchy) return;
            base.OnPlayerExit();
        }

        public bool CanEnterVehicle()
        {
            if (m_bForcedExit) return false;
            float speed = Mathf.Abs(Vector3.Dot(rb != null ? rb.velocity : Vector3.zero, transform.forward));
            if (speed > AIRBOAT_LOCK_SPEED) return false;
            return !IsOverturned();
        }

        public bool CanExitVehicle()
        {
            float speed = Mathf.Abs(Vector3.Dot(rb != null ? rb.velocity : Vector3.zero, transform.forward));
            return speed <= AIRBOAT_LOCK_SPEED && !IsOverturned();
        }

        protected override bool CanPlayerEnter()
        {
            return CanEnterVehicle() && base.CanPlayerEnter();
        }

        private bool IsOverturned()
        {
            return Vector3.Dot(transform.up, Vector3.up) < 0.2f;
        }

        private void Update()
        {
            UpdateShoothair();
            if (animator != null)
            {
                float speed = rb != null ? rb.velocity.magnitude : 0f;
                if (velocityParam != -1) animator.SetFloat(velocityParam, speed);
                if (rightVelocityParam != -1) animator.SetFloat(rightVelocityParam, m_flTurnInput);
            }
        }

        private void LateUpdate()
        {
            if (hull != null) hull.localRotation = hullRest;
            if (!hasRestPose || yawBone == null || pitchBone == null) return;
            Transform yawParent = yawBone.parent;
            // turning clockwise in a mirror is anticlockwise.
            float hand = modelMirrored ? -1f : 1f;
            Vector3 yawAxis = yawParent.InverseTransformVector(transform.up).normalized;
            yawBone.localRotation = Quaternion.AngleAxis(m_flAimYaw * hand, yawAxis) * yawRest;
            Vector3 pitchAxis = Quaternion.Inverse(yawRest) * yawParent.InverseTransformVector(transform.right).normalized;
            pitchBone.localRotation = Quaternion.AngleAxis(-m_flAimPitch * hand, pitchAxis) * pitchRest;
        }

        protected override void FixedUpdate()
        {
            base.FixedUpdate();
            UpdateWaterLevel();
            ApplyHoverAndBuoyancy();
            DriveVehicle(Time.fixedDeltaTime);
            Think();
            UpdateGunState(isShooting);
            PreventFlipping();
        }

        protected override Vector2 GetMovementInput(ControllerInputPoller inputPoller, Keyboard keyboard)
        {
            float forward = 0f;
            float turn = 0f;
            if (inputPoller != null)
            {
                forward = inputPoller.leftControllerPrimary2DAxis.y;
                turn = inputPoller.rightControllerPrimary2DAxis.x;
            }
            if (keyboard != null)
            {
                if (keyboard.wKey.isPressed) forward += 1f;
                if (keyboard.sKey.isPressed) forward -= 1f;
                if (keyboard.aKey.isPressed) turn -= 1f;
                if (keyboard.dKey.isPressed) turn += 1f;
            }
            if (Gamepad.current != null)
            {
                forward += Gamepad.current.leftStick.y.ReadValue();
                turn += Gamepad.current.leftStick.x.ReadValue();
            }
            return new Vector2(Mathf.Clamp(turn, -1f, 1f), Mathf.Clamp(forward, -1f, 1f));
        }

        protected override void ApplyVehiclePhysics(Vector2 movementInput, bool primaryAction, bool secondaryAction)
        {
            m_flTurnInput = -Mathf.Clamp(movementInput.x, -1f, 1f);
            m_flForwardInput = Mathf.Clamp(movementInput.y, -1f, 1f);
            m_flThrottle = m_flForwardInput;
            if (rb == null) return;
            if (!SimulatesVehicle && !isPlayerControlling) return;
            Vector3 forwardDir = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
            if (forwardDir.sqrMagnitude < 0.001f) forwardDir = transform.forward;
            forwardDir.Normalize();
            Vector3 flatVelocity = Vector3.ProjectOnPlane(rb.velocity, Vector3.up);
            float forwardSpeed = Vector3.Dot(flatVelocity, forwardDir);
            float throttle = m_flForwardInput;
            float speedRatio = Mathf.Clamp01(Mathf.Abs(forwardSpeed) / MAX_SPEED);
            float accel = throttle >= 0f ? enginePower : enginePower * 0.75f;
            if (throttle != 0f)
            {
                float maxSpeed = throttle > 0f ? MAX_SPEED : MAX_SPEED;
                float excess = Mathf.Abs(forwardSpeed) / maxSpeed;
                float falloff = Mathf.Clamp01(1f - excess);
                Vector3 force = forwardDir * (throttle * accel * falloff);
                rb.AddForce(force, ForceMode.Acceleration);
            }

            float steerDegrees = Mathf.Lerp(60f, 60f, speedRatio);
            float steeringRate = Mathf.Lerp(8f, 3f, speedRatio);
            float targetSteer = -m_flTurnInput * steerDegrees / 60f;
            m_flSteering = Mathf.MoveTowards(m_flSteering, targetSteer, steeringRate * Time.fixedDeltaTime);
            float targetYawRate = m_flSteering * Mathf.Lerp(1.85f, 0.65f, speedRatio);
            Vector3 localAngular = transform.InverseTransformDirection(rb.angularVelocity);
            localAngular.y = Mathf.Lerp(localAngular.y, targetYawRate, Time.fixedDeltaTime * 4.5f);
            localAngular.x = Mathf.Lerp(localAngular.x, 0f, Time.fixedDeltaTime * 3f);
            localAngular.z = Mathf.Lerp(localAngular.z, 0f, Time.fixedDeltaTime * 3f);
            rb.angularVelocity = transform.TransformDirection(localAngular);

            Vector3 lateral = flatVelocity - forwardDir * forwardSpeed;
            float lateralGrip = isOnWater ? 1.6f : 4.5f;
            rb.AddForce(-lateral * lateralGrip, ForceMode.Acceleration);
            if (isOnWater)
            {
                rb.AddForce(-flatVelocity * (0.12f + speedRatio * 0.18f), ForceMode.Acceleration);
                rb.angularVelocity *= Mathf.Clamp01(1f - 0.6f * Time.fixedDeltaTime);
            }
            else
            {
                rb.AddForce(-flatVelocity * 0.03f, ForceMode.Acceleration);
            }
            m_flSpeed = Vector3.Dot(rb.velocity, transform.forward) / MPH_TO_MPS;
        }

        private void DriveVehicle(float flFrameTime)
        {
            if (isPlayerControlling || drivingGNPC != null)
            {
                UpdateSplashEffects();
            }
        }

        private void UpdateWaterLevel()
        {
            if (MapWater == null && (Plugin.Instance == null || Plugin.Instance.allWaterVolumes == null))
            {
                isOnWater = false;
                return;
            }
            Vector3[] probes = GetHullProbes();
            float surface = float.MinValue;
            int level = 0;
            for (int i = 0; i < probes.Length; i++)
            {
                Vector3 p = probes[i];
                for (int w = 0; MapWater == null && w < Plugin.Instance.allWaterVolumes.Count; w++)
                {
                    var water = Plugin.Instance.allWaterVolumes[w];
                    if (water == null || !water.IsPointInsideXZ(p)) continue;
                    float y = water.GetSurfaceY();
                    if (p.y <= y && y > surface)
                    {
                        surface = y;
                        level = 1;
                    }
                }
                if (p.y <= GetWaterSurfaceAt(p, out float s) && s > surface)
                {
                    surface = s;
                    level = 1;
                }
            }
            isOnWater = level != 0;
        }

        private float GetWaterSurfaceAt(Vector3 p, out float surface)
        {
            surface = MapWater?.Invoke(p) ?? float.MinValue;
            if (MapWater != null) return surface;
            if (Plugin.Instance == null || Plugin.Instance.allWaterVolumes == null) return surface;
            for (int i = 0; i < Plugin.Instance.allWaterVolumes.Count; i++)
            {
                var water = Plugin.Instance.allWaterVolumes[i];
                if (water == null || !water.IsPointInsideXZ(p)) continue;
                float y = water.GetSurfaceY();
                if (y > surface) surface = y;
            }
            return surface;
        }

        private Vector3[] GetHullProbes()
        {
            Transform fl = FindNode("raytrace_fl", "wheel_fl", "Airboat.Pontoon_L");
            Transform fr = FindNode("raytrace_fr", "wheel_fr", "Airboat.Pontoon_R");
            Transform rl = FindNode("raytrace_rl", "wheel_rl", "Airboat.Pontoon_L_Root");
            Transform rr = FindNode("raytrace_rr", "wheele_rr", "Airboat.Pontoon_R_Root");
            Vector3 center = transform.position;
            Vector3 p1 = fl != null ? fl.position : center + transform.forward * 1.3f - transform.right * 0.55f;
            Vector3 p2 = fr != null ? fr.position : center + transform.forward * 1.3f + transform.right * 0.55f;
            Vector3 p3 = rl != null ? rl.position : center - transform.forward * 1.2f - transform.right * 0.55f;
            Vector3 p4 = rr != null ? rr.position : center - transform.forward * 1.2f + transform.right * 0.55f;
            return new[] { p1, p2, p3, p4 };
        }

        private void ApplyHoverAndBuoyancy()
        {
            if (rb == null) return;
            Vector3[] probes = GetHullProbes();
            float probeLength = Mathf.Max(0.35f, hoverHeight * 1.25f);
            for (int i = 0; i < probes.Length; i++)
            {
                Vector3 p = probes[i];
                float supportDepth = 0f;
                Vector3 supportPoint = p;
                if (p.y <= GetWaterSurfaceAt(p, out float surface) && surface > float.MinValue)
                {
                    supportDepth = Mathf.Clamp01((surface - p.y) / Mathf.Max(0.05f, hoverHeight));
                    supportPoint = new Vector3(p.x, surface, p.z);
                }
                if (Physics.Raycast(p, Vector3.down, out RaycastHit hit, probeLength, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (hit.collider != null && hit.collider.transform.IsChildOf(transform)) { }
                    else
                    {
                        float compression = Mathf.Clamp01(1f - hit.distance / probeLength);
                        if (compression > supportDepth)
                        {
                            supportDepth = compression;
                            supportPoint = hit.point;
                        }
                    }
                }
                if (supportDepth <= 0f) continue;
                Vector3 pointVel = rb.GetPointVelocity(supportPoint);
                float springAccel = (WHEEL_SPRING * 0.35f) * supportDepth;
                float dampAccel = -pointVel.y * Mathf.Clamp(WHEEL_SPRING_DAMPING * 0.45f, 0.8f, 3f);
                float totalAccel = Mathf.Clamp(springAccel + dampAccel, -MAX_BODY_FORCE, MAX_BODY_FORCE);
                rb.AddForceAtPosition(Vector3.up * totalAccel, supportPoint, ForceMode.Acceleration);
                if (isOnWater)
                {
                    Vector3 flatVel = Vector3.ProjectOnPlane(rb.GetPointVelocity(supportPoint), Vector3.up);
                    rb.AddForceAtPosition(-flatVel * 1.1f, supportPoint, ForceMode.Acceleration);
                }
            }
            if (isOnWater && rb.velocity.y < -8f && Time.time >= m_flLastImpactEffectTime)
            {
                m_flLastImpactEffectTime = Time.time + 0.4f;
                if (rb.velocity.y * (1f / HU) < -200f) CreateSplash(1);
                else if (rb.velocity.y * (1f / HU) < -400f) CreateSplash(0);
            }
        }

        private void Think()
        {
            UpdatePropeller();
            UpdateGauge();
            UpdateSound();
            if (m_bHasGun && m_nGunState == 0)
                RechargeAmmo();
            if (isPlayerControlling && m_bHasGun)
            {
                Vector3 aimPoint = ComputeAimPoint();
                AimGunAt(aimPoint, Time.fixedDeltaTime);
            }
            if (m_bForcedExit && isPlayerControlling)
            {
                m_bForcedExit = false;
                if (CanExitVehicle()) base.OnPlayerExit();
            }
        }

        private void UpdatePropeller()
        {
            float target = m_flThrottle;
            if (target == 0f && isPlayerControlling) target = PROP_SPIN_MED;
            float prev = m_flSpinRate;
            if (m_flSpinRate < target)
            {
                m_flSpinRate += Time.fixedDeltaTime * (target > 0f ? 1f : 0.4f);
                if (m_flSpinRate > target) m_flSpinRate = target;
            }
            else if (m_flSpinRate > target)
            {
                m_flSpinRate -= Time.fixedDeltaTime * 0.4f;
                if (m_flSpinRate < target) m_flSpinRate = target;
            }
            if (Mathf.Abs(m_flSpinRate) > PROP_SPIN_HIGH)
            {
                if (Mathf.Abs(prev) <= PROP_SPIN_HIGH)
                {
                    SetPropellerVisible(true, true);
                    PlayAnimator("propeller_spin1");
                }
            }
            else if (Mathf.Abs(m_flSpinRate) > PROP_SPIN_MED)
            {
                if (Mathf.Abs(prev) <= PROP_SPIN_MED || Mathf.Abs(prev) > PROP_SPIN_HIGH)
                {
                    SetPropellerVisible(true, true);
                    PlayAnimator("propeller_spin1");
                }
            }
            else if (Mathf.Abs(prev) > PROP_SPIN_MED)
            {
                SetPropellerVisible(true, false);
                PlayAnimator("propeller_spin1");
            }
            if (propellerSolid != null && propellerSolidRenderer != null)
                propellerSolid.Rotate(Vector3.forward, m_flSpinRate * 1800f * Time.fixedDeltaTime, Space.Self);
            if (propellerBlur != null && propellerBlurRenderer != null && propellerBlurRenderer.enabled)
                propellerBlur.Rotate(Vector3.forward, m_flSpinRate * 1800f * Time.fixedDeltaTime, Space.Self);
            m_flPrevThrottle = m_flThrottle;
        }

        private void SetPropellerVisible(bool solid, bool blur)
        {
            if (propellerSolidRenderer != null) propellerSolidRenderer.enabled = solid;
            if (propellerBlurRenderer != null) propellerBlurRenderer.enabled = blur;
        }

        private void PlayAnimator(string state)
        {
            if (animator == null || animator.layerCount == 0) return;
            int hash = Animator.StringToHash(state);
            if (animator.HasState(0, hash)) animator.CrossFadeInFixedTime(hash, 0.05f);
        }

        private void UpdateGauge()
        {
            float speed = Mathf.Abs(m_flSpeed);
            float ratio = Mathf.Clamp01(speed / MAX_SPEED_MPH);
            if (animator != null && gaugeParam != -1) animator.SetFloat(gaugeParam, ratio);
            if (viewBone != null) { }
        }

        private void UpdateSound()
        {
            if (!isPlayerControlling && drivingGNPC == null) return;
            float speed = Mathf.Abs(m_flSpeed);
            float speedRatio = Mathf.Clamp01(speed / MAX_SPEED_MPH);
            UpdateWeaponSound();
            UpdateEngineSound(speedRatio);
            UpdateFanSound(speedRatio);
            UpdateWaterSound(speedRatio);
        }

        private void UpdateWeaponSound()
        {
            if (!m_bHasGun || weaponAudio == null) return;
            bool firing = m_nGunState != 0 && ammoCount > 0;
            if (firing)
            {
                if (shootLoop != null && weaponAudio.clip != shootLoop)
                {
                    weaponAudio.clip = shootLoop;
                    weaponAudio.loop = true;
                }
                if (shootLoop != null && !weaponAudio.isPlaying) weaponAudio.Play();
                weaponAudio.volume = 1f;
            }
            else if (weaponAudio.isPlaying)
            {
                weaponAudio.Stop();
            }
        }

        private void UpdateEngineSound(float speedRatio)
        {
            if (engineAudio == null) return;
            if (Time.time < m_flEngineIdleTime) return;
            if (m_flEngineDuckTime <= 0f)
            {
                engineAudio.clip = EngineIdle;
                engineAudio.loop = true;
                engineAudio.volume = ENGINE_MAX_VOLUME;
                engineAudio.pitch = 1f;
                engineAudio.Play();
                m_flEngineDuckTime = Time.time + ENGINE_DUCK_TIME;
                m_flEngineVolume = ENGINE_MAX_VOLUME;
                m_flEnginePitch = 1f;
            }
            else if (Time.time > m_flEngineDuckTime)
            {
                float targetVolume = Mathf.Lerp(ENGINE_IDLE_VOLUME, ENGINE_MAX_VOLUME, speedRatio);
                float targetPitch = Mathf.Lerp(ENGINE_MIN_PITCH, ENGINE_MAX_PITCH, speedRatio);
                m_flEngineVolume = Mathf.MoveTowards(m_flEngineVolume, targetVolume, Time.fixedDeltaTime * 2f);
                m_flEnginePitch = Mathf.MoveTowards(m_flEnginePitch, targetPitch, Time.fixedDeltaTime * 1.5f);
                engineAudio.volume = m_flEngineVolume;
                engineAudio.pitch = m_flEnginePitch;
                AudioClip wanted = speedRatio >= 0.55f ? EngineMoving : EngineIdle;
                if (wanted != null && engineAudio.clip != wanted)
                {
                    engineAudio.clip = wanted;
                    engineAudio.loop = true;
                    engineAudio.Play();
                }
            }
            else
            {
                engineAudio.volume = Mathf.MoveTowards(engineAudio.volume, ENGINE_IDLE_VOLUME, Time.fixedDeltaTime * 0.5f);
                engineAudio.pitch = Mathf.MoveTowards(engineAudio.pitch, ENGINE_MIN_PITCH, Time.fixedDeltaTime * 0.4f);
            }
        }

        private void UpdateFanSound(float speedRatio)
        {
            if (fanAudio == null) return;
            float throttle = Mathf.Abs(m_flThrottle);
            float targetVolume;
            float targetPitch;
            if (speedRatio >= 0.8f)
            {
                targetVolume = Mathf.Lerp(FAN_MAX_VOLUME, FAN_MIN_VOLUME, Mathf.InverseLerp(0.8f, 1f, speedRatio));
                targetPitch = Mathf.Clamp(1f + (speedRatio - 0.8f) * 0.8f, 0.8f, 1.6f);
                if (!m_bFadeOutFan)
                {
                    m_bFadeOutFan = true;
                    targetVolume = FAN_DUCK_VOLUME;
                }
            }
            else
            {
                m_bFadeOutFan = false;
                targetVolume = Mathf.Lerp(FAN_MIN_VOLUME, FAN_MAX_VOLUME, throttle);
                targetPitch = Mathf.Clamp(0.2f + throttle, 0.2f, 1.2f);
            }
            m_flFanVolume = Mathf.MoveTowards(m_flFanVolume, targetVolume, Time.fixedDeltaTime / FAN_CHANGE_VOLUME_TIME);
            m_flFanPitch = Mathf.MoveTowards(m_flFanPitch, targetPitch, Time.fixedDeltaTime * 0.4f);
            fanAudio.volume = m_flFanVolume;
            fanAudio.pitch = m_flFanPitch;
            AudioClip wanted = speedRatio >= 0.8f ? FanMoving : FanIdle;
            if (wanted != null && fanAudio.clip != wanted)
            {
                fanAudio.clip = wanted;
                fanAudio.loop = true;
                if (fanAudio.volume > 0f) fanAudio.Play();
            }
            if (fanAudio.volume > 0f && !fanAudio.isPlaying) fanAudio.Play();
        }

        private void UpdateWaterSound(float speedRatio)
        {
            int nWaterLevel = isOnWater ? 1 : 0;
            if (nWaterLevel == 0)
            {
                m_flWaterVolume = Mathf.MoveTowards(m_flWaterVolume, 0f, Time.fixedDeltaTime * 2f);
                if (waterStoppedAudio != null) waterStoppedAudio.volume = m_flWaterVolume;
                if (waterFastAudio != null) waterFastAudio.volume = 0f;
                m_nPrevWaterLevel = 0;
                return;
            }
            if (m_nPrevWaterLevel == 0 && rb != null)
            {
                Vector3 v = rb.velocity;
                if (Mathf.Abs(v.x) > 400f * HU || Mathf.Abs(v.y) > 400f * HU || Mathf.Abs(v.z) > 400f * HU)
                {
                    EmitSound("Airboat_impact_splash");
                    if (Mathf.Abs(v.y) > 200f * HU) EmitSound("Airboat_impact_hard");
                }
            }
            if (speedRatio <= 0.1f)
            {
                m_flWaterVolume = Mathf.MoveTowards(m_flWaterVolume, 1f, Time.fixedDeltaTime * 0.5f);
                if (waterStoppedAudio != null)
                {
                    waterStoppedAudio.volume = m_flWaterVolume * 0.5f;
                    if (!waterStoppedAudio.isPlaying && waterStoppedAudio.clip != null) waterStoppedAudio.Play();
                    if (Time.time > m_flWaterStoppedPitchTime)
                    {
                        m_flWaterStoppedPitchTime = Time.time + Random.Range(2f, 4f);
                        waterStoppedAudio.pitch = Random.Range(0.9f, 1.1f);
                    }
                }
            }
            else
            {
                m_flWaterVolume = Mathf.MoveTowards(m_flWaterVolume, 0f, Time.fixedDeltaTime * 1f);
                if (waterStoppedAudio != null) waterStoppedAudio.volume = m_flWaterVolume * 0.5f;
            }
            if (waterFastAudio != null)
            {
                waterFastAudio.volume = speedRatio * 0.6f;
                if (waterFastAudio.volume > 0f && !waterFastAudio.isPlaying && waterFastAudio.clip != null) waterFastAudio.Play();
            }
            m_nPrevWaterLevel = nWaterLevel;
        }

        private void UpdateSplashEffects()
        {
            if (!isOnWater) return;
            if (Time.time - m_flLastImpactEffectTime > 0.25f && rb != null && rb.velocity.magnitude > 2f)
            {
                m_flLastImpactEffectTime = Time.time;
                CreateSplash(0);
            }
        }

        private void CreateSplash(int nSplashType)
        {
            if (!isOnWater) return;
            if (nSplashType == 0)
            {
                if (splashAudio != null)
                {
                    AudioClip clip = GSounds.Get("pontoon_splash1");
                    if (clip != null) splashAudio.PlayOneShot(clip, 0.5f);
                }
            }
            else
            {
                if (splashAudio != null)
                {
                    AudioClip clip = GSounds.Get("pontoon_splash2");
                    if (clip != null) splashAudio.PlayOneShot(clip, 0.6f);
                }
            }
        }

        private void EmitSound(string name)
        {
            if (name == "Airboat_impact_splash" || name == "Airboat_impact_hard")
            {
                if (splashAudio != null)
                {
                    AudioClip clip = GSounds.Get(name == "Airboat_impact_splash" ? "pontoon_splash1" : "pontoon_impact_hard1");
                    if (clip != null) splashAudio.PlayOneShot(clip);
                }
            }
            else if (name == "Airboat.FireGunRevDown")
            {
                if (weaponAudio != null && lastShoot != null && lastShoot.Length > 0)
                {
                    AudioClip clip = lastShoot[Random.Range(0, lastShoot.Length)];
                    if (clip != null) weaponAudio.PlayOneShot(clip);
                }
            }
        }

        private void UpdateGunState(bool attack)
        {
            if (!m_bHasGun) return;
            if (attack && ammoCount > 0)
            {
                if (m_nGunState == 0) m_nGunState = 1;
                if (Time.time >= m_flNextFireTime)
                {
                    m_flNextFireTime = Time.time + 1f / 66f;
                    RemoveAmmo(FIRING_DISCHARGE_RATE * 60f * Time.fixedDeltaTime);
                    FireGun();
                    if (ammoCount <= 0)
                    {
                        ammoCount = 0;
                        EmitSound("Airboat.FireGunRevDown");
                    }
                }
            }
            else if (m_nGunState != 0)
            {
                if (ammoCount > 0) EmitSound("Airboat.FireGunRevDown");
                m_nGunState = 0;
            }
        }

        private void RemoveAmmo(float flAmmoAmount)
        {
            m_flDrainRemainder += flAmmoAmount;
            int nAmmoToRemove = (int)m_flDrainRemainder;
            m_flDrainRemainder -= nAmmoToRemove;
            ammoCount -= nAmmoToRemove;
            if (ammoCount < 0)
            {
                ammoCount = 0;
                m_flDrainRemainder = 0f;
            }
        }

        private void RechargeAmmo()
        {
            if (!m_bHasGun)
            {
                ammoCount = -1;
                return;
            }
            if (ammoCount >= MAX_AMMO) return;
            float flChargeAmount = RECHARGE_RATE * Time.fixedDeltaTime;
            if (m_flDrainRemainder != 0f)
            {
                if (m_flDrainRemainder >= flChargeAmount)
                {
                    m_flDrainRemainder -= flChargeAmount;
                    return;
                }
                flChargeAmount -= m_flDrainRemainder;
                m_flDrainRemainder = 0f;
            }
            m_flChargeRemainder += flChargeAmount;
            int nAmmoToAdd = (int)m_flChargeRemainder;
            m_flChargeRemainder -= nAmmoToAdd;
            ammoCount += nAmmoToAdd;
            if (ammoCount > MAX_AMMO)
            {
                ammoCount = (int)MAX_AMMO;
                m_flChargeRemainder = 0f;
            }
        }

        // the model came in inside out: valve's right handed numbers, pasted straight into unity. everything on the right ended up
        // on the left, gun included. the animations also spin the hull backwards, but only once somebody looks at it.
        // put it right here so nothing else has to know.
        private bool modelMirrored;
        private Transform hull;
        private Quaternion hullRest;
        private void StraightenModel()
        {
            hull = transform.FindBone("Airboat.Hull");
            if (hull == null) return;
            hullRest = hull.localRotation;
            Transform model = hull;
            while (model.parent != null && model.parent != transform) model = model.parent;

            // the propeller never lies, it's always on the back.
            Transform propeller = FindNode("Airboat.Propeller_Solid", "Airboat.Propeller_Blur2");
            if (propeller != null && transform.InverseTransformPoint(propeller.position).z > 0f)
            {
                Quaternion about = Quaternion.Euler(0f, 180f, 0f);
                model.localPosition = about * model.localPosition;
                model.localRotation = about * model.localRotation;
            }

            Transform right = FindNode("Airboat.Pontoon_R");
            if (right != null && transform.InverseTransformPoint(right.position).x < 0f)
            {
                Vector3 position = model.localPosition, scale = model.localScale;
                model.localPosition = new Vector3(-position.x, position.y, position.z);
                model.localScale = new Vector3(-scale.x, scale.y, scale.z);
            }
            modelMirrored = hull.localToWorldMatrix.determinant < 0f;
        }

        private Vector3 ComputeAimPoint()
        {
            if (HEVSuit.Instance != null && HEVSuit.Instance.rightHEVHand != null && XRSettings.isDeviceActive)
            {
                Vector3 eye = HEVSuit.Instance.rightHEVHand.handTransform.position;
                Vector3 dir = HEVSuit.Instance.rightHEVHand.handTransform.forward;
                if (Physics.Raycast(eye, dir, out RaycastHit hit, 4096f * HU, ~0, QueryTriggerInteraction.Ignore))
                    return hit.point;
                return eye + dir * (4096f * HU);
            }
            Camera cam = Camera.main;
            Vector3 eyePos = cam != null ? cam.transform.position : transform.position + Vector3.up * 1.2f;
            Vector3 eyeDir = cam != null ? cam.transform.forward : transform.forward;
            if (Physics.Raycast(eyePos, eyeDir, out RaycastHit camHit, 4096f * HU, ~0, QueryTriggerInteraction.Ignore))
                return camHit.point;
            return eyePos + eyeDir * (4096f * HU);
        }

        private void AimGunAt(Vector3 aimPos, float flInterval)
        {
            Transform gunRef = ResolveGunRef();
            if (gunRef == null) return;
            Vector3 localTarget = transform.InverseTransformPoint(aimPos) - transform.InverseTransformPoint(gunRef.position);
            if (localTarget.sqrMagnitude < 0.0001f) return;
            float targetYaw = Mathf.Atan2(localTarget.x, localTarget.z) * Mathf.Rad2Deg;
            float targetPitch = Mathf.Atan2(localTarget.y, new Vector2(localTarget.x, localTarget.z).magnitude) * Mathf.Rad2Deg;
            float newYaw = Mathf.Clamp(targetYaw, -CANNON_MAX_LEFT_YAW, CANNON_MAX_RIGHT_YAW);
            float newPitch = Mathf.Clamp(targetPitch, -CANNON_MAX_DOWN_PITCH, CANNON_MAX_UP_PITCH);
            m_bUnableToFire = newYaw != targetYaw || newPitch != targetPitch;
            m_flAimYaw = newYaw;
            m_flAimPitch = newPitch;
        }

        private void FireGun()
        {
            FireGun(isPlayerControlling ? ComputeAimPoint() : transform.position + transform.forward * (1000f * HU));
        }

        private void FireGun(Vector3 targetPos)
        {
            Transform muzzle = ResolveMuzzle();
            if (muzzle == null) return;
            Vector3 gunPos = muzzle.position;
            Vector3 ray = targetPos - gunPos;
            if (ray.sqrMagnitude < 0.0001f) ray = transform.forward;
            ray.Normalize();
            bool heavy = Time.time >= m_flNextHeavyShotTime;
            int shots = heavy ? 1 : 2;
            float cone = heavy ? 0f : 5f;
            float maxRange = 4096f * HU;
            if (muzzleFlash != null) muzzleFlash.Play();
            for (int i = 0; i < shots; i++)
            {
                Vector3 dir = cone > 0f ? RandomConeDirection(ray, cone) : ray;
                Vector3 endPos = gunPos + dir * maxRange;
                if (Physics.Raycast(gunPos, dir, out RaycastHit hit, maxRange, ~0, QueryTriggerInteraction.Ignore))
                    endPos = hit.point;
                if (!SimulatesVehicle)
                {
                    ShootLibrary.Instance.ReplayNetworkShot(BulletType.Airboat, gunPos, dir, transform, 1f);
                    continue;
                }
                ShootLibrary.Instance.FireShot(
                    BulletType.Airboat,
                    gunPos,
                    endPos,
                    GTPlayer.Instance != null ? GTPlayer.Instance.transform : transform,
                    null,
                    1,
                    new List<Transform> { transform }
                );
            }
            if (heavy) m_flNextHeavyShotTime = Time.time + CANNON_HEAVY_SHOT_INTERVAL;
            if (Time.time >= m_flNextGunShakeTime) m_flNextGunShakeTime = Time.time + 0.5f * CANNON_SHAKE_INTERVAL;
            lastShootTime = Time.time;
        }

        private static Vector3 RandomConeDirection(Vector3 dir, float coneDegrees)
        {
            float half = coneDegrees * 0.5f;
            float yaw = Random.Range(-half, half);
            float pitch = Random.Range(-half, half);
            Quaternion rot = Quaternion.AngleAxis(yaw, Vector3.up) * Quaternion.AngleAxis(pitch, Vector3.right);
            return (rot * dir).normalized;
        }

        private void HeadlightTurnOn()
        {
            EmitSound("Airboat_headlight_on");
            headlightIsOn = true;
            if (headlight != null) headlight.enabled = true;
        }

        private void HeadlightTurnOff()
        {
            EmitSound("Airboat_headlight_off");
            headlightIsOn = false;
            if (headlight != null) headlight.enabled = false;
        }

        private void UpdateShoothair()
        {
            if (HEVSuit.Instance == null || HEVSuit.Instance.rightHEVHand == null) return;
            if (Camera.main == null) return;
            if (WeaponAim == null || Crosshair == null) return;
            var networked = GetComponent<NetworkedObject>();
            bool isNetworkedAndMine = networked != null && networked.isMine;
            if (!isInsideOfMe && isPlayerControlling && SimulatesVehicle) isInsideOfMe = true;
            else if (isInsideOfMe && (!isPlayerControlling || !SimulatesVehicle)) isInsideOfMe = false;
            if (!isPlayerControlling)
            {
                if (Crosshair.gameObject.activeSelf) Crosshair.gameObject.SetActive(false);
                if (WeaponAim.gameObject.activeSelf) WeaponAim.gameObject.SetActive(false);
                return;
            }
            if (!Crosshair.gameObject.activeSelf) Crosshair.gameObject.SetActive(true);
            if (!WeaponAim.gameObject.activeSelf) WeaponAim.gameObject.SetActive(true);
            Transform baseTransform = XRSettings.isDeviceActive
                ? HEVSuit.Instance.rightHEVHand.handTransform
                : Camera.main.transform;
            baseControllerPos = baseTransform.position;
            aimDirection = baseTransform.forward;
            if (isInsideOfMe)
            {
                WeaponAim.position = baseControllerPos + aimDirection * 0.5f;
                WeaponAim.rotation = baseTransform.rotation * Quaternion.Euler(-90f, 180f, 0f);
            }
            Crosshair.position = baseControllerPos + aimDirection * 6f;
            Crosshair.LookAt(Camera.main.transform);
            if (isNetworkedAndMine)
                SendCarAction("rotateweapon", PhysNetworking.QuaternionToString(WeaponAim.rotation));
            if (ShootPoint == null) ShootPoint = ResolveMuzzle();
            bool isTrigger = false;
            if (XRSettings.isDeviceActive && HEVSuit.Instance.rightHEVHand.manager != null)
                isTrigger |= HEVSuit.Instance.rightHEVHand.manager.GetInput(HEVSuit.HEVHand.HEVInput.HEVHandInputType.Trigger) > 0.5f;
            if (Mouse.current != null && Mouse.current.leftButton.isPressed) isTrigger = true;
            if (Gamepad.current != null && Gamepad.current.rightTrigger.isPressed) isTrigger = true;
            if (!SimulatesVehicle && !isNetworkedAndMine) return;
            bool wasShooting = isShooting;
            isShooting = isTrigger;
            if (isNetworkedAndMine && isShooting != wasShooting)
                SendCarAction(isShooting ? "startshoot" : "stopshoot");
        }

        public void Shoot(Vector3 targetPos)
        {
            lastShootTime = Time.time;
            FireGun(targetPos);
        }

        protected override void PreventFlipping(float threshold = 10f)
        {
            if (rb == null) return;
            Vector3 up = transform.up;
            if (Vector3.Dot(up, Vector3.up) < 0.65f)
            {
                Vector3 axis = Vector3.Cross(up, Vector3.up);
                float angle = Vector3.Angle(up, Vector3.up) * Mathf.Deg2Rad;
                if (axis.sqrMagnitude > 0.001f)
                {
                    axis.Normalize();
                    rb.AddTorque(axis * (angle * 18f), ForceMode.Acceleration);
                }
            }
            Vector3 localAngular = transform.InverseTransformDirection(rb.angularVelocity);
            localAngular.y = Mathf.Clamp(localAngular.y, -12f, 12f);
            rb.angularVelocity = transform.TransformDirection(localAngular);
            if (Vector3.Dot(transform.up, Vector3.up) < 0.2f && rb.velocity.sqrMagnitude < 1f)
            {
                Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
                if (forward.sqrMagnitude > 0.001f)
                {
                    Quaternion target = Quaternion.LookRotation(forward, Vector3.up);
                    transform.rotation = Quaternion.Slerp(transform.rotation, target, Time.fixedDeltaTime * 0.5f);
                    rb.angularVelocity *= 0.5f;
                }
            }
        }

        public Vector3 GetSmoothedVelocity()
        {
            if (rb == null) return Vector3.zero;
            Vector3 velocity = rb.velocity;
            float speed = velocity.magnitude;
            if (speed >= SMOOTHED_MAX_VELOCITY) return velocity;
            Vector3 forward = transform.forward * Mathf.Max(speed, 1f);
            if (speed <= SMOOTHED_MIN_VELOCITY) return forward;
            float blend = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(SMOOTHED_MIN_VELOCITY, SMOOTHED_MAX_VELOCITY, speed));
            return Vector3.Lerp(forward, velocity, blend);
        }

        public void OnGPhysSerializeView(Dictionary<string, object> data)
        {
            data["isShooting"] = isShooting;
            data["baseControllerPos"] = baseControllerPos.ToString();
            data["aimDirection"] = aimDirection.ToString();
            data["isInsideOfMe"] = isInsideOfMe;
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
