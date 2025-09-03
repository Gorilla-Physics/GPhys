using GPhys.Types.Abstracts;
using System.IO;
using System.Linq;
using UnityEngine;

namespace GPhys.Types.Campaign.Maps.Rooms
{
    public class XenPart2 : CampaignMapRoom
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="TestRoom1"/> class.
        /// </summary>
        public XenPart2() : base("xen_part_2", "Xen Part 2", 1, "xen_beforegonarch")
        {
        }

        public override string RoomSceneName => Plugin.Instance.scenePaths.First(path => path.Contains("camp_xenbeforegonarch"));
        public override string RoomSceneNameTrimmed => System.IO.Path.GetFileNameWithoutExtension(RoomSceneName);

        protected override void OnRoomLoad()
        {
            Debug.Log("Xen Part 2 loaded.");
        }

        protected override void OnRoomUnload()
        {
            // Plugin.Instance.createdObjects.ForEach(GameObject.Destroy); removing this for now, we need objects to be persistent across rooms.
        }
    }
}
