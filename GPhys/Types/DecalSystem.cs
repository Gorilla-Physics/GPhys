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

using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace GPhys.Types
{
    public static class DecalSystem
    {
        public static GameObject bulletHolePrefab;
        public static float bulletHoleLifetime = 10f;
        public static GameObject bulletHoleBloodPrefab;
        private const float BULLET_HOLE_OFFSET = 0.001f;

        public static void CreateBulletHole(RaycastHit hit, bool isBlood = false)
        {
            GameObject prefab = isBlood ? bulletHoleBloodPrefab : bulletHolePrefab;
            Debug.Log($"Creating bullet hole at {hit.point} with normal {hit.normal}");
            if (prefab == null)
            {
                Debug.LogWarning("Bullet hole prefab is not set.");
                return;
            }

            GameObject hole = null;

            try
            {
                Quaternion bulletRotation = Quaternion.FromToRotation(Vector3.forward, hit.normal);
                Vector3 position = hit.point + hit.normal * BULLET_HOLE_OFFSET;

                hole = GameObject.Instantiate(prefab, position, bulletRotation);
                hole.transform.SetParent(hit.collider.transform, true);

                Vector3 worldScale = Vector3.one;
                if (hole.transform.parent != null)
                {
                    Vector3 parentLossyScale = hole.transform.parent.lossyScale;
                    worldScale = new Vector3(
                        parentLossyScale.x != 0 ? 1f / parentLossyScale.x : 1f,
                        parentLossyScale.y != 0 ? 1f / parentLossyScale.y : 1f,
                        parentLossyScale.z != 0 ? 1f / parentLossyScale.z : 1f
                    );
                }
                hole.transform.localScale = worldScale;
            }
            catch (Exception e)
            {
                Debug.LogError($"Error creating bullet hole: {e.Message}");
                return;
            }

            GameObject.Destroy(hole, bulletHoleLifetime);
        }
    }
}
