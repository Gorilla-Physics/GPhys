using System;
using System.Collections.Generic;
using System.Text;

namespace GPhys.Types.Abstracts
{
    /// <summary>
    /// Represents a room or area within a campaign map.
    /// </summary>
    public abstract class CampaignMapRoom
    {
        /// <summary>
        /// The unique identifier for the room.
        /// </summary>
        public string Id { get; }

        /// <summary>
        /// The display name of the room.
        /// </summary>
        public string Title { get; }

        /// <summary>
        /// The order of the room within the map.
        /// </summary>
        public int Order { get; }

        /// <summary>
        /// The identifier of the map this room belongs to.
        /// </summary>
        public string MapId { get; }

        /// <summary>
        /// Initializes a new instance of the <see cref="CampaignMapRoom"/> class.
        /// </summary>
        /// <param name="id">Unique identifier for the room.</param>
        /// <param name="title">Display name of the room.</param>
        /// <param name="order">Order of the room within the map.</param>
        /// <param name="mapId">Identifier of the map this room belongs to.</param>
        protected CampaignMapRoom(string id, string title, int order, string mapId)
        {
            Id = id ?? throw new ArgumentNullException(nameof(id));
            Title = title ?? throw new ArgumentNullException(nameof(title));
            Order = order;
            MapId = mapId ?? throw new ArgumentNullException(nameof(mapId));
        }
    }
}
