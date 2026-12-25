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

using UnityEngine;
using UnityEngine.AI;

namespace GPhys.Types.Maps.GoldSrc
{
    internal sealed class GoldSrcWalkMotor
    {
        private readonly RaycastHit[] hits = new RaycastHit[24];
        private NavMeshPath path;
        private readonly float radius, height;

        internal GoldSrcWalkMotor(float radius, float height) => (this.radius, this.height) = (radius, height);

        internal Vector3[] Route(Vector3 origin, Vector3 goal, float range)
        {
            path ??= new NavMeshPath();
            if (!NavMesh.SamplePosition(origin, out var start, range, NavMesh.AllAreas) ||
                !NavMesh.SamplePosition(goal, out var finish, range, NavMesh.AllAreas) ||
                !NavMesh.CalculatePath(start.position, finish.position, NavMesh.AllAreas, path) ||
                path.status != NavMeshPathStatus.PathComplete) return null;
            return path.corners;
        }

        internal bool Clear(Transform mover, Vector3 start, Vector3 end) => Clear(mover, start, end, out _);

        internal bool Clear(Transform mover, Vector3 start, Vector3 end, out Vector3 wall)
        {
            wall = default;
            var offset = end - start;
            float distance = offset.magnitude;
            if (distance < .0001f) return true;
            var forward = offset / distance;
            int count = Physics.CapsuleCastNonAlloc(start + Vector3.up * (radius + .065f),
                start + Vector3.up * Mathf.Max(radius + .065f, height - radius), radius, forward, hits, distance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var hit = hits[i];
                if (!hit.collider || hit.collider.transform.IsChildOf(mover) || hit.collider.gameObject.scene != mover.gameObject.scene ||
                    (hit.collider.attachedRigidbody && !hit.collider.attachedRigidbody.isKinematic)) continue;
                if (hit.distance <= .001f && !hit.collider.Raycast(new Ray(start + Vector3.up * (radius + .065f), forward), out _, distance + radius))
                    continue;
                if (hit.normal.y >= .68f && (Mathf.Abs(forward.y) < .4f || distance < .1f)) continue;
                if (Vector3.Dot(hit.normal, forward) >= -.08f) continue;
                wall = hit.normal;
                return false;
            }
            return true;
        }
    }
}
