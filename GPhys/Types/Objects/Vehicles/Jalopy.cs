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
using GPhys.Types;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GPhys.Types.Objects.Vehicles
{
    public class Jalopy : GVehicle
    {
        public const float HU = .019f;
        public const float INS2MPH = 3600f / (5280f * 12f);
        public const float MPH2INS = 1f / INS2MPH;
        const float SticksExtents = 400f;
        const float MinWheelDustSpeed = 5f;
        const float DefaultSkidThreshold = 10f;
        const float SkidFactor = .15f;
        const float RadarUpdateFrequency = 1.5f;
        const float RadarUpdateFrequencyFast = .5f;
        const float GarageSteerDamping = .8f;
        const float VehicleAvoidBroadcastRate = .5f;

        public WheelCollider frontLeftWheel;
        public WheelCollider frontRightWheel;
        public WheelCollider rearLeftWheel;
        public WheelCollider rearRightWheel;

        public Transform frontLeftWheelTransform;
        public Transform frontRightWheelTransform;
        public Transform rearLeftWheelTransform;
        public Transform rearRightWheelTransform;

        public float motorTorque = 2500f;
        public float maxSteerAngle = 50f;
        public Transform steeringWheel;
        public float boostMultiplier = 12.0f;
        public float boostDuration = 3.0f;
        public float boostCooldown = 3.0f;
        public ParticleSystem[] boostParticles;
        public ParticleSystem[] wheelDust;
        public ParticleSystem[] wheelWater;

        public bool m_bHasGun;
        public bool m_bRadarEnabled = true;
        // striders and hunters. maps have to ask for it, a spawned one just comes with it.
        public bool m_bRadarDetectsEnemies = true;
        // nobody puts beacons in a sandbox, so there it also points at loose busters and dog.
        internal bool SandboxRadar = true;
        public bool m_bEntranceLocked;
        public bool m_bExitLocked;
        public bool m_bInitialHandbrake;
        public float m_flMinimumSpeedToEnterExit = 10f * HU;
        public float m_flBoostForce = 1.1f;
        public float m_flBoostMaxSpeedMph = 42f;
        public float m_flMaxSpeedMph = 35f;
        public float m_flMaxReverseSpeedMph = 14f;
        public float m_flHorsepower = 350f;
        public float m_flMaxRpm = 4200f;
        public float m_flAxleRatio = 4.56f;
        public float[] m_flGearRatios = { 3.2f, 2.4f, 1.5f, 1.0f, .84f };
        public float m_flShiftUpRpm = 3800f;
        public float m_flShiftDownRpm = 1600f;
        public float m_flAutoBrakeSpeedGain = 1.1f;
        public float m_flAutoBrakeSpeedFactor = 3.0f;
        public float m_flSteeringDegreesSlow = 50f;
        public float m_flSteeringDegreesFast = 18f;
        public float m_flSteeringDegreesBoost = 11f;
        public float m_flSteeringExponent = 1.4f;
        public float m_flSlowCarSpeed = 14f;
        public float m_flFastCarSpeed = 20f;
        public float m_flSlowSteeringRate = 4f;
        public float m_flFastSteeringRate = 2f;
        public float m_flSteeringRestRateSlow = 4f;
        public float m_flSteeringRestRateFast = 2f;
        public float m_flTurnThrottleReduceSlow = .01f;
        public float m_flTurnThrottleReduceFast = 2f;
        public float m_flBrakeSteeringRateFactor = 6f;
        public float m_flThrottleSteeringRestRateFactor = 2f;
        public float m_flBoostSteeringRestRateFactor = 1.7f;
        public float m_flBoostSteeringRateFactor = 1.7f;
        public float m_flPowerSlideAccel = 250f;
        public float m_flFrontWheelRadius = 18f * HU;
        public float m_flRearWheelRadius = 22f * HU;
        public float m_flWheelMass = 100f;
        public float m_flFrontTorqueFactor = .3f;
        public float m_flRearTorqueFactor = .7f;
        public float m_flFrontBrakeFactor = .4f;
        public float m_flRearBrakeFactor = .6f;

        public bool IsEngineOn => m_bIsOn;
        public int SpeedMph => m_nSpeed;
        public int EngineRpm => m_nRPM;
        public float Steering => m_controlsSteering;
        public float Throttle => m_controlsThrottle;
        public bool IsBoostingNow => IsBoosting();
        public bool IsEngineDisabled => m_bEngineDisabled;
        public bool IsBodyInWater => false;
        public bool IsOverturned => Vector3.Dot(transform.up, Vector3.up) < 0f;

        Rigidbody m_body;
        Transform m_eyeAttachment;
        Transform m_engineAttachment;
        Transform m_cargoAttachment;
        Transform m_driverFeetAttachment;
        Transform m_steerWheelBone;
        Transform m_speedoBone;
        Transform m_frontLeftTurnBone;
        Transform m_frontRightTurnBone;
        Transform m_frontLeftSpinBone;
        Transform m_frontRightSpinBone;
        Transform m_rearLeftSpinBone;
        Transform m_rearRightSpinBone;
        Quaternion m_steerWheelRest;
        Quaternion m_speedoRest;
        Quaternion m_flTurnRest, m_frTurnRest, m_flSpinRest, m_frSpinRest, m_rlSpinRest, m_rrSpinRest;
        Vector3 m_flTurnAxis, m_frTurnAxis, m_flSpinAxis, m_frSpinAxis, m_rlSpinAxis, m_rrSpinAxis;

        float m_controlsThrottle;
        float m_controlsSteering;
        float m_controlsBrake;
        float m_controlsBoost;
        bool m_controlsHandbrake;
        bool m_controlsAnalogSteering;
        bool m_bIsOn;
        bool m_bEngineDisabled;
        bool m_bReverse;
        bool m_bLastBoosting;
        bool m_bLastSkid;
        bool m_bBlink;
        float m_flBoostDelay;
        float m_flBoostTimer;
        float m_flTurboTimer;
        float m_flThrottleStartTime;
        float m_flThrottleActiveTime;
        float m_flShiftTimer;
        float m_flCurrentSpeedFraction;
        float m_flSkidSpeed;
        float m_flOverturnedTime;
        float m_flAvoidBroadcastTime;
        float m_flNextRadarUpdateTime;
        float m_flNextWaterSound;
        float m_flLastEngineRpm;
        float m_flWheelSpin;
        float m_flSteerVisual;
        float m_flActionValue;
        float m_flActionSpeed;
        int m_nSpeed;
        int m_nLastSpeed;
        int m_nRPM;
        int m_gearIndex;
        int m_iNumRadarContacts;
        bool m_bLastThrottle;
        bool m_bHadDriver;
        bool m_bStartSoundDone;
        float m_flStateTime;
        string m_currentSound;
        AudioSource m_skidSource;
        AudioSource m_engineOneShotSource;
        readonly List<GameObject> m_hazardLights = new List<GameObject>();
        readonly WheelCollider[] m_wheels = new WheelCollider[4];
        readonly bool[] m_bWheelInWater = new bool[4];
        readonly bool[] m_bWheelWasInWater = new bool[4];
        readonly Vector3[] m_vecWheelContactPoints = new Vector3[4];
        readonly float[] m_flNextRippleTime = new float[4];
        GameObject m_hCargoProp;
        Rigidbody m_cargoBody;
        StriderBuster m_cargoBuster, m_ignoredBuster;
        readonly List<Collider> m_cargoColliders = new List<Collider>();
        readonly HashSet<StriderBuster> m_passingBusters = new HashSet<StriderBuster>();
        float m_flCargoStartTime, m_flIgnoreCargoUntil;
        bool m_bAddingCargo;
        JalopyRadar m_radarScreen;
        Collider m_bodyCollider;
        int m_hazardBlinkStep;
        float m_flHazardTimer;
        bool m_bHazardLightsOn;
        readonly Collider[] m_overlapBuffer = new Collider[8];

        static AudioClip Clip(string name) => GSounds.Get(name);

        protected override void Start()
        {
            base.Start();
            if (!s_jalopies.Contains(this)) s_jalopies.Add(this);
            m_body = GetComponent<Rigidbody>();
            if (m_body == null) m_body = gameObject.AddComponent<Rigidbody>();
            SetupRigidbody();
            ResolveReferences();
            SetupWheelCollider(frontLeftWheel);
            SetupWheelCollider(frontRightWheel);
            SetupWheelCollider(rearLeftWheel);
            SetupWheelCollider(rearRightWheel);
            m_bEntranceLocked = false;
            m_bExitLocked = false;
            m_bInitialHandbrake = false;
            m_gearIndex = 0;
            m_nRPM = Mathf.RoundToInt(800f);
            m_flLastEngineRpm = m_nRPM;
            m_flWheelSpin = 0f;
            ResolveBones();
            CreateSecondaryAudio();
            if (m_body != null)
            {
                m_body.mass = 1000f;
                m_body.drag = .05f;
                m_body.angularDrag = .5f;
                m_body.centerOfMass = new Vector3(0f, 12f * HU, -30f * HU);
                m_body.maxAngularVelocity = 720f * Mathf.Deg2Rad;
                m_body.interpolation = RigidbodyInterpolation.Interpolate;
                m_body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                m_body.useGravity = true;
            }
            ShowRadar(m_bRadarEnabled);
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            s_jalopies.Remove(this);
            DestroyHazardLights();
        }

        void SetupRigidbody()
        {
            if (m_body == null) return;
            m_body.mass = 1000f;
            m_body.drag = .05f;
            m_body.angularDrag = .5f;
            m_body.maxAngularVelocity = 720f * Mathf.Deg2Rad;
        }

        void ResolveReferences()
        {
            if (frontLeftWheel == null) frontLeftWheel = FindWheel("LColF", "WheelFL", "Rig_Buggy.Wheel_FL_Rotate");
            if (frontRightWheel == null) frontRightWheel = FindWheel("RColF", "WheelFR", "Rig_Buggy.Wheel_FR_Rotate");
            if (rearLeftWheel == null) rearLeftWheel = FindWheel("LCol", "WheelRL", "Rig_Buggy.Wheel_RL");
            if (rearRightWheel == null) rearRightWheel = FindWheel("RCol", "WheelRR", "Rig_Buggy.Wheel_RR");
            if (frontLeftWheelTransform == null && frontLeftWheel != null)
                frontLeftWheelTransform = frontLeftWheel.transform.childCount > 0 ? frontLeftWheel.transform.GetChild(0) : null;
            if (frontRightWheelTransform == null && frontRightWheel != null)
                frontRightWheelTransform = frontRightWheel.transform.childCount > 0 ? frontRightWheel.transform.GetChild(0) : null;
            if (rearLeftWheelTransform == null && rearLeftWheel != null)
                rearLeftWheelTransform = rearLeftWheel.transform.childCount > 0 ? rearLeftWheel.transform.GetChild(0) : ReadChildName(rearLeftWheel.transform, "Rig_Buggy.Wheel_RL");
            if (rearRightWheelTransform == null && rearRightWheel != null)
                rearRightWheelTransform = rearRightWheel.transform.childCount > 0 ? rearRightWheel.transform.GetChild(0) : ReadChildName(rearRightWheel.transform, "Rig_Buggy.Wheel_RR");
            if (steeringWheel == null) steeringWheel = findBone("Rig_Buggy.Steer_Wheel");
            if (engineAudio == null) engineAudio = GetComponent<AudioSource>();
            if (m_eyeAttachment == null) m_eyeAttachment = FindAttachment("vehicle_driver_eyes", "Rig_Buggy.view");
            if (m_engineAttachment == null) m_engineAttachment = FindAttachment("vehicle_engine", "Rig_Buggy.Frame");
            if (m_cargoAttachment == null) m_cargoAttachment = FindAttachment("cargo", "Rig_Buggy.Frame");
            if (m_driverFeetAttachment == null) m_driverFeetAttachment = FindAttachment("vehicle_feet_passenger0", "Rig_Buggy.view");
        }

        static Transform ReadChildName(Transform parent, string name)
        {
            if (parent == null) return null;
            for (int i = 0; i < parent.childCount; i++)
                if (parent.GetChild(i).name == name) return parent.GetChild(i);
            return null;
        }

        WheelCollider FindWheel(params string[] names)
        {
            foreach (var name in names)
            {
                var t = findBone(name);
                if (t != null)
                {
                    var wc = t.GetComponent<WheelCollider>();
                    if (wc != null) return wc;
                }
            }
            return null;
        }

        Transform FindAttachment(string attachmentName, string fallbackBone)
        {
            var direct = findBone(attachmentName);
            if (direct != null) return direct;
            return findBone(fallbackBone);
        }

        void ResolveBones()
        {
            if (m_eyeAttachment == null) m_eyeAttachment = FindAttachment("vehicle_driver_eyes", "Rig_Buggy.view");
            if (m_engineAttachment == null) m_engineAttachment = FindAttachment("vehicle_engine", "Rig_Buggy.Frame");
            if (m_cargoAttachment == null) m_cargoAttachment = FindAttachment("cargo", "Rig_Buggy.Frame");
            if (m_driverFeetAttachment == null) m_driverFeetAttachment = FindAttachment("vehicle_feet_passenger0", "Rig_Buggy.view");
            m_steerWheelBone = steeringWheel != null ? steeringWheel : findBone("Rig_Buggy.Steer_Wheel");
            if (steeringWheel == null) steeringWheel = m_steerWheelBone;
            m_speedoBone = findBone("Rig_Buggy.Speedo");
            m_frontLeftTurnBone = findBone("Rig_Buggy.Wheel_FL_Turn");
            m_frontRightTurnBone = findBone("Rig_Buggy.Wheel_FR_Turn");
            m_frontLeftSpinBone = findBone("Rig_Buggy.Wheel_FL_Rotate");
            m_frontRightSpinBone = findBone("Rig_Buggy.Wheel_FR_Rotate");
            m_rearLeftSpinBone = findBone("Rig_Buggy.Wheel_RL");
            m_rearRightSpinBone = findBone("Rig_Buggy.Wheel_RR");
            if (m_steerWheelBone != null) m_steerWheelRest = m_steerWheelBone.localRotation;
            if (m_speedoBone != null) m_speedoRest = m_speedoBone.localRotation;
            RestWheelBone(m_frontLeftTurnBone, transform.up, out m_flTurnRest, out m_flTurnAxis);
            RestWheelBone(m_frontRightTurnBone, transform.up, out m_frTurnRest, out m_frTurnAxis);
            RestWheelBone(m_frontLeftSpinBone, transform.right, out m_flSpinRest, out m_flSpinAxis);
            RestWheelBone(m_frontRightSpinBone, transform.right, out m_frSpinRest, out m_frSpinAxis);
            RestWheelBone(m_rearLeftSpinBone, transform.right, out m_rlSpinRest, out m_rlSpinAxis);
            RestWheelBone(m_rearRightSpinBone, transform.right, out m_rrSpinRest, out m_rrSpinAxis);
        }

        // valve's rig lies on its back and the left wheels are flipped, so ask the car which way is up instead of the bone.
        static void RestWheelBone(Transform bone, Vector3 carAxis, out Quaternion rest, out Vector3 axis)
        {
            rest = bone != null ? bone.localRotation : Quaternion.identity;
            axis = bone != null ? bone.InverseTransformDirection(carAxis) : carAxis;
        }

        int m_wheelFitFrames;

        const float ModelFrontTyreRadius = .4724f, ModelRearTyreRadius = .5612f;

        void FitWheelsToModel()
        {
            float front = FitWheelToModel(frontLeftWheel, m_frontLeftSpinBone, ModelFrontTyreRadius);
            FitWheelToModel(frontRightWheel, m_frontRightSpinBone, ModelFrontTyreRadius);
            float rear = FitWheelToModel(rearLeftWheel, m_rearLeftSpinBone, ModelRearTyreRadius);
            FitWheelToModel(rearRightWheel, m_rearRightSpinBone, ModelRearTyreRadius);
            if (front > 0f) m_flFrontWheelRadius = front;
            if (rear > 0f) m_flRearWheelRadius = rear;
            KeepHullClear(new[] { frontLeftWheel, frontRightWheel, rearLeftWheel, rearRightWheel }, HullClearance);
        }

        void CreateSecondaryAudio()
        {
            if (engineAudio != null)
            {
                engineAudio.playOnAwake = false;
                engineAudio.loop = true;
                engineAudio.spatialBlend = 1f;
                engineAudio.rolloffMode = AudioRolloffMode.Logarithmic;
                engineAudio.minDistance = 3f;
                engineAudio.maxDistance = 60f;
            }
            if (m_skidSource == null)
            {
                var go = new GameObject("Jalopy Skid Audio");
                go.transform.SetParent(transform, false);
                m_skidSource = go.AddComponent<AudioSource>();
                m_skidSource.playOnAwake = false;
                m_skidSource.loop = true;
                m_skidSource.spatialBlend = 1f;
                m_skidSource.rolloffMode = AudioRolloffMode.Logarithmic;
                m_skidSource.minDistance = 2f;
                m_skidSource.maxDistance = 35f;
                m_skidSource.volume = .65f;
            }
            if (m_engineOneShotSource == null)
            {
                var go = new GameObject("Jalopy Engine One Shot");
                go.transform.SetParent(transform, false);
                m_engineOneShotSource = go.AddComponent<AudioSource>();
                m_engineOneShotSource.playOnAwake = false;
                m_engineOneShotSource.spatialBlend = 1f;
                m_engineOneShotSource.rolloffMode = AudioRolloffMode.Logarithmic;
                m_engineOneShotSource.minDistance = 2f;
                m_engineOneShotSource.maxDistance = 45f;
            }
        }

        protected override void OnVehicleEntered()
        {
            base.OnVehicleEntered();
            DestroyHazardLights();
            m_bHadDriver = true;
            m_bExitButtonHeld = ControllerInputPoller.instance && ControllerInputPoller.instance.rightControllerSecondaryButton;
            m_bIsOn = true;
            m_flStateTime = Time.time;
            m_bStartSoundDone = false;
            m_controlsThrottle = 0f;
            m_controlsSteering = 0f;
            m_controlsBrake = 0f;
            m_controlsBoost = 0f;
            m_controlsHandbrake = false;
            m_flShiftTimer = 0f;
            m_gearIndex = 0;
            if (m_body != null)
            {
                m_body.WakeUp();
                m_body.constraints = RigidbodyConstraints.None;
            }
            PlayEngineSound("jnk_start_loop1", true);
            if (useBuiltInAudio && engineAudio != null && !engineAudio.isPlaying) engineAudio.Play();
        }

        protected override void OnVehicleExited()
        {
            base.OnVehicleExited();
            m_bHadDriver = false;
            m_bIsOn = false;
            m_controlsThrottle = 0f;
            m_controlsBrake = 1f;
            m_controlsHandbrake = true;
            m_controlsBoost = 0f;
            StopBoostEffects();
            StopEngineSounds();
            PlayOneShotEngine("jnk_stop1");
            CreateHazardLights();
        }

        public override void OnPlayerExit()
        {
            base.OnPlayerExit();
        }

        protected override bool CanPlayerEnter()
        {
            if (m_bEntranceLocked) return false;
            if (m_body != null && m_body.velocity.magnitude > m_flMinimumSpeedToEnterExit) return false;
            return base.CanPlayerEnter();
        }

        protected override void CheckExitInput()
        {
            var inputPoller = ControllerInputPoller.instance;
            bool exit = inputPoller && inputPoller.rightControllerSecondaryButton;
            bool pressed = exit && !m_bExitButtonHeld;
            m_bExitButtonHeld = exit;
            if (m_bExitLocked || ExitLocked) return;
            if (pressed || Keyboard.current?.mKey.wasPressedThisFrame == true)
            {
                if (AllowBlockedExit())
                    OnPlayerExit();
            }
        }

        bool m_bExitButtonHeld;

        bool AllowBlockedExit()
        {
            return m_body == null || m_body.velocity.magnitude < 50f * HU;
        }

        protected override Vector3 SeatEyePosition(GTPlayer player)
        {
            if (m_eyeAttachment != null) return m_eyeAttachment.position;
            return base.SeatEyePosition(player);
        }

        protected override Vector2 GetMovementInput(ControllerInputPoller inputPoller, Keyboard keyboard)
        {
            Vector2 input = base.GetMovementInput(inputPoller, keyboard);
            return Vector2.ClampMagnitude(input, 1f);
        }

        protected override bool GetPrimaryActionInput(ControllerInputPoller inputPoller, Keyboard keyboard)
        {
            if (inputPoller != null && inputPoller.rightControllerPrimaryButton) return true;
            if (keyboard != null && keyboard.leftShiftKey.isPressed) return true;
            if (Gamepad.current != null && Gamepad.current.aButton.isPressed) return true;
            return false;
        }

        protected override bool GetSecondaryActionInput(ControllerInputPoller inputPoller, Keyboard keyboard)
        {
            if (inputPoller != null && inputPoller.leftControllerPrimaryButton) return true;
            if (keyboard != null && keyboard.spaceKey.isPressed) return true;
            if (Gamepad.current != null && Gamepad.current.bButton.isPressed) return true;
            return false;
        }

        protected override void ApplyVehiclePhysics(Vector2 movementInput, bool primaryAction, bool secondaryAction)
        {
            float dt = Time.fixedDeltaTime;
            UpdateDriverControls(movementInput, primaryAction, secondaryAction, dt);
            ApplyWheelPhysics(dt);
            ApplyBodyPhysics(dt);
            UpdateBoost(dt);
            UpdateWheelSpin(dt);
        }

        void UpdateDriverControls(Vector2 movementInput, bool primaryAction, bool secondaryAction, float dt)
        {
            float forwardSpeed = m_body != null ? Vector3.Dot(m_body.velocity, transform.forward) : 0f;
            float forwardSpeedHU = forwardSpeed / HU;
            float flCarSign = 0f;
            if (forwardSpeedHU >= 2f) flCarSign = 1f;
            else if (forwardSpeedHU <= -2f) flCarSign = -1f;
            float carSpeed = Mathf.Abs(forwardSpeedHU * INS2MPH);

            float sidemove = movementInput.x * SticksExtents;
            float forwardmove = movementInput.y * SticksExtents;
            bool bTurnLeft = sidemove < -399f;
            bool bTurnRight = sidemove > 399f;
            bool bBrake = forwardmove < -1f;
            bool bThrottleDown = forwardmove > 1f && !bBrake;

            if (bTurnLeft || bTurnRight)
                SteeringTurn(carSpeed, bTurnLeft, bBrake, bThrottleDown, dt);
            else if (Mathf.Abs(sidemove) > 1f)
                SteeringTurnAnalog(carSpeed, sidemove, dt);
            else
                SteeringRest(carSpeed, dt);

            m_controlsBoost = 0f;
            m_controlsHandbrake = false;
            m_controlsBrake = Mathf.Max(0f, m_controlsBrake);
            bool bThrottle = false;

            if (forwardmove > 0f)
            {
                float flAnalogThrottle = Mathf.Clamp(forwardmove / SticksExtents, .25f, 1f);
                bThrottle = true;
                if (m_controlsThrottle < 0f) m_controlsThrottle = 0f;
                float flMaxThrottle = 1f;
                if (m_controlsSteering != 0f)
                {
                    float flThrottleReduce;
                    if (carSpeed < m_flSlowCarSpeed)
                        flThrottleReduce = Mathf.Lerp(0f, m_flTurnThrottleReduceSlow, Mathf.Clamp01(carSpeed / m_flSlowCarSpeed));
                    else
                        flThrottleReduce = Mathf.Lerp(m_flTurnThrottleReduceSlow, m_flTurnThrottleReduceFast,
                            Mathf.Clamp01((carSpeed - m_flSlowCarSpeed) / Mathf.Max(.01f, m_flFastCarSpeed - m_flSlowCarSpeed)));
                    float limit = 1f - flThrottleReduce * Mathf.Abs(m_controlsSteering);
                    if (limit < 0f) limit = 0f;
                    flMaxThrottle = Mathf.Min(flMaxThrottle, limit);
                }
                m_controlsThrottle = Mathf.MoveTowards(m_controlsThrottle, flMaxThrottle * flAnalogThrottle, dt * 10000f);
                if (flCarSign < 0f)
                {
                    m_controlsBrake = Mathf.MoveTowards(m_controlsBrake, 1f, dt * 1.5f * 2f);
                    m_controlsThrottle = 0f;
                    bThrottle = false;
                }
                else m_controlsBrake = 0f;
            }
            else if (forwardmove < 0f)
            {
                float flAnalogBrake = Mathf.Clamp(Mathf.Abs(forwardmove / SticksExtents), .25f, 1f);
                bThrottle = true;
                if (m_controlsThrottle > 0f) m_controlsThrottle = 0f;
                float flMaxThrottle = Mathf.Min(-.1f, -1f);
                m_controlsThrottle = Mathf.MoveTowards(m_controlsThrottle, flMaxThrottle * flAnalogBrake, dt * 10000f);
                if (flCarSign > 0f)
                {
                    m_controlsBrake = Mathf.MoveTowards(m_controlsBrake, 1f, dt * 1.5f);
                    m_controlsThrottle = 0f;
                    bThrottle = false;
                }
                else m_controlsBrake = 0f;
            }
            else
            {
                bThrottle = false;
                m_controlsThrottle = 0f;
                m_controlsBrake = 0f;
            }

            if (m_bEngineDisabled || !m_bIsOn)
            {
                m_controlsThrottle = 0f;
                bThrottle = false;
                m_controlsHandbrake = true;
            }

            if (!m_controlsHandbrake && m_controlsBrake <= 0f && bThrottle && !m_bLastThrottle)
            {
                m_flThrottleStartTime = Time.time;
                m_bLastThrottle = true;
            }
            else if (!bThrottle && m_bLastThrottle)
            {
                m_flThrottleActiveTime = Time.time - m_flThrottleStartTime;
                m_bLastThrottle = false;
            }

            if (primaryAction && !m_bEngineDisabled && bThrottle)
                m_controlsBoost = 1f;

            if (secondaryAction && m_bIsOn)
            {
                m_controlsHandbrake = true;
                bThrottle = false;
            }

            if (m_body != null && !m_bIsOn && !isPlayerControlling)
            {
                m_controlsHandbrake = true;
                m_controlsThrottle = 0f;
                m_controlsBrake = 1f;
            }

            float speedFraction = Mathf.Clamp01(m_nSpeed / Mathf.Max(1f, m_flMaxSpeedMph));
            m_flCurrentSpeedFraction = speedFraction;

            if (bThrottle && m_nLastSpeed > m_nSpeed && m_nLastSpeed - m_nSpeed > 10f)
                m_bLastThrottle = false;
        }

        static float Sign(float value) => value > 0f ? 1f : value < 0f ? -1f : 0f;

        static float RemapValClamped(float val, float a, float b, float c, float d)
        {
            if (Mathf.Approximately(a, b)) return val < b ? c : d;
            float t = Mathf.Clamp01((val - a) / (b - a));
            return c + (d - c) * t;
        }

        void SteeringRest(float carSpeed, float dt)
        {
            float rate = RemapValClamped(carSpeed, m_flSlowCarSpeed, m_flFastCarSpeed, m_flSteeringRestRateSlow, m_flSteeringRestRateFast);
            m_controlsSteering = Mathf.MoveTowards(m_controlsSteering, 0f, rate * dt);
        }

        void SteeringTurn(float carSpeed, bool bTurnLeft, bool bBrake, bool bThrottle, float dt)
        {
            float target = bTurnLeft ? -1f : 1f;
            float restRate = RemapValClamped(carSpeed, m_flSlowCarSpeed, m_flFastCarSpeed, m_flSteeringRestRateSlow, m_flSteeringRestRateFast);
            float carSpeedIns = carSpeed * MPH2INS;
            float maxSpeedIns = m_flMaxSpeedMph * MPH2INS;
            float boostMaxIns = m_flBoostMaxSpeedMph * MPH2INS;
            if (carSpeedIns > maxSpeedIns)
                restRate = RemapValClamped(carSpeedIns, maxSpeedIns, boostMaxIns, m_flSteeringRestRateFast, m_flSteeringRestRateFast * .5f);

            bool bBoost = IsBoosting();
            float boostMinSpeed = maxSpeedIns * m_flAutoBrakeSpeedGain;
            if (!bBoost && BoostTimeLeft() > 0 && carSpeedIns > boostMinSpeed) bBoost = true;
            if (bBoost) restRate *= m_flBoostSteeringRestRateFactor;
            else if (bThrottle) restRate *= m_flThrottleSteeringRestRateFactor;

            float steerRate = RemapValClamped(carSpeed, m_flSlowCarSpeed, m_flFastCarSpeed, m_flSlowSteeringRate, m_flFastSteeringRate);
            if (Mathf.Abs(steerRate) < restRate && Sign(target) != Sign(m_controlsSteering))
                steerRate = restRate;
            if (bBoost) steerRate *= m_flBoostSteeringRateFactor;
            else if (bBrake) steerRate *= m_flBrakeSteeringRateFactor;
            m_controlsSteering = Mathf.MoveTowards(m_controlsSteering, target, steerRate * dt);
            m_controlsAnalogSteering = false;
        }

        void SteeringTurnAnalog(float carSpeed, float sidemove, float dt)
        {
            float steering = sidemove / SticksExtents;
            float flSign = steering > 0f ? 1f : -1f;
            float flSteerAdj = RemapValClamped(Mathf.Abs(steering), 0f, 1f, 0f, 1f);
            float rate = RemapValClamped(carSpeed, m_flSlowCarSpeed, m_flFastCarSpeed, m_flSlowSteeringRate, m_flFastSteeringRate);
            rate *= m_flThrottleSteeringRestRateFactor;
            m_controlsAnalogSteering = true;
            m_controlsSteering = Mathf.MoveTowards(m_controlsSteering, flSign * flSteerAdj, rate * dt);
        }

        float SteeringAngle(float carSpeed)
        {
            float degrees;
            if (carSpeed <= m_flSlowCarSpeed)
                degrees = m_flSteeringDegreesSlow;
            else if (carSpeed <= m_flFastCarSpeed)
                degrees = Mathf.Lerp(m_flSteeringDegreesSlow, m_flSteeringDegreesFast,
                    Mathf.Clamp01((carSpeed - m_flSlowCarSpeed) / Mathf.Max(.01f, m_flFastCarSpeed - m_flSlowCarSpeed)));
            else if (carSpeed <= m_flMaxSpeedMph)
                degrees = m_flSteeringDegreesFast;
            else
                degrees = Mathf.Lerp(m_flSteeringDegreesFast, m_flSteeringDegreesBoost,
                    Mathf.Clamp01((carSpeed - m_flMaxSpeedMph) / Mathf.Max(.01f, m_flBoostMaxSpeedMph - m_flMaxSpeedMph)));
            float s = m_controlsSteering;
            float shaped = Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), m_flSteeringExponent);
            return shaped * degrees;
        }

        float EngineTorque()
        {
            float omegaMax = m_flMaxRpm * Mathf.PI * 2f / 60f;
            float peakTorque = m_flHorsepower * 745.7f / Mathf.Max(1f, omegaMax) * .9f;
            float rpmNorm = Mathf.Clamp01(m_flLastEngineRpm / Mathf.Max(1f, m_flMaxRpm));
            float curve = 1f - Mathf.Abs(rpmNorm - .65f) * .65f;
            return peakTorque * Mathf.Clamp(curve, .25f, 1f);
        }

        int DrivenWheelCount => (frontLeftWheel != null || frontRightWheel != null ? 2 : 0) + (rearLeftWheel != null || rearRightWheel != null ? 2 : 0);

        void ApplyWheelPhysics(float dt)
        {
            if (m_body == null) return;
            float forwardSpeed = Vector3.Dot(m_body.velocity, transform.forward);
            float forwardSpeedHU = forwardSpeed / HU;
            float carSpeed = Mathf.Abs(forwardSpeedHU * INS2MPH);

            if (Mathf.Abs(forwardSpeed) > .25f)
                m_bReverse = forwardSpeed < 0f;
            else if (Mathf.Abs(m_controlsThrottle) > .05f)
                m_bReverse = m_controlsThrottle < 0f;

            float wheelRadius = .5f * (m_flFrontWheelRadius + m_flRearWheelRadius);
            float wheelRpm = Mathf.Abs(forwardSpeed) / Mathf.Max(.05f, 2f * Mathf.PI * wheelRadius) * 60f;
            float ratio = m_flGearRatios[Mathf.Clamp(m_gearIndex, 0, m_flGearRatios.Length - 1)] * m_flAxleRatio;
            float engineRpm = Mathf.Clamp(wheelRpm * ratio, 800f, m_flMaxRpm);
            m_flShiftTimer -= dt;
            if (m_flShiftTimer <= 0f && !m_bReverse && m_bIsOn)
            {
                if (m_nRPM > m_flShiftUpRpm && m_gearIndex < m_flGearRatios.Length - 1 && m_controlsThrottle > 0f)
                {
                    m_gearIndex++;
                    m_flShiftTimer = .45f;
                }
                else if (m_nRPM < m_flShiftDownRpm && m_gearIndex > 0)
                {
                    m_gearIndex--;
                    m_flShiftTimer = .45f;
                }
            }
            if (!m_bIsOn) engineRpm = 800f;
            if (m_flShiftTimer > 0f) engineRpm *= .7f;
            m_flLastEngineRpm = Mathf.Lerp(m_flLastEngineRpm, engineRpm, 1f - Mathf.Exp(-dt * 8f));
            m_nRPM = Mathf.RoundToInt(m_flLastEngineRpm);
            m_nSpeed = Mathf.RoundToInt(carSpeed);

            float steerDegrees = SteeringAngle(carSpeed);
            m_flSteerVisual = Mathf.Lerp(m_flSteerVisual, steerDegrees / Mathf.Max(1f, m_flSteeringDegreesSlow), 1f - Mathf.Exp(-dt * 10f));
            if (frontLeftWheel != null) frontLeftWheel.steerAngle = steerDegrees;
            if (frontRightWheel != null) frontRightWheel.steerAngle = steerDegrees;

            float maxSpeed = (IsBoosting() ? m_flBoostMaxSpeedMph : m_flMaxSpeedMph) * MPH2INS * HU;
            float maxReverse = m_flMaxReverseSpeedMph * MPH2INS * HU;
            float forwardLimit = m_bReverse ? maxReverse : maxSpeed;
            bool overLimit = (m_controlsThrottle > 0f && forwardSpeed >= maxSpeed) || (m_controlsThrottle < 0f && -forwardSpeed >= maxReverse);

            float gearing = m_flGearRatios[Mathf.Clamp(m_gearIndex, 0, m_flGearRatios.Length - 1)];
            if (m_bReverse) gearing = m_flGearRatios[0];
            float torque = 0f;
            if (m_bIsOn && !m_bEngineDisabled && !m_controlsHandbrake && !overLimit)
            {
                float gas = Mathf.Abs(m_controlsThrottle);
                torque = EngineTorque() * gearing * m_flAxleRatio * m_controlsThrottle * gas;
                if (m_controlsBrake > 0f) torque *= 1f - m_controlsBrake;
            }

            float frontDrive = frontLeftWheel != null && frontRightWheel != null ? .5f : (frontLeftWheel != null || frontRightWheel != null ? 1f : 0f);
            float rearDrive = rearLeftWheel != null && rearRightWheel != null ? .5f : (rearLeftWheel != null || rearRightWheel != null ? 1f : 0f);
            if (frontLeftWheel != null) frontLeftWheel.motorTorque = torque * m_flFrontTorqueFactor * frontDrive;
            if (frontRightWheel != null) frontRightWheel.motorTorque = torque * m_flFrontTorqueFactor * frontDrive;
            if (rearLeftWheel != null) rearLeftWheel.motorTorque = torque * m_flRearTorqueFactor * rearDrive;
            if (rearRightWheel != null) rearRightWheel.motorTorque = torque * m_flRearTorqueFactor * rearDrive;

            float maxBrakeTorque = 4500f;
            float brake = m_controlsBrake;
            if (m_controlsHandbrake) brake = 1f;
            if (m_bIsOn && m_controlsBrake <= 0f && Mathf.Abs(m_controlsThrottle) < .05f && Mathf.Abs(forwardSpeed) > maxSpeed * m_flAutoBrakeSpeedGain)
                brake = Mathf.Clamp01((Mathf.Abs(forwardSpeed) - maxSpeed * m_flAutoBrakeSpeedGain) / Mathf.Max(.5f, maxSpeed) * m_flAutoBrakeSpeedFactor);
            if (!m_bIsOn && m_body != null) brake = Mathf.Max(brake, .35f);
            if (m_controlsThrottle > 0f && forwardSpeed < -.3f) brake = Mathf.Max(brake, m_controlsBrake);
            if (m_controlsThrottle < 0f && forwardSpeed > .3f) brake = Mathf.Max(brake, m_controlsBrake);

            float frontBrake = brake * maxBrakeTorque * m_flFrontBrakeFactor;
            float rearBrake = brake * maxBrakeTorque * m_flRearBrakeFactor;
            if (m_controlsHandbrake)
            {
                frontBrake = maxBrakeTorque * .45f;
                rearBrake = maxBrakeTorque * .8f;
            }
            if (frontLeftWheel != null) frontLeftWheel.brakeTorque = frontBrake;
            if (frontRightWheel != null) frontRightWheel.brakeTorque = frontBrake;
            if (rearLeftWheel != null) rearLeftWheel.brakeTorque = rearBrake;
            if (rearRightWheel != null) rearRightWheel.brakeTorque = rearBrake;

            if (overLimit && m_body != null && !m_bReverse)
            {
                float excess = forwardSpeed - maxSpeed;
                m_body.AddForce(-transform.forward * Mathf.Max(0f, excess) * m_body.mass * 2.5f, ForceMode.Force);
            }
            else if (overLimit && m_body != null && m_bReverse)
            {
                float excess = -forwardSpeed - maxReverse;
                m_body.AddForce(transform.forward * Mathf.Max(0f, excess) * m_body.mass * 2.5f, ForceMode.Force);
            }

            float skid = 0f;
            skid = Mathf.Max(skid, GetSkid(this.frontLeftWheel));
            skid = Mathf.Max(skid, GetSkid(this.frontRightWheel));
            skid = Mathf.Max(skid, GetSkid(this.rearLeftWheel));
            skid = Mathf.Max(skid, GetSkid(this.rearRightWheel));
            float lateral = Vector3.Dot(m_body.velocity, transform.right);
            m_flSkidSpeed = Mathf.Max(Mathf.Abs(lateral) / HU, skid * 100f);

            m_nLastSpeed = m_nSpeed;
        }

        static float GetSkid(WheelCollider wheel)
        {
            if (wheel == null) return 0f;
            if (!wheel.GetGroundHit(out WheelHit hit)) return 0f;
            return Mathf.Abs(hit.sidewaysSlip) + Mathf.Abs(hit.forwardSlip) * .25f;
        }

        void ApplyBodyPhysics(float dt)
        {
            if (m_body == null) return;
            m_body.AddForce(Physics.gravity * (m_body.mass * .5f), ForceMode.Force);

            if (IsBoosting() && !m_bEngineDisabled && m_bIsOn)
            {
                float forwardSpeed = Vector3.Dot(m_body.velocity, transform.forward);
                float boostMax = m_flBoostMaxSpeedMph * MPH2INS * HU;
                if (forwardSpeed < boostMax)
                {
                    float force = m_flBoostForce * m_body.mass * 9.81f;
                    m_body.AddForce(transform.forward * force * Mathf.Max(.25f, Mathf.Abs(m_controlsThrottle)), ForceMode.Force);
                }
            }

            m_flSkidSpeed = Mathf.Max(m_flSkidSpeed, 0f);
            bool skidding = m_bIsOn && m_flSkidSpeed > (m_bLastSkid ? DefaultSkidThreshold : Mathf.Max(DefaultSkidThreshold * .15f, Mathf.Abs(m_nSpeed) * .15f));
            if (skidding && !m_bLastSkid)
            {
                m_bLastSkid = true;
                PlaySkid();
            }
            else if (!skidding && m_bLastSkid)
            {
                m_bLastSkid = false;
                StopSkid();
            }

            if (!IsOverturned)
                m_flOverturnedTime = 0f;
            else
            {
                m_flOverturnedTime += dt;
                if (m_flOverturnedTime > 1f && m_bIsOn && m_body.velocity.magnitude < 1.5f)
                {
                    Vector3 axis = Vector3.Cross(transform.up, Vector3.up);
                    if (axis.sqrMagnitude > .001f)
                        m_body.AddTorque(axis.normalized * (2f * m_body.mass * 0.5f), ForceMode.Force);
                }
            }


            m_flAvoidBroadcastTime -= dt;
            if (m_flAvoidBroadcastTime <= 0f)
            {
                m_flAvoidBroadcastTime = VehicleAvoidBroadcastRate;
                CreateAvoidanceZone();
            }
        }

        void CreateAvoidanceZone()
        {
            if (m_nSpeed > 5) return;
            Vector3 center = transform.position;
            Physics.OverlapSphereNonAlloc(center, GetVehicleBounds().extents.magnitude * .4f, m_overlapBuffer, ~0, QueryTriggerInteraction.Ignore);
        }

        void UpdateBoost(float dt)
        {
            if (m_flBoostTimer > 0f)
            {
                m_flBoostTimer -= dt;
                m_flBoostDelay = Mathf.Max(0f, m_flBoostDelay - dt);
            }
            else if (m_flBoostDelay > 0f)
            {
                m_flBoostDelay = Mathf.Max(0f, m_flBoostDelay - dt);
            }

            if (m_controlsBoost > .5f && !IsBoosting() && m_flBoostDelay <= 0f && m_bIsOn && !m_bEngineDisabled &&
                Mathf.Abs(m_controlsThrottle) > .05f)
            {
                m_flBoostTimer = boostDuration;
                m_flBoostDelay = boostDuration + boostCooldown;
                m_flTurboTimer = Time.time + 2.75f;
                StartBoostEffects();
            }

            if (!IsBoosting() && m_bLastBoosting && m_flTurboTimer > 0f && Time.time >= m_flTurboTimer)
                m_bLastBoosting = false;
            if (IsBoosting()) m_bLastBoosting = true;
            if (!IsBoosting() && m_flBoostTimer <= 0f) StopBoostEffects();
        }

        bool IsBoosting()
        {
            return m_flBoostTimer > 0f;
        }

        int BoostTimeLeft()
        {
            return Mathf.Max(0, Mathf.RoundToInt(m_flBoostTimer * 1000f));
        }

        void StartBoostEffects()
        {
            if (boostParticles == null) return;
            foreach (var p in boostParticles)
                if (p != null) p.Play();
        }

        void StopBoostEffects()
        {
            if (boostParticles == null) return;
            foreach (var p in boostParticles)
                if (p != null) p.Stop();
        }

        void UpdateWheelSpin(float dt)
        {
            if (m_body == null) return;
            float forwardSpeed = Vector3.Dot(m_body.velocity, transform.forward);
            float radius = .5f * (m_flFrontWheelRadius + m_flRearWheelRadius);
            float angularDeg = forwardSpeed / Mathf.Max(.05f, radius) * Mathf.Rad2Deg * dt;
            m_flWheelSpin = Mathf.Repeat(m_flWheelSpin + angularDeg, 360f);
        }

        protected override void UpdateVehicleAudio()
        {
            if (engineAudio == null) return;
            float forwardSpeed = m_body != null ? Vector3.Dot(m_body.velocity, transform.forward) : 0f;
            float speedFraction = Mathf.Clamp01(Mathf.Abs(forwardSpeed) / Mathf.Max(.1f, m_flMaxSpeedMph * MPH2INS * HU));
            bool bThrottle = Mathf.Abs(m_controlsThrottle) > .05f;
            if (m_bIsOn) UpdateEngineSoundState(bThrottle, speedFraction);
            engineAudio.pitch = Mathf.Lerp(.65f, 1.55f, Mathf.Clamp01(m_flLastEngineRpm / Mathf.Max(1f, m_flMaxRpm)));
            if (m_bIsOn && engineAudio.clip != null && !engineAudio.isPlaying) engineAudio.Play();
        }

        void UpdateEngineSoundState(bool bThrottle, float speedFraction)
        {
            if (!m_bIsOn) return;
            string next = null;
            if (Time.time - m_flStateTime < 4f && m_currentSound == "jnk_start_loop1") next = "jnk_start_loop1";
            else if (IsBoosting()) next = "jnk_turbo_on_loop1";
            else if (m_bReverse) next = "jnk_rev_short_loop1";
            else if (!bThrottle && speedFraction < .03f) next = "jnk_idle_loop1";
            else if (!bThrottle) next = speedFraction > .35f ? "jnk_throttle_off_fast_loop1" : "jnk_throttle_off_slow_loop2";
            else if (m_gearIndex <= 0) next = "jnk_firstgear_rev_loop1";
            else if (m_gearIndex == 1) next = "jnk_second";
            else if (m_gearIndex == 2) next = "jnk_third";
            else next = "jnk_fourth_cruise_loop2";
            if (next != m_currentSound) PlayEngineSound(next, true);
        }

        void PlayEngineSound(string clipName, bool loop)
        {
            var clip = Clip(clipName);
            if (clip == null)
            {
                m_currentSound = clipName;
                return;
            }
            if (engineAudio == null) return;
            if (engineAudio.clip == clip && engineAudio.isPlaying) return;
            engineAudio.clip = clip;
            engineAudio.loop = loop;
            engineAudio.Play();
            m_currentSound = clipName;
            m_flStateTime = Time.time;
        }

        void StopEngineSounds()
        {
            m_currentSound = null;
            if (engineAudio != null)
            {
                engineAudio.Stop();
                engineAudio.loop = false;
            }
        }

        void PlayOneShotEngine(string clipName)
        {
            if (m_engineOneShotSource == null) return;
            var clip = Clip(clipName);
            if (clip == null) return;
            m_engineOneShotSource.PlayOneShot(clip);
        }

        void PlaySkid()
        {
            if (m_skidSource == null) return;
            var clip = Clip("skid_normalfriction_nostartdelay");
            if (clip == null) return;
            m_skidSource.clip = clip;
            m_skidSource.loop = true;
            m_skidSource.Play();
        }

        void StopSkid()
        {
            if (m_skidSource != null) m_skidSource.Stop();
        }

        public void SetupWheelCollider(WheelCollider wheel)
        {
            if (wheel == null) return;
            bool front = wheel == frontLeftWheel || wheel == frontRightWheel;
            bool rear = wheel == rearLeftWheel || wheel == rearRightWheel;
            float radius = rear ? m_flRearWheelRadius : m_flFrontWheelRadius;
            wheel.radius = radius;
            wheel.mass = m_flWheelMass;
            wheel.suspensionDistance = .16f;
            JointSpring suspension = wheel.suspensionSpring;
            suspension.spring = 40000f;
            suspension.damper = 1100f;
            suspension.targetPosition = .5f;
            wheel.suspensionSpring = suspension;
            wheel.forceAppPointDistance = .08f;
            wheel.wheelDampingRate = 1f;
            WheelFrictionCurve forward = wheel.forwardFriction;
            forward.extremumSlip = .35f;
            forward.extremumValue = 1f;
            forward.asymptoteSlip = .75f;
            forward.asymptoteValue = .85f;
            forward.stiffness = 1.25f;
            wheel.forwardFriction = forward;
            WheelFrictionCurve sideways = wheel.sidewaysFriction;
            sideways.extremumSlip = .25f;
            sideways.extremumValue = .9f;
            sideways.asymptoteSlip = .6f;
            sideways.asymptoteValue = .8f;
            sideways.stiffness = 1.3f;
            wheel.sidewaysFriction = sideways;
        }

        public Transform findBone(string name)
        {
            var stack = new Stack<Transform>();
            stack.Push(transform);
            while (stack.Count > 0)
            {
                var current = stack.Pop();
                if (current.name == name) return current;
                for (int i = 0; i < current.childCount; i++)
                    stack.Push(current.GetChild(i));
            }
            return null;
        }

        protected override void FixedUpdate()
        {
            if (m_body == null) m_body = GetComponent<Rigidbody>();
            base.FixedUpdate();
            if (m_body != null)
            {
                m_body.maxAngularVelocity = 720f * Mathf.Deg2Rad;
            }
            if (!m_bIsOn && !isPlayerControlling)
            {
                if (frontLeftWheel != null) { frontLeftWheel.motorTorque = 0f; frontLeftWheel.brakeTorque = 4500f * m_flFrontBrakeFactor; }
                if (frontRightWheel != null) { frontRightWheel.motorTorque = 0f; frontRightWheel.brakeTorque = 4500f * m_flFrontBrakeFactor; }
                if (rearLeftWheel != null) { rearLeftWheel.motorTorque = 0f; rearLeftWheel.brakeTorque = 4500f * m_flRearBrakeFactor; }
                if (rearRightWheel != null) { rearRightWheel.motorTorque = 0f; rearRightWheel.brakeTorque = 4500f * m_flRearBrakeFactor; }
            }
            if (isPlayerControlling && m_bIsOn && Mathf.Abs(m_nSpeed) > 10)
                EZBHaptic.GPhysHaptics.PlayVehicleHaptic("jalopy", "engine");
            HandleWater();
            UpdateWheelDust();
            UpdateCargoEntry();
            UpdateHazardLights();
        }

        void LateUpdate()
        {
            UpdateWheelVisuals();
            UpdateBones();
            SlideCargo();
            if (!m_bRadarEnabled) return;
            UpdateRadar();
            if (m_radarScreen) m_radarScreen.Paint(Middle);
        }

        void UpdateBones()
        {
            if (m_steerWheelBone != null)
                m_steerWheelBone.localRotation = m_steerWheelRest * Quaternion.AngleAxis(-m_flSteerVisual * 180f, Vector3.forward);
            if (m_speedoBone != null)
                m_speedoBone.localRotation = m_speedoRest * Quaternion.AngleAxis(Mathf.Clamp01(m_nSpeed / 100f) * 240f, Vector3.up);
            float steer = m_flSteerVisual * m_flSteeringDegreesSlow;
            if (m_frontLeftTurnBone != null) m_frontLeftTurnBone.localRotation = m_flTurnRest * Quaternion.AngleAxis(steer, m_flTurnAxis);
            if (m_frontRightTurnBone != null) m_frontRightTurnBone.localRotation = m_frTurnRest * Quaternion.AngleAxis(steer, m_frTurnAxis);
            if (m_frontLeftSpinBone != null) m_frontLeftSpinBone.localRotation = m_flSpinRest * Quaternion.AngleAxis(m_flWheelSpin, m_flSpinAxis);
            if (m_frontRightSpinBone != null) m_frontRightSpinBone.localRotation = m_frSpinRest * Quaternion.AngleAxis(m_flWheelSpin, m_frSpinAxis);
            if (m_rearLeftSpinBone != null) m_rearLeftSpinBone.localRotation = m_rlSpinRest * Quaternion.AngleAxis(m_flWheelSpin, m_rlSpinAxis);
            if (m_rearRightSpinBone != null) m_rearRightSpinBone.localRotation = m_rrSpinRest * Quaternion.AngleAxis(m_flWheelSpin, m_rrSpinAxis);
        }

        void UpdateWheelVisuals()
        {
            if (m_wheelFitFrames < 3)
            {
                FitWheelsToModel();
                m_wheelFitFrames++;
            }
            UpdateWheelVisual(frontLeftWheel, frontLeftWheelTransform);
            UpdateWheelVisual(frontRightWheel, frontRightWheelTransform);
            UpdateWheelVisual(rearLeftWheel, rearLeftWheelTransform);
            UpdateWheelVisual(rearRightWheel, rearRightWheelTransform);
            SeatWheelBone(frontLeftWheel, m_frontLeftSpinBone);
            SeatWheelBone(frontRightWheel, m_frontRightSpinBone);
            SeatWheelBone(rearLeftWheel, m_rearLeftSpinBone);
            SeatWheelBone(rearRightWheel, m_rearRightSpinBone);
        }

        void UpdateWheelVisual(WheelCollider collider, Transform wheelTransform)
        {
            if (collider == null || wheelTransform == null) return;
            if (wheelTransform == m_frontLeftSpinBone || wheelTransform == m_frontRightSpinBone ||
                wheelTransform == m_rearLeftSpinBone || wheelTransform == m_rearRightSpinBone) return;
            collider.GetWorldPose(out Vector3 pos, out Quaternion rot);
            wheelTransform.position = pos;
            wheelTransform.rotation = rot;
        }

        bool IsInWater(Vector3 pos)
        {
            if (MapWater?.Invoke(pos) != null) return true;
            if (Plugin.Instance == null || Plugin.Instance.allWaterVolumes == null) return false;
            foreach (var volume in Plugin.Instance.allWaterVolumes)
            {
                if (volume == null) continue;
                if (!volume.IsPointInsideXZ(pos)) continue;
                if (pos.y <= volume.GetSurfaceY()) return true;
            }
            return false;
        }

        bool CheckWater()
        {
            bool bInWater = false;
            m_wheels[0] = frontLeftWheel;
            m_wheels[1] = frontRightWheel;
            m_wheels[2] = rearLeftWheel;
            m_wheels[3] = rearRightWheel;
            for (int i = 0; i < 4; i++)
            {
                var wheel = m_wheels[i];
                if (wheel == null) continue;
                if (wheel.GetGroundHit(out WheelHit hit))
                    m_vecWheelContactPoints[i] = hit.point;
                else
                    m_vecWheelContactPoints[i] = wheel.transform.position - Vector3.up * wheel.radius;
                bool was = m_bWheelInWater[i];
                m_bWheelInWater[i] = IsInWater(m_vecWheelContactPoints[i]);
                if (m_bWheelInWater[i]) bInWater = true;
                if (was != m_bWheelInWater[i])
                {
                    CreateSplash(m_vecWheelContactPoints[i]);
                    CreateRipple(m_vecWheelContactPoints[i]);
                }
                if (m_bWheelInWater[i] && was && Time.time >= m_flNextRippleTime[i])
                {
                    m_flNextRippleTime[i] = Time.time + UnityEngine.Random.Range(.1f, .3f);
                    CreateRipple(m_vecWheelContactPoints[i]);
                }
            }
            Vector3 enginePoint = m_engineAttachment != null ? m_engineAttachment.position : transform.position;
            return bInWater;
        }

        void HandleWater()
        {
            if (!isPlayerControlling && drivingGNPC == null) return;
            CheckWater();
            for (int i = 0; i < 4; i++) m_bWheelWasInWater[i] = m_bWheelInWater[i];
        }

        void CreateSplash(Vector3 position)
        {
            if (Time.time < m_flNextWaterSound) return;
            m_flNextWaterSound = Time.time + UnityEngine.Random.Range(.25f, 1f);
            var clip = Clip("pontoon_splash1");
            if (clip != null && m_engineOneShotSource != null)
            {
                var old = m_engineOneShotSource.transform.position;
                m_engineOneShotSource.transform.position = position;
                m_engineOneShotSource.PlayOneShot(clip);
                m_engineOneShotSource.transform.position = old;
            }
        }

        void CreateRipple(Vector3 position)
        {
            if (Plugin.Instance == null) return;
        }

        void UpdateWheelDust()
        {
            if (!m_bIsOn || m_controlsHandbrake && m_nSpeed < MinWheelDustSpeed) return;
            bool create = m_bIsOn && (m_nSpeed >= MinWheelDustSpeed || m_flSkidSpeed > DefaultSkidThreshold);
            if (!create)
            {
                StopParticles(wheelDust);
                StopParticles(wheelWater);
                return;
            }
            for (int i = 0; i < 2; i++)
            {
                var dust = GetParticle(wheelDust, i);
                var water = GetParticle(wheelWater, i);
                bool wet = i == 0 ? m_bWheelInWater[0] || m_bWheelInWater[2] : m_bWheelInWater[1] || m_bWheelInWater[3];
                if (wet)
                {
                    if (dust != null) dust.Stop();
                    if (water != null && !water.isPlaying) water.Play();
                }
                else
                {
                    if (water != null) water.Stop();
                    if (dust != null)
                    {
                        dust.transform.position = (i == 0 ? frontLeftWheel : frontRightWheel) != null
                            ? (i == 0 ? frontLeftWheel : frontRightWheel).transform.position - Vector3.up * .3f
                            : transform.position;
                        if (!dust.isPlaying) dust.Play();
                    }
                }
            }
        }

        static ParticleSystem GetParticle(ParticleSystem[] arr, int index)
        {
            if (arr == null || index < 0 || index >= arr.Length) return null;
            return arr[index];
        }

        static void StopParticles(ParticleSystem[] arr)
        {
            if (arr == null) return;
            foreach (var p in arr) if (p != null) p.Stop();
        }

        Vector3 Middle
        {
            get
            {
                if (!m_bodyCollider) m_bodyCollider = GetComponent<Collider>();
                return m_bodyCollider ? m_bodyCollider.bounds.center : transform.position;
            }
        }

        // CPropJeepEpisodic::UpdateRadar. it only looks every second and a half, that's why the dots jump.
        void UpdateRadar(bool forceUpdate = false)
        {
            if (!m_bRadarEnabled) return;
            if (!forceUpdate && Time.time < m_flNextRadarUpdateTime) return;
            int oldCount = m_iNumRadarContacts;
            m_iNumRadarContacts = 0;
            Vector3 middle = Middle;
            m_radarHits.Clear();
            foreach (var target in RadarSystem.Targets)
            {
                if (target == null || !target.GameObject || target.Contact == RadarContact.None) continue;
                if (target.Reach >= 0f && Vector3.Distance(target.Position, middle) > target.Reach) continue;
                Spot(target.Position, target.Contact);
                target.Spotted();
            }
            if (m_bRadarDetectsEnemies || SandboxRadar)
                foreach (var npc in FindObjectsByType<GNPC>(FindObjectsSortMode.None))
                {
                    if (!npc || npc.IsDead) continue;
                    // the one hanging under a dropship isn't your problem yet.
                    if (m_bRadarDetectsEnemies && npc is Strider { CarriedByDropship: false }) Spot(Belly(npc), RadarContact.LargeEnemy);
                    else if (m_bRadarDetectsEnemies && npc is Hunter) Spot(Belly(npc), RadarContact.Enemy);
                    else if (SandboxRadar && npc is Dog) Spot(Belly(npc), RadarContact.Dog);
                }
            if (SandboxRadar)
                foreach (var buster in StriderBuster.AllStriderBusters)
                    if (buster && buster.Loose && !buster.Held) Spot(buster.transform.position, RadarContact.MagnussonRdu);

            bool dog = false;
            foreach (var hit in m_radarHits) dog |= hit.type == RadarContact.Dog;
            float wait = dog ? RadarUpdateFrequencyFast : RadarUpdateFrequency;
            m_flNextRadarUpdateTime = Time.time + wait;
            if (m_radarScreen)
                foreach (var hit in m_radarHits) m_radarScreen.Add(hit.at, hit.type, wait);
            m_iNumRadarContacts = m_radarHits.Count;
            if (m_iNumRadarContacts <= oldCount || dog) return;
            var clip = Clip("radar_ping_friendly1");
            if (clip != null && m_engineOneShotSource != null) m_engineOneShotSource.PlayOneShot(clip);
        }

        static Vector3 Belly(GNPC npc) => npc.TryGetComponent<Collider>(out var shape) ? shape.bounds.center : npc.transform.position;

        readonly List<(Vector3 at, RadarContact type)> m_radarHits = new List<(Vector3, RadarContact)>();

        void Spot(Vector3 at, RadarContact type)
        {
            if (m_radarHits.Count < JalopyRadar.MaxContacts) m_radarHits.Add((at, type));
        }

        // the bracket is a bodygroup and the screen is a separate thing glued on top.
        void ShowRadar(bool on)
        {
            var bracket = findBone("radar");
            if (bracket != null) bracket.gameObject.SetActive(on);
            var panel = findBone("Radar");
            if (panel != null && m_radarScreen == null)
            {
                var stamp = panel.Find("Iteme/RadarItem");
                m_radarScreen = panel.gameObject.AddComponent<JalopyRadar>();
                m_radarScreen.Setup(transform, findBone("controlpanel0_ll"), findBone("controlpanel0_ur"), stamp ? stamp.GetComponent<MeshRenderer>() : null);
            }
            if (panel != null) panel.gameObject.SetActive(on);
            if (m_radarScreen) m_radarScreen.Clear();
            m_iNumRadarContacts = 0;
            m_flNextRadarUpdateTime = 0f;
        }

        public void InputEnableRadar()
        {
            if (m_bRadarEnabled) return;
            m_bRadarEnabled = true;
            ShowRadar(true);
        }

        public void InputDisableRadar()
        {
            if (!m_bRadarEnabled) return;
            m_bRadarEnabled = false;
            ShowRadar(false);
        }

        // fresh out of valve's garage: no screen, and it doesn't know what a strider is.
        internal void StripRadar()
        {
            SandboxRadar = m_bRadarDetectsEnemies = false;
            InputDisableRadar();
        }

        public void InputEnableRadarDetectEnemies()
        {
            m_bRadarDetectsEnemies = true;
        }

        internal bool HasCargo => m_hCargoProp != null;
        public void InputLockEntrance() => m_bEntranceLocked = true;
        public void InputUnlockEntrance() => m_bEntranceLocked = false;
        public void InputLockExit() => m_bExitLocked = true;
        public void InputUnlockExit() => m_bExitLocked = false;

        static readonly List<Jalopy> s_jalopies = new List<Jalopy>();
        const float CargoSlideTime = 1f, BusterRadius = 10.5f * HU, CargoReach = 15f * 12f * HU, CargoNear = 64f * HU;

        Transform CargoAnchor
        {
            get
            {
                if (m_cargoAttachment == null) m_cargoAttachment = FindAttachment("cargo", "Rig_Buggy.Frame");
                return m_cargoAttachment != null ? m_cargoAttachment : transform;
            }
        }

        internal Vector3 CargoPosition => CargoAnchor.position;

        public void AddPropToCargoHold(GameObject prop)
        {
            if (prop == null || m_hCargoProp != null) return;
            var buster = prop.GetComponentInParent<StriderBuster>();
            if (buster != null)
            {
                buster.Stow();
                prop = buster.gameObject;
                // switching colliders off makes unity forget who ignores who.
                m_passingBusters.Remove(buster);
            }
            m_hCargoProp = prop;
            m_cargoBuster = buster;
            m_cargoBody = prop.GetComponentInParent<Rigidbody>();
            m_cargoColliders.Clear();
            foreach (var part in prop.GetComponentsInChildren<Collider>())
            {
                if (!part.enabled) continue;
                part.enabled = false;
                m_cargoColliders.Add(part);
            }
            if (m_cargoBody != null)
            {
                if (!m_cargoBody.isKinematic)
                {
                    m_cargoBody.linearVelocity = Vector3.zero;
                    m_cargoBody.angularVelocity = Vector3.zero;
                }
                m_cargoBody.isKinematic = true;
                m_cargoBody.interpolation = RigidbodyInterpolation.None;
            }
            prop.transform.SetParent(CargoAnchor, true);
            m_flCargoStartTime = Time.time;
            m_bAddingCargo = true;
        }

        public void ReleasePropFromCargoHold()
        {
            if (m_hCargoProp == null) return;
            m_hCargoProp.transform.SetParent(null, true);
            foreach (var part in m_cargoColliders) if (part != null) part.enabled = true;
            // it starts out inside the car's one big box, so they have to pretend not to know each other for a bit.
            if (m_cargoBuster != null) LetThrough(m_cargoBuster, true);
            m_cargoColliders.Clear();
            if (m_cargoBody != null)
            {
                m_cargoBody.isKinematic = false;
                if (m_body != null) m_cargoBody.linearVelocity = m_body.GetPointVelocity(m_cargoBody.position);
            }
            if (m_cargoBuster != null) m_cargoBuster.Unstow();
            m_ignoredBuster = m_cargoBuster;
            m_flIgnoreCargoUntil = Time.time + .5f;
            m_hCargoProp = null;
            m_cargoBody = null;
            m_cargoBuster = null;
            m_bAddingCargo = false;
        }

        // UpdateCargoEntry. quick in, soft landing, carried nose down at 45 like the gravity gun does it.
        void SlideCargo()
        {
            if (!m_bAddingCargo || m_hCargoProp == null) return;
            float share = Mathf.Clamp01((Time.time - m_flCargoStartTime) / CargoSlideTime);
            m_bAddingCargo = share < 1f;
            // mathlib's Bias(x, .75)
            share = Mathf.Pow(share, Mathf.Log(.75f) / Mathf.Log(.5f));
            var prop = m_hCargoProp.transform;
            prop.position = Vector3.Lerp(prop.position, CargoAnchor.position, share);
            prop.rotation = Quaternion.Slerp(prop.rotation, transform.rotation * Quaternion.Euler(45f, 0f, 0f), share);
        }

        void LetThrough(StriderBuster buster, bool through)
        {
            if (through == m_passingBusters.Contains(buster)) return;
            if (through) m_passingBusters.Add(buster);
            else m_passingBusters.Remove(buster);
            foreach (var mine in GetComponentsInChildren<Collider>(true))
                foreach (var theirs in buster.GetComponentsInChildren<Collider>(true))
                    Physics.IgnoreCollision(mine, theirs, through);
        }

        // CVehicleCargoTrigger. it only wants the ones you're holding, throwing one at the car does nothing.
        void UpdateCargoEntry()
        {
            m_passingBusters.RemoveWhere(item => item == null);
            Vector3 hold = CargoAnchor.position;
            bool ignoredTouches = false;
            StriderBuster incoming = null;
            foreach (var buster in StriderBuster.AllStriderBusters)
            {
                if (buster == null || !buster.Loose) continue;
                float away = Vector3.Distance(buster.transform.position, hold);
                if (buster.Held && away < CargoNear) LetThrough(buster, true);
                else if (away > CargoNear * 1.2f) LetThrough(buster, false);
                // -8 -6 0 to 8 6 4, in car directions.
                Vector3 inside = Quaternion.Inverse(transform.rotation) * (buster.transform.position - hold) / HU;
                Vector3 nearest = new Vector3(Mathf.Clamp(inside.x, -8f, 8f), Mathf.Clamp(inside.y, 0f, 4f), Mathf.Clamp(inside.z, -6f, 6f));
                if (Vector3.Distance(inside, nearest) * HU > BusterRadius) continue;
                if (buster == m_ignoredBuster) ignoredTouches = true;
                else if (buster.Held && buster.Flechettes == 0) incoming = buster;
            }
            if (!ignoredTouches) m_ignoredBuster = null;
            if (incoming != null && m_hCargoProp == null && Time.time >= m_flIgnoreCargoUntil) AddPropToCargoHold(incoming.gameObject);
        }

        // OnFailedPhysGunPickup. point at the basket from behind the car and it hands the thing over.
        internal static Rigidbody PullCargo(Ray ray, RaycastHit hit)
        {
            foreach (var car in s_jalopies)
            {
                if (car == null || car.m_hCargoProp == null || car.m_cargoBody == null) continue;
                Vector3 way = car.CargoAnchor.position - ray.origin;
                float distance = way.magnitude;
                if (distance >= CargoReach || distance < .01f) continue;
                if (hit.collider && hit.distance < distance - .3f && !hit.collider.transform.IsChildOf(car.transform)) continue;
                way /= distance;
                if (Vector3.Dot(-car.transform.forward, way) >= .1f || Vector3.Dot(ray.direction, way) <= .975f) continue;
                var body = car.m_cargoBody;
                car.ReleasePropFromCargoHold();
                return body;
            }
            return null;
        }

        void CreateHazardLights()
        {
            DestroyHazardLights();
            m_bHazardLightsOn = true;
            m_hazardBlinkStep = 0;
            m_flHazardTimer = 0f;
            string[] attachments = { "rearlight_r", "rearlight_l", "headlight_r", "headlight_l" };
            for (int i = 0; i < attachments.Length; i++)
            {
                Transform anchor = FindAttachment(attachments[i], "Rig_Buggy.Frame");
                if (anchor == null) continue;
                var go = new GameObject("Jalopy Hazard Light " + i);
                go.transform.SetParent(anchor, false);
                var light = go.AddComponent<Light>();
                light.type = LightType.Point;
                light.range = .9f;
                light.intensity = 0f;
                light.color = i < 2 ? new Color(1f, 0f, 0f) : new Color(1f, .9f, .4f);
                m_hazardLights.Add(go);
            }
        }

        void DestroyHazardLights()
        {
            m_bHazardLightsOn = false;
            foreach (var go in m_hazardLights) if (go != null) Destroy(go);
            m_hazardLights.Clear();
        }

        void UpdateHazardLights()
        {
            if (!m_bHazardLightsOn || m_hazardLights.Count == 0) return;
            m_flHazardTimer -= Time.fixedDeltaTime;
            if (m_flHazardTimer > 0f) return;
            m_hazardBlinkStep++;
            bool on = (m_hazardBlinkStep % 2) == 1;
            m_flHazardTimer = on ? .5f : .25f;
            foreach (var go in m_hazardLights)
            {
                if (go == null) continue;
                var light = go.GetComponent<Light>();
                if (light != null) light.intensity = on ? 1.2f : 0f;
            }
        }

        public void SetBusterHopperVisibility(bool visible)
        {
            var hopper = findBone("magnusson_holder");
            if (hopper != null) hopper.gameObject.SetActive(visible);
        }

        public override string ToString()
        {
            return $"Jalopy {m_nSpeed} mph {m_nRPM} rpm gear {m_gearIndex + 1}";
        }
    }
}
