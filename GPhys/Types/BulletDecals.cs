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

using GorillaLocomotion;
using GPhys.Abstracts;
using GPhys.Types.Objects;
using UnityEngine;
using SurfaceType = GPhys.Types.ImpactSoundManager.SurfaceType;

namespace GPhys.Types
{
    internal static class BulletDecals
    {
        internal const string TextureRoot = "assets/bundledassets/gphys/icons/decals/";
        private static readonly RaycastHit[] BloodHits = new RaycastHit[16];

        internal static SurfaceType GetSurface(Collider collider)
        {
            if (collider == null) return SurfaceType.Body;

            int index = collider.GetSurfaceOverrideIndex();
            if (index >= 0 && GTPlayer.Instance != null && index < GTPlayer.Instance.materialData.Count)
                return ImpactSoundManager.Instance.GTagSurfaceTypeToGPhysSurfaceType(index);

            var prop = collider.GetComponentInParent<PhysicObject>();
            return prop != null ? prop.surfaceType : SurfaceType.Body;
        }

        internal static bool CanBleed(GNPC npc)
        {
            if (!npc.CanBleed || npc.DeflectProjectiles() || npc.GetBleedEffectSize() <= 0f) return false;
            float alpha = npc.GetBloodAlpha();
            return alpha == -999f || alpha > 0f;
        }

        internal static Transform FindPlayer(Collider collider, out VRRig rig)
        {
            rig = collider != null ? collider.GetComponentInParent<VRRig>() : null;
            if (rig != null) return rig.transform;
            if (collider == null) return null;

            var player = GTPlayer.Instance;
            var tagger = GorillaTagger.Instance;
            var root = tagger != null ? tagger.transform.root : null;
            bool localRig = root != null && collider.transform.IsChildOf(root);
            bool localCollider = player != null && (collider == player.bodyCollider || collider == player.headCollider ||
                collider.transform.IsChildOf(player.transform));
            if (!localRig && !localCollider) return null;

            rig = tagger != null ? tagger.offlineVRRig : null;
            return player != null ? player.transform : root;
        }

        internal static (string Folder, string Prefix, Color32? Tint) Select(Collider collider, SurfaceType surface, bool flesh)
        {
            var npc = collider != null ? collider.GetComponentInParent<GNPC>() : null;
            if (npc != null && !CanBleed(npc)) return default;
            if (IsAntlion(npc))
                return ("alienflesh", "shot", null);

            if (npc != null || flesh || surface == SurfaceType.Flesh || FindPlayer(collider, out _) != null)
                return ("flesh", "blood", GetBloodTint(npc));

            string folder = surface switch
            {
                SurfaceType.Wood => "wood",
                SurfaceType.Metal => "metal",
                SurfaceType.Glass => "glass",
                _ => "concrete"
            };
            return (folder, "shot", null);
        }

        internal static Color32 GetBloodTint(GNPC npc)
        {
            Color color = npc != null ? npc.GetBloodColor() : Color.clear;
            if (color == Color.clear)
                color = IsAntlion(npc) ? new Color(.71f, 1f, 0f) : Color.red;
            color.a = 1f;
            return color;
        }

        internal static bool IsAntlion(GNPC npc) => npc != null && (npc.NpcClass == "Xen-AntlionSpecies" || npc.HasAntlionBlood);

        internal static bool TryFindBloodReceiver(Vector3 point, Vector3 direction, Transform victim, Transform projectile,
            out RaycastHit hit, Transform avatar = null)
        {
            hit = default;
            float lengthSquared = direction.sqrMagnitude;
            if (!float.IsFinite(lengthSquared) || lengthSquared < .0001f) return false;

            var ray = new Ray(point, direction.normalized);
            var hits = BloodHits;
            int count = Physics.RaycastNonAlloc(ray, hits, Mathf.Infinity, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);
            if (count == hits.Length)
            {
                hits = Physics.RaycastAll(ray, Mathf.Infinity, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                count = hits.Length;
            }

            float closest = float.PositiveInfinity;
            var localPlayer = GTPlayer.Instance;
            bool ignoreLocalHitboxes = localPlayer != null && victim == localPlayer.transform;
            for (int i = 0; i < count; i++)
            {
                var candidate = hits[i];
                if (candidate.distance >= closest) continue;
                Transform receiver = candidate.collider.transform;
                if (receiver.IsChildOf(victim) || projectile != null && receiver.IsChildOf(projectile) ||
                    avatar != null && receiver.IsChildOf(avatar) ||
                    ignoreLocalHitboxes && (candidate.collider == localPlayer.bodyCollider || candidate.collider == localPlayer.headCollider))
                    continue;
                closest = candidate.distance;
                hit = candidate;
            }
            return hit.collider != null;
        }
    }
}
