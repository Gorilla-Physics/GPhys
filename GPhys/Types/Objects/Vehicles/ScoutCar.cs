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
using UnityEngine;
using GPhys.Abstracts;
using UnityEngine.InputSystem;
using UnityEngine.XR;

namespace GPhys.Types.Objects.Vehicles
{
    public class ScoutCar : GVehicle
    {
        public WheelCollider frontLeftWheel;
        public WheelCollider frontRightWheel;
        public WheelCollider rearLeftWheel;
        public WheelCollider rearRightWheel;

        public Transform frontLeftWheelTransform;
        public Transform frontRightWheelTransform;
        public Transform rearLeftWheelTransform;
        public Transform rearRightWheelTransform;
        public float motorTorque = 2500f;
        public float maxSteerAngle = 35f;

        public Transform steeringWheel;

        public float boostMultiplier = 12.0f;
        public float boostDuration = 15f;
        public float boostCooldown = 3.0f;
        public ParticleSystem[] boostParticles;

        private float steerInput;
        private float motorInput;
        private float currentSpeed;
        private bool isBoosting;
        private float boostTimer;
        private float boostCooldownTimer;

        public Transform WeaponAim;
        public Transform Crosshair;

        public TauCannon tauCannon;

        protected override void Start()
        {
            base.Start();
            SetupAllWheelColliders();
            TauCannon cannon = this.transform.FindBone("Rig_Buggy.Gun_Parent").AddComponent<TauCannon>();
            cannon.isVehicleCannon = true;
            cannon.chargeSounds = (AudioClip[])Plugin.Instance.TauCannonchargeSounds.Clone();
            cannon.fireSounds = (AudioClip[])Plugin.Instance.TauCannonfireSounds.Clone();
            cannon.aftershockSounds = (AudioClip[])Plugin.Instance.TauCannonaftershockSounds.Clone();
            cannon.overchargeSound = Plugin.Instance.TauCannonoverchargeSound;
            cannon.spinUpSound = Plugin.Instance.TauCannonspinUpSound;
            WeaponAim = transform.FindBone("WeaponAim");
            Crosshair = transform.FindBone("Aim");
        }

        public void FixedUpdate()
        {
            UpdateWheelVisuals();
            base.FixedUpdate();
        }

        public void Update()
        {
            UpdateShoothair();
        }

        public float lastShootTime = 0f;
        public bool didPlayLastSound = false;

        public void UpdateShoothair()
        {
            if (HEVSuit.Instance == null || HEVSuit.Instance.rightHEVHand == null) return;
            if (Camera.main == null) return;

            if (WeaponAim == null || Crosshair == null) return;

            if (!isPlayerControlling)
            {
                if (Crosshair.gameObject.activeSelf)
                    Crosshair.gameObject.SetActive(false);
                if (WeaponAim.gameObject.activeSelf)
                    WeaponAim.gameObject.SetActive(false);
                return;
            }
            else
            {
                if (!Crosshair.gameObject.activeSelf)
                    Crosshair.gameObject.SetActive(true);
                if (!WeaponAim.gameObject.activeSelf)
                    WeaponAim.gameObject.SetActive(true);
            }

            // Crosshair first
            Vector3 baseControllerPos = XRSettings.isDeviceActive ? HEVSuit.Instance.rightHEVHand.handTransform.position : Camera.main.transform.position;
            Vector3 aimDirection = XRSettings.isDeviceActive ? HEVSuit.Instance.rightHEVHand.handTransform.forward : Camera.main.transform.forward;
            float centreOffset = 6f;

            if (Crosshair != null)
            {
                Crosshair.position = baseControllerPos + aimDirection * centreOffset;
                Crosshair.LookAt(Camera.main.transform);
            }

            // now weapon aim
            if (WeaponAim != null)
            {
                Transform baseTransform = XRSettings.isDeviceActive
                    ? HEVSuit.Instance.rightHEVHand.handTransform
                    : Camera.main.transform;

                float forwardOffset = 0.5f;
                WeaponAim.position = baseTransform.position + baseTransform.forward * forwardOffset;

                Quaternion alignmentOffset = Quaternion.Euler(-90f, 90f, 0f);
                WeaponAim.rotation = baseTransform.rotation * alignmentOffset;
            }
        }

        protected override void ApplyVehiclePhysics(Vector2 movementInput, bool primaryAction, bool secondaryAction)
        {
            steerInput = movementInput.x;
            motorInput = movementInput.y;

            HandleBoost(primaryAction);

            float torque = motorTorque;
            if (isBoosting)
            {
                torque *= boostMultiplier;
                UpdateBoostTimer();
            }

            UpdateBoostCooldown();
            ApplyWheelPhysics(torque);
        }

        protected override void UpdateVehicleAudio()
        {
            if (engineAudio != null)
            {
                currentSpeed = (frontLeftWheel.rpm + frontRightWheel.rpm + rearLeftWheel.rpm + rearRightWheel.rpm) * 0.25f;
                engineAudio.pitch = Mathf.Lerp(0.7f, 1.7f, Mathf.Abs(currentSpeed) / 120f);

                if (!engineAudio.isPlaying)
                    engineAudio.Play();
            }
        }

        private void HandleBoost(bool boostPressed)
        {
            if (boostPressed && !isBoosting && boostCooldownTimer <= 0f)
            {
                StartBoost();
            }

            if (isBoosting && boostTimer <= 0f)
            {
                StopBoost();
            }
        }

        private void StartBoost()
        {
            isBoosting = true;
            boostTimer = boostDuration;
            var rb = GetComponent<Rigidbody>();
            if (rb != null)
                rb.mass /= 2f;
            boostCooldownTimer = boostCooldown + boostDuration;

            if (boostParticles != null)
            {
                foreach (var particle in boostParticles)
                {
                    if (particle != null)
                        particle.Play();
                }
            }
        }

        private void StopBoost()
        {
            var rb = GetComponent<Rigidbody>();
            if (rb != null)
                rb.mass *= 2f;
            isBoosting = false;

            if (boostParticles != null)
            {
                foreach (var particle in boostParticles)
                {
                    if (particle != null)
                        particle.Stop();
                }
            }
        }

        private void UpdateBoostTimer()
        {
            if (isBoosting)
            {
                boostTimer -= Time.fixedDeltaTime;
                if (boostTimer <= 0f)
                    isBoosting = false;
            }
        }

        private void UpdateBoostCooldown()
        {
            if (boostCooldownTimer > 0f)
                boostCooldownTimer -= Time.fixedDeltaTime;
        }

        private void ApplyWheelPhysics(float torque)
        {
            // Apply steering to front wheels
            frontLeftWheel.steerAngle = steerInput * maxSteerAngle;
            frontRightWheel.steerAngle = steerInput * maxSteerAngle;

            // Apply motor torque to rear wheels
            rearLeftWheel.motorTorque = motorInput * torque;
            rearRightWheel.motorTorque = motorInput * torque;

            // Apply braking when no input
            float brakeForce = isPlayerControlling && Mathf.Abs(motorInput) < 0.1f ? 1000f : 0f;
            frontLeftWheel.brakeTorque = brakeForce;
            frontRightWheel.brakeTorque = brakeForce;
            rearLeftWheel.brakeTorque = 0f;
            rearRightWheel.brakeTorque = 0f;
        }

        private void SetupAllWheelColliders()
        {
            SetupWheelCollider(frontLeftWheel);
            SetupWheelCollider(frontRightWheel);
            SetupWheelCollider(rearLeftWheel);
            SetupWheelCollider(rearRightWheel);
        }

        public void SetupWheelCollider(WheelCollider wheel)
        {
            if (wheel == null) return;


        }

        private WheelFrictionCurve SetupFriction(WheelFrictionCurve friction, float extremum, float extremumSlip, float asymptote, float asymptoteSlip)
        {
            friction.extremumValue = extremum;
            friction.extremumSlip = extremumSlip;
            friction.asymptoteValue = asymptote;
            friction.asymptoteSlip = asymptoteSlip;
            friction.stiffness = 1.2f;

            return friction;
        }

        private void UpdateWheelVisuals()
        {
            UpdateWheelVisual(frontLeftWheel, frontLeftWheelTransform);
            UpdateWheelVisual(frontRightWheel, frontRightWheelTransform);
            UpdateWheelVisual(rearLeftWheel, rearLeftWheelTransform);
            UpdateWheelVisual(rearRightWheel, rearRightWheelTransform);
        }

        private void UpdateWheelVisual(WheelCollider collider, Transform wheelTransform)
        {
            if (collider == null || wheelTransform == null)
                return;

            Vector3 pos;
            Quaternion rot;
            collider.GetWorldPose(out pos, out rot);

            wheelTransform.GetChild(0).rotation = rot;
            wheelTransform.GetChild(0).position = pos;

            // Handle steering visualization for front wheels
            if (collider == frontLeftWheel || collider == frontRightWheel)
            {
                var parent = wheelTransform.parent;
                if (parent != null)
                {
                    Vector3 localEuler = parent.localEulerAngles;
                    localEuler.y = steerInput * maxSteerAngle;
                    parent.localEulerAngles = localEuler;
                }
            }
        }
    }
}
