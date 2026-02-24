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
using System;
using System.Collections.Generic;
using System.Linq;

namespace GPhys.Abstracts
{
    /// <summary>
    /// Represents a map or scene within a campaign chapter.
    /// </summary>
    public abstract class CampaignMap
    {
        /// <summary>
        /// The unique identifier for the map.
        /// </summary>
        public string Id { get; }

        /// <summary>
        /// The display name of the map.
        /// </summary>
        public string Title { get; }

        /// <summary>
        /// The order of the map within the chapter.
        /// </summary>
        public int Order { get; }

        /// <summary>
        /// The identifier of the chapter this map belongs to.
        /// </summary>
        public string ChapterId { get; }

        /// <summary>
        /// The collection of rooms or areas within this map.
        /// </summary>
        public IReadOnlyList<CampaignMapRoom> Rooms { get; }

        /// <summary>
        /// Initializes a new instance of the <see cref="CampaignMap"/> class.
        /// </summary>
        /// <param name="id">Unique identifier for the map.</param>
        /// <param name="title">Display name of the map.</param>
        /// <param name="order">Order of the map within the chapter.</param>
        /// <param name="chapterId">Identifier of the chapter this map belongs to.</param>
        /// <param name="rooms">Collection of rooms or areas within this map.</param>
        protected CampaignMap(string id, string title, int order, string chapterId, IReadOnlyList<CampaignMapRoom> rooms)
        {
            Id = id ?? throw new ArgumentNullException(nameof(id));
            Title = title ?? throw new ArgumentNullException(nameof(title));
            Order = order;
            ChapterId = chapterId ?? throw new ArgumentNullException(nameof(chapterId));
            Rooms = rooms ?? throw new ArgumentNullException(nameof(rooms));
        }

        public void LoadRoom(int index)
        {
            if (index != 0) Rooms[index].UnloadRoom();
            Rooms[index].LoadRoom();
        }

        public CampaignMapRoom GetNextRoom()
        {
            var currentRoom = CampaignManager.Instance.CurrentRoom;
            var currentIndex = Rooms.ToList().IndexOf(currentRoom);
            if (currentIndex < 0 || currentIndex + 1 >= Rooms.Count)
            {
                return null; // No next room available
            }
            return Rooms[currentIndex + 1];
        }
    }
}
