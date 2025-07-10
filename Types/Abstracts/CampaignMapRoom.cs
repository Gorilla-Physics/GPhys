using GPhys.Types.Campaign.ABScripts;
using GPhys.Types.Patches;
using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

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
        /// The prefab parent which contains the room's assets.
        /// </summary>
        public abstract GameObject RoomPrefab { get; }

        /// <summary>
        /// The spawn position of the player when the room is loaded.
        /// </summary>
        public Vector3 spawnPos { get; }

        private GameObject _loadedPrefab;

        /// <summary>
        /// Called when the room is loaded. Used for tasks such as setting up entities, items, or other game elements specific to this room.
        /// </summary>
        protected abstract void OnRoomLoad();

        /// <summary>
        /// Called when the room is unloaded. Used for cleanup tasks such as removing entities, items, or other game elements specific to this room.
        /// </summary>
        protected abstract void OnRoomUnload();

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

        /// <summary>
        /// Loads the room's prefab and sets it up in the game world.
        /// </summary>
        public async void LoadRoom()
        {
            if (!_loadedPrefab)
            {
                _loadedPrefab = GameObject.Instantiate(RoomPrefab, Vector3.zero, Quaternion.identity);
            }
            else
            {
                _loadedPrefab.SetActive(true);
            }

            foreach (ActorData actor in _loadedPrefab.GetComponentsInChildren<ActorData>())
            {
                switch(actor.actorType)
                {
                    case ActorData.ActorType.PhysicObject:
                        int prefabIndex = Plugin.Instance.PhysicPrefabs.FindIndex(prefab => prefab.name == actor.poName);
                        if (prefabIndex >= 0)
                        {
                            Plugin.Instance.SpawnPhysicObject(Plugin.Instance.PhysicPrefabs[prefabIndex], actor.transform.position, Quaternion.identity);
                        }
                        break;
                    case ActorData.ActorType.PhysGun:
                        Plugin.Instance.SpawnPhysGun(actor.transform.position, Quaternion.identity);
                        break;
                    case ActorData.ActorType.Bomb:
                        Plugin.Instance.SpawnBomb(actor.transform.position, Quaternion.identity);
                        break;
                    case ActorData.ActorType.HeadCrab:
                        Plugin.Instance.SpawnHeadcrab(actor.transform.position, Quaternion.identity);
                        break;
                    case ActorData.ActorType.Houndeye:
                        Plugin.Instance.SpawnHoundeye(actor.transform.position, Quaternion.identity);
                        break;
                    case ActorData.ActorType.BullSquid:
                        Plugin.Instance.SpawnBullSquid(actor.transform.position, Quaternion.identity);
                        break;
                    case ActorData.ActorType.Airboat:
                        Plugin.Instance.SpawnAirboat(actor.transform.position, Quaternion.identity);
                        break;
                    case ActorData.ActorType.PetRock:
                        Plugin.Instance.SpawnPetRock(actor.transform.position, Quaternion.identity);
                        break;
                    case ActorData.ActorType.ScoutCar:
                        Plugin.Instance.SpawnScoutCar(actor.transform.position, Quaternion.identity);
                        break;
                    case ActorData.ActorType.Pistol:
                        Plugin.Instance.SpawnPistol(actor.transform.position, Quaternion.identity);
                        break;
                    case ActorData.ActorType.SCP173:
                        Plugin.Instance.SpawnSCP173(actor.transform.position, Quaternion.identity);
                        break;
                    case ActorData.ActorType.SCP096:
                        Plugin.Instance.SpawnSCP096(actor.transform.position, Quaternion.identity);
                        break;
                    case ActorData.ActorType.Magnet:
                        Plugin.Instance.SpawnMagnet(actor.transform.position, Quaternion.identity);
                        break;
                }
            }

            await Task.Delay(100);
            TeleportPatch.TeleportGTPlayer(spawnPos, true);

            OnRoomLoad();
        }

        /// <summary>
        /// Unloads the room.
        /// </summary>
        /// <param name="destroy">Deletes the room</param>
        public void UnloadRoom(bool destroy = false)
        {
            if (!_loadedPrefab) return;
            OnRoomUnload();
            if (destroy)
            {
                _loadedPrefab.Destroy();
                return;
            }

            _loadedPrefab.SetActive(false);
        }
    }
}
