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
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using static GPhys.Types.Objects.FloorTurret;
using Random = UnityEngine.Random;

namespace GPhys.Types.Objects.Vehicles
{
    public class Apache : GVehicle
    {
        public Rigidbody rb;

        public Transform WeaponAim;
        public Transform Crosshair;
        public Transform ShootPoint;

        public AudioClip shootLoop;
        public AudioClip[] lastShoot;
        public AudioSource weaponAudio;
        public AudioSource engineAudio;

        public Animator animator;

        public float shootCooldown = 0.1f;
        public bool isShooting = false;
        public bool isFiringRockets = false;
        public Vector3 baseControllerPos;
        public Vector3 aimDirection;
        public bool isInsideOfMe = false;
        public float lastShootTime = 0f;
        public float vehicleMass = 360f;
        public float maxThrustToWeight = 9f;
        public float collectiveRate = 0.45f;
        public float rotorSpoolTime = 0.6f;
        public float rotorStartupTime = 4f;
        public float maxPitchRate = 110f;
        public float maxYawRate = 140f;
        public float maxRollRate = 75f;
        public float rateResponse = 5.5f;
        public float autoLevelStrength = 1.4f;
        public float angularDamping = 2.2f;
        public Vector3 dragCoefficients = new Vector3(0.45f, 0.9f, 0.12f);
        public float groundEffectBoost = 0.18f;
        public float groundEffectHeight = 8f;
        public float translationalLiftSpeed = 14f;
        public float translationalLiftBoost = 0.12f;
        public float weathervane = 0.35f;
        public float antiTorqueCoupling = 6f;
        public float maxSpeed = 225f;
        public float inputAttack = 16f;
        public float inputDecay = 12f;
        public float vrDeadzoneDegrees = 3f;
        public float vrPitchRangeDegrees = 30f;
        public float vrYawRangeDegrees = 45f;
        public float vrRollRangeDegrees = 45f;

        private float _collective;             
        private float _rotorSpeed;                
        private float _rotorThrust01;              

        private float _pitchInput;           
        private float _yawInput;             
        private float _rollInput;            

        private float _lastCollective;
        private bool _wasPilotedLastFrame;

        private float _throttle;

        private float _altitudeAGL = 999f;
        private static readonly int GroundMask = ~0;

        public static GameObject RocketPrefab;
        public Transform leftRocketHull;
        public Transform rightRocketHull;

        protected override void Start()
        {
            base.Start();

            if (rb == null)
                rb = GetComponent<Rigidbody>();

            engineAudio = GetComponent<AudioSource>();

            leftRocketHull = new GameObject("LeftRocketHull").transform;
            rightRocketHull = new GameObject("RightRocketHull").transform;
            leftRocketHull.SetParent(transform, false);
            rightRocketHull.SetParent(transform, false);

            rightRocketHull.localPosition = new Vector3(2.18f, -1.116f, 1.121f);
            leftRocketHull.localPosition = new Vector3(-2.18f, -1.116f, 1.121f);

            rb.mass = vehicleMass;
            rb.useGravity = true;
            rb.linearDamping = 0f;                    
            rb.angularDamping = 0f;                   
            rb.maxAngularVelocity = 6f;              
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

            rb.centerOfMass = new Vector3(0f, -0.35f, 0f);

            rb.inertiaTensor = new Vector3(1.0f, 1.2f, 0.9f) * vehicleMass * 0.9f;
            rb.inertiaTensorRotation = Quaternion.identity;

            useBuiltInAudio = false;

            onPlayerEnter += () =>
            {
                EmitSound(transform.position, "alyx_enter_driver");
            };
            onPlayerLeave += () =>
            {
                EmitSound(transform.position, "v8_stop1");
            };

            seatTransform = transform.GetChild(1);

            WeaponAim = transform.FindBone("GunTarget");
            Crosshair = transform.FindBone("Aim");
            ShootPoint = transform.FindBone("ChainGunMount");
            weaponAudio = transform.FindBone("WeaponAudio")?.GetComponent<AudioSource>();

            animator = GetComponentInChildren<Animator>();
        }

        private void Update()
        {
            if (animator != null)
            {
                animator.speed = _rotorSpeed;
            }
        }

        protected override void FixedUpdate()
        {
            HandleApacheInput();
            base.FixedUpdate();
            UpdateShoothair();
            UpdateWeaponFire();
        }

        private void LateUpdate()
        {
            UpdateWeaponAimRig();
        }

        // burst until action
        /*private IEnumerator FireRocketBurst(Func<bool> shouldContinueFiring)
        {
            lastRocketTime = Time.time;

            while (shouldContinueFiring())
            {
                FireRocket();

                if (shouldContinueFiring())
                    yield return new WaitForSeconds(rocketBurstDelay);
            }
        }*/

        private void UpdateWeaponFire()
        {
            if (isShooting)
            {
                if (Time.time - lastShootTime >= shootCooldown)
                {
                    Shoot(baseControllerPos + aimDirection * (6f * 25f));
                }
            }
            else
            {
                if (weaponAudio != null && weaponAudio.isPlaying && weaponAudio.loop)
                {
                    weaponAudio.Stop();
                    weaponAudio.loop = false;
                }
            }

            if (isFiringRockets && Time.time - lastRocketTime >= rocketBurstDelay)
            {
                FireRocket();
            }
        }

        private void UpdateWeaponAimRig()
        {
            if (!isInsideOfMe || WeaponAim == null) return;

            Transform baseTransform = XRSettings.isDeviceActive
                ? HEVSuit.Instance.rightHEVHand.handTransform
                : Camera.main.transform;

            const float forwardOffset = 35f;
            WeaponAim.position = baseTransform.position + baseTransform.forward * forwardOffset;

            Quaternion alignmentOffset = Quaternion.Euler(-90f, 180f, 0f);
            WeaponAim.rotation = baseTransform.rotation * alignmentOffset;
        }

        public void UpdateShoothair()
        {
            if (HEVSuit.Instance == null || HEVSuit.Instance.rightHEVHand == null) return;
            if (Camera.main == null) return;
            if (WeaponAim == null || Crosshair == null) return;

            bool isNetworkedAndMine = false;
            var netObj = GetComponent<NetworkedObject>();
            if (netObj != null && netObj.isMine)
            {
                isNetworkedAndMine = true;
                if (!isInsideOfMe && isPlayerControlling)
                    isInsideOfMe = true;
                else if (isInsideOfMe && !isPlayerControlling)
                    isInsideOfMe = false;
            }

            if (!isPlayerControlling)
            {
                if (Crosshair.gameObject.activeSelf) Crosshair.gameObject.SetActive(false);
                if (WeaponAim.gameObject.activeSelf) WeaponAim.gameObject.SetActive(false);
                return;
            }

            if (!Crosshair.gameObject.activeSelf) Crosshair.gameObject.SetActive(true);
            if (!WeaponAim.gameObject.activeSelf) WeaponAim.gameObject.SetActive(true);

            baseControllerPos = Camera.main.transform.position;
            aimDirection = Camera.main.transform.forward;
            const float centreOffset = 6f;

            Crosshair.position = baseControllerPos + aimDirection * centreOffset;
            Crosshair.LookAt(Camera.main.transform);

            if (isNetworkedAndMine)
            {
                SendCarAction("rotateweaponapache", PhysNetworking.QuaternionToString(WeaponAim.rotation));
            }

            if (ShootPoint == null) return;

            bool isTrigger = false;
            bool isThumbstick = false;

            if (HEVSuit.Instance.rightHEVHand.manager != null)
                isTrigger |= HEVSuit.Instance.rightHEVHand.manager.GetInput(HEVSuit.HEVHand.HEVInput.HEVHandInputType.Trigger) > 0.5f;

            if (Mouse.current != null && Mouse.current.leftButton.isPressed)
                isTrigger = true;

            if (Gamepad.current != null && Gamepad.current.rightTrigger.isPressed)
                isTrigger = true;

            if (HEVSuit.Instance.leftHEVHand.manager != null)
                isThumbstick |= HEVSuit.Instance.leftHEVHand.manager.GetInput(HEVSuit.HEVHand.HEVInput.HEVHandInputType.Trigger) > 0.5f;

            if (Mouse.current != null && Mouse.current.rightButton.isPressed)
                isThumbstick = true;

            if (Gamepad.current != null && Gamepad.current.rightStickButton.isPressed)
                isThumbstick = true;

            bool wasShooting = isShooting;
            isShooting = isTrigger;

            if (isNetworkedAndMine && isShooting != wasShooting)
            {
                SendCarAction(isShooting ? "startshootapache" : "stopshootapache");
            }

            bool wasFiringRockets = isFiringRockets;
            isFiringRockets = isThumbstick;

            if (isNetworkedAndMine && isFiringRockets != wasFiringRockets)
            {
                SendCarAction(isFiringRockets ? "startfiringrockets" : "stopfiringrockets");
            }
        }

        public void Shoot(Vector3 targetPos)
        {
            lastShootTime = Time.time;

            if (weaponAudio != null && shootLoop != null && !weaponAudio.isPlaying)
            {
                weaponAudio.clip = shootLoop;
                weaponAudio.loop = true;
                weaponAudio.Play();
            }

            Vector3 gunPosition = ShootPoint.position;
            Vector3 toTarget = (targetPos - gunPosition).normalized;

            const int bulletsPerShot = 5;
            const float coneAngle = 0.1f;

            for (int i = 0; i < bulletsPerShot; i++)
            {
                float angle = Random.Range(-coneAngle * 0.5f, coneAngle * 0.5f);
                Quaternion rot = Quaternion.AngleAxis(angle, Vector3.up);
                Vector3 coneDir = rot * toTarget;

                float vAngle = Random.Range(-coneAngle * 0.25f, coneAngle * 0.25f);
                rot = Quaternion.AngleAxis(vAngle, Vector3.right);
                coneDir = rot * coneDir;

                coneDir.Normalize();
                Vector3 endPosition = gunPosition + coneDir * 320f;

                if (!SimulatesVehicle)
                {
                    ShootLibrary.Instance.ReplayNetworkShot(BulletType.Defense, gunPosition, coneDir, transform, 1f);
                    continue;
                }

                ShootLibrary.Instance.FireShot(
                    BulletType.Defense,
                    gunPosition,
                    endPosition,
                    GTPlayer.Instance.transform,
                    null,
                    ShootLibrary.Instance.ShotDamageMultiplier(BulletType.Defense, 10f),
                    new List<Transform>() { this.transform }
                );
            }
        }

        private static float Deadzone(float value, float deadzone)
        {
            float a = Mathf.Abs(value);
            if (a <= deadzone) return 0f;
            return Mathf.Sign(value) * (a - deadzone) / (1f - deadzone);
        }

        private float SmoothInput(float current, float target, float dt)
        {
            bool returningToZero = Mathf.Abs(target) < Mathf.Abs(current) || Mathf.Approximately(target, 0f);
            float rate = returningToZero ? inputDecay : inputAttack;
            return Mathf.MoveTowards(current, target, rate * dt);
        }

        private void HandleApacheInput()
        {
            float dt = Time.fixedDeltaTime;

            float targetPitch = 0f;
            float targetYaw = 0f;
            float targetRoll = 0f;
            float collectiveCommand = 0f;       

            if (isPlayerControlling)
            {
                var inputPoller = ControllerInputPoller.instance;
                var keyboard = Keyboard.current;
                var gamepad = Gamepad.current;

                if (inputPoller != null)
                    collectiveCommand += inputPoller.leftControllerPrimary2DAxis.y;
                if (keyboard != null)
                {
                    if (keyboard.wKey.isPressed) collectiveCommand += 1f;
                    if (keyboard.sKey.isPressed) collectiveCommand -= 1f;
                }
                if (gamepad != null)
                    collectiveCommand += gamepad.leftStick.ReadValue().y;

                collectiveCommand = Mathf.Clamp(collectiveCommand, -1f, 1f);

                bool vrActive = XRSettings.isDeviceActive
                                && HEVSuit.Instance != null
                                && HEVSuit.Instance.rightHEVHand != null;

                if (vrActive)
                {
                    Quaternion handRot = HEVSuit.Instance.rightHEVHand.controllerEquivalentRotation;
                    Quaternion flip = Quaternion.Euler(0f, 0f, 180f);
                    Quaternion localHandRot = Quaternion.Inverse(transform.rotation) * (handRot * flip);
                    Vector3 e = localHandRot.eulerAngles;

                    float pitch = Mathf.DeltaAngle(0f, e.x);
                    float yaw = Mathf.DeltaAngle(0f, e.y);
                    float roll = Mathf.DeltaAngle(0f, e.z);

                    float dz = vrDeadzoneDegrees;
                    targetPitch = Deadzone(Mathf.Clamp(pitch / vrPitchRangeDegrees, -1f, 1f), dz / vrPitchRangeDegrees);
                    targetYaw = Deadzone(Mathf.Clamp(yaw / vrYawRangeDegrees, -1f, 1f), dz / vrYawRangeDegrees);
                    targetRoll = Deadzone(Mathf.Clamp(roll / vrRollRangeDegrees, -1f, 1f), dz / vrRollRangeDegrees);
                }
                else
                {
                    float headYaw = 0f;
                    float headPitch = 0f;

                    if (HEVSuit.Instance != null && seatTransform != null)
                    {
                        var headConstraint = GorillaTagger.Instance.offlineVRRig.headConstraint;
                        Vector3 euler = (Quaternion.Inverse(seatTransform.rotation) * headConstraint.transform.rotation).eulerAngles;

                        headYaw = Mathf.DeltaAngle(0f, euler.y);
                        headPitch = Mathf.DeltaAngle(0f, euler.x);
                    }

                    targetYaw = Deadzone(Mathf.Clamp(headYaw / 90f, -1f, 1f), 0.04f);
                    targetPitch = Deadzone(Mathf.Clamp(headPitch / 45f, -1f, 1f), 0.04f);

                    float rollKey = 0f;
                    if (keyboard != null)
                    {
                        if (keyboard.aKey.isPressed) rollKey -= 1f;
                        if (keyboard.dKey.isPressed) rollKey += 1f;
                    }
                    targetRoll = rollKey;
                }

                if (!_wasPilotedLastFrame)
                {
                    _pitchInput = _yawInput = _rollInput = 0f;
                }
            }
            else
            {
                collectiveCommand = -0.6f;
            }

            _wasPilotedLastFrame = isPlayerControlling;

            _pitchInput = SmoothInput(_pitchInput, targetPitch, dt);
            _yawInput = SmoothInput(_yawInput, targetYaw, dt);
            _rollInput = SmoothInput(_rollInput, targetRoll, dt);

            _lastCollective = _collective;
            _collective = Mathf.Clamp01(_collective + collectiveCommand * collectiveRate * dt);

            _throttle = _collective * 55f;
        }

        protected override Vector2 GetMovementInput(ControllerInputPoller inputPoller, Keyboard keyboard)
        {
            return Vector2.zero;
        }

        protected override void ApplyVehiclePhysics(Vector2 movementInput, bool primaryAction, bool secondaryAction)
        {
            if (rb == null) return;

            float dt = Time.fixedDeltaTime;

            UpdateRotor(dt);
            SampleAltitude();

            ApplyRotorThrust();
            ApplyAerodynamics();
            ApplyAttitudeControl(dt);
            ApplyStabilityAssist(dt);
            ClampSpeeds();
        }

        private void UpdateRotor(float dt)
        {
            bool engineRunning = isPlayerControlling || _collective > 0.02f;
            float targetRotorSpeed = engineRunning ? 1f : 0f;

            float spool = engineRunning ? rotorStartupTime : rotorStartupTime * 1.5f;
            _rotorSpeed = Mathf.MoveTowards(_rotorSpeed, targetRotorSpeed, dt / Mathf.Max(0.01f, spool));

            float demand = _collective * _rotorSpeed * _rotorSpeed;
            float lag = Mathf.Max(0.01f, rotorSpoolTime);
            _rotorThrust01 = Mathf.Lerp(_rotorThrust01, demand, 1f - Mathf.Exp(-dt / lag));
        }

        private void SampleAltitude()
        {
            if (Physics.Raycast(transform.position, Vector3.down, out RaycastHit hit,
                    groundEffectHeight * 1.5f, GroundMask, QueryTriggerInteraction.Ignore)
                && hit.collider.attachedRigidbody != rb)
            {
                _altitudeAGL = hit.distance;
            }
            else
            {
                _altitudeAGL = 999f;
            }
        }

        private void ApplyRotorThrust()
        {
            float weight = rb.mass * Physics.gravity.magnitude;
            float thrust = _rotorThrust01 * maxThrustToWeight * weight;

            if (_altitudeAGL < groundEffectHeight)
            {
                float t = 1f - Mathf.Clamp01(_altitudeAGL / groundEffectHeight);
                thrust *= 1f + groundEffectBoost * t * t;
            }

            float forwardSpeed = Mathf.Max(0f, Vector3.Dot(rb.linearVelocity, transform.forward));
            float tl = Mathf.Clamp01(forwardSpeed / translationalLiftSpeed);
            thrust *= 1f + translationalLiftBoost * tl;

            rb.AddForce(transform.up * thrust, ForceMode.Force);

            float torqueReaction = (_rotorThrust01 - 0.65f) * antiTorqueCoupling * rb.mass * 0.05f;
            rb.AddTorque(transform.up * -torqueReaction, ForceMode.Force);
        }

        private void ApplyAerodynamics()
        {
            Vector3 vel = rb.linearVelocity;
            if (vel.sqrMagnitude < 0.0001f) return;

            Vector3 local = transform.InverseTransformDirection(vel);

            Vector3 dragLocal = new Vector3(
                -local.x * Mathf.Abs(local.x) * dragCoefficients.x,
                -local.y * Mathf.Abs(local.y) * dragCoefficients.y,
                -local.z * Mathf.Abs(local.z) * dragCoefficients.z
            );

            dragLocal += -local * 0.25f;

            rb.AddForce(transform.TransformDirection(dragLocal) * rb.mass, ForceMode.Force);

            float speed = vel.magnitude;
            if (speed > 4f)
            {
                Vector3 velFlat = Vector3.ProjectOnPlane(vel, transform.up);
                if (velFlat.sqrMagnitude > 0.01f)
                {
                    float signedAngle = Vector3.SignedAngle(transform.forward, velFlat.normalized, transform.up);
                    float strength = weathervane * Mathf.Clamp01(speed / 25f);
                    rb.AddTorque(transform.up * (signedAngle * Mathf.Deg2Rad * strength * rb.mass), ForceMode.Force);
                }
            }
        }

        private void ApplyAttitudeControl(float dt)
        {
            float authority = Mathf.Clamp01(_rotorSpeed * 1.25f);
            if (authority < 0.05f) return;

            float liftFraction = Mathf.Clamp01(_rotorThrust01 * maxThrustToWeight);
            authority *= Mathf.Lerp(0.25f, 1f, liftFraction);

            Vector3 desiredLocalAngVel = new Vector3(
                _pitchInput * maxPitchRate * Mathf.Deg2Rad,
                _yawInput * maxYawRate * Mathf.Deg2Rad,
                -_rollInput * maxRollRate * Mathf.Deg2Rad
            );

            Vector3 currentLocalAngVel = transform.InverseTransformDirection(rb.angularVelocity);
            Vector3 error = desiredLocalAngVel - currentLocalAngVel;

            Vector3 angularAccelLocal = error * rateResponse * authority;

            Vector3 angularAccelWorld = transform.TransformDirection(angularAccelLocal);
            rb.AddTorque(angularAccelWorld, ForceMode.Acceleration);

            rb.AddTorque(-rb.angularVelocity * angularDamping, ForceMode.Acceleration);
        }

        private void ApplyStabilityAssist(float dt)
        {
            if (_rotorSpeed < 0.2f) return;

            float pitchCmd = Mathf.Abs(_pitchInput);
            float rollCmd = Mathf.Abs(_rollInput);
            float assist = 1f - Mathf.Clamp01(Mathf.Max(pitchCmd, rollCmd) * 2f);
            if (assist <= 0f) return;

            Vector3 upError = Vector3.Cross(transform.up, Vector3.up);
            rb.AddTorque(upError * autoLevelStrength * assist * _rotorSpeed, ForceMode.Acceleration);

            Vector3 localAV = transform.InverseTransformDirection(rb.angularVelocity);
            Vector3 killLocal = new Vector3(-localAV.x, 0f, -localAV.z) * assist * 1.5f;
            rb.AddTorque(transform.TransformDirection(killLocal), ForceMode.Acceleration);
        }

        private float lastRocketTime = 0f;
        public float rocketBurstDelay = 0.4f;
        public bool rocketSideToggle = false;

        private void FireRocket()
        {
            if (leftRocketHull == null || rightRocketHull == null) return;
            Transform rocketMount = rocketSideToggle ? leftRocketHull : rightRocketHull;
            rocketSideToggle = !rocketSideToggle;

            lastRocketTime = Time.time;

            Vector3 rocketPosition = rocketMount.position;
            Vector3 targetDirection = this.transform.position + this.transform.forward * 1000f;

            GameObject rocket = Instantiate(
                RocketPrefab,
                rocketPosition,
                Quaternion.LookRotation(targetDirection)
            );

            Rocket rocketScript2 = rocket.AddComponent<Rocket>();
            rocketScript2.rb = rocket.GetComponent<Rigidbody>();

            rocketScript2.SetTarget(this.transform.position + this.transform.forward * 1000f);

            var rocketScript = rocket.AddComponent<ExplosiveObject>();
            rocketScript.Authoritative = SimulatesVehicle;
            rocketScript.gameObject.GetComponent<Collider>().isTrigger = true;
            Collider[] colliders = GetComponentsInChildren<Collider>();
            for (int i = 0; i < colliders.Length; i++)
            {
                rocketScript.ignoreColliders.Add(colliders[i]);
                Physics.IgnoreCollision(rocket.GetComponent<Collider>(), colliders[i]);
            }
            rocketScript.destructOnTouch = true;
            rocketScript.manualDetonation = false;
            rocketScript.explosionData.DamagePlayer = true;
            rocketScript.explosionData.IsLethal = false;
            rocketScript.explosionData.DamageAmount = 150f;
            rocketScript.effect = rocket.transform.GetChild(0).GetComponent<ParticleSystem>();
            rocketScript.source = rocket.gameObject.GetComponent<AudioSource>();
            rocketScript.explosionDelay = 12f;
            rocketScript.frameBeforeDestroy = () =>
            {
                rocketScript.transform.Find("Missile Rocket").Find("Fire Small").SetParent(null);
            };
            StartCoroutine(EnableRocketCollisionNextFrame(rocket.GetComponent<Collider>()));

            this.EmitSound("apatche_firerockets");
        }

        private IEnumerator EnableRocketCollisionNextFrame(Collider col)
        {
            yield return new WaitForSeconds(1);
            col.isTrigger = false;
        }

        private void ClampSpeeds()
        {
            Vector3 v = rb.linearVelocity;
            float speed = v.magnitude;
            if (speed > maxSpeed)
                rb.linearVelocity = v * (maxSpeed / speed);
        }

        protected override void UpdateVehicleAudio()
        {
            if (engineAudio == null) return;

            const float maxVolume = 0.4f;
            float load = Mathf.Clamp01(_rotorThrust01);
            float vol = _rotorSpeed * Mathf.Lerp(0.25f, 1f, load) * maxVolume;
            engineAudio.volume = Mathf.Clamp(vol, 0f, maxVolume);
            engineAudio.pitch = Mathf.Lerp(0.6f, 1.0f, _rotorSpeed) + load * 0.08f;
        }

        protected override void PreventFlipping(float threshold = 10f)
        {
        }

        public void OnGPhysSerializeView(Dictionary<string, object> data)
        {
            data["isShooting"] = isShooting;
            data["baseControllerPos"] = baseControllerPos.ToString();
            data["aimDirection"] = aimDirection.ToString();
            data["isInsideOfMe"] = isInsideOfMe;

            data["rotorSpeed"] = _rotorSpeed;
            data["rotorThrust"] = _rotorThrust01;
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

            if (data.TryGetValue("rotorSpeed", out object rotorSpeedObj) && rotorSpeedObj is float)
                _rotorSpeed = (float)rotorSpeedObj;
            else if (rotorSpeedObj is double)
                _rotorSpeed = (float)(double)rotorSpeedObj;

            if (data.TryGetValue("rotorThrust", out object rotorThrustObj) && rotorThrustObj is float)
                _rotorThrust01 = (float)rotorThrustObj;
            else if (rotorThrustObj is double)
                _rotorThrust01 = (float)(double)rotorThrustObj;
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