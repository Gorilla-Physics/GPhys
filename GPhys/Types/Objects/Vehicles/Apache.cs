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
    public class Apache : GVehicle
    {
        public Rigidbody rb;
        public float enginePower = 1450f;
        public float turnPower = 300f;

        private float upDownInput;
        private float forwardInput;
        private float turnInput;

        public Transform WeaponAim;
        public Transform Crosshair;
        public Transform ShootPoint;

        public AudioClip shootLoop;
        public AudioClip[] lastShoot;
        public AudioSource weaponAudio;

        public Animator animator;

        public float shootCooldown = 0.1f;

        public bool isShooting = false;
        public Vector3 baseControllerPos;
        public Vector3 aimDirection;
        public bool isInsideOfMe = false;

        public AudioSource engineAudio;

        private float _throttle;
        private float _responsiveness = 500f;
        private float _roll;
        private float _yaw;
        private float _pitch;

        protected override void Start()
        {
            base.Start();
            if (rb == null)
                rb = GetComponent<Rigidbody>();

            engineAudio = GetComponent<AudioSource>();

            rb.mass = 360;
            rb.angularDamping = 0.05f;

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
                animator.speed = rb.velocity.magnitude / 10f;
            }
        }

        protected override void FixedUpdate()
        {
            HandleApacheInput();
            base.FixedUpdate();
            PreventFlipping();
            UpdateShoothair();

            if (isShooting)
            {
                if (weaponAudio != null && weaponAudio.isPlaying)
                {
                    weaponAudio.Stop();
                }
                if (Time.time - lastShootTime >= shootCooldown)
                {
                    Shoot(baseControllerPos + aimDirection * (6f * 25f));
                }
            }
            else
            {
                if (weaponAudio != null && weaponAudio.isPlaying)
                {
                    weaponAudio.Stop();
                }
            }

            if (isInsideOfMe)
            {
                if (WeaponAim != null)
                {
                    Transform baseTransform = XRSettings.isDeviceActive
                        ? HEVSuit.Instance.rightHEVHand.handTransform
                        : Camera.main.transform;

                    float forwardOffset = 35f;
                    WeaponAim.position = baseTransform.position + baseTransform.forward * forwardOffset;

                    Quaternion alignmentOffset = Quaternion.Euler(-90f, 180f, 0f);
                    WeaponAim.rotation = baseTransform.rotation * alignmentOffset;
                }
            }
        }

        public float lastShootTime = 0f;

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
                SendCarAction("rotateweaponapache", PhysNetworking.QuaternionToString(WeaponAim.rotation));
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
                SendCarAction(isShooting ? "startshootapache" : "stopshootapache");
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

            Vector3 gunPosition = ShootPoint.position;
            Vector3 toTarget = (targetPos - gunPosition).normalized;

            int bulletsPerShot = 5;
            float coneAngle = 0.1f;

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
                    BulletType.Defense,
                    gunPosition,
                    endPosition,
                    GTPlayer.Instance.transform,
                    null,
                    1,
                    new List<Transform>() { this.transform }
                );
            }
        }

        private void HandleApacheInput()
        {
            var inputPoller = ControllerInputPoller.instance;
            var keyboard = Keyboard.current;

            forwardInput = 0f;
            turnInput = 0f;
            upDownInput = 0f;

            if (isPlayerControlling)
            {
                if (inputPoller != null)
                {
                    upDownInput = inputPoller.leftControllerPrimary2DAxis.y;
                    forwardInput = inputPoller.rightControllerPrimary2DAxis.y;
                    turnInput = inputPoller.rightControllerPrimary2DAxis.x;
                }

                if (keyboard != null)
                {
                    if (keyboard.wKey.isPressed) upDownInput += 1f;
                    if (keyboard.sKey.isPressed) upDownInput -= 1f;
                    if (keyboard.aKey.isPressed) turnInput -= 1f;
                    if (keyboard.dKey.isPressed) turnInput += 1f;
                    if (keyboard.upArrowKey.isPressed) forwardInput += 1f;
                    if (keyboard.downArrowKey.isPressed) forwardInput -= 1f;
                }

                if (Gamepad.current != null)
                {
                    upDownInput += Gamepad.current.leftStick.ReadValue().y;
                    forwardInput += Gamepad.current.rightStick.ReadValue().y;
                    turnInput += Gamepad.current.rightStick.ReadValue().x;
                }

                forwardInput = Mathf.Clamp(forwardInput, -1f, 1f);
                upDownInput = Mathf.Clamp(upDownInput, -1f, 1f);
                turnInput = Mathf.Clamp(turnInput, -1f, 1f);

                if(upDownInput > 0f)
                {
                    _throttle += Time.deltaTime * 95f;
                }
                else if (upDownInput < 0f)
                {
                    _throttle -= Time.deltaTime * 95f;
                }
                _throttle = Mathf.Clamp(_throttle, 0f, 55f);
                if (turnInput > 0f || turnInput < 0f)
                {
                    _yaw = turnInput * 15f;
                }
                else
                {
                    _yaw = 0;
                }
                if (forwardInput > 0f || forwardInput < 0f)
                {
                    _pitch = forwardInput * 15f;
                }
                _pitch = Mathf.Clamp(_pitch, -7f, 7f);
            }
        }

        protected override Vector2 GetMovementInput(ControllerInputPoller inputPoller, Keyboard keyboard)
        {
            return Vector2.zero;
        }

        protected override void ApplyVehiclePhysics(Vector2 movementInput, bool primaryAction, bool secondaryAction)
        {
            if (rb == null) return;
            Vector3 upForce = transform.up * _throttle;
            rb.AddForce(upForce, ForceMode.Impulse);
            Vector3 pitchTorque = transform.right * _pitch * _responsiveness;
            rb.AddTorque(pitchTorque);
            Vector3 yawTorque = Vector3.up * _yaw * _responsiveness;
            rb.AddTorque(yawTorque);
            Vector3 currentUp = transform.up;
            Vector3 worldUp = Vector3.up;
            Vector3 rollCorrection = Vector3.Cross(currentUp, worldUp);
            rb.AddTorque(rollCorrection * _responsiveness * 0.2f);
            if (Mathf.Abs(forwardInput) < 0.01f)
            {
                Vector3 flatForward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
                float pitchAngle = Vector3.SignedAngle(flatForward, transform.forward, transform.right);
                Vector3 localAngularVelocity = transform.InverseTransformDirection(rb.angularVelocity);
                float pitchRate = localAngularVelocity.x;
                float pitchSpring = 0.5f;
                float pitchDamping = 1.5f; 
                float correctiveTorque = (-pitchAngle * pitchSpring) - (pitchRate * pitchDamping);
                rb.AddTorque(transform.right * correctiveTorque * _responsiveness * 0.5f, ForceMode.Force);
            }
            float maxTiltAngle = 45f;
            float tiltAngle = Vector3.Angle(transform.up, worldUp);
            if (tiltAngle > maxTiltAngle)
            {
                Vector3 tiltAxis = Vector3.Cross(transform.up, worldUp).normalized;
                float correctionStrength = Mathf.InverseLerp(maxTiltAngle, 90f, tiltAngle);
                float autoUprightTorque = correctionStrength * _responsiveness * 2.0f;
                rb.AddTorque(tiltAxis * autoUprightTorque, ForceMode.Force);
                rb.angularVelocity *= 0.95f;
            }
        }


        private static float Normalize180(float angle)
        {
            angle %= 360f;
            if (angle > 180f) angle -= 360f;
            return angle;
        }
        protected override void UpdateVehicleAudio()
        {
            float speed = rb != null ? rb.velocity.magnitude : 0f;
            float maxVolume = 0.4f;
            if(engineAudio != null)
            {
                engineAudio.volume = Mathf.Clamp(speed / 10f, 0f, maxVolume);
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
