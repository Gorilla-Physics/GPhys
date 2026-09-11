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
            RerouteSoundTool,
			SpawnMicrophone,
            BalloonTool,
            ThrusterTool,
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

        private bool wasTriggerPressed = false;
        private bool wasEnterPressed = false;

        public ToolGunMode currentMode = ToolGunMode.Spawning;

        private static readonly string[] modeNames =
        {
            "Spawning",
            "Removing",
            "Clearing All",
            "Teleporting",
            "Wield Tool",
            "Rope Tool",
			"Reroute Sound Tool",
			"Spawn Microphone",
		};

		private List<string> allSpawnableNames = new List<string>();
		private bool isCustomSpawnable = false;

		private GameObject wieldStartObject = null;
		private List<ParentConnection> activeParentConnections = new List<ParentConnection>();

		private GameObject ropeStartObject = null;
		//private List<RopeConnection> activeRopes = new List<RopeConnection>();

		private GameObject soundSourceObject = null;
		private List<SoundRerouteConnection> activeSoundReroutes = new List<SoundRerouteConnection>();

        private int terrainIdCounter = 1000;
        private int selectedTerrainId = -1;
        private bool isPlacingTerrain = false;
        private Vector3 terrainPreviewPosition;
        private GameObject terrainPreviewObject;

        private Vector3? terrainFirstPoint = null;
        private Vector3? terrainSecondPoint = null;
        private GameObject terrainBoxPreview = null;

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
                        allSpawnableNames.Add(prefab.Info.NickName);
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
            bool inHand = devHoldable.isHeld && devHoldable.isMine;
            bool inLeftHand = false;
           // var rb = gameObject.GetComponent<Rigidbody>();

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
                //rb.isKinematic = true;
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

					case ToolGunMode.RerouteSoundTool:
						HandleSoundReroute(triggerValue, pcEnter);
						break;

					case ToolGunMode.SpawnMicrophone:
						HandleSpawnMicrophone(triggerValue, pcEnter);
						break;

                    case ToolGunMode.BalloonTool:
                        HandleSpawnBalloon(triggerValue, pcEnter);
                        break;

                    case ToolGunMode.ThrusterTool:
                        HandleSpawnThruster(triggerValue, pcEnter);
                        break;

                        //case ToolGunMode.TerrainTool:
                        // HandleTerrainTool();
                        //   break;
                }
			}
			else
            {
                //rb.isKinematic = false;
                lineRenderer.enabled = false;
            }

           /* if (currentMode != ToolGunMode.TerrainTool && terrainPreviewObject != null)
            {
                Destroy(terrainPreviewObject);
                terrainPreviewObject = null;
            }*/

            //UpdateRopes();
            UpdateParentConnections();
			UpdateSoundReroutes();
		}

        public void HandleSpawnThruster(float triggerValue, bool pcEnter)
        {
            if (objectTypeText != null)
                objectTypeText.text = "Spawn Thruster: Aim and pull trigger";
            if ((triggerValue > 0.7f && !spawnCooldownActive) || (pcEnter && !spawnCooldownActive))
            {
                Ray ray = new Ray(gunPoint.position, gunPoint.forward);
                if (Physics.Raycast(ray, out RaycastHit hit, maxDistance))
                {
                    Thruster t = GameObject.Instantiate(PrecacheAsset<GameObject>("Thruster_P")).AddComponent<Thruster>();
                    t.transform.GetChild(0).localRotation = Quaternion.identity;
                    t.transform.position = hit.point;
                    t.transform.SetParent(hit.collider.transform, true);
                    t.transform.rotation = Quaternion.LookRotation(hit.normal);
                    t.rootRigidbody = hit.collider.attachedRigidbody;
                    t.thrusterAudioSource = t.GetComponent<AudioSource>();
                    t.thrusterAudioSource.Play();
                    Plugin.Instance.createdObjects.Add(t.gameObject);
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

        public void HandleSpawnBalloon(float triggerValue, bool pcEnter)
        {
            if (objectTypeText != null)
                objectTypeText.text = "Spawn Balloon: Aim and pull trigger";
            if ((triggerValue > 0.7f && !spawnCooldownActive) || (pcEnter && !spawnCooldownActive))
            {
                Ray ray = new Ray(gunPoint.position, gunPoint.forward);
                if (Physics.Raycast(ray, out RaycastHit hit, maxDistance))
                {
                    if (Plugin.Instance.createdObjects.Contains(hit.collider.transform.root.gameObject))
                    {
                        Plugin.Instance.SpawnBalloon(hit.point + new Vector3(0, 2, 0), Quaternion.identity, hit.collider.transform);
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

        private void HandleSpawnMicrophone(float triggerValue, bool pcEnter)
		{
			if (objectTypeText != null)
				objectTypeText.text = "Spawn Microphone: Aim and pull trigger";

			if ((triggerValue > 0.7f && !spawnCooldownActive) || (pcEnter && !spawnCooldownActive))
			{
				Ray ray = new Ray(gunPoint.position, gunPoint.forward);
				if (Physics.Raycast(ray, out RaycastHit hit, maxDistance))
				{
					CreateNewMicrophone(hit.point + Vector3.up * 0.5f);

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
		private GameObject CreateNewMicrophone(Vector3 position)
		{
			GameObject microphoneGO = new GameObject("Microphone");
			microphoneGO.transform.position = position;

			Microphone microphone = microphoneGO.AddComponent<Microphone>();

			microphone.SetSensitivity(1.0f);

			Plugin.Instance.createdObjects.Add(microphoneGO);

			return microphoneGO;
		}
        private void HandleTerrainTool()
        {
            // UI
            if (objectTypeText != null)
            {
                if (selectedTerrainId == -1)
                {
                    if (terrainFirstPoint == null)
                        objectTypeText.text = "Terrain Tool: Aim and pull trigger to set first corner";
                    else
                        objectTypeText.text = "Terrain Tool: Aim and pull trigger to set opposite corner";
                }
                else
                {
                    var mgr = GPhys.Types.Terrain.TerrainManager.Instance;
                    objectTypeText.text = $"Terrain Tool: Editing {selectedTerrainId} | Mode: {mgr.GetEditMode()} | Size: {mgr.GetBrushSize():0.0} | Strength: {mgr.GetBrushStrength():0.0}";
                }
            }

            Ray ray = new Ray(gunPoint.position, gunPoint.forward);
            if (Physics.Raycast(ray, out RaycastHit hit, maxDistance))
            {
                lineRenderer.enabled = true;
                lineRenderer.SetPosition(0, gunPoint.position);
                lineRenderer.SetPosition(1, hit.point);

                // Two-point selection logic
                bool trigger = ControllerInputPoller.TriggerFloat(UnityEngine.XR.XRNode.RightHand) > 0.7f;
                bool pcEnter = Keyboard.current.enterKey.wasPressedThisFrame;

                if (selectedTerrainId == -1)
                {
                    // Show preview box if first point is set
                    if (terrainFirstPoint != null)
                    {
                        Vector3 p1 = terrainFirstPoint.Value;
                        Vector3 p2 = hit.point;
                        Vector3 center = (p1 + p2) * 0.5f;
                        Vector3 size = new Vector3(Mathf.Abs(p2.x - p1.x), 0.2f, Mathf.Abs(p2.z - p1.z));

                        if (terrainBoxPreview == null)
                        {
                            terrainBoxPreview = GameObject.CreatePrimitive(PrimitiveType.Cube);
                            Destroy(terrainBoxPreview.GetComponent<Collider>());
                            var mr = terrainBoxPreview.GetComponent<MeshRenderer>();
                            mr.material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                            mr.material.color = new Color(0f, 1f, 0f, 0.3f);
                        }
                        terrainBoxPreview.transform.position = center;
                        terrainBoxPreview.transform.localScale = size + Vector3.up * 0.2f;
                    }
                    else
                    {
                        if (terrainBoxPreview != null)
                        {
                            Destroy(terrainBoxPreview);
                            terrainBoxPreview = null;
                        }
                    }

                    if ((trigger || pcEnter) && !spawnCooldownActive)
                    {
                        if (terrainFirstPoint == null)
                        {
                            // Set first point
                            terrainFirstPoint = hit.point;
                        }
                        else
                        {
                            // Set second point and create terrain
                            terrainSecondPoint = hit.point;
                            CreateTerrainFromPoints(terrainFirstPoint.Value, terrainSecondPoint.Value);
                            terrainFirstPoint = null;
                            terrainSecondPoint = null;
                            if (terrainBoxPreview != null)
                            {
                                Destroy(terrainBoxPreview);
                                terrainBoxPreview = null;
                            }
                        }
                        spawnCooldownActive = true;
                        spawnCooldownTimer = spawnCooldownTime;
                    }
                }
            }
            else
            {
                lineRenderer.enabled = false;
                if (terrainBoxPreview != null)
                {
                    Destroy(terrainBoxPreview);
                    terrainBoxPreview = null;
                }
            }

            // Editing logic
            if (selectedTerrainId != -1)
            {
                if (Keyboard.current.backspaceKey.wasPressedThisFrame)
                {
                    selectedTerrainId = -1;
                }
            }
        }
        private void CreateTerrainFromPoints(Vector3 p1, Vector3 p2)
        {
            float widthWorld = Mathf.Abs(p2.x - p1.x);
            float heightWorld = Mathf.Abs(p2.z - p1.z);

            int gridResolution = 20;

            int width = gridResolution;
            int height = gridResolution;

            int terrainId = terrainIdCounter++;
            var terrainData = GPhys.Types.Terrain.TerrainManager.Instance.CreateTerrain(terrainId, $"Terrain_{terrainId}", width, height);

            Vector3 min = new Vector3(Mathf.Min(p1.x, p2.x), Mathf.Min(p1.y, p2.y), Mathf.Min(p1.z, p2.z));
            Vector3 max = new Vector3(Mathf.Max(p1.x, p2.x), Mathf.Max(p1.y, p2.y), Mathf.Max(p1.z, p2.z));

            for (int z = 0; z <= height; z++)
            {
                for (int x = 0; x <= width; x++)
                {
                    float tX = (float)x / width;
                    float tZ = (float)z / height;
                    float worldX = Mathf.Lerp(min.x, max.x, tX);
                    float worldZ = Mathf.Lerp(min.z, max.z, tZ);
                    int idx = z * (width + 1) + x;
                    if (idx < terrainData.vertices.Count)
                    {
                        var vert = terrainData.vertices[idx];
                        vert.x = worldX;
                        vert.z = worldZ;
                        vert.y = min.y;
                    }
                }
            }
            terrainData.GenerateUVs();

            GPhys.Types.Terrain.TerrainManager.Instance.SpawnTerrain(terrainId, Vector3.zero);
            selectedTerrainId = terrainId;
            PlaySpawnEffects();
        }

        private void HandleSoundReroute(float triggerValue, bool pcEnter)
		{
			if (objectTypeText != null)
			{
				if (soundSourceObject != null)
					objectTypeText.text = $"Sound Reroute: Select speaker (Source: {soundSourceObject.name})";
				else
					objectTypeText.text = "Sound Reroute: Select microphone source (or create one)";
			}

			if ((triggerValue > 0.7f && !spawnCooldownActive) || (pcEnter && !spawnCooldownActive))
			{
				Ray ray = new Ray(gunPoint.position, gunPoint.forward);
				if (Physics.Raycast(ray, out RaycastHit hit, maxDistance))
				{
					var obj = hit.collider.gameObject;

					if (Plugin.Instance.createdObjects.Contains(obj))
					{
						if (soundSourceObject == null)
						{
							var microphone = obj.GetComponent<Microphone>();
							if (microphone == null)
							{
								microphone = obj.AddComponent<Microphone>();
                                microphone.SetMaxRange(20f);
							}

							soundSourceObject = obj;
							if (spawnParticle != null)
								spawnParticle.Play();
						}
						else if (obj != soundSourceObject)
						{
							CreateSoundRerouteConnection(soundSourceObject, obj);
							soundSourceObject = null;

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


		private void CreateSoundRerouteConnection(GameObject microphoneObj, GameObject speakerObj)
		{
			GameObject connectionGO = new GameObject("SoundRerouteConnection");
			LineRenderer connectionLine = connectionGO.AddComponent<LineRenderer>();

			connectionLine.material = new Material(Shader.Find("Sprites/Default"));
			connectionLine.startColor = Color.cyan;
			connectionLine.endColor = Color.blue;
			connectionLine.startWidth = 0.03f;
			connectionLine.endWidth = 0.03f;
			connectionLine.positionCount = 2;
			connectionLine.useWorldSpace = true;

			var microphone = microphoneObj.GetComponent<Microphone>();
			if (microphone != null)
			{
				microphone.SetSpeaker(speakerObj);
			}

			SoundRerouteConnection connection = connectionGO.AddComponent<SoundRerouteConnection>();
			connection.microphoneObject = microphoneObj;
			connection.speakerObject = speakerObj;
			connection.lineRenderer = connectionLine;

			activeSoundReroutes.Add(connection);
			Plugin.Instance.createdObjects.Add(connectionGO);
		}

		private void UpdateSoundReroutes()
		{
			for (int i = activeSoundReroutes.Count - 1; i >= 0; i--)
			{
				if (activeSoundReroutes[i] == null)
				{
					activeSoundReroutes.RemoveAt(i);
					continue;
				}

				var connection = activeSoundReroutes[i];
				if (connection.microphoneObject != null && connection.speakerObject != null)
				{
					connection.lineRenderer.SetPosition(0, connection.microphoneObject.transform.position);
					connection.lineRenderer.SetPosition(1, connection.speakerObject.transform.position);
				}
				else
				{
					if (activeSoundReroutes[i] != null)
						Destroy(activeSoundReroutes[i].gameObject);

					activeSoundReroutes.RemoveAt(i);
				}
			}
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

                    if (Plugin.Instance.createdObjects.Contains(obj.transform.root.gameObject))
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

                    if (Plugin.Instance.createdObjects.Contains(obj.transform.root.gameObject))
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
            ropeGO.transform.position = startObj != null ? startObj.transform.position : Vector3.zero;

            Rope rope = ropeGO.AddComponent<Rope>();
            rope.StartPoint = startObj != null ? startObj.transform : null;
            rope.EndPoint = endObj != null ? endObj.transform : null;
            rope.EndDetached = (endObj == null);

            rope.Segments = 24;        
            rope.Slack = 0.35f;         
            rope.SolverIterations = 3;   
            rope.Energy = 0.98f;      
            rope.GravityScale = 1.0f;
            rope.SimulateRope = true;

            rope.LockStartPoint = true;
            rope.LockEndPoint = endObj != null;
            rope.LockStartDirection = false;
            rope.LockEndDirection = false;

            rope.RopeMaterial = PrecacheAsset<Material>("RopeMat");
            rope.Width = 0.03f;
            rope.TextureScale = 4.0f;    
            rope.ScrollSpeed = 0f;
            rope.TileTextureByLength = true;

            rope.Collide = false;
            rope.EnableWindForces = true;
            rope.Wind = Vector3.zero;

            this.DelayedActionFrames(2, () => { rope._ropeLength = Vector3.Distance(
                startObj != null ? startObj.transform.position : Vector3.zero,
                endObj != null ? endObj.transform.position : Vector3.zero);
            });

            // then create a spring joint to connect the two objects
            if (startObj != null && endObj != null)
            {
                SpringJoint joint = startObj.AddComponent<SpringJoint>();
                joint.connectedBody = endObj.GetComponent<Rigidbody>();
                joint.autoConfigureConnectedAnchor = false;
                joint.anchor = Vector3.zero;
                joint.connectedAnchor = Vector3.zero;
                joint.spring = 100f;
                joint.damper = 5f;
                joint.minDistance = 0f;
                joint.maxDistance = Vector3.Distance(startObj.transform.position, endObj.transform.position);
            }

            Plugin.Instance.createdObjects.Add(ropeGO);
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

            bool triggerPressed = triggerValue > 0.7f;
            bool triggerJustPressed = triggerPressed && !wasTriggerPressed;
            bool enterJustPressed = pcEnter && !wasEnterPressed;

            bool doSpawn = (triggerJustPressed || enterJustPressed) && !spawnCooldownActive;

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

            wasTriggerPressed = triggerPressed;
            wasEnterPressed = pcEnter;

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
                    GPhys.Plugin.GPhysObject prefab = Plugin.Instance.allPrefabs[builtInIndex];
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
        private void SpawnBuiltInPrefab(Plugin.GPhysObject prefab, Vector3 point, RaycastHit hit)
        {
            if (prefab.RaycastedSpawnAction != null)
            {
                prefab.RaycastedSpawnAction(point);
                PlaySpawnEffects();
                return;
            }
            prefab.SpawnAction(point, Quaternion.identity);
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

	public class SoundRerouteConnection : MonoBehaviour
	{
		public GameObject microphoneObject;
		public GameObject speakerObject;
		public LineRenderer lineRenderer;
	}
}
