using GPhys.Types.Abstracts;
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GPhys.Types.Campaign.Test.Maps.Rooms
{
    public class TestRoom1 : CampaignMapRoom
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="TestRoom1"/> class.
        /// </summary>
        public TestRoom1() : base("test_room_1", "Test Room 1", 0, "test_map")
        {
        }

        public override string RoomSceneName => Plugin.Instance.scenePaths[0];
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
