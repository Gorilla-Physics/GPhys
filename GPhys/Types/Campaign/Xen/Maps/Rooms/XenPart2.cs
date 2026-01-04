using GPhys;
using GPhys.Abstracts;

using GPhys.Abstracts;

using GPhys.Types;
using GPhys.Types.Campaign;
using GPhys.Types.Campaign.Xen.Chapters;
using GPhys.Types.Campaign.Xen.Maps.Rooms;

using GPhys.Types.Campaign.Xen.Maps.Rooms;

using System.IO;
using System.Linq;
using UnityEngine;

namespace GPhys.Types.Campaign.Xen.Maps.Rooms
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
        public override string RoomSceneNameTrimmed => Path.GetFileNameWithoutExtension(RoomSceneName);

        protected override void OnRoomLoad()
        {
            Debug.Log("Xen Part 2 loaded.");
            VRGUI.Instance.ShowCaptionsText("Win... you cannot win...", Color.brown, 5.48f, false);
        }

        protected override void OnRoomUnload()
        {
            // Plugin.Instance.createdObjects.ForEach(GameObject.Destroy); removing this for now, we need objects to be persistent across rooms.
        }
    }
}