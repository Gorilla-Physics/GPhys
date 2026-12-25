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

using GPhys.Abstracts;
using GPhys.Types.Maps.GoldSrc;
using UnityEngine;

namespace GPhys.Types.Maps.Source
{
    internal sealed partial class SourceEntityIO
    {
        private GameObject DoorBlocker(Actor door, Collider[] parts, Vector3 local, Quaternion rotation)
        {
            var pose = door.Object.transform;
            var position = pose.parent ? pose.parent.TransformPoint(local) : local;
            if (pose.parent) rotation = pose.parent.rotation * rotation;
            foreach (var part in parts)
            {
                if (!part.enabled || part.isTrigger) continue;
                var bounds = part.bounds;
                var travel = position - pose.position;
                float arc = Quaternion.Angle(pose.rotation, rotation) * Mathf.Deg2Rad *
                    (bounds.extents.magnitude + Vector3.Distance(bounds.center, pose.position));
                foreach (var candidate in Physics.OverlapBox(bounds.center + travel, bounds.extents + Vector3.one * arc,
                    Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (candidate.transform.IsChildOf(pose) || Physics.GetIgnoreCollision(part, candidate)) continue;
                    var body = candidate.attachedRigidbody;
                    var npc = candidate.GetComponentInParent<GNPC>();
                    bool player = currentPlayer && candidate.transform.IsChildOf(currentPlayer.transform);
                    if (!body && !npc && !player || player && door.Entity.HasFlag(4)) continue;
                    if (door.Entity.Keys.Number("ignoredebris") != 0 &&
                        candidate.TryGetComponent<SourceCollision>(out var group) && group.DebrisGroup) continue;
                    var at = candidate.transform;
                    if (!Physics.ComputePenetration(part, position, rotation, candidate, at.position, at.rotation, out _, out float depth))
                        continue;
                    if (Physics.ComputePenetration(part, pose.position, pose.rotation, candidate, at.position, at.rotation,
                        out _, out float previous) && depth <= previous + .0001f) continue;
                    return player ? currentPlayer : npc ? npc.gameObject : body.gameObject;
                }
            }
            return null;
        }

        private void Blocked(Actor door, GameObject blocker, bool opening)
        {
            Fire(door, opening ? "OnBlockedOpening" : "OnBlockedClosing", blocker);
            float damage = door.Entity.Keys.Number("dmg");
            if (damage <= 0 || !blocker) return;
            if (blocker == currentPlayer) GameBindings.Hurt(blocker, damage);
            else if (blocker.TryGetComponent<GNPC>(out var npc)) npc.TakeDamage(damage);
        }
    }
}
