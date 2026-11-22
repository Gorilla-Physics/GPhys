// GPhys - Gorilla Physics
// Basically Garry's Mod in Gorilla Tag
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

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using Photon.Pun;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;
using GPhys.Types.Objects;

namespace GPhys.Types
{
    public class FlameManager : Singleton<FlameManager>
    {
        public struct FlameData
        {
            public GameObject flameObject;
            public float expireTime;
        }

        public struct BurningEntity
        {
            public GameObject entity;
            public GameObject fireEffect;
            public float ignitionTime;
            public float lastDamageTime;
            public bool isPlayer;
            public bool didPlayEndEffect;
        }

        private static bool initialized;
        private static Transform containerTransform;
        private static float defaultFlameLifetime = 10f;
        private static int maxActiveFlames = 50;
        private static float fireDetectionRadius = 2f;
        private static float fireDamagePerSecond = 10f;
        private static float fireSpreadCheckInterval = 0.5f;
        private static float burnDuration = 8f;
        private static float nextFireSpreadCheck = 0f;

        private static Dictionary<string, List<GameObject>> flamePrefabs = new Dictionary<string, List<GameObject>>();
        public static List<FlameData> activeFlames = new List<FlameData>();
        private static List<BurningEntity> burningEntities = new List<BurningEntity>();
        private static List<GameObject> npcFirePrefabs = new List<GameObject>();
        private static List<GameObject> playerFirePrefabs = new List<GameObject>();

        protected override void Awake()
        {
            base.Awake();
        }

        private void Update()
        {
            if (!initialized) return;

            ProcessBurningEntities();

            if (Time.time >= nextFireSpreadCheck)
            {
                CheckForFireSpread();
                nextFireSpreadCheck = Time.time + fireSpreadCheckInterval;
            }
        }

        public static void Init()
        {
            if (initialized) return;

            GameObject container = new GameObject("_FlameManagerContainer");
            container.AddComponent<FlameManager>();
            containerTransform = container.transform;
            Object.DontDestroyOnLoad(container);
            initialized = true;
        }

        public static void RegisterFlameType(string id, GameObject prefab)
        {
            if (!initialized) Init();

            if (!flamePrefabs.ContainsKey(id))
            {
                flamePrefabs[id] = new List<GameObject>();
            }

            if (!flamePrefabs[id].Contains(prefab))
            {
                flamePrefabs[id].Add(prefab);
            }
        }

        public static void RegisterFlameTypes(string id, IEnumerable<GameObject> prefabs)
        {
            if (!initialized) Init();

            if (!flamePrefabs.ContainsKey(id))
            {
                flamePrefabs[id] = new List<GameObject>();
            }

            foreach (var prefab in prefabs)
            {
                if (prefab != null && !flamePrefabs[id].Contains(prefab))
                {
                    flamePrefabs[id].Add(prefab);
                }
            }
        }

        public static void RegisterNPCFirePrefab(GameObject firePrefab)
        {
            if (!initialized) Init();

            if (firePrefab != null && !npcFirePrefabs.Contains(firePrefab))
            {
                npcFirePrefabs.Add(firePrefab);
            }
        }

        public static void RegisterPlayerFirePrefab(GameObject firePrefab)
        {
            if (!initialized) Init();

            if (firePrefab != null && !playerFirePrefabs.Contains(firePrefab))
            {
                playerFirePrefabs.Add(firePrefab);
            }
        }

        public static GameObject SpawnFlame(string flameType, Vector3 position, Quaternion rotation, float lifetime = -1f, bool sendNetworkEvent = true)
        {
            if (!initialized) Init();

            if (!flamePrefabs.ContainsKey(flameType) || flamePrefabs[flameType].Count == 0)
                return null;

            CleanExpiredFlames();
            if (activeFlames.Count >= maxActiveFlames)
                RemoveOldestFlame();

            int prefabIndex = Random.Range(0, flamePrefabs[flameType].Count);
            GameObject selectedPrefab = flamePrefabs[flameType][prefabIndex];

            GameObject flameObj = Object.Instantiate(selectedPrefab, position, rotation, containerTransform);

            FlameData data = new FlameData
            {
                flameObject = flameObj,
                expireTime = Time.time + (lifetime > 0 ? lifetime : defaultFlameLifetime)
            };
            activeFlames.Add(data);

            // Send network event if this is the originating client
            if (sendNetworkEvent)
            {
                SendFlameSpawnEvent(flameType, position, rotation, lifetime);
            }

            return flameObj;
        }

        public static void SpawnFlames(string flameType, Vector3 position, int count,
                                       float force = 5f, float lifetime = -1f, bool sendNetworkEvent = true)
        {
            if (!initialized) Init();

            count = Mathf.Min(count, 20);

            // Send network event if this is the originating client
            if (sendNetworkEvent)
            {
                SendFlamesSpawnEvent(flameType, position, count, force, lifetime);
            }

            for (int i = 0; i < count; i++)
            {
                Vector3 direction = Random.onUnitSphere;
                float magnitude = force * Random.Range(0.8f, 1.2f);
                Vector3 spawnPos = position + direction * magnitude;
                Quaternion rotation = Random.rotation;

                RaycastHit hit;
                if (Physics.Raycast(spawnPos + Vector3.up * 5f, Vector3.down, out hit, 120f, LayerMask.GetMask("Gorilla Object", "Default", "NoMirror")))
                {
                    spawnPos = hit.point;
                }

                SpawnFlame(flameType, spawnPos, rotation, lifetime, false); // Don't send individual network events
            }
        }

        public static void SpawnFlameExplosion(string flameType, Vector3 position, int count, float explosionRadius,
                                               float upwardModifier = 1f, float lifetime = -1f, bool sendNetworkEvent = true)
        {
            if (!initialized) Init();

            count = Mathf.Min(count, 30);

            // Send network event if this is the originating client
            if (sendNetworkEvent)
            {
                SendFlameExplosionEvent(flameType, position, count, explosionRadius, upwardModifier, lifetime);
            }

            for (int i = 0; i < count; i++)
            {
                Vector3 dir = Random.onUnitSphere;
                float dist = explosionRadius * Random.Range(0.8f, 1.2f);
                Vector3 offset = dir * dist;
                offset.y += upwardModifier * Random.Range(0.5f, 1.5f);
                Vector3 spawnPos = position + offset;
                Quaternion rotation = Random.rotation;

                RaycastHit hit;
                if (Physics.Raycast(spawnPos + Vector3.up * 5f, Vector3.down, out hit, 120f, LayerMask.GetMask("Gorilla Object", "Default", "NoMirror")))
                {
                    spawnPos = hit.point;
                }

                SpawnFlame(flameType, spawnPos, rotation, lifetime, false); // Don't send individual network events
            }
        }

        private static void CheckForFireSpread()
        {
            var npcs = Plugin.SpawnedGNPCs_GNPCType;

            var explosives = Plugin.Instance != null && Plugin.Instance.createdObjects != null
    ? Plugin.Instance.createdObjects
        .Where(obj => obj != null && obj.GetComponent<ExplosiveObject>() != null)
        .ToList()
    : new List<GameObject>();

            // remove them from the list if they are also in the NPC list to avoid duplicates
            var player = GPhys.Abstracts.GNPC.GlobalGorillaTransform;

            for (int i = 0; npcs != null && i < npcs.Count; i++)
            {
                var npc = npcs[i];
                if (npc != null && !npc.IsDead && !IsEntityBurning(npc.gameObject))
                {
                    if (IsNearFlame(npc.transform.position, npc as Tentacle))
                    {
                        IgniteEntity(npc.gameObject, false, true);
                    }
                }
            }

            for (int i = 0; explosives != null && i < explosives.Count; i++)
            {
                var explosive = explosives[i];
                if (explosive != null && explosive.GetComponent<ExplosiveObject>() != null)
                {
                    if (IsNearFlame(explosive.transform.position))
                    {
                        IgniteEntity(explosive.gameObject, false, true);
                    }
                }
            }

            if (player != null && !IsEntityBurning(player.gameObject))
            {
                if (IsNearFlame(player.position))
                {
                    IgniteEntity(player.gameObject, true, true);
                }
            }
        }

        private static bool IsNearFlame(Vector3 position, Tentacle tentacle = null)
        {
            foreach (var flame in activeFlames)
            {
                if (flame.flameObject != null)
                {
                    Vector3 flamePosition = flame.flameObject.transform.position;
                    if (tentacle != null ? tentacle.IsNearHitbox(flamePosition, fireDetectionRadius) :
                        Vector3.Distance(position, flamePosition) <= fireDetectionRadius)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        public static bool IsEntityBurning(GameObject entity)
        {
            return burningEntities.Any(b => b.entity == entity);
        }

        public static void IgniteEntity(GameObject entity, bool isPlayer, bool sendNetworkEvent = true)
        {
            if (IsEntityBurning(entity)) return;

            List<GameObject> firePrefabList = isPlayer ? playerFirePrefabs : npcFirePrefabs;
            if (firePrefabList.Count == 0) return;

            int prefabIndex = Random.Range(0, firePrefabList.Count);
            GameObject selectedFirePrefab = firePrefabList[prefabIndex];

            GameObject fireEffect = Object.Instantiate(selectedFirePrefab, !isPlayer ? entity.transform : GorillaTagger.Instance.bodyCollider.transform);
            fireEffect.transform.localPosition = Vector3.zero;

            BurningEntity burningEntity = new BurningEntity
            {
                entity = entity,
                fireEffect = fireEffect,
                ignitionTime = Time.time,
                lastDamageTime = Time.time,
                isPlayer = isPlayer
            };

            burningEntities.Add(burningEntity);

            // Send network event if this is the originating client
            if (sendNetworkEvent)
            {
                SendIgniteEntityEvent(entity, isPlayer);
            }
        }

        private static void ProcessBurningEntities()
        {
            float currentTime = Time.time;

            for (int i = burningEntities.Count - 1; i >= 0; i--)
            {
                var burningEntity = burningEntities[i];

                // check if the object is an explosive object, if it is then explode it by running TryExplode() and removing it from the burning entities list
                // explode after 3s of being on fire
                if (burningEntity.entity != null)
                {
                    var explosive = burningEntity.entity.GetComponent<ExplosiveObject>();
                    if (explosive != null)
                    {
                        if (currentTime - burningEntity.ignitionTime > 3f)
                        {
                            explosive.Explode();
                            ExtinguishEntity(i);
                            continue;
                        }
                    }
                }

                if (burningEntity.entity == null)
                {
                    if (burningEntity.fireEffect != null)
                        Object.Destroy(burningEntity.fireEffect);
                    burningEntities.RemoveAt(i);
                    continue;
                }

                if (currentTime - burningEntity.ignitionTime > burnDuration)
                {
                    ExtinguishEntity(i);
                    continue;
                }

                if (currentTime - burningEntity.lastDamageTime >= 1f)
                {
                    ApplyFireDamage(burningEntity);

                    var updatedEntity = burningEntity;
                    updatedEntity.lastDamageTime = currentTime;
                    burningEntities[i] = updatedEntity;
                }
            }
        }

        private static void ApplyFireDamage(BurningEntity burningEntity)
        {
            if (!burningEntity.isPlayer)
            {
                var npc = burningEntity.entity.GetComponent<GPhys.Abstracts.GNPC>();
                if (npc != null && !npc.IsDead)
                {
                    if (npc is Tentacle)
                        npc.TakeDamage(fireDamagePerSecond, GTHealth.DamageType.Burn, "Fire");
                    else
                        npc.TakeDamage(fireDamagePerSecond, "Fire");
                }
            }
            else
            {
                ApplyPlayerFireDamage(burningEntity.entity);
            }
        }

        private static void ApplyPlayerFireDamage(GameObject player)
        {
            GTHealth.Instance.Damage(fireDamagePerSecond, GTHealth.DamageType.Burn, "Fire");
            Debug.Log($"Player {player.name} taking fire damage!");
        }

        private static void ExtinguishEntity(int index)
        {
            var burningEntity = burningEntities[index];

            if (burningEntity.fireEffect != null)
                Object.Destroy(burningEntity.fireEffect);

            burningEntities.RemoveAt(index);
        }

        public static void ExtinguishEntity(GameObject entity)
        {
            for (int i = 0; i < burningEntities.Count; i++)
            {
                if (burningEntities[i].entity == entity)
                {
                    ExtinguishEntity(i);
                    break;
                }
            }
        }

        private static void CleanExpiredFlames()
        {
            float currentTime = Time.time;
            for (int i = activeFlames.Count - 1; i >= 0; i--)
            {
                if (activeFlames[i].flameObject == null || currentTime > activeFlames[i].expireTime)
                {
                    if (activeFlames[i].flameObject != null)
                        Object.Destroy(activeFlames[i].flameObject);

                    activeFlames.RemoveAt(i);
                }
            }
        }

        private static void RemoveOldestFlame()
        {
            if (activeFlames.Count > 0)
            {
                if (activeFlames[0].flameObject != null)
                    Object.Destroy(activeFlames[0].flameObject);

                activeFlames.RemoveAt(0);
            }
        }

        public static void SetMaxActiveFlames(int max)
        {
            maxActiveFlames = Mathf.Max(10, max);
        }

        public static void SetDefaultLifetime(float seconds)
        {
            defaultFlameLifetime = Mathf.Max(0.5f, seconds);
        }

        public static void SetFireDetectionRadius(float radius)
        {
            fireDetectionRadius = Mathf.Max(0.1f, radius);
        }

        public static void SetFireDamagePerSecond(float damage)
        {
            fireDamagePerSecond = Mathf.Max(0f, damage);
        }

        public static void SetBurnDuration(float duration)
        {
            burnDuration = Mathf.Max(0.5f, duration);
        }

        public static void ClearAllFlames()
        {
            foreach (var flame in activeFlames)
            {
                if (flame.flameObject != null)
                    Object.Destroy(flame.flameObject);
            }

            activeFlames.Clear();
        }

        public static void ClearAllBurningEntities()
        {
            for (int i = burningEntities.Count - 1; i >= 0; i--)
            {
                ExtinguishEntity(i);
            }
        }

        public static void ClearFlameType(string flameType)
        {
            if (flamePrefabs.ContainsKey(flameType))
            {
                flamePrefabs[flameType].Clear();
            }
        }

        public static int GetFlameTypeCount(string flameType)
        {
            if (flamePrefabs.ContainsKey(flameType))
            {
                return flamePrefabs[flameType].Count;
            }
            return 0;
        }

        public static int GetBurningEntityCount()
        {
            return burningEntities.Count;
        }

        #region Networking

        private static void SendFlameSpawnEvent(string flameType, Vector3 position, Quaternion rotation, float lifetime)
        {
            if (!PhotonNetwork.InRoom) return;

            string posStr = GPhys.PhysNetwork.PhysNetworking.Vector3ToString(position);
            string rotStr = GPhys.PhysNetwork.PhysNetworking.QuaternionToString(rotation);
            string lifetimeStr = lifetime.ToString();

            GPhys.PhysNetwork.PhysNetworking.SendNetwEvent("flamespawn", flameType, posStr, rotStr, lifetimeStr);
            Debug.Log($"[NETWORKING] Sent flame spawn event for {flameType} at {position}");
        }

        private static void SendFlamesSpawnEvent(string flameType, Vector3 position, int count, float force, float lifetime)
        {
            if (!PhotonNetwork.InRoom) return;

            string posStr = GPhys.PhysNetwork.PhysNetworking.Vector3ToString(position);
            string countStr = count.ToString();
            string forceStr = force.ToString();
            string lifetimeStr = lifetime.ToString();

            GPhys.PhysNetwork.PhysNetworking.SendNetwEvent("flamesspawn", flameType, posStr, countStr, forceStr, lifetimeStr);
            Debug.Log($"[NETWORKING] Sent flames spawn event for {count} {flameType} flames at {position}");
        }

        private static void SendFlameExplosionEvent(string flameType, Vector3 position, int count, float explosionRadius, float upwardModifier, float lifetime)
        {
            if (!PhotonNetwork.InRoom) return;

            string posStr = GPhys.PhysNetwork.PhysNetworking.Vector3ToString(position);
            string countStr = count.ToString();
            string radiusStr = explosionRadius.ToString();
            string upwardStr = upwardModifier.ToString();
            string lifetimeStr = lifetime.ToString();

            GPhys.PhysNetwork.PhysNetworking.SendNetwEvent("flameexplosion", flameType, posStr, countStr, radiusStr, upwardStr, lifetimeStr);
            Debug.Log($"[NETWORKING] Sent flame explosion event for {count} {flameType} flames at {position}");
        }

        private static void SendIgniteEntityEvent(GameObject entity, bool isPlayer)
        {
            if (!PhotonNetwork.InRoom) return;

            string entityId = "";
            if (isPlayer)
            {
                entityId = "player_" + PhotonNetwork.LocalPlayer.UserId;
            }
            else
            {
                // For NPCs, use the entity name and position as identifier
                entityId = "npc_" + entity.name + "_" + entity.GetInstanceID();
            }

            string posStr = GPhys.PhysNetwork.PhysNetworking.Vector3ToString(entity.transform.position);

            GPhys.PhysNetwork.PhysNetworking.SendNetwEvent("igniteentity", entityId, isPlayer.ToString(), posStr);
            Debug.Log($"[NETWORKING] Sent ignite entity event for {entityId}");
        }

        public static void HandleFlameSpawnReceived(string flameType, string posStr, string rotStr, string lifetimeStr)
        {
            try
            {
                Vector3 position = GPhys.PhysNetwork.PhysNetworking.ParseVector3(posStr);
                Quaternion rotation = GPhys.PhysNetwork.PhysNetworking.ParseQuaternion(rotStr);
                float lifetime = float.Parse(lifetimeStr);

                SpawnFlame(flameType, position, rotation, lifetime, false); // Don't send network event again
                Debug.Log($"[NETWORKING] Received and spawned flame {flameType} at {position}");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[NETWORKING] Failed to handle flame spawn: {ex.Message}");
            }
        }

        public static void HandleFlamesSpawnReceived(string flameType, string posStr, string countStr, string forceStr, string lifetimeStr)
        {
            try
            {
                Vector3 position = GPhys.PhysNetwork.PhysNetworking.ParseVector3(posStr);
                int count = int.Parse(countStr);
                float force = float.Parse(forceStr);
                float lifetime = float.Parse(lifetimeStr);

                SpawnFlames(flameType, position, count, force, lifetime, false); // Don't send network event again
                Debug.Log($"[NETWORKING] Received and spawned {count} flames {flameType} at {position}");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[NETWORKING] Failed to handle flames spawn: {ex.Message}");
            }
        }

        public static void HandleFlameExplosionReceived(string flameType, string posStr, string countStr, string radiusStr, string upwardStr, string lifetimeStr)
        {
            try
            {
                Vector3 position = GPhys.PhysNetwork.PhysNetworking.ParseVector3(posStr);
                int count = int.Parse(countStr);
                float explosionRadius = float.Parse(radiusStr);
                float upwardModifier = float.Parse(upwardStr);
                float lifetime = float.Parse(lifetimeStr);

                SpawnFlameExplosion(flameType, position, count, explosionRadius, upwardModifier, lifetime, false); // Don't send network event again
                Debug.Log($"[NETWORKING] Received and spawned flame explosion {flameType} at {position}");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[NETWORKING] Failed to handle flame explosion: {ex.Message}");
            }
        }

        public static void HandleIgniteEntityReceived(string entityId, string isPlayerStr, string posStr)
        {
            try
            {
                bool isPlayer = bool.Parse(isPlayerStr);
                Vector3 position = GPhys.PhysNetwork.PhysNetworking.ParseVector3(posStr);

                GameObject targetEntity = null;

                if (isPlayer)
                {
                    // Find player by position (approximate)
                    if (GPhys.Abstracts.GNPC.GlobalGorillaTransform != null)
                    {
                        float distance = Vector3.Distance(GPhys.Abstracts.GNPC.GlobalGorillaTransform.position, position);
                        if (distance < 5f) // Within 5 units
                        {
                            targetEntity = GPhys.Abstracts.GNPC.GlobalGorillaTransform.gameObject;
                        }
                    }
                }
                else
                {
                    // Find NPC by position (approximate)
                    var npcs = Plugin.SpawnedGNPCs_GNPCType;
                    if (npcs != null)
                    {
                        foreach (var npc in npcs)
                        {
                            if (npc != null && npc.gameObject != null)
                            {
                                float distance = Vector3.Distance(npc.transform.position, position);
                                if (distance < 2f) // Within 2 units
                                {
                                    targetEntity = npc.gameObject;
                                    break;
                                }
                            }
                        }
                    }
                }

                if (targetEntity != null && !IsEntityBurning(targetEntity))
                {
                    IgniteEntity(targetEntity, isPlayer, false); // Don't send network event again
                    Debug.Log($"[NETWORKING] Received and ignited entity {entityId}");
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[NETWORKING] Failed to handle ignite entity: {ex.Message}");
            }
        }

        #endregion
    }
}
