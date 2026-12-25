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

using UnityEngine.AI;
using System.Collections;
using GPhys.Abstracts;
using UnityEngine;

namespace GPhys.Types.Objects.Nextbots
{
    public class Nextbot : GNPC
    {
        public override string NpcClass => "Nextbot";
        private NavMeshAgent agent;
        private Transform currentTarget;

        private const float searchRange = 120f;
        private const float killRange = 3f;
        private float searchRangeSqr;
        private float killRangeSqr;

        public AudioClip killSound;

        private Vector3 patrolDestination;
        private bool hasPatrolDestination = false;
        private const float patrolPointRadius = 30f;
        private const float patrolArriveThreshold = 2f;

        protected override void Start()
        {
            MakeNotKillable();

            agent = GetComponent<NavMeshAgent>();
            if (agent == null)
                agent = gameObject.AddComponent<NavMeshAgent>();

            agent.acceleration = 18f;

            transform.GetChild(0).AddComponent<Billboard>().flipLookat = true; ;

            searchRangeSqr = searchRange * searchRange;
            killRangeSqr = killRange * killRange;
            base.Start();
        }

        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            if (reload) return false;
            var victim = PossessionAimVictim(aim, 1.3f);
            if (!victim) return false;
            var npc = victim.GetComponentInParent<GNPC>();
            float damage = npc ? npc.CurrentHealth + 1f : 40000f;
            return RetroPlayerTargets.DamageTarget(victim, damage, GTHealth.DamageType.Slash, name, this);
        }

        protected override void Think()
        {
            if (isDead) return;
            if (agent == null) return;

            currentTarget = FindClosestTarget();

            if (currentTarget != null)
            {
                agent.SetDestination(currentTarget.position);
                hasPatrolDestination = false;        
            }
            else
            {
                Patrol();
            }

            GNPC[] npcs = GNPC.FindTargets();
            Vector3 selfPos = transform.position;
            for (int i = 0; i < npcs.Length; i++)
            {
                var npc = npcs[i];
                if (npc == null || npc == this || npc.IsDead)
                    continue;
                if (npc.NpcClass == "Nextbot")
                    continue;
                float distSqr = (npc.transform.position - selfPos).sqrMagnitude;
                if (distSqr <= killRangeSqr)
                {
                    KillTarget(npc.transform);
                }
            }
            if (GNPC.GlobalGorillaTransform != null)
            {
                float distSqr = (GNPC.GlobalGorillaTransform.position - selfPos).sqrMagnitude;
                if (distSqr <= killRangeSqr)
                {
                    KillTarget(GNPC.GlobalGorillaTransform);
                }
            }
        }

        private void Patrol()
        {
            if (agent == null)
            {
                Log.Warn($"{nameof(Nextbot)}: NavMeshAgent is null in Patrol().");
                return;
            }

            if (!hasPatrolDestination || Vector3.Distance(transform.position, patrolDestination) < patrolArriveThreshold)
            {
                patrolDestination = GetRandomNavMeshPoint(transform.position, patrolPointRadius);
                hasPatrolDestination = true;
                agent.SetDestination(patrolDestination);
            }
            else
            {
                agent.SetDestination(patrolDestination);
            }
        }

        private Vector3 GetRandomNavMeshPoint(Vector3 center, float radius)
        {
            for (int i = 0; i < 10; i++)           
            {
                Vector3 randomPos = center + Random.insideUnitSphere * radius;
                randomPos.y = center.y;     
                if (NavMesh.SamplePosition(randomPos, out NavMeshHit hit, 2.0f, NavMesh.AllAreas))
                {
                    return hit.position;
                }
            }
            return center;
        }

        private Transform FindClosestTarget()
        {
            GNPC[] npcs = GNPC.FindTargets();
            Transform best = null;
            float bestDist = float.MaxValue;
            Vector3 selfPos = transform.position;

            for (int i = 0; i < npcs.Length; i++)
            {
                var npc = npcs[i];
                if (npc == null || npc == this || npc.IsDead)
                    continue;

                if (npc.NpcClass == "Nextbot")
                    continue;

                float distSqr = (npc.transform.position - selfPos).sqrMagnitude;
                if (distSqr < searchRangeSqr && distSqr < bestDist)
                {
                    best = npc.transform;
                    bestDist = distSqr;
                }
            }

            var player = GNPC.GlobalGorillaTransform;
            if (player != null)
            {
                float distSqr = (player.position - selfPos).sqrMagnitude;
                if (distSqr < searchRangeSqr && distSqr < bestDist)
                {
                    best = player;
                    bestDist = distSqr;
                }
            }

            return best;
        }

        private void KillTarget(Transform target)
        {
            AudioSource.PlayClipAtPoint(killSound, transform.position, 2f);

            var gnpc = target.GetComponent<GNPC>();
            if (gnpc != null && !gnpc.IsDead && gnpc != this && gnpc.NpcClass != "Nextbot")
            {
                gnpc.ForceKill("Nextbot");
                return;
            }

            if (target == GNPC.GlobalGorillaTransform && GTHealth.Instance != null)
            {
                GTHealth.Instance.Damage(GTHealth.Instance.maxHealth * 40000f, GTHealth.DamageType.Slash, "Nextbot");
            }
        }

        public override string GetCurrentState() => currentTarget != null ? "Chasing" : "Patrolling";
        public override void HandleForceChangeState(string newState) { }
        protected override void HandleStateChange() { }
        protected override void OnDie() { }
    }
}
