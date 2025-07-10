using GPhys.Types.Abstracts;
using GPhys.Types.Patches;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace GPhys.Types.Campaign
{
    public class CampaignManager : MonoBehaviour
    {
        public static CampaignManager Instance { get; private set; }

        public void Init()
        {
            if (Instance == null)
            {
                Instance = this;
                DontDestroyOnLoad(gameObject);
                Debug.Log("[CampaignManager] Initialized CampaignManager.");
            }
            else
            {
                Debug.LogWarning("[CampaignManager] Instance already exists, destroying duplicate.");
                Destroy(gameObject);
            }

            // TODO: Add init code
        }

        /// <summary>
        /// Enters the campaign mode, loads the first room.
        /// </summary>
        public static void EnterCampaignMode()
        {
            if (Instance == null)
            {
                Debug.LogError("[CampaignManager] CampaignManager instance is not initialized.");
                return;
            }
            Debug.Log("[CampaignManager] Entering Campaign Mode...");

            // we will setup all maps from #Plugin and then load the first map
            // john will do this

            LoadRoom(CampaignAssets.roomAssets.Keys.First());


            // Now, lets deload the main map. (Hopefully gorilla tag wont mind this, surely they wont!)
            
        }

        /// <summary>
        /// Loads a specific room in the campaign map.
        /// </summary>
        /// <param name="room">The selected room</param>
        public static void LoadRoom(CampaignMapRoom room) // Right now at 0 0 0 there is a plane but that is because its being instantiated, this will be fixed when the plane is replaced with a prefab
        {
            CampaignAssets.roomAssets.TryGetValue(room, out GameObject roomPrefab);
            var loadedRoom = Instantiate(roomPrefab, Vector3.one * 30, Quaternion.identity);

            Vector3 pos;
            if (loadedRoom.TryGetComponent<PlayerTpPos>(out var tpPosComponent))
            {
                pos = tpPosComponent.position;
            }
            else
            {
                var spawnTransform = loadedRoom.transform.Find("spawnPos"); // saves me the headache  
                pos = spawnTransform != null ? spawnTransform.position : loadedRoom.transform.position;
            }

            TeleportPatch.TeleportGTPlayer(pos, true);
        }
    }
}
