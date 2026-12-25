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
    public sealed class Zombine : BaseZombie
    {
        public static GConsole.ConVar sk_zombie_soldier_health = new GConsole.ConVar("sk_zombie_soldier_health", "100", "Zombine health.");

        const float MIN_SPRINT_TIME = 3.5f;
        const float MAX_SPRINT_TIME = 5.5f;
        const float MAX_SPRINT_DISTANCE = 1024;
        const int SPRINT_CHANCE_VALUE = 10;
        const float GRENADE_PULL_MAX_DISTANCE = 256;
        const int ZOMBINE_MAX_GRENADES = 1;
        const float GRENADE_FUSE = 3.5f;
        const float GRENADE_DAMAGE = 200;
        const float GRENADE_RADIUS = 250;

        static float g_flZombineGrenadeTimes;

        float m_flSprintTime;
        float m_flSprintRestTime;
        float m_flSuperFastAttackTime;
        float m_flGrenadePullTime;
        int m_iGrenadeCount;
        ExplosiveObject m_hGrenade;
        bool COND_ZOMBINE_GRENADE;

        protected override string ZombieKey => "Zombine";
        protected override string LegsKey => "ZombineLegs";
        protected override string TorsoKey => "ZombineTorso";
        protected override HeadcrabType HeadcrabKind => HeadcrabType.Normal;
        protected override float SpawnHealth => sk_zombie_soldier_health.GetFloat();

        public bool IsSprinting => m_flSprintTime > Time.time;
        public bool HasGrenade => m_hGrenade;

        protected override void ZombieSpawn()
        {
            m_fIsTorso = false;
            m_flSprintTime = 0;
            m_flSprintRestTime = 0;
            m_flNextMoanSound = Time.time + Random.Range(1f, 4f);
            g_flZombineGrenadeTimes = Time.time;
            m_flGrenadePullTime = Time.time;
            m_iGrenadeCount = ZOMBINE_MAX_GRENADES;
        }

        protected override void PrescheduleThink()
        {
            GatherGrenadeConditions();
            if (Time.time > m_flNextMoanSound)
            {
                if (CanPlayMoanSound())
                {
                    if (!SuppressSourceIdleVoice) IdleSound();
                    m_flNextMoanSound = Time.time + Random.Range(10f, 15f);
                }
                else m_flNextMoanSound = Time.time + Random.Range(2.5f, 5f);
            }
            base.PrescheduleThink();
        }

        protected override void OnScheduleChange()
        {
            if (COND_CAN_MELEE_ATTACK1 && IsSprinting) m_flSuperFastAttackTime = Time.time + 1;
            base.OnScheduleChange();
        }

        protected override Sched SelectSchedule()
        {
            if (currentHealth <= 0) return base.SelectSchedule();
            if (COND_ZOMBINE_GRENADE)
            {
                COND_ZOMBINE_GRENADE = false;
                return Sched.ZombinePullGrenade;
            }
            return base.SelectSchedule();
        }

        protected override bool IsScheduleInterrupted() =>
            (COND_ZOMBINE_GRENADE && m_eSched != Sched.ZombinePullGrenade) || base.IsScheduleInterrupted();

        protected override IEnumerator BuildSchedule(Sched s)
        {
            if (s == Sched.ZombinePullGrenade) return SchedPullGrenade();
            return base.BuildSchedule(s);
        }

        IEnumerator SchedPullGrenade()
        {
            StopMoving();
            yield return TaskPlayActivity("ACT_ZOMBINE_GRENADE_PULL", false);
        }

        protected override string NPC_TranslateActivity(string baseAct)
        {
            if (baseAct == "ACT_MELEE_ATTACK1" && (m_flSuperFastAttackTime > Time.time || HasGrenade)) return "ACT_ZOMBINE_ATTACK_FAST";
            if (baseAct == "ACT_IDLE" && HasGrenade) return "ACT_ZOMBINE_GRENADE_IDLE";
            return base.NPC_TranslateActivity(baseAct);
        }

        protected override int MeleeAttack1Conditions(float flDot, float flDist)
        {
            int iBase = base.MeleeAttack1Conditions(flDot, flDist);
            if (HasGrenade && iBase == (int)Cond.CanAttack) StopSprint();
            return iBase;
        }

        void GatherGrenadeConditions()
        {
            if (m_iGrenadeCount <= 0) return;
            if (g_flZombineGrenadeTimes > Time.time) return;
            if (m_flGrenadePullTime > Time.time) return;
            if (m_flSuperFastAttackTime >= Time.time) return;
            if (HasGrenade) return;
            if (!m_hEnemy) return;
            if (!ClearLine(EyePosition(), AGrunt.AimPoint(m_hEnemy), m_hEnemy)) return;
            if (IsSprinting) return;
            if (IsOnFire()) return;

            var pPlayer = GlobalGorillaTransform;
            if (!pPlayer || !ClearLine(PlayerEye(pPlayer), WorldSpaceCenter(), transform)) return;
            float flLengthToPlayer = (pPlayer.position - transform.position).magnitude / HU;
            float flLengthToEnemy = flLengthToPlayer;
            if (pPlayer != m_hEnemy) flLengthToEnemy = (m_hEnemy.position - transform.position).magnitude / HU;
            if (flLengthToPlayer <= GRENADE_PULL_MAX_DISTANCE && flLengthToEnemy <= GRENADE_PULL_MAX_DISTANCE)
            {
                float flPullChance = 1 - flLengthToEnemy / GRENADE_PULL_MAX_DISTANCE;
                m_flGrenadePullTime = Time.time + .5f;
                if (flPullChance >= Random.Range(0f, 1f))
                {
                    g_flZombineGrenadeTimes = Time.time + 10;
                    COND_ZOMBINE_GRENADE = true;
                }
            }
        }

        static Vector3 PlayerEye(Transform player)
        {
            var cam = Camera.main;
            return cam ? cam.transform.position : player.position + Vector3.up * 1.5f;
        }

        void DropGrenade(Vector3 vDir)
        {
            if (!m_hGrenade) return;
            var g = m_hGrenade;
            m_hGrenade = null;
            g.transform.SetParent(null, true);
            GetAttachment("grenade_attachment", out var vGunPos, out var angles);
            g.transform.SetPositionAndRotation(vGunPos, angles);
            if (g.TryGetComponent<Rigidbody>(out var body))
            {
                body.isKinematic = false;
                body.WakeUp();
                body.AddForce(vDir * .2f * HU, ForceMode.VelocityChange);
            }
            foreach (var c in g.GetComponentsInChildren<Collider>()) c.enabled = true;
        }

        protected override void ZombieKilled()
        {
            if (HasGrenade) DropGrenade(Vector3.zero);
        }

        public override void TakeDamage(float damage, DamageType type, Vector3 hitPoint, Vector3 normalHit)
        {
            bool npcAttacker = lastAttacker == "Zombie";
            if (!isDead && !npcAttacker && type == DamageType.Bullet && HasGrenade && Actor &&
                ZombieHitTest.HitGroup(Actor.Rig, hitPoint) == 4)
            {
                DropGrenade(-normalHit * damage * 300);
                StopSprint();
            }
            base.TakeDamage(damage, type, hitPoint, normalHit);
        }

        protected override void HandleAnimEvent(StudioAnimLibrary.Event e)
        {
            if (!IsNetworkReplica && e.name == "AE_ZOMBINE_PULLPIN")
            {
                PullPin();
                return;
            }
            if (e.name == "AE_NPC_ATTACK_BROADCAST" && HasGrenade) return;
            base.HandleAnimEvent(e);
        }

        void PullPin()
        {
            GetAttachment("grenade_attachment", out var vecStart, out var angles);
            var prefab = Plugin.Instance != null ? Plugin.Instance.GrenadePrefab : null;
            if (!prefab) { Log.Warn("zombine reached for a grenade and found no Grenade_P, embarrassing"); return; }
            var grenade = Instantiate(prefab, vecStart, angles);
            HL2Grenade.Apply(grenade);
            var explosive = grenade.GetComponent<ExplosiveObject>() ?? grenade.AddComponent<ExplosiveObject>();
            explosive.Authoritative = true;
            explosive.ownerNpc = this;
            explosive.effect = grenade.GetComponentInChildren<ParticleSystem>();
            explosive.source = grenade.GetComponentInChildren<AudioSource>();
            explosive.destructOnTouch = false;
            explosive.explosionDelay = GRENADE_FUSE;
            var defaults = ExplosionLibrary.Instance?.GetExplosionData("Default");
            if (defaults != null)
                explosive.explosionData = new ExplosionLibrary.ExplosionData
                {
                    ParticlePrefab = defaults.ParticlePrefab,
                    BoomSFX = HL2Grenade.ExplosionClips.Length > 0 ? HL2Grenade.ExplosionClips : defaults.BoomSFX,
                    ExplosionForce = defaults.ExplosionForce,
                    ExplosionRadius = GRENADE_RADIUS * HU,
                    DamageAmount = GRENADE_DAMAGE,
                    IsLethal = false,
                    DamagePlayer = true
                };
            if (grenade.TryGetComponent<Rigidbody>(out var body)) body.isKinematic = true;
            foreach (var c in grenade.GetComponentsInChildren<Collider>()) c.enabled = false;
            grenade.transform.SetParent(transform, true);
            grenade.SetActive(true);
            m_hGrenade = explosive;
            EmitSound("Zombine.ReadyGrenade");
            m_iGrenadeCount--;
        }

        void LateUpdate()
        {
            if (!m_hGrenade || m_hGrenade.hasExploded) return;
            if (GetAttachment("grenade_attachment", out var p, out var r)) m_hGrenade.transform.SetPositionAndRotation(p, r);
        }

        protected override string WalkActivity => isBeingMindControlled && HasGrenade ? "ACT_ZOMBINE_GRENADE_WALK" : base.WalkActivity;
        protected override string RunActivity => isBeingMindControlled && HasGrenade ? "ACT_ZOMBINE_GRENADE_RUN" : base.RunActivity;

        // he only has a few seconds of running in him, then he has to catch his breath. holding a grenade fixes that.
        protected internal override float PossessedGroundSpeed(float speed, bool sprint)
        {
            if (sprint && !IsSprinting && IsMoving && Time.time >= m_flSprintRestTime && !IsOnFire()) Sprint();
            else if (IsSprinting && (!sprint || IsOnFire())) StopSprint();
            return base.PossessedGroundSpeed(speed, sprint && IsSprinting);
        }

        protected override bool PossessedClaw()
        {
            if (IsSprinting) m_flSuperFastAttackTime = Time.time + 1;
            return base.PossessedClaw();
        }

        protected internal override bool UsePossessedSecondary(Vector3 aim)
        {
            if (PlayingOnce) return true;
            if (m_iGrenadeCount > 0 && !HasGrenade && !IsOnFire() && PlayActivityOnce("ACT_ZOMBINE_GRENADE_PULL")) return true;
            return base.UsePossessedSecondary(aim);
        }

        bool AllowedToSprint()
        {
            if (IsOnFire()) return false;
            if (IsSprinting) return false;
            int iChance = SPRINT_CHANCE_VALUE;
            var player = GlobalGorillaTransform;
            if (player)
            {
                var cam = Camera.main;
                Transform view = cam ? cam.transform : player;
                Vector3 to = WorldSpaceCenter() - view.position;
                if (Vector3.Dot(Flat(view.forward).normalized, Flat(to).normalized) < Mathf.Cos(45 * Mathf.Deg2Rad)) iChance *= 2;
            }
            if (HasGrenade) iChance *= 4;
            if (currentHealth > maxHealth * .5f)
            {
                if (Random.Range(0, 101) > iChance) return false;
                if (m_flSprintRestTime > Time.time) return false;
            }
            float flLength = (AGrunt.AimPoint(m_hEnemy) - WorldSpaceCenter()).magnitude / HU;
            return flLength <= MAX_SPRINT_DISTANCE;
        }

        void StopSprint()
        {
            SetMovementActivity("ACT_WALK");
            m_flSprintTime = Time.time;
            m_flSprintRestTime = m_flSprintTime + Random.Range(2.5f, 5f);
        }

        void Sprint(bool bMadSprint = false)
        {
            if (IsSprinting) return;
            SetMovementActivity("ACT_RUN");
            float flSprintTime = Random.Range(MIN_SPRINT_TIME, MAX_SPRINT_TIME);
            if (HasGrenade || bMadSprint) flSprintTime = 9999;
            m_flSprintTime = Time.time + flSprintTime;
            m_flSprintRestTime = m_flSprintTime + Random.Range(2.5f, 5f);
            EmitSound("Zombine.Charge");
        }

        protected override void RunMovementTask()
        {
            if (IsOnFire() && IsSprinting) StopSprint();
            if (m_hEnemy)
            {
                if (AllowedToSprint())
                {
                    Sprint(currentHealth <= maxHealth * .5f);
                    return;
                }
                if (HasGrenade)
                {
                    SetMovementActivity(IsSprinting ? "ACT_ZOMBINE_GRENADE_RUN" : "ACT_ZOMBINE_GRENADE_WALK");
                    return;
                }
                if (MovementActivity != "ACT_WALK" && !IsSprinting) SetMovementActivity("ACT_WALK");
                else if (IsSprinting) SetMovementActivity("ACT_RUN");
            }
            else SetMovementActivity("ACT_WALK");
        }

        public void InputPullGrenade()
        {
            g_flZombineGrenadeTimes = Time.time + 5;
            COND_ZOMBINE_GRENADE = true;
        }

        public void InputStartSprint() => Sprint();

        protected override bool ShouldBecomeTorso(float flDamageThreshold) => false;

        protected override void PlayFootstep(int side, bool run) =>
            EmitSound(side == 0 ? "NPC_CombineS.RunFootstepLeft" : "NPC_CombineS.RunFootstepRight");

        protected override string GetMoanSound(int n) => "ATV_engine_null";
        protected override void MoanSound(ZombieSoundPatch.EnvelopePoint[] env) { if (IsOnFire()) base.MoanSound(env); }
        protected override void FootstepSound(bool right) => EmitSound(right ? "Zombie.FootstepRight" : "Zombie.FootstepLeft");
        protected override void FootscuffSound(bool right) => EmitSound(right ? "Zombine.ScuffRight" : "Zombine.ScuffLeft");
        protected override void AttackHitSound() => EmitSound("Zombie.AttackHit");
        protected override void AttackMissSound() => EmitSound("Zombie.AttackMiss");
        protected override void PainSound() { if (!IsOnFire()) EmitSound("Zombine.Pain"); }
        protected override void DeathSound() => EmitSound("Zombine.Die");
        protected override void AlertSound()
        {
            EmitSound("Zombine.Alert");
            m_flNextMoanSound += Random.Range(2f, 4f);
        }
        protected override void IdleSound() => EmitSound("Zombine.Idle");
        protected override void AttackSound() { }
    }
}
