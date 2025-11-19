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
            Teleporting,
            WieldTool,
            RopeTool,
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

        private static readonly string[] modeNames =
        {
            "Spawning",
            "Removing",
            "Clearing All",
            "Teleporting",
            "Wield Tool",
            "Rope Tool",
        };

        private List<string> allSpawnableNames = new List<string>();
        private bool isCustomSpawnable = false;

        private GameObject wieldStartObject = null;
        private List<ParentConnection> activeParentConnections = new List<ParentConnection>();

        private GameObject ropeStartObject = null;
        private List<RopeConnection> activeRopes = new List<RopeConnection>();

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

            var devHoldable = gameObject.GetComponent<GPhysHoldable>();
            bool inHand = devHoldable.InHand;
            bool inLeftHand = devHoldable.InLeftHand;
            var rb = gameObject.GetComponent<Rigidbody>();

            bool pcLeft = Keyboard.current.leftArrowKey.wasPressedThisFrame;
            bool pcRight = Keyboard.current.rightArrowKey.wasPressedThisFrame;
            bool pcEnter = Keyboard.current.enterKey.wasPressedThisFrame;
            bool pcO = Keyboard.current.oKey.wasPressedThisFrame;

            if (pcO && modeSwitchTimer <= 0f)
            {
                int modeCount = Enum.GetNames(typeof(ToolGunMode)).Length;
                currentMode = (ToolGunMode)(((int)currentMode + 1) % modeCount);
                modeSwitchTimer = modeSwitchDelay;
            }

            if (inHand || pcLeft || pcRight || pcEnter)
            {
                rb.isKinematic = true;
                float triggerValue = ControllerInputPoller.TriggerFloat(
                    inLeftHand ? UnityEngine.XR.XRNode.LeftHand : UnityEngine.XR.XRNode.RightHand
                );

                float thumbstickX = !Keyboard.current.bKey.wasPressedThisFrame
                    ? (
                        inLeftHand
                            ? (ControllerInputPoller.instance.leftControllerPrimaryButton ? 1f : 0f)
                            : (
                                ControllerInputPoller.instance.rightControllerPrimaryButton
                                    ? 1f
                                    : 0f
                            )
                    )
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
                        HandleSpawning(triggerValue, inLeftHand, pcLeft, pcRight, pcEnter);
                        break;

                    case ToolGunMode.Removing:
                        HandleRemoving(triggerValue, pcEnter);
                        break;

                    case ToolGunMode.ClearingAll:
                        HandleClearingAll(triggerValue, pcEnter);
                        break;

                    case ToolGunMode.Teleporting:
                        HandleTeleporting(triggerValue, pcEnter);
                        break;

                    case ToolGunMode.WieldTool:
                        HandleWielding(triggerValue, pcEnter);
                        break;

                    case ToolGunMode.RopeTool:
                        HandleRope(triggerValue, pcEnter);
                        break;
                }
            }
            else
            {
                rb.isKinematic = false;
                lineRenderer.enabled = false;
            }

            UpdateRopes();
            UpdateParentConnections();
        }

        private void HandleWielding(float triggerValue, bool pcEnter)
        {
            if (objectTypeText != null)
            {
                if (wieldStartObject != null)
                    objectTypeText.text =
                        $"Wield: Select child object (Parent: {wieldStartObject.name})";
                else
                    objectTypeText.text = "Wield: Select parent object";
            }

            if ((triggerValue > 0.7f && !spawnCooldownActive) || (pcEnter && !spawnCooldownActive))
            {
                Ray ray = new Ray(gunPoint.position, gunPoint.forward);
                if (Physics.Raycast(ray, out RaycastHit hit, maxDistance))
                {
                    var obj = hit.collider.gameObject;

                    if (Plugin.Instance.createdObjects.Contains(obj))
                    {
                        if (wieldStartObject == null)
                        {
                            wieldStartObject = obj;
                            if (spawnParticle != null)
                                spawnParticle.Play();
                        }
                        else if (obj != wieldStartObject)
                        {
                            CreateParentConnection(wieldStartObject, obj);
                            wieldStartObject = null;

                            if (spawnParticle != null)
                                spawnParticle.Play();
                            if (sfxSource != null)
                            {
                                sfxSource.clip = Plugin.Instance.SpawnSFX;
                                sfxSource.PlayOneShot(Plugin.Instance.SpawnSFX);
                            }
                        }
                    }
                }

                spawnCooldownActive = true;
                spawnCooldownTimer = spawnCooldownTime;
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

        private void HandleRope(float triggerValue, bool pcEnter)
        {
            if (objectTypeText != null)
            {
                if (ropeStartObject != null)
                    objectTypeText.text = $"Rope: Select end point (Start: {ropeStartObject.name})";
                else
                    objectTypeText.text = "Rope: Select start point";
            }

            if ((triggerValue > 0.7f && !spawnCooldownActive) || (pcEnter && !spawnCooldownActive))
            {
                Ray ray = new Ray(gunPoint.position, gunPoint.forward);
                if (Physics.Raycast(ray, out RaycastHit hit, maxDistance))
                {
                    var obj = hit.collider.gameObject;

                    if (Plugin.Instance.createdObjects.Contains(obj))
                    {
                        if (ropeStartObject == null)
                        {
                            ropeStartObject = obj;
                            if (spawnParticle != null)
                                spawnParticle.Play();
                        }
                        else if (obj != ropeStartObject)
                        {
                            CreateRope(ropeStartObject, obj);
                            ropeStartObject = null;

                            if (spawnParticle != null)
                                spawnParticle.Play();
                            if (sfxSource != null)
                            {
                                sfxSource.clip = Plugin.Instance.SpawnSFX;
                                sfxSource.PlayOneShot(Plugin.Instance.SpawnSFX);
                            }
                        }
                    }
                }

                spawnCooldownActive = true;
                spawnCooldownTimer = spawnCooldownTime;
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

        private void CreateParentConnection(GameObject parentObj, GameObject childObj)
        {
            GameObject connectionGO = new GameObject("ParentConnection");
            LineRenderer connectionLine = connectionGO.AddComponent<LineRenderer>();

            connectionLine.material = new Material(Shader.Find("Sprites/Default"));
            connectionLine.startColor = Color.yellow;
            connectionLine.endColor = Color.orange;
            connectionLine.startWidth = 0.05f;
            connectionLine.endWidth = 0.05f;
            connectionLine.positionCount = 2;
            connectionLine.useWorldSpace = true;

            Rigidbody parentRb = parentObj.GetComponent<Rigidbody>();
            if (parentRb == null) parentRb = parentObj.AddComponent<Rigidbody>();

            Rigidbody childRb = childObj.GetComponent<Rigidbody>();
            if (childRb == null) childRb = childObj.AddComponent<Rigidbody>();

            childObj.transform.SetParent(parentObj.transform);

            FixedJoint joint = childObj.AddComponent<FixedJoint>();
            joint.connectedBody = parentRb;
            joint.breakForce = Mathf.Infinity;
            joint.breakTorque = Mathf.Infinity;

            ParentConnection connection = connectionGO.AddComponent<ParentConnection>();
            connection.parentObject = parentObj;
            connection.childObject = childObj;
            connection.lineRenderer = connectionLine;

            activeParentConnections.Add(connection);
            Plugin.Instance.createdObjects.Add(connectionGO);
        }

        private void UpdateParentConnections()
        {
            for (int i = activeParentConnections.Count - 1; i >= 0; i--)
            {
                if (activeParentConnections[i] == null)
                {
                    activeParentConnections.RemoveAt(i);
                    continue;
                }

                var connection = activeParentConnections[i];
                if (connection.parentObject != null && connection.childObject != null)
                {
                    connection.lineRenderer.SetPosition(
                        0,
                        connection.parentObject.transform.position
                    );
                    connection.lineRenderer.SetPosition(
                        1,
                        connection.childObject.transform.position
                    );
                }
                else
                {
                    if (activeParentConnections[i] != null)
                        Destroy(activeParentConnections[i].gameObject);

                    activeParentConnections.RemoveAt(i);
                }
            }
        }

        private void CreateRope(GameObject startObj, GameObject endObj)
        {
            GameObject ropeGO = new GameObject("Rope");
            LineRenderer rope = ropeGO.AddComponent<LineRenderer>();

            rope.material = new Material(Shader.Find("Sprites/Default"));
            rope.startColor = Color.brown;
            rope.endColor = Color.brown;
            rope.startWidth = 0.1f;
            rope.endWidth = 0.1f;
            rope.positionCount = 2;
            rope.useWorldSpace = true;

            var startRb = startObj.GetComponent<Rigidbody>();
            var endRb = endObj.GetComponent<Rigidbody>();

            SpringJoint ropeJoint = null;
            if (startRb != null && endRb != null)
            {
                ropeJoint = startObj.AddComponent<SpringJoint>();
                ropeJoint.connectedBody = endRb;
                ropeJoint.autoConfigureConnectedAnchor = false;
                ropeJoint.connectedAnchor = Vector3.zero;

                float distance = Vector3.Distance(
                    startObj.transform.position,
                    endObj.transform.position
                );
                ropeJoint.minDistance = 0f;
                ropeJoint.maxDistance = distance;
                ropeJoint.spring = 1000f;
                ropeJoint.damper = 50f;
                ropeJoint.tolerance = 0.025f;
                ropeJoint.enableCollision = false;
            }

            RopeConnection connection = ropeGO.AddComponent<RopeConnection>();
            connection.startObject = startObj;
            connection.endObject = endObj;
            connection.lineRenderer = rope;
            connection.physicsJoint = ropeJoint;

            activeRopes.Add(connection);
            Plugin.Instance.createdObjects.Add(ropeGO);
        }

        private void UpdateRopes()
        {
            for (int i = activeRopes.Count - 1; i >= 0; i--)
            {
                if (activeRopes[i] == null)
                {
                    activeRopes.RemoveAt(i);
                    continue;
                }

                var connection = activeRopes[i];
                if (connection.startObject != null && connection.endObject != null)
                {
                    connection.lineRenderer.SetPosition(
                        0,
                        connection.startObject.transform.position
                    );
                    connection.lineRenderer.SetPosition(1, connection.endObject.transform.position);
                }
                else
                {
                    if (connection.physicsJoint != null)
                        Destroy(connection.physicsJoint);

                    if (activeRopes[i] != null)
                        Destroy(activeRopes[i].gameObject);

                    activeRopes.RemoveAt(i);
                }
            }
        }

        private void HandleSpawning(
            float triggerValue,
            bool inLeftHand,
            bool pcLeft,
            bool pcRight,
            bool pcEnter
        )
        {
            thumbstickTimer -= Time.deltaTime;
            float thumbstickY = !Keyboard.current.jKey.wasPressedThisFrame
                ? Plugin.GetJoystickAxis(inLeftHand).x
                : 1f;

            bool changed = false;
            if ((thumbstickY != 0 && thumbstickTimer <= 0f) || pcLeft || pcRight)
            {
                RefreshSpawnablesList();

                int spawnableCount = allSpawnableNames.Count;
                if ((thumbstickY > 0 && thumbstickTimer <= 0f) || pcRight)
                {
                    currentOTPrefabIndex++;
                    if (currentOTPrefabIndex >= spawnableCount)
                        currentOTPrefabIndex = 0;
                    changed = true;
                }
                else if ((thumbstickY < 0 && thumbstickTimer <= 0f) || pcLeft)
                {
                    currentOTPrefabIndex--;
                    if (currentOTPrefabIndex < 0)
                        currentOTPrefabIndex = spawnableCount - 1;
                    changed = true;
                }
                if (changed)
                    thumbstickTimer = thumbstickDelay;
            }

            if (objectTypeText != null)
            {
                string spawnableName = GetCurrentSpawnableName();
                objectTypeText.text =
                    spawnableName != "Invalid Index"
                        ? spawnableName
                        : $"Invalid index: {currentOTPrefabIndex}";
            }

            bool doSpawn =
                (triggerValue > 0.7f && !spawnCooldownActive) || (pcEnter && !spawnCooldownActive);
            if (doSpawn)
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

            if (
                (triggerValue > 0.4f && triggerValue < 0.7f && !spawnCooldownActive)
                || (!spawnCooldownActive && (pcLeft || pcRight))
            )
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

        private void HandleRemoving(float triggerValue, bool pcEnter)
        {
            if (objectTypeText != null)
                objectTypeText.text = "Remove: Aim and pull trigger";

            if ((triggerValue > 0.7f && !spawnCooldownActive) || (pcEnter && !spawnCooldownActive))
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

        private void HandleClearingAll(float triggerValue, bool pcEnter)
        {
            if (objectTypeText != null)
                objectTypeText.text = "Clear All: Pull trigger";

            if ((triggerValue > 0.7f && !spawnCooldownActive) || (pcEnter && !spawnCooldownActive))
            {
                Plugin.Instance.Cleanup(new GameObject[] { this.gameObject });
                spawnCooldownActive = true;
                spawnCooldownTimer = spawnCooldownTime;
            }
            lineRenderer.enabled = false;
        }

        private void HandleTeleporting(float triggerValue, bool pcEnter)
        {
            if (objectTypeText != null)
                objectTypeText.text = "Teleport: Aim and pull trigger";

            Ray ray = new Ray(gunPoint.position, gunPoint.forward);
            if (Physics.Raycast(ray, out RaycastHit hit, maxDistance))
            {
                lineRenderer.enabled = true;
                lineRenderer.SetPosition(0, gunPoint.position);
                lineRenderer.SetPosition(1, hit.point);

                if (
                    (triggerValue > 0.7f && !spawnCooldownActive)
                    || (pcEnter && !spawnCooldownActive)
                )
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

        private void TrySpawn()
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
                        GameObject spawnedObj = Plugin.Instance.SpawnCustomObject(
                            customKey,
                            point,
                            Quaternion.LookRotation(hit.normal)
                        );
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

        // todo: for the love of god please stop making different objects seperate functions please :3
        private void SpawnBuiltInPrefab(GameObject prefab, Vector3 point, RaycastHit hit)
        {
            switch (prefab)
            {
                case var _ when Plugin.Instance.PhysicPrefabs.Contains(prefab):
                    Plugin.Instance.SpawnPhysicObject(
                        prefab,
                        point,
                        Quaternion.LookRotation(hit.normal)
                    );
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
                    Plugin.Instance.SpawnRocketLauncher(
                        point,
                        Quaternion.identity,
                        RocketType.Mortar
                    );
                    break;

                case var _ when Plugin.Instance.BarnaclePrefab == prefab:
                    Vector3 origin = hit.point;
                    Vector3 direction = Vector3.up;
                    float maxDistance = 100f;
                    int layerMask = LayerMask.GetMask("Gorilla Object", "Default", "NoMirror");
                    if (
                        Physics.Raycast(
                            origin,
                            direction,
                            out RaycastHit hit2,
                            maxDistance,
                            layerMask
                        )
                    )
                    {
                        Plugin.Instance.SpawnBarnacle(
                            hit2.point,
                            Quaternion.identity,
                            BarnacleType.Default
                        );
                    }
                    else
                    {
                        Debug.LogWarning("No valid surface found above player to spawn Barnacle.");
                    }
                    break;

                case var _ when Plugin.Instance.GunShipPrefab == prefab:
                    Plugin.Instance.SpawnGunship(
                        point + new Vector3(0, 12, 0),
                        Quaternion.identity
                    );
                    break;

                case var _ when Plugin.Instance.StriderPrefab == prefab:
                    Plugin.Instance.SpawnStrider(
                        point + new Vector3(0, 64, 0),
                        Quaternion.identity
                    );
                    break;

                case var _ when Plugin.Instance.GonarchPrefab == prefab:
                    Plugin.Instance.SpawnGonarch(point, Quaternion.identity);
                    break;

                case var _ when Plugin.Instance.JalopyPrefab == prefab:
                    Plugin.Instance.SpawnJalopy(point, Quaternion.identity);
                    break;

                case var _ when Plugin.Instance.NihilanthPrefab == prefab:
                    Plugin.Instance.SpawnNihilanth(
                        point + new Vector3(0, 64, 0),
                        Quaternion.identity
                    );
                    break;

                case var _ when Plugin.Instance.ScientistPrefab == prefab:
                    Plugin.Instance.SpawnScientist(point, Quaternion.identity);
                    break;

                case var _ when Plugin.Instance.CityScannerPrefab == prefab:
                    Plugin.Instance.SpawnCityScanner(
                        point + new Vector3(0, 2, 0),
                        Quaternion.identity
                    );
                    break;

                case var _ when Plugin.Instance.ManHackPrefab == prefab:
                    Plugin.Instance.SpawnManHack(point + new Vector3(0, 2, 0), Quaternion.identity);
                    break;

                case var _ when Plugin.Instance.AntlionPrefab == prefab:
                    Plugin.Instance.SpawnAntlion(point + new Vector3(0, 2, 0), Quaternion.identity);
                    break;

                case var _ when Plugin.Instance.AntlionGuardPrefab == prefab:
                    Plugin.Instance.SpawnAntlionGuard(
                        point + new Vector3(0, 2, 0),
                        Quaternion.identity
                    );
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
                    Plugin.Instance.SpawnGargauntua(
                        point + new Vector3(0, 0, 3),
                        Quaternion.identity
                    );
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

                case var _ when Plugin.Instance.LongJumpModel == prefab:
                    Plugin.Instance.SpawnHEVLongJumpModule(point, Quaternion.identity);
                    break;

                case var _ when Plugin.Instance.ZombiePrefab == prefab:
                    Plugin.Instance.SpawnZombie(point, Quaternion.identity);
                    break;

                case var _ when Plugin.Instance.IchthyosaurPrefab == prefab:
                    Plugin.Instance.SpawnIchthyosaur(
                        point + new Vector3(0, 5, 0),
                        Quaternion.identity
                    );
                    break;

                case var _ when Plugin.Instance.LeechPrefab == prefab:
                    Plugin.Instance.SpawnLeech(point + new Vector3(0, 1, 0), Quaternion.identity);
                    break;

                case var _ when Plugin.Instance.ProtozoanPrefab == prefab:
                    Plugin.Instance.SpawnProtozoan(
                        point + new Vector3(0, 3, 0),
                        Quaternion.identity
                    );
                    break;

                case var _ when Plugin.Instance.ChumtoadPrefab == prefab:
                    Plugin.Instance.SpawnChumtoad(point, Quaternion.identity);
                    break;

                case var _ when Plugin.Instance.TentaclePrefab == prefab:
                    Plugin.Instance.SpawnTentacle(point, Quaternion.identity);
                    break;

                case var _ when Plugin.Instance.SnarkPrefab == prefab:
                    Plugin.Instance.SpawnSnark(
                        point + new Vector3(0, 1, 0),
                        Quaternion.identity,
                        null
                    );
                    break;

                case var _ when Plugin.Instance.SnarkNestPrefab == prefab:
                    Plugin.Instance.SpawnSnarkNest(point, Quaternion.identity);
                    break;

                case var _ when Plugin.Instance.BugPrefab == prefab:
                    Plugin.Instance.SpawnBug(point + new Vector3(0, 2, 0), Quaternion.identity);
                    break;

                case var _ when Plugin.Instance.HairPrefab == prefab:
                    Plugin.Instance.SpawnHair(point, Quaternion.identity);
                    break;
                case var _ when Plugin.Instance.BatteryPrefab == prefab:
                    Plugin.Instance.SpawnBattery(point, Quaternion.identity);
                    break;

                case var _ when Plugin.Instance.humanGruntPrefab == prefab:
                    Plugin.Instance.SpawnHumanGrunt(point, Quaternion.identity);
                    break;
                case var _ when Plugin.Instance.KnockbackHoundeyePrefab == prefab:
                    Plugin.Instance.SpawnHoundeye(point, Quaternion.identity, HoundeyeType.Knockback);
                    break;

                    case var _ when Plugin.Instance.HotDogHoundeyePrefab == prefab:
                    Plugin.Instance.SpawnHoundeye(point, Quaternion.identity, HoundeyeType.Suicidal);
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

    public class RopeConnection : MonoBehaviour
    {
        public GameObject startObject;
        public GameObject endObject;
        public LineRenderer lineRenderer;
        public SpringJoint physicsJoint;
    }

    public class ParentConnection : MonoBehaviour
    {
        public GameObject parentObject;
        public GameObject childObject;
        public LineRenderer lineRenderer;
    }
}