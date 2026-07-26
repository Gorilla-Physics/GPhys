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

using GPhys.Abstracts;
using System;
using System.Collections.Generic;
using System.Text;

namespace GPhys.Types.Maps
{
    public class GVatorRoom : GMap
    {
        public GVatorRoom() : base()
        {
        }

        public override string RoomSceneName => "gp_gv"; // gorillaphysics_gorillavator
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
