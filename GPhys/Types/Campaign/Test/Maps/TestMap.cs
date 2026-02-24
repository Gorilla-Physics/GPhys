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
