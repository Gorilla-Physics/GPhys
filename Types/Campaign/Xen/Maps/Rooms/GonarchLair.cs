using GPhys;
using GPhys.Types;
using GPhys.Types.Abstracts;
using GPhys.Types.Campaign;
using GPhys.Types.Campaign.Xen.Chapters;
using GPhys.Types.Campaign.Xen.Maps.Rooms;
using GPhys.Types.Campaign.Xen.Maps.Rooms;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace GPhys.Types.Campaign.Xen.Maps.Rooms
{
    public class GonarchLair : CampaignMapRoom
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="TestRoom1"/> class.
        /// </summary>
        public GonarchLair() : base("gonarch_lair", "Gonarch's Lair", 0, "xen_map")
        {
        }

        public override string RoomSceneName => Plugin.Instance.scenePaths.First(path => path.Contains("camp_xengonarchlair"));
        public override string RoomSceneNameTrimmed => System.IO.Path.GetFileNameWithoutExtension(RoomSceneName);

        protected override void OnRoomLoad()
        {
            Debug.Log("Gonarch's Lair loaded.");
            VRGUI.Instance.ShowChapterText("GONARCH'S LAIR", 5f);
        }

        protected override void OnRoomUnload()
        {
            // Plugin.Instance.createdObjects.ForEach(GameObject.Destroy); removing this for now, we need objects to be persistent across rooms.
        }
    }
}
