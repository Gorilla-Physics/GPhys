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
using GPhys.Types.Maps.Source;
using UnityEngine;
using UnityEngine.AI;

namespace GPhys.Types.Objects
{
    internal sealed class NpcPathMotor
    {
        private readonly GNPC npc;
        private readonly NpcPath path;
        private readonly NavMeshAgent agent;
        private readonly ISourceScriptBody body;
        private Transform movingTo;
        private float oldSpeed, oldStoppingDistance;
        private bool hadPath;
        private NavMeshPath route;

        internal NpcPathMotor(GNPC npc, NpcPath path, NavMeshAgent agent)
        {
            this.npc = npc;
            this.path = path;
            this.agent = agent;
            body = npc as ISourceScriptBody;
        }

        internal bool Step()
        {
            if (!path.Active)
            {
                path.Suspended = false;
                if (hadPath) Release();
                return false;
            }
            hadPath = true;
            var enemy = SourceEntityIO.EnemyOf(npc);
            if (enemy && npc.SourceMapCanTarget?.Invoke(enemy) == false) enemy = null;
            if (path.Mode == NpcPath.Movement.Ground && !enemy) enemy = npc.Look();
            if (path.Mode == NpcPath.Movement.Ground && enemy)
            {
                Suspend();
                return false;
            }
            path.Suspended = false;
            path.Advance(Time.time, enemy);
            if (!path.Active)
            {
                Release();
                return false;
            }
            npc.SetPathCorner(path.Corner);
            npc.SetPathTrack(path.Track);
            if (path.Mode != NpcPath.Movement.Ground || npc is Headcrab) return false;
            if (movingTo != path.Node || path.Waiting) Stop();
            if (path.Waiting) return true;
            if (!agent || !agent.isActiveAndEnabled || !agent.isOnNavMesh) return false;
            if (movingTo && (agent.pathPending || agent.hasPath && agent.pathStatus == NavMeshPathStatus.PathComplete &&
                SourceEntityIO.NodeLinkAllows(npc, agent.nextPosition, agent.steeringTarget, false))) return true;
            Stop();
            oldSpeed = agent.speed;
            oldStoppingDistance = agent.stoppingDistance;
            if (body != null)
            {
                if (!body.ScriptMoveTo(path.Goal, path.Run, path.Tolerance * .75f)) return false;
            }
            else
            {
                route ??= new NavMeshPath();
                if (!NavMesh.SamplePosition(path.Goal, out var hit, 1f, agent.areaMask) ||
                    !agent.CalculatePath(hit.position, route) || route.status != NavMeshPathStatus.PathComplete ||
                    !SourceGroundRoute.Allows(npc, agent.nextPosition, route) || !agent.SetPath(route))
                {
                    Log.Chatty($"[source] {npc.name} can't reach {path.Goal} from {agent.nextPosition} ({route.status})");
                    return false;
                }
                agent.isStopped = false;
                agent.stoppingDistance = path.Tolerance * .75f;
            }
            movingTo = path.Node;
            if (path.Speed > 0f) agent.speed = path.Speed;
            return true;
        }

        internal void Suspend()
        {
            path.Suspended = true;
            Stop();
        }

        private void Release()
        {
            hadPath = false;
            Stop();
            npc.RemovePathCorner();
            npc.RemovePathTrack();
        }

        private void Stop()
        {
            if (ReferenceEquals(movingTo, null)) return;
            movingTo = null;
            if (body != null) body.ScriptStopMoving();
            else if (agent && agent.isActiveAndEnabled && agent.isOnNavMesh) agent.ResetPath();
            if (!agent) return;
            agent.speed = oldSpeed;
            agent.stoppingDistance = oldStoppingDistance;
        }
    }
}
