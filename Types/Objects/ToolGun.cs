using GPhys.Types.Patches;
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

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

        private List<string> allSpawnableNames = new List<string>();
        private bool isCustomSpawnable = false;

        private void Start()
        {
            RefreshSpawnablesList();
        }

        private void RefreshSpawnablesList()
        {
            allSpawnableNames.Clear();

            if (Plugin.Instance?.allPrefabs != null)
            {
                foreach (var prefab in Plugin.Instance.allPrefabs)
                {
                    if (prefab != null)
                        allSpawnableNames.Add(prefab.name);
                }
            }

            if (Plugin.Instance?.customSpawnables != null)
            {
                foreach (var customSpawnable in Plugin.Instance.customSpawnables)
                {
                    allSpawnableNames.Add($"[Custom] {customSpawnable.Key}");
                }
            }
        }

        private string GetCurrentSpawnableName()
        {
            if (currentOTPrefabIndex < 0 || currentOTPrefabIndex >= allSpawnableNames.Count)
                return "Invalid Index";

            return allSpawnableNames[currentOTPrefabIndex];
        }

        private bool IsCurrentSpawnableCustom()
        {
            string spawnableName = GetCurrentSpawnableName();
            return spawnableName.StartsWith("[Custom]");
        }

        private string GetCustomSpawnableKey()
        {
            string spawnableName = GetCurrentSpawnableName();
            if (spawnableName.StartsWith("[Custom] "))
                return spawnableName.Substring(9);
            return null;
        }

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
                RefreshSpawnablesList();

                int spawnableCount = allSpawnableNames.Count;
                if (thumbstickY > 0)
                {
                    currentOTPrefabIndex++;
                    if (currentOTPrefabIndex >= spawnableCount)
                        currentOTPrefabIndex = 0;
                }
                else
                {
                    currentOTPrefabIndex--;
                    if (currentOTPrefabIndex < 0)
                        currentOTPrefabIndex = spawnableCount - 1;
                }
                thumbstickTimer = thumbstickDelay;
            }

            if (objectTypeText != null)
            {
                string spawnableName = GetCurrentSpawnableName();
                objectTypeText.text = spawnableName != "Invalid Index" ? spawnableName : $"Invalid index: {currentOTPrefabIndex}";
            }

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
                        Plugin.Instance.createdObjects.Remove(obj);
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
                Plugin.Instance.Cleanup(new GameObject[] { this.gameObject });
                spawnCooldownActive = true;
                spawnCooldownTimer = spawnCooldownTime;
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
                Vector3 point = hit.point + new Vector3(0, 0.6f, 0);

                if (IsCurrentSpawnableCustom())
                {
                    string customKey = GetCustomSpawnableKey();
                    if (!string.IsNullOrEmpty(customKey))
                    {
                        GameObject spawnedObj = Plugin.Instance.SpawnCustomObject(customKey, point, Quaternion.LookRotation(hit.normal));
                        if (spawnedObj != null)
                        {
                            PlaySpawnEffects();
                            return;
                        }
                        else
                        {
                            Debug.LogError($"Failed to spawn custom object: {customKey}");
                            return;
                        }
                    }
                }

                int builtInIndex = GetBuiltInPrefabIndex();
                if (builtInIndex >= 0 && builtInIndex < Plugin.Instance.allPrefabs.Count)
                {
                    GameObject prefab = Plugin.Instance.allPrefabs[builtInIndex];
                    if (prefab != null)
                    {
                        SpawnBuiltInPrefab(prefab, point, hit);
                        return;
                    }
                }

                Debug.LogError($"Unable to spawn object at index {currentOTPrefabIndex}");
            }
        }

        private int GetBuiltInPrefabIndex()
        {
            if (IsCurrentSpawnableCustom())
                return -1;

            int builtInCount = 0;
            for (int i = 0; i <= currentOTPrefabIndex && i < allSpawnableNames.Count; i++)
            {
                if (!allSpawnableNames[i].StartsWith("[Custom]"))
                {
                    if (i == currentOTPrefabIndex)
                        return builtInCount;
                    builtInCount++;
                }
            }
            return -1;
        }

        private void SpawnBuiltInPrefab(GameObject prefab, Vector3 point, RaycastHit hit)
        {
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
                case var _ when Plugin.Instance.HeadcrabSlowPrefab == prefab:
                    Plugin.Instance.SpawnHeadcrab(point, Quaternion.identity, HeadcrabType.Normal);
                    break;
                case var _ when Plugin.Instance.HeadcrabPoisionPrefab == prefab:
                    Plugin.Instance.SpawnHeadcrab(point, Quaternion.identity, HeadcrabType.Poison);
                    break;
                case var _ when Plugin.Instance.HeadcrabBabyPrefab == prefab:
                    Plugin.Instance.SpawnHeadcrab(point, Quaternion.identity, HeadcrabType.Baby);
                    break;
                case var _ when Plugin.Instance.HoundeyePrefab == prefab:
                    Plugin.Instance.SpawnHoundeye(point, Quaternion.identity);
                    break;
                case var _ when Plugin.Instance.StarvedHoundeyePrefab == prefab:
                    Plugin.Instance.SpawnHoundeye(point, Quaternion.identity, HoundeyeType.Starved);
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
                case var _ when Plugin.Instance.CumLauncherPrefab == prefab:
                    Plugin.Instance.SpawnRocketLauncher(point, Quaternion.identity, RocketType.Mortar);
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
                case var _ when Plugin.Instance.GunShipPrefab == prefab:
                    Plugin.Instance.SpawnGunship(point + new Vector3(0, 12, 0), Quaternion.identity);
                    break;
                case var _ when Plugin.Instance.StriderPrefab == prefab:
                    Plugin.Instance.SpawnStrider(point + new Vector3(0, 64, 0), Quaternion.identity);
                    break;
                case var _ when Plugin.Instance.GonarchPrefab == prefab:
                    Plugin.Instance.SpawnGonarch(point, Quaternion.identity);
                    break;
                case var _ when Plugin.Instance.JalopyPrefab == prefab:
                    Plugin.Instance.SpawnJalopy(point, Quaternion.identity);
                    break;
                case var _ when Plugin.Instance.NihilanthPrefab == prefab:
                    Plugin.Instance.SpawnNihilanth(point + new Vector3(0, 64, 0), Quaternion.identity);
                    break;
                case var _ when Plugin.Instance.ScientistPrefab == prefab:
                    Plugin.Instance.SpawnScientist(point, Quaternion.identity);
                    break;
                case var _ when Plugin.Instance.CityScannerPrefab == prefab:
                    Plugin.Instance.SpawnCityScanner(point + new Vector3(0, 2, 0), Quaternion.identity);
                    break;
                case var _ when Plugin.Instance.ManHackPrefab == prefab:
                    Plugin.Instance.SpawnManHack(point + new Vector3(0, 2, 0), Quaternion.identity);
                    break;
                case var _ when Plugin.Instance.AntlionPrefab == prefab:
                    Plugin.Instance.SpawnAntlion(point + new Vector3(0, 2, 0), Quaternion.identity);
                    break;
                case var _ when Plugin.Instance.AntlionGuardPrefab == prefab:
                    Plugin.Instance.SpawnAntlionGuard(point + new Vector3(0, 2, 0), Quaternion.identity);
                    break;
                case var _ when Plugin.Instance.BarneyCalhounPrefab == prefab:
                    Plugin.Instance.SpawnBarneyCalhoun(point, Quaternion.identity);
                    break;
                case var _ when Plugin.Instance.TurretPrefab == prefab:
                    Plugin.Instance.TrySpawnTurret(point);
                    break;
                case var _ when Plugin.Instance.MantaPrefab == prefab:
                    Plugin.Instance.SpawnManta(point + new Vector3(0, 20, 0), Quaternion.identity);
                    break;
                case var _ when Plugin.Instance.BoidPrefab == prefab:
                    Plugin.Instance.SpawnBoid(point + new Vector3(0, 3, 0), Quaternion.identity);
                    break;
                case var _ when Plugin.Instance.XenTreePrefab == prefab:
                    Plugin.Instance.TrySpawnXenTree(point);
                    break;
                case var _ when Plugin.Instance.GargauntuaPrefab == prefab:
                    Plugin.Instance.SpawnGargauntua(point + new Vector3(0, 0, 3), Quaternion.identity);
                    break;
                case var _ when Plugin.Instance.RollerMinePrefab == prefab:
                    Plugin.Instance.SpawnRollerMine(point, Quaternion.identity);
                    break;
                case var _ when Plugin.Instance.XenPlantLightPrefab == prefab:
                    Plugin.Instance.TrySpawnXenPlantLight(point);
                    break;
                case var _ when Plugin.Instance.XenSporePrefab == prefab:
                    Plugin.Instance.TrySpawnXenSpore(point, XenSpore.SporeSize.Large);
                    break;
                case var _ when Plugin.Instance.XenSporeMediumPrefab == prefab:
                    Plugin.Instance.TrySpawnXenSpore(point, XenSpore.SporeSize.Medium);
                    break;
                case var _ when Plugin.Instance.XenSporeSmallPrefab == prefab:
                    Plugin.Instance.TrySpawnXenSpore(point, XenSpore.SporeSize.Small);
                    break;
                case var _ when Plugin.Instance.VortigauntPrefab == prefab:
                    Plugin.Instance.SpawnVortigaunt(point, Quaternion.identity);
                    break;
                case var _ when Plugin.Instance.TauCannonPrefab == prefab:
                    Plugin.Instance.SpawnTauCannon(point, Quaternion.identity);
                    break;
                case var _ when Plugin.Instance.AlienGruntPrefab == prefab:
                    Plugin.Instance.SpawnAlienGrunt(point, Quaternion.identity);
                    break;
                case var _ when Plugin.Instance.AlienControllerprefab == prefab:
                    Plugin.Instance.SpawnAlienController(point, Quaternion.identity);
                    break;
                default:
                    Debug.LogError($"Prefab {prefab.name} is not registered in the spawn system.");
                    return;
            }

            PlaySpawnEffects();
        }

        private void PlaySpawnEffects()
        {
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
