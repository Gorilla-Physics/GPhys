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
using GPhys.Types.Maps.GoldSrc;
using GPhys.Types.Objects.Insect;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

public static class RoachFixture
{
    private const string Key = "RoachFixture.Pending";

    public static void Begin()
    {
        SessionState.SetBool(Key, true);
        EditorApplication.EnterPlaymode();
    }

    [InitializeOnLoadMethod]
    private static void Listen()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Key, false)) return;
            SessionState.SetBool(Key, false);
            Verify();
        };
    }

    private static async void Verify()
    {
        try
        {
            const BindingFlags instancePrivate = BindingFlags.Instance | BindingFlags.NonPublic;
            var install = SteamGoldSrcMaps.Discover();
            var map = install.Maps.First(file => Path.GetFileNameWithoutExtension(file) == "c0a0");
            var bsp = GoldSrcBsp.Load(map, install.AssetDirectories(map));
            int offset = bsp.Surfaces.Select(face => face.LightOffset).Distinct()
                .Where(index => index >= 0 && index + 2 < bsp.Lighting.Length)
                .OrderByDescending(index => bsp.Lighting[index] + bsp.Lighting[index + 1] + bsp.Lighting[index + 2]).First();
            var atlas = new GoldSrcLightmaps(bsp);
            var region = atlas.Add(new GoldSrcBsp.GoldSrcSurface
            {
                LightOffset = offset,
                Styles = 0xffffff20,
                UV = new[] { Vector2.zero }
            });
            var light = new MapEntity { ["classname"] = "light", ["style"] = "32", ["pattern"] = "z" };
            atlas.SetLight(light, false);
            atlas.Upload(texture => texture);
            atlas.Refresh(0);
            var geometry = (GoldSrcGeometry)Activator.CreateInstance(typeof(GoldSrcGeometry), true);
            typeof(GoldSrcGeometry).GetProperty("Lightmaps", instancePrivate).SetValue(geometry, atlas);
            var lighting = geometry.Root.AddComponent<GoldSrcLighting>();
            lighting.Initialize(geometry);
            var mesh = new Mesh
            {
                vertices = new[] { new Vector3(-8, 0, -8), new Vector3(-8, 0, 8), new Vector3(8, 0, 8), new Vector3(8, 0, -8) },
                uv2 = Enumerable.Repeat(region.GetUv(Vector2.zero), 4).ToArray(),
                triangles = new[] { 0, 1, 2, 0, 2, 3 }
            };
            var floor = new GameObject("Lightmapped floor").AddComponent<MeshCollider>();
            floor.sharedMesh = mesh;
            geometry.ProbeFaces.Add(floor, new[] { region.Page, region.Page });
            var settings = NavMesh.GetSettingsByID(0);
            var sources = new List<NavMeshBuildSource>
            {
                new() { shape = NavMeshBuildSourceShape.Box, size = new Vector3(16, .2f, 16),
                    transform = Matrix4x4.Translate(Vector3.down * .1f) },
                new() { shape = NavMeshBuildSourceShape.ModifierBox, area = 1, size = new Vector3(2, 2, 5),
                    transform = Matrix4x4.identity }
            };
            var nav = NavMesh.AddNavMeshData(NavMeshBuilder.BuildNavMeshData(settings, sources,
                new Bounds(Vector3.zero, new Vector3(20, 4, 20)), Vector3.zero, Quaternion.identity));
            var actor = new GameObject("Roach");
            actor.transform.position = Vector3.left * 4f;
            var sphere = actor.AddComponent<SphereCollider>();
            sphere.radius = .08f;
            sphere.center = Vector3.up * .08f;
            var roach = actor.AddComponent<Roach>();
            roach.ConfigureMapLighting(lighting);
            var think = typeof(Roach).GetMethod("Think", instancePrivate);
            var setDestination = typeof(Roach).GetMethod("SetDestination", instancePrivate);
            Time.captureFramerate = 30;
            await Awaitable.NextFrameAsync();
            Physics.SyncTransforms();
            think.Invoke(roach, null);
            var agent = actor.GetComponent<NavMeshAgent>();
            bool any = NavMesh.SamplePosition(actor.transform.position, out var rawSample, 2f, NavMesh.AllAreas);
            var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
            bool filtered = NavMesh.SamplePosition(actor.transform.position, out var typedSample, 2f, filter);
            Require(agent && agent.isOnNavMesh, $"Roach failed to attach: agent type {agent.agentTypeID}, enabled {agent.enabled}, " +
                $"at {actor.transform.position}, nav type {settings.agentTypeID}, raw {any} {rawSample.position}, typed {filtered} {typedSample.position}.");
            Require((bool)setDestination.Invoke(roach, new object[] { Vector3.right * 4f }) && agent.path.corners.Length > 2,
                "Roach did not calculate a route around the blocked area.");
            roach.HandleForceChangeState("Bored");
            float x = actor.transform.position.x;
            for (int frame = 0; frame < 30; frame++) await Awaitable.NextFrameAsync();
            Require(actor.transform.position.x > x + .1f, "Roach did not follow the calculated route.");
            Require(lighting.TrySampleGroundBrightness(actor.transform.position, out float dark) && dark < .15f,
                "The light style did not start dark.");
            atlas.SetLight(light, true);
            atlas.Refresh(0);
            Require(lighting.TrySampleGroundBrightness(actor.transform.position, out float bright) && bright >= roach.brightLightThreshold,
                $"The live lightmap failed to brighten: {bright}.");
            UnityEngine.Random.InitState(15);
            for (int frame = 0; frame < 30; frame++)
            {
                think.Invoke(roach, null);
                await Awaitable.NextFrameAsync();
            }
            Require(roach.GetCurrentState() == "ScaredByLight" && agent.hasPath, "Roach did not flee the bright light while moving.");
            atlas.SetLight(light, false);
            atlas.Refresh(0);
            for (int frame = 0; frame < 12; frame++)
            {
                think.Invoke(roach, null);
                await Awaitable.NextFrameAsync();
            }
            Require(roach.GetCurrentState() != "ScaredByLight", "Roach stayed scared after the floor dimmed.");
            nav.Remove();
            Debug.Log("Roach verified: attached NavMeshAgent, routed around a blocked area, fled a brightened GoldSrc lightmap, settled after dimming.");
            EditorApplication.Exit(0);
        }
        catch (Exception error)
        {
            Debug.LogException(error);
            EditorApplication.Exit(1);
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
