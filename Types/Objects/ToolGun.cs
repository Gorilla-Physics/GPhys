using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using Valve.VR;
using TMPro;
using UnityEngine.InputSystem;
using GPhys.Types.Patches;

namespace GPhys.Types.Objects
{
    public class ToolGun : MonoBehaviour
    {
        public enum ToolGunMode
        {
            Spawning,
            Removing,
            ClearingAll,
            Teleporting
        }

        public Transform gunPoint;
        public ParticleSystem spawnParticle;
        public AudioSource sfxSource;
        public int currentOTPrefabIndex = 0;

        public LineRenderer lineRenderer;
        public float maxDistance = 100f;

        private bool hasPlayedOpenSound = false;
        private bool hasPlayedCloseSound = false;

        private bool spawnCooldownActive = false;
        private float spawnCooldownTime = 0.15f;
        private float spawnCooldownTimer = 0f;

        private float thumbstickDelay = 0.3f;
        private float thumbstickTimer = 0f;

        private float modeSwitchDelay = 0.4f;
        private float modeSwitchTimer = 0f;

        public TextMeshProUGUI objectTypeText;
        public TextMeshProUGUI modeText;

        public ToolGunMode currentMode = ToolGunMode.Spawning;
        private static readonly string[] modeNames = { "Spawning", "Removing", "Clearing All", "Teleporting" };

        public void Update()
        {
            if (spawnCooldownActive)
            {
                spawnCooldownTimer -= Time.deltaTime;
                if (spawnCooldownTimer <= 0f)
                {
                    spawnCooldownActive = false;
                }
            }

            modeSwitchTimer -= Time.deltaTime;

            var devHoldable = gameObject.GetComponent<DevHoldable>();
            bool inHand = devHoldable.InHand;
            bool inLeftHand = devHoldable.InLeftHand;
            var rb = gameObject.GetComponent<Rigidbody>();

            if (inHand)
            {
                rb.isKinematic = true;
                float triggerValue = ControllerInputPoller.TriggerFloat(inLeftHand ? UnityEngine.XR.XRNode.LeftHand : UnityEngine.XR.XRNode.RightHand);

                float thumbstickX = !Keyboard.current.bKey.wasPressedThisFrame
                    ? (inLeftHand
                        ? (ControllerInputPoller.instance.leftControllerPrimaryButton ? 1f : 0f)
                        : (ControllerInputPoller.instance.rightControllerPrimaryButton ? 1f : 0f))
                    : 0f;

                if (Mathf.Abs(thumbstickX) > 0.5f && modeSwitchTimer <= 0f)
                {
                    int modeCount = Enum.GetNames(typeof(ToolGunMode)).Length;
                    if (thumbstickX > 0)
                    {
                        currentMode = (ToolGunMode)(((int)currentMode + 1) % modeCount);
                    }
                    else
                    {
                        currentMode = (ToolGunMode)(((int)currentMode - 1 + modeCount) % modeCount);
                    }
                    modeSwitchTimer = modeSwitchDelay;
                }

                if (modeText != null)
                    modeText.text = $"Mode: {modeNames[(int)currentMode]}";

                switch (currentMode)
                {
                    case ToolGunMode.Spawning:
                        HandleSpawning(triggerValue, inLeftHand);
                        break;
                    case ToolGunMode.Removing:
                        HandleRemoving(triggerValue);
                        break;
                    case ToolGunMode.ClearingAll:
                        HandleClearingAll(triggerValue);
                        break;
                    case ToolGunMode.Teleporting:
                        HandleTeleporting(triggerValue);
                        break;
                }
            }
            else
            {
                rb.isKinematic = false;
                lineRenderer.enabled = false;
            }
        }

        void HandleSpawning(float triggerValue, bool inLeftHand)
        {
            thumbstickTimer -= Time.deltaTime;
            float thumbstickY = !Keyboard.current.jKey.wasPressedThisFrame
                ? Plugin.GetJoystickAxis(inLeftHand).x
                : 1f;

            if (thumbstickY != 0 && thumbstickTimer <= 0f)
            {
                int prefabCount = Plugin.Instance.allPrefabs.Count;
                if (thumbstickY > 0)
                {
                    currentOTPrefabIndex++;
                    if (currentOTPrefabIndex >= prefabCount)
                        currentOTPrefabIndex = 0;
                }
                else
                {
                    currentOTPrefabIndex--;
                    if (currentOTPrefabIndex < 0)
                        currentOTPrefabIndex = prefabCount - 1;
                }
                thumbstickTimer = thumbstickDelay;
            }

            var prefab = Plugin.Instance.GetPrefab(currentOTPrefabIndex);
            if (objectTypeText != null)
                objectTypeText.text = prefab != null ? prefab.name : $"Invalid prefab: {currentOTPrefabIndex}";

            if (triggerValue > 0.7f && !spawnCooldownActive)
            {
                if (!hasPlayedOpenSound)
                {
                    hasPlayedOpenSound = true;
                    hasPlayedCloseSound = false;
                }
                TrySpawn();
            }
            else if (triggerValue < 0.4f)
            {
                if (!hasPlayedCloseSound)
                {
                    hasPlayedOpenSound = false;
                    hasPlayedCloseSound = true;
                }
            }

            if (triggerValue > 0.4f && triggerValue < 0.7f && !spawnCooldownActive)
            {
                Ray ray = new Ray(gunPoint.position, gunPoint.forward);
                if (Physics.Raycast(ray, out RaycastHit hit, maxDistance))
                {
                    lineRenderer.enabled = true;
                    lineRenderer.SetPosition(0, gunPoint.position);
                    lineRenderer.SetPosition(1, hit.point);
                }
                else
                {
                    lineRenderer.enabled = false;
                }
            }
            else
            {
                lineRenderer.enabled = false;
            }
        }

        void HandleRemoving(float triggerValue)
        {
            if (objectTypeText != null)
                objectTypeText.text = "Remove: Aim and pull trigger";

            if (triggerValue > 0.7f && !spawnCooldownActive)
            {
                Ray ray = new Ray(gunPoint.position, gunPoint.forward);
                if (Physics.Raycast(ray, out RaycastHit hit, maxDistance))
                {
                    var obj = hit.collider.gameObject;
                    if (obj != null && Plugin.Instance.createdObjects.Contains(obj))
                    {
                        Destroy(obj);
                        if (spawnParticle != null)
                            spawnParticle.Play();
                        if (sfxSource != null)
                        {
                            sfxSource.clip = Plugin.Instance.SpawnSFX;
                            sfxSource.PlayOneShot(Plugin.Instance.SpawnSFX);
                        }
                        spawnCooldownActive = true;
                        spawnCooldownTimer = spawnCooldownTime;
                    }
                }
            }

            Ray rayLine = new Ray(gunPoint.position, gunPoint.forward);
            if (Physics.Raycast(rayLine, out RaycastHit hitLine, maxDistance))
            {
                lineRenderer.enabled = true;
                lineRenderer.SetPosition(0, gunPoint.position);
                lineRenderer.SetPosition(1, hitLine.point);
            }
            else
            {
                lineRenderer.enabled = false;
            }
        }

        void HandleClearingAll(float triggerValue)
        {
            if (objectTypeText != null)
                objectTypeText.text = "Clear All: Pull trigger";

            if (triggerValue > 0.7f && !spawnCooldownActive)
            {
                Plugin.Instance.createdObjects.ForEach(GameObject.Destroy);
            }
            lineRenderer.enabled = false;
        }

        void HandleTeleporting(float triggerValue)
        {
            if (objectTypeText != null)
                objectTypeText.text = "Teleport: Aim and pull trigger";

            Ray ray = new Ray(gunPoint.position, gunPoint.forward);
            if (Physics.Raycast(ray, out RaycastHit hit, maxDistance))
            {
                lineRenderer.enabled = true;
                lineRenderer.SetPosition(0, gunPoint.position);
                lineRenderer.SetPosition(1, hit.point);

                if (triggerValue > 0.7f && !spawnCooldownActive)
                {
                    TeleportPatch.TeleportGTPlayer(hit.point + new Vector3(0, 0.4f, 0), true);
                    if (spawnParticle != null)
                        spawnParticle.Play();
                    if (sfxSource != null)
                    {
                        sfxSource.clip = Plugin.Instance.SpawnSFX;
                        sfxSource.PlayOneShot(Plugin.Instance.SpawnSFX);
                    }
                    spawnCooldownActive = true;
                    spawnCooldownTimer = spawnCooldownTime;
                }
            }
            else
            {
                lineRenderer.enabled = false;
            }
        }

        void TrySpawn()
        {
            if (spawnCooldownActive)
                return;

            Ray ray = new Ray(gunPoint.position, gunPoint.forward);
            if (Physics.Raycast(ray, out RaycastHit hit, maxDistance))
            {
                GameObject prefab = Plugin.Instance.GetPrefab(currentOTPrefabIndex);
                if (prefab != null)
                {
                    Vector3 point = hit.point + new Vector3(0, 0.6f, 0);
                    switch (prefab)
                    {
                        case var _ when Plugin.Instance.PhysicPrefabs.Contains(prefab):
                            Plugin.Instance.SpawnPhysicObject(prefab, point, Quaternion.LookRotation(hit.normal));
                            break;
                        case var _ when Plugin.Instance.PhysGunPrefab == prefab:
                            Plugin.Instance.SpawnPhysGun(point, Quaternion.LookRotation(hit.normal));
                            break;
                        case var _ when Plugin.Instance.BombPrefab == prefab:
                            Plugin.Instance.SpawnBomb(point, Quaternion.LookRotation(hit.normal));
                            break;
                        case var _ when Plugin.Instance.HeadcrabPrefab == prefab:
                            Plugin.Instance.SpawnHeadcrab(point, Quaternion.identity);
                            break;
                        case var _ when Plugin.Instance.HoundeyePrefab == prefab:
                            Plugin.Instance.SpawnHoundeye(point, Quaternion.identity);
                            break;
                        case var _ when Plugin.Instance.BullsquidPrefab == prefab:
                            Plugin.Instance.SpawnBullSquid(point, Quaternion.identity);
                            break;
                        case var _ when Plugin.Instance.AirboatPrefab == prefab:
                            Plugin.Instance.SpawnAirboat(point, Quaternion.identity);
                            break;
                        case var _ when Plugin.Instance.petRockPrefab == prefab:
                            Plugin.Instance.SpawnPetRock(point, Quaternion.identity);
                            break;
                        case var _ when Plugin.Instance.ScoutCarPrefab == prefab:
                            Plugin.Instance.SpawnScoutCar(point, Quaternion.identity);
                            break;
                        case var _ when Plugin.Instance.PistolPrefab == prefab:
                            Plugin.Instance.SpawnPistol(point, Quaternion.identity);
                            break;
                        case var _ when Plugin.Instance.SCP173Prefab == prefab:
                            Plugin.Instance.SpawnSCP173(point, Quaternion.identity);
                            break;
                        case var _ when Plugin.Instance.SCP096Prefab == prefab:
                            Plugin.Instance.SpawnSCP096(point, Quaternion.identity);
                            break;
                        case var _ when Plugin.Instance.MagnetPrefab == prefab:
                            Plugin.Instance.SpawnMagnet(point + new Vector3(0, 9, 0), Quaternion.identity);
                            break;
                        case var _ when Plugin.Instance.StasisCannonPrefab == prefab:
                            Plugin.Instance.SpawnStasisCannon(point, Quaternion.identity);
                            break;
                        case var _ when Plugin.Instance.RocketLauncherPrefab == prefab:
                            Plugin.Instance.SpawnRocketLauncher(point, Quaternion.identity);
                            break;
                        case var _ when Plugin.Instance.BarnaclePrefab == prefab:
                            Vector3 origin = hit.point;
                            Vector3 direction = Vector3.up;
                            float maxDistance = 100f;
                            int layerMask = LayerMask.GetMask("Gorilla Object", "Default", "NoMirror");
                            if (Physics.Raycast(origin, direction, out RaycastHit hit2, maxDistance, layerMask))
                            {
                                Plugin.Instance.SpawnBarnacle(hit2.point, Quaternion.identity, BarnacleType.Default);
                            }
                            else
                            {
                                Debug.LogWarning("No valid surface found above player to spawn Barnacle.");
                            }
                            break;
                        default:
                            Debug.LogError($"Prefab {prefab.name} is not registered in either PhysicPrefabs or NonPhysicPrefabs.");
                            return;
                    }
                    if (spawnParticle != null)
                        spawnParticle.Play();
                    if (sfxSource != null)
                    {
                        sfxSource.clip = Plugin.Instance.SpawnSFX;
                        sfxSource.PlayOneShot(Plugin.Instance.SpawnSFX);
                    }
                    spawnCooldownActive = true;
                    spawnCooldownTimer = spawnCooldownTime;
                }
            }
        }
    }
}