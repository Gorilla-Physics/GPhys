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

using GPhys.Abstracts;

using System;

namespace GPhys.Types.Campaign.Test.Maps.Rooms
{
    public class TestRoom2 : CampaignMapRoom
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="TestRoom2"/> class.
        /// </summary>
        public TestRoom2() : base("test_room_2", "Test Room 2", 1, "test_map")
        {
        }

        public override string RoomSceneName => throw new NotImplementedException();
        public override string RoomSceneNameTrimmed => throw new NotImplementedException();

        protected override void OnRoomLoad()
        {
            throw new NotImplementedException();
        }

        protected override void OnRoomUnload()
        {
            throw new NotImplementedException();
        }
    }
}
