using GPhys.Types.Abstracts;
using UnityEngine;

namespace GPhys.Types.Campaign.Maps.Rooms
{
    public class XenPart1 : CampaignMapRoom
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="TestRoom1"/> class.
        /// </summary>
        public XenPart1() : base("xen_part_1", "Xen Part 1", 0, "xen_map")
        {
        }

        public override string RoomSceneName => Plugin.Instance.scenePaths[1];
        public override string RoomSceneNameTrimmed => System.IO.Path.GetFileNameWithoutExtension(RoomSceneName);

        protected override void OnRoomLoad()
        {
            Debug.Log("Xen Part 1 loaded.");
        }

        protected override void OnRoomUnload()
        {
            // Plugin.Instance.createdObjects.ForEach(GameObject.Destroy); removing this for now, we need objects to be persistent across rooms.
        }
    }
}
