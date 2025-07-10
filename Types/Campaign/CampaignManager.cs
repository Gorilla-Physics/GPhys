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
        public CampaignChapter CurrentChapter { get; private set; } = null;
        public CampaignMap CurrentMap { get; private set; } = null;
        public CampaignMapRoom CurrentRoom { get; private set; } = null;
        public bool isInCampaignMode { get; private set; } = false;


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

            Instance.CurrentChapter = new TestChapter();
            Instance.CurrentMap = Instance.CurrentChapter.Maps[0];
            Instance.CurrentRoom = Instance.CurrentMap.Rooms[0];
            Instance.CurrentRoom.LoadRoom();

            Instance.isInCampaignMode = true;

            // then, we deload every gtag thingymajig

            var envObjects = GameObject.Find("Environment Objects/LocalObjects_Prefab");
            var triggerZones = GameObject.Find("Environment Objects/TriggerZones_Prefab");
            if (envObjects != null) envObjects.SetActive(false);
            if (triggerZones != null) triggerZones.SetActive(false);
        }
    }
}