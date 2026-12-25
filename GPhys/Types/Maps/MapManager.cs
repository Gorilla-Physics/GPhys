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
using GPhys.Types.GameModes;
using GPhys.Types.Objects;
using GPhys.Types.Patches;
using GorillaLocomotion;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GPhys.Types.Maps
{
    public partial class MapManager : Singleton<MapManager>
    {
        public GMap CurrentMap { get; private set; } = null;

        public bool isInAMap { get; private set; } = false;

        public static bool IsInAMap() => Instance != null && Instance.isInAMap;

        private MapEnvironment _originalEnvironment;
        private bool _originalViewWhileArenaRuns;
        internal Vector3? OriginalLobbySpawn => _originalEnvironment?.SpawnPosition;
        private bool _changingMap;
        internal GMap LoadingMap { get; private set; }
        internal bool NavigationOwnedByMap => (LoadingMap ?? CurrentMap)?.HasOwnNavigation == true;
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
                Log.Info("[MapManager] Initialized MapManager.");
            }
            else
            {
                Log.Warn("[MapManager] Instance already exists, destroying duplicate.");
                Destroy(gameObject);
            }
        }

        public void Update()
        {
            if (!isInAMap || _changingMap) return;
            CurrentMap?.UpdateRoom();
        }

        public static void EnterMap(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return;
            var registered = FindMap(name);
            if (registered != null)
            {
                TryOpenMap(registered);
                return;
            }
            Type chapterType = Type.GetType(name);
            if (chapterType == null)
            {
                Log.Error($"[MapManager] Could not find chapter type with name {name}.");
                return;
            }
            EnterMap(chapterType);
        }


        public static void EnterMap(Type beginChapter)
        {
            var manager = Instance;
            if (manager == null)
            {
                Log.Error("[MapManager] MapManager instance is not initialized.");
                return;
            }
            if (manager.isInAMap || manager._changingMap || LoadingRoom.IsPresenting)
            {
                Log.Warn("[MapManager] Already in campaign mode.");
                return;
            }
            if (beginChapter == null || !typeof(GMap).IsAssignableFrom(beginChapter) || beginChapter.IsAbstract)
            {
                Log.Error("[MapManager] beginChapter must be a concrete GMap type.");
                return;
            }

            try
            {
                var map = (GMap)Activator.CreateInstance(beginChapter);
                manager.ChangeMap(map);
            }
            catch (Exception e)
            {
                Log.Error($"[MapManager] Could not create map '{beginChapter.FullName}': {e}");
            }
        }

        public static void LoadNewMap(GMap newRoom)
        {
            var manager = Instance;
            if (manager == null || !manager.isInAMap)
            {
                Log.Error("[MapManager] Not in campaign mode, cannot load new room.");
                return;
            }
            if (manager._changingMap) return;
            if (newRoom == null)
            {
                Log.Error("[MapManager] New room is null, cannot load.");
                return;
            }

            manager.ChangeMap(newRoom);
        }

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

        internal bool ShowOriginalMapWhileMonsterArenaRuns()
        {
            if (!CanChangeMap || CurrentMap is not MonsterArena arena ||
                _originalEnvironment is not { } original || !original.Scene.isLoaded || !GTPlayer.Instance) return false;
            if (_originalViewWhileArenaRuns) return true;
            if (!SceneManager.SetActiveScene(original.Scene)) return false;

            arena.RestorePlayerRigLighting();
            original.Restore();
            DynamicGI.UpdateEnvironment();
            _lightProbesDirty = true;
            Physics.SyncTransforms();
            TeleportPatch.TeleportGTPlayer(original.SpawnPosition, true);
            GTHealth.LastPlayerSpawnTime = Time.time;
            _originalViewWhileArenaRuns = true;
            return true;
        }

        private async void ChangeMap(GMap nextMap)
        {
            _changingMap = true;
            LoadingMap = nextMap;
            bool originalViewWasVisible = _originalViewWhileArenaRuns;
            bool alreadyInLobby = originalViewWasVisible && nextMap == null;
            _originalViewWhileArenaRuns = false;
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

                if (!alreadyInLobby)
                {
                    loadingRoom = await LoadingRoom.OpenAsync(nextMap?.RoomDisplayName ?? "Gorilla Tag",
                        nextMap == null ? "Returning to lobby" : "Loading scene");
                    if (loadingRoom == null) VRGUI.Instance.SetLoading(true);
                }

                if ((enteringCampaign || originalViewWasVisible) && nextMap != null)
                {
                    _originalEnvironment.HideGameObjects();
                    LambdaCacheSpawner.Instance.ClearAllCaches();
                }

                await UnloadRoomAsync(previousMap);
                if (nextMap == null)
                {
                    await RestoreOriginalMapAsync(loadingRoom, alreadyInLobby);
                }
                else
                {
                    loadingMap = nextMap;
                    Action<string> reportStatus = loadingRoom != null ? loadingRoom.SetStatus : null;
                    await nextMap.LoadRoomAsync(() =>
                    {
                        if (loadingRoom != null)
                            loadingRoom.RestoreView(keepClearFlags: true, rebuildNavigation: !nextMap.HasOwnNavigation);
                        CurrentMap = nextMap;
                        isInAMap = true;
                    }, reportStatus);
                }
            }
            catch (Exception e)
            {
                Log.Error($"[MapManager] Map transition failed: {e}");
                if (nextMap is GoldSrc.GoldSrcRoom goldSrc) goldSrc.DiscardPendingMusic();
                if (_originalEnvironment != null)
                {
                    try
                    {
                        CurrentMap = null;
                        isInAMap = false;
                        LoadingMap = null;
                        await UnloadRoomAsync(previousMap);
                        await UnloadRoomAsync(loadingMap);
                        await RestoreOriginalMapAsync(loadingRoom, alreadyInLobby);
                    }
                    catch (Exception restoreError)
                    {
                        Log.Error($"[MapManager] Could not restore the original map: {restoreError}");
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
                    Log.Error($"[MapManager] Could not unload the loading room: {closeError}");
                }
                finally
                {
                    VRGUI.Instance?.SetLoading(false);
                    _changingMap = false;
                    LoadingMap = null;
                    SourceDsp.SourceDspSystem.Current?.ResetRoom();
                    if (_exitRequested)
                    {
                        _exitRequested = false;
                        if (nextMap != null) ExitMap();
                    }
                }
            }
        }

        private async Task RestoreOriginalMapAsync(LoadingRoom loadingRoom, bool alreadyInLobby = false)
        {
            var original = _originalEnvironment;

            if (loadingRoom != null)
            {
                loadingRoom.RestoreView(rebuildNavigation: false);
                await loadingRoom.CloseAsync();
            }
            original.Restore();
            PathFinder.myCocksName = original.Scene.name;
            PathFinder.BakeOrLoadNavmesh(false);
            DynamicGI.UpdateEnvironment();
            _lightProbesDirty = true;

            isInAMap = false;
            _originalEnvironment = null;
            if (!alreadyInLobby)
            {
                TeleportPatch.TeleportGTPlayer(DeathMGR.GetNormalSpawnPosition() ?? original.SpawnPosition, true);
                GTHealth.LastPlayerSpawnTime = Time.time;
            }
            await Awaitable.FromAsyncOperation(Resources.UnloadUnusedAssets());
        }

        private Task UnloadRoomAsync(GMap room)
        {
            if (room == null || _originalEnvironment == null) return Task.CompletedTask;

            if (_originalEnvironment.Scene.IsValid() && _originalEnvironment.Scene.isLoaded)
                SceneManager.SetActiveScene(_originalEnvironment.Scene);

            return room.UnloadRoomAsync();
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
                    if (!scene.isLoaded) continue;
                    _scenes.Add(scene);
                    CacheGameObject(MapCubemapBaker.RootFor(scene));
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
                    if (gameObject) gameObject.SetActive(false);
            }

            public void Restore()
            {
                // probe data stays with unity's loaded scenes. the lightmap table is also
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
