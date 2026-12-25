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
    internal sealed class GoldSrcNpcNavigation
    {
        private readonly NavMeshPath path = new();
        private readonly RaycastHit[] sightHits = new RaycastHit[16];
        private Vector3[] corners = System.Array.Empty<Vector3>();
        private Vector3 lastGoal;
        private float nextPath;
        private int corner;

        internal bool ClearAttack(Transform npc, Transform target, Vector3 origin, Vector3 aim)
        {
            var offset = aim - origin;
            float distance = offset.magnitude;
            if (distance <= .001f) return true;
            int count = Physics.RaycastNonAlloc(origin, offset / distance, sightHits, distance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float blocker = distance, targetHit = distance;
            bool blocked = false;
            for (int i = 0; i < count; i++)
            {
                var hit = sightHits[i];
                var contact = hit.collider.transform;
                if (contact.IsChildOf(npc)) continue;
                if (contact.IsChildOf(target) || (GameBindings.IsPlayer(target.gameObject) &&
                    GameBindings.IsPlayer(contact.gameObject)))
                    targetHit = Mathf.Min(targetHit, hit.distance);
                else if (hit.distance < blocker)
                {
                    blocker = hit.distance;
                    blocked = true;
                }
            }
            return (!blocked || blocker >= targetHit) && count < sightHits.Length;
        }

        internal Vector3 Steer(Vector3 position, Vector3 goal, float time)
        {
            if (time >= nextPath || (goal - lastGoal).sqrMagnitude > 1f)
            {
                lastGoal = goal;
                nextPath = time + .4f;
                corners = System.Array.Empty<Vector3>();
                corner = 0;
                if (NavMesh.SamplePosition(position, out var start, 1f, NavMesh.AllAreas) &&
                    NavMesh.SamplePosition(goal, out var destination, 2f, NavMesh.AllAreas) &&
                    NavMesh.CalculatePath(start.position, destination.position, NavMesh.AllAreas, path))
                    corners = path.corners;
            }
            while (corner < corners.Length && Vector3.ProjectOnPlane(position - corners[corner], Vector3.up).sqrMagnitude < .08f)
                corner++;
            return corner < corners.Length ? corners[corner] : position;
        }
    }
}
