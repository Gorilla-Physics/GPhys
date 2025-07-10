using GPhys.Types.Abstracts;
using GPhys.Types.Campaign.TestCampaign;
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

#if DEBUUG
        Rect windowRect = new Rect(20, 20, 120, 50);
        public void OnGUI() 
        {
            windowRect = GUI.Window(0, windowRect, DrawWindow, "Campaign Menu");
        }

        private void DrawWindow(int windowID)
        {
            if (GUI.Button(new Rect(10, 20, 100, 30), "Enter Campaign"))
            {
                EnterCampaignMode();
            }
            GUI.DragWindow(new Rect(0, 0, 10000, 10000));
        }
#endif
        /// <summary>
        /// Enters the campaign mode, loads the first room.
        /// </summary>
        public static void EnterCampaignMode()
        {
            if(Instance == null)
            {
                Debug.LogError("[CampaignManager] CampaignManager instance is not initialized.");
                return;
            }
            Debug.Log("[CampaignManager] Entering Campaign Mode...");

            // we will setup all maps from #Plugin and then load the first map
            // john will do this

            LoadRoom(CampaignAssets.roomAssets.Keys.First());
        }

        /// <summary>
        /// Loads a specific room in the campaign map.
        /// </summary>
        /// <param name="room">The selected room</param>
        public static void LoadRoom(CampaignMapRoom room) 
        {
            CampaignAssets.roomAssets.TryGetValue(room, out GameObject roomPrefab);
            var loadedRoom = Instantiate(roomPrefab, Vector3.one * 30, Quaternion.identity); // ill change this later

            Vector3 pos = loadedRoom.GetComponent<PlayerTpPos>() is PlayerTpPos tpPos ? tpPos.position : loadedRoom.transform.position; // Very readable
            TeleportPatch.TeleportGTPlayer(pos, true);
        }
    }
}
