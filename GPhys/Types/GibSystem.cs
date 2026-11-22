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

using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace GPhys.Types
{
    public static class GibSystem
    {
        public class GibCollider : MonoBehaviour
        {
            private void OnCollisionEnter(Collision collision)
            {
                // blood decals on collision with surfaces
                if(Physics.Raycast(collision.contacts[0].point + collision.contacts[0].normal * 0.01f, -collision.contacts[0].normal, out RaycastHit hit, 0.1f))
                {
                    DecalSystem.Project(hit, $"blood{Random.Range(1, 9)}", true, .45f);
                }
            }
        }
        private static float defaultGibLifetime = 5f;
        private static int maxActiveGibs = 100;
        private static bool initialized;
        private static Transform containerTransform;

        private static Dictionary<string, List<GameObject>> gibPrefabs = new Dictionary<string, List<GameObject>>();
        public static List<GibData> activeGibs = new List<GibData>();

        public struct GibData
        {
            public GameObject instance;
            public float expireTime;
        }

        public static void Init()
        {
            if (initialized) return;

            GameObject container = new GameObject("_GibSystemContainer");
            containerTransform = container.transform;
            Object.DontDestroyOnLoad(container);
            initialized = true;
        }

        public static void RegisterGibType(string id, GameObject prefab)
        {
            if (!initialized) Init();

            if (!gibPrefabs.ContainsKey(id))
            {
                gibPrefabs[id] = new List<GameObject>();
            }

            if (!gibPrefabs[id].Contains(prefab))
            {
                gibPrefabs[id].Add(prefab);
            }
        }

        public static void RegisterGibTypes(string id, IEnumerable<GameObject> prefabs)
        {
            if (!initialized) Init();

            if (!gibPrefabs.ContainsKey(id))
            {
                gibPrefabs[id] = new List<GameObject>();
            }

            foreach (var prefab in prefabs)
            {
                if (prefab != null && !gibPrefabs[id].Contains(prefab))
                {
                    gibPrefabs[id].Add(prefab);
                }
            }
        }

        public static GameObject SpawnGib(string gibType, Vector3 position, Quaternion rotation, float lifetime = -1f)
        {
            if (!initialized) Init();

            if (!gibPrefabs.ContainsKey(gibType) || gibPrefabs[gibType].Count == 0)
                return null;

            CleanExpiredGibs();
            if (activeGibs.Count >= maxActiveGibs)
                RemoveOldestGib();

            int prefabIndex = Random.Range(0, gibPrefabs[gibType].Count);
            GameObject selectedPrefab = gibPrefabs[gibType][prefabIndex];

            GameObject gibObj = Object.Instantiate(selectedPrefab, position, rotation, containerTransform);
            gibObj.transform.localScale *= 2.5f;
            gibObj.AddComponent<GibCollider>();
            gibObj.AddComponent<GPhys.Types.Objects.PhysicObject>().surfaceType = ImpactSoundManager.SurfaceType.Flesh;
            gibObj.AddComponent<AudioSource>().maxDistance = 15f;
            gibObj.GetComponent<AudioSource>().spatialBlend = 1f;
            gibObj.GetComponent<AudioSource>().rolloffMode = AudioRolloffMode.Linear;
            gibObj.GetComponent<GPhys.Types.Objects.PhysicObject>().source = gibObj.GetComponent<AudioSource>();

            GibData data = new GibData
            {
                instance = gibObj,
                expireTime = Time.time + (lifetime > 0 ? lifetime : defaultGibLifetime)
            };
            activeGibs.Add(data);

            ScentManager.CreateScent(ScentManager.ScentType.Position, ScentManager.Scents.Gib, Vector3.zero, 15f, lifetime > 0 ? lifetime : defaultGibLifetime * 40, true, gibObj.transform);

            return gibObj;
        }

        public static void SpawnGibs(string gibType, Vector3 position, int count,
                                     float force = 5f, float torque = 2f, float lifetime = -1f)
        {
            if (!initialized) Init();

            count = Mathf.Min(count, 20);

            for (int i = 0; i < count; i++)
            {
                Vector3 direction = Random.onUnitSphere;
                Quaternion rotation = Random.rotation;

                GameObject gib = SpawnGib(gibType, position, rotation, lifetime);

                if (gib != null)
                {
                    Rigidbody rb = gib.GetComponent<Rigidbody>();
                    if (rb != null)
                    {
                        rb.AddForce(direction * force * Random.Range(0.8f, 1.2f), ForceMode.Impulse);
                        rb.AddTorque(Random.onUnitSphere * torque * Random.Range(0.8f, 1.2f), ForceMode.Impulse);
                    }
                }
            }
        }

        public static void SpawnGibExplosion(string gibType, Vector3 position, int count,
                                            float explosionForce, float explosionRadius,
                                            float upwardModifier = 1f, float lifetime = -1f)
        {
            if (!initialized) Init();

            count = Mathf.Min(count, 30);

            for (int i = 0; i < count; i++)
            {
                Vector3 offset = Random.insideUnitSphere * 0.3f;
                GameObject gib = SpawnGib(gibType, position + offset, Random.rotation, lifetime);

                if (gib != null)
                {
                    Rigidbody rb = gib.GetComponent<Rigidbody>();
                    if (rb != null)
                    {
                        rb.AddExplosionForce(explosionForce, position, explosionRadius, upwardModifier, ForceMode.Impulse);
                    }
                }
            }
        }

        private static void CleanExpiredGibs()
        {
            float currentTime = Time.time;
            for (int i = activeGibs.Count - 1; i >= 0; i--)
            {
                if (activeGibs[i].instance == null || currentTime > activeGibs[i].expireTime)
                {
                    if (activeGibs[i].instance != null)
                        Object.Destroy(activeGibs[i].instance);

                    activeGibs.RemoveAt(i);
                }
            }
        }

        private static void RemoveOldestGib()
        {
            if (activeGibs.Count > 0)
            {
                if (activeGibs[0].instance != null)
                    Object.Destroy(activeGibs[0].instance);

                activeGibs.RemoveAt(0);
            }
        }

        public static void SetMaxActiveGibs(int max)
        {
            maxActiveGibs = Mathf.Max(10, max);
        }

        public static void SetDefaultLifetime(float seconds)
        {
            defaultGibLifetime = Mathf.Max(0.5f, seconds);
        }

        public static void ClearAllGibs()
        {
            foreach (var gib in activeGibs)
            {
                if (gib.instance != null)
                    Object.Destroy(gib.instance);
            }

            activeGibs.Clear();
        }

        public static void ClearGibType(string gibType)
        {
            if (gibPrefabs.ContainsKey(gibType))
            {
                gibPrefabs[gibType].Clear();
            }
        }

        public static int GetGibTypeCount(string gibType)
        {
            if (gibPrefabs.ContainsKey(gibType))
            {
                return gibPrefabs[gibType].Count;
            }
            return 0;
        }
    }
}
