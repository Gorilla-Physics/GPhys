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
