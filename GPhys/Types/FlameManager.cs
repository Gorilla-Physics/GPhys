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
using GPhys.PhysNetwork;
using GPhys.Types.Networking;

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
            public bool visualOnly;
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
            if (flameType == "Default") SourceEffects.Burn(flameObj, "env_fire_small");

            FlameData data = new FlameData
            {
                flameObject = flameObj,
                expireTime = Time.time + (lifetime > 0 ? lifetime : defaultFlameLifetime)
            };
            activeFlames.Add(data);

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

            count = Mathf.Clamp(count, 0, 20);
            var positions = sendNetworkEvent && PhotonNetwork.InRoom ? new List<Vector3>(count) : null;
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

                positions?.Add(spawnPos);
                SpawnFlame(flameType, spawnPos, rotation, lifetime, false);
            }
            if (positions != null) SendFlamesSpawnEvent(flameType, position, count, force, lifetime, positions);
        }

        public static void SpawnFlameExplosion(string flameType, Vector3 position, int count, float explosionRadius,
                                               float upwardModifier = 1f, float lifetime = -1f, bool sendNetworkEvent = true)
        {
            if (!initialized) Init();

            count = Mathf.Clamp(count, 0, 30);
            var positions = sendNetworkEvent && PhotonNetwork.InRoom ? new List<Vector3>(count) : null;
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

                positions?.Add(spawnPos);
                SpawnFlame(flameType, spawnPos, rotation, lifetime, false);
            }
            if (positions != null) SendFlameExplosionEvent(flameType, position, count, explosionRadius, upwardModifier, lifetime, positions);
        }

        private static void CheckForFireSpread()
        {
            var npcs = Plugin.SpawnedGNPCs_GNPCType;

            var explosives = Plugin.Instance != null && Plugin.Instance.createdObjects != null
    ? Plugin.Instance.createdObjects
        .Where(obj => obj != null && obj.GetComponent<ExplosiveObject>() != null)
        .ToList()
    : new List<GameObject>();

            // on the npc list as well? drop it from this one or it burns twice
            var player = GPhys.Abstracts.GNPC.GlobalGorillaTransform;

            for (int i = 0; npcs != null && i < npcs.Count; i++)
            {
                var npc = npcs[i];
                if (npc != null && !npc.IsDead && !npc.IsNetworkReplica && !IsEntityBurning(npc.gameObject))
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
                if (explosive != null && explosive.TryGetComponent<ExplosiveObject>(out var fireTarget) && fireTarget.OwnsDetonation)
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
            if (!entity || (!isPlayer && entity.GetComponentInParent<NetworkedObject>() is { isMine: false })) return;
            CreateBurningEffect(entity, isPlayer, false, sendNetworkEvent);
        }

        internal static void ShowRemoteIgnition(GameObject target, bool player) =>
            CreateBurningEffect(target, player, true, false);

        private static void CreateBurningEffect(GameObject entity, bool isPlayer, bool visualOnly, bool sendNetworkEvent)
        {
            if (!entity || IsEntityBurning(entity)) return;
            List<GameObject> firePrefabList = isPlayer ? playerFirePrefabs : npcFirePrefabs;
            if (firePrefabList.Count == 0) return;

            int prefabIndex = Random.Range(0, firePrefabList.Count);
            GameObject selectedFirePrefab = firePrefabList[prefabIndex];

            var parent = isPlayer && !visualOnly && GorillaTagger.Instance && GorillaTagger.Instance.bodyCollider ?
                GorillaTagger.Instance.bodyCollider.transform : entity.transform;
            GameObject fireEffect = Object.Instantiate(selectedFirePrefab, parent);
            fireEffect.transform.localPosition = Vector3.zero;
            string blaze = FireFor(entity, isPlayer);
            // env_fire reads a second point as "spread from here to there", so only the ones that cover a body get one.
            SourceEffects.Burn(fireEffect, blaze, blaze.StartsWith("burning") ? parent : null);

            BurningEntity burningEntity = new BurningEntity
            {
                entity = entity,
                fireEffect = fireEffect,
                ignitionTime = Time.time,
                lastDamageTime = Time.time,
                isPlayer = isPlayer,
                visualOnly = visualOnly
            };

            burningEntities.Add(burningEntity);

            if (sendNetworkEvent)
            {
                PhysNetworking.PublishIgnition(entity, isPlayer);
            }
        }

        // bodies burn with C_EntityFlame's effect. props pick env_fire by size, 36 units a step, like C_FireSmoke::Start does.
        private static string FireFor(GameObject entity, bool isPlayer)
        {
            if (isPlayer || entity.GetComponentInParent<GPhys.Abstracts.GNPC>() || entity.GetComponentInParent<Ragdoll>()) return "burning_character";
            if (entity.GetComponentInParent<GPhys.Abstracts.GVehicle>()) return "burning_vehicle";
            float tall = 0f;
            foreach (var part in entity.GetComponentsInChildren<Collider>())
                if (!part.isTrigger) tall = Mathf.Max(tall, part.bounds.size.y);
            return Mathf.FloorToInt(tall / HL2FXLibrary.HU / 36f) switch
            {
                0 => "env_fire_tiny",
                1 => "env_fire_small",
                2 => "env_fire_medium",
                _ => "env_fire_large"
            };
        }

        private static void ProcessBurningEntities()
        {
            float currentTime = Time.time;

            for (int i = burningEntities.Count - 1; i >= 0; i--)
            {
                var burningEntity = burningEntities[i];

                // on fire AND explosive. TryExplode() it and take it off the burning list :D
                // explode after 3s of being on fire
                if (!burningEntity.visualOnly && burningEntity.entity != null)
                {
                    var explosive = burningEntity.entity.GetComponent<ExplosiveObject>();
                    if (explosive != null)
                    {
                        if (currentTime - burningEntity.ignitionTime > 3f)
                        {
                            if (explosive.OwnsDetonation) explosive.Explode();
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

                if (!burningEntity.visualOnly && currentTime - burningEntity.lastDamageTime >= 1f)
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
                if (npc != null && !npc.IsDead && !npc.IsNetworkReplica)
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
            GTHealth.Instance?.Damage(fireDamagePerSecond, GTHealth.DamageType.Burn, "Fire");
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
            Log.Info($"[NETWORKING] Sent flame spawn event for {flameType} at {position}");
        }

        private static void SendFlamesSpawnEvent(string flameType, Vector3 position, int count, float force, float lifetime, List<Vector3> positions)
        {
            if (!PhotonNetwork.InRoom) return;

            string posStr = GPhys.PhysNetwork.PhysNetworking.Vector3ToString(position);
            string countStr = count.ToString();
            string forceStr = force.ToString();
            string lifetimeStr = lifetime.ToString();

            GPhys.PhysNetwork.PhysNetworking.SendNetwEvent("flamesspawn", flameType, posStr, countStr, forceStr, lifetimeStr, EncodeFlamePositions(positions), PhysNetworking.LocalNetworkId ?? "");
            Log.Info($"[NETWORKING] Sent flames spawn event for {count} {flameType} flames at {position}");
        }

        private static void SendFlameExplosionEvent(string flameType, Vector3 position, int count, float explosionRadius, float upwardModifier, float lifetime, List<Vector3> positions)
        {
            if (!PhotonNetwork.InRoom) return;

            string posStr = GPhys.PhysNetwork.PhysNetworking.Vector3ToString(position);
            string countStr = count.ToString();
            string radiusStr = explosionRadius.ToString();
            string upwardStr = upwardModifier.ToString();
            string lifetimeStr = lifetime.ToString();

            GPhys.PhysNetwork.PhysNetworking.SendNetwEvent("flameexplosion", flameType, posStr, countStr, radiusStr, upwardStr, lifetimeStr, EncodeFlamePositions(positions), PhysNetworking.LocalNetworkId ?? "");
            Log.Info($"[NETWORKING] Sent flame explosion event for {count} {flameType} flames at {position}");
        }

        private static string EncodeFlamePositions(List<Vector3> positions) =>
            string.Join("|", positions.Select(WeaponNetworkMessage.FormatVector));

        private static void SpawnFlamePositions(string type, int count, float lifetime, string positions)
        {
            if (positions.Length > 4096) return;
            var entries = positions.Split('|');
            if (entries.Length != count) return;
            foreach (var entry in entries)
                if (WeaponNetworkMessage.TryReadVector(entry, out var position) && position.sqrMagnitude < 100000000f)
                    SpawnFlame(type, position, Random.rotation, lifetime, false);
        }

        public static void HandleFlameSpawnReceived(string type, string position, string rotation, string lifetime)
        {
            if (PhysNetworking.TryReadWorldVector(position, out var point) &&
                PhysNetworking.TryReadWorldRotation(rotation, out var orientation) &&
                PhysNetworking.TryParseNetworkFloat(lifetime, out float seconds))
                SpawnFlame(type, point, orientation, Mathf.Clamp(seconds, -1f, 60f), false);
        }

        public static void HandleFlamesSpawnReceived(string type, string position, string count, string force, string lifetime, string positions = null)
        {
            if (!int.TryParse(count, out int n) || n is < 1 or > 20 ||
                !PhysNetworking.TryParseNetworkFloat(lifetime, out float seconds)) return;
            seconds = Mathf.Clamp(seconds, -1f, 60f);
            if (positions != null) SpawnFlamePositions(type, n, seconds, positions);
            else if (PhysNetworking.TryReadWorldVector(position, out var point) &&
                PhysNetworking.TryParseNetworkFloat(force, out float strength))
                SpawnFlames(type, point, n, Mathf.Clamp(strength, 0f, 100f), seconds, false);
        }

        public static void HandleFlameExplosionReceived(string type, string position, string count, string radius, string upward,
            string lifetime, string positions = null)
        {
            if (!int.TryParse(count, out int n) || n is < 1 or > 30 ||
                !PhysNetworking.TryParseNetworkFloat(lifetime, out float seconds)) return;
            seconds = Mathf.Clamp(seconds, -1f, 60f);
            if (positions != null) SpawnFlamePositions(type, n, seconds, positions);
            else if (PhysNetworking.TryReadWorldVector(position, out var point) &&
                PhysNetworking.TryParseNetworkFloat(radius, out float range) &&
                PhysNetworking.TryParseNetworkFloat(upward, out float elevation))
                SpawnFlameExplosion(type, point, n, Mathf.Clamp(range, 0f, 100f), Mathf.Clamp(elevation, -50f, 50f), seconds, false);
        }

        public static void HandleIgniteEntityReceived(string entityId, string isPlayer, string position)
        {
            if (!bool.TryParse(isPlayer, out bool player) || player || !PhysNetworking.TryReadWorldVector(position, out var point))
                return;
            var npc = Plugin.SpawnedGNPCs_GNPCType?.FirstOrDefault(candidate => candidate && candidate.IsNetworkReplica &&
                entityId.StartsWith("npc_" + candidate.name + "_", StringComparison.Ordinal) &&
                (candidate.transform.position - point).sqrMagnitude < 4f);
            if (npc) ShowRemoteIgnition(npc.gameObject, false);
        }

        #endregion
    }
}
