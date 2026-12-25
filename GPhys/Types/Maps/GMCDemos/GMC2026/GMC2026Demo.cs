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
using GPhys.Types.Objects.FlyingNPCs;
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;


namespace GPhys.Types.Maps.GMCDemos.GMC2026
{
    public class GMC2026Room : GMap
    {
        public GMC2026Room() : base()
        {
        }

        public override string RoomSceneName => "gp_gmc2026";
        public override string RoomSceneNameTrimmed => System.IO.Path.GetFileNameWithoutExtension(RoomSceneName);

        public Strider tuffStrider;

        protected override void OnRoomLoad()
        {
            Transform stSp = GameObject.Find("StriderSpawnPoint").transform;

            // strider goes on the StriderSpawnPoint, obviously
            tuffStrider = (Strider)Plugin.Instance.SpawnStrider(stSp.position, stSp.rotation, false);
            Transform boralisShootTarget = GameObject.Find("StriderShootPoint").transform;
            RunAfterDelay(5000, () => tuffStrider.SetCannonShootTarget(boralisShootTarget, () => {
                Transform borealisGibs = GameObject.Find("Ship").transform.GetChild(1);
                Transform borealis = GameObject.Find("Ship").transform.GetChild(0);

                borealisGibs.gameObject.SetActive(true);
                borealis.gameObject.SetActive(false);
                ExplosionLibrary.Instance.Explode("VisualGunshipDeath", boralisShootTarget);
                Rigidbody[] rigidbodies = borealisGibs.GetComponentsInChildren<Rigidbody>();
                for (int i = 0; i < rigidbodies.Length; i++)
                {
                    rigidbodies[i].AddExplosionForce(1000f, boralisShootTarget.position, 5f);

                    if(RandomInt(0, 5) == RandomInt(0, 5))
                        ExplosionLibrary.Instance.Explode("Default", rigidbodies[i].transform);
                }
                MusicPlayer.PlayMusic(98, false);
                tuffStrider.disableThinking = true;
            }));
        }

        protected override void OnRoomUnload()
        {
            // Plugin.Instance.createdObjects.ForEach(GameObject.Destroy); removing this for now, we need objects to be persistent across rooms.
        }
    }
    public class GMC2026Room1 : GMap
    {
        public GMC2026Room1() : base()
        {
        }

        public override string RoomSceneName => "gp_gmc2026-1";
        public override string RoomSceneNameTrimmed => System.IO.Path.GetFileNameWithoutExtension(RoomSceneName);

        protected override void OnRoomLoad()
        {

        }

        protected override void OnRoomUnload()
        {
            // Plugin.Instance.createdObjects.ForEach(GameObject.Destroy); removing this for now, we need objects to be persistent across rooms.
        }
    }
}
