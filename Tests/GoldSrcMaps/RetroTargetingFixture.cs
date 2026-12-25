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
using System.Linq;
using GPhys.Abstracts;
using GPhys.PhysNetwork;
using GPhys.Types;
using GPhys.Types.Objects;
using UnityEditor;
using UnityEngine;

public static class RetroTargetingFixture
{
    public static void Run()
    {
        var manager = new GlobalPlayerManager();
        GlobalPlayerManager.Instance = manager;
        var remote = AddRig("remote", new Vector3(0f, 1f, 5f));
        var second = AddRig("second", new Vector3(0f, 1f, 9f));
        var local = AddRig("local filtered rig", new Vector3(0f, 1f, 2f));
        local.isLocal = true;
        local.GetComponent<Collider>().enabled = false;
        var blocked = GameObject.CreatePrimitive(PrimitiveType.Cube);
        blocked.transform.SetPositionAndRotation(new Vector3(0f, 1f, 3.5f), Quaternion.identity);
        blocked.transform.localScale = new Vector3(3f, 3f, 1f);
        blocked.SetActive(false);

        foreach (Type type in new[] { typeof(RetroHeadcrab), typeof(RetroZombie), typeof(RetroBullsquid),
            typeof(RetroHoundeye), typeof(RetroISlave), typeof(RetroApache) })
        {
            var actor = new GameObject(type.Name);
            var npc = (GNPC)actor.AddComponent(type);
            Physics.SyncTransforms();
            Require(npc.Look() == remote.headMesh.transform, type.Name + " did not choose the nearer remote rig.");
            blocked.SetActive(true);
            Physics.SyncTransforms();
            Require(!npc.Look(), type.Name + " chose a remote rig through a wall.");
            blocked.SetActive(false);
            remote.gameObject.SetActive(false);
            Physics.SyncTransforms();
            Require(npc.Look() == second.headMesh.transform, type.Name + " did not skip an inactive rig.");
            remote.gameObject.SetActive(true);
            UnityEngine.Object.DestroyImmediate(actor);
        }

        Require(RetroPlayerTargets.DamageHit(remote.GetComponent<Collider>(), 7f, GTHealth.DamageType.Slash, "test") &&
            PhysNetworking.LastEvent.SequenceEqual(new[] { "harmplayer", "remote", "7", "test" }),
            "A body hit was not routed to the correct remote player.");
        Debug.Log("Retro targeting verified: six NPCs, nearest remote rig, local rig filter, cover, inactive rig, remote body hit.");

        VRRig AddRig(string id, Vector3 position)
        {
            var root = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            root.transform.position = position;
            var rig = root.AddComponent<VRRig>();
            rig.Creator = new FixturePlayer { UserId = id };
            rig.headMesh = new GameObject(id + " head");
            rig.headMesh.transform.SetParent(root.transform, false);
            manager.ActiveRigs.Add(rig);
            return rig;
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}

