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
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace GPhys.Abstracts
{
    /// <summary>
    /// Represents a campaign chapter similar to those in Half-Life 1 and 2.
    /// </summary>
    public abstract class CampaignChapter
    {
        /// <summary>
        /// The unique identifier for the chapter.
        /// </summary>
        public string Id { get; }

        /// <summary>
        /// The display name of the chapter.
        /// </summary>
        public string Title { get; }

        /// <summary>
        /// The order of the chapter in the campaign.
        /// </summary>
        public int Order { get; }

        /// <summary>
        /// The list of map names or scene identifiers associated with this chapter.
        /// </summary>
        public IReadOnlyList<CampaignMap> Maps { get; }

        /// <summary>
        /// Initializes a new instance of the <see cref="CampaignChapter"/> class.
        /// </summary>
        /// <param name="id">Unique identifier for the chapter.</param>
        /// <param name="title">Display name of the chapter.</param>
        /// <param name="order">Order of the chapter in the campaign.</param>
        /// <param name="maps">List of map or scene names in this chapter.</param>
        protected CampaignChapter(string id, string title, int order, IEnumerable<CampaignMap> maps)
        {
            Id = id ?? throw new ArgumentNullException(nameof(id));
            Title = title ?? throw new ArgumentNullException(nameof(title));
            Order = order;
            Maps = new ReadOnlyCollection<CampaignMap>(maps?.ToList() ?? throw new ArgumentNullException(nameof(maps)));
        }
    }
}
