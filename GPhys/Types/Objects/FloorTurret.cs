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
using GPhys.Types.Networking;
using System;
using UnityEngine;
using static GPhys.Types.Objects.CombineTurrets;
using DamageType = GPhys.Types.GTHealth.DamageType;
using Random = UnityEngine.Random;

namespace GPhys.Types.Objects
{
    public class FloorTurret : GNPC, ITurretAnimEvents
    {
        public override bool CanBleed => false;
        public override string NpcClass => m_bEnabled ? "Combine" : "Machine";

        public const int SF_FLOOR_TURRET_AUTOACTIVATE = 0x20;
        public const int SF_FLOOR_TURRET_STARTINACTIVE = 0x40;
        public const int SF_FLOOR_TURRET_FASTRETIRE = 0x80;
        public const int SF_FLOOR_TURRET_OUT_OF_AMMO = 0x100;

        const float FLOOR_TURRET_RANGE = 1200f;
        const float FLOOR_TURRET_MAX_WAIT = 5f;
        const float FLOOR_TURRET_SHORT_WAIT = 2f;
        const float FLOOR_TURRET_PING_TIME = 1f;
        const float SELF_DESTRUCT_DURATION = 4f;
        const float SELF_DESTRUCT_BEEP_MIN_DELAY = 0.1f, SELF_DESTRUCT_BEEP_MAX_DELAY = 0.75f;
        const float SELF_DESTRUCT_BEEP_MIN_PITCH = 100f, SELF_DESTRUCT_BEEP_MAX_PITCH = 225f;
        const float fMaxTipControllerVelocity = 300f * 300f, fMaxTipControllerAngularVelocity = 90f * 90f;

        const string ACT_FLOOR_TURRET_CLOSED_IDLE = "idle", ACT_FLOOR_TURRET_OPEN = "deploy", ACT_FLOOR_TURRET_OPEN_IDLE = "idlealert",
            ACT_FLOOR_TURRET_FIRE = "fire", ACT_FLOOR_TURRET_CLOSE = "retract";

        public enum turretState_e { TURRET_SEARCHING, TURRET_AUTO_SEARCHING, TURRET_ACTIVE, TURRET_SUPPRESSING, TURRET_DEPLOYING, TURRET_RETIRING, TURRET_TIPPED, TURRET_SELF_DESTRUCTING }
        public enum eyeState_t { TURRET_EYE_SEE_TARGET, TURRET_EYE_SEEKING_TARGET, TURRET_EYE_DORMANT, TURRET_EYE_DEAD, TURRET_EYE_DISABLED, TURRET_EYE_ALARM }

        public int m_spawnflags;
        public bool m_bNoAlarmSounds;

        Animator animator;
        Transform m_muzzle, m_eye;
        Rigidbody body;
        AudioSource[] chans;
        TurretGlow m_hEyeGlow;
        TurretAimPose m_poseAim_Yaw, m_poseAim_Pitch;

        Action m_pfnThink;
        string m_thinkName = "";
        float m_flNextThinkTime;

        bool m_bActive, m_bBlinkState, m_bEnabled, m_bAutoStart, m_bSelfDestructing, m_bLifeDead;
        eyeState_t m_iEyeState = eyeState_t.TURRET_EYE_DISABLED;
        Vector2 m_vecGoalAngles;
        Vector3 m_vecEnemyLKP;
        bool m_bHasEnemyLKP;
        Transform m_hEnemy;
        float m_flShotTime, m_flLastSight, m_flThrashTime, m_flPingTime, m_flNextActivateSoundTime, m_flDestructStartTime, m_flPlayerDropTime;
        string m_activity = ACT_FLOOR_TURRET_CLOSED_IDLE;

        bool m_tipEnabled = true;
        float m_tipSuspendTime;
        const float m_angularLimit = 25f;

        DamageType m_lastType;
        Vector3 m_lastPoint, m_lastNormal;
        bool m_hasLastPoint;

        protected override void Start()
        {
            deathCreatesRagdoll = false;
            maxHealth = 100f;
            base.Start();
            Spawn();
            Activate();
        }

        void Spawn()
        {
            animator = GetComponentInChildren<Animator>();
            if (animator && !animator.TryGetComponent<TurretAnimEvents>(out _))
                animator.gameObject.AddComponent<TurretAnimEvents>().owner = this;
            m_muzzle = Find(transform, "eyes");
            m_eye = Find(transform, "light");
            body = GetComponent<Rigidbody>();
            chans = MakeChannels(transform);
            IgnoreOwnCollisions(transform);

            m_poseAim_Yaw = new TurretAimPose(Find(transform, "Leftright"), -60f, 60f, -60f, 60f, 0f,
                new Quaternion(-0.5f, 0f, 0f, 0.8660254f), new Quaternion(0.5f, 0f, 0f, 0.8660254f));
            m_poseAim_Pitch = new TurretAimPose(Find(transform, "Gun"), -15f, 15f, -15f, 15f, 0f,
                new Quaternion(0f, 0f, 0.17364502f, 0.9848083f), new Quaternion(0f, 0f, -0.17364502f, 0.9848083f));

            currentHealth = maxHealth = 100f;
            m_poseAim_Yaw.Set(0f);
            m_poseAim_Pitch.Set(0f);

            m_spawnflags |= SF_FLOOR_TURRET_AUTOACTIVATE;
            m_bAutoStart = (m_spawnflags & SF_FLOOR_TURRET_AUTOACTIVATE) != 0;
            m_bEnabled = (m_spawnflags & SF_FLOOR_TURRET_STARTINACTIVE) == 0;

            if (m_bAutoStart && m_bEnabled)
            {
                SetThink(AutoSearchThink);
                SetEyeState(eyeState_t.TURRET_EYE_DORMANT);
            }
            else
            {
                SetThink(DisabledThink);
                SetEyeState(eyeState_t.TURRET_EYE_DISABLED);
            }

            if (OnSide())
            {
                SetThink(DisabledThink);
                SetEyeState(eyeState_t.TURRET_EYE_DISABLED);
            }

            SetNextThink(Time.time + Random.Range(0.1f, 0.3f));
            SetActivity(ACT_FLOOR_TURRET_CLOSED_IDLE);
        }

        void Activate() => SetEyeState(m_iEyeState);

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

        public override void FixedUpdate()
        {
            base.FixedUpdate();
            if (!IsNetworkReplica) TipControllerSimulate(Time.fixedDeltaTime);
        }

        void SetActivity(string act, bool reset = false)
        {
            m_activity = act;
            CombineTurrets.SetActivity(animator, act, reset);
        }

        bool IsActivityFinished() => CombineTurrets.IsActivityFinished(animator, m_activity);

        void Retire()
        {
            if (PreThink(turretState_e.TURRET_RETIRING)) return;

            m_vecGoalAngles = AbsAngles(transform);
            SetNextThink(Time.time + 0.05f);

            if (m_activity != ACT_FLOOR_TURRET_CLOSE)
            {
                SetEyeState(eyeState_t.TURRET_EYE_DORMANT);
                SetActivity(ACT_FLOOR_TURRET_OPEN_IDLE);
                if (!UpdateFacing())
                {
                    SetActivity(ACT_FLOOR_TURRET_CLOSE);
                    EmitSound(chans, "NPC_FloorTurret.Retire");
                }
            }
            else if (IsActivityFinished())
            {
                m_bActive = false;
                m_flLastSight = 0;
                SetActivity(ACT_FLOOR_TURRET_CLOSED_IDLE);
                if (m_bAutoStart)
                {
                    SetThink(AutoSearchThink);
                    SetNextThink(Time.time + 0.05f);
                }
                else
                {
                    SetEyeState(eyeState_t.TURRET_EYE_DISABLED);
                    SetThink(DisabledThink);
                }
            }
        }

        void Deploy()
        {
            if (PreThink(turretState_e.TURRET_DEPLOYING)) return;

            m_vecGoalAngles = AbsAngles(transform);
            SetNextThink(Time.time + 0.05f);
            SetEyeState(eyeState_t.TURRET_EYE_SEE_TARGET);

            if (m_activity != ACT_FLOOR_TURRET_OPEN)
            {
                m_bActive = true;
                SetActivity(ACT_FLOOR_TURRET_OPEN);
                EmitSound(chans, "NPC_FloorTurret.Deploy");
            }

            if (IsActivityFinished())
            {
                SetActivity(ACT_FLOOR_TURRET_OPEN_IDLE);
                m_flShotTime = Time.time + 1f;
                SetThink(SearchThink);
                EmitSound(chans, "NPC_FloorTurret.Move");
            }

            m_flLastSight = Time.time + FLOOR_TURRET_MAX_WAIT;
        }

        public bool WasJustDroppedByPlayer() => m_flPlayerDropTime > Time.time;

        float MaxYawSpeed() => 360f;

        bool UpdateFacing()
        {
            bool moved = CombineTurrets.UpdateFacing(m_muzzle, m_vecGoalAngles, 0.05f * MaxYawSpeed(), m_poseAim_Pitch, m_poseAim_Yaw);
            if (g_debug_turret.GetBool() && m_muzzle)
            {
                Debug.DrawLine(m_muzzle.position, m_muzzle.position + m_muzzle.forward * (256f * HU), Color.yellow, 0.05f);
                Debug.DrawLine(m_muzzle.position, m_muzzle.position + AngleVectors(m_vecGoalAngles) * (256f * HU), Color.red, 0.05f);
            }
            return moved;
        }

        void DryFire()
        {
            EmitSound(chans, "NPC_FloorTurret.DryFire");
            EmitSound(chans, "NPC_FloorTurret.Activate");
            m_flShotTime = Random.value > 0.5f ? Time.time + Random.Range(1f, 2.5f) : Time.time;
        }

        void SuppressThink()
        {
            if (PreThink(turretState_e.TURRET_SUPPRESSING)) return;

            SetNextThink(Time.time + 0.1f);
            HackFindEnemy();

            if (!m_hEnemy)
            {
                SetThink(ActiveThink);
                return;
            }

            if (Time.time > m_flLastSight)
            {
                ClearEnemy();
                SetThink(SearchThink);
                m_vecGoalAngles = AbsAngles(transform);
                m_flLastSight = Time.time + ((m_spawnflags & SF_FLOOR_TURRET_FASTRETIRE) != 0 ? FLOOR_TURRET_SHORT_WAIT : FLOOR_TURRET_MAX_WAIT);
                return;
            }

            Vector3 vecMid = EyePosition();
            Vector3 vecDirToEnemy = m_vecEnemyLKP - vecMid;
            Vector2 vecAnglesToEnemy = CombineTurrets.VectorAngles(ToSource(vecDirToEnemy.normalized));

            if (m_flShotTime < Time.time && m_bHasEnemyLKP)
            {
                Vector3 vecMuzzle = m_muzzle.position, vecMuzzleDir = m_muzzle.forward;
                if (Vector3.Dot(vecDirToEnemy, vecMuzzleDir) >= 0.9848f)
                {
                    if ((m_spawnflags & SF_FLOOR_TURRET_OUT_OF_AMMO) != 0)
                        DryFire();
                    else
                    {
                        SetActivity(ACT_FLOOR_TURRET_FIRE, true);
                        Shoot(vecMuzzle, vecMuzzleDir);
                    }
                }
            }
            else
                SetActivity(ACT_FLOOR_TURRET_OPEN_IDLE);

            m_vecGoalAngles = vecAnglesToEnemy;
            UpdateFacing();
        }

        void ActiveThink()
        {
            if (PreThink(turretState_e.TURRET_ACTIVE)) return;

            SetNextThink(Time.time + 0.1f);

            if (!m_bActive || !m_hEnemy)
            {
                ClearEnemy();
                m_flLastSight = Time.time + FLOOR_TURRET_MAX_WAIT;
                SetThink(SearchThink);
                m_vecGoalAngles = AbsAngles(transform);
                return;
            }

            Vector3 vecMid = EyePosition();
            Vector3 vecMidEnemy = BodyTarget(m_hEnemy);
            m_vecEnemyLKP = vecMidEnemy;
            m_bHasEnemyLKP = true;

            bool bEnemyInFOV = FInViewCone(m_hEnemy);
            bool bEnemyVisible = FVisible(this, vecMid, m_hEnemy) && IsAlive(m_hEnemy);

            if (bEnemyVisible)
            {
                Vector3 vecCenter = transform.TransformPoint(new Vector3(0f, 52f * HU, 0f));
                if (Physics.Linecast(vecCenter, vecMid, out var tr, ~LayerMask.GetMask("Ignore Raycast", "Gorilla Trigger"), QueryTriggerInteraction.Ignore) &&
                    !tr.collider.transform.IsChildOf(transform))
                    bEnemyVisible = false;
            }

            Vector3 vecDirToEnemy = vecMidEnemy - vecMid;
            float flDistToEnemy = vecDirToEnemy.magnitude / HU;
            vecDirToEnemy.Normalize();

            if (!bEnemyInFOV)
            {
                ClearEnemy();
                m_flLastSight = Time.time + ((m_spawnflags & SF_FLOOR_TURRET_FASTRETIRE) != 0 ? FLOOR_TURRET_SHORT_WAIT : FLOOR_TURRET_MAX_WAIT);
                SetThink(SearchThink);
                m_vecGoalAngles = AbsAngles(transform);
                return;
            }

            if (!bEnemyVisible || flDistToEnemy > FLOOR_TURRET_RANGE)
            {
                m_flLastSight = Time.time + 2f;
                m_hEnemy = null;
                SetThink(SuppressThink);
                return;
            }

            if (m_flShotTime < Time.time)
            {
                Vector3 vecMuzzle = m_muzzle.position, vecMuzzleDir = m_muzzle.forward;
                Vector2 vecDirToEnemy2D = new Vector2(vecDirToEnemy.x, vecDirToEnemy.z);
                Vector2 vecMuzzleDir2D = new Vector2(vecMuzzleDir.x, vecMuzzleDir.z);

                bool bCanShoot = true;
                float minCos3d = DOT_10DEGREE;
                if (flDistToEnemy < 60f)
                {
                    bCanShoot = Vector2.Dot(vecDirToEnemy2D.normalized, vecMuzzleDir2D.normalized) >= DOT_10DEGREE;
                    minCos3d = 0.7071f;
                }

                if (bCanShoot)
                {
                    float dot3d = Vector3.Dot(vecDirToEnemy, vecMuzzleDir);
                    if ((m_spawnflags & SF_FLOOR_TURRET_OUT_OF_AMMO) != 0)
                        DryFire();
                    else if (dot3d >= minCos3d)
                    {
                        SetActivity(ACT_FLOOR_TURRET_FIRE, true);
                        Shoot(vecMuzzle, vecMuzzleDir, dot3d < DOT_10DEGREE);
                    }
                }
            }
            else
                SetActivity(ACT_FLOOR_TURRET_OPEN_IDLE);

            if (bEnemyVisible)
                m_vecGoalAngles = CombineTurrets.VectorAngles(ToSource((AGrunt.AimPoint(m_hEnemy) - vecMid).normalized));

            UpdateFacing();
        }

        void SearchThink()
        {
            if (PreThink(turretState_e.TURRET_SEARCHING)) return;

            SetNextThink(Time.time + 0.05f);
            SetActivity(ACT_FLOOR_TURRET_OPEN_IDLE);

            if (m_hEnemy && !IsAlive(m_hEnemy)) m_hEnemy = null;
            if (!m_hEnemy) HackFindEnemy();

            if (m_hEnemy)
            {
                m_flShotTime = Time.time + (IsPlayer(m_hEnemy) ? 0.5f : 0.1f);
                m_flLastSight = 0;
                SetThink(ActiveThink);
                SetEyeState(eyeState_t.TURRET_EYE_SEE_TARGET);
                if (Time.time > m_flNextActivateSoundTime)
                {
                    EmitSound(chans, "NPC_FloorTurret.Activate");
                    m_flNextActivateSoundTime = Time.time + 3f;
                }
                return;
            }

            if (Time.time > m_flLastSight)
            {
                m_flLastSight = 0;
                SetThink(Retire);
                return;
            }

            Vector2 abs = AbsAngles(transform);
            m_vecGoalAngles.x = abs.x + Mathf.Sin(Time.time * 1f) * 15f;
            m_vecGoalAngles.y = abs.y + Mathf.Sin(Time.time * 2f) * 60f;
            UpdateFacing();
            Ping();
        }

        void AutoSearchThink()
        {
            if (PreThink(turretState_e.TURRET_AUTO_SEARCHING)) return;

            SetNextThink(Time.time + Random.Range(0.2f, 0.4f));

            if (m_hEnemy && !IsAlive(m_hEnemy)) m_hEnemy = null;
            if (!m_hEnemy) HackFindEnemy();

            if (m_hEnemy)
            {
                SetThink(Deploy);
                if (!m_bNoAlarmSounds) EmitSound(chans, "NPC_FloorTurret.Alert");
            }
        }

        void Shoot(Vector3 vecSrc, Vector3 vecDirToEnemy, bool bStrict = false)
        {
            Vector3 dir;
            if (!bStrict && m_hEnemy)
                dir = GetActualShootTrajectory(vecSrc);
            else
                dir = ApplySpread(vecDirToEnemy, GetAttackSpread(m_hEnemy));

            float damage = sk_npc_dmg_pistol.GetFloat() * GetAttackDamageScale(m_hEnemy);
            FireBullet(this, BulletType.AR2, vecSrc, dir, damage, "Combine Turret");
            EmitSound(chans, "NPC_FloorTurret.ShotSounds");
            DoMuzzleFlash();
        }

        Vector3 GetActualShootTrajectory(Vector3 vecSrc) => (BodyTarget(m_hEnemy) - vecSrc).normalized;

        void DoMuzzleFlash()
        {
            if (HL2FXLibrary.Ready) HL2FXLibrary.Instance.CombineMuzzleFlashNPC(m_muzzle);
            PhysNetworking.PublishNpcEffect(this, "cmuzzle", m_muzzle.position, m_muzzle.forward);
        }

        internal override void ReplayNpcEffect(string effect, Vector3 point, Vector3 direction, Vector3 extra)
        {
            if (effect == "cmuzzle" && HL2FXLibrary.Ready) HL2FXLibrary.Instance.CombineMuzzleFlashNPC(m_muzzle);
            else if (effect == "fbreak") BreakEffects(point);
            else base.ReplayNpcEffect(effect, point, direction, extra);
        }

        public void HandleAnimEvent(int id, string options) { }

        float GetAttackDamageScale(Transform victim)
        {
            string c = victim ? Classify(victim) : "";
            return c == "antlion" || c == "combine" ? 2f : 1f;
        }

        float GetAttackSpread(Transform target)
        {
            int prof = WEAPON_PROFICIENCY_AVERAGE;
            if (target)
            {
                string c = Classify(target);
                if (c == "player" || c == "antlion" || c == "zombie") prof = WEAPON_PROFICIENCY_PERFECT;
                else if (c == "combine") prof = WEAPON_PROFICIENCY_VERY_GOOD;
            }
            return VECTOR_CONE_10DEGREES * ProficiencySpread[prof];
        }

        public override Vector3 EyePosition() => m_muzzle ? m_muzzle.position - m_muzzle.forward * (8f * HU) : transform.position;

        public override Vector3 WorldSpaceCenter() => transform.TransformPoint(new Vector3(0f, 32f * HU, 0f));

        bool FInViewCone(Transform target)
        {
            Vector3 los = BodyTarget(target) - EyePosition();
            los.y = 0f;
            Vector3 facing = transform.forward;
            facing.y = 0f;
            return Vector3.Dot(los.normalized, facing.normalized) > 0.4f;
        }

        bool IsValidEnemy(Transform enemy)
        {
            if (m_bLifeDead || !Hostile(this, enemy)) return false;
            if (enemy.GetComponentInParent<FloorTurret>()) return false;
            Vector3 los = BodyTarget(enemy) - EyePosition();
            Vector2 angleToTarget = CombineTurrets.VectorAngles(ToSource(los));
            float flZDiff = Mathf.Abs(AngleNormalize(angleToTarget.x - AbsAngles(transform).x));
            if (flZDiff > 28f && (los / HU).sqrMagnitude > 4096f) return false;
            return true;
        }

        void HackFindEnemy()
        {
            Transform best = null;
            float bestDist = float.MaxValue;
            Vector3 eye = EyePosition();
            foreach (var t in Candidates(this))
            {
                if (!IsValidEnemy(t)) continue;
                float d = (BodyTarget(t) - eye).magnitude / HU;
                if (d > FLOOR_TURRET_RANGE || d >= bestDist || !FInViewCone(t) || !FVisible(this, eye, t)) continue;
                best = t;
                bestDist = d;
            }
            m_hEnemy = best;
        }

        void ClearEnemy()
        {
            m_hEnemy = null;
            m_bHasEnemyLKP = false;
        }

        public override Transform Look() => m_hEnemy;

        void TippedThink()
        {
            SetNextThink(Time.time + 0.05f);
            ClearEnemy();

            if (!OnSide())
            {
                ReturnToLife();
                return;
            }

            if (Time.time < m_flThrashTime)
            {
                if (m_flShotTime < Time.time)
                {
                    if ((m_spawnflags & SF_FLOOR_TURRET_OUT_OF_AMMO) != 0)
                        DryFire();
                    else
                    {
                        SetActivity(ACT_FLOOR_TURRET_FIRE, true);
                        Shoot(m_muzzle.position, m_muzzle.forward);
                    }
                    m_flShotTime = Time.time + 0.05f;
                }

                Vector2 abs = AbsAngles(transform);
                m_vecGoalAngles.x = abs.x + Random.Range(-60f, 60f);
                m_vecGoalAngles.y = abs.y + Random.Range(-60f, 60f);
                UpdateFacing();
            }
            else
            {
                m_vecGoalAngles = AbsAngles(transform);

                if (m_activity != ACT_FLOOR_TURRET_CLOSE)
                {
                    SetActivity(ACT_FLOOR_TURRET_OPEN_IDLE);
                    if (!UpdateFacing())
                    {
                        EmitSound(chans, "NPC_FloorTurret.Die");
                        SetActivity(ACT_FLOOR_TURRET_CLOSE);
                        EmitSound(chans, "NPC_FloorTurret.Retract");
                        Event_Killed();
                    }
                }
                else if (IsActivityFinished())
                {
                    m_bActive = false;
                    m_flLastSight = 0;
                    SetActivity(ACT_FLOOR_TURRET_CLOSED_IDLE);
                    if (!UpdateFacing())
                    {
                        SetEyeState(eyeState_t.TURRET_EYE_DEAD);
                        SetThink(InactiveThink);
                        SetNextThink(Time.time + 1f);
                    }
                }
            }
        }

        void InactiveThink()
        {
            if (!OnSide() && m_bEnabled)
            {
                ReturnToLife();
                return;
            }
            SetNextThink(Time.time + 1f);
        }

        void ReturnToLife()
        {
            m_flThrashTime = 0;
            m_tipEnabled = true;
            m_bLifeDead = false;
            if (isDead)
            {
                isDead = false;
                if (!Plugin.SpawnedGNPCs.Contains(gameObject.name)) Plugin.SpawnedGNPCs.Add(gameObject.name);
            }
            Enable();
        }

        void DisabledThink()
        {
            SetNextThink(Time.time + 0.5f);
            if (OnSide())
            {
                SetEyeState(eyeState_t.TURRET_EYE_DEAD);
                SetThink(null);
            }
        }

        internal bool OnSide() => Vector3.Dot(transform.up, Vector3.up) < 0.5f;

        // both guns turn gravity off for whatever they're holding
        bool IsBeingCarriedByPlayer() => body && !body.isKinematic && !body.useGravity;

        bool PreThink(turretState_e state)
        {
            if (globalDisableThinking || disableThinking)
            {
                SetNextThink(Time.time + 0.1f);
                return true;
            }

            if (state == turretState_e.TURRET_SELF_DESTRUCTING) return false;

            if (!IsBeingCarriedByPlayer() && OnSide())
            {
                if ((m_spawnflags & SF_FLOOR_TURRET_OUT_OF_AMMO) == 0)
                {
                    m_flThrashTime = Time.time + Random.Range(2f, 2.5f);
                    SetNextThink(Time.time + 0.05f);
                    SetThink(TippedThink);
                    SetEyeState(eyeState_t.TURRET_EYE_SEE_TARGET);
                    if (!m_bNoAlarmSounds) EmitSound(chans, "NPC_FloorTurret.Alarm");
                }
                else
                {
                    SetThink(InactiveThink);
                    SetEyeState(eyeState_t.TURRET_EYE_DEAD);
                }

                m_bLifeDead = true;
                m_tipEnabled = false;
                return true;
            }
            return false;
        }

        void Event_Killed()
        {
            m_bLifeDead = true;
            if (!isDead) Die();
        }

        protected override void OnDie() => Log.Chatty($"{name} tipped over and gave up");

        public override void Gib() { }

        void SetEyeState(eyeState_t state)
        {
            if (!m_hEyeGlow)
            {
                m_hEyeGlow = TurretGlow.Create("FloorTurretEyeGlow", m_eye ? m_eye : transform, "Icons/sprites/glow1", 64f);
                if (!m_hEyeGlow) { m_iEyeState = state; return; }
                m_hEyeGlow.SetColor(255, 0, 0);
                m_hEyeGlow.SetBrightness(128);
            }

            m_iEyeState = state;
            switch (state)
            {
                default:
                case eyeState_t.TURRET_EYE_SEE_TARGET:
                    m_hEyeGlow.SetColor(255, 0, 0);
                    m_hEyeGlow.SetBrightness(164, 0.1f);
                    m_hEyeGlow.SetScale(0.4f, 0.1f);
                    break;
                case eyeState_t.TURRET_EYE_SEEKING_TARGET:
                    m_bBlinkState = !m_bBlinkState;
                    m_hEyeGlow.SetColor(255, 128, 0);
                    if (m_bBlinkState)
                    {
                        m_hEyeGlow.SetScale(0.25f, 0.1f);
                        m_hEyeGlow.SetBrightness(164, 0.1f);
                    }
                    else
                    {
                        m_hEyeGlow.SetScale(0.2f, 0.1f);
                        m_hEyeGlow.SetBrightness(64, 0.1f);
                    }
                    break;
                case eyeState_t.TURRET_EYE_DORMANT:
                    m_hEyeGlow.SetColor(0, 255, 0);
                    m_hEyeGlow.SetScale(0.1f, 0.5f);
                    m_hEyeGlow.SetBrightness(64, 0.5f);
                    break;
                case eyeState_t.TURRET_EYE_DEAD:
                    m_hEyeGlow.SetColor(255, 0, 0);
                    m_hEyeGlow.SetScale(0.1f, 3f);
                    m_hEyeGlow.SetBrightness(0, 3f);
                    break;
                case eyeState_t.TURRET_EYE_DISABLED:
                    m_hEyeGlow.SetColor(0, 255, 0);
                    m_hEyeGlow.SetScale(0.1f, 1f);
                    m_hEyeGlow.SetBrightness(0, 1f);
                    break;
                case eyeState_t.TURRET_EYE_ALARM:
                    m_bBlinkState = !m_bBlinkState;
                    m_hEyeGlow.SetColor(255, 0, 0);
                    if (m_bBlinkState)
                    {
                        m_hEyeGlow.SetScale(0.75f, 0.05f);
                        m_hEyeGlow.SetBrightness(192, 0.05f);
                    }
                    else
                    {
                        m_hEyeGlow.SetScale(0.25f, 0.25f);
                        m_hEyeGlow.SetBrightness(64, 0.25f);
                    }
                    break;
            }
        }

        void Ping()
        {
            if (m_flPingTime > Time.time) return;
            EmitSound(chans, "NPC_FloorTurret.Ping");
            SetEyeState(eyeState_t.TURRET_EYE_SEEKING_TARGET);
            m_flPingTime = Time.time + FLOOR_TURRET_PING_TIME;
        }

        public void Toggle()
        {
            if (OnSide() || m_bLifeDead) return;
            if (m_bEnabled) Disable();
            else Enable();
        }

        public void Enable()
        {
            if (m_bSelfDestructing) return;
            m_bEnabled = true;
            if (OnSide() || m_bLifeDead) return;
            if ((m_spawnflags & SF_FLOOR_TURRET_AUTOACTIVATE) != 0) m_bAutoStart = true;
            SetThink(Deploy);
            SetNextThink(Time.time + 0.05f);
        }

        public void Disable()
        {
            if (OnSide() || m_bLifeDead || m_bSelfDestructing) return;
            if (m_bEnabled)
            {
                m_bEnabled = false;
                m_bAutoStart = false;
                ClearEnemy();
                SetThink(Retire);
                SetNextThink(Time.time + 0.1f);
            }
            else
                SetThink(DisabledThink);
        }

        public void InputDepleteAmmo() => m_spawnflags |= SF_FLOOR_TURRET_OUT_OF_AMMO;
        public void InputRestoreAmmo() => m_spawnflags &= ~SF_FLOOR_TURRET_OUT_OF_AMMO;

        public override void TakeDamage(float damage, DamageType type, Vector3 hitPoint, Vector3 normalHit)
        {
            m_lastType = type;
            m_lastPoint = hitPoint;
            m_lastNormal = normalHit;
            m_hasLastPoint = true;
            base.TakeDamage(damage, type, hitPoint, normalHit);
        }

        public override void TakeDamage(float damage, DamageType type)
        {
            m_lastType = type;
            m_hasLastPoint = false;
            base.TakeDamage(damage, type);
        }

        const string KnockContext = "knock|";

        // the push rides along in the context so whoever owns the turret is the one that shoves it
        internal void TakeMeleeHit(float damage, Vector3 dir, Vector3 origin, float pushScale, string damager)
        {
            if (isDead) return;
            string knock = KnockContext + WeaponNetworkMessage.FormatVector(dir.normalized * pushScale) + "|" + WeaponNetworkMessage.FormatVector(origin);
            if (PhysNetworking.RouteDamageToPossession(this, damage, DamageType.Slash, damager, knock)) return;
            lastAttacker = damager;
            ApplyDamageAmount(damage, knock);
        }

        bool ReadKnock(string context, out Vector3 push, out Vector3 origin)
        {
            push = origin = default;
            if (context == null || !context.StartsWith(KnockContext, StringComparison.Ordinal)) return false;
            var parts = context.Split('|');
            return parts.Length == 3 && WeaponNetworkMessage.TryReadVector(parts[1], out push) &&
                WeaponNetworkMessage.TryReadVector(parts[2], out origin) &&
                push.magnitude is > .01f and <= 10f && Vector3.Distance(origin, transform.position) < 10f;
        }

        protected override void ApplyDamageAmount(float amount, string context)
        {
            float pushScale = 1f;
            if (ReadKnock(context, out var push, out var origin))
            {
                pushScale = push.magnitude;
                m_lastType = DamageType.Slash;
                m_lastPoint = origin;
                m_lastNormal = -push;
                m_hasLastPoint = true;
                amount = Mathf.Min(amount, 100f);
            }
            DamageType type = m_lastType;
            float forceScale = 1f;
            if (type == DamageType.Slash || type == DamageType.Crush)
            {
                forceScale = 2f;
                m_tipSuspendTime = Time.time + 2f;
            }
            else if (type == DamageType.Blast) forceScale = 2f;
            else if (type == DamageType.Bullet) forceScale = 2.5f;

            VPhysicsTakeDamage(amount, type, forceScale * pushScale);
            m_hasLastPoint = false;
            m_lastType = DamageType.Normal;

            m_flLastSight = Time.time + FLOOR_TURRET_MAX_WAIT;
            if (!m_bLifeDead && m_bEnabled && m_bAutoStart && m_activity == ACT_FLOOR_TURRET_CLOSED_IDLE && !m_bSelfDestructing)
                SetThink(Deploy);
            OnTakeDamage(amount);
        }

        void VPhysicsTakeDamage(float damage, DamageType type, float forceScale)
        {
            if (!body || !m_hasLastPoint) return;
            Vector3 dir = -m_lastNormal.normalized;
            if (type == DamageType.Bullet && Vector3.Dot(transform.forward, dir) < -0.85f) return;
            float dv = damage * 75f * 4f * forceScale / 100f * HU;
            body.AddForceAtPosition(dir * dv * body.mass, m_lastPoint, ForceMode.Impulse);
        }

        void TipControllerSimulate(float deltaTime)
        {
            if (!body || body.isKinematic || !m_tipEnabled || m_tipSuspendTime > Time.time) return;

            float flAngularLimit = m_angularLimit;
            Vector3 angVelDeg = body.angularVelocity * Mathf.Rad2Deg;
            if (WasJustDroppedByPlayer())
                flAngularLimit += 20f;
            else
            {
                float v = body.linearVelocity.magnitude / HU;
                if (v * v > fMaxTipControllerVelocity || angVelDeg.sqrMagnitude > fMaxTipControllerAngularVelocity) return;
            }

            Vector3 localAngVel = transform.InverseTransformDirection(angVelDeg);
            Vector3 currentLocalTargetAxis = transform.InverseTransformDirection(Vector3.up);
            float invDeltaTime = 1f / deltaTime;
            Vector3 angular = ComputeRotSpeedToAlignAxes(Vector3.up, currentLocalTargetAxis, localAngVel, 1f,
                invDeltaTime * invDeltaTime, flAngularLimit * invDeltaTime);
            body.angularVelocity += transform.TransformDirection(angular * Mathf.Deg2Rad) * deltaTime;
        }

        static Vector3 ComputeRotSpeedToAlignAxes(Vector3 testAxis, Vector3 alignAxis, Vector3 currentSpeed, float damping, float scale, float maxSpeed)
        {
            Vector3 rotationAxis = Vector3.Cross(testAxis, alignAxis);
            float cosine = Vector3.Dot(testAxis, alignAxis);
            float sine = rotationAxis.magnitude;
            if (sine > 1e-6f) rotationAxis /= sine;
            float angle = Mathf.Atan2(sine, cosine) * Mathf.Rad2Deg;
            Vector3 angular = rotationAxis * scale * angle;
            angular -= rotationAxis * damping * Vector3.Dot(currentSpeed, rotationAxis);
            float len = angular.magnitude;
            if (len < 1e-6f) return Vector3.zero;
            angular /= len;
            return angular * Mathf.Min(len, maxSpeed);
        }

        public void InputSelfDestruct()
        {
            m_flDestructStartTime = Time.time;
            m_flPingTime = Time.time;
            m_bSelfDestructing = true;
            SetThink(SelfDestructThink);
            SetNextThink(Time.time + 0.1f);
        }

        void SelfDestructThink()
        {
            PreThink(turretState_e.TURRET_SELF_DESTRUCTING);

            if (Time.time - m_flDestructStartTime >= SELF_DESTRUCT_DURATION)
            {
                SetThink(BreakThink);
                SetNextThink(Time.time + 0.1f);
                return;
            }

            float flDestructPerc = Mathf.Clamp01((Time.time - m_flDestructStartTime) / SELF_DESTRUCT_DURATION);
            float flBeepTime = SELF_DESTRUCT_BEEP_MAX_DELAY + (SELF_DESTRUCT_BEEP_MIN_DELAY - SELF_DESTRUCT_BEEP_MAX_DELAY) * flDestructPerc;

            if (Time.time > m_flPingTime + flBeepTime)
            {
                float flBeepPitch = SELF_DESTRUCT_BEEP_MIN_PITCH + (SELF_DESTRUCT_BEEP_MAX_PITCH - SELF_DESTRUCT_BEEP_MIN_PITCH) * flDestructPerc;
                StopSound(chans, "NPC_FloorTurret.AlarmPing");
                EmitSound(chans, "NPC_FloorTurret.AlarmPing", Mathf.FloorToInt(flBeepPitch));
                SetEyeState(eyeState_t.TURRET_EYE_ALARM);
                m_flPingTime = Time.time;

                Vector2 abs = AbsAngles(transform);
                m_vecGoalAngles.x = abs.x + Random.Range(-60f * flDestructPerc, 60f * flDestructPerc);
                m_vecGoalAngles.y = abs.y + Random.Range(-60f * flDestructPerc, 60f * flDestructPerc);
                if (HL2FXLibrary.Ready) HL2FXLibrary.Instance.Sparks(WorldSpaceCenter() + transform.up * (12f * HU), 1, 1, transform.up);
            }

            UpdateFacing();
            SetNextThink(Time.time + 0.05f);
        }

        void BreakThink()
        {
            Vector3 vecOrigin = WorldSpaceCenter() + transform.up * (12f * HU);
            BreakEffects(vecOrigin);
            PhysNetworking.PublishNpcEffect(this, "fbreak", vecOrigin, transform.up);

            RadiusDamage(this, vecOrigin, 15f, 10f * 12f, DamageType.Blast, "Combine Turret");

            var bounds = new Bounds(WorldSpaceCenter(), new Vector3(24f, 64f, 24f) * HU);
            Vector3 inherit = body ? body.linearVelocity : Vector3.zero;
            HL2Props.SpawnSpecificGibs(bounds, Vector3.zero, 0f, 100f, HL2Props.FloorTurretGibs, inherit);
            var chunks = new string[4];
            for (int i = 0; i < chunks.Length; i++) chunks[i] = HL2Props.MetalChunks[Random.Range(0, HL2Props.MetalChunks.Length)];
            HL2Props.SpawnSpecificGibs(new Bounds(vecOrigin, Vector3.one * (40f * HU)), Vector3.zero, 0f, 100f, chunks, default, 2.5f);

            m_bLifeDead = true;
            if (!isDead) Die();
            Destroy(gameObject);
        }

        void BreakEffects(Vector3 vecOrigin)
        {
            if (HL2FXLibrary.Ready)
            {
                HL2FXLibrary.Instance.Explosion(vecOrigin, 15f);
                HL2FXLibrary.Instance.Sparks(vecOrigin, 2, 2, transform.up);
            }
            var clip = GSounds.Get("detonate");
            if (clip) ComponentExtensions.PlayClipAtPoint(clip, vecOrigin);
        }

        public override string GetCurrentState() => m_thinkName;

        public override void HandleForceChangeState(string newState)
        {
            switch (newState)
            {
                case "Enable": Enable(); break;
                case "Disable": Disable(); break;
                case "Toggle": Toggle(); break;
                case "SelfDestruct": InputSelfDestruct(); break;
                case "DepleteAmmo": InputDepleteAmmo(); break;
                case "RestoreAmmo": InputRestoreAmmo(); break;
            }
        }

        protected override void HandleStateChange() { }

        protected internal override float PossessedAttackInterval => .1f;

        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            if (reload || !m_muzzle || !ShootLibrary.Instance) return false;
            if (m_activity == ACT_FLOOR_TURRET_CLOSED_IDLE) SetActivity(ACT_FLOOR_TURRET_OPEN_IDLE);
            m_vecGoalAngles = CombineTurrets.VectorAngles(ToSource(aim.normalized));
            UpdateFacing();
            SetActivity(ACT_FLOOR_TURRET_FIRE, true);
            FireBullet(this, BulletType.AR2, m_muzzle.position, ApplySpread(aim, VECTOR_CONE_10DEGREES), sk_npc_dmg_pistol.GetFloat(), "Combine Turret");
            EmitSound(chans, "NPC_FloorTurret.ShotSounds");
            DoMuzzleFlash();
            return true;
        }
    }
}
