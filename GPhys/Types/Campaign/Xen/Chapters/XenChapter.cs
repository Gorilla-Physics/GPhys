using GPhys;
using GPhys.Abstracts;

using GPhys.Abstracts;

using GPhys.Types;
using GPhys.Types.Campaign;
using GPhys.Types.Campaign.Test.Maps;
using GPhys.Types.Campaign.Xen.Chapters;

using GPhys.Types.Campaign.Xen.Chapters;

using GPhys.Types.Campaign.Xen.Maps;
using System.Collections.Generic;

namespace GPhys.Types.Campaign.Xen.Chapters
{
    public class XenChapter : CampaignChapter
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="TestChapter"/> class.
        /// </summary>
        public XenChapter() : base("xen_chapter", "Xen Chapter", 0, new List<CampaignMap>() { new XenMap() })
        { }
    }
}