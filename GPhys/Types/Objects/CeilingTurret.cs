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
using GPhys.PhysNetwork;
using System;
using UnityEngine;
using static GPhys.Types.Objects.CombineTurrets;
using DamageType = GPhys.Types.GTHealth.DamageType;
using Random = UnityEngine.Random;

namespace GPhys.Types.Objects
{
    public class CeilingTurret : GNPC, ITurretAnimEvents
    {
        public static GConsole.ConVar g_debug_turret_ceiling = new("g_debug_turret_ceiling", "0", "draw ceiling turret aim lines");

        public override bool CanBleed => false;
        public override string NpcClass => m_bEnabled ? "Combine" : "Machine";

        public const int SF_CEILING_TURRET_AUTOACTIVATE = 0x20;
        public const int SF_CEILING_TURRET_STARTINACTIVE = 0x40;
        public const int SF_CEILING_TURRET_NEVERRETIRE = 0x80;
        public const int SF_CEILING_TURRET_OUT_OF_AMMO = 0x100;

        const float CEILING_TURRET_RANGE = 1500f;
        const float CEILING_TURRET_MAX_WAIT = 5f;
        const float CEILING_TURRET_PING_TIME = 1f;
        const float CEILING_TURRET_RETRACT_HEIGHT = 24f;
        const float CEILING_TURRET_DEPLOY_HEIGHT = 64f;

        const string ACT_CEILING_TURRET_CLOSED_IDLE = "idle", ACT_CEILING_TURRET_OPEN = "deploy", ACT_CEILING_TURRET_OPEN_IDLE = "idlealert",
            ACT_CEILING_TURRET_FIRE = "fire", ACT_CEILING_TURRET_CLOSE = "retract";
        const string ACT_CEILING_TURRET_DRYFIRE = null;

        public enum turretState_e { TURRET_SEARCHING, TURRET_AUTO_SEARCHING, TURRET_ACTIVE, TURRET_DEPLOYING, TURRET_RETIRING, TURRET_DEAD }
        public enum eyeState_t { TURRET_EYE_SEE_TARGET, TURRET_EYE_SEEKING_TARGET, TURRET_EYE_DORMANT, TURRET_EYE_DEAD, TURRET_EYE_DISABLED }

        public int m_spawnflags = SF_CEILING_TURRET_AUTOACTIVATE;

        Animator animator;
        Transform m_muzzle, m_eye;
        BoxCollider m_hull;
        AudioSource[] chans;
        TurretGlow m_pEyeGlow;
        TurretAimPose m_poseAim_Yaw, m_poseAim_Pitch;

        Action m_pfnThink;
        string m_thinkName = "";
        float m_flNextThinkTime;

        bool m_bAutoStart, m_bActive, m_bBlinkState, m_bEnabled, m_bTakeDamage = true, m_bLifeDead;
        float m_flShotTime, m_flLastSight, m_flPingTime;
        float m_iMinHealthDmg;
        Vector2 m_vecGoalAngles;
        Transform m_hEnemy;
        string m_activity = ACT_CEILING_TURRET_CLOSED_IDLE;

        protected override void Start()
        {
            deathCreatesRagdoll = false;
            maxHealth = 1000f;
            base.Start();
            Spawn();
        }

        void Spawn()
        {
            animator = GetComponentInChildren<Animator>();
            if (animator && !animator.TryGetComponent<TurretAnimEvents>(out _))
                animator.gameObject.AddComponent<TurretAnimEvents>().owner = this;
            m_muzzle = Find(transform, "eyes");
            m_eye = Find(transform, "light");
            m_hull = GetComponent<BoxCollider>();
            chans = MakeChannels(transform);
            IgnoreOwnCollisions(transform);

            m_poseAim_Yaw = new TurretAimPose(Find(transform, "LeftRight"), -180f, 180f, -180f, 180f, 360f,
                new Quaternion(1f, 0f, 0f, 0f), new Quaternion(-0.70709229f, 0f, 0f, 0.70712128f), Quaternion.identity,
                new Quaternion(0.70709229f, 0f, 0f, 0.70712128f), new Quaternion(1f, 0f, 0f, 0f));
            m_poseAim_Pitch = new TurretAimPose(Find(transform, "UpDown"), -45f, 90f, -90f, 90f, 0f,
                new Quaternion(0f, 0f, 0.48001099f, 0.87726248f), new Quaternion(0f, 0f, -0.70709229f, 0.70712128f));

            currentHealth = maxHealth = 1000f;
            SetHeight(CEILING_TURRET_RETRACT_HEIGHT);
            m_poseAim_Yaw.Set(0f);
            m_poseAim_Pitch.Set(0f);

            m_pEyeGlow = TurretGlow.Create("CeilingTurretEyeGlow", m_eye ? m_eye : transform, "Icons/sprites/glow1", 64f);
            if (m_pEyeGlow)
            {
                m_pEyeGlow.SetColor(255, 0, 0);
                m_pEyeGlow.SetBrightness(128);
            }

            m_bAutoStart = (m_spawnflags & SF_CEILING_TURRET_AUTOACTIVATE) != 0;
            m_bEnabled = (m_spawnflags & SF_CEILING_TURRET_STARTINACTIVE) == 0;

            if (m_bAutoStart && m_bEnabled)
            {
                SetThink(AutoSearchThink);
                SetEyeState(eyeState_t.TURRET_EYE_DORMANT);
            }
            else
                SetEyeState(eyeState_t.TURRET_EYE_DISABLED);

            SetNextThink(Time.time + Random.Range(0.1f, 0.3f));
            SetActivity(ACT_CEILING_TURRET_CLOSED_IDLE);
        }

        void SetThink(Action think)
        {
            m_pfnThink = think;
            m_thinkName = think?.Method.Name ?? "";
        }

        void SetNextThink(float time) => m_flNextThinkTime = time;

        protected override void Think() { }

        protected override void Update()
        {
            base.Update();
            if (IsNetworkReplica || NpcPossession.Controls(this)) return;
            if (m_pfnThink != null && Time.time >= m_flNextThinkTime)
            {
                m_flNextThinkTime = float.MaxValue;
                m_pfnThink();
            }
        }

        void LateUpdate()
        {
            m_poseAim_Yaw?.Apply();
            m_poseAim_Pitch?.Apply();
        }

        void SetActivity(string act, bool reset = false)
        {
            if (act == null) return;
            m_activity = act;
            CombineTurrets.SetActivity(animator, act, reset);
        }

        bool IsActivityFinished() => CombineTurrets.IsActivityFinished(animator, m_activity);

        const float NEXT_TICK = 0.015f;

        protected override void ApplyDamageAmount(float amount, string context)
        {
            if (!m_bTakeDamage) return;
            if (!m_bActive) amount *= 0.1f;
            if (amount < m_iMinHealthDmg) return;

            currentHealth -= amount;
            OnTakeDamage(amount);
            if (currentHealth <= 0f)
            {
                currentHealth = 0f;
                m_bTakeDamage = false;
                if (ExplosionLibrary.Instance) ExplosionLibrary.Instance.ExplodeVisualOnly("Default", transform.position);
                else if (HL2FXLibrary.Ready) HL2FXLibrary.Instance.Explosion(transform.position, 100f);
                PhysNetworking.PublishNpcEffect(this, "cboom", transform.position, Vector3.up);
                SetThink(DeathThink);
                StopSound(chans, "NPC_CeilingTurret.Alert");
                SetNextThink(Time.time + 0.1f);
            }
        }

        internal override void ReplayNpcEffect(string effect, Vector3 point, Vector3 direction, Vector3 extra)
        {
            if (effect == "cmuzzle" && HL2FXLibrary.Ready) HL2FXLibrary.Instance.CombineMuzzleFlashNPC(m_muzzle);
            else if (effect == "cboom" && ExplosionLibrary.Instance) ExplosionLibrary.Instance.ExplodeVisualOnly("Default", point);
            else base.ReplayNpcEffect(effect, point, direction, extra);
        }

        void Retire()
        {
            if (PreThink(turretState_e.TURRET_RETIRING)) return;

            m_vecGoalAngles = AbsAngles(transform);
            SetNextThink(Time.time + NEXT_TICK);

            if (m_activity != ACT_CEILING_TURRET_CLOSE)
            {
                SetEyeState(eyeState_t.TURRET_EYE_DORMANT);
                SetActivity(ACT_CEILING_TURRET_OPEN_IDLE);
                if (!UpdateFacing())
                {
                    SetActivity(ACT_CEILING_TURRET_CLOSE);
                    EmitSound(chans, "NPC_CeilingTurret.Retire");
                }
            }
            else if (IsActivityFinished())
            {
                SetHeight(CEILING_TURRET_RETRACT_HEIGHT);
                m_bActive = false;
                m_flLastSight = 0;
                SetActivity(ACT_CEILING_TURRET_CLOSED_IDLE);
                if (m_bAutoStart)
                {
                    SetThink(AutoSearchThink);
                    SetNextThink(Time.time + 0.05f);
                }
                else
                {
                    SetEyeState(eyeState_t.TURRET_EYE_DISABLED);
                    SetThink(null);
                }
            }
        }

        void Deploy()
        {
            if (PreThink(turretState_e.TURRET_DEPLOYING)) return;

            m_vecGoalAngles = AbsAngles(transform);
            SetNextThink(Time.time + NEXT_TICK);
            SetEyeState(eyeState_t.TURRET_EYE_SEE_TARGET);

            if (m_activity != ACT_CEILING_TURRET_OPEN)
            {
                m_bActive = true;
                SetActivity(ACT_CEILING_TURRET_OPEN);
                EmitSound(chans, "NPC_CeilingTurret.Deploy");
            }

            if (IsActivityFinished())
            {
                SetHeight(CEILING_TURRET_DEPLOY_HEIGHT);
                SetActivity(ACT_CEILING_TURRET_OPEN_IDLE);
                m_flShotTime = Time.time + 1f;
                SetThink(SearchThink);
                EmitSound(chans, "NPC_CeilingTurret.Move");
            }

            SetLastSightTime();
        }

        void SetLastSightTime() =>
            m_flLastSight = (m_spawnflags & SF_CEILING_TURRET_NEVERRETIRE) != 0 ? float.MaxValue : Time.time + CEILING_TURRET_MAX_WAIT;

        float MaxYawSpeed() => 360f;

        bool UpdateFacing()
        {
            bool moved = CombineTurrets.UpdateFacing(m_muzzle, m_vecGoalAngles, 0.1f * MaxYawSpeed(), m_poseAim_Pitch, m_poseAim_Yaw);
            if (g_debug_turret_ceiling.GetBool() && m_muzzle)
            {
                Debug.DrawLine(m_muzzle.position, m_muzzle.position + m_muzzle.forward * (256f * HU), Color.yellow, 0.05f);
                Debug.DrawLine(m_muzzle.position, m_muzzle.position + AngleVectors(m_vecGoalAngles) * (256f * HU), Color.red, 0.05f);
            }
            return moved;
        }

        bool FVisibleTurret(Transform target)
        {
            if (CombineTurrets.FVisible(this, EyePosition(), target)) return true;
            Vector3 from = EyePosition(), to = BodyTarget(target);
            if (Physics.Linecast(from, to, out var hit, ~LayerMask.GetMask("Ignore Raycast", "Gorilla Trigger"), QueryTriggerInteraction.Ignore))
            {
                var blocker = AGrunt.HitTarget(hit.collider);
                if (blocker && Hostile(this, blocker)) return true;
            }
            return false;
        }

        void ActiveThink()
        {
            if (PreThink(turretState_e.TURRET_ACTIVE)) return;

            SetNextThink(Time.time + 0.1f);

            if (!m_bActive || !m_hEnemy)
            {
                m_hEnemy = null;
                SetLastSightTime();
                SetThink(SearchThink);
                m_vecGoalAngles = AbsAngles(transform);
                return;
            }

            Vector3 vecMid = m_muzzle ? m_muzzle.position : EyePosition();
            Vector3 vecMidEnemy = AGrunt.AimPoint(m_hEnemy);
            bool bEnemyVisible = FInViewCone(m_hEnemy) && FVisibleTurret(m_hEnemy) && IsAlive(m_hEnemy);

            Vector3 vecDirToEnemy = vecMidEnemy - vecMid;
            float flDistToEnemy = vecDirToEnemy.magnitude / HU;
            vecDirToEnemy.Normalize();
            Vector2 vecAnglesToEnemy = CombineTurrets.VectorAngles(ToSource((AGrunt.AimPoint(m_hEnemy) - vecMid).normalized));

            if (!bEnemyVisible || flDistToEnemy > CEILING_TURRET_RANGE)
            {
                if (m_flLastSight != 0f)
                    m_flLastSight = Time.time + 0.5f;
                else if (Time.time > m_flLastSight)
                {
                    m_hEnemy = null;
                    SetLastSightTime();
                    SetThink(SearchThink);
                    m_vecGoalAngles = AbsAngles(transform);
                    return;
                }
                bEnemyVisible = false;
            }

            Vector3 vecMuzzle = m_muzzle.position, vecMuzzleDir = m_muzzle.forward;

            if (m_flShotTime < Time.time)
            {
                if (Vector3.Dot(vecDirToEnemy, vecMuzzleDir) >= 0.9848f)
                {
                    SetActivity((m_spawnflags & SF_CEILING_TURRET_OUT_OF_AMMO) != 0 ? ACT_CEILING_TURRET_DRYFIRE : ACT_CEILING_TURRET_FIRE, true);
                    Shoot(vecMuzzle, vecMuzzleDir);
                }
            }
            else
                SetActivity(ACT_CEILING_TURRET_OPEN_IDLE);

            if (bEnemyVisible) m_vecGoalAngles = vecAnglesToEnemy;

            UpdateFacing();
        }

        void SearchThink()
        {
            if (PreThink(turretState_e.TURRET_SEARCHING)) return;

            SetNextThink(Time.time + 0.05f);
            SetActivity(ACT_CEILING_TURRET_OPEN_IDLE);

            if (m_hEnemy && !IsAlive(m_hEnemy)) m_hEnemy = null;
            if (!m_hEnemy) m_hEnemy = BestEnemy();

            if (m_hEnemy)
            {
                m_flShotTime = Time.time + (IsPlayer(m_hEnemy) ? 0.5f : 0.1f);
                m_flLastSight = 0;
                SetThink(ActiveThink);
                SetEyeState(eyeState_t.TURRET_EYE_SEE_TARGET);
                EmitSound(chans, "NPC_CeilingTurret.Active");
                return;
            }

            if (Time.time > m_flLastSight)
            {
                m_flLastSight = 0;
                SetThink(Retire);
                return;
            }

            m_vecGoalAngles.x = 15f;
            m_vecGoalAngles.y = AbsAngles(transform).y + Mathf.Sin(Time.time * 2f) * 45f;
            UpdateFacing();
            Ping();
        }

        void AutoSearchThink()
        {
            if (PreThink(turretState_e.TURRET_AUTO_SEARCHING)) return;

            SetNextThink(Time.time + Random.Range(0.2f, 0.4f));

            if (m_hEnemy && !IsAlive(m_hEnemy)) m_hEnemy = null;
            if (!m_hEnemy) m_hEnemy = BestEnemy();

            if (m_hEnemy)
            {
                SetThink(Deploy);
                EmitSound(chans, "NPC_CeilingTurret.Alert");
            }
        }

        void Shoot(Vector3 vecSrc, Vector3 vecDirToEnemy)
        {
            if ((m_spawnflags & SF_CEILING_TURRET_OUT_OF_AMMO) != 0)
            {
                EmitSound(chans, "NPC_FloorTurret.DryFire");
                EmitSound(chans, "NPC_CeilingTurret.Activate");
                m_flShotTime = Random.value > 0.7f ? Time.time + Random.Range(0.5f, 1.5f) : Time.time;
                return;
            }

            Vector3 dir = m_hEnemy ? (BodyTarget(m_hEnemy) - vecSrc).normalized
                                   : ApplySpread(vecDirToEnemy, VECTOR_CONE_5DEGREES * ProficiencySpread[WEAPON_PROFICIENCY_PERFECT]);
            FireBullet(this, BulletType.AR2, vecSrc, dir, sk_npc_dmg_ar2.GetFloat(), "Ceiling Turret");
            EmitSound(chans, "NPC_CeilingTurret.ShotSounds");
            DoMuzzleFlash();
        }

        void DoMuzzleFlash()
        {
            if (HL2FXLibrary.Ready) HL2FXLibrary.Instance.CombineMuzzleFlashNPC(m_muzzle);
            PhysNetworking.PublishNpcEffect(this, "cmuzzle", m_muzzle.position, m_muzzle.forward);
        }

        public void HandleAnimEvent(int id, string options) { }

        bool PreThink(turretState_e state) => false;

        public override Vector3 EyePosition() => transform.TransformPoint(new Vector3(0f, -0.95f, 0f));

        public override Vector3 WorldSpaceCenter() => m_hull ? m_hull.bounds.center : transform.position;

        bool FInViewCone(Transform target)
        {
            Vector3 los = BodyTarget(target) - EyePosition();
            los.y = 0f;
            Vector3 facing = transform.forward;
            facing.y = 0f;
            return Vector3.Dot(los.normalized, facing.normalized) > 0f;
        }

        Transform BestEnemy()
        {
            Transform best = null;
            float bestDist = float.MaxValue;
            Vector3 eye = EyePosition();
            foreach (var t in Candidates(this))
            {
                if (!Hostile(this, t) || t.GetComponentInParent<CeilingTurret>()) continue;
                float d = (BodyTarget(t) - eye).magnitude / HU;
                if (d > CEILING_TURRET_RANGE || d >= bestDist || !FInViewCone(t) || !FVisibleTurret(t)) continue;
                best = t;
                bestDist = d;
            }
            return best;
        }

        public override Transform Look() => m_hEnemy;

        void SetEyeState(eyeState_t state)
        {
            if (!m_pEyeGlow) return;
            switch (state)
            {
                default:
                case eyeState_t.TURRET_EYE_SEE_TARGET:
                    m_pEyeGlow.SetColor(255, 0, 0);
                    m_pEyeGlow.SetBrightness(164, 0.1f);
                    m_pEyeGlow.SetScale(0.4f, 0.1f);
                    break;
                case eyeState_t.TURRET_EYE_SEEKING_TARGET:
                    m_bBlinkState = !m_bBlinkState;
                    m_pEyeGlow.SetColor(255, 128, 0);
                    if (m_bBlinkState)
                    {
                        m_pEyeGlow.SetScale(0.25f, 0.1f);
                        m_pEyeGlow.SetBrightness(164, 0.1f);
                    }
                    else
                    {
                        m_pEyeGlow.SetScale(0.2f, 0.1f);
                        m_pEyeGlow.SetBrightness(64, 0.1f);
                    }
                    break;
                case eyeState_t.TURRET_EYE_DORMANT:
                    m_pEyeGlow.SetColor(0, 255, 0);
                    m_pEyeGlow.SetScale(0.1f, 0.5f);
                    m_pEyeGlow.SetBrightness(64, 0.5f);
                    break;
                case eyeState_t.TURRET_EYE_DEAD:
                    m_pEyeGlow.SetColor(255, 0, 0);
                    m_pEyeGlow.SetScale(0.1f, 3f);
                    m_pEyeGlow.SetBrightness(0, 3f);
                    break;
                case eyeState_t.TURRET_EYE_DISABLED:
                    m_pEyeGlow.SetColor(0, 255, 0);
                    m_pEyeGlow.SetScale(0.1f, 1f);
                    m_pEyeGlow.SetBrightness(0, 1f);
                    break;
            }
        }

        void Ping()
        {
            if (m_flPingTime > Time.time) return;
            EmitSound(chans, "NPC_CeilingTurret.Ping");
            SetEyeState(eyeState_t.TURRET_EYE_SEEKING_TARGET);
            m_flPingTime = Time.time + CEILING_TURRET_PING_TIME;
        }

        public void Toggle()
        {
            if (m_bEnabled) Disable();
            else Enable();
        }

        public void Enable()
        {
            if (m_bLifeDead) return;
            m_bEnabled = true;
            if ((m_spawnflags & SF_CEILING_TURRET_AUTOACTIVATE) != 0) m_bAutoStart = true;
            SetThink(Deploy);
            SetNextThink(Time.time + 0.05f);
        }

        public void Disable()
        {
            if (m_bLifeDead) return;
            m_bEnabled = false;
            m_bAutoStart = false;
            m_hEnemy = null;
            SetThink(Retire);
            SetNextThink(Time.time + 0.1f);
        }

        void DeathThink()
        {
            if (PreThink(turretState_e.TURRET_DEAD)) return;

            m_vecGoalAngles = AbsAngles(transform);
            SetNextThink(Time.time + NEXT_TICK);

            if (!m_bLifeDead)
            {
                m_bLifeDead = true;
                EmitSound(chans, "NPC_CeilingTurret.Die");
                SetActivity(ACT_CEILING_TURRET_CLOSE);
                if (!isDead) Die();
            }

            Bounds b = m_hull ? m_hull.bounds : new Bounds(transform.position, Vector3.one * (32f * HU));
            Vector3 pos = new Vector3(Random.Range(b.min.x, b.max.x), Random.Range(b.min.y, b.max.y), Random.Range(b.min.z, b.max.z));
            if (HL2FXLibrary.Ready)
            {
                HL2FXLibrary.Instance.Smoke(pos, 2.5f);
                HL2FXLibrary.Instance.Sparks(pos, 1, 1, Random.onUnitSphere);
            }

            if (IsActivityFinished() && !UpdateFacing())
            {
                SetHeight(CEILING_TURRET_RETRACT_HEIGHT);
                SetThink(null);
            }
        }

        protected override void OnDie() => Log.Chatty($"{name} went bang");

        public override void Gib() { }

        void SetHeight(float height)
        {
            if (!m_hull) return;
            m_hull.center = new Vector3(0f, -height * 0.5f * HU, 0f);
            m_hull.size = new Vector3(32f, height, 32f) * HU;
        }

        public override string GetCurrentState() => m_thinkName;

        public override void HandleForceChangeState(string newState)
        {
            switch (newState)
            {
                case "Enable": Enable(); break;
                case "Disable": Disable(); break;
                case "Toggle": Toggle(); break;
                case "DepleteAmmo": m_spawnflags |= SF_CEILING_TURRET_OUT_OF_AMMO; break;
                case "RestoreAmmo": m_spawnflags &= ~SF_CEILING_TURRET_OUT_OF_AMMO; break;
            }
        }

        protected override void HandleStateChange() { }

        protected internal override float PossessedAttackInterval => .1f;

        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            if (reload || !m_muzzle || !ShootLibrary.Instance || m_bLifeDead) return false;
            if (!m_bActive)
            {
                m_bActive = true;
                SetHeight(CEILING_TURRET_DEPLOY_HEIGHT);
                SetActivity(ACT_CEILING_TURRET_OPEN_IDLE);
            }
            m_vecGoalAngles = CombineTurrets.VectorAngles(ToSource(aim.normalized));
            UpdateFacing();
            SetActivity(ACT_CEILING_TURRET_FIRE, true);
            FireBullet(this, BulletType.AR2, m_muzzle.position, ApplySpread(aim, VECTOR_CONE_5DEGREES), sk_npc_dmg_ar2.GetFloat(), "Ceiling Turret");
            EmitSound(chans, "NPC_CeilingTurret.ShotSounds");
            DoMuzzleFlash();
            return true;
        }
    }
}
