using GPhys.Types.Abstracts;
using GPhys.Types.Campaign.Maps.Rooms;
using GPhys.Types.Campaign.Test.Maps.Rooms;
using System.Collections.Generic;

namespace GPhys.Types.Campaign.Maps
{
    public class XenMap : CampaignMap
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="TestMap"/> class.
        /// </summary>
        public XenMap() : base("xen_map", "Xen Map", 0, "xen_chapter", new List<CampaignMapRoom>() { new XenPart1(), new XenPart2() })
        { }
    }
}
