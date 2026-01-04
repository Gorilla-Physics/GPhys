using GPhys.Abstracts;

using GPhys.Abstracts;

using GPhys.Types.Campaign.Test.Maps;
using System.Collections.Generic;

namespace GPhys.Types.Campaign.Test.Chapters
{
    public class TestChapter : CampaignChapter
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="TestChapter"/> class.
        /// </summary>
        public TestChapter() : base("test_chapter", "Test Chapter", 0, new List<CampaignMap>() { new TestMap() })
        { }
    }
}