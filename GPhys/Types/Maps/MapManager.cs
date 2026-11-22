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

using GPhys.Abstracts;
using GPhys.Types.Objects;
using GPhys.Types.Patches;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GPhys.Types.Maps
{
    public class MapManager : Singleton<MapManager>
    {
        public GMap CurrentMap { get; private set; } = null;
        public static Dictionary<string, Type> _gmapLookup;

        public bool isInAMap { get; private set; } = false;

        public static bool IsInAMap() => Instance != null && Instance.isInAMap;

        private MapEnvironment _originalEnvironment;
        private bool _changingMap;
        private bool _exitRequested;
        private bool _lightProbesDirty;

        public GameObject[] zones = Array.Empty<GameObject>();

        protected override void Awake()
        {
            base.Awake();
            zones = new[]
            {
                GameObject.Find("Environment Objects/LocalObjects_Prefab"),
                GameObject.Find("Environment Objects/TriggerZones_Prefab")
            };
        }

        private void OnEnable() => LightProbes.needsRetetrahedralization += OnLightProbesChanged;

        private void OnDisable() => LightProbes.needsRetetrahedralization -= OnLightProbesChanged;

        private void OnLightProbesChanged() => _lightProbesDirty = true;

        private void LateUpdate()
        {
            if (!_lightProbesDirty) return;
            _lightProbesDirty = false;
            LightProbes.Tetrahedralize();
        }

        public void Init()
        {
            if (Instance == null)
            {
                DontDestroyOnLoad(gameObject);
                Debug.Log("[MapManager] Initialized MapManager.");
            }
            else
            {
                Debug.LogWarning("[MapManager] Instance already exists, destroying duplicate.");
                Destroy(gameObject);
            }
        }
        public static void RegisterMap<T>() where T : GMap, new()
        {
            var instance = new T();
            _gmapLookup[instance.RoomSceneName] = typeof(T);
            if (!string.IsNullOrEmpty(instance.RoomSceneNameTrimmed))
            {
                _gmapLookup[instance.RoomSceneNameTrimmed] = typeof(T);
            }
        }

        public List<Gonarch.GonarchPatrolNode> GetGonarchPatrolNodes()
        {
            var patrolNodes = new List<Gonarch.GonarchPatrolNode>(10);
            string[][] names = {
                new[] { "p1point", "p1poin2", "p1point3", "p1point4", "p1point5" },
                new[] { "p2point", "p2point2", "p2point3", "p2point4", "p2point5" },
                new[] { "p3point" },
                new[] { "p4point" },
            };
            Gonarch.CampaignState[] states = {
                Gonarch.CampaignState.Phase1,
                Gonarch.CampaignState.Phase2,
                Gonarch.CampaignState.Phase3,
                Gonarch.CampaignState.Phase4,
            };

            for (int phase = 0; phase < names.Length; phase++)
            {
                var state = states[phase];
                var phaseNames = names[phase];
                for (int i = 0; i < phaseNames.Length; i++)
                {
                    var obj = GameObject.Find(phaseNames[i]);
                    if (obj == null) continue;
                    var node = new Gonarch.GonarchPatrolNode(obj.transform.position, state);
                    patrolNodes.Add(node);
                }
            }
            return patrolNodes;
        }

        public GameObject getSpookNodes(bool isSecond)
        {
            GameObject final = null;
            string name = isSecond ? "Spook2" : "Spook";
            var obj = GameObject.Find(name);
            if (obj == null)
            {
                Debug.LogWarning($"[MapManager] Could not find spook node with name {name}.");
            }
            else
            {
                Debug.Log($"[MapManager] Found spook node at position {obj.transform.position}.");
                final = obj;
            }
            return final;
        }

        // there is only 1 web node per state, so we can just return a dictionary of them
        public Dictionary<Gonarch.CampaignState, List<Gonarch.GonarchWebNode>> GetGonarchWebNodes()
        {
            var webNodes = new Dictionary<Gonarch.CampaignState, List<Gonarch.GonarchWebNode>>();
            string[][] names = {
                new[] { "p1webwall" },
                new[] { "p2webwall" },
                new[] { "p3webwall" },
                new[] { "p1webwall (1)" },
            };
            float[] health = {
                14600f,
                13000f,
                6000f,
                -1f,
            };

            Gonarch.CampaignState[] states = {
                Gonarch.CampaignState.Phase1,
                Gonarch.CampaignState.Phase2,
                Gonarch.CampaignState.Phase3,
                Gonarch.CampaignState.Phase4,
            };
            for (int phase = 0; phase < names.Length; phase++)
            {
                var state = states[phase];
                var phaseNames = names[phase];
                var nodesForState = new List<Gonarch.GonarchWebNode>();
                for (int i = 0; i < phaseNames.Length; i++)
                {
                    var obj = GameObject.Find(phaseNames[i]);
                    if (obj == null) continue;
                    var node = new Gonarch.GonarchWebNode(obj.transform.position, health[phase], obj, obj.transform.GetChild(0));
                    if (i == 2)
                    {
                        node.warpPosition = GameObject.Find("p4point").transform;
                    }
                    Debug.Log($"[MapManager] Found web node for state {state} at position {node.position} with health {node.healthNeededToScareGonarch}.");
                    nodesForState.Add(node);
                }
                webNodes[state] = nodesForState;
            }
            return webNodes;
        }

        public List<Gonarch.GonarchSpawnNode> GetSpawnNodes(Gonarch callingGonarch)
        {
            // thing starts with ActivatableThing, alien button nodes, 3 of them.
            var spawnNodes = new List<Gonarch.GonarchSpawnNode>(3);
            for (int i = 1; i <= 3; i++)
            {
                var obj = GameObject.Find($"ActivatableThing{i}");
                if (obj == null) continue;
                var node = obj.AddComponent<Gonarch.GonarchSpawnNode>();
                node.animator = obj.GetComponent<Animator>();
                node.parentGonarch = callingGonarch;
                node.finalNode = i == 3 ? true : false; // if the node (i) is 3, it's the final node.
                if (node.finalNode)
                {
                    node.OnButtonPress += () =>
                    {
                    };
                }
                spawnNodes.Add(node);
            }
            return spawnNodes;
        }

        public Transform findGonarchCamera() => GameObject.Find("TelleCameraPoint").transform; // this sucks :3

        public void Update()
        {
            if (!isInAMap || _changingMap) return;
            CurrentMap?.UpdateRoom();
        }

        public static void EnterMap(string name)
        {
            Type chapterType = Type.GetType(name);
            if (chapterType == null)
            {
                Debug.LogError($"[MapManager] Could not find chapter type with name {name}.");
                return;
            }
            EnterMap(chapterType);
        }


        public static void EnterMap(Type beginChapter)
        {
            var manager = Instance;
            if (manager == null)
            {
                Debug.LogError("[MapManager] MapManager instance is not initialized.");
                return;
            }
            if (manager.isInAMap || manager._changingMap || LoadingRoom.IsPresenting)
            {
                Debug.LogWarning("[MapManager] Already in campaign mode.");
                return;
            }
            if (beginChapter == null || !typeof(GMap).IsAssignableFrom(beginChapter) || beginChapter.IsAbstract)
            {
                Debug.LogError("[MapManager] beginChapter must be a concrete GMap type.");
                return;
            }

            try
            {
                var map = (GMap)Activator.CreateInstance(beginChapter);
                manager.ChangeMap(map);
            }
            catch (Exception e)
            {
                Debug.LogError($"[MapManager] Could not create map '{beginChapter.FullName}': {e}");
            }
        }

        public static void LoadNewMap(GMap newRoom)
        {
            var manager = Instance;
            if (manager == null || !manager.isInAMap)
            {
                Debug.LogError("[MapManager] Not in campaign mode, cannot load new room.");
                return;
            }
            if (manager._changingMap) return;
            if (newRoom == null)
            {
                Debug.LogError("[MapManager] New room is null, cannot load.");
                return;
            }

            manager.ChangeMap(newRoom);
        }

        /// <summary>
        /// Exits the campaign mode.
        /// </summary>
        public static void ExitMap()
        {
            var manager = Instance;
            if (manager == null) return;
            if (manager._changingMap)
            {
                manager._exitRequested = true;
                return;
            }

            if (!manager.isInAMap) return;
            manager.ChangeMap(null);
        }

        private async void ChangeMap(GMap nextMap)
        {
            _changingMap = true;
            LoadingRoom loadingRoom = null;
            GMap loadingMap = null;
            GMap previousMap = CurrentMap;
            try
            {
                bool enteringCampaign = _originalEnvironment == null;
                if (enteringCampaign && nextMap != null)
                    _originalEnvironment = new MapEnvironment(this);

                CurrentMap = null;
                isInAMap = false;

                loadingRoom = await LoadingRoom.OpenAsync(nextMap?.RoomDisplayName ?? "Gorilla Tag",
                    nextMap == null ? "Returning to lobby" : "Loading scene");
                if (loadingRoom == null) VRGUI.Instance.SetLoading(true);

                if (enteringCampaign && nextMap != null)
                {
                    _originalEnvironment.HideGameObjects();
                    LambdaCacheSpawner.Instance.ClearAllCaches();
                }

                await UnloadRoomAsync(previousMap);
                if (nextMap == null)
                {
                    await RestoreOriginalMapAsync(loadingRoom);
                }
                else
                {
                    loadingMap = nextMap;
                    await nextMap.LoadRoomAsync(() =>
                    {
                        if (loadingRoom != null) loadingRoom.RestoreView(keepClearFlags: true);
                        CurrentMap = nextMap;
                        isInAMap = true;
                    });
                }
            }
            catch (Exception e)
            {
                Debug.LogError($"[MapManager] Map transition failed: {e}");
                if (_originalEnvironment != null)
                {
                    try
                    {
                        CurrentMap = null;
                        isInAMap = false;
                        await UnloadRoomAsync(previousMap);
                        await UnloadRoomAsync(loadingMap);
                        await RestoreOriginalMapAsync(loadingRoom);
                    }
                    catch (Exception restoreError)
                    {
                        Debug.LogError($"[MapManager] Could not restore the original map: {restoreError}");
                    }
                }
            }
            finally
            {
                try
                {
                    if (loadingRoom != null)
                        await loadingRoom.CloseAsync(returnToStart: true);
                }
                catch (Exception closeError)
                {
                    Debug.LogError($"[MapManager] Could not unload the loading room: {closeError}");
                }
                finally
                {
                    VRGUI.Instance?.SetLoading(false);
                    _changingMap = false;
                    if (_exitRequested)
                    {
                        _exitRequested = false;
                        if (nextMap != null) ExitMap();
                    }
                }
            }
        }

        private async Task RestoreOriginalMapAsync(LoadingRoom loadingRoom)
        {
            var original = _originalEnvironment;

            if (loadingRoom != null)
            {
                loadingRoom.RestoreView();
                await loadingRoom.CloseAsync();
            }
            original.Restore();
            DynamicGI.UpdateEnvironment();
            _lightProbesDirty = true;

            isInAMap = false;
            _originalEnvironment = null;
            TeleportPatch.TeleportGTPlayer(DeathMGR.GetNormalSpawnPosition() ?? original.SpawnPosition, true);
            GTHealth.LastPlayerSpawnTime = Time.time;
            await Awaitable.FromAsyncOperation(Resources.UnloadUnusedAssets());
        }

        private async Task UnloadRoomAsync(GMap room)
        {
            if (room == null || _originalEnvironment == null) return;

            // Activate the original scene before unloading so Unity restores its ambient and reflection settings.
            if (_originalEnvironment.Scene.IsValid() && _originalEnvironment.Scene.isLoaded)
                SceneManager.SetActiveScene(_originalEnvironment.Scene);

            await room.UnloadRoomAsync();
        }

        private sealed class MapEnvironment
        {
            public readonly Scene Scene = SceneManager.GetActiveScene();
            public readonly Vector3 SpawnPosition = DeathMGR.GetNormalSpawnPosition() ?? PlayerPosition.GetPlayerPos().position;

            private readonly Material _skybox = RenderSettings.skybox;
            private readonly LightmapsMode _lightmapsMode = LightmapSettings.lightmapsMode;
            private readonly LightmapData[] _lightmaps = LightmapSettings.lightmaps;
            private readonly HashSet<Scene> _scenes = new HashSet<Scene>();
            private readonly Vector3 _gravity = Physics.gravity;
            private readonly int _musicIndex = MusicPlayer.CurrentIndex;
            private readonly Dictionary<GameObject, bool> _gameObjects = new Dictionary<GameObject, bool>();
            private readonly Dictionary<Camera, (CameraClearFlags clearFlags, float farClipPlane)> _cameras =
                new Dictionary<Camera, (CameraClearFlags, float)>();

            public MapEnvironment(MapManager manager)
            {
                for (int i = 0; i < SceneManager.sceneCount; i++)
                {
                    var scene = SceneManager.GetSceneAt(i);
                    if (scene.isLoaded) _scenes.Add(scene);
                }

                CacheGameObject(GameObject.Find("Environment Objects"));
                CacheGameObject(Plugin.Instance.PipeToolGun);
                foreach (var zone in manager.zones)
                    CacheGameObject(zone);

                foreach (var camera in FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    _cameras.Add(camera, (camera.clearFlags, camera.farClipPlane));
            }

            private void CacheGameObject(GameObject gameObject)
            {
                if (gameObject != null) _gameObjects[gameObject] = gameObject.activeSelf;
            }

            public void HideGameObjects()
            {
                foreach (var gameObject in _gameObjects.Keys)
                    gameObject.SetActive(false);
            }

            public void Restore()
            {
                // Probe data stays with Unity's loaded scenes. The lightmap table is also
                // scene-dependent, so only restore the snapshot when its scenes still match.
                var loadedScenes = new HashSet<Scene>();
                for (int i = 0; i < SceneManager.sceneCount; i++)
                {
                    var scene = SceneManager.GetSceneAt(i);
                    if (scene.isLoaded) loadedScenes.Add(scene);
                }
                if (_scenes.SetEquals(loadedScenes))
                {
                    LightmapSettings.lightmaps = _lightmaps;
                    LightmapSettings.lightmapsMode = _lightmapsMode;
                }
                if (Scene == SceneManager.GetActiveScene())
                    RenderSettings.skybox = _skybox;

                Physics.gravity = _gravity;
                if (MusicPlayer.CurrentIndex != _musicIndex)
                    MusicPlayer.StopMusic();

                foreach (var entry in _cameras)
                {
                    if (entry.Key == null) continue;
                    entry.Key.clearFlags = entry.Value.clearFlags;
                    entry.Key.farClipPlane = entry.Value.farClipPlane;
                }

                foreach (var entry in _gameObjects)
                {
                    if (entry.Key != null) entry.Key.SetActive(entry.Value);
                }
            }
        }
    }

    public class PlayerPosition
    {
        public Vector3 position { get; set; }
        public Quaternion rotation { get; set; }

        public PlayerPosition(Vector3 position, Quaternion rotation)
        {
            this.position = position;
            this.rotation = rotation;
        }

        public static PlayerPosition Zero => new PlayerPosition(Vector3.zero, Quaternion.identity);

        public static PlayerPosition GetPlayerPos()
        {
            return new PlayerPosition(
                GorillaTagger.Instance.bodyCollider.transform.position,
                GorillaTagger.Instance.bodyCollider.transform.rotation
            );
        }
    }
}
