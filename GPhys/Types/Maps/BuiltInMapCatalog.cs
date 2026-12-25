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
using GPhys.Abstracts;
using GPhys.Types.GameModes;
using GPhys.Types.GameModes;
using GPhys.Types.Maps.GMCDemos.GMC2026;
using GPhys.Types.Maps.GunshipDemo;
using GPhys.Types.Maps.Xen;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GPhys.Types.Maps
{
    internal static class BuiltInMapCatalog
    {
        internal static List<MapItem> Create() => new()
        {
            Room<TechDemoRoom>("Tech Demo", "gp_techdemo", "Demos"),
          //  new("Switchyard", typeof(CaptureTheFlagArena), null, "Capture the Flag", CaptureTheFlagArena.SceneId,
           //     () => new CaptureTheFlagArena(), () => true),
            //Scene("Construct", "gp_construct", "Sandbox"),
           // Room<XenPart1>("Xen", "camp_xenintro", "Xen Campaign"),
            Room<GunshipDemoRoom>("Gunship Demo", "gp_gunshipdemo", "Demos"),
            Room<FirstImpression>("First Impression", "firstimpression", "Demos"),
           // Room<Uprising>("Uprising", "gp_uprising", "Demos"),
          //  Room<GVatorRoom>("Gorillavator", "gp_gv", "Demos"),
            Room<GMC2026Room>("GMC 2026", "gp_gmc2026", "Demos"),
            Room<GMC2026Room1>("GMC 2026 p2", "gp_gmc2026-1", "Demos"),
        //    Scene("GMC 2026 — River Crossing", "gp_gmc2026-2-dvs", "Demos"),
            //Scene("Sandbox", "gp_sandbox", "Sandbox"),
           // Scene("Deathmatch", "gp_deathmatch", "Sandbox"),
         //   Room<CascadeArena>("Cascade", "gp_cascade", "Sandbox"),
          //  new("Switchyard", typeof(CaptureTheFlagArena), null, "Game Modes", CaptureTheFlagArena.SceneId,
              //  () => new CaptureTheFlagArena(), () => true),
            Generated<MonsterFacilityArena>("Facility", "gp_monster_0", "Be The Monster"),
            Generated<MonsterMeatCavesArena>("Meat Caves", "gp_monster_1", "Be The Monster"),
            Generated<MonsterBackroomsArena>("Backrooms", "gp_monster_2", "Be The Monster"),
            /*Scene("Strider Fight", "gp_striderfight", "Demos"),
            Scene("Mossman Test", "gp_mossman", "Test Rooms"),
            Scene("Scaling Test", "gp_scaling", "Test Rooms"),
            Scene("Campaign Test Room", "camp_testroom", "Test Rooms"),
            Room<XenPart2>("Xen — Approach to Gonarch", "camp_xenbeforegonarch", "Xen Campaign"),
            Room<GonarchLair>("Gonarch’s Lair", "camp_xengonarchlair", "Xen Campaign"),
            Room<XenMines>("Xen Mines", "camp_xenmines", "Xen Campaign"),
            Room<XenBreathingSpace>("Breathing Space", "camp_xenbreathingspace", "Xen Campaign"),
            Room<XenLoper>("Interloper", "camp_xenloper", "Xen Campaign"),
            Room<Factories>("Interloper Factories", "camp_interloperfactories", "Xen Campaign"),
            Room<XenInter>("Xen — Finale", "camp_xeninter", "Xen Campaign"),*/
        };

        private static MapItem Room<T>(string title, string scene, string collection) where T : GMap, new() =>
            new(title, typeof(T), null, collection, scene, () => new T());

        private static MapItem Generated<T>(string title, string scene, string collection) where T : GMap, new() =>
            new(title, typeof(T), null, collection, scene, () => new T(), () => true);

        private static MapItem Scene(string title, string scene, string collection) =>
            new(title, null, null, collection, scene, () => new SceneMap(title, scene));

        public class SceneMap : GMap
        {
            private readonly string title, scene;

            internal SceneMap(string title, string scene)
            {
                this.title = title;
                this.scene = scene;
            }

            public override string RoomSceneName => Array.Find(Plugin.Instance.scenePaths ?? Array.Empty<string>(),
                path => Path.GetFileNameWithoutExtension(path).Equals(scene, StringComparison.OrdinalIgnoreCase)) ?? scene;
            public override string RoomSceneNameTrimmed => scene;
            public override string RoomDisplayName => title;

            protected override Vector3 GetSpawnPosition(Scene loadedScene)
            {
                foreach (var root in loadedScene.GetRootGameObjects())
                {
                    foreach (var transform in root.GetComponentsInChildren<Transform>())
                    {
                        if (transform.name is "PlayerSpawn" or "PlayerStart" or "info_player_start" or "info_player_deathmatch")
                            return transform.position;
                    }
                }

                if (loadedScene.GetPhysicsScene().Raycast(new Vector3(0f, 100f, 0f), Vector3.down, out var ground,
                    200f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && ground.collider.gameObject.scene == loadedScene)
                    return ground.point + Vector3.up * 1.5f;

                return Vector3.up * 2f;
            }

            protected override void OnRoomLoad() { }
            protected override void OnRoomUnload() { }
        }
    }
}
