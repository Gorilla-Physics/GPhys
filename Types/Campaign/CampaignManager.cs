using GPhys.Types.Abstracts;
using GPhys.Types.Campaign.Test.Chapters;
using GPhys.Types.Campaign.Test.Maps.Rooms;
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

            new TestChapter().Maps[0].Rooms[0].LoadRoom();
        }
    }
}
