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
using System;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace GPhys.Types.Maps
{
    internal sealed class LoadingRoom : MonoBehaviour
    {
        private const string BundleName = "gphys_loading";
       // private const string LogoBundleName = "gphys_loading_logo";
        private static Task<AssetBundle> bundleTask;
        internal static bool IsPresenting { get; private set; }

        private Scene scene;
        private Camera playerCamera;
        private int originalCameraMask;
        private CameraClearFlags originalClearFlags;
        private Color originalBackgroundColor;
        private GameObject skyDome;
        private Vector3 returnPosition;
        private Quaternion returnRotation;
        private bool viewActive;
        private Text status;

        internal static bool IsLoadingScene(Scene candidate) => candidate.name == BundleName;

        internal static void BuildWithoutLoadingRoomColliders(Action build)
        {
            var loadingScene = SceneManager.GetSceneByName(BundleName);
            if (!loadingScene.isLoaded)
            {
                build();
                return;
            }

            var activeColliders = new System.Collections.Generic.List<Collider>();
            foreach (var root in loadingScene.GetRootGameObjects())
            {
                foreach (var collider in root.GetComponentsInChildren<Collider>())
                {
                    if (!collider.enabled) continue;
                    activeColliders.Add(collider);
                    collider.enabled = false;
                }
            }
            try
            {
                build();
            }
            finally
            {
                foreach (var collider in activeColliders) collider.enabled = true;
            }
        }

        internal static async Task<LoadingRoom> OpenAsync(string title, string message)
        {
            if (IsPresenting) return null;
            IsPresenting = true;
            Scene loadedScene = default;
            LoadingRoom room = null;
            try
            {
                if (bundleTask == null) bundleTask = LoadBundleAsync(BundleName);
                AssetBundle bundle = await bundleTask;
                if (bundle == null)
                {
                    bundleTask = null;
                    return null;
                }

                string[] scenePaths = bundle.GetAllScenePaths();
                if (scenePaths.Length != 1)
                    throw new InvalidOperationException("The loading bundle must contain one scene.");

                var load = SceneManager.LoadSceneAsync(scenePaths[0], LoadSceneMode.Additive);
                if (load == null) throw new InvalidOperationException("Could not start loading the loading room.");
                await Awaitable.FromAsyncOperation(load);

                loadedScene = SceneManager.GetSceneByPath(scenePaths[0]);
                if (!loadedScene.IsValid() || !loadedScene.isLoaded)
                    throw new InvalidOperationException("The loading room scene did not load.");

                foreach (var root in loadedScene.GetRootGameObjects())
                {
                    if (root.name != "LoadingRoom") continue;
                    room = root.AddComponent<LoadingRoom>();
                    room.Enter(loadedScene, title, message, null);
                    return room;
                }

                throw new InvalidOperationException("The loading scene has no LoadingRoom root.");
            }
            catch (Exception ex)
            {
                if (bundleTask != null && bundleTask.IsFaulted) bundleTask = null;
                Debug.LogWarning($"[LoadingRoom] {ex.Message}");
                if (room != null)
                    await room.CloseAsync(returnToStart: true);
                else if (loadedScene.IsValid() && loadedScene.isLoaded)
                {
                    var unload = SceneManager.UnloadSceneAsync(loadedScene);
                    if (unload != null) await Awaitable.FromAsyncOperation(unload);
                }
                return null;
            }
            finally
            {
                IsPresenting = room != null && room.viewActive;
            }
        }

        private static async Task<AssetBundle> LoadBundleAsync(string name)
        {
            using var request = UnityWebRequestAssetBundle.GetAssetBundle(Plugin.Instance.buildType.bundleURL + name);
            request.timeout = 10;
            try
            {
                await request.SendWebRequest();
            }
            catch (InvalidOperationException ex)
            {
                Debug.LogWarning($"[LoadingRoom] Could not request '{name}': {ex.Message}");
                return null;
            }
            if (request.result == UnityWebRequest.Result.Success)
                return DownloadHandlerAssetBundle.GetContent(request);

            Debug.LogWarning($"[LoadingRoom] Could not load '{name}': {request.error}");
            return null;
        }

        private void Enter(Scene loadedScene, string title, string message, Texture2D logo)
        {
            scene = loadedScene;
            Transform spawn = transform.Find("PlayerSpawn");
            Transform visuals = transform.Find("Visuals");
            playerCamera = Camera.main;
            int loadingLayer = LayerMask.NameToLayer("MetaReportScreen");
            if (spawn == null || visuals == null || playerCamera == null || loadingLayer < 0)
                throw new InvalidOperationException("The loading room requires a spawn, visuals, and the player camera.");

            originalCameraMask = playerCamera.cullingMask;
            originalClearFlags = playerCamera.clearFlags;
            originalBackgroundColor = playerCamera.backgroundColor;
            var player = GTPlayer.Instance;
            returnPosition = player.transform.position;
            returnRotation = player.transform.rotation;

            foreach (var item in visuals.GetComponentsInChildren<Transform>(true))
                item.gameObject.layer = loadingLayer;

            var destination = visuals.Find("Sign/Destination").GetComponent<Text>();
            status = visuals.Find("Sign/Status").GetComponent<Text>();
            /*var logoImage = visuals.Find("Sign/Logo Placeholder").GetComponent<RawImage>();
            logoImage.texture = logo;
            logoImage.enabled = logo != null;*/
            destination.text = title;
            SetStatus(message);

            viewActive = true;
            playerCamera.cullingMask = 1 << loadingLayer;
            playerCamera.backgroundColor = Color.black;
            playerCamera.clearFlags = CameraClearFlags.SolidColor;
            skyDome = visuals.Find("Sky Dome")?.gameObject;
            player.TeleportTo(spawn.position + new Vector3(0, 2.5f, 0), spawn.rotation, false);
            // make player look at the sign
            Quaternion q = Quaternion.LookRotation(visuals.Find("Sign").position - GTPlayer.Instance.turnParent.transform.position);
            // only left and right rotation, no up and down
            GTPlayer.Instance.turnParent.transform.rotation = Quaternion.Euler(0, q.eulerAngles.y, 0);
        }

        internal void SetStatus(string message)
        {
            if (status != null) status.text = message;
        }

        internal void RestoreView(bool returnToStart = false, bool keepClearFlags = false)
        {
            if (!viewActive) return;
            viewActive = false;
            IsPresenting = false;
            if (skyDome != null) skyDome.SetActive(false);
            if (playerCamera != null)
            {
                playerCamera.cullingMask = originalCameraMask;
                playerCamera.backgroundColor = originalBackgroundColor;
                if (!keepClearFlags)
                    playerCamera.clearFlags = originalClearFlags;
            }
            if (returnToStart)
                GTPlayer.Instance.TeleportTo(returnPosition, returnRotation, false);

            PathFinder.BakeOrLoadNavmesh(false);
        }

        internal async Task CloseAsync(bool returnToStart = false)
        {
            RestoreView(returnToStart);
            if (scene.IsValid() && scene.isLoaded)
            {
                var unload = SceneManager.UnloadSceneAsync(scene);
                if (unload != null) await Awaitable.FromAsyncOperation(unload);
            }
        }

        private void OnDestroy() => RestoreView(returnToStart: true);
    }
}
