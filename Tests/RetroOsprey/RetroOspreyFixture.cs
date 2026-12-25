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
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using GPhys.Types.Objects;
using GPhys.Types.Maps.GoldSrc;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

public static class RetroOspreyFixture
{
    private const string Output = "RetroOspreyOutput";

    public static void Begin()
    {
        RetroBullsquidFixture.BuildFixtureBundle(Output);
        SessionState.SetBool(Output, true);
        EditorApplication.EnterPlaymode();
    }

    [InitializeOnLoadMethod]
    private static void Listen()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Output, false)) return;
            SessionState.SetBool(Output, false);
            Verify();
        };
    }

    private static async void Verify()
    {
        string output = Path.GetFullPath(Output);
        try
        {
            var plugin = GPhys.Plugin.Instance;
            plugin.NPCBundle = AssetBundle.LoadFromFile(Path.Combine(output, "gphys"));
            plugin.OspreyFixture = true;
            var gibs = plugin.LoadAllAssetsFromFolder<GameObject>(RetroOsprey.GibFolder);
            int sourcePieces = new[] { "body", "engine", "tail" }.Sum(family => AssetDatabase.LoadAssetAtPath<GameObject>(
                    $"Assets/BundledAssets/GPhys/Models/retroosprey/osprey_{family}_gibs.fbx")
                .GetComponentsInChildren<SkinnedMeshRenderer>(true).Count(renderer => renderer.sharedMesh));
            Require(gibs.Count == sourcePieces && gibs.All(gib => gib.GetComponent<Rigidbody>() &&
                gib.GetComponentsInChildren<MeshFilter>().Length == 1 && gib.GetComponentsInChildren<Collider>().Length == 1),
                "Expected one prefab, mesh, collider and rigidbody per imported debris piece.");
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.position = Vector3.down * .2f;
            floor.transform.localScale = new Vector3(55f, .4f, 55f);
            floor.GetComponent<Renderer>().material.color = new Color(.24f, .32f, .28f);
            var nav = NavMesh.AddNavMeshData(NavMeshBuilder.BuildNavMeshData(NavMesh.GetSettingsByID(0),
                new List<NavMeshBuildSource> { new() { shape = NavMeshBuildSourceShape.Box, size = Vector3.one,
                    transform = floor.transform.localToWorldMatrix } }, new Bounds(Vector3.zero, new Vector3(60, 8, 60)),
                Vector3.zero, Quaternion.identity));
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(38, -28, 0);
            sun.intensity = 2f;
            var listener = new GameObject("Fixture listener").AddComponent<AudioListener>();
            Time.captureFramerate = 30;
            await VerifyMapFlight();
            UnityEngine.Random.InitState(271);
            var osprey = plugin.SpawnRetroOsprey(Vector3.up * 8f, Quaternion.identity);
            Require(osprey && osprey.GetComponentInChildren<Animator>().runtimeAnimatorController.animationClips.Length > 0,
                "Missing packaged Osprey rig or animation.");
            var think = typeof(RetroOsprey).GetMethod("Think", BindingFlags.Instance | BindingFlags.NonPublic);
            var clear = typeof(RetroOsprey).GetMethod("CanDeployAtHeight", BindingFlags.Instance | BindingFlags.NonPublic);
            var obstacle = GameObject.CreatePrimitive(PrimitiveType.Cube);
            obstacle.transform.localScale = new Vector3(.1f, 1f, .2f);
            foreach (var direction in new[] { Vector3.left, Vector3.right, Vector3.forward, Vector3.back })
            {
                obstacle.transform.position = direction * .4f + Vector3.up * .65f;
                Physics.SyncTransforms();
                Require(!(bool)clear.Invoke(osprey, new object[] { Vector3.zero, 5f, null }), "Accepted a blocked cardinal ray.");
            }
            obstacle.SetActive(false);
            Physics.SyncTransforms();
            Require((bool)clear.Invoke(osprey, new object[] { Vector3.zero, 5f, null }), "Rejected a clear drop zone.");
            Time.captureFramerate = 30;
            using var frames = new GoldSrcCampaignVideo.Frames(Path.Combine(output, "frames"));
            using var audio = new RetroHoundeyeFixture.CaptureAudio(Path.Combine(output, "listener.wav"));
            await Awaitable.NextFrameAsync();
            int count = 0, recordings = 0, death = -1;
            HGrunt[] troops = Array.Empty<HGrunt>();
            for (int i = 0; i < 1200; i++)
            {
                if (osprey && !osprey.IsDead && i % 8 == 0) think.Invoke(osprey, null);
                if (i % 8 == 0)
                {
                    troops = UnityEngine.Object.FindObjectsByType<HGrunt>(FindObjectsSortMode.None);
                    count = Mathf.Max(count, troops.Length);
                }
                if (death < 0 && count >= 8)
                {
                    death = i;
                    osprey.TakeDamage(500f, GTHealth.DamageType.Bullet);
                    Require(osprey.IsDead, "The aircraft did not enter its crash state.");
                }
                if (osprey && (i < 240 || i % 2 == 0 || death >= 0))
                {
                    Vector3 look = Vector3.Lerp(osprey.transform.position, new Vector3(osprey.transform.position.x, 0f, osprey.transform.position.z), .38f);
                    Vector3 view = look + new Vector3(8f, 3f, -9f);
                    Quaternion rotation = Quaternion.LookRotation(look - view);
                    listener.transform.SetPositionAndRotation(view, rotation);
                    frames.Capture(view, rotation);
                    audio.Capture();
                    recordings++;
                }
                if (death >= 0 && !osprey) break;
                await Awaitable.NextFrameAsync();
            }
            Require(count >= 8 && !osprey && audio.HasSound && recordings > 120,
                $"Expected two squads, a crash and rotor audio. Troops: {count}; crash: {!osprey}; audio: {audio.HasSound}.");
            var fragments = UnityEngine.Object.FindObjectsByType<Rigidbody>(FindObjectsSortMode.None)
                .Where(body => body.name.StartsWith("RetroOsprey_")).ToArray();
            Require(fragments.Length == gibs.Count && fragments.All(body => body.linearVelocity.sqrMagnitude > 0f),
                $"The crash did not launch all {gibs.Count} independent gib bodies. Found {fragments.Length}.");
            audio.Dispose();
            nav.Remove();
            File.WriteAllText(Path.Combine(output, "result.txt"), "PASS");
            Debug.Log("Retro Osprey verified: four cardinal checks, repeated deployment and destruction.");
            EditorApplication.Exit(0);
        }
        catch (Exception failure)
        {
            File.WriteAllText(Path.Combine(output, "result.txt"), failure.ToString());
            Debug.LogException(failure);
            EditorApplication.Exit(1);
        }
    }

    private static async Awaitable VerifyMapFlight()
    {
        var plugin = GPhys.Plugin.Instance;
        var map = new GameObject("Fixture map I/O").AddComponent<GoldSrcEntityIO>();
        Vector3 start = new(-12f, 6f, 8f);
        var osprey = plugin.SpawnRetroOsprey(start, Quaternion.identity);
        var entity = new MapEntity { ["classname"] = "monster_osprey", ["targetname"] = "transport",
            ["spawnflags"] = "64", ["target"] = "approach", ["TriggerTarget"] = "transport_down", ["TriggerCondition"] = "4" };
        var actor = AddActor(entity, start);
        osprey.ConfigureMap(map, entity);
        actor.BindNpc(osprey);
        AddActor(new MapEntity { ["classname"] = "trigger_relay", ["targetname"] = "launch", ["target"] = "transport" }, start);
        AddActor(new MapEntity { ["classname"] = "path_corner", ["targetname"] = "approach",
            ["target"] = "drop", ["speed"] = "500" }, new Vector3(-7f, 6f, 8f));
        var drop = AddActor(new MapEntity { ["classname"] = "path_corner", ["targetname"] = "drop",
            ["target"] = "exit", ["speed"] = "0", ["message"] = "transport_arrived", ["spawnflags"] = "4" },
            new Vector3(-1f, 5f, 8f));
        AddActor(new MapEntity { ["classname"] = "path_corner", ["targetname"] = "exit",
            ["speed"] = "500" }, new Vector3(4f, 7f, 8f));
        AddOutput("transport_arrived");
        AddOutput("transport_down");

        var think = typeof(RetroOsprey).GetMethod("Think", BindingFlags.Instance | BindingFlags.NonPublic);
        for (int i = 0; i < 20; i++)
        {
            think.Invoke(osprey, null);
            await Awaitable.NextFrameAsync();
        }
        Require(!actor.IsOn && osprey.GetCurrentState() == "Waiting" && osprey.transform.position == start &&
            !osprey.GetComponent<AudioSource>().isPlaying, "Wait-for-trigger did not keep the authored Osprey idle.");
        map.Send("launch", GoldSrcUse.On, map.gameObject);
        Require(actor.IsOn, "The map relay did not activate the bound Osprey.");
        bool deployedBeforeExit = false;
        for (int i = 0; i < 600 && osprey.GetCurrentState() != "Holding"; i++)
        {
            if (i % 3 == 0) think.Invoke(osprey, null);
            if (osprey.GetCurrentState() == "Deploying" && map.IsGlobalOn("transport_arrived"))
                deployedBeforeExit = UnityEngine.Object.FindObjectsByType<HGrunt>(FindObjectsSortMode.None).Length > 0;
            await Awaitable.NextFrameAsync();
        }
        var squad = UnityEngine.Object.FindObjectsByType<HGrunt>(FindObjectsSortMode.None);
        Require(deployedBeforeExit && squad.Length == 4 && drop.Entity.Get("message").Length == 0 &&
            osprey.GetCurrentState() == "Holding" && Vector3.Distance(osprey.transform.position, new Vector3(4f, 7f, 8f)) < .35f,
            $"Route state {osprey.GetCurrentState()}, position {osprey.transform.position}, troops {squad.Length}, deployed on output {deployedBeforeExit}, message {drop.Entity.Get("message")}, output {map.IsGlobalOn("transport_arrived")}.");
        var redirect = new Vector3(9f, 7f, 8f);
        AddActor(new MapEntity { ["classname"] = "path_corner", ["targetname"] = "redirect", ["speed"] = "400" }, redirect);
        AddActor(new MapEntity { ["classname"] = "trigger_changetarget", ["targetname"] = "retask",
            ["target"] = "transport", ["m_iszNewTarget"] = "redirect" }, start);
        map.Send("retask", GoldSrcUse.On, map.gameObject);
        for (int i = 0; i < 150 && osprey.GetCurrentState() != "Holding"; i++)
        {
            if (i % 3 == 0) think.Invoke(osprey, null);
            await Awaitable.NextFrameAsync();
        }
        Require(Vector3.Distance(osprey.transform.position, redirect) < .35f, "trigger_changetarget did not redirect the Osprey.");
        osprey.TakeDamage(500f, GTHealth.DamageType.Bullet);
        Require(map.IsGlobalOn("transport_down"), "The bound Osprey did not fire its death output.");
        UnityEngine.Object.Destroy(osprey.gameObject);
        UnityEngine.Object.Destroy(actor.gameObject);
        UnityEngine.Object.Destroy(map.gameObject);
        foreach (var grunt in squad) UnityEngine.Object.Destroy(grunt.gameObject);
        await Awaitable.NextFrameAsync();
        Debug.Log("Retro Osprey map I/O verified: flag 64, relay activation, authored corners, deploy output, route end and NPC death output.");

        GoldSrcActor AddActor(MapEntity definition, Vector3 point)
        {
            var obj = new GameObject(definition.Get("targetname"));
            obj.transform.SetParent(map.transform);
            obj.transform.position = point;
            var result = obj.AddComponent<GoldSrcActor>();
            result.Configure(map, definition);
            return result;
        }

        void AddOutput(string name) => AddActor(new MapEntity { ["classname"] = "env_global",
            ["targetname"] = name, ["globalstate"] = name, ["triggermode"] = "1" }, start);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
