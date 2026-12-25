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
    public partial class ToolGun : MonoBehaviour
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
            Grapple,
            Possession,
        }

        internal static AudioClip SpawnSFX => GSounds.Get("airboat_gun_lastshot2");

        public Transform gunPoint;
        public ParticleSystem spawnParticle;
        public AudioSource sfxSource;
        public int currentOTPrefabIndex = 0;

        public LineRenderer lineRenderer;
        public float maxDistance = 100f;

        private bool spawnCooldownActive = false;
        private float spawnCooldownTime = 0.15f;
        private float spawnCooldownTimer = 0f;

        public TextMeshProUGUI objectTypeText;
        public TextMeshProUGUI modeText;

        private readonly ToolGunControls controls = new();
        private GPhysHoldable holdable;
        private ToolGunMode displayedMode = (ToolGunMode)(-1);

        public ToolGunMode currentMode = ToolGunMode.Spawning;

        private static readonly string[] modeNames =
        {
            "Spawning",
            "Removing",
            "Clearing All",
            "Teleporting",
            "Weld Tool",
            "Rope Tool",
			"Reroute Sound Tool",
			"Spawn Microphone",
            "Balloon",
            "Thruster",
            "Grapple",
            "NPC Possession",
        };

		public List<string> allSpawnableNames = new List<string>();
		private bool isCustomSpawnable = false;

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
            holdable = GetComponent<GPhysHoldable>();
            if (!modeText) modeText = ToolGunControls.CreateModeLabel(objectTypeText);
            RefreshSpawnablesList();
            RefreshModeLabel();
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

            bool desktop = HEVSuit.IsDesktop;
            Seat();
            bool inHand = holdable && holdable.isHeld && holdable.isMine;
            bool enabled = inHand && gunPoint && Plugin.Instance && !Plugin.Instance.menuEnabled && !ContextMenu.IsOpen && !GPhysGorTag.Vehicle && !NpcPossession.Active;
            var rig = GorillaTagger.Instance?.offlineVRRig;
            var leftHand = GorillaLocomotion.GTPlayer.Instance?.LeftHand.controllerTransform;
            bool inLeftHand = (leftHand && transform.IsChildOf(leftHand)) ||
                (rig && rig.leftHandTransform && transform.IsChildOf(rig.leftHandTransform));
            var node = inLeftHand ? UnityEngine.XR.XRNode.LeftHand : UnityEngine.XR.XRNode.RightHand;
            var keyboard = desktop ? Keyboard.current : null;
            bool shift = keyboard?.shiftKey.isPressed == true;
            bool cycle = keyboard?.oKey.isPressed == true || desktop && DesktopMouse.Attack2;
            bool vr = !desktop && ControllerInputPoller.instance;
            float triggerValue = vr ? ControllerInputPoller.TriggerFloat(node) :
                DesktopMouse.Attack || desktop && currentMode == ToolGunMode.Grapple && keyboard?.enterKey.isPressed == true ? 1f : 0f;
            float scroll = vr && currentMode == ToolGunMode.Spawning ? ControllerInputPoller.Primary2DAxis(node).y : 0f;
            var input = controls.Read(enabled,
                vr ? ControllerInputPoller.PrimaryButtonPress(node) : cycle && !shift,
                vr ? ControllerInputPoller.SecondaryButtonPress(node) : cycle && shift,
                scroll, triggerValue);

            if (enabled)
            {
                if (input.Mode != 0)
                    currentMode = (ToolGunMode)ToolGunControls.Wrap((int)currentMode + input.Mode, modeNames.Length);
                bool changedMode = RefreshModeLabel();
                bool pcEnter = !changedMode && keyboard?.enterKey.wasPressedThisFrame == true;
                float action = !changedMode && input.Fire ? 1f : 0f;
                int prefabStep = changedMode ? 0 : keyboard?.rightArrowKey.wasPressedThisFrame == true ? 1 :
                    keyboard?.leftArrowKey.wasPressedThisFrame == true ? -1 :
                    desktop && WantsWheel ? WheelStep() : input.Scroll;
                if (currentMode != ToolGunMode.Grapple) DropGrapple();
				switch (currentMode)
				{
                    case ToolGunMode.Possession:
                        if (action > 0f || pcEnter) PossessTarget();
                        break;
                    case ToolGunMode.Grapple:
                        GrappleTool(changedMode ? 0f : triggerValue, !changedMode, inLeftHand);
                        break;
					case ToolGunMode.Spawning:
						HandleSpawning(prefabStep, action > 0f || pcEnter);
						break;

					case ToolGunMode.Removing:
						HandleRemoving(action, pcEnter);
						break;

					case ToolGunMode.ClearingAll:
						HandleClearingAll(action, pcEnter);
						break;

					case ToolGunMode.Teleporting:
						HandleTeleporting(action, pcEnter);
						break;

					case ToolGunMode.WieldTool:
					case ToolGunMode.RopeTool:
                    case ToolGunMode.BalloonTool:
                    case ToolGunMode.ThrusterTool:
                        HandlePropTool(currentMode, action, pcEnter);
						break;

					case ToolGunMode.RerouteSoundTool:
						HandleSoundReroute(action, pcEnter);
						break;

					case ToolGunMode.SpawnMicrophone:
						HandleSpawnMicrophone(action, pcEnter);
						break;


                        //case ToolGunMode.TerrainTool:
                        // HandleTerrainTool();
                        //   break;
                }
			}
			else
            {
                DropGrapple();
                firstProp = null;
                if (lineRenderer) lineRenderer.enabled = false;
            }

           /* if (currentMode != ToolGunMode.TerrainTool && terrainPreviewObject != null)
            {
                Destroy(terrainPreviewObject);
                terrainPreviewObject = null;
            }*/

			UpdateSoundReroutes();
		}

        private bool Aim(out RaycastHit hit, QueryTriggerInteraction triggers = QueryTriggerInteraction.UseGlobal) =>
            HEVSuit.IsDesktop && Camera.main ? FindToolHit(out hit) :
            Physics.Raycast(new Ray(gunPoint.position, gunPoint.forward), out hit, maxDistance, Physics.DefaultRaycastLayers, triggers);

        private void PossessTarget()
        {
            float range = maxDistance;
            GPhys.Abstracts.GNPC target = null;
            var player = GorillaLocomotion.GTPlayer.Instance;
            var view = DesktopMouse.View(gunPoint);
            foreach (var hit in Physics.SphereCastAll(view.position, .055f, view.forward,
                         range, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide))
            {
                var collider = hit.collider;
                if (hit.distance >= range || collider.transform.IsChildOf(transform) ||
                    (player && collider.transform.IsChildOf(player.transform))) continue;
                var npc = collider.GetComponentInParent<GPhys.Abstracts.GNPC>();
                if (!npc && collider.isTrigger) continue;
                range = hit.distance;
                target = npc;
            }
            if (target) target.TryPossess();
        }

        private bool RefreshModeLabel()
        {
            if (displayedMode == currentMode) return false;
            currentMode = (ToolGunMode)ToolGunControls.Wrap((int)currentMode, modeNames.Length);
            displayedMode = currentMode;
            firstProp = null;
            if (modeText) modeText.text = modeNames[(int)currentMode];
            if (objectTypeText) objectTypeText.text = currentMode == ToolGunMode.Possession ? "Aim and fire to take control" : "";
            return true;
        }

        public void HandleSpawnThruster(float triggerValue, bool pcEnter) =>
            HandlePropTool(ToolGunMode.ThrusterTool, triggerValue, pcEnter);

        public void HandleSpawnBalloon(float triggerValue, bool pcEnter) =>
            HandlePropTool(ToolGunMode.BalloonTool, triggerValue, pcEnter);

        private void HandleSpawnMicrophone(float triggerValue, bool pcEnter)
		{
			if (objectTypeText != null)
				objectTypeText.text = $"Spawn Microphone: Aim and {Pull}";

			if ((triggerValue > 0.7f && !spawnCooldownActive) || (pcEnter && !spawnCooldownActive))
			{
				if (Aim(out RaycastHit hit))
				{
					CreateNewMicrophone(hit.point + Vector3.up * 0.5f);

					if (spawnParticle != null)
						spawnParticle.Play();
					if (sfxSource != null)
					{
						sfxSource.clip = ToolGun.SpawnSFX;
						sfxSource.PlayOneShot(ToolGun.SpawnSFX);
					}

					spawnCooldownActive = true;
					spawnCooldownTimer = spawnCooldownTime;
				}
			}

			if (Aim(out RaycastHit hitLine))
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
            // ui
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

                bool trigger = ControllerInputPoller.TriggerFloat(UnityEngine.XR.XRNode.RightHand) > 0.7f;
                bool pcEnter = Keyboard.current.enterKey.wasPressedThisFrame;

                if (selectedTerrainId == -1)
                {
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
                            // first point
                            terrainFirstPoint = hit.point;
                        }
                        else
                        {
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

            // editing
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
				if (Aim(out RaycastHit hit))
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
								sfxSource.clip = ToolGun.SpawnSFX;
								sfxSource.PlayOneShot(ToolGun.SpawnSFX);
							}
						}
					}
				}

				spawnCooldownActive = true;
				spawnCooldownTimer = spawnCooldownTime;
			}

			if (Aim(out RaycastHit hitLine))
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


        private void HandleSpawning(int step, bool fire)
        {
            if (step != 0 || allSpawnableNames.Count == 0)
            {
                RefreshSpawnablesList();
                currentOTPrefabIndex = ToolGunControls.Wrap(currentOTPrefabIndex + step, allSpawnableNames.Count);
            }

            if (objectTypeText)
                objectTypeText.text = allSpawnableNames.Count != 0 ? GetCurrentSpawnableName() : "No spawnable objects";
            if (fire && allSpawnableNames.Count != 0 && !spawnCooldownActive) TrySpawn();
            if (!lineRenderer) return;

            lineRenderer.enabled = Aim(out var hit, QueryTriggerInteraction.Ignore);
            if (lineRenderer.enabled)
            {
                lineRenderer.SetPosition(0, gunPoint.position);
                lineRenderer.SetPosition(1, hit.point);
            }
        }

        private void HandleRemoving(float triggerValue, bool pcEnter)
        {
            if (objectTypeText != null)
                objectTypeText.text = $"Remove: Aim and {Pull}";

            if ((triggerValue > 0.7f && !spawnCooldownActive) || (pcEnter && !spawnCooldownActive))
            {
                if (FindToolHit(out var hit))
                {
                    var obj = hit.rigidbody ? hit.rigidbody.gameObject : hit.collider.gameObject;
                    if (obj != null && Plugin.Instance.createdObjects.Contains(obj))
                    {
                        Plugin.Instance.createdObjects.Remove(obj);
                        Destroy(obj);
                        if (spawnParticle != null)
                            spawnParticle.Play();
                        if (sfxSource != null)
                        {
                            sfxSource.clip = ToolGun.SpawnSFX;
                            sfxSource.PlayOneShot(ToolGun.SpawnSFX);
                        }
                        spawnCooldownActive = true;
                        spawnCooldownTimer = spawnCooldownTime;
                    }
                }
            }

            if (Aim(out RaycastHit hitLine))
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
                objectTypeText.text = $"Clear All: {Pull}";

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
                objectTypeText.text = $"Teleport: Aim and {Pull}";

            if (Aim(out RaycastHit hit))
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
                        sfxSource.clip = ToolGun.SpawnSFX;
                        sfxSource.PlayOneShot(ToolGun.SpawnSFX);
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

            if (Aim(out RaycastHit hit))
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
                            Log.Error($"Failed to spawn custom object: {customKey}");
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

                Log.Error($"Unable to spawn object at index {currentOTPrefabIndex}");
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
                sfxSource.clip = ToolGun.SpawnSFX;
                sfxSource.PlayOneShot(ToolGun.SpawnSFX);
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
