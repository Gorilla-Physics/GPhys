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
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace GPhys.Types.Objects.NPCForks
{
    public class Apache : AttackChopper
    {
        public override string NpcClass => "United States";
        public float rocketCooldown = 2.5f;
        public int rocketBurstCount = 2;
        public float rocketBurstDelay = 0.45f;
        private float lastRocketTime = -100f;
        private int currentRocketBurst = 0;
        private bool rocketSideToggle = false;

        public void Start()
        {
            cruiseSpeed = 32f;
            maxSpeed = 48f;
            maxSpeedFiring = 36f;
            acceleration = 38f;
            turnSpeed = 90f;
            uprightForce = 28f;
            stabilizationForce = 22f;
            hoverHeight = 18f;
        }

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
                if (npc.NpcClass == "United States") continue;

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
        private IEnumerator FireRocketBurst()
        {
            currentRocketBurst = rocketBurstCount;
            lastRocketTime = Time.time;

            while (currentRocketBurst > 0 && currentTarget != null && (currentState == State.Firing || currentState == State.Attack))
            {
                FireRocket();
                currentRocketBurst--;

                if (currentRocketBurst > 0)
                    yield return new WaitForSeconds(rocketBurstDelay);
            }

            currentRocketBurst = 0;
        }

        private void FireRocket()
        {
            if (bombMounts == null || bombMounts.Length == 0 || currentTarget == null) return;

            Transform rocketMount = bombMounts[rocketSideToggle ? 1 % bombMounts.Length : 0];
            rocketSideToggle = !rocketSideToggle;

            Vector3 rocketPosition = rocketMount.position;
            Vector3 targetDirection = (currentTarget.position - rocketPosition).normalized;

            

            PlaySound(bombSounds);
        }

        public override void TakeDamage(float damage)
        {
            base.TakeDamage(damage);
        }
    }
}
