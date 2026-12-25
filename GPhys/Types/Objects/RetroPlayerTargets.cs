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
using System.Globalization;
using GPhys.Abstracts;
using GPhys.PhysNetwork;
using GPhys.Types.Maps.GoldSrc;
using UnityEngine;
using DamageType = GPhys.Types.GTHealth.DamageType;

namespace GPhys.Types.Objects
{
    internal static class RetroPlayerTargets
    {
        internal static IEnumerable<Transform> RemoteHeads()
        {
            var manager = GlobalPlayerManager.Instance;
            if (manager == null) yield break;
            foreach (var rig in manager.ActiveRigs)
                if (rig != null && !rig.isLocal && rig.headMesh != null && rig.headMesh.gameObject.activeInHierarchy)
                    yield return rig.headMesh.transform;
        }

        internal static bool IsPlayer(Transform target) =>
            target && (target == GNPC.GlobalGorillaTransform || RemoteRig(target) != null);

        private static VRRig RemoteRig(Transform target, bool headOnly = true)
        {
            var rig = target ? target.GetComponentInParent<VRRig>() : null;
            return rig != null && !rig.isLocal && rig.headMesh != null &&
                (!headOnly || rig.headMesh.transform == target) && target.gameObject.activeInHierarchy ? rig : null;
        }

        internal static bool DamageRemote(Transform target, float damage, string attacker, GNPC source = null, DamageType type = DamageType.Normal)
        {
            if (source && source.IsNetworkReplica) return false;
            var rig = RemoteRig(target, headOnly: false);
            if (rig == null || rig.Creator == null) return false;
            if (source && PhysNetworking.DamageFromPossession(source, rig, damage, type)) return true;
            PhysNetworking.SendNetwEvent("harmplayer", rig.Creator.UserId, damage.ToString(CultureInfo.InvariantCulture), attacker);
            return true;
        }

        internal static bool DamageTarget(Transform target, float damage, DamageType type, string attacker, GNPC source)
        {
            if (!target || (source && source.IsNetworkReplica)) return false;
            var npc = target.GetComponentInParent<GNPC>();
            if (!npc) return DamageRemote(target, damage, attacker, source, type);
            if (npc == source || npc.IsDead) return false;
            if (!PhysNetworking.RouteDamageToPossession(npc, damage, type)) npc.TakeDamage(damage, type, attacker);
            return true;
        }

        internal static bool IsAttackCollider(Collider hit) => hit && (!hit.isTrigger ||
            GameBindings.IsPlayer(hit.gameObject) ||
            hit.GetComponentInParent<VRRig>() is { isLocal: false, Creator: not null });

        internal static bool DamageHit(Collider hit, float damage, DamageType type, string attacker, GNPC source = null)
        {
            if (!hit || (source && source.IsNetworkReplica)) return false;
            if (GameBindings.IsPlayer(hit.gameObject) && GTHealth.Instance)
            {
                GTHealth.Instance.Damage(damage, type, attacker);
                return true;
            }
            return DamageRemote(AGrunt.HitTarget(hit), damage, attacker, source, type);
        }
    }
}
