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
    public sealed class PoisonZombie : BaseZombie
    {
        public static GConsole.ConVar sk_zombie_poison_health = new GConsole.ConVar("sk_zombie_poison_health", "175", "Poison zombie health.");
        public static GConsole.ConVar sk_zombie_poison_dmg_spit = new GConsole.ConVar("sk_zombie_poison_dmg_spit", "20", "Poison zombie bite damage.");

        protected override string ZombieKey => "ZombiePoison";
        protected override string LegsKey => null;
        protected override string TorsoKey => null;
        protected override HeadcrabType HeadcrabKind => HeadcrabType.Poison;
        protected override float SpawnHealth => sk_zombie_poison_health.GetFloat();
        protected override bool ShouldBecomeTorso(float threshold) => false;
        protected override float GetClawAttackRange() => 70;
        protected override bool MustCloseToAttack() => remaining == 0;
        protected override bool HasInnateRange() => remaining > 0;
        protected override bool CanSwatPhysicsObjects() => false;

        int remaining = 3;
        bool inHand, nearEnemy;
        float nextThrow, lastDamage;
        ZombieSoundPatch breath;

        protected override void SetZombieModel()
        {
            base.SetZombieModel();
            for (int i = 1; i <= 3; i++) SetBodygroup("headcrab" + (i + 1), i <= remaining - (inHand ? 1 : 0));
            SetBodygroup("headcrab5", inHand);
        }

        protected override void ZombieSpawn()
        {
            breath = new ZombieSoundPatch(transform, "NPC_PoisonZombie.FastBreath");
            breath.Play(.2f, 85);
        }

        protected override void TickSoundPatches()
        {
            base.TickSoundPatches();
            breath?.Tick();
        }

        protected override void StopLoopingSounds()
        {
            breath?.Destroy();
            breath = null;
            base.StopLoopingSounds();
        }

        protected override void PrescheduleThink()
        {
            base.PrescheduleThink();
            bool near = m_hEnemy && EnemyDistance() < 300;
            if (near == nearEnemy) return;
            nearEnemy = near;
            breath?.ChangeVolume(near ? .6f : .2f, 1.5f);
            breath?.ChangePitch(near ? Random.Range(100, 121) : 85, 1.5f);
        }

        bool Ready => remaining > 0 && !COND_NEW_ENEMY && Time.time >= nextThrow;
        protected override int RangeAttack1Conditions(float dot, float dist) =>
            Ready && dist >= 12 && dist <= 256 && dot >= .6f ? (int)Cond.CanAttack : 0;
        protected override int RangeAttack2Conditions(float dot, float dist) =>
            Ready && dist >= 250 && dist <= 800 && dot >= .6f ? (int)Cond.CanAttack : 0;

        protected override void OnScheduleChange()
        {
            base.OnScheduleChange();
            if (COND_NEW_ENEMY) nextThrow = Time.time + Random.Range(1f, 2f);
            if (inHand) { inHand = false; SetZombieModel(); }
        }

        protected override Sched TranslateSchedule(Sched s) => s switch
        {
            Sched.RangeAttack1 => Sched.ZombiePoisonRangeAttack1,
            Sched.RangeAttack2 => Sched.ZombiePoisonRangeAttack2,
            _ => base.TranslateSchedule(s)
        };

        protected override IEnumerator BuildSchedule(Sched s)
        {
            if (s != Sched.ZombiePoisonRangeAttack1 && s != Sched.ZombiePoisonRangeAttack2)
            {
                yield return base.BuildSchedule(s);
                yield break;
            }
            StopMoving();
            yield return TaskFaceEnemy();
            yield return TaskPlayActivity(s == Sched.ZombiePoisonRangeAttack1 ? "ACT_RANGE_ATTACK1" : "ACT_RANGE_ATTACK2", true);
        }

        protected override void HandleAnimEvent(StudioAnimLibrary.Event e)
        {
            switch (e.name)
            {
                case "AE_ZOMBIE_POISON_THROW_WARN_SOUND": EmitSound("NPC_PoisonZombie.ThrowWarn"); return;
                case "AE_ZOMBIE_POISON_THROW_SOUND": EmitSound("NPC_PoisonZombie.Throw"); return;
                case "AE_ZOMBIE_POISON_PICKUP_CRAB":
                    inHand = remaining > 0;
                    SetZombieModel();
                    return;
                case "AE_ZOMBIE_POISON_THROW_CRAB":
                    if (remaining == 0) return;
                    remaining--;
                    inHand = false;
                    SetZombieModel();
                    if (IsNetworkReplica) return;
                    nextThrow = Time.time + Random.Range(4f, 10f);
                    if (!GetAttachment("headcrab5", out var pos, out _)) pos = EyePosition();
                    if (Plugin.Instance.SpawnHeadcrab(pos, transform.rotation, HeadcrabKind) is Headcrab crab)
                    {
                        if (isBeingMindControlled)
                            crab.ThrownFromZombie(PossessionAimVictim(PossessionAimDirection, ThrowReach * HU), PossessedTarget(ThrowReach * HU), transform.eulerAngles.y, IsOnFire());
                        else crab.ThrownFromZombie(m_hEnemy, m_hEnemy ? EnemyCenter() : (Vector3?)null, transform.eulerAngles.y, IsOnFire());
                    }
                    return;
                case "AE_ZOMBIE_POISON_SPIT":
                    if (!IsNetworkReplica) ClawAttack(70, sk_zombie_poison_dmg_spit.GetFloat(), transform.forward * 200, BloodOrigin.Bite);
                    return;
            }
            base.HandleAnimEvent(e);
        }

        const float ThrowReach = 800;

        protected internal override bool UsePossessedSecondary(Vector3 aim)
        {
            if (PlayingOnce) return true;
            if (remaining <= 0 || Time.time < nextThrow) return base.UsePossessedSecondary(aim);
            float distance = (PossessionAimPoint(aim, ThrowReach * HU) - transform.position).magnitude / HU;
            PlayActivityOnce(distance <= 256 ? "ACT_RANGE_ATTACK1" : "ACT_RANGE_ATTACK2");
            return true;
        }

        protected internal override void OnPossessed()
        {
            base.OnPossessed();
            if (!inHand) return;
            inHand = false;
            SetZombieModel();
        }

        protected override void OnTakeDamage_Alive(float damage)
        {
            lastDamage = damage;
            base.OnTakeDamage_Alive(damage);
        }

        protected override void ZombieKilled()
        {
            if (IsNetworkReplica)
            {
                remaining = 0;
                inHand = false;
                SetZombieModel();
                return;
            }
            float scale = m_eDamageType == DamageType.Blast && lastDamage > 10 ? lastDamage * .1f : 2;
            while (remaining > 0)
            {
                string slot = inHand ? "headcrab5" : "headcrab" + (remaining + 1);
                inHand = false;
                remaining--;
                GetAttachment(slot, out var pos, out var rot);
                if (HeadcrabFits(pos) && Plugin.Instance.SpawnHeadcrab(pos, rot, HeadcrabKind) is Headcrab crab)
                    crab.EjectedFromZombie(rot.eulerAngles, scale, m_hEnemy, IsOnFire());
            }
            SetZombieModel();
        }

        protected override string NPC_TranslateActivity(string act) =>
            IsOnFire() && (act == "ACT_WALK" || act == "ACT_RUN") ? "ACT_ZOM_WALK_ON_FIRE" : base.NPC_TranslateActivity(act);
        protected override bool ShouldPlayIdleSound() => true;
        protected override string GetMoanSound(int n) => "NPC_PoisonZombie.Moan1";
        protected override void IdleSound() => EmitSound("NPC_PoisonZombie.Idle");
        protected override void PainSound() => EmitSound("NPC_PoisonZombie.Pain");
        protected override void DeathSound() { if (m_eDamageType != DamageType.Blast) EmitSound("NPC_PoisonZombie.Die"); }
        protected override void AlertSound() => EmitSound("NPC_PoisonZombie.Alert");
        protected override void AttackSound() => EmitSound("NPC_PoisonZombie.Attack");
        protected override void AttackHitSound() => EmitSound("Zombie.AttackHit");
        protected override void AttackMissSound() => EmitSound("Zombie.AttackMiss");
        protected override void FootstepSound(bool right) => EmitSound(right ? "NPC_PoisonZombie.FootstepRight" : "NPC_PoisonZombie.FootstepLeft");
    }
}
