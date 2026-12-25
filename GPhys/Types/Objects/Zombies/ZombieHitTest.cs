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

using GPhys.Types.Studio;
using UnityEngine;

namespace GPhys.Types.Objects
{
    public static class ZombieHitTest
    {
        public static bool IsHead(StudioRig rig, Vector3 point)
        {
            if (!rig) return false;
            const float pad = 6 * StudioAnimLibrary.HU;
            foreach (var box in rig.Face.Hitboxes)
            {
                if (box.group != 1) continue;
                Vector3 p = rig.Bones[box.bone].InverseTransformPoint(point);
                if (p.x >= box.min.x - pad && p.x <= box.max.x + pad &&
                    p.y >= box.min.y - pad && p.y <= box.max.y + pad &&
                    p.z >= box.min.z - pad && p.z <= box.max.z + pad) return true;
            }
            return false;
        }

        public static int HitGroup(StudioRig rig, Vector3 point)
        {
            if (!rig) return 0;
            if (IsHead(rig, point)) return 1;
            const float pad = 4 * StudioAnimLibrary.HU;
            foreach (var box in rig.Face.Hitboxes)
            {
                Vector3 p = rig.Bones[box.bone].InverseTransformPoint(point);
                if (p.x >= box.min.x - pad && p.x <= box.max.x + pad &&
                    p.y >= box.min.y - pad && p.y <= box.max.y + pad &&
                    p.z >= box.min.z - pad && p.z <= box.max.z + pad) return box.group;
            }
            return 0;
        }

        public static bool ClosestHit(SkinnedMeshRenderer[] meshes, Ray ray, float limit, out Vector3 point)
        {
            bool found = false;
            foreach (var mesh in meshes)
            {
                if (!mesh || !mesh.enabled || !mesh.gameObject.activeInHierarchy) continue;
                if (!mesh.bounds.IntersectRay(ray, out float distance) || distance < 0 || distance > limit) continue;
                limit = distance;
                found = true;
            }
            point = ray.GetPoint(limit);
            return found;
        }
    }
}
