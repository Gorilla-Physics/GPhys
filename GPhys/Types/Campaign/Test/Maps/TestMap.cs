using GPhys.Abstracts;

using GPhys.Abstracts;

using GPhys.Types.Campaign.Test.Maps.Rooms;
using System.Collections.Generic;

namespace GPhys.Types.Campaign.Test.Maps
{
    public class TestMap : CampaignMap
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="TestMap"/> class.
        /// </summary>
        public TestMap() : base("test_map", "Test Map", 0, "test_chapter", new List<CampaignMapRoom>() { new TestRoom1(), new TestRoom2() })
        { }
    }
}