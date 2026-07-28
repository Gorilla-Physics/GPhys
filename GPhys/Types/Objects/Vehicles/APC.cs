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
using GorillaTagScripts.CustomMapSupport;
using GPhys.Abstracts;
using GPhys.PhysNetwork;
using GPhys.Types.Objects.Extensions;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace GPhys.Types.Objects.Vehicles
{
    public class APC : GVehicle, PhysNetwork.IGPhysObservable
    {
        // Movement (Jalopy-style)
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

        public Transform rocketOrigion;

        private float steerInput;
        private float motorInput;
        private float currentSpeed;

        // Weapons (Airboat-style)
        public Transform WeaponAim;
        public Transform Crosshair;
        public Transform ShootPoint;

        public AudioSource weaponAudio;
        public ParticleSystem muzzleFlash;
        public float shootCooldown = 0.08f;
        public float lastShootTime = 0f;
        public bool didPlayLastSound = false;

        public bool isShooting = false;
        public Vector3 baseControllerPos;
        public Vector3 aimDirection;
        public bool isInsideOfMe = false;

        // NPC Weapon Control
        public class WeaponControl
        {
            public Vector3? PulseTarget;
            public Vector3? RocketTarget;
            public bool PulseFire;
            public bool RocketFire;
        }
        public WeaponControl weaponControl = new WeaponControl();

        protected override void Start()
        {
            base.Start();

            WeaponAim = transform.FindBone("WeaponAim");
            Crosshair = transform.FindBone("Aim");
            ShootPoint = transform.FindBone("ShootPoint");
            weaponAudio = transform.FindBone("APC.Turret")?.GetComponent<AudioSource>();
            muzzleFlash = transform.FindBone("vfx_MuzzleFlash_01")?.GetComponent<ParticleSystem>();
            rocketOrigion= transform.FindBone("RocketPoint");
        }

        protected override void FixedUpdate()
        {
            base.FixedUpdate();
            UpdateWheelVisuals();
            HandleNPCWeaponControl();
        }

        protected override void ApplyVehiclePhysics(Vector2 movementInput, bool primaryAction, bool secondaryAction)
        {
            float torque = motorTorque;
            steerInput = Mathf.Clamp(movementInput.x, -1f, 1f);
            motorInput = Mathf.Clamp(movementInput.y, -1f, 1f);

            ApplyWheelPhysics(torque);
            UpdateWheelVisuals();
        }

        private void ApplyWheelPhysics(float torque)
        {
            if (frontLeftWheel) frontLeftWheel.steerAngle = steerInput * maxSteerAngle;
            if (frontRightWheel) frontRightWheel.steerAngle = steerInput * maxSteerAngle;

            if (rearLeftWheel) rearLeftWheel.motorTorque = motorInput * torque;
            if (rearRightWheel) rearRightWheel.motorTorque = motorInput * torque;

            float brakeForce = isPlayerControlling && Mathf.Abs(motorInput) < 0.1f ? 1000f : 0f;

            if (frontLeftWheel) frontLeftWheel.brakeTorque = brakeForce;
            if (frontRightWheel) frontRightWheel.brakeTorque = brakeForce;
            if (rearLeftWheel) rearLeftWheel.brakeTorque = 0f;
            if (rearRightWheel) rearRightWheel.brakeTorque = 0f;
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
            if (collider == null || wheelTransform == null) return;

            collider.GetWorldPose(out Vector3 pos, out Quaternion rot);
            wheelTransform.position = pos;
            wheelTransform.rotation = rot;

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
        private void HandleNPCWeaponControl()
        {
            if (weaponControl.PulseFire && weaponControl.PulseTarget.HasValue)
            {
                if (Time.time - lastShootTime >= shootCooldown)
                {
                    ShootPulse(weaponControl.PulseTarget.Value);
                }
            }
            WeaponAim.rotation = Quaternion.LookRotation((weaponControl.PulseTarget ?? weaponControl.RocketTarget ?? (transform.position + transform.forward)) - WeaponAim.position);
            if (weaponControl.RocketFire && weaponControl.RocketTarget.HasValue)
            {
                FireRocket(weaponControl.RocketTarget.Value);
            }
        }

        public void ShootPulse(Vector3 targetPos)
        {
            lastShootTime = Time.time;
            if (weaponAudio != null)
            {
                weaponAudio.Play();
            }
            if (muzzleFlash != null)
            {
                muzzleFlash.Play();
            }

            Vector3 gunPosition = ShootPoint.position;
            Vector3 toTarget = (targetPos - gunPosition).normalized;

            int bulletsPerShot = 5;
            float coneAngle = 4f;

            for (int i = 0; i < bulletsPerShot; i++)
            {
                float angle = UnityEngine.Random.Range(-coneAngle * 0.5f, coneAngle * 0.5f);
                Quaternion rot = Quaternion.AngleAxis(angle, Vector3.up);
                Vector3 coneDir = rot * toTarget;

                float vAngle = UnityEngine.Random.Range(-coneAngle * 0.25f, coneAngle * 0.25f);
                rot = Quaternion.AngleAxis(vAngle, Vector3.right);
                coneDir = rot * coneDir;

                coneDir.Normalize();
                Vector3 endPosition = gunPosition + coneDir * 320f;

                Transform shooterTransform = null;
                if (drivingGNPC != null)
                    shooterTransform = drivingGNPC.transform;
                else if (GTPlayer.Instance != null)
                    shooterTransform = GTPlayer.Instance.transform;
                else
                    Debug.LogWarning("APC: No valid shooter transform found (drivingGNPC and GTPlayer.Instance are null)!");

                ShootLibrary.Instance.FireShot(
                    BulletType.Airboat,
                    gunPosition,
                    endPosition,
                    shooterTransform,
                    null,
                    1,
                    new List<Transform>() { this.transform }
                );
            }
        }

        public void FireRocket(Vector3 targetPos)
        {
            Vector3 rocketPosition = rocketOrigion != null ? rocketOrigion.position : (transform.position + transform.forward * 2f + Vector3.up * 1f);
            Vector3 apcLocalTarget = transform.InverseTransformPoint(targetPos);

            if(GetComponent<NetworkedObject>().isMine)
            {
                string carID = PhysNetworking.SpawnedObjectAndIDs[this.gameObject];
                string action = "ShootRocket";
                string extraData = PhysNetworking.Vector3ToString(targetPos);

                PhysNetworking.SendNetwEvent("caraction", carID, action, extraData);
            }

            // Check if X distance is under 0.1
            if (Mathf.Abs(apcLocalTarget.x) < 0.1f)
            {
                // Calculate mid-point above the APC
                Vector3 apcCenter = transform.position;
                Vector3 midPoint = apcCenter + new Vector3(0, 4.988045f, 0);

                // Create a list of waypoints: start, mid, end
                List<Vector3> curvePoints = new List<Vector3>
        {
            rocketPosition,
            midPoint,
            targetPos
        };

                GameObject rocket = Instantiate(
                    ClassicApache.RocketPrefab,
                    rocketPosition,
                    Quaternion.LookRotation((midPoint - rocketPosition).normalized)
                );

                Rocket rocketScript2 = rocket.AddComponent<Rocket>();
                rocketScript2.rb = rocket.GetComponent<Rigidbody>();

                var rocketScript = rocket.AddComponent<ExplosiveObject>();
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
                rocketScript.explosionData.DamageAmount = 100f;
                rocketScript.effect = rocket.transform.GetChild(0).GetComponent<ParticleSystem>();
                rocketScript.source = rocket.gameObject.GetComponent<AudioSource>();
                rocketScript.explosionDelay = 12f;
                rocketScript.frameBeforeDestroy = () =>
                {
                    rocketScript.transform.Find("Missile Rocket").Find("Fire Small").SetParent(null);
                };
                StartCoroutine(EnableRocketCollisionNextFrame(rocket.GetComponent<Collider>()));
            }
            else
            {
                // Default straight rocket
                Vector3 targetDirection = (targetPos - rocketPosition).normalized;

                GameObject rocket = Instantiate(
                    ClassicApache.RocketPrefab,
                    rocketPosition,
                    Quaternion.LookRotation(targetDirection)
                );

                Rocket rocketScript2 = rocket.AddComponent<Rocket>();
                rocketScript2.rb = rocket.GetComponent<Rigidbody>();

                rocketScript2.SetTarget(targetPos);

                var rocketScript = rocket.AddComponent<ExplosiveObject>();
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
                rocketScript.explosionData.DamageAmount = 100f;
                rocketScript.effect = rocket.transform.GetChild(0).GetComponent<ParticleSystem>();
                rocketScript.source = rocket.gameObject.GetComponent<AudioSource>();
                rocketScript.explosionDelay = 12f;
                rocketScript.frameBeforeDestroy = () =>
                {
                    rocketScript.transform.Find("Missile Rocket").Find("Fire Small").SetParent(null);
                };
                StartCoroutine(EnableRocketCollisionNextFrame(rocket.GetComponent<Collider>()));
            }
        }

        private IEnumerator EnableRocketCollisionNextFrame(Collider col)
        {
            yield return new WaitForFixedUpdate(); // wait for physics step
            col.isTrigger = false;
        }

        public void SetPulseTarget(Vector3 target, bool fire)
        {
            weaponControl.PulseTarget = target;
            weaponControl.PulseFire = fire;
        }

        public void SetRocketTarget(Vector3 target, bool fire)
        {
            weaponControl.RocketTarget = target;
            weaponControl.RocketFire = fire;
        }

        public void Update()
        {
            // if npc is null then we can assume it's player controlled and do player weapon handling
            if (drivingGNPC == null)
            {
                HandlePlayerWeaponControl();
            }
            else if (Crosshair != null && Crosshair.gameObject.activeSelf)
            {
                Crosshair.gameObject.SetActive(false);
            }
            if (isInsideOfMe)
            {
                if (WeaponAim != null)
                {
                    Transform baseTransform = UnityEngine.XR.XRSettings.isDeviceActive && HEVSuit.Instance != null && HEVSuit.Instance.rightHEVHand != null
                        ? HEVSuit.Instance.rightHEVHand.handTransform
                        : (Camera.main != null ? Camera.main.transform : transform);

                    float forwardOffset = 0.5f;
                    WeaponAim.position = baseTransform.position + baseTransform.forward * forwardOffset;

                    Quaternion alignmentOffset = Quaternion.Euler(0f, 0f, 0f);
                    WeaponAim.rotation = baseTransform.rotation * alignmentOffset;
                }
            }
            if (isShooting)
            {
                if (Time.time - lastShootTime >= shootCooldown)
                {
                    ShootPulse(baseControllerPos + aimDirection * (6 * 25f));
                }
                didPlayLastSound = false;
            }
            UpdateWheelVisuals();
        }

        public bool wasAButton = false;

        public void HandlePlayerWeaponControl()
        {
            // Show/hide crosshair and weapon aim based on control state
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

            // Determine aiming direction
            baseControllerPos = UnityEngine.XR.XRSettings.isDeviceActive && HEVSuit.Instance != null && HEVSuit.Instance.rightHEVHand != null
                ? HEVSuit.Instance.rightHEVHand.handTransform.position
                : (Camera.main != null ? Camera.main.transform.position : transform.position);

            aimDirection = UnityEngine.XR.XRSettings.isDeviceActive && HEVSuit.Instance != null && HEVSuit.Instance.rightHEVHand != null
                ? HEVSuit.Instance.rightHEVHand.handTransform.forward
                : (Camera.main != null ? Camera.main.transform.forward : transform.forward);

            float centreOffset = 6f;

            // Update crosshair position and orientation
            if (Crosshair != null)
            {
                Crosshair.position = baseControllerPos + aimDirection * centreOffset;
                if (Camera.main != null)
                    Crosshair.LookAt(Camera.main.transform);
            }

            // Update weapon aim position and orientation


            // Shooting logic
            if (ShootPoint == null) return;

            bool isTrigger = false;
            bool aButton = false;

            // VR trigger
            if (HEVSuit.Instance != null && HEVSuit.Instance.rightHEVHand != null && HEVSuit.Instance.rightHEVHand.manager != null)
                isTrigger |= HEVSuit.Instance.rightHEVHand.manager.GetInput(HEVSuit.HEVHand.HEVInput.HEVHandInputType.Trigger) > 0.5f;

            // Mouse trigger
            if (UnityEngine.InputSystem.Mouse.current != null && UnityEngine.InputSystem.Mouse.current.leftButton.isPressed)
                isTrigger = true;

            // Gamepad trigger
            if (UnityEngine.InputSystem.Gamepad.current != null && UnityEngine.InputSystem.Gamepad.current.rightTrigger.isPressed)
                isTrigger = true;

            // A button (or right click)
            if (HEVSuit.Instance != null && HEVSuit.Instance.rightHEVHand != null && HEVSuit.Instance.rightHEVHand.manager != null)
                aButton |= HEVSuit.Instance.rightHEVHand.manager.GetInput(HEVSuit.HEVHand.HEVInput.HEVHandInputType.Secondary) > 0.5f;

            // right click as alternative to a button
            if (UnityEngine.InputSystem.Mouse.current != null && UnityEngine.InputSystem.Mouse.current.rightButton.isPressed)
                aButton = true;

            // lastly, game
            if (UnityEngine.InputSystem.Gamepad.current != null && UnityEngine.InputSystem.Gamepad.current.buttonEast.isPressed)
                aButton = true;

            isShooting = isTrigger;

            if (aButton)
            {
                // Fire rocket logic here
                if (!wasAButton)
                {
                    FireRocket(baseControllerPos + aimDirection * (centreOffset * 25f));
                    wasAButton = true;
                }
            }
            else
            {
                wasAButton = false;
            }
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
