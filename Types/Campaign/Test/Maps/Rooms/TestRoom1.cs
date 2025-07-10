using GPhys.Types.Abstracts;
using System;
using System.Collections.Generic;
using System.Text;

namespace GPhys.Types.Campaign.Test.Maps.Rooms
{
    public class TestRoom1 : CampaignMapRoom
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="TestRoom1"/> class.
        /// </summary>
        public TestRoom1() : base("test_room_1", "Test Room 1", 0, "test_map")
        {
        }
    }
}
