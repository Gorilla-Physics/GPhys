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

using GPhys;
using GPhys.Abstracts;

using GPhys.Abstracts;
using GPhys.Types;
using GPhys.Types.Maps;
using GPhys.Types.Objects;
using GPhys.Types.Objects.FlyingNPCs;
using System.Collections;
using System.Linq;
using UnityEngine;

namespace GPhys.Types.Maps
{
    public class Uprising : GMap
    {
        public Uprising() : base()
        {
        }

        public override string RoomSceneName => Plugin.Instance.scenePaths.First(path => path.Contains("gp_uprising"));
        public override string RoomSceneNameTrimmed => System.IO.Path.GetFileNameWithoutExtension(RoomSceneName);
        public override Vector3 spawnPos => new Vector3(0.92f, 2.4f, -34.21f);

        public int StriderSpawns = 4;
        public int GunshipSpawns = 2;

        public PathCorner[] pathCorners;
        public PathTrack[] pathTrack;
        public PathTrack[] pathTrackAlt;

        protected override void OnRoomLoad()
        {
            pathCorners = new PathCorner[] 
            { 
                GameObject.Find("StriderPathcorner1").AddComponent<PathCorner>(),
                GameObject.Find("StriderPathcorner2").AddComponent<PathCorner>(),
                GameObject.Find("StriderPathcorner3").AddComponent<PathCorner>(),
                GameObject.Find("StriderPathcorner4").AddComponent<PathCorner>(),
                GameObject.Find("StriderPathcorner5").AddComponent<PathCorner>(),
            };
            pathTrack = new PathTrack[]
            {
                GameObject.Find("GunshipPoint1").AddComponent<PathTrack>(),
                GameObject.Find("GunshipPoint3").AddComponent<PathTrack>(),
            };
            pathTrackAlt = new PathTrack[]
            {
                GameObject.Find("GunshipPointAlt1").AddComponent<PathTrack>(),
                GameObject.Find("GunshipPointAlt3").AddComponent<PathTrack>(),
            };
            pathCorners[0].SetNextPathCorner(pathCorners[1]);
            pathCorners[1].SetNextPathCorner(pathCorners[2]);
            pathCorners[2].SetNextPathCorner(pathCorners[3]);
            pathCorners[3].SetNextPathCorner(pathCorners[4]);
            pathCorners[4].SetNextPathCorner(pathCorners[0]);
            pathTrack[0].m_pnext = pathTrack[1];
            pathTrackAlt[0].m_pnext = pathTrackAlt[1];
            pathTrack[1].m_OnPass.AddListener(() => GameObject.FindObjectsOfType<GunShip>().ForEach((g) => 
            { 
                if (g.pathTrack == pathTrack[2]) 
                { 
                    g.Destroy();
                } 
            }));
            pathTrackAlt[1].m_OnPass.AddListener(() => GameObject.FindObjectsOfType<GunShip>().ForEach((g) =>
            {
                if (g.pathTrack == pathTrackAlt[2])
                {
                    g.Destroy();
                }
            }));
            this.RunAfterDelay(5000, () => {
                MusicPlayer.PlayMusic(103, false);
                GPhys.Plugin.Instance.StartCoroutine(FightSequence1());
            });
        }

        public IEnumerator FightSequence1()
        {
            GPhys.Plugin.Instance.StartCoroutine(RandomGunships());
            for (int i = 0; i < StriderSpawns; i++)
            {
                yield return new WaitForSeconds(RandomFloat(10f, 20f));
                Strider s = (Strider)Plugin.Instance.SpawnStrider(pathCorners[0].transform.position, Quaternion.identity, false);
                s.SetPathCorner(pathCorners[1]);
            }
        }
        public IEnumerator RandomGunships()
        {
            for (int i = 0; i < GunshipSpawns; i++)
            {
                yield return new WaitForSeconds(Random.Range(10f, 20f));
                GunShip g = (GunShip)Plugin.Instance.SpawnGunship(pathTrack[0].transform.position, Quaternion.identity, false);
                if (Random.value > 0.5f)
                {
                    g.SetPathTrack(pathTrack[1]);
                }
                else
                {
                    g.SetPathTrack(pathTrackAlt[1]);
                }
            }
        }

        protected override void OnRoomUnload()
        {

        }
    }
}
