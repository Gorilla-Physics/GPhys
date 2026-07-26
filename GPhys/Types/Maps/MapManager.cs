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
using GPhys.Types.Objects;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace GPhys.Types.Maps
{
    public class MapManager : Singleton<MapManager>
    {
        public GMap CurrentMap { get; private set; } = null;
        public static Dictionary<string, Type> _gmapLookup;

        public bool isInAMap { get; private set; } = false;

        public static bool IsInAMap() => Instance != null && Instance.isInAMap;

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
                Debug.Log("[MapManager] Initialized MapManager.");
            }
            else
            {
                Debug.LogWarning("[MapManager] Instance already exists, destroying duplicate.");
                Destroy(gameObject);
            }
        }
        public static void RegisterMap<T>() where T : GMap, new()
        {
            var instance = new T();
            _gmapLookup[instance.RoomSceneName] = typeof(T);
            if (!string.IsNullOrEmpty(instance.RoomSceneNameTrimmed))
            {
                _gmapLookup[instance.RoomSceneNameTrimmed] = typeof(T);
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
                Debug.LogWarning($"[MapManager] Could not find spook node with name {name}.");
            }
            else
            {
                Debug.Log($"[MapManager] Found spook node at position {obj.transform.position}.");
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
                    Debug.Log($"[MapManager] Found web node for state {state} at position {node.position} with health {node.healthNeededToScareGonarch}.");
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
            if (!isInAMap) return;
            // Update current room
            CurrentMap?.UpdateRoom();
        }

        public static void EnterMap(string name)
        {
            Type chapterType = Type.GetType(name);
            if (chapterType == null)
            {
                Debug.LogError($"[MapManager] Could not find chapter type with name {name}.");
                return;
            }
            EnterMap(chapterType);
        }


        public static void EnterMap(Type beginChapter)
        {
            if (Instance == null)
            {
                Debug.LogError("[MapManager] MapManager instance is not initialized.");
                return;
            }
            if (Instance.isInAMap)
            {
                Debug.LogWarning("[MapManager] Already in campaign mode.");
                return;
            }
            Debug.Log("[MapManager] Entering Campaign Mode...");

            Instance.playerPosition = PlayerPosition.GetPlayerPos();

            if (!typeof(GMap).IsAssignableFrom(beginChapter))
            {
                Debug.LogError("[MapManager] beginChapter must inherit from Chapter.");
                return;
            }

            Instance.CurrentMap = (GMap)Activator.CreateInstance(beginChapter);
            Instance.CurrentMap.LoadRoom();

            LambdaCacheSpawner.Instance.ClearAllCaches();

            GameObject.Find("Environment Objects/").SetActive(false);
            Plugin.Instance.PipeToolGun.SetActive(false);

            Instance.isInAMap = true;

            ToggleZones();
        }
        public static void LoadNewMap(GMap newRoom)
        {
            if (!Instance.isInAMap)
            {
                Debug.LogError("[MapManager] Not in campaign mode, cannot load new room.");
                return;
            }
            if (newRoom == null)
            {
                Debug.LogError("[MapManager] New room is null, cannot load.");
                return;
            }
            if (Instance.CurrentMap != null)
            {
                Instance.CurrentMap.UnloadRoom(Instance.playerPosition, false);
            }
            Instance.CurrentMap = newRoom;
            Instance.CurrentMap.LoadRoom();
        }

        /// <summary>
        /// Exits the campaign mode.
        /// </summary>
        public static void ExitMap()
        {
            if (!Instance.isInAMap) return;

            Debug.Log("[MapManager] Exiting Campaign Mode...");

            ToggleZones();

            Instance.CurrentMap.UnloadRoom(Instance.playerPosition, true); // we are completely exiting the campaign, of course we want to deload the entire scene.
            Instance.CurrentMap = null;
            Instance.isInAMap = false;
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
