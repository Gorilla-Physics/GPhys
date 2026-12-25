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
using UnityEngine;

namespace GPhys.Types.Objects
{
    public sealed class Zombie : BaseZombie
    {
        public static GConsole.ConVar sk_zombie_health = new GConsole.ConVar("sk_zombie_health", "50", "Classic zombie health.");

        protected override string ZombieKey => m_fIsTorso ? TorsoKey : "ZombieClassic";
        protected override string LegsKey => "ZombieClassicLegs";
        protected override string TorsoKey => "ZombieClassicTorso";
        protected override HeadcrabType HeadcrabKind => HeadcrabType.Normal;
        protected override float SpawnHealth => sk_zombie_health.GetFloat();
        protected override bool CanBecomeLiveTorso() => !m_fIsHeadless && !m_fIsTorso;
        protected override BaseZombie SpawnLiveTorso(Vector3 position, Quaternion rotation) =>
            Plugin.Instance.SpawnZombie(position, rotation, true);

        protected override void ZombieSpawn() => m_flNextMoanSound = Time.time + Random.Range(1f, 4f);

        protected override void PrescheduleThink()
        {
            base.PrescheduleThink();
            if (Time.time < m_flNextMoanSound) return;
            bool play = CanPlayMoanSound();
            if (play && !SuppressSourceIdleVoice) IdleSound();
            m_flNextMoanSound = Time.time + (play ? Random.Range(2f, 5f) : Random.Range(1f, 2f));
        }

        protected override string NPC_TranslateActivity(string act) =>
            base.NPC_TranslateActivity(act == "ACT_RUN" ? "ACT_WALK" : act);

        protected override Sched SelectSchedule() =>
            COND_PHYSICS_DAMAGE && !m_fIsTorso && !COND_ZOMBIE_RELEASECRAB ? Sched.FlinchPhysics : base.SelectSchedule();

        protected override Sched SelectFailSchedule(Sched failed, bool pathFailure)
        {
            if (failed == Sched.ZombieChaseEnemy && pathFailure && m_hEnemy) return Sched.ZombieChargeEnemy;
            if (failed == Sched.ZombieChargeEnemy) return Sched.ZombieWanderAngrily;
            return base.SelectFailSchedule(failed, pathFailure);
        }

        protected override IEnumerator BuildSchedule(Sched s)
        {
            switch (s)
            {
                case Sched.FlinchPhysics:
                    StopMoving();
                    yield return TaskPlayActivity("ACT_FLINCH_PHYSICS", false);
                    break;
                case Sched.ZombieChargeEnemy:
                    if (!MoveTo(m_vecEnemyLKP, WalkActivity, 12 * HU)) TaskFail("cannot reach last enemy position");
                    else yield return TaskWaitForMovement(() => COND_CAN_MELEE_ATTACK1);
                    break;
                case Sched.ZombieWanderAngrily:
                    StopMoving();
                    if (!m_fIsTorso) yield return TaskPlayActivity("ACT_ZOMBIE_TANTRUM", true);
                    if (TaskWander(48, 240)) yield return TaskWaitForMovement(() => COND_CAN_MELEE_ATTACK1);
                    break;
                default: yield return base.BuildSchedule(s); break;
            }
        }

        protected override void OnIgnited()
        {
            MoanSound(envDefaultZombieMoanVolume);
            m_pMoanSound?.ChangePitch(120, 1);
            m_pMoanSound?.ChangeVolume(1, 1);
        }

        protected override void Extinguish()
        {
            m_pMoanSound?.ChangeVolume(0, 2);
            ZombieSpawn();
        }

        protected override string GetMoanSound(int n) => "NPC_BaseZombie.Moan" + (1 + n % 4);
        protected override void PainSound() { if (!IsOnFire()) EmitSound("Zombie.Pain"); }
        protected override void DeathSound() => EmitSound("Zombie.Die");
        protected override void AlertSound()
        {
            EmitSound("Zombie.Alert");
            m_flNextMoanSound += Random.Range(2f, 4f);
        }
        protected override void IdleSound() { if (!m_fIsHeadless) EmitSound("Zombie.Idle"); }
        protected override void AttackSound() => EmitSound("Zombie.Attack");
        protected override void AttackHitSound() => EmitSound("Zombie.AttackHit");
        protected override void AttackMissSound() => EmitSound("Zombie.AttackMiss");
        protected override void FootstepSound(bool right) => EmitSound(right ? "Zombie.FootstepRight" : "Zombie.FootstepLeft");
        protected override void FootscuffSound(bool right) => EmitSound(right ? "Zombie.ScuffRight" : "Zombie.ScuffLeft");
    }
}
