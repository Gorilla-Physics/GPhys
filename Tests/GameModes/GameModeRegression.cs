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

using System;
using System.IO;
using System.Linq;
using System.Reflection;
using GorillaNetworking;
using GPhys.PhysNetwork;
using GPhys.Types;
using GPhys.Types.GameModes;
using GPhys.Types.Maps;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

internal static class GameModeRegression
{
    private const string Root = "Assets/BundledAssets/GPhys/";
    private static string Output;
    private static readonly MethodInfo Tick = typeof(GameModeManager).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic);

    public static void Run()
    {
        Output = Path.GetFullPath("Captures");
        Directory.CreateDirectory(Output);
        try
        {
            GorillaComputer.instance = new GameObject("GorillaComputer").AddComponent<GorillaComputer>();
            var host = CreateManager();
            var entry = host.Modes.Single(item => item.Mode is CaptureTheFlag);
            var rules = (CaptureTheFlag)entry.Mode;
            VerifyRules(rules);
            VerifyMenu(host, entry);
            Spin(host);
            Spin(host);
            var state = PhysNetworking.Sent.Last(packet => packet[5] == "state");
            Require(state[2] == "host" && entry.Mode.isGameActive, "Host did not load and advertise an active match.");
            Require(GorillaComputer.instance.currentGameMode.Value == "GPHYS_CTF", "GorillaComputer did not select CTF.");
            var roomEnd = new[] { state[0], state[1], state[2], state[3], state[4], "end", "" };
            host.Leave(true);
            Require(GorillaComputer.instance.currentGameMode.Value == "CASUAL", "Leaving did not restore the native mode.");
            Object.DestroyImmediate(host.gameObject);

            NetworkSystem.Instance.LocalPlayer = new NetPlayer { UserId = "guest" };
            var guest = CreateManager();
            var guestEntry = guest.Modes.Single(item => item.Mode is CaptureTheFlag);
            guest.Select(guestEntry.Mode);
            PhysNetworking.Deliver(state);
            Require(MapManager.Instance.CurrentMap == null, "A host advertisement loaded the arena before opt-in.");
            guest.JoinMatch();
            PhysNetworking.Deliver(state);
            Spin(guest);
            Spin(guest);
            var inRoom = (string[])state.Clone();
            inRoom[6] = "100:1:" + state[6].Split(':')[2];
            PhysNetworking.Deliver(inRoom);
            Require(guestEntry.Mode.isGameActive && PhysNetworking.Sent.Any(packet => packet[5] == "ready"),
                "Client did not load, acknowledge, or enter the host match.");
            var invalid = (string[])roomEnd.Clone();
            invalid[1] = "wrong room";
            PhysNetworking.Deliver(invalid);
            Require(guestEntry.Mode.isGameActive, "A packet from another room ended the match.");
            PhysNetworking.Deliver(roomEnd);
            Require(!guestEntry.Mode.isGameActive && MapManager.Instance.CurrentMap == null, "Host end did not unload the guest arena.");

            var arena = new CaptureTheFlagArena();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            arena.Build(scene);
            var yard = scene.GetRootGameObjects().Single(obj => obj.name == "Switchyard");
            Require(yard.GetComponentsInChildren<BoxCollider>().Count(collider => collider.enabled) > 15 &&
                yard.transform.Find("Red flag") && yard.transform.Find("Blue flag"), "The arena geometry or flags are missing.");
            Require(GameModeManager.NativeRoomMode == "MODDED_CASUAL", "Native room mode read failed.");
            var camera = new GameObject("Map preview").AddComponent<Camera>();
            camera.transform.position = new Vector3(0, 47, -32);
            camera.transform.LookAt(Vector3.zero);
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.26f, .37f, .49f);
            ReadCamera(camera, "switchyard.png");
            MonsterNetworkRegression.Run(CreateManager, Spin, ReadCamera);
            MonsterFivePlayerVideo.Run(CreateManager, Spin, ReadCamera);
            File.WriteAllText("game-mode-result.txt", "PASS");
            EditorApplication.Exit(0);
        }
        catch (Exception error)
        {
            Debug.LogException(error);
            File.WriteAllText("game-mode-result.txt", error.ToString());
            EditorApplication.Exit(1);
        }
    }

    private static GameModeManager CreateManager()
    {
        var manager = new GameObject("Game modes").AddComponent<GameModeManager>();
        if (manager.Modes.Count == 0)
            typeof(GameModeManager).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(manager, null);
        return manager;
    }

    private static void Spin(GameModeManager manager) => Tick.Invoke(manager, null);

    private static void VerifyRules(CaptureTheFlag mode)
    {
        mode.AddMember("red", 0);
        mode.AddMember("blue", 0);
        mode.Advance(0, _ => true);
        var state = mode.MatchState;
        var red = state.Players.Single(player => player.Team == 1);
        var blue = state.Players.Single(player => player.Team == 2);
        red.Position = CaptureTheFlag.BlueBase;
        blue.Position = CaptureTheFlag.RedBase;
        mode.Advance(1, _ => true);
        Require(state.Red.Carrier == blue.Id && state.Blue.Carrier == red.Id, "Enemy flags were not picked up.");
        red.Position = CaptureTheFlag.RedBase;
        mode.Advance(2, _ => true);
        Require(state.RedScore == 0, "Captured while home flag was missing.");
        mode.Remove(blue.Id);
        Require(state.Red.Dropped, "Leaving did not drop the flag.");
        mode.AddMember("blue", 2);
        mode.Advance(3, _ => true);
        blue = state.Players.Single(player => player.Team == 2);
        Require(state.RedScore == 1 && !state.Red.Dropped, "Friendly return did not allow a capture.");
        for (int i = 0; i < 2; i++)
        {
            red.Position = CaptureTheFlag.BlueBase;
            mode.Advance(4 + i * 2, _ => true);
            red.Position = CaptureTheFlag.RedBase;
            mode.Advance(5 + i * 2, _ => true);
        }
        Require(state.Winner == 1 && state.RedScore == 3, "Three captures did not end the match.");
        var packed = mode.WriteState();
        mode.ResetMatch();
        Require(mode.ReadState(packed) && mode.MatchState.Winner == 1 && !mode.ReadState("invalid base64"),
            "Score/flag state failed serialization or accepted a malformed packet.");
        mode.ResetMatch();
    }

    private static void VerifyMenu(GameModeManager manager, GameModeManager.Entry entry)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "Prefabs/SpawnMenu_P.prefab");
        Require(prefab, "Missing SpawnMenu_P prefab.");
        var root = Object.Instantiate(prefab);
        var page = new SpawnMenuGameModePage(root.transform, manager.Modes, LoadIcon,
            item => manager.Select(item.Mode), () => manager.Selected, manager.HostMatch, manager.JoinMatch, () => manager.Leave(true),
            () => manager.CanHost && manager.CanStart, () => manager.CanJoin && manager.CanStart, () => manager.MenuStatus);
        page.SetVisible(true);
        foreach (var rootPage in root.transform.Find("Canvas/BaseUI").GetComponentsInChildren<RectTransform>(true))
            if (rootPage.parent == root.transform.Find("Canvas/BaseUI") && rootPage.name.EndsWith("Page") && rootPage.gameObject != page.Page)
                rootPage.gameObject.SetActive(false);
        Require(page.Tab.GetComponentInChildren<RawImage>(true)?.texture == LoadIcon("controller"), "The Game Modes tab icon is wrong.");
        var tile = page.Page.GetComponentsInChildren<Button>(true).Single(button => button.name == entry.Title);
        Require(tile.GetComponentInChildren<RawImage>(true)?.texture == LoadIcon("flag_red"), "The CTF icon is wrong.");
        var host = page.Page.GetComponentsInChildren<Button>(true).Single(button => button.name == "Host / Start");
        Require(!host.interactable, "Host was available with no selection.");
        tile.onClick.Invoke();
        Require(manager.Selected == entry && host.interactable, "Clicking the CTF tile did not enable hosting.");
        var camera = new GameObject("Menu preview").AddComponent<Camera>();
        var canvas = root.GetComponentInChildren<Canvas>(true);
        canvas.enabled = true;
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        canvas.transform.localScale = Vector3.one;
        var rect = (RectTransform)page.Page.transform;
        Canvas.ForceUpdateCanvases();
        camera.transform.position = rect.TransformPoint(rect.rect.center) + new Vector3(0f, 35f, -1000f);
        camera.orthographic = true;
        camera.orthographicSize = 535f;
        camera.nearClipPlane = 1f;
        camera.farClipPlane = 2000f;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Color.white;
        Canvas.ForceUpdateCanvases();
        ReadCamera(camera, "spawn-menu.png", 1220, 1070);
        host.onClick.Invoke();
        Object.DestroyImmediate(root);
        Object.DestroyImmediate(camera.gameObject);

        Texture2D LoadIcon(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "Icons/spawn/materials/icon16/" + name + ".png");
    }

    private static void ReadCamera(Camera camera, string file, int width = 1100, int height = 650)
    {
        var target = new RenderTexture(width, height, 24);
        var pixels = new Texture2D(width, height, TextureFormat.RGB24, false);
        camera.targetTexture = target;
        camera.Render();
        RenderTexture.active = target;
        pixels.ReadPixels(new Rect(0, 0, width, height), 0, 0);
        RenderTexture.active = null;
        camera.targetTexture = null;
        File.WriteAllBytes(Path.Combine(Output, file), pixels.EncodeToPNG());
        Object.DestroyImmediate(target);
        Object.DestroyImmediate(pixels);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
