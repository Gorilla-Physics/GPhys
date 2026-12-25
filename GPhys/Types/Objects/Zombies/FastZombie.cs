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

using System.Collections;
using GPhys.Types.Studio;
using UnityEngine;
using DamageType = GPhys.Types.GTHealth.DamageType;

namespace GPhys.Types.Objects
{
    public sealed class FastZombie : BaseZombie
    {
        protected override string ZombieKey => m_fIsTorso ? "ZombieFastTorso" : "ZombieFast";
        protected override string LegsKey => "ZombieFastGibLegs";
        protected override string TorsoKey => "ZombieFastGibTorso";
        protected override HeadcrabType HeadcrabKind => HeadcrabType.Fast;
        protected override float SpawnHealth => 50;
        protected override float GetClawAttackRange() => 50;
        protected override bool CanSwatPhysicsObjects() => false;
        protected override bool HasInnateRange() => !m_fIsTorso;
        protected override bool ShouldBecomeTorso(float threshold) =>
            !m_fIsTorso && m_eDamageType == DamageType.Blast && currentHealth <= 0;
        protected override float MaxYawSpeed() => Activity switch
        {
            "ACT_RUN" => 160,
            "ACT_TURN_LEFT" or "ACT_TURN_RIGHT" => 120,
            "ACT_WALK" or "ACT_IDLE" => 25,
            _ => 20
        };

        bool leaping;
        float nextPitchUpdate;

        protected override void ZombieSpawn()
        {
            m_pMoanSound = new ZombieSoundPatch(transform, GetMoanSound(0));
            m_pMoanSound.Play(.75f, 35);
        }

        protected override void PrescheduleThink()
        {
            base.PrescheduleThink();
            if (Time.time < nextPitchUpdate) return;
            nextPitchUpdate = Time.time + .5f;
            float pitch = m_hEnemy ? Mathf.Lerp(130, 70, EnemyDistance() / 480) : 35;
            m_pMoanSound?.ChangePitch(pitch, .5f);
        }

        protected override int RangeAttack1Conditions(float dot, float dist)
        {
            if (m_fIsTorso || !m_hEnemy || !IsOnGround || !IsMoving || Time.time < m_flNextAttack) return 0;
            if (Mathf.Abs(m_hEnemy.position.y - transform.position.y) > 128 * HU || dist > 300) return (int)Cond.TooFar;
            return dist >= 200 && dot >= .8f ? (int)Cond.CanAttack : 0;
        }

        protected override Sched TranslateSchedule(Sched s) => s switch
        {
            Sched.RangeAttack1 => Sched.FastZombieRangeAttack1,
            Sched.MeleeAttack1 => m_fIsTorso ? Sched.FastZombieTorsoMeleeAttack1 : Sched.FastZombieMeleeAttack1,
            _ => base.TranslateSchedule(s)
        };

        protected override bool ExtraInterrupt(bool damage) =>
            (IsCurSchedule(Sched.FastZombieMeleeAttack1) || IsCurSchedule(Sched.FastZombieTorsoMeleeAttack1)) &&
            (COND_NEW_ENEMY || COND_ENEMY_DEAD || COND_ENEMY_OCCLUDED);

        protected override IEnumerator BuildSchedule(Sched s)
        {
            switch (s)
            {
                case Sched.FastZombieRangeAttack1:
                    StopMoving();
                    EmitSound("NPC_FastZombie.RangeAttack");
                    yield return TaskPlayActivity("ACT_RANGE_ATTACK1", false);
                    if (m_bAirborne) HoldActivity("ACT_FASTZOMBIE_LEAP_STRIKE");
                    while (m_bAirborne) yield return null;
                    ReleaseActivity();
                    yield return TaskWait(.1f);
                    yield return TaskFaceEnemy();
                    break;
                case Sched.FastZombieMeleeAttack1:
                case Sched.FastZombieTorsoMeleeAttack1:
                    StopMoving();
                    yield return TaskFaceEnemy();
                    yield return TaskMeleeAttack1();
                    yield return TaskMeleeAttack1();
                    if (!m_hEnemy || EnemyDistance() > GetClawAttackRange()) ChainSchedule(Sched.ChaseEnemy);
                    else if (!m_fIsTorso) yield return TaskPlayActivity("ACT_FASTZOMBIE_BIG_SLASH", true);
                    break;
                default: yield return base.BuildSchedule(s); break;
            }
        }

        protected override void HandleAnimEvent(StudioAnimLibrary.Event e)
        {
            switch (e.name)
            {
                case "AE_FASTZOMBIE_GALLOP_LEFT": EmitSound("NPC_FastZombie.GallopLeft"); return;
                case "AE_FASTZOMBIE_GALLOP_RIGHT": EmitSound("NPC_FastZombie.GallopRight"); return;
                case "AE_FASTZOMBIE_LEAP":
                    EmitSound("NPC_FastZombie.LeapAttack");
                    if (!IsNetworkReplica && (m_hEnemy || isBeingMindControlled) && IsOnGround) LeapAttack();
                    return;
                case "AE_ZOMBIE_ATTACK_LEFT":
                case "AE_ZOMBIE_ATTACK_RIGHT":
                    if (IsNetworkReplica) return;
                    bool left = e.name == "AE_ZOMBIE_ATTACK_LEFT";
                    ClawAttack(50, 3, transform.right * (left ? 50 : -50), left ? BloodOrigin.LeftHand : BloodOrigin.RightHand);
                    return;
            }
            base.HandleAnimEvent(e);
        }

        void LeapAttack()
        {
            Vector3 delta = isBeingMindControlled ? possessedLeap : EnemyCenter() - transform.position;
            float gravity = SV_GRAVITY * HU;
            float speed = Mathf.Sqrt(2 * gravity * Mathf.Clamp(delta.y, 16 * HU, 120 * HU));
            Vector3 velocity = delta / (speed / gravity);
            velocity.y = speed;
            leaping = true;
            LaunchAirborne(Vector3.ClampMagnitude(velocity, 1000 * HU));
            m_flNextAttack = Time.time + 2;
        }

        protected override void OnAirborneTouch(Collider other)
        {
            if (!leaping) return;
            leaping = false;
            m_vecAirVelocity = Vector3.up * m_vecAirVelocity.y;
            ClawAttack(50, 5, transform.forward * 500, BloodOrigin.BothHands);
        }

        // other players' rigs never show up in the airborne sweep, so check for them by hand.
        protected override void OnAirborneProbe()
        {
            if (!leaping || !isBeingMindControlled) return;
            foreach (var head in RetroPlayerTargets.RemoteHeads())
            {
                if ((AGrunt.AimPoint(head) - WorldSpaceCenter()).sqrMagnitude > 48 * HU * (48 * HU)) continue;
                leaping = false;
                m_vecAirVelocity = Vector3.up * m_vecAirVelocity.y;
                ClawAttack(50, 5, transform.forward * 500, BloodOrigin.BothHands);
                return;
            }
        }

        protected override void OnLanded() => leaping = false;

        const float LeapReach = 300;
        Vector3 possessedLeap;
        bool leapHeld;
        int possessedClaws;
        float possessedComboUntil;

        bool PossessedLeap(Vector3 delta)
        {
            if (PlayingOnce || !IsOnGround || m_fIsTorso || Time.time < m_flNextAttack) return false;
            possessedLeap = Vector3.ClampMagnitude(delta, LeapReach * HU);
            if (!PlayActivityOnce("ACT_RANGE_ATTACK1")) return false;
            m_flNextAttack = Time.time + 2;
            EmitSound("NPC_FastZombie.RangeAttack");
            return true;
        }

        protected internal override bool TryPossessedJump(Vector3 direction) => PossessedLeap(direction * 4f + Vector3.up * (72 * HU));

        protected internal override bool UsePossessedSecondary(Vector3 aim)
        {
            if (m_fIsTorso) return base.UsePossessedSecondary(aim);
            PossessedLeap(PossessionAimPoint(aim, LeapReach * HU) - transform.position);
            return true;
        }

        // two swipes and then the big one, same as he does on his own.
        protected override bool PossessedClaw()
        {
            if (Time.time > possessedComboUntil) possessedClaws = 0;
            bool big = !m_fIsTorso && possessedClaws >= 2 && PlayActivityOnce("ACT_FASTZOMBIE_BIG_SLASH");
            if (!big && !base.PossessedClaw()) return false;
            possessedClaws = big ? 0 : possessedClaws + 1;
            possessedComboUntil = animDelay + .4f;
            return true;
        }

        protected override void PossessedTick(float now)
        {
            base.PossessedTick(now);
            if (m_bAirborne && !leapHeld && !PlayingOnce)
            {
                HoldActivity("ACT_FASTZOMBIE_LEAP_STRIKE");
                leapHeld = true;
            }
            else if (!m_bAirborne && leapHeld)
            {
                leapHeld = false;
                ReleaseActivity();
            }
        }

        protected internal override void OnPossessed()
        {
            leapHeld = false;
            possessedClaws = 0;
            base.OnPossessed();
        }

        protected override bool ShouldPlayIdleSound() => true;
        protected override string GetMoanSound(int n) => "NPC_FastZombie.Moan1";
        protected override void IdleSound() => EmitSound("NPC_FastZombie.Idle");
        protected override void PainSound() => EmitSound("NPC_FastZombie.Gurgle");
        protected override void DeathSound() => EmitSound("NPC_FastZombie.Die");
        protected override void AlertSound() => EmitSound(EnemyDistance() > 480 ? "NPC_FastZombie.AlertFar" : "NPC_FastZombie.AlertNear");
        protected override void AttackSound() => EmitSound("NPC_FastZombie.Attack");
        protected override void AttackHitSound() => EmitSound("NPC_FastZombie.AttackHit");
        protected override void AttackMissSound() => EmitSound("NPC_FastZombie.AttackMiss");
        protected override void FootstepSound(bool right) => EmitSound(right ? "NPC_FastZombie.FootstepRight" : "NPC_FastZombie.FootstepLeft");
    }
}
