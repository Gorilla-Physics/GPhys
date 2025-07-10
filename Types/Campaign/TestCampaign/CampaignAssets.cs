using GPhys.Types.Abstracts;
using GPhys.Types.Campaign.Test.Maps.Rooms;
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace GPhys.Types.Campaign.TestCampaign
{
    public static class CampaignAssets
    {
        // should i make it like this:
        // Dictionary<CampaignChapter, Dictionary<CampaignMap, Dictionary<CampaignMapRoom, GameObject>>>
        public readonly static Dictionary<CampaignMapRoom, GameObject> roomAssets = new Dictionary<CampaignMapRoom, GameObject>() { // Gameobject would be the room parent prefab
            { new TestRoom1(), GameObject.CreatePrimitive(PrimitiveType.Plane) }
        };
    }
}
