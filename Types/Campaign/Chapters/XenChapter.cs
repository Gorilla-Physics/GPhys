using GPhys.Types.Abstracts;
using GPhys.Types.Campaign.Maps;
using GPhys.Types.Campaign.Test.Maps;
using System.Collections.Generic;

namespace GPhys.Types.Campaign.Chapters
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
