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
using GPhys;
using GPhys.Abstracts;

using GPhys.Abstracts;

using GPhys.Types;
using GPhys.Types.Campaign;
using GPhys.Types.Objects;
using GPhys.Types.Patches;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;
using RenderSettings = UnityEngine.RenderSettings;

namespace GPhys.Abstracts
{
    /// <summary>
    /// Represents a room or area within a campaign map.
    /// </summary>
    public abstract class CampaignMapRoom
    {
        public class CampaignMapRoomLightData
        {
            public LightmapData[] lightmapData;
        }

        /// <summary>
        /// The unique identifier for the room.
        /// </summary>
        public string Id { get; }

        /// <summary>
        /// The display name of the room.
        /// </summary>
        public string Title { get; }

        /// <summary>
        /// The order of the room within the map.
        /// </summary>
        public int Order { get; }

        /// <summary>
        /// The identifier of the map this room belongs to.
        /// </summary>
        public string MapId { get; }

        /// <summary>
        /// The name of the scene which contains the room's assets.
        /// </summary>
        public abstract string RoomSceneName { get; }

        /// <summary>
        /// RoomSceneName, but only with the name of the scene without the path.
        /// </summary>
        public abstract string RoomSceneNameTrimmed { get; }

        /// <summary>
        /// The spawn position of the player when the room is loaded.
        /// </summary>
        public virtual Vector3 spawnPos { get; }

        private Scene? _loadedScene;

        /// <summary>
        /// Called when the room is loaded. Used for tasks such as setting up entities, items, or other game elements specific to this room.
        /// </summary>
        protected abstract void OnRoomLoad();

        private List<GameObject> _roomObjects = new List<GameObject>();

        /// <summary>
        /// Called when the room is unloaded. Used for cleanup tasks such as removing entities, items, or other game elements specific to this room.
        /// </summary>
        protected abstract void OnRoomUnload();

        /// <summary>
        /// Campaign Navigation
        /// </summary>
        public CampaignNavigation campaignNavigation;

        /// <summary>
        /// Initializes a new instance of the <see cref="CampaignMapRoom"/> class.
        /// </summary>
        /// <param name="id">Unique identifier for the room.</param>
        /// <param name="title">Display name of the room.</param>
        /// <param name="order">Order of the room within the map.</param>
        /// <param name="mapId">Identifier of the map this room belongs to.</param>
        protected CampaignMapRoom(string id, string title, int order, string mapId)
        {
            Id = id ?? throw new ArgumentNullException(nameof(id));
            Title = title ?? throw new ArgumentNullException(nameof(title));
            Order = order;
            MapId = mapId ?? throw new ArgumentNullException(nameof(mapId));
        }

        public string sceneName;
        public string caseCheckedStringName;
        public GameObject MapObjectParent;
        public Vector3 roomBounds;

        /// <summary>
        /// Loads the room's scene and sets it up in the game world.
        /// </summary>
        public async void LoadRoom()
        {
            LoadingScreen.StartLoadingScreen();
            LoadingScreen.UpdateLoadingText($"Loading");
            LoadingScreen.UpdateLoadingProgress(0, 0);

            if (!_loadedScene.HasValue || !_loadedScene.Value.isLoaded)
            {
                var loadOp = SceneManager.LoadSceneAsync(RoomSceneName, new LoadSceneParameters(LoadSceneMode.Additive, LocalPhysicsMode.None));
                loadOp.completed += (op) =>
                {
                    for (int i = 0; i < SceneManager.sceneCount; i++)
                    {
                        var loadedScene = SceneManager.GetSceneAt(i);
                        Debug.Log(loadedScene.name + " - " + loadedScene.isLoaded + " - " + loadedScene.IsValid() + " - " + loadedScene.buildIndex);
                        if (string.Equals(loadedScene.name, RoomSceneNameTrimmed, StringComparison.Ordinal))
                        {
                            _loadedScene = loadedScene;

                            Debug.Log($"Loaded Scene: {_loadedScene.Value.name}, Root Count: {_loadedScene.Value.GetRootGameObjects().Length}");

                            if (!_loadedScene.Value.IsValid() || !_loadedScene.Value.isLoaded)
                            {
                                Debug.LogError($"Scene '{RoomSceneName}' is not valid or not loaded.");
                                return;
                            }
                            // calculate room bounds
                            roomBounds = Vector3.zero;
                            var rootObjects = _loadedScene.Value.GetRootGameObjects();
                            for (int i2 = 0; i2 < rootObjects.Length; i2++)
                            {
                                var renderers = rootObjects[i2].GetComponentsInChildren<Renderer>();
                                for (int j = 0; j < renderers.Length; j++)
                                {
                                    var size = renderers[j].bounds.size;
                                    if (size.x > roomBounds.x) roomBounds.x = size.x;
                                    if (size.y > roomBounds.y) roomBounds.y = size.y;
                                    if (size.z > roomBounds.z) roomBounds.z = size.z;
                                }
                            }

                            sceneName = _loadedScene.Value.name;
                            Debug.Log($"Setting active scene to: {_loadedScene.Value.name}");
                            SceneManager.SetActiveScene(_loadedScene.Value);

                            RenderSettings.skybox = FindSceneSkyboxMaterial(_loadedScene.Value);
                            LightProbes.Tetrahedralize();
                            DynamicGI.UpdateEnvironment();

                            foreach (Camera cam in Camera.allCameras) { cam.clearFlags = CameraClearFlags.Skybox; }

                            caseCheckedStringName = loadedScene.name;
                            switch (loadedScene.name) // what music to play for each scene and what gravity to set.
                            {
                                case string name when name.Contains("camp_xenintro"):
                                    _ = RunAfterDelay(4140, () => MusicPlayer.PlayMusic(6, true)); // wait for the nihalanth to say "FREEMAN"
                                    GravityModif.SetGravity(4f);
                                    foreach (Camera cam in Camera.allCameras) { cam.farClipPlane = 9000f; }
                                    break;

                                case string name when name.Contains("camp_xengonarchlair"):
                                    MusicPlayer.StopMusic(); // the gonarch plays the music, so we stop it here to prevent weird layering.
                                    GravityModif.SetGravity(4f);
                                    campaignNavigation = new GameObject("CampaignNavigation").AddComponent<CampaignNavigation>();
                                    //campaignNavigation.savePath = $"{MapId}_{Id}_navmesh";
                                    campaignNavigation.Init();
                                    foreach (Camera cam in Camera.allCameras) { cam.farClipPlane = 9000f; }
                                    break;

                                case string name when name.Contains("camp_xenmines"):
                                    GravityModif.SetGravity(5f);
                                    SuspenseManager.PlaySuspense(1);
                                    foreach (Camera cam in Camera.allCameras) { cam.farClipPlane = 9000f; }
                                    break;
                            }

                            ProcessSceneObjects(_loadedScene.Value);
                            return;
                        }
                    }

                    Debug.LogError($"Scene '{RoomSceneName}' not found in loaded scenes.");
                };
                while (!loadOp.isDone)
                {
                    LoadingScreen.UpdateLoadingProgress((int)(loadOp.progress * 10), 100);
                    await Task.Yield();
                }
                _loadedScene = SceneManager.GetSceneByName(RoomSceneName);
            }
            else
            {
                SceneManager.SetActiveScene(_loadedScene.Value);
            }

            await Task.Delay(100);
            TeleportPatch.TeleportGTPlayer(spawnPos, true);

            await Task.Delay(500);

            LoadingScreen.StopLoadingScreen();

            OnRoomLoad();

            Debug.Log($"Loaded Scene: {_loadedScene.Value.name}, Root Count: {_loadedScene.Value.GetRootGameObjects().Length}");
        }

        /// <summary>
        /// Attempts to find a Skybox material in the given scene's root objects.
        /// </summary>
        /// <param name="scene">The scene to search.</param>
        /// <returns>The found Skybox material, or the current RenderSettings.skybox if not found.</returns>
        private Material FindSceneSkyboxMaterial(Scene scene)
        {
            foreach (var go in scene.GetRootGameObjects())
            {
                var skybox = go.GetComponent<Skybox>();
                if (skybox != null && skybox.material != null)
                    return skybox.material;
            }
            return RenderSettings.skybox;
        }
        public bool chopperAlrSpawned = false;
        private void ProcessSceneObjects(Scene scene)
        {
            Plugin.Instance.createdObjects.ForEach(UnityEngine.Object.Destroy); // remove all objects created by the plugin, we are loading a new room so they should be gone.
            _roomObjects = scene.GetRootGameObjects() != null ? new List<GameObject>(scene.GetRootGameObjects()) : new List<GameObject>();
            foreach (GameObject rootObj in scene.GetRootGameObjects())
            {
                foreach (Transform child in rootObj.GetComponentsInChildren<Transform>(false))
                {
                    if (child.gameObject.GetComponent<MeshCollider>() != null)
                    {
                        child.gameObject.AddComponent<GorillaSurfaceOverride>().overrideIndex = 0;
                        continue;
                    }

                    if(child.gameObject.GetComponent<SkinnedMeshRenderer>() !=null)
                    {
                        child.gameObject.AddComponent<SkinnedMeshRendererFixer>();
                        continue;
                    }

                    if (child.name == "mapparent" || child.name == "scenaaa" || child.name == "MainScene")
                    {
                        MapObjectParent = child.gameObject;
                        continue;
                    }

                    // why are we doing this? idk
                    // does it work? probably not
                    // if it works, will it be cool? maybe
                    if (child.name.Contains("GonThrow"))
                    {
                        var thrower = child.gameObject.AddComponent<Gonarch.GonarchThrowable>();
                        thrower.brokenParts = new GameObject[]
                        {
                            child.GetChild(0).gameObject,
                            child.GetChild(1).gameObject,
                            child.GetChild(2).gameObject
                        };
                        continue;
                    }

                    if(child.name.Contains("CommentaryNode"))
                    {
                        // only param is index, then call Plugin.Instance.SpawnGCCommentaryNode with positon and index
                        int index = 0;
                        // get the number
                        string numberStr = child.name.Replace("CommentaryNode|", "");
                        if (int.TryParse(numberStr, out int parsedIndex))
                        {
                            index = parsedIndex;
                        }
                        else
                        {
                            Debug.LogError($"Failed to parse commentary node index from name: {child.name}");
                        }
                        Plugin.Instance.SpawnGCCommentaryNode(child.position, index);
                    }

                    if (child.name == "Teleporter|NextRoom ")
                    {
                        var obj = UnityEngine.Object.Instantiate(Plugin.Instance.TeleporterPrefab);
                        obj.transform.position = child.position;
                        var teleporter = obj.AddComponent<Teleporter>();
                        teleporter.teleporterType = Teleporter.TeleporterType.NextRoom;
                        AudioSource audioSource = teleporter.AddComponent<AudioSource>();
                        audioSource.clip = Plugin.Instance.TeleportSound;

                        BoxCollider collider = teleporter.AddComponent<BoxCollider>();
                        collider.isTrigger = true;
                        collider.size = new Vector3(2f, 2f, 2f);
                        continue;
                    }
                    if (child.name.Contains("Trigger"))
                    {
                        CampaignTrigger trig = child.gameObject.AddComponent<CampaignTrigger>();
                        trig.triggerName = child.name.Replace("Trigger|", "");
                        trig.OnCampaignTriggerActivated += (sender, args) =>
                        {
                            switch (args.TriggerName)
                            {
                                case "XenStealth":
                                    XenStealth.Instance.AlertAll();
                                    break;

                                case "GonarchPussyClimb":
                                    Gonarch.CampaignInstance.StartAscension();
                                    break;

                                case "GonarchSpook1":
                                    Gonarch.CampaignInstance.Spook(false);
                                    break;

                                case "GonarchSpook2":
                                    Gonarch.CampaignInstance.Spook(true);
                                    break;

                                case "HEVLongJumpSpawn":
                                    Plugin.Instance.SpawnHEVLongJumpModule(GTPlayer.Instance.transform.position + GTPlayer.Instance.transform.forward * 2f, Quaternion.identity);
                                    GameObject tpEffect = UnityEngine.Object.Instantiate(Plugin.Instance.TPTPrtedPrefab, GTPlayer.Instance.transform.position + GTPlayer.Instance.transform.forward * 2f, Quaternion.identity);
                                    AudioSource source = tpEffect.AddComponent<AudioSource>();
                                    source.clip = Plugin.Instance.TeleportSound;
                                    source.spatialBlend = 1f;
                                    source.Play();
                                    break;

                                case "SpawnChopper":
                                    if (!chopperAlrSpawned)
                                    {
                                        GameObject spawnPoint = GameObject.Find("AttackChopperSpawnPoint");
                                        AttackChopper chopper = (AttackChopper)Plugin.Instance.SpawnHunterChopper(spawnPoint.transform.position, spawnPoint.transform.rotation);
                                        chopper.AddSequence(new AttackChopper.AttackChopper_TechDemoSequence(chopper));
                                        MusicPlayer.PlayMusic(139);
                                        chopperAlrSpawned = true;
                                    }
                                    break;

                            }
                        };
                        // set to ignore raycast layer
                        trig.gameObject.layer = LayerMask.NameToLayer("Ignore Raycast");
                        continue;
                    }
                    if (!child.name.Contains("|")) continue;

                    string[] parts = child.name.Split('|');
                    if (string.IsNullOrEmpty(parts[0])) continue;

                    Debug.Log($"Parsing parts: {string.Join("|", parts)}");

                    string typeStr = parts[0];
                    bool isTeleportReq = parts[1].Contains("SpawnWhenNearby");
                    if (!isTeleportReq)
                    {
                        switch (typeStr)
                        {
                            case "Teleporter":
                                var teleporter = UnityEngine.Object.Instantiate(Plugin.Instance.TeleporterPrefab, child, true).AddComponent<Teleporter>();
                                AudioSource audioSource = teleporter.AddComponent<AudioSource>();
                                audioSource.clip = Plugin.Instance.TeleportSound;

                                BoxCollider collider = teleporter.AddComponent<BoxCollider>();
                                collider.isTrigger = true;
                                collider.size = new Vector3(2f, 2f, 2f);
                                if (parts.Length > 3 && parts[3] != "NextRoom")
                                {
                                    teleporter.position = !string.IsNullOrEmpty(parts[2])
                                        ? Types.Util.VectorUtil.FromString(parts[2])
                                        : Vector3.zero;
                                }
                                else
                                {
                                    teleporter.teleporterType = Teleporter.TeleporterType.NextRoom;
                                }
                                UnityEngine.Object.DontDestroyOnLoad(teleporter.gameObject);
                                break;

                            case "Manta":
                                bool isPassive = parts.Length > 3 && parts[3] == "Passive";
                                bool isCircle = parts.Length > 4 && parts[4] == "Circle";
                                float circleRadius = parts.Length > 5 && float.TryParse(parts[5], out float radius) ? radius : 15f;
                                float circleSpeed = parts.Length > 6 && float.TryParse(parts[6], out float speed) ? speed : 1f;
                                float circleHeight = parts.Length > 7 && float.TryParse(parts[7], out float height) ? height : 0f;
                                Debug.Log($"Spawning Manta - Passive: {isPassive}, Circle: {isCircle}, Radius: {circleRadius}, Speed: {circleSpeed}, Height: {circleHeight}");
                                Plugin.Instance.SpawnManta(
                                    child.position,
                                    child.rotation,
                                    isPassive,
                                    isCircle ? child : null,
                                    circleRadius,
                                    circleHeight,
                                    circleSpeed
                                );
                                break;

                            case "Boid":
                                int count = parts.Length > 2 && int.TryParse(parts[2], out int c) ? c : 10;
                                Plugin.Instance.SpawnBoids(child.position, child.rotation, count);
                                break;

                            case "Spore":
                                // parse size
                                // from parts[2], default to 1 if not present or invalid
                                // XenSpore.SporeSize is the enum
                                if (Enum.TryParse(parts.Length > 2 ? parts[2] : "Large", out XenSpore.SporeSize size))
                                {
                                    Plugin.Instance.SpawnXenSpore(child.position, child.rotation, size);
                                }
                                // you can use this by naming an object "Spore|Type|Size"
                                break;

                            case "RocketLauncher":
                                RocketType rocketType = RocketType.Normal;
                                if (parts.Length > 1 && Enum.TryParse(parts[1], out RocketType parsedType))
                                {
                                    rocketType = parsedType;
                                }
                                if (parts.Length > 1 && parts[1] == "Cum")
                                {
                                    rocketType = RocketType.Mortar;
                                }
                                Plugin.Instance.SpawnRocketLauncher(child.position, child.rotation, rocketType);
                                break;

                            default:
                                Plugin.Instance.SpawnObjectWithName(typeStr, child.position, child.rotation);
                                break;
                        }
                    }
                    else
                    {
                        float distance = 4f;
                        if (!string.IsNullOrEmpty(parts[2]))
                        {
                            float.TryParse(parts[2], out distance);
                        }

                        var tpWhenNear = child.gameObject.AddComponent<TPWhenNear>();

                        tpWhenNear.OnPlayerNear += () =>
                        {
                            Plugin.Instance.SpawnObjectWithName(typeStr, child.position, child.rotation);

                            var particle = tpWhenNear.transform.GetChild(0).GetChild(0).GetComponent<ParticleSystem>();
                            if (particle != null)
                                particle.Play();

                            var audio = tpWhenNear.GetComponent<AudioSource>();
                            if (audio != null)
                                audio.Play();
                        };

                        tpWhenNear.targetDistance = distance;
                        tpWhenNear.Init();
                    }
                }
            }
        }

        public bool spawnHEVLongJumpModule = false;

        public void UpdateRoom()
        {
            // runs every frame when the room is loaded
            // switch case for specific rooms
            switch (caseCheckedStringName)
            {
                case string name when name.Contains("camp_xenintro"):
                    // check player position to see if they fell off the map
                    bool isOut = GorillaTagger.Instance.headCollider.transform.position.y < -50f;
                    if (isOut)
                    {
                        GTHealth.Instance.Damage(999);
                    }
                    break;

                case string name when name.Contains("camp_xenbeforegonarch"):
                    // check player position to see if they fell off the map
                    bool isOut2 = GorillaTagger.Instance.headCollider.transform.position.y < -50f;
                    if (isOut2)
                    {
                        GTHealth.Instance.Damage(999);
                    }
                    // if the player is in the X 110.1 then spawn a HEV Long Jump Module in front of them
                    if (GorillaTagger.Instance.headCollider.transform.position.x > 100f && GorillaTagger.Instance.headCollider.transform.position.x < 120f)
                    {
                        if (!spawnHEVLongJumpModule)
                        {
                            Plugin.Instance.SpawnHEVLongJumpModule(GTPlayer.Instance.transform.position + GTPlayer.Instance.transform.forward * 2f, Quaternion.identity);
                            GameObject tpEffect = UnityEngine.Object.Instantiate(Plugin.Instance.TPTPrtedPrefab, GTPlayer.Instance.transform.position + GTPlayer.Instance.transform.forward * 2f, Quaternion.identity);
                            AudioSource source = tpEffect.AddComponent<AudioSource>();
                            source.clip = Plugin.Instance.TeleportSound;
                            source.spatialBlend = 1f;
                            source.Play();
                            spawnHEVLongJumpModule = true;
                        }
                    }
                    break;

                case string name when name.Contains("camp_xengonarchlair"):
                    // check player position to see if they fell off the map
                    bool isOut3 = GorillaTagger.Instance.headCollider.transform.position.y < -50f;
                    if (isOut3)
                    {
                        GTHealth.Instance.Damage(999);
                    }
                    break;

                case string name when name.Contains("camp_xenmines"):
                    // check player position to see if they fell off the map
                    bool isOut4 = GorillaTagger.Instance.headCollider.transform.position.y < -80f;
                    if (isOut4)
                    {
                        GTHealth.Instance.Damage(999);
                    }
                    break;
            }
        }

        public async Task RunAfterDelay(int milliseconds, Action action)
        {
            await Task.Delay(milliseconds);
            action();
        }

        /// <summary>
        /// Unloads the room.
        /// </summary>
        /// <param name="destroy">Deletes the room</param>
        public void UnloadRoom(PlayerPosition playerPosition, bool destroy = false)
        {
            try
            {
                TeleportPatch.TeleportGTPlayer(playerPosition.position);
                MapObjectParent.SetActive(false);
                OnRoomUnload();
            }
            catch (Exception e)
            {
                Debug.LogError($"Error unloading room: {e}");
            }
        }

        /// <summary>
        /// Unloads the room.
        /// </summary>
        /// <param name="destroy">Deletes the room</param>
        public void UnloadRoom(bool destroy = false)
        {
            if (!_loadedScene.HasValue || !_loadedScene.Value.isLoaded) return;
            OnRoomUnload();
            if (destroy)
            {
                SceneManager.UnloadSceneAsync(_loadedScene.Value);
                //_loadedScene = null;
                return;
            }
            foreach (GameObject rootObj in _roomObjects)
            {
                rootObj.SetActive(false);
            }
        }
    }
}
