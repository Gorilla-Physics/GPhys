using GPhys.Types.Abstracts;
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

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
