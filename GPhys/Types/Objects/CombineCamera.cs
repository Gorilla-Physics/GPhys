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
using System.Collections.Generic;
using UnityEngine;
using static GPhys.Types.Objects.CombineTurrets;
using Random = UnityEngine.Random;

namespace GPhys.Types.Objects
{
    public class CombineCamera : GNPC, ITurretAnimEvents
    {
        public static GConsole.ConVar g_debug_combine_camera = new("g_debug_combine_camera", "0", "draw camera aim lines");

        public override bool CanBleed => false;
        public override string NpcClass => m_bEnabled ? "Combine" : "Machine";

        public const int SF_COMBINE_CAMERA_BECOMEANGRY = 0x20;
        public const int SF_COMBINE_CAMERA_IGNOREENEMIES = 0x40;
        public const int SF_COMBINE_CAMERA_STARTINACTIVE = 0x80;

        const float COMBINE_CAMERA_PING_TIME = 1f;
        const float COMBINE_CAMERA_RETRACT_HEIGHT = 24f, COMBINE_CAMERA_DEPLOY_HEIGHT = 64f;
        const float CAMERA_CLICK_INTERVAL = 0.5f, CAMERA_MOVE_INTERVAL = 1f;
        const float CAMERA_FOV_WIDE = 0.5f, CAMERA_FOV_NARROW = 0.707f;

        const string ACT_COMBINE_CAMERA_CLOSED_IDLE = "idle", ACT_COMBINE_CAMERA_OPEN_IDLE = "idlealert", ACT_COMBINE_CAMERA_CLOSE = "ai_retract";

        public enum cameraState_e { CAMERA_SEARCHING, CAMERA_AUTO_SEARCHING, CAMERA_ACTIVE, CAMERA_DEAD }
        public enum eyeState_t
        {
            CAMERA_EYE_IDLE, CAMERA_EYE_SEEKING_TARGET, CAMERA_EYE_FOUND_TARGET, CAMERA_EYE_ANGRY,
            CAMERA_EYE_DORMANT, CAMERA_EYE_DEAD, CAMERA_EYE_DISABLED, CAMERA_EYE_HAPPY
        }

        public int m_spawnflags = SF_COMBINE_CAMERA_BECOMEANGRY;
        public int m_nInnerRadius, m_nOuterRadius;

        Animator animator;
        Transform m_muzzle, m_eye;
        BoxCollider m_hull;
        AudioSource[] chans;
        TurretGlow m_pEyeGlow, m_pEyeFlash;
        TurretAimPose m_poseAim_Yaw, m_poseAim_Pitch;

        Action m_pfnThink;
        string m_thinkName = "";
        float m_flNextThinkTime;

        bool m_bActive, m_bAngry, m_bBlinkState, m_bEnabled, m_bTakeDamage = true, m_bLifeDead;
        Transform m_hEnemyTarget;
        readonly HashSet<Transform> m_neutral = new();
        float m_flFieldOfView = CAMERA_FOV_WIDE;
        float m_flPingTime, m_flClickTime, m_flMoveSoundTime, m_flTurnOffEyeFlashTime, m_flEyeHappyTime;
        float m_iMinHealthDmg;
        int m_nClickCount;
        Vector2 m_vecGoalAngles;
        string m_activity = ACT_COMBINE_CAMERA_CLOSED_IDLE;

        protected override void Start()
        {
            deathCreatesRagdoll = false;
            maxHealth = 50f;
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

            m_poseAim_Yaw = new TurretAimPose(Find(transform, "Combine_Camera.bone3"), -180f, 180f, -180f, 180f, 360f,
                new Quaternion(0.40219116f, 0.07305908f, 0.91262817f, 0.0038021f), new Quaternion(-0.28439331f, -0.05163574f, -0.64532471f, 0.70711401f),
                Quaternion.identity,
                new Quaternion(0.28439331f, 0.05163574f, 0.64532471f, 0.70711401f), new Quaternion(0.40219116f, 0.07305908f, 0.91262817f, 0.0038021f));
            m_poseAim_Pitch = new TurretAimPose(Find(transform, "Combine_Camera.bone1"), -45f, 90f, -90f, 90f, 0f,
                new Quaternion(0f, 0.47998047f, 0f, 0.87727918f), new Quaternion(0f, -0.70709229f, 0f, 0.70712128f));

            m_pEyeFlash = TurretGlow.Create("CombineCameraFlash", m_eye ? m_eye : transform, "Icons/sprites/light_glow03", 128f);
            if (m_pEyeFlash)
            {
                m_pEyeFlash.SetColor(255, 255, 255);
                m_pEyeFlash.SetBrightness(0);
                m_pEyeFlash.SetScale(1f);
            }

            currentHealth = maxHealth = 50f;
            SetHeight(COMBINE_CAMERA_RETRACT_HEIGHT);
            m_poseAim_Yaw.Set(0f);
            m_poseAim_Pitch.Set(0f);

            m_pEyeGlow = TurretGlow.Create("CombineCameraEyeGlow", m_eye ? m_eye : transform, "Icons/sprites/glow1", 64f);
            if (m_pEyeGlow)
            {
                m_pEyeGlow.SetColor(255, 0, 0);
                m_pEyeGlow.SetBrightness(128);
            }

            m_bEnabled = (m_spawnflags & SF_COMBINE_CAMERA_STARTINACTIVE) == 0;

            if (m_nOuterRadius <= 0) m_nOuterRadius = 300;
            if (m_nInnerRadius <= 0) m_nInnerRadius = 450;
            if (m_nOuterRadius < m_nInnerRadius) (m_nOuterRadius, m_nInnerRadius) = (m_nInnerRadius, m_nOuterRadius);

            SetActivity(ACT_COMBINE_CAMERA_CLOSED_IDLE);
            if (m_bEnabled) Deploy();
            else SetEyeState(eyeState_t.CAMERA_EYE_DISABLED);

            SetNextThink(Time.time + Random.Range(0.1f, 0.3f));
        }

        void SetThink(Action think)
        {
            m_pfnThink = think;
            m_thinkName = think?.Method.Name ?? "";
        }

        void SetNextThink(float time) => m_flNextThinkTime = time;

        const float NEXT_TICK = 0.015f;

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

        void SetActivity(string act)
        {
            m_activity = act;
            CombineTurrets.SetActivity(animator, act);
        }

        bool IsActivityFinished() => CombineTurrets.IsActivityFinished(animator, m_activity);

        public void HandleAnimEvent(int id, string options)
        {
            if (id == 1004 && !string.IsNullOrEmpty(options)) EmitSound(chans, options);
        }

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
                SetNextThink(Time.time + 0.1f);
            }
        }

        internal override void ReplayNpcEffect(string effect, Vector3 point, Vector3 direction, Vector3 extra)
        {
            if (effect == "cboom" && ExplosionLibrary.Instance) ExplosionLibrary.Instance.ExplodeVisualOnly("Default", point);
            else if (effect == "cflash" && m_pEyeFlash)
            {
                m_pEyeFlash.SetScale(1f);
                m_pEyeFlash.SetBrightness(255);
                m_pEyeFlash.SetBrightness(0, 0.25f);
            }
            else base.ReplayNpcEffect(effect, point, direction, extra);
        }

        void Deploy()
        {
            m_vecGoalAngles = AbsAngles(transform);
            SetNextThink(Time.time + NEXT_TICK);
            SetEyeState(eyeState_t.CAMERA_EYE_IDLE);
            m_bActive = true;
            SetHeight(COMBINE_CAMERA_DEPLOY_HEIGHT);
            SetActivity(ACT_COMBINE_CAMERA_OPEN_IDLE);
            SetThink(SearchThink);
            EmitSound(chans, "NPC_CombineCamera.Move");
        }

        float MaxYawSpeed() => m_hEnemyTarget ? 180f : 60f;

        bool UpdateFacing()
        {
            bool moved = CombineTurrets.UpdateFacing(m_muzzle, m_vecGoalAngles, 0.1f * MaxYawSpeed(), m_poseAim_Pitch, m_poseAim_Yaw);
            if (moved && m_flMoveSoundTime < Time.time)
            {
                EmitSound(chans, "NPC_CombineCamera.Move");
                m_flMoveSoundTime = Time.time + CAMERA_MOVE_INTERVAL;
            }
            if (g_debug_combine_camera.GetBool() && m_muzzle)
                Debug.DrawLine(m_muzzle.position, m_muzzle.position + AngleVectors(m_vecGoalAngles) * (256f * HU), Color.red, 0.1f);
            return moved;
        }

        Vector3 HeadDirection2D()
        {
            Vector3 dir = m_muzzle ? m_muzzle.forward : transform.forward;
            dir.y = 0f;
            return dir.normalized;
        }

        bool FInViewCone(Transform target)
        {
            Vector3 los = BodyTarget(target) - EyePosition();
            los.y = 0f;
            return Vector3.Dot(los.normalized, HeadDirection2D()) > m_flFieldOfView;
        }

        bool FVisibleCamera(Transform target)
        {
            if (CombineTurrets.FVisible(this, EyePosition(), target)) return true;
            if (Physics.Linecast(EyePosition(), BodyTarget(target), out var hit, ~LayerMask.GetMask("Ignore Raycast", "Gorilla Trigger"), QueryTriggerInteraction.Ignore))
            {
                var blocker = AGrunt.HitTarget(hit.collider);
                if (blocker && Hostile(this, blocker) && !m_neutral.Contains(blocker)) return true;
            }
            return false;
        }

        bool IsValidEnemy(Transform enemy)
        {
            if (!Hostile(this, enemy) || m_neutral.Contains(enemy)) return false;
            float flDist = (enemy.position - transform.position).magnitude / HU;
            return flDist <= m_nOuterRadius && FInViewCone(enemy);
        }

        Transform MaintainEnemy()
        {
            if ((m_spawnflags & SF_COMBINE_CAMERA_IGNOREENEMIES) != 0) return null;

            Transform best = null;
            float bestDist = float.MaxValue;
            foreach (var t in Candidates(this))
            {
                if (!IsValidEnemy(t) || !FVisibleCamera(t)) continue;
                float d = (t.position - transform.position).sqrMagnitude;
                if (d < bestDist) { best = t; bestDist = d; }
            }
            if (!best) return null;

            float flDist = (best.position - transform.position).magnitude / HU;
            if (flDist < m_nOuterRadius && FInViewCone(best))
            {
                float save = m_flFieldOfView;
                m_flFieldOfView = CAMERA_FOV_NARROW;
                bool bVisible = FVisibleCamera(best);
                m_flFieldOfView = save;
                if (bVisible) return best;
            }
            return null;
        }

        void ActiveThink()
        {
            if (PreThink(cameraState_e.CAMERA_ACTIVE)) return;

            Transform pTarget = MaintainEnemy();
            if (!pTarget)
            {
                m_hEnemyTarget = null;
                EmitSound(chans, "NPC_CombineCamera.BecomeIdle");
                SetAngry(false);
                SetThink(SearchThink);
                SetNextThink(Time.time + NEXT_TICK);
                return;
            }

            if (pTarget != m_hEnemyTarget)
            {
                float flDist = (pTarget.position - transform.position).magnitude / HU;
                if (flDist < m_nInnerRadius && FInViewCone(pTarget))
                {
                    if (IsPlayer(pTarget))
                    {
                        SetEyeState(eyeState_t.CAMERA_EYE_FOUND_TARGET);
                        if ((m_spawnflags & SF_COMBINE_CAMERA_BECOMEANGRY) != 0)
                            SetAngry(true);
                        else
                            EmitSound(chans, "NPC_CombineCamera.Active");
                        m_hEnemyTarget = pTarget;
                    }
                    else
                    {
                        SetEyeState(eyeState_t.CAMERA_EYE_HAPPY);
                        m_flEyeHappyTime = Time.time + 2f;
                        m_neutral.Add(pTarget);
                    }
                }
                else
                {
                    if ((m_spawnflags & SF_COMBINE_CAMERA_BECOMEANGRY) != 0 && m_bAngry) SetAngry(false);
                    m_hEnemyTarget = null;
                    SetEyeState(eyeState_t.CAMERA_EYE_SEEKING_TARGET);
                }
            }

            SetNextThink(Time.time + 0.1f);
            TrackTarget(pTarget);
            MaintainEye();
        }

        void TrackTarget(Transform pTarget)
        {
            if (!pTarget) return;
            Vector3 vecMid = EyePosition();
            Vector3 vecDirToTargetEyes = (AGrunt.AimPoint(pTarget) - vecMid).normalized;
            SetActivity(ACT_COMBINE_CAMERA_OPEN_IDLE);
            m_vecGoalAngles = CombineTurrets.VectorAngles(ToSource(vecDirToTargetEyes));
            UpdateFacing();
        }

        void MaintainEye()
        {
            if (!m_bAngry || m_nClickCount > 3 || !m_pEyeFlash) return;
            if (m_flClickTime != 0f && m_flClickTime < Time.time)
            {
                m_pEyeFlash.SetScale(1f);
                m_pEyeFlash.SetBrightness(255);
                m_pEyeFlash.SetColor(255, 255, 255);
                EmitSound(chans, "NPC_CombineCamera.Click");
                PhysNetworking.PublishNpcEffect(this, "cflash", m_eye ? m_eye.position : transform.position, Vector3.zero);
                m_flTurnOffEyeFlashTime = Time.time + 0.1f;
                m_flClickTime = Time.time + CAMERA_CLICK_INTERVAL;
            }
            else if (m_flTurnOffEyeFlashTime != 0f && m_flTurnOffEyeFlashTime < Time.time)
            {
                m_flTurnOffEyeFlashTime = 0f;
                m_pEyeFlash.SetBrightness(0, 0.25f);
                m_nClickCount++;
            }
        }

        void SearchThink()
        {
            if (PreThink(cameraState_e.CAMERA_SEARCHING)) return;

            SetNextThink(Time.time + 0.05f);
            SetActivity(ACT_COMBINE_CAMERA_OPEN_IDLE);

            if (!m_hEnemyTarget && MaintainEnemy())
            {
                SetThink(ActiveThink);
                return;
            }

            m_vecGoalAngles.x = 15f;
            m_vecGoalAngles.y = AbsAngles(transform).y + Mathf.Sin(Time.time * 2f) * 45f;
            UpdateFacing();
            Ping();
            SetEyeState(eyeState_t.CAMERA_EYE_IDLE);
        }

        bool PreThink(cameraState_e state)
        {
            if (!m_bEnabled)
            {
                SetActivity(ACT_COMBINE_CAMERA_CLOSED_IDLE);
                SetNextThink(Time.time + 0.1f);
                return true;
            }
            return false;
        }

        void SetEyeState(eyeState_t state)
        {
            if (!m_pEyeGlow) return;

            if (m_bAngry)
            {
                m_pEyeGlow.SetColor(255, 0, 0);
                m_pEyeGlow.SetBrightness(164, 0.1f);
                m_pEyeGlow.SetScale(0.4f, 0.1f);
                return;
            }

            if (state == eyeState_t.CAMERA_EYE_IDLE && m_flEyeHappyTime > Time.time) state = eyeState_t.CAMERA_EYE_HAPPY;

            switch (state)
            {
                default:
                case eyeState_t.CAMERA_EYE_IDLE:
                    m_pEyeGlow.SetColor(0, 255, 0);
                    m_pEyeGlow.SetBrightness(164, 0.1f);
                    m_pEyeGlow.SetScale(0.4f, 0.1f);
                    break;
                case eyeState_t.CAMERA_EYE_SEEKING_TARGET:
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
                case eyeState_t.CAMERA_EYE_FOUND_TARGET:
                    m_pEyeGlow.SetColor(255, 128, 0);
                    m_pEyeGlow.SetScale(0.45f, 0.1f);
                    m_pEyeGlow.SetBrightness(220, 0.1f);
                    break;
                case eyeState_t.CAMERA_EYE_DORMANT:
                    m_pEyeGlow.SetColor(0, 255, 0);
                    m_pEyeGlow.SetScale(0.1f, 0.5f);
                    m_pEyeGlow.SetBrightness(64, 0.5f);
                    break;
                case eyeState_t.CAMERA_EYE_DEAD:
                    m_pEyeGlow.SetColor(255, 0, 0);
                    m_pEyeGlow.SetScale(0.1f, 3f);
                    m_pEyeGlow.SetBrightness(0, 3f);
                    break;
                case eyeState_t.CAMERA_EYE_DISABLED:
                    m_pEyeGlow.SetColor(0, 255, 0);
                    m_pEyeGlow.SetScale(0.1f, 1f);
                    m_pEyeGlow.SetBrightness(0, 1f);
                    break;
                case eyeState_t.CAMERA_EYE_HAPPY:
                    m_pEyeGlow.SetColor(0, 255, 0);
                    m_pEyeGlow.SetBrightness(255, 0.1f);
                    m_pEyeGlow.SetScale(0.5f, 0.1f);
                    break;
            }
        }

        void Ping()
        {
            if (m_flPingTime > Time.time) return;
            EmitSound(chans, "NPC_CombineCamera.Ping");
            m_flPingTime = Time.time + COMBINE_CAMERA_PING_TIME;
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
            SetThink(Deploy);
            SetNextThink(Time.time + 0.05f);
        }

        public void Disable()
        {
            if (m_bLifeDead) return;
            m_bEnabled = false;
            m_hEnemyTarget = null;
            SetNextThink(Time.time + 0.1f);
        }

        public void SetAngry(bool bAngry)
        {
            if (bAngry && !m_bAngry)
            {
                m_bAngry = true;
                m_nClickCount = 0;
                m_flClickTime = Time.time + 0.4f;
                EmitSound(chans, "NPC_CombineCamera.Angry");
                SetEyeState(eyeState_t.CAMERA_EYE_ANGRY);
            }
            else if (!bAngry && m_bAngry)
            {
                m_bAngry = false;
                if (m_pEyeFlash) m_pEyeFlash.SetBrightness(0);
                SetEyeState(m_hEnemyTarget ? eyeState_t.CAMERA_EYE_SEEKING_TARGET : eyeState_t.CAMERA_EYE_IDLE);
            }
        }

        void DeathThink()
        {
            if (PreThink(cameraState_e.CAMERA_DEAD)) return;

            m_vecGoalAngles = AbsAngles(transform);
            SetNextThink(Time.time + 0.1f);

            if (!m_bLifeDead)
            {
                m_bLifeDead = true;
                EmitSound(chans, "NPC_CombineCamera.Die");
                Bounds b = m_hull ? m_hull.bounds : new Bounds(transform.position, Vector3.one * (32f * HU));
                Vector3 pos = new Vector3(Random.Range(b.min.x, b.max.x), Random.Range(b.min.y, b.max.y), Random.Range(b.min.z, b.max.z));
                if (HL2FXLibrary.Ready)
                {
                    HL2FXLibrary.Instance.Smoke(pos, 2.5f);
                    HL2FXLibrary.Instance.Sparks(pos, 1, 1, Random.onUnitSphere);
                }
                SetActivity(ACT_COMBINE_CAMERA_CLOSE);
                SetEyeState(eyeState_t.CAMERA_EYE_DEAD);
                if (!isDead) Die();
            }

            if (IsActivityFinished() && !UpdateFacing())
            {
                SetHeight(COMBINE_CAMERA_RETRACT_HEIGHT);
                SetThink(null);
            }
        }

        protected override void OnDie() => Log.Chatty($"{name} stopped watching");

        public override void Gib() { }

        void SetHeight(float height)
        {
            if (!m_hull) return;
            m_hull.center = new Vector3(0f, -height * 0.5f * HU, 0f);
            m_hull.size = new Vector3(32f, height, 32f) * HU;
        }

        public override Vector3 EyePosition() => transform.TransformPoint(new Vector3(0f, -0.95f, 0f));

        public override Vector3 WorldSpaceCenter() => m_hull ? m_hull.bounds.center : transform.position;

        public override Transform Look() => m_hEnemyTarget;

        public override string GetCurrentState() => m_thinkName + (m_bAngry ? " (angry)" : "");

        public override void HandleForceChangeState(string newState)
        {
            switch (newState)
            {
                case "Enable": Enable(); break;
                case "Disable": Disable(); break;
                case "Toggle": Toggle(); break;
                case "SetAngry": SetAngry(true); break;
                case "SetIdle": SetAngry(false); break;
            }
        }

        protected override void HandleStateChange() { }

        protected internal override float PossessedAttackInterval => CAMERA_CLICK_INTERVAL;

        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            if (m_bLifeDead || !m_muzzle) return false;
            m_vecGoalAngles = CombineTurrets.VectorAngles(ToSource(aim.normalized));
            UpdateFacing();
            if (m_pEyeFlash)
            {
                m_pEyeFlash.SetScale(1f);
                m_pEyeFlash.SetBrightness(255);
                m_pEyeFlash.SetBrightness(0, 0.25f);
            }
            EmitSound(chans, "NPC_CombineCamera.Click");
            PhysNetworking.PublishNpcEffect(this, "cflash", m_eye ? m_eye.position : transform.position, Vector3.zero);
            return true;
        }
    }
}
