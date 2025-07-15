
using BuildSafe;
using GPhys.Types.Campaign;
using GPhys.Types.Patches;
using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Experimental.GlobalIllumination;
using UnityEngine.SceneManagement;
using RenderSettings = UnityEngine.RenderSettings;

namespace GPhys.Types.Abstracts
{
    /// <summary>
    /// Represents a room or area within a campaign map.
    /// </summary>
    public abstract class CampaignMapRoom
    {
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
        public Vector3 spawnPos { get; }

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
                var loadOp = SceneManager.LoadSceneAsync(RoomSceneName, LoadSceneMode.Additive);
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

                            SceneManager.SetActiveScene(_loadedScene.Value);

                            RenderSettings.skybox = FindSceneSkyboxMaterial(_loadedScene.Value);
                            LightProbes.Tetrahedralize();
                            DynamicGI.UpdateEnvironment();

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

            Debug.Log($"Loaded Scene: {_loadedScene.Value.name}, Root Count: {_loadedScene.Value.GetRootGameObjects().Length}");

            OnRoomLoad();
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

        void ProcessSceneObjects(Scene scene)
        {
            _roomObjects = scene.GetRootGameObjects() != null ? new List<GameObject>(scene.GetRootGameObjects()) : new List<GameObject>();
            foreach (GameObject rootObj in scene.GetRootGameObjects())
            {
                foreach (Transform child in rootObj.GetComponentsInChildren<Transform>(false))
                {
                    if (!child.name.Contains("|")) continue;

                    string[] parts = child.name.Split('|');
                    if (string.IsNullOrEmpty(parts[0])) continue;

                    string typeStr = parts[0];
                    string poName = parts.Length > 1 ? parts[1] : "Template";

                    switch (typeStr)
                    {
                        case "PhysicObject":
                            int prefabIndex = Plugin.Instance.PhysicPrefabs.FindIndex(prefab => prefab.name == poName);
                            if (prefabIndex >= 0)
                                Plugin.Instance.SpawnPhysicObject(Plugin.Instance.PhysicPrefabs[prefabIndex], child.position, Quaternion.identity);
                            break;
                        case "PhysGun": Plugin.Instance.SpawnPhysGun(child.position, Quaternion.identity); break;
                        case "Bomb": Plugin.Instance.SpawnBomb(child.position, Quaternion.identity); break;
                        case "HeadCrab": Plugin.Instance.SpawnHeadcrab(child.position, Quaternion.identity); break;
                        case "Houndeye": Plugin.Instance.SpawnHoundeye(child.position, Quaternion.identity); break;
                        case "BullSquid": Plugin.Instance.SpawnBullSquid(child.position, Quaternion.identity); break;
                        case "Airboat": Plugin.Instance.SpawnAirboat(child.position, Quaternion.identity); break;
                        case "PetRock": Plugin.Instance.SpawnPetRock(child.position, Quaternion.identity); break;
                        case "ScoutCar": Plugin.Instance.SpawnScoutCar(child.position, Quaternion.identity); break;
                        case "Pistol": Plugin.Instance.SpawnPistol(child.position, Quaternion.identity); break;
                        case "SCP173": Plugin.Instance.SpawnSCP173(child.position, Quaternion.identity); break;
                        case "SCP096": Plugin.Instance.SpawnSCP096(child.position, Quaternion.identity); break;
                        case "Magnet": Plugin.Instance.SpawnMagnet(child.position, Quaternion.identity); break;
                    }
                }
            }
        }

        /// <summary>
        /// Unloads the room.
        /// </summary>
        /// <param name="destroy">Deletes the room</param>
        public void UnloadRoom(PlayerPosition playerPosition, bool destroy = false)
        {
            if (!_loadedScene.HasValue || !_loadedScene.Value.isLoaded) return;
            OnRoomUnload();
            TeleportPatch.TeleportGTPlayer(playerPosition.position);
            if (destroy)
            {
                SceneManager.UnloadSceneAsync(_loadedScene.Value);
                _loadedScene = null;
                return;
            }
            foreach (GameObject rootObj in _roomObjects)
            {
                rootObj.SetActive(false);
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
                _loadedScene = null;
                return;
            }
            foreach (GameObject rootObj in _roomObjects)
            {
                rootObj.SetActive(false);
            }
        }
    }
}
