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

using GPhys.Abstracts;

using GPhys.Abstracts;

using GPhys.Types.Campaign.Test.Chapters;
using GPhys.Types.Campaign.Xen.Chapters;
using GPhys.Types.Objects;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace GPhys.Types.Campaign
{
    public class CampaignManager : Singleton<CampaignManager>
    {
        public CampaignChapter CurrentChapter { get; private set; } = null;
        public CampaignMap CurrentMap { get; private set; } = null;
        public CampaignMapRoom CurrentRoom { get; private set; } = null;
        public bool isInCampaignMode { get; private set; } = false;

        public static bool IsInCampaignMode() => Instance != null && Instance.isInCampaignMode;

        private PlayerPosition playerPosition { get; set; } = PlayerPosition.Zero;

        public GameObject[] zones = {
            GameObject.Find("Environment Objects/LocalObjects_Prefab"),
            GameObject.Find("Environment Objects/TriggerZones_Prefab")
        };

        public void Init()
        {
            if (Instance == null)
            {
                DontDestroyOnLoad(gameObject);
                Debug.Log("[CampaignManager] Initialized CampaignManager.");
            }
            else
            {
                Debug.LogWarning("[CampaignManager] Instance already exists, destroying duplicate.");
                Destroy(gameObject);
            }
        }

        public List<Gonarch.GonarchPatrolNode> GetGonarchPatrolNodes()
        {
            var patrolNodes = new List<Gonarch.GonarchPatrolNode>(10);
            string[][] names = {
                new[] { "p1point", "p1poin2", "p1point3", "p1point4", "p1point5" },
                new[] { "p2point", "p2point2", "p2point3", "p2point4", "p2point5" },
                new[] { "p3point" },
                new[] { "p4point" },
            };
            Gonarch.CampaignState[] states = {
                Gonarch.CampaignState.Phase1,
                Gonarch.CampaignState.Phase2,
                Gonarch.CampaignState.Phase3,
                Gonarch.CampaignState.Phase4,
            };

            for (int phase = 0; phase < names.Length; phase++)
            {
                var state = states[phase];
                var phaseNames = names[phase];
                for (int i = 0; i < phaseNames.Length; i++)
                {
                    var obj = GameObject.Find(phaseNames[i]);
                    if (obj == null) continue;
                    var node = new Gonarch.GonarchPatrolNode(obj.transform.position, state);
                    patrolNodes.Add(node);
                }
            }
            return patrolNodes;
        }

        public GameObject getSpookNodes(bool isSecond)
        {
            GameObject final = null;
            string name = isSecond ? "Spook2" : "Spook";
            var obj = GameObject.Find(name);
            if (obj == null)
            {
                Debug.LogWarning($"[CampaignManager] Could not find spook node with name {name}.");
            }
            else
            {
                Debug.Log($"[CampaignManager] Found spook node at position {obj.transform.position}.");
                final = obj;
            }
            return final;
        }

        // there is only 1 web node per state, so we can just return a dictionary of them
        public Dictionary<Gonarch.CampaignState, List<Gonarch.GonarchWebNode>> GetGonarchWebNodes()
        {
            var webNodes = new Dictionary<Gonarch.CampaignState, List<Gonarch.GonarchWebNode>>();
            string[][] names = {
                new[] { "p1webwall" },
                new[] { "p2webwall" },
                new[] { "p3webwall" },
                new[] { "p1webwall (1)" },
            };
            float[] health = {
                14600f,
                13000f,
                6000f,
                -1f,
            };

            Gonarch.CampaignState[] states = {
                Gonarch.CampaignState.Phase1,
                Gonarch.CampaignState.Phase2,
                Gonarch.CampaignState.Phase3,
                Gonarch.CampaignState.Phase4,
            };
            for (int phase = 0; phase < names.Length; phase++)
            {
                var state = states[phase];
                var phaseNames = names[phase];
                var nodesForState = new List<Gonarch.GonarchWebNode>();
                for (int i = 0; i < phaseNames.Length; i++)
                {
                    var obj = GameObject.Find(phaseNames[i]);
                    if (obj == null) continue;
                    var node = new Gonarch.GonarchWebNode(obj.transform.position, health[phase], obj, obj.transform.GetChild(0));
                    if (i == 2)
                    {
                        node.warpPosition = GameObject.Find("p4point").transform;
                    }
                    Debug.Log($"[CampaignManager] Found web node for state {state} at position {node.position} with health {node.healthNeededToScareGonarch}.");
                    nodesForState.Add(node);
                }
                webNodes[state] = nodesForState;
            }
            return webNodes;
        }

        public List<Gonarch.GonarchSpawnNode> GetSpawnNodes(Gonarch callingGonarch)
        {
            // thing starts with ActivatableThing, alien button nodes, 3 of them.
            var spawnNodes = new List<Gonarch.GonarchSpawnNode>(3);
            for (int i = 1; i <= 3; i++)
            {
                var obj = GameObject.Find($"ActivatableThing{i}");
                if (obj == null) continue;
                var node = obj.AddComponent<Gonarch.GonarchSpawnNode>();
                node.animator = obj.GetComponent<Animator>();
                node.parentGonarch = callingGonarch;
                node.finalNode = i == 3 ? true : false; // if the node (i) is 3, it's the final node.
                if (node.finalNode)
                {
                    node.OnButtonPress += () =>
                    {
                    };
                }
                spawnNodes.Add(node);
            }
            return spawnNodes;
        }

        public Transform findGonarchCamera() => GameObject.Find("TelleCameraPoint").transform; // this sucks :3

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

        public void Update()
        {
            if (!isInCampaignMode) return;
            // Update current room
            CurrentRoom?.UpdateRoom();
        }

        public static void EnterCampaignMode(string name)
        {
            Type chapterType = Type.GetType(name);
            if (chapterType == null)
            {
                Debug.LogError($"[CampaignManager] Could not find chapter type with name {name}.");
                return;
            }
            EnterCampaignMode(chapterType);
        }

        /// <summary>
        /// Enters the campaign mode, loads the first room.
        /// </summary>
        public static void EnterCampaignMode(Type beginChapter)
        {
            if (Instance == null)
            {
                Debug.LogError("[CampaignManager] CampaignManager instance is not initialized.");
                return;
            }
            if (Instance.isInCampaignMode)
            {
                Debug.LogWarning("[CampaignManager] Already in campaign mode.");
                return;
            }
            Debug.Log("[CampaignManager] Entering Campaign Mode...");

            Instance.playerPosition = PlayerPosition.GetPlayerPos();

            // Create instance using reflection
            if (!typeof(CampaignChapter).IsAssignableFrom(beginChapter))
            {
                Debug.LogError("[CampaignManager] beginChapter must inherit from Chapter.");
                return;
            }

            Instance.CurrentChapter = (CampaignChapter)Activator.CreateInstance(beginChapter);
            Instance.CurrentMap = Instance.CurrentChapter.Maps[0];
            Instance.CurrentRoom = Instance.CurrentMap.Rooms[0];
            Instance.CurrentRoom.LoadRoom();

            LambdaCacheSpawner.Instance.ClearAllCaches();

            GameObject.Find("Environment Objects/").SetActive(false);
            //  GameObject.Find("ToolGunPipe_P(Clone)").SetActive(false);

            Instance.isInCampaignMode = true;

            ToggleZones();
        }

        private static float _nextRoomAllowedTime = 0f;

        public static void ProgressToNextRoom()
        {
            if (!Instance.isInCampaignMode)
            {
                Debug.LogError("[CampaignManager] Not in campaign mode, cannot progress to next room.");
                return;
            }
            if (Instance.CurrentRoom == null)
            {
                Debug.LogError("[CampaignManager] Current room is null, cannot progress to next room.");
                return;
            }
            if (Time.time < _nextRoomAllowedTime)
            {
                Debug.LogWarning("[CampaignManager] Room progression is on cooldown.");
                return;
            }
            var nextRoom = Instance.CurrentMap.GetNextRoom();
            if (nextRoom == null)
            {
                Debug.LogError("[CampaignManager] No next room found, cannot progress to next room.");
                return;
            }
            _nextRoomAllowedTime = Time.time + 3f;
            LoadNewRoom(nextRoom);
        }

        public static void LoadNewRoom(CampaignMapRoom newRoom)
        {
            if (!Instance.isInCampaignMode)
            {
                Debug.LogError("[CampaignManager] Not in campaign mode, cannot load new room.");
                return;
            }
            if (newRoom == null)
            {
                Debug.LogError("[CampaignManager] New room is null, cannot load.");
                return;
            }
            if (Instance.CurrentRoom != null)
            {
                Instance.CurrentRoom.UnloadRoom(Instance.playerPosition, false);
            }
            Instance.CurrentRoom = newRoom;
            Instance.CurrentRoom.LoadRoom();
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
