using GPhys.Types.Abstracts;
using GPhys.Types.Campaign.Test.Maps.Rooms;
using System;
using System.Collections.Generic;
using System.Text;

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
