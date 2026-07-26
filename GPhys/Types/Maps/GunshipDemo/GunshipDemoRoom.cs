// GPhys - Gorilla Physics
// The experience Gorilla Tag was meant to be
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
using GPhys.Types.Maps.GunshipDemo;
using GPhys.Types.Maps.GunshipDemo;
using System.Linq;
using UnityEngine;

namespace GPhys.Types.Maps.GunshipDemo
{
    public class GunshipDemoRoom : GMap
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="TestRoom1"/> class.
        /// </summary>
        public GunshipDemoRoom() : base()
        {
        }

        public override string RoomSceneName => Plugin.Instance.scenePaths.First(path => path.Contains("gp_gunshipdemo"));
        public override string RoomSceneNameTrimmed => System.IO.Path.GetFileNameWithoutExtension(RoomSceneName);
        public override Vector3 spawnPos => new Vector3(0.31f, 5.06f, -0.08979177f);

        protected override void OnRoomLoad()
        {
        }

        protected override void OnRoomUnload()
        {

        }
    }
}
