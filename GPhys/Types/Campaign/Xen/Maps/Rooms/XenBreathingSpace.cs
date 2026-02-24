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
using GPhys.Types.Campaign;
using GPhys.Types.Campaign.Xen.Chapters;
using GPhys.Types.Campaign.Xen.Maps.Rooms;

using GPhys.Types.Campaign.Xen.Maps.Rooms;

using System.IO;
using System.Linq;
using UnityEngine;

namespace GPhys.Types.Campaign.Xen.Maps.Rooms
{
    public class XenBreathingSpace : CampaignMapRoom
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="TestRoom1"/> class.
        /// </summary>
        public XenBreathingSpace() : base("xen_breathing_space", "Xen Breathing Space", 0, "xen_bs")
        {
        }

        public override string RoomSceneName => Plugin.Instance.scenePaths.First(path => path.Contains("camp_xenbreathingspace"));
        public override string RoomSceneNameTrimmed => Path.GetFileNameWithoutExtension(RoomSceneName);

        protected override void OnRoomLoad()
        {
            Debug.Log("Xen Part 3 loaded.");

            VRGUI.Instance.ShowCaptionsText("Alone... not you alone... not you alone...", Color.brown, 8.55f, false);
            GlobalEffects.ScreenEffects.Instance.FlashScreen(8.55f, Color.black);
            _ = RunAfterDelay(8550, () => VRGUI.Instance.ShowChapterText("UNFORESEEN CONSEQUENCES", 6f));
        }

        protected override void OnRoomUnload()
        {
            // Plugin.Instance.createdObjects.ForEach(GameObject.Destroy); removing this for now, we need objects to be persistent across rooms.
        }
    }
}
