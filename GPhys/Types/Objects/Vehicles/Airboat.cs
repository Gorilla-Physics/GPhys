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
using UnityEngine.UIElements;
using UnityEngine.XR;

namespace GPhys.Types.Objects.Vehicles
{
    public class Airboat : GVehicle
    {
        public class AirboatPlatoon : MonoBehaviour
        {
            /*
             * 03/07/2025  00:23           141,434 pontoon_fast_water_loop1.wav (unused)
03/07/2025  00:23           175,262 pontoon_fast_water_loop2.wav (when moving on water)
03/07/2025  00:23            66,604 pontoon_impact_hard1.wav
03/07/2025  00:23           129,660 pontoon_impact_hard2.wav
03/07/2025  00:23            94,404 pontoon_scrape_rough1.wav
03/07/2025  00:23            81,054 pontoon_scrape_rough2.wav
03/07/2025  00:23            84,236 pontoon_scrape_rough3.wav
03/07/2025  00:23            68,336 pontoon_scrape_smooth1.wav
03/07/2025  00:23            59,132 pontoon_scrape_smooth2.wav
03/07/2025  00:23           123,148 pontoon_scrape_smooth3.wav
03/07/2025  00:23           106,776 pontoon_splash1.wav
03/07/2025  00:23           144,946 pontoon_splash2.wav
03/07/2025  00:23           524,500 pontoon_stopped_water_loop1.wav
            */

            public Airboat thisBoat;

            public AudioClip[] Splash;
            public AudioClip[] ImpactHard;
            public AudioClip[] ScrapeRough;
            public AudioClip[] ScrapeSmooth;
            public AudioClip FastWaterLoop;
            public AudioClip StoppedWaterLoop;
            public AudioSource MainSource;
            public AudioSource LoopSource;

            public void Start()
            {
                MainSource = GetComponent<AudioSource>();
                LoopSource = transform.GetChild(0).GetComponent<AudioSource>();

                Splash = new AudioClip[]
                {
                    PrecacheAsset<AudioClip>("pontoon_splash1"),
                    PrecacheAsset<AudioClip>("pontoon_splash2")
                };
                ImpactHard = new AudioClip[]
                {
                    PrecacheAsset<AudioClip>("pontoon_impact_hard1"),
                    PrecacheAsset<AudioClip>("pontoon_impact_hard2")
                };
                ScrapeRough = new AudioClip[]
                {
                    PrecacheAsset<AudioClip>("pontoon_scrape_rough1"),
                    PrecacheAsset<AudioClip>("pontoon_scrape_rough2"),
                    PrecacheAsset<AudioClip>("pontoon_scrape_rough3")
                };
                ScrapeSmooth = new AudioClip[]
                {
                    PrecacheAsset<AudioClip>("pontoon_scrape_smooth1"),
                    PrecacheAsset<AudioClip>("pontoon_scrape_smooth2"),
                    PrecacheAsset<AudioClip>("pontoon_scrape_smooth3")
                };
                FastWaterLoop = PrecacheAsset<AudioClip>("pontoon_fast_water_loop2");
                StoppedWaterLoop = PrecacheAsset<AudioClip>("pontoon_stopped_water_loop1");
            }

            public void OnSplashWater()
            {
                if (MainSource != null && Splash.Length > 0)
                {
                    AudioClip clip = Splash[UnityEngine.Random.Range(0, Splash.Length)];
                    MainSource.PlayOneShot(clip);
                }
            }

            public void OnImpactHard()
            {
                if (MainSource != null && ImpactHard.Length > 0)
                {
                    AudioClip clip = ImpactHard[UnityEngine.Random.Range(0, ImpactHard.Length)];
                    MainSource.PlayOneShot(clip);
                }
            }

            public void OnCollisionEnter(Collision collision)
            {
                if (thisBoat == null || thisBoat.rb == null) return;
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
                    else
                    {
                        var surfaceType = ImpactSoundManager.Instance.GTagSurfaceTypeToGPhysSurfaceType(
                            collision.GetSurfaceOverrideIndex()
                        );
                        if (surfaceType != ImpactSoundManager.SurfaceType.Metal)
                        {
                            if (MainSource != null && ScrapeSmooth.Length > 0)
                            {
                                AudioClip clip = ScrapeSmooth[UnityEngine.Random.Range(0, ScrapeSmooth.Length)];
                                MainSource.PlayOneShot(clip);
                            }
                        }
                        else
                        {
                            if (MainSource != null && ScrapeRough.Length > 0)
                            {
                                AudioClip clip = ScrapeRough[UnityEngine.Random.Range(0, ScrapeRough.Length)];
                                MainSource.PlayOneShot(clip);
                            }
                        }
                    }
                }
            }

            public void Update()
            {
                if (thisBoat == null || thisBoat.rb == null || LoopSource == null) return;
                if (thisBoat.isOnWater)
                {
                    if (thisBoat.rb.velocity.magnitude > 1f)
                    {
                        if (LoopSource.clip != FastWaterLoop)
                        {
                            LoopSource.clip = FastWaterLoop;
                            LoopSource.loop = true;
                            LoopSource.Play();
                        }
                    }
                    else
                    {
                        if (LoopSource.clip != StoppedWaterLoop)
                        {
                            LoopSource.clip = StoppedWaterLoop;
                            LoopSource.loop = true;
                            LoopSource.Play();
                        }
                    }
                }
                else
                {
                    if (LoopSource.isPlaying)
                        LoopSource.Stop();
                }
            }
        }

        public Rigidbody rb;
        public float enginePower = 3450f;
        public float turnPower = 900f;
        public float hoverHeight = 0.8f;
        public float hoverForce = 250f;
        public float buoyancyPointOffset = 1.5f;

        private float currentSpeed;
        private bool isOnWater;
        private float originalDrag = 0.2f;
        private float originalAngularDrag = 0.2f;

        private float forwardInput;
        private float turnInput;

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

        private const float ENGINE_MIN_VOLUME = 0.22f;
        private const float ENGINE_MAX_VOLUME = 0.62f;
        private const float FAN_MIN_VOLUME = 0.0f;
        private const float FAN_MAX_VOLUME = 0.82f;
        private const float ENGINE_MIN_PITCH = 0.95f;
        private const float ENGINE_MAX_PITCH = 1.22f;
        private const float FAN_MIN_PITCH = 0.95f;
        private const float FAN_MAX_PITCH = 1.18f;
        private const float CROSSFADE_TIME = 0.45f; 

        private float engineVolumeTarget = ENGINE_MIN_VOLUME;
        private float fanVolumeTarget = FAN_MIN_VOLUME;
        private float engineVolumeCurrent = ENGINE_MIN_VOLUME;
        private float fanVolumeCurrent = FAN_MIN_VOLUME;

        private float enginePitchTarget = ENGINE_MIN_PITCH;
        private float fanPitchTarget = FAN_MIN_PITCH;
        private float enginePitchCurrent = ENGINE_MIN_PITCH;
        private float fanPitchCurrent = FAN_MIN_PITCH;

        private float crossfadeVelocityEngine = 0f;
        private float crossfadeVelocityFan = 0f;
        private float crossfadeVelocityEnginePitch = 0f;
        private float crossfadeVelocityFanPitch = 0f;

        private const float MPH_TO_MPS = 0.44704f;
        private const float MAX_SPEED = 34f * MPH_TO_MPS;

        protected override void Start()
        {
            base.Start();
            if (rb == null)
                rb = GetComponent<Rigidbody>();

            rb.drag = 0f;
            rb.angularDrag = 0f;
            rb.mass = 15f;
            rb.centerOfMass = Vector3.zero;

            Transform engineAudioTransform = transform.FindBone("EngineAudio");
            if (engineAudioTransform != null)
                engineAudio = engineAudioTransform.GetComponent<AudioSource>();
            else
                Debug.LogError("EngineAudio bone not found on Airboat prefab.");

            Transform fanAudioTransform = transform.FindBone("Fan");
            if (fanAudioTransform != null)
                fanAudio = fanAudioTransform.GetComponent<AudioSource>();
            else
                Debug.LogError("Fan bone not found on Airboat prefab.");

            useBuiltInAudio = false;

            FanIdle = PrecacheAsset<AudioClip>("fan_blade_idle_loop1");
            FanMoving = PrecacheAsset<AudioClip>("fan_blade_fullthrottle_loop1");
            EngineIdle = PrecacheAsset<AudioClip>("fan_motor_idle_loop1");
            EngineMoving = PrecacheAsset<AudioClip>("fan_motor_fullthrottle_loop1");

            leftPlatoon = transform.FindBone("Left")?.gameObject.AddComponent<AirboatPlatoon>();
            rightPlatoon = transform.FindBone("Right")?.gameObject.AddComponent<AirboatPlatoon>();

            if(leftPlatoon != null) leftPlatoon.thisBoat = this;
            if (rightPlatoon != null) rightPlatoon.thisBoat = this;

            onPlayerEnter += () =>
            {
                if (engineAudio != null)
                {
                    AudioClip clip = PrecacheAsset<AudioClip>("fan_motor_start1");
                    if (clip != null)
                    {
                        engineAudio.PlayOneShot(clip);
                        this.DelayedAction(clip.length, () =>
                        {
                            if (canPlayEngineAudio)
                            {
                                engineAudio.clip = EngineIdle;
                                engineAudio.loop = true;
                                engineAudio.Play();
                                hasPlayedStartAudio = true;
                            }
                        });
                    }
                }
            };
            onPlayerLeave += () =>
            {
                if (engineAudio != null)
                {
                    AudioClip clip = PrecacheAsset<AudioClip>("fan_motor_shut_off1");
                    if (clip != null)
                        engineAudio.PlayOneShot(clip);
                }
            };

            seatTransform = transform.GetChild(2);

            originalDrag = rb.drag;
            originalAngularDrag = rb.angularDrag;

            WeaponAim = transform.FindBone("WeaponAim");
            Crosshair = transform.FindBone("Aim");
            ShootPoint = transform.FindBone("ShootPoint");
            weaponAudio = transform.FindBone("Airboat.Pontoon_R")?.GetComponent<AudioSource>();
            muzzleFlash = transform.FindBone("vfx_MuzzleFlash_01")?.GetComponent<ParticleSystem>();

            if (engineAudio != null)
            {
                engineAudio.volume = ENGINE_MIN_VOLUME;
                engineAudio.pitch = ENGINE_MIN_PITCH;
            }
            if (fanAudio != null)
            {
                fanAudio.volume = FAN_MIN_VOLUME;
                fanAudio.pitch = FAN_MIN_PITCH;
            }

            animator = GetComponentInChildren<Animator>();
        }

        private void Update()
        {
            DetectWater();
            if (animator != null)
            {
                animator.SetFloat("Velocity", rb.linearVelocity.magnitude);
                animator.SetFloat("RightVelocity", turnInput);
            }
        }

        protected override void FixedUpdate()
        {
            HandleAirboatInput();
            base.FixedUpdate();
            PreventFlipping();
            UpdateShoothair();

            if (isShooting)
            {
                if (didPlayLastSound)
                {
                    if (weaponAudio != null && weaponAudio.isPlaying)
                    {
                        weaponAudio.Stop();
                    }
                }
                if (Time.time - lastShootTime >= shootCooldown)
                {
                    Shoot(baseControllerPos + aimDirection * (6f * 25f));
                }
                didPlayLastSound = false;
            }
            else
            {
                if (weaponAudio != null && weaponAudio.isPlaying && !didPlayLastSound)
                {
                    didPlayLastSound = true;
                    weaponAudio.Stop();
                    if (lastShoot != null && lastShoot.Length > 0)
                    {
                        AudioClip clip = lastShoot[UnityEngine.Random.Range(0, lastShoot.Length)];
                        weaponAudio.PlayOneShot(clip);
                    }
                }
            }

            if (isInsideOfMe)
            {
                if (WeaponAim != null)
                {
                    Transform baseTransform = XRSettings.isDeviceActive
                        ? HEVSuit.Instance.rightHEVHand.handTransform
                        : Camera.main.transform;

                    float forwardOffset = 0.5f;
                    WeaponAim.position = baseTransform.position + baseTransform.forward * forwardOffset;

                    Quaternion alignmentOffset = Quaternion.Euler(-90f, 180f, 0f);
                    WeaponAim.rotation = baseTransform.rotation * alignmentOffset;
                }
            }
        }

        public float lastShootTime = 0f;
        public bool didPlayLastSound = false;

        public void UpdateShoothair()
        {
            if (HEVSuit.Instance == null || HEVSuit.Instance.rightHEVHand == null) return;
            if (Camera.main == null) return;

            if (WeaponAim == null || Crosshair == null) return;

            bool isNetworkedAndMine = false;
            if (GetComponent<NetworkedObject>() != null)
            {
                if (GetComponent<NetworkedObject>().isMine)
                {
                    isNetworkedAndMine = true;
                    if (!isInsideOfMe && isPlayerControlling)
                    {
                        isInsideOfMe = true;
                    }
                    else if (isInsideOfMe && !isPlayerControlling)
                    {
                        isInsideOfMe = false;
                    }
                }
            }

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
            baseControllerPos = XRSettings.isDeviceActive ? HEVSuit.Instance.rightHEVHand.handTransform.position : Camera.main.transform.position;
            aimDirection = XRSettings.isDeviceActive ? HEVSuit.Instance.rightHEVHand.handTransform.forward : Camera.main.transform.forward;
            float centreOffset = 6f;

            if (Crosshair != null)
            {
                Crosshair.position = baseControllerPos + aimDirection * centreOffset;
                Crosshair.LookAt(Camera.main.transform);
            }

            // send weapon rotation over the network, whenever entered or not, as long as this is our vehicle
            if (isNetworkedAndMine && WeaponAim != null)
            {
                SendCarAction("rotateweapon", PhysNetworking.QuaternionToString(WeaponAim.rotation));
            }

            // shooting now
            if (ShootPoint == null) return;

            bool isTrigger = false;

            // VR trigger
            if (HEVSuit.Instance.rightHEVHand.manager != null)
                isTrigger |= HEVSuit.Instance.rightHEVHand.manager.GetInput(HEVSuit.HEVHand.HEVInput.HEVHandInputType.Trigger) > 0.5f;

            // Mouse trigger
            if (Mouse.current != null && Mouse.current.leftButton.isPressed)
                isTrigger = true;

            // Gamepad trigger
            if (Gamepad.current != null && Gamepad.current.rightTrigger.isPressed)
                isTrigger = true;

            bool wasShooting = isShooting;
            isShooting = isTrigger;

            if (isNetworkedAndMine && isShooting != wasShooting)
            {
                SendCarAction(isShooting ? "startshoot" : "stopshoot");
            }
        }

        public void Shoot(Vector3 targetPos)
        {
            lastShootTime = Time.time;
            if (weaponAudio != null && shootLoop != null)
            {
                if (!weaponAudio.isPlaying)
                {
                    weaponAudio.clip = shootLoop;
                    weaponAudio.loop = true;
                    weaponAudio.Play();
                }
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

                ShootLibrary.Instance.FireShot(
                    BulletType.Airboat,
                    gunPosition,
                    endPosition,
                    GTPlayer.Instance.transform,
                    null,
                    1,
                    new List<Transform>() { this.transform }
                );
            }
        }

        private void HandleAirboatInput()
        {
            var inputPoller = ControllerInputPoller.instance;
            var keyboard = Keyboard.current;

            forwardInput = 0f;
            turnInput = 0f;

            if (isPlayerControlling)
            {
                if (inputPoller != null)
                {
                    forwardInput = inputPoller.leftControllerPrimary2DAxis.y;
                    turnInput = inputPoller.rightControllerPrimary2DAxis.x;
                }

                if (keyboard != null)
                {
                    if (keyboard.wKey.isPressed) forwardInput += 1f;
                    if (keyboard.sKey.isPressed) forwardInput -= 1f;
                    if (keyboard.aKey.isPressed) turnInput -= 1f;
                    if (keyboard.dKey.isPressed) turnInput += 1f;
                }

                if(Gamepad.current != null)
                {
                    forwardInput += Gamepad.current.leftStick.y.ReadValue();
                    turnInput += Gamepad.current.leftStick.x.ReadValue();
                }

                forwardInput = Mathf.Clamp(forwardInput, -1f, 1f);
                turnInput = Mathf.Clamp(turnInput, -1f, 1f);
            }
        }

        protected override Vector2 GetMovementInput(ControllerInputPoller inputPoller, Keyboard keyboard)
        {
            return Vector2.zero;
        }

        protected override void ApplyVehiclePhysics(Vector2 movementInput, bool primaryAction, bool secondaryAction)
        {
            if (rb == null) return;

            float forward = forwardInput;
            float turn = turnInput;

            Vector3 planeNormal = Vector3.up;          

            Vector3 forwardDir = Vector3.ProjectOnPlane(transform.forward, planeNormal).normalized;

            Vector3 moveDir = (forwardDir * forward);

            if (moveDir.sqrMagnitude > 0.01f)
            {
                moveDir.Normalize();
                Vector3 force = moveDir * enginePower;
                force.y = rb.linearVelocity.y; // preserve vertical velocity
                rb.AddForce(force * Time.fixedDeltaTime, ForceMode.Acceleration);
            }

            Vector3 horizontalVelocity = new Vector3(rb.velocity.x, 0f, rb.velocity.z);

            if (Mathf.Abs(forward) < 0.05f)
            {
                float frictionCoeff = 12.5f * rb.mass * 2f;
                Vector3 friction = -horizontalVelocity * frictionCoeff;
                rb.AddForce(friction * Time.fixedDeltaTime, ForceMode.Acceleration);
            }

            float maxSpeed = 11f;
            float currentSpeed = horizontalVelocity.magnitude;
            if (currentSpeed > maxSpeed)
            {
                Vector3 drag = -horizontalVelocity.normalized * ((currentSpeed - maxSpeed) * 8f * rb.mass);
                rb.AddForce(drag * Time.fixedDeltaTime, ForceMode.Acceleration);
            }

            if (Mathf.Abs(turn) > 0.01f)
            {
                rb.AddTorque(Vector3.up * turn * turnPower * Time.fixedDeltaTime, ForceMode.Acceleration);
            }
            else
            {
                rb.angularVelocity = Vector3.Lerp(rb.angularVelocity, Vector3.zero, 0.05f);
            }

            currentSpeed = rb.velocity.magnitude;
        }

        protected override void UpdateVehicleAudio()
        {
            float speed = rb != null ? rb.velocity.magnitude : 0f;
            float speedFrac = Mathf.Clamp01(speed / MAX_SPEED);

            engineVolumeTarget = Mathf.Lerp(ENGINE_MIN_VOLUME, ENGINE_MAX_VOLUME, speedFrac);
            fanVolumeTarget = Mathf.Lerp(FAN_MIN_VOLUME, FAN_MAX_VOLUME, speedFrac);

            enginePitchTarget = Mathf.Lerp(ENGINE_MIN_PITCH, ENGINE_MAX_PITCH, speedFrac);
            fanPitchTarget = Mathf.Lerp(FAN_MIN_PITCH, FAN_MAX_PITCH, speedFrac);

            if (engineAudio != null)
            {
                engineVolumeCurrent = Mathf.SmoothDamp(engineVolumeCurrent, engineVolumeTarget, ref crossfadeVelocityEngine, CROSSFADE_TIME);
                engineAudio.volume = engineVolumeCurrent;
                enginePitchCurrent = Mathf.SmoothDamp(enginePitchCurrent, enginePitchTarget, ref crossfadeVelocityEnginePitch, CROSSFADE_TIME);
                engineAudio.pitch = enginePitchCurrent;
            }
            if (fanAudio != null)
            {
                fanVolumeCurrent = Mathf.SmoothDamp(fanVolumeCurrent, fanVolumeTarget, ref crossfadeVelocityFan, CROSSFADE_TIME);
                fanAudio.volume = fanVolumeCurrent;
                fanPitchCurrent = Mathf.SmoothDamp(fanPitchCurrent, fanPitchTarget, ref crossfadeVelocityFanPitch, CROSSFADE_TIME);
                fanAudio.pitch = fanPitchCurrent;
            }

            if (engineAudio != null)
            {
                if (speedFrac > 0.05f)
                {
                    if (fanAudio != null && fanAudio.clip != FanMoving)
                    {
                        fanAudio.clip = FanMoving;
                        fanAudio.loop = true;
                        fanAudio.Play();
                    }
                    if (engineAudio.clip != EngineMoving)
                    {
                        engineAudio.clip = EngineMoving;
                        engineAudio.loop = true;
                        engineAudio.Play();
                    }
                }
                else
                {
                    if (fanAudio != null && fanAudio.clip != FanIdle)
                    {
                        fanAudio.clip = FanIdle;
                        fanAudio.loop = true;
                        fanAudio.Play();
                    }
                    if (engineAudio.clip != EngineIdle)
                    {
                        engineAudio.clip = EngineIdle;
                        engineAudio.loop = true;
                        engineAudio.Play();
                    }
                }
            }
        }
        private void DetectWater()
        {
            Vector3 position = transform.position;

            Vector3[] buoyancyPoints = new Vector3[]
            {
                position + transform.forward * buoyancyPointOffset + transform.right * buoyancyPointOffset,
                position + transform.forward * buoyancyPointOffset - transform.right * buoyancyPointOffset,
                position - transform.forward * buoyancyPointOffset + transform.right * buoyancyPointOffset,
                position - transform.forward * buoyancyPointOffset - transform.right * buoyancyPointOffset
            };

            GPhysWaterVolume[] waterVolumes = Plugin.Instance.allWaterVolumes.ToArray();

            bool wasOnWater = isOnWater;
            isOnWater = false;
            int pointsInWater = 0;

            for (int p = 0; p < buoyancyPoints.Length; p++)
            {
                Vector3 buoyancyPoint = buoyancyPoints[p];
                float buoyancyPointY = buoyancyPoint.y;

                float closestWaterSurfaceY = float.MinValue;
                bool foundWaterAtPoint = false;

                for (int i = 0; i < waterVolumes.Length; i++)
                {
                    var water = waterVolumes[i];

                    if (!water.IsPointInsideXZ(buoyancyPoint))
                        continue;

                    float surfaceY = water.GetSurfaceY();
                    float depth = surfaceY - buoyancyPointY;

                    if (depth > 0f && surfaceY > closestWaterSurfaceY)
                    {
                        closestWaterSurfaceY = surfaceY;
                        foundWaterAtPoint = true;
                    }
                }

                if (foundWaterAtPoint)
                {
                    isOnWater = true;
                    pointsInWater++;

                    float depth = closestWaterSurfaceY - buoyancyPointY;
                    float buoyancy = Mathf.Clamp(depth / hoverHeight, 0f, 1f) * (hoverForce * 0.25f);

                    Vector3 pointVelocity = rb.GetPointVelocity(buoyancyPoint);
                    float damping = -pointVelocity.y * 8f;

                    Vector3 force = Vector3.up * (buoyancy + damping);
                    rb.AddForceAtPosition(force, buoyancyPoint, ForceMode.Acceleration);
                }
            }

            if (isOnWater && pointsInWater > 0)
            {
                float waterDragMultiplier = Mathf.Lerp(1f, 3f, pointsInWater / 4f);
                rb.drag = originalDrag * waterDragMultiplier;
                rb.angularDrag = originalAngularDrag * (waterDragMultiplier * 1.5f);
            }
            else if (!isOnWater && wasOnWater)
            {
                rb.drag = originalDrag;
                rb.angularDrag = originalAngularDrag;
            }
        }

        protected override void PreventFlipping(float threshold = 10f)
        {
            Vector3 euler = transform.eulerAngles;
            if (Mathf.Abs(Mathf.DeltaAngle(euler.z, 180f)) < threshold)
            {
                euler.z = 0f;
                transform.eulerAngles = euler;
                if (rb != null)
                    rb.angularVelocity = Vector3.zero;
            }
        }

        public void OnGPhysSerializeView(Dictionary<string, object> data)
        {
            // network shoot, base controller pos, aim direction, is shooting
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
