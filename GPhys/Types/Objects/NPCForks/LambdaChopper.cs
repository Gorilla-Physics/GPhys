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

using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace GPhys.Types.Objects.NPCForks
{
    // attack chopper but its your friend, and very much not friends with anyone who isnt. no such thing in hl2, old behaviour i wanted kept in :D
    public class LambdaChopper : AttackChopper
    {
        public override string NpcClass => "Friendly";

        public override void UpdateTargetDetection()
        {
            if (Time.time < individualTargetCheckTime) return;
            individualTargetCheckTime = Time.time + individualTargetCheckInterval;

            Transform bestTarget = null;
            float closestDistance = float.MaxValue;

            for (int i = 0; i < cachedNPCs.Count; i++)
            {
                var npc = cachedNPCs[i];
                if (npc == null || npc.IsDead) continue;
                if (npc.NpcClass == "Friendly") continue;

                float distance = Vector3.Distance(transform.position, npc.transform.position);
                if (distance > detectionRange) continue;

                if (CanSeeTarget(npc.transform) && distance < closestDistance)
                {
                    closestDistance = distance;
                    bestTarget = npc.transform;
                }
            }

            if (bestTarget != null)
            {
                if (currentTarget != bestTarget)
                {
                    currentTarget = bestTarget;
                    lastKnownTargetPosition = bestTarget.position;

                    if (currentState == State.Idle || currentState == State.Patrol)
                    {
                        ChangeState(State.Hunt);
                        PlaySound(alertSounds);
                    }
                }

                lastKnownTargetPosition = bestTarget.position;
                canSeeTarget = true;
            }
            else if (currentTarget != null)
            {
                float distance = Vector3.Distance(transform.position, currentTarget.position);
                if (distance > loseTargetRange)
                {
                    currentTarget = null;
                    canSeeTarget = false;
                    ChangeState(State.Patrol);
                }
                else
                {
                    canSeeTarget = false;
                }
            }
        }

        public override void TakeDamage(float damage)
        {
            base.TakeDamage(damage);
        }
    }
}
