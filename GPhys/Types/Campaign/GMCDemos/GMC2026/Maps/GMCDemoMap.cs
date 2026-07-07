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
using GPhys.Types.Campaign.GMC2026.Maps.Rooms;
using GPhys.Types.Campaign.GunshipDemo.Maps.Rooms;
using GPhys.Types.Campaign.Test.Maps.Rooms;
using System;
using System.Collections.Generic;
using System.Text;

namespace GPhys.Types.Campaign.GMC2026.Maps
{
    public class GMCDemoMap : CampaignMap
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="TestMap"/> class.
        /// </summary>
        public GMCDemoMap() : base("gmc_demo_map", "GS Map", 0, "gunship_demo", new List<CampaignMapRoom>() { new GMCDemoRoom() })
        { }
    }
}
