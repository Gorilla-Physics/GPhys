using GPhys.Types.Abstracts;
using GPhys.Types.Campaign.Chapters;
using GPhys.Types.Campaign.Test.Chapters;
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

        private PlayerPosition playerPosition { get; set; } = PlayerPosition.Zero;

        public GameObject[] zones = {
            GameObject.Find("Environment Objects/LocalObjects_Prefab"),
            GameObject.Find("Environment Objects/TriggerZones_Prefab")
        };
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

        private static void ToggleZones()
        {
            foreach (var zone in Instance.zones)
            {
                if (zone != null)
                {
                    zone.SetActive(!zone.activeSelf);
                }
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

            Instance.playerPosition = PlayerPosition.GetPlayerPos();

            Instance.CurrentChapter = new XenChapter();
            Instance.CurrentMap = Instance.CurrentChapter.Maps[0];
            Instance.CurrentRoom = Instance.CurrentMap.Rooms[0];
            Instance.CurrentRoom.LoadRoom();

            GameObject.Find("Environment Objects/05Maze_PersistentObjects/").SetActive(false);
            GameObject.Find("ToolGunPipe_P(Clone)").SetActive(false);


            Instance.isInCampaignMode = true;

            ToggleZones();
        }

        /// <summary>
        /// Exits the campaign mode.
        /// </summary>
        public static void ExitCampaignMode()
        {
            if (!Instance.isInCampaignMode) return;

            Debug.Log("[CampaignManager] Exiting Campaign Mode...");

            ToggleZones();

            Instance.CurrentRoom.UnloadRoom(Instance.playerPosition, true); // we are completely exiting the campaign, of course we want to deload the entire scene.
            Instance.CurrentRoom = null;
            Instance.CurrentMap = null;
            Instance.CurrentChapter = null;
            Instance.isInCampaignMode = false;
        }
    }

    public class PlayerPosition
    {
        public Vector3 position { get; set; }
        public Quaternion rotation { get; set; }

        public PlayerPosition(Vector3 position, Quaternion rotation)
        {
            this.position = position;
            this.rotation = rotation;
        }

        public static PlayerPosition Zero => new PlayerPosition(Vector3.zero, Quaternion.identity);


        public static PlayerPosition GetPlayerPos()
        {
            return new PlayerPosition(
                GorillaTagger.Instance.bodyCollider.transform.position,
                GorillaTagger.Instance.bodyCollider.transform.rotation
            );
        }
    }
}