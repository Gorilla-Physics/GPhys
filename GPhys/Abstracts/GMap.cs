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
using GPhys.Types;
using GPhys.Types.Maps;
using GPhys.Types.Objects;
using GPhys.Types.Patches;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;
using RenderSettings = UnityEngine.RenderSettings;

namespace GPhys.Abstracts
{
    public abstract class GMap
    {
        public abstract string RoomSceneName { get; }

        public abstract string RoomSceneNameTrimmed { get; }

        public virtual string RoomDisplayName => System.Text.RegularExpressions.Regex.Replace(
            GetType().Name.Replace('_', ' '), "(?<=[a-z])(?=[A-Z])", " ");

        public virtual Vector3 spawnPos { get; }
        internal virtual bool HasOwnNavigation => false;
        internal virtual bool HasBakedCubemaps => false;
        internal static event Action<GMap, Scene> RoomReadyForReflections;
        protected virtual bool CanSuspendRoom => true;
        protected virtual Vector3 GetSpawnPosition(Scene scene) => spawnPos;
        protected virtual Task PrepareSceneAsync(Scene scene, Action<string> reportStatus) => Task.CompletedTask;
        protected virtual void TeleportToSpawn(Scene scene) => TeleportPatch.TeleportGTPlayer(GetSpawnPosition(scene), true);

        protected virtual async Task<Scene> LoadSceneAsync()
        {
            string scenePath = RoomSceneName;
            var load = SceneManager.LoadSceneAsync(scenePath, LoadSceneMode.Additive);
            if (load == null)
                throw new InvalidOperationException($"Could not start loading scene '{scenePath}'.");

            await Awaitable.FromAsyncOperation(load);
            var scene = SceneManager.GetSceneByPath(scenePath);
            if (!scene.IsValid())
                scene = SceneManager.GetSceneByName(RoomSceneNameTrimmed);
            if (!scene.IsValid() || !scene.isLoaded)
                throw new InvalidOperationException($"Scene '{scenePath}' was not loaded.");
            return scene;
        }

        private Scene? _loadedScene;
        private object _roomLifetime;
        private readonly List<Coroutine> _roomCoroutines = new List<Coroutine>();

        protected abstract void OnRoomLoad();

        internal List<GameObject> _roomObjects = new List<GameObject>();

        protected abstract void OnRoomUnload();


        protected GMap()
        {
        }

        public string sceneName;
        public string caseCheckedStringName;
        public GameObject MapObjectParent;
        public Vector3 roomBounds;

        public async void LoadRoom()
        {
            try
            {
                VRGUI.Instance.SetLoading(true);
                await LoadRoomAsync();
            }
            catch (Exception e)
            {
                Log.Error($"Error loading room: {e}");
            }
            finally
            {
                VRGUI.Instance.SetLoading(false);
            }
        }

        internal async Task LoadRoomAsync(Action enterRoom = null, Action<string> reportStatus = null)
        {
            var lifetime = _roomLifetime = new object();
            if (!_loadedScene.HasValue || !_loadedScene.Value.isLoaded)
            {
                var scene = await LoadSceneAsync();
                _loadedScene = scene;
                SceneManager.SetActiveScene(scene);
                await PrepareSceneAsync(scene, reportStatus);

                RenderSettings.skybox = FindSceneSkyboxMaterial(scene);
                DynamicGI.UpdateEnvironment();
                foreach (Camera cam in Camera.allCameras) { cam.clearFlags = CameraClearFlags.Skybox; }

                sceneName = caseCheckedStringName = scene.name;
                roomBounds = Vector3.zero;
                foreach (var root in scene.GetRootGameObjects())
                {
                    foreach (var renderer in root.GetComponentsInChildren<Renderer>())
                        roomBounds = Vector3.Max(roomBounds, renderer.bounds.size);
                }

                if (sceneName.Contains("camp_xenintro"))
                {
                    _ = RunAfterDelay(4140, () => MusicPlayer.PlayMusic(6, true)); // shh let the nihilanth finish talking
                    GravityModif.SetGravity(4f);
                    foreach (Camera cam in Camera.allCameras) { cam.farClipPlane = 9000f; }
                }
                else if (sceneName.Contains("camp_xengonarchlair"))
                {
                    MusicPlayer.StopMusic(); // she brings her own.
                    GravityModif.SetGravity(4f);
                    foreach (Camera cam in Camera.allCameras) { cam.farClipPlane = 9000f; }
                }
                else if (sceneName.Contains("camp_xenmines"))
                {
                    GravityModif.SetGravity(5f);
                    SuspenseManager.PlaySuspense(1);
                    foreach (Camera cam in Camera.allCameras) { cam.farClipPlane = 9000f; }
                }

                ProcessSceneObjects(scene);
            }
            else
            {
                SceneManager.SetActiveScene(_loadedScene.Value);
            }

            await Task.Delay(100);
            if (_roomLifetime != lifetime) return;
            TeleportToSpawn(_loadedScene.Value);
            enterRoom?.Invoke();

            await Task.Delay(500);
            if (_roomLifetime != lifetime) return;
            VRGUI.Instance.SetLoading(false);
            OnRoomLoad();
            RoomReadyForReflections?.Invoke(this, _loadedScene.Value);
        }


        internal Scene? LoadedScene => _loadedScene;

        internal async Task<Scene> LoadForFilmAsync(Action<string> reportStatus)
        {
            if (_loadedScene.HasValue && _loadedScene.Value.isLoaded) return _loadedScene.Value;
            _roomLifetime = new object();
            var scene = await LoadSceneAsync();
            _loadedScene = scene;
            try
            {
                SceneManager.SetActiveScene(scene);
                await PrepareSceneAsync(scene, reportStatus);
                RenderSettings.skybox = FindSceneSkyboxMaterial(scene);
                sceneName = caseCheckedStringName = scene.name;
                ProcessSceneObjects(scene, keepCreatedObjects: true);
                OnRoomLoad();
                RoomReadyForReflections?.Invoke(this, scene);
            }
            catch
            {
                try { await UnloadRoomAsync(true); }
                catch (Exception swallowed) { Log.Chatty($"GMap.LoadForFilmAsync shrugged off {swallowed.GetType().Name}: {swallowed.Message}"); }
                throw;
            }
            return scene;
        }

        internal virtual void SetFilmVisible(bool visible) { }

        internal void TeleportToFilmSpawn()
        {
            if (_loadedScene.HasValue && _loadedScene.Value.isLoaded) TeleportToSpawn(_loadedScene.Value);
        }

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
        private void ProcessSceneObjects(Scene scene, bool keepCreatedObjects = false)
        {
            if (!keepCreatedObjects)
                Plugin.Instance.createdObjects.ForEach(UnityEngine.Object.Destroy); // yeet whatever the last room left lying around
            _roomObjects = new List<GameObject>(scene.GetRootGameObjects());
            foreach (GameObject rootObj in _roomObjects)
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

                    if(child.name.Contains("CommentaryNode"))
                    {
                        int index = 0;
                        // dig the number out
                        string numberStr = child.name.Replace("CommentaryNode|", "");
                        if (int.TryParse(numberStr, out int parsedIndex))
                        {
                            index = parsedIndex;
                        }
                        else
                        {
                            Log.Error($"Failed to parse commentary node index from name: {child.name}");
                        }
                        Plugin.Instance.SpawnGCCommentaryNode(child.position, index);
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
                        // raycasts go straight through this one
                        trig.gameObject.layer = LayerMask.NameToLayer("Ignore Raycast");
                        continue;
                    }
                    if (!child.name.Contains("|")) continue;

                    string[] parts = child.name.Split('|');
                    if (string.IsNullOrEmpty(parts[0])) continue;

                    Log.Info($"Parsing parts: {string.Join("|", parts)}");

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
                                break;

                            case "Manta":
                                bool isPassive = parts.Length > 3 && parts[3] == "Passive";
                                bool isCircle = parts.Length > 4 && parts[4] == "Circle";
                                float circleRadius = parts.Length > 5 && float.TryParse(parts[5], out float radius) ? radius : 15f;
                                float circleSpeed = parts.Length > 6 && float.TryParse(parts[6], out float speed) ? speed : 1f;
                                float circleHeight = parts.Length > 7 && float.TryParse(parts[7], out float height) ? height : 0f;
                                Log.Info($"Spawning Manta - Passive: {isPassive}, Circle: {isCircle}, Radius: {circleRadius}, Speed: {circleSpeed}, Height: {circleHeight}");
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
                    // did you fall off the map. be honest
                    bool isOut = GorillaTagger.Instance.headCollider.transform.position.y < -50f;
                    // 999 damage for falling. this is fine and normal
                    if (isOut)
                    {
                        GTHealth.Instance.Damage(999, "World");
                    }
                    break;

                case string name when name.Contains("camp_xenbeforegonarch"):
                    // did you fall off the map AGAIN
                    // isOut2??? ok sure
                    bool isOut2 = GorillaTagger.Instance.headCollider.transform.position.y < -50f;
                    if (isOut2)
                    {
                        GTHealth.Instance.Damage(999, "World");
                    }
                    // walked past X 100ish? congrats, a long jump module falls out of the sky in front of you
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
                    // third copy of the fell off the map check, im being so normal about it
                    // isOut3. a function would fix this and we are simply not going to talk about it
                    bool isOut3 = GorillaTagger.Instance.headCollider.transform.position.y < -50f;
                    if (isOut3)
                    {
                        GTHealth.Instance.Damage(999, "World");
                    }
                    break;

                case string name when name.Contains("camp_xenmines"):
                    // fourth one. this one is -80 because ??? (good morning btw)
                    // isOut4. the saga continues
                    bool isOut4 = GorillaTagger.Instance.headCollider.transform.position.y < -80f;
                    if (isOut4)
                    {
                        GTHealth.Instance.Damage(999, "World");
                    }
                    break;
            }
        }

        public async Task RunAfterDelay(int milliseconds, Action action)
        {
            var lifetime = _roomLifetime;
            await Task.Delay(milliseconds);
            if (_roomLifetime == lifetime)
                action();
        }

        protected void StartRoomCoroutine(IEnumerator routine)
        {
            _roomCoroutines.Add(MapManager.Instance.StartCoroutine(routine));
        }

        public void UnloadRoom(PlayerPosition playerPosition, bool destroy = false)
        {
            TeleportPatch.TeleportGTPlayer(playerPosition.position);
            UnloadRoom(destroy);
        }

        public async void UnloadRoom(bool destroy = false)
        {
            try
            {
                await UnloadRoomAsync(destroy);
            }
            catch (Exception e)
            {
                Log.Error($"Error unloading room: {e}");
            }
        }

        internal async Task UnloadRoomAsync(bool destroy = true)
        {
            if (!_loadedScene.HasValue || !_loadedScene.Value.isLoaded) return;

            _roomLifetime = null;
            foreach (var routine in _roomCoroutines)
                MapManager.Instance.StopCoroutine(routine);
            _roomCoroutines.Clear();

            try
            {
                OnRoomUnload();
            }
            catch (Exception e)
            {
                Log.Error($"Error cleaning up room '{sceneName}': {e}");
            }

            if (!destroy && CanSuspendRoom)
            {
                foreach (GameObject rootObj in _roomObjects)
                {
                    if (rootObj != null) rootObj.SetActive(false);
                }
                return;
            }

            var unload = SceneManager.UnloadSceneAsync(_loadedScene.Value, UnloadSceneOptions.UnloadAllEmbeddedSceneObjects);
            if (unload == null)
                throw new InvalidOperationException($"Could not start unloading scene '{sceneName}'.");

            await Awaitable.FromAsyncOperation(unload);
            Plugin.Instance.createdObjects.RemoveAll(obj => obj == null);
            _loadedScene = null;
            _roomObjects.Clear();
            MapObjectParent = null;
        }
    }
}
