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
using System.Collections.Generic;
using UnityEngine;
using static GPhys.Types.Objects.CombineTurrets;
using DamageType = GPhys.Types.GTHealth.DamageType;
using Random = UnityEngine.Random;

namespace GPhys.Types.Objects
{
    public class GroundTurret : GNPC
    {
        public static GConsole.ConVar ai_newgroundturret = new("ai_newgroundturret", "0", "384 unit sensing, always enabled");

        public override bool CanBleed => false;
        public override string NpcClass => IsOpen() ? "Combine" : "Machine";

        const float GROUNDTURRET_VIEWCONE = 60f;
        const float GROUNDTURRET_RETIRE_TIME = 7f;
        const int BeamPool = 16;

        AudioSource[] chans;
        Transform m_eyes, m_light;
        Vector3 m_vecViewOffset, m_vecLightOffset;
        Vector3 m_vecClosedPos;
        float m_flFieldOfView;
        float m_flSensingDist;
        float m_flTimeNextShoot, m_flTimeLastSawEnemy, m_flTimeNextPing, m_flNextThink;
        bool m_bEnabled, m_bSeeEnemy, m_bHasExploded, m_bLifeDead;
        int m_iDeathSparks;
        float m_flDeathThinkTime = -1f;
        Transform m_hEnemy;
        readonly Dictionary<Transform, float> m_enemyLastSeen = new();
        HL2FXLibrary.SmokeTrail m_pSmoke;

        readonly Beam[] beams = new Beam[BeamPool];
        int nextBeam;
        static Material s_beamMaterial;

        protected override void Start()
        {
            deathCreatesRagdoll = false;
            maxHealth = 125f;
            base.Start();
            Spawn();
        }

        void Spawn()
        {
            chans = MakeChannels(transform);
            IgnoreOwnCollisions(transform);
            // collide with every layer so the turret rests on map floors instead of sinking through them
            foreach (var col in GetComponentsInChildren<Collider>(true)) col.includeLayers = ~0;
            if (TryGetComponent<Rigidbody>(out var body)) body.includeLayers = ~0;
            currentHealth = maxHealth = 125f;
            m_flFieldOfView = Mathf.Cos(GROUNDTURRET_VIEWCONE / 2f * Mathf.Deg2Rad);
            m_flSensingDist = ai_newgroundturret.GetBool() ? 384f : 2048f;

            m_eyes = Find(transform, "eyes");
            m_light = Find(transform, "light");
            m_flTimeNextShoot = Time.time;
            m_flTimeNextPing = Time.time;
            m_vecClosedPos = transform.position - transform.up * (2f * HU);
            m_vecViewOffset = m_eyes ? transform.InverseTransformPoint(m_eyes.position) : Vector3.zero;
            m_vecLightOffset = m_light ? transform.InverseTransformPoint(m_light.position) : Vector3.zero;

            m_bEnabled = true;
            m_flTimeLastSawEnemy = Time.time;
        }

        protected override void Think() { }

        protected override void Update()
        {
            base.Update();
            if (IsNetworkReplica) return;
            if (m_flDeathThinkTime >= 0f && Time.time >= m_flDeathThinkTime) DeathEffects();
            if (m_bLifeDead || NpcPossession.Controls(this) || Time.time < m_flNextThink) return;
            m_flNextThink = Time.time + 0.03f;
            GatherConditions();
            if (!m_bSeeEnemy) Scan();
        }

        public override bool CanTakeDamageOfType(DamageType type) => type == DamageType.Blast;

        protected override void ApplyDamageAmount(float amount, string context)
        {
            if (m_bLifeDead) return;
            currentHealth -= amount;
            OnTakeDamage(amount);
            if (currentHealth <= 0f) Event_Killed();
        }

        void Event_Killed()
        {
            m_bLifeDead = true;
            if (!isDead) Die();
            if (m_pSmoke != null) return;

            if (HL2FXLibrary.Ready)
            {
                m_pSmoke = HL2FXLibrary.Instance.CreateSmokeTrail(transform);
                m_pSmoke.spawnRate = 18f;
                m_pSmoke.particleLifetime = 3f;
                m_pSmoke.startSize = 8f;
                m_pSmoke.endSize = 32f;
                m_pSmoke.spawnRadius = 16f;
                m_pSmoke.minSpeed = 8f;
                m_pSmoke.maxSpeed = 32f;
                m_pSmoke.opacity = 0.6f;
                m_pSmoke.startColor = new Color(0.25f, 0.25f, 0.25f);
                m_pSmoke.SetLifetime(30f);
            }
            PhysNetworking.PublishNpcEffect(this, "gsmoke", transform.position, transform.up);

            m_iDeathSparks = Random.Range(6, 13);
            m_flDeathThinkTime = Time.time + 1.5f;
        }

        internal override void ReplayNpcEffect(string effect, Vector3 point, Vector3 direction, Vector3 extra)
        {
            if (effect == "cmuzzle" && HL2FXLibrary.Ready) HL2FXLibrary.Instance.CombineMuzzleFlashNPC(m_eyes);
            else if (effect == "gsmoke" && HL2FXLibrary.Ready && m_pSmoke == null)
            {
                m_pSmoke = HL2FXLibrary.Instance.CreateSmokeTrail(transform);
                m_pSmoke.spawnRate = 18f; m_pSmoke.particleLifetime = 3f; m_pSmoke.startSize = 8f; m_pSmoke.endSize = 32f;
                m_pSmoke.spawnRadius = 16f; m_pSmoke.minSpeed = 8f; m_pSmoke.maxSpeed = 32f; m_pSmoke.opacity = 0.6f;
                m_pSmoke.startColor = new Color(0.25f, 0.25f, 0.25f);
                m_pSmoke.SetLifetime(30f);
            }
            else base.ReplayNpcEffect(effect, point, direction, extra);
        }

        void DeathEffects()
        {
            if (!m_bHasExploded)
            {
                EmitSound(chans, "NPC_FloorTurret.Die");
                m_bHasExploded = true;
                m_flDeathThinkTime = Time.time + 0.5f;
                return;
            }
            EmitSound(chans, "DoSpark");
            m_iDeathSparks--;
            m_flDeathThinkTime = m_iDeathSparks == 0 ? -1f : Time.time + Random.Range(0.5f, 2.5f);
        }

        protected override void OnDie() => Log.Chatty($"{name} popped");

        public override void Gib() { }

        void GatherConditions()
        {
            if (!IsEnabled() || !IsOpen()) return;

            if (m_hEnemy && m_enemyLastSeen.TryGetValue(m_hEnemy, out float seen) && seen < Time.time - GROUNDTURRET_RETIRE_TIME)
            {
                m_enemyLastSeen.Remove(m_hEnemy);
                m_hEnemy = null;
            }

            Transform best = null;
            float bestDist = float.MaxValue;
            foreach (var t in Candidates(this))
            {
                if (!Hostile(this, t) || !QuerySeeEntity(t) || !FInViewCone(t.position) || !FVisibleTurret(t)) continue;
                m_enemyLastSeen[t] = Time.time;
                float d = (t.position - transform.position).sqrMagnitude;
                if (d < bestDist) { best = t; bestDist = d; }
            }
            if (best) m_hEnemy = best;
            if (m_hEnemy && !IsAlive(m_hEnemy)) m_hEnemy = null;

            bool seeEnemy = best && best == m_hEnemy;
            if (m_hEnemy && seeEnemy)
                m_flTimeLastSawEnemy = Time.time;
            else if (Time.time - m_flTimeLastSawEnemy >= GROUNDTURRET_RETIRE_TIME)
            {
                m_flTimeLastSawEnemy = float.MaxValue;
                return;
            }

            m_bSeeEnemy = seeEnemy;

            if (m_hEnemy && m_bSeeEnemy && IsEnabled() && m_flTimeNextShoot < Time.time)
                Shoot();
        }

        bool QuerySeeEntity(Transform t)
        {
            Vector3 d = t.position - EyePosition();
            d.y = 0f;
            return (d / HU).sqrMagnitude <= m_flSensingDist * m_flSensingDist;
        }

        bool FInViewCone(Vector3 spot)
        {
            Vector3 los = spot - EyePosition();
            los.y = 0f;
            Vector3 facing = transform.forward;
            facing.y = 0f;
            return Vector3.Dot(los.normalized, facing.normalized) > m_flFieldOfView;
        }

        bool FVisibleTurret(Transform t)
        {
            if (CombineTurrets.FVisible(this, EyePosition(), t)) return true;
            Vector3 flat = t.position - transform.position;
            flat.y = 0f;
            if ((flat / HU).sqrMagnitude < 120f * 120f && FInViewCone(t.position))
            {
                Vector3 feet = t.position + Vector3.up * HU, eye = EyePosition();
                return !Physics.Linecast(eye, feet, out var hit, ~LayerMask.GetMask("Ignore Raycast", "Gorilla Trigger"), QueryTriggerInteraction.Ignore) ||
                       hit.collider.transform.IsChildOf(t) || hit.collider.transform.IsChildOf(transform);
            }
            return false;
        }

        bool IsEnabled() => ai_newgroundturret.GetBool() || m_bEnabled;

        bool IsOpen() => Mathf.Abs(Vector3.Dot(transform.position - m_vecClosedPos, Vector3.up)) / HU > 1f;

        public override Vector3 EyePosition() =>
            ai_newgroundturret.GetBool() ? transform.position + Vector3.up * (6f * HU) : transform.TransformPoint(m_vecViewOffset);

        public override Transform Look() => m_hEnemy;

        void Shoot()
        {
            Vector3 vecSrc = EyePosition();
            Vector3 dir = IsPlayer(m_hEnemy)
                ? (BodyTarget(m_hEnemy) - vecSrc).normalized
                : ApplySpread(transform.forward, 0.5f);
            FireBullet(this, BulletType.AR2, vecSrc, dir, sk_npc_dmg_pistol.GetFloat(), "Ground Turret");

            if (HL2FXLibrary.Ready) HL2FXLibrary.Instance.CombineMuzzleFlashNPC(m_eyes);
            PhysNetworking.PublishNpcEffect(this, "cmuzzle", vecSrc, dir);
            EmitSound(chans, "NPC_FloorTurret.ShotSounds");
            m_flTimeNextShoot = Time.time + 0.09f;
        }

        void Scan()
        {
            if (m_bSeeEnemy || !IsOpen()) return;

            if (Time.time >= m_flTimeNextPing)
            {
                EmitSound(chans, "NPC_FloorTurret.Ping");
                m_flTimeNextPing = Time.time + 1f;
            }

            Vector3 vecEye = transform.TransformPoint(m_vecLightOffset);
            Vector2 abs = AbsAngles(transform);
            ProjectBeam(vecEye, AngleVectors(new Vector2(abs.x, abs.y + GROUNDTURRET_VIEWCONE / 2f)), 1, 30, 0.1f);
            ProjectBeam(vecEye, AngleVectors(new Vector2(abs.x, abs.y - GROUNDTURRET_VIEWCONE / 2f)), 1, 30, 0.1f);
            ProjectBeam(vecEye, AngleVectors(new Vector2(abs.x, abs.y + GROUNDTURRET_VIEWCONE / 2f * Mathf.Sin(Time.time * 3f))), 1, 30, 0.3f);
        }

        void ProjectBeam(Vector3 vecStart, Vector3 vecDir, int width, int brightness, float duration)
        {
            var mat = BeamMaterial();
            if (!mat) return;
            float range = m_flSensingDist * HU;
            Vector3 end = vecStart + vecDir * range;
            if (Physics.Raycast(vecStart, vecDir, out var tr, range, ~LayerMask.GetMask("Ignore Raycast", "Gorilla Trigger"), QueryTriggerInteraction.Ignore))
                end = tr.point;

            var beam = beams[nextBeam];
            if (!beam)
            {
                var go = new GameObject("GroundTurretBeam");
                go.transform.SetParent(transform, false);
                beam = beams[nextBeam] = go.AddComponent<Beam>();
            }
            nextBeam = (nextBeam + 1) % BeamPool;

            beam.Activate(new Beam.BeamInfo_t
            {
                m_nType = Beam.BeamInfo_t.BeamType.TE_BEAMPOINTS,
                m_vecStart = end,
                m_vecEnd = vecStart,
                m_nModel = mat,
                m_flLife = duration,
                m_flWidth = width * HU,
                m_flEndWidth = 0.1f * HU,
                m_Color = new Color(0f, (145 + Random.Range(-16, 17)) / 255f, 1f, brightness / 255f),
            });
        }

        static Material BeamMaterial()
        {
            if (s_beamMaterial) return s_beamMaterial;
            s_beamMaterial = SpriteMaterial("Icons/effects/bluelaser1", "bluelaser1");
            return s_beamMaterial;
        }

        public override string GetCurrentState() => m_bLifeDead ? "Dead" : m_bSeeEnemy ? "Attack" : "Scan";

        public override void HandleForceChangeState(string newState)
        {
            if (newState == "Enable") { m_bEnabled = true; m_flTimeLastSawEnemy = Time.time; }
            else if (newState == "Disable") m_bEnabled = false;
        }

        protected override void HandleStateChange() { }

        protected internal override float PossessedAttackInterval => .09f;

        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            if (reload || !m_eyes || m_bLifeDead || !ShootLibrary.Instance) return false;
            Vector3 dir = Vector3.Dot(aim.normalized, transform.forward) > m_flFieldOfView ? aim.normalized : transform.forward;
            FireBullet(this, BulletType.AR2, EyePosition(), ApplySpread(dir, 0.05f), sk_npc_dmg_pistol.GetFloat(), "Ground Turret");
            if (HL2FXLibrary.Ready) HL2FXLibrary.Instance.CombineMuzzleFlashNPC(m_eyes);
            PhysNetworking.PublishNpcEffect(this, "cmuzzle", EyePosition(), dir);
            EmitSound(chans, "NPC_FloorTurret.ShotSounds");
            return true;
        }
    }
}
