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
    public class Airboat : GVehicle, PhysNetwork.IGPhysObservable
    {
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

        public float shootCooldown = 0.08f;

        public bool isShooting = false;
        public Vector3 baseControllerPos;
        public Vector3 aimDirection;
        public bool isInsideOfMe = false;

        protected override void Start()
        {
            base.Start();
            if (rb == null)
                rb = GetComponent<Rigidbody>();

            rb.drag = 0f;
            rb.angularDrag = 0f;
            rb.mass = 15f;
            rb.centerOfMass = Vector3.zero;

            if (engineAudio == null)
                engineAudio = GetComponent<AudioSource>();

            seatTransform = transform.GetChild(2);

            originalDrag = rb.drag;
            originalAngularDrag = rb.angularDrag;

            WeaponAim = transform.FindBone("WeaponAim");
            Crosshair = transform.FindBone("Aim");
            ShootPoint = transform.FindBone("ShootPoint");
            weaponAudio = transform.FindBone("Airboat.Pontoon_R")?.GetComponent<AudioSource>();
            muzzleFlash = transform.FindBone("vfx_MuzzleFlash_01")?.GetComponent<ParticleSystem>();
        }

        private void Update()
        {
            DetectWater();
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
            if(HEVSuit.Instance == null || HEVSuit.Instance.rightHEVHand == null) return;
            if(Camera.main == null) return;

            if(WeaponAim == null || Crosshair == null) return;

            if (GetComponent<NetworkedObject>().isMine)
            {
                if (!isInsideOfMe && isPlayerControlling)
                {
                    isInsideOfMe = true;
                }
                else if (isInsideOfMe && !isPlayerControlling)
                {
                    isInsideOfMe = false;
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

            isShooting = isTrigger;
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
            if (engineAudio != null)
            {
                engineAudio.pitch = Mathf.Lerp(0.5f, 1.5f, currentSpeed / 20f);
                if (isPlayerControlling && !engineAudio.isPlaying)
                    engineAudio.Play();
                else if (!isPlayerControlling && engineAudio.isPlaying)
                    engineAudio.Stop();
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
