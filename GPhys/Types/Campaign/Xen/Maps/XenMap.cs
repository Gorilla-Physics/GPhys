using GPhys;
using GPhys.Abstracts;

using GPhys.Abstracts;

using GPhys.Types;
using GPhys.Types.Campaign;
using GPhys.Types.Campaign.Test.Maps.Rooms;
using GPhys.Types.Campaign.Xen.Maps;

using GPhys.Types.Campaign.Xen.Maps;

using GPhys.Types.Campaign.Xen.Maps.Rooms;
using System.Collections.Generic;

namespace GPhys.Types.Campaign.Xen.Maps
{
    public class XenMap : CampaignMap
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="TestMap"/> class.
        /// </summary>
        public XenMap() : base("xen_map", "Xen Map", 0, "xen_chapter", new List<CampaignMapRoom>() { new XenPart1(), new XenPart2(), new GonarchLair(), new XenMines(), new XenLoper(), new XenInter() })
        { }
    }
}