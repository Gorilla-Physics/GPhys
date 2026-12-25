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
using GPhys.Abstracts;
using GPhys.PhysNetwork;
using GPhys.Types.Gore;
using GPhys.Types.Studio;
using GorillaLocomotion;
using UnityEngine;
using UnityEngine.AI;
using DamageType = GPhys.Types.GTHealth.DamageType;
using Random = UnityEngine.Random;

namespace GPhys.Types.Objects
{
    internal static class ZombieSounds
    {
        internal sealed class Entry
        {
            public string name, chan;
            public float volMin, volMax, pitchMin, pitchMax, sndlvl;
            public bool loop;
            public string[] waves;
            public float Volume => Random.Range(volMin, volMax);
            public float Pitch => Random.Range(pitchMin, pitchMax);
        }

        const string AudioRoot = "assets/bundledassets/gphys/npcs/zombie/audio/";
        static Dictionary<string, Entry> table;

        internal static Entry Get(string name)
        {
            Load();
            if (table.TryGetValue(name, out var e)) return e;
            Log.Chatty($"zombie sound script '{name}' isnt in ZombieSounds.bytes");
            return null;
        }

        static void Load()
        {
            if (table != null) return;
            table = new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);
            var bytes = StudioAssets.Bytes("ZombieSounds");
            if (bytes == null)
            {
                Log.Warn("ZombieSounds.bytes isnt in the bundle, the zombies are gonna be real quiet");
                return;
            }
            foreach (var raw in Encoding.UTF8.GetString(bytes).Split('\n'))
            {
                var line = raw.Trim();
                if (line.Length == 0) continue;
                var f = line.Split('|');
                if (f.Length < 9) continue;
                table[f[0]] = new Entry
                {
                    name = f[0],
                    chan = f[1],
                    volMin = F(f[2]), volMax = F(f[3]),
                    pitchMin = F(f[4]), pitchMax = F(f[5]),
                    sndlvl = F(f[6]),
                    loop = f[7] == "1",
                    waves = f[8].Length > 0 ? f[8].Split(',') : Array.Empty<string>(),
                };
            }
        }

        static float F(string s) => float.Parse(s, System.Globalization.CultureInfo.InvariantCulture);

        internal static AudioClip Wave(Entry e)
        {
            if (e == null || e.waves.Length == 0) return null;
            return GSounds.Get(AudioRoot + e.waves[Random.Range(0, e.waves.Length)].Replace('\\', '/').ToLowerInvariant());
        }

        internal static void Attenuate(AudioSource s, float sndlvl)
        {
            float r = 1000f / (sndlvl > 50f ? 20f / (sndlvl - 50f) : 4f) * GActor.HU;
            s.rolloffMode = AudioRolloffMode.Logarithmic;
            s.minDistance = r * .1f;
            s.maxDistance = r * 2f;
        }

        internal static AudioSource MakeSource(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.spatialBlend = 1f;
            try { s.outputAudioMixerGroup = Plugin.Instance.mainMixer.FindMatchingGroups("Sounds")[0]; }
            catch (Exception ex) { Log.Chatty($"zombie audio mixer lookup failed: {ex.Message}"); }
            return s;
        }
    }

    public sealed class ZombieSoundPatch
    {
        public struct EnvelopePoint
        {
            public float amplitudeMin, amplitudeMax, durationMin, durationMax;
            public EnvelopePoint(float aMin, float aMax, float dMin, float dMax) { amplitudeMin = aMin; amplitudeMax = aMax; durationMin = dMin; durationMax = dMax; }
        }

        readonly AudioSource src;
        readonly float baseVolume;
        float vol, volFrom, volTo, volStart, volDur;
        float pitch = 100, pitchFrom, pitchTo, pitchStart, pitchDur;
        readonly Queue<(float target, float duration)> envelope = new Queue<(float, float)>();

        public ZombieSoundPatch(Transform parent, string script)
        {
            var e = ZombieSounds.Get(script);
            src = ZombieSounds.MakeSource(parent, "ZombiePatch_" + script);
            src.loop = true;
            baseVolume = e != null ? e.Volume : 1f;
            if (e != null) ZombieSounds.Attenuate(src, e.sndlvl);
            src.clip = ZombieSounds.Wave(e);
        }

        public bool Valid => src;

        public void Play(float volume, float pitch100)
        {
            if (!src) return;
            vol = volFrom = volTo = volume;
            pitch = pitchFrom = pitchTo = pitch100;
            volDur = pitchDur = 0;
            envelope.Clear();
            Apply();
            if (src.clip) src.Play();
        }

        public void ChangeVolume(float target, float duration)
        {
            envelope.Clear();
            RampVolume(target, duration);
        }

        void RampVolume(float target, float duration)
        {
            volFrom = vol;
            volTo = target;
            volStart = Time.time;
            volDur = duration;
            if (duration <= 0) vol = target;
        }

        public void ChangePitch(float target100, float duration)
        {
            pitchFrom = pitch;
            pitchTo = target100;
            pitchStart = Time.time;
            pitchDur = duration;
            if (duration <= 0) pitch = target100;
        }

        public float PlayEnvelope(EnvelopePoint[] points)
        {
            envelope.Clear();
            float total = 0;
            foreach (var p in points)
            {
                float d = Random.Range(p.durationMin, p.durationMax);
                envelope.Enqueue((Random.Range(p.amplitudeMin, p.amplitudeMax), d));
                total += d;
            }
            NextEnvelopeStep();
            return total;
        }

        void NextEnvelopeStep()
        {
            if (envelope.Count == 0) return;
            var (target, duration) = envelope.Dequeue();
            RampVolume(target, duration);
        }

        public void Tick()
        {
            if (!src) return;
            float now = Time.time;
            if (volDur > 0)
            {
                float t = Mathf.Clamp01((now - volStart) / volDur);
                vol = Mathf.Lerp(volFrom, volTo, t);
                if (t >= 1) { volDur = 0; NextEnvelopeStep(); }
            }
            else if (envelope.Count > 0) NextEnvelopeStep();
            if (pitchDur > 0)
            {
                float t = Mathf.Clamp01((now - pitchStart) / pitchDur);
                pitch = Mathf.Lerp(pitchFrom, pitchTo, t);
                if (t >= 1) pitchDur = 0;
            }
            Apply();
        }

        void Apply()
        {
            src.volume = Mathf.Clamp01(vol * baseVolume);
            src.pitch = Mathf.Max(.01f, pitch / 100f);
        }

        public void Destroy()
        {
            if (src) UnityEngine.Object.Destroy(src.gameObject);
        }
    }

    public abstract class BaseZombie : GActor
    {

        public static GConsole.ConVar sk_zombie_dmg_one_slash = new GConsole.ConVar("sk_zombie_dmg_one_slash", "10", "Damage of one zombie claw swipe.");
        public static GConsole.ConVar sk_zombie_dmg_both_slash = new GConsole.ConVar("sk_zombie_dmg_both_slash", "25", "Damage of a two handed zombie swipe (HL2 never actually reads it).");
        public static GConsole.ConVar zombie_basemin = new GConsole.ConVar("zombie_basemin", "100", "Lowest base pitch of a zombie moan.");
        public static GConsole.ConVar zombie_basemax = new GConsole.ConVar("zombie_basemax", "100", "Highest base pitch of a zombie moan.");
        public static GConsole.ConVar zombie_changemin = new GConsole.ConVar("zombie_changemin", "0", "Lowest moan pitch change.");
        public static GConsole.ConVar zombie_changemax = new GConsole.ConVar("zombie_changemax", "0", "Highest moan pitch change.");
        public static GConsole.ConVar zombie_stepfreq = new GConsole.ConVar("zombie_stepfreq", "4", "How rarely footsteps make a zombie moan.");
        public static GConsole.ConVar zombie_moanfreq = new GConsole.ConVar("zombie_moanfreq", "1", "How rarely angry zombies moan when there are lots of them.");
        public static GConsole.ConVar zombie_decaymin = new GConsole.ConVar("zombie_decaymin", "0.1", "Shortest moan fade.");
        public static GConsole.ConVar zombie_decaymax = new GConsole.ConVar("zombie_decaymax", "0.4", "Longest moan fade.");
        public static GConsole.ConVar zombie_ambushdist = new GConsole.ConVar("zombie_ambushdist", "16000", "Zombies further than this from a new enemy go find an ambush spot.");
        public static GConsole.ConVar sk_npc_head = new GConsole.ConVar("sk_npc_head", "3", "Headshot multiplier for NPCs (zombies and Combine soldiers use their own x2).");


        protected const float ZOMBIE_BULLET_DAMAGE_SCALE = .5f;
        protected const float ZOMBIE_FARTHEST_PHYSICS_OBJECT = 40f * 12f;
        protected const float ZOMBIE_PLAYER_MAX_SWAT_DIST = 1000;
        protected const float ZOMBIE_TORSO_HEALTH_FACTOR = .5f;
        protected const float ZOMBIE_MAX_PHYSOBJ_MASS = 60;
        protected const float ZOMBIE_PHYSOBJ_SWATDIST = 80;
        protected const float ZOMBIE_SWAT_DELAY = 5;
        protected const float ZOMBIE_FLINCH_DELAY = 3;
        protected const float ZOMBIE_BURN_TIME = 10;
        protected const float ZOMBIE_BURN_TIME_NOISE = 2;
        protected const float ZOMBIE_BUCKSHOT_TRIPLE_DAMAGE_DIST = 96;
        protected const float FLAME_DIRECT_DAMAGE_PER_SEC = 5;
        protected const float DIST_LOOK = 2048;
        protected const float FREE_KNOWLEDGE = 6;
        protected const float ENEMY_DISCARD_TIME = 15;
        protected const float AI_UNREACHABLE_TIME = 3;
        protected const float SV_GRAVITY = 600;
        protected const string HEADCRAB_BODYGROUP = "headcrab1";
        protected static readonly Color ZombieBlood = new Color(.85f, .8f, .1f);

        protected static readonly ZombieSoundPatch.EnvelopePoint[] envDefaultZombieMoanVolumeFast =
        {
            new ZombieSoundPatch.EnvelopePoint(1, 1, .1f, .1f),
            new ZombieSoundPatch.EnvelopePoint(0, 0, .2f, .3f),
        };

        protected static readonly ZombieSoundPatch.EnvelopePoint[] envDefaultZombieMoanVolume =
        {
            new ZombieSoundPatch.EnvelopePoint(1, .1f, .1f, .1f),
            new ZombieSoundPatch.EnvelopePoint(1, 1, .2f, .2f),
            new ZombieSoundPatch.EnvelopePoint(0, 0, .3f, .4f),
        };


        protected enum Cond { None, CanAttack, TooFar, NotFacing, TooClose, LocalMeleeObstruction }

        protected enum Sched
        {
            None, IdleStand, AlertFace, AlertStand, WakeAngry, CombatFace, ChaseEnemyFailed, TakeCoverFromEnemy,
            EstablishLineOfFire, BackAwayFromEnemy, FallToGround, Fail,
            ZombieMoveSwatItem, ZombieSwatItem, ZombieAttackItem, ZombieChaseEnemy, ZombieReleaseCrab, ZombieMoveToAmbush,
            ZombieWaitAmbush, ZombieWanderMedium, ZombieWanderStandoff, ZombieWanderFail, ZombieMeleeAttack1, ZombiePostMeleeWait,
            ZombieWanderAngrily, ZombieChargeEnemy, ZombieFail, FlinchPhysics,
            ZombiePoisonRangeAttack1, ZombiePoisonRangeAttack2,
            ZombinePullGrenade,
            FastZombieRangeAttack1, FastZombieUnstickJump, FastZombieClimbingUnstickJump, FastZombieMeleeAttack1, FastZombieTorsoMeleeAttack1,
            ChaseEnemy, MeleeAttack1, RangeAttack1, RangeAttack2, MoveToWeaponRange,
        }

        protected bool COND_SEE_ENEMY, COND_NEW_ENEMY, COND_ENEMY_DEAD, COND_ENEMY_OCCLUDED, COND_LOST_ENEMY, COND_ENEMY_UNREACHABLE,
            COND_CAN_MELEE_ATTACK1, COND_CAN_RANGE_ATTACK1, COND_CAN_RANGE_ATTACK2, COND_TOO_FAR_TO_ATTACK, COND_NOT_FACING_ATTACK,
            COND_TOO_CLOSE_TO_ATTACK, COND_LIGHT_DAMAGE, COND_HEAVY_DAMAGE, COND_PHYSICS_DAMAGE, COND_TASK_FAILED, COND_PROVOKED,
            COND_ZOMBIE_CAN_SWAT_ATTACK, COND_ZOMBIE_RELEASECRAB, COND_ZOMBIE_LOCAL_MELEE_OBSTRUCTION;


        public bool m_fIsTorso;
        public bool m_fIsHeadless;
        protected float m_flNextFlinch;
        protected bool m_bHeadShot;
        protected float m_flBurnDamage;
        protected float m_flBurnDamageResetTime;
        protected Rigidbody m_hPhysicsEnt;
        protected float m_flNextMoanSound;
        protected float m_flNextSwat;
        protected float m_flNextSwatScan;
        protected float m_flMoanPitch;
        protected int m_iMoanSound;
        protected ZombieSoundPatch m_pMoanSound;
        protected float m_flFieldOfView = .2f;
        protected float m_flNextAttack;
        public bool wasHeadshotted;

        static int g_numZombies;
        static int s_iAngryZombies;

        protected Transform m_hEnemy;
        protected Vector3 m_vecEnemyLKP;
        protected float m_flEnemyFirstSeen, m_flEnemyLastSeen, m_flUnreachableUntil;

        protected DamageType m_eDamageType;
        protected bool m_bDamageHasPoint;
        protected Vector3 m_vecDamagePoint, m_vecDamageNormal;
        protected float m_flCrusherMass;
        protected Vector3 m_vecCrusherPos;
        Vector3 m_vecDamageDir;
        bool m_bRemoveSilently;
        bool m_bWasOnFire;

        protected bool m_bAirborne;
        protected Vector3 m_vecAirVelocity;
        float m_flAirStart;
        readonly RaycastHit[] airHits = new RaycastHit[48];

        internal float startHealth = -1;
        internal Transform startEnemy;
        internal Vector3 startVelocity;
        internal bool startIgnite;

        AudioSource chanVoice, chanWeapon, chanBody, chanItem, chanStatic;


        protected abstract string ZombieKey { get; }
        protected abstract string LegsKey { get; }
        protected abstract string TorsoKey { get; }
        protected abstract HeadcrabType HeadcrabKind { get; }
        protected abstract float SpawnHealth { get; }
        public override string FaceName => ZombieKey + "Face";
        public override string LibraryName => ZombieKey + "Anims";
        protected override float HullRadius => (m_fIsTorso ? 12 : 13) * HU;
        protected override float HullHeight => (m_fIsTorso ? 24 : 72) * HU;
        public override string NpcClass => "Zombie";

        protected virtual float GetClawAttackRange() => 55;
        protected virtual bool CanSwatPhysicsObjects() => true;
        protected virtual bool CanBecomeLiveTorso() => false;
        protected virtual bool MustCloseToAttack() => true;
        protected virtual bool ShouldPlayIdleSound() => false;
        protected virtual string GetMoanSound(int nSound) => null;
        protected virtual BaseZombie SpawnLiveTorso(Vector3 position, Quaternion rotation) => null;
        protected virtual int RangeAttack1Conditions(float flDot, float flDist) => 0;
        protected virtual int RangeAttack2Conditions(float flDot, float flDist) => 0;

        protected virtual void PainSound() { }
        protected virtual void DeathSound() { }
        protected virtual void AlertSound() { }
        protected virtual void IdleSound() { }
        protected virtual void AttackSound() { }
        protected virtual void AttackHitSound() { }
        protected virtual void AttackMissSound() { }
        protected virtual void FootstepSound(bool fRightFoot) { }
        protected virtual void FootscuffSound(bool fRightFoot) { }


        protected override void InitializeGNPC()
        {
            m_iMoanSound = g_numZombies++;
            maxHealth = SpawnHealth;
            base.InitializeGNPC();
            cameraDistance = 4.5f;
            cameraHeight = 1f;
            chanVoice = ZombieSounds.MakeSource(transform, "ZombieChan_voice");
            chanWeapon = ZombieSounds.MakeSource(transform, "ZombieChan_weapon");
            chanBody = ZombieSounds.MakeSource(transform, "ZombieChan_body");
            chanItem = ZombieSounds.MakeSource(transform, "ZombieChan_item");
            chanStatic = ZombieSounds.MakeSource(transform, "ZombieChan_static");
            m_flNextSwat = Time.time;
            m_flNextSwatScan = Time.time;
            m_flNextMoanSound = Time.time + 9999;
            m_flNextAttack = Time.time;
            SetZombieModel();
            if (startHealth > 0) { maxHealth = startHealth; currentHealth = startHealth; }
            if (startEnemy) SetEnemy(startEnemy);
            if (startIgnite) Ignite(30);
            if (startVelocity != Vector3.zero) LaunchAirborne(startVelocity);
            ZombieSpawn();
        }

        protected virtual void ZombieSpawn() { }

        protected override void OnBodyBuilt()
        {
            SetZombieModel();
        }

        protected virtual void SetZombieModel()
        {
            SetBodygroup(HEADCRAB_BODYGROUP, !m_fIsHeadless);
        }

        protected void SetBodygroup(string bodypart, bool on)
        {
            if (!Actor || !Actor.Rig) return;
            foreach (var r in Actor.Rig.Renderers)
                if (r && r.name.StartsWith(bodypart + "/", StringComparison.OrdinalIgnoreCase)) r.enabled = on;
        }

        protected bool GetBodygroup(string bodypart)
        {
            if (!Actor || !Actor.Rig) return false;
            foreach (var r in Actor.Rig.Renderers)
                if (r && r.name.StartsWith(bodypart + "/", StringComparison.OrdinalIgnoreCase)) return r.enabled;
            return false;
        }

        protected bool GetAttachment(string name, out Vector3 pos, out Quaternion rot)
        {
            if (Actor && Actor.Rig && Actor.Rig.Attachment(name, out pos, out rot)) return true;
            pos = WorldSpaceCenter();
            rot = transform.rotation;
            return false;
        }

        public override Vector3 EyePosition()
        {
            if (Actor && Actor.Rig)
            {
                if (Actor.Rig.Attachment("eyes", out var p, out _)) return p;
                if (Actor.Rig.Attachment("head", out p, out _)) return p;
            }
            return transform.position + Vector3.up * (m_fIsTorso ? 14 : 64) * HU;
        }

        public override Color GetBloodColor() => ZombieBlood;

        protected override void OnDestroy()
        {
            if (State == NpcState.Combat) s_iAngryZombies = Mathf.Max(0, s_iAngryZombies - 1);
            StopLoopingSounds();
            base.OnDestroy();
        }


        protected void EmitSound(string script)
        {
            var e = ZombieSounds.Get(script);
            if (e == null) return;
            var clip = ZombieSounds.Wave(e);
            if (!clip) return;
            var s = e.chan switch
            {
                "CHAN_VOICE" => chanVoice,
                "CHAN_WEAPON" => chanWeapon,
                "CHAN_BODY" => chanBody,
                "CHAN_ITEM" => chanItem,
                _ => chanStatic,
            };
            if (!s) return;
            ZombieSounds.Attenuate(s, e.sndlvl);
            s.pitch = e.Pitch / 100f;
            if (script.EndsWith(".Die", StringComparison.Ordinal))
            {
                s.transform.SetParent(null, true);
                Destroy(s.gameObject, clip.length / Mathf.Max(.01f, s.pitch) + .1f);
            }
            if (e.chan == "CHAN_BODY" || e.chan == "CHAN_STATIC") { s.PlayOneShot(clip, e.Volume); return; }
            s.Stop();
            s.clip = clip;
            s.volume = e.Volume;
            s.Play();
        }

        protected bool IsOnFire() => FlameManager.IsEntityBurning(gameObject);

        protected bool CanPlayMoanSound()
        {
            if (IsOnFire()) return false;
            if (s_iAngryZombies <= 4) return true;
            return Random.Range(1, Mathf.Max(1, zombie_moanfreq.GetInt() * (s_iAngryZombies / 2)) + 1) == 1;
        }

        protected virtual void MoanSound(ZombieSoundPatch.EnvelopePoint[] pEnvelope)
        {
            if (m_pMoanSound == null)
            {
                string pszSound = GetMoanSound(m_iMoanSound);
                if (pszSound == null) return;
                m_flMoanPitch = Random.Range(zombie_basemin.GetInt(), zombie_basemax.GetInt() + 1);
                m_pMoanSound = new ZombieSoundPatch(transform, pszSound);
                m_pMoanSound.Play(1, m_flMoanPitch);
            }
            if (Random.Range(1, 3) == 1) IdleSound();
            var env = pEnvelope;
            if (pEnvelope == envDefaultZombieMoanVolumeFast)
            {
                env = (ZombieSoundPatch.EnvelopePoint[])pEnvelope.Clone();
                env[1].durationMin = zombie_decaymin.GetFloat();
                env[1].durationMax = zombie_decaymax.GetFloat();
            }
            float duration = m_pMoanSound.PlayEnvelope(env);
            float flPitch = Random.Range((int)m_flMoanPitch + zombie_changemin.GetInt(), (int)m_flMoanPitch + zombie_changemax.GetInt() + 1);
            m_pMoanSound.ChangePitch(flPitch, .3f);
            m_flNextMoanSound = Time.time + duration + 9999;
        }

        protected virtual bool ShouldPlayFootstepMoan() =>
            Random.Range(1, Mathf.Max(1, zombie_stepfreq.GetInt() * s_iAngryZombies) + 1) == 1;

        protected virtual void StopLoopingSounds()
        {
            m_pMoanSound?.Destroy();
            m_pMoanSound = null;
        }

        protected virtual void TickSoundPatches() => m_pMoanSound?.Tick();

        protected void PoundSound()
        {
            Vector3 eye = EyePosition();
            var tr = Trace(eye, transform.forward, 128 * HU);
            if (!tr.collider) return;
            EmitSound("NPC_BaseZombie.PoundDoor");
        }


        protected bool HasActivity(string act) => Anim && Anim.Library.HasActivity(act);

        protected virtual string NPC_TranslateActivity(string baseAct)
        {
            if (IsOnFire())
            {
                switch (baseAct)
                {
                    case "ACT_RUN_ON_FIRE":
                    case "ACT_WALK": return "ACT_WALK_ON_FIRE";
                    case "ACT_IDLE": return "ACT_IDLE_ON_FIRE";
                }
            }
            if (baseAct == "ACT_IDLE" && State == NpcState.Combat && HasActivity("ACT_IDLE_ANGRY")) return "ACT_IDLE_ANGRY";
            return baseAct;
        }

        protected string TranslateActivity(string act)
        {
            string t = NPC_TranslateActivity(act);
            if (HasActivity(t)) return t;
            if (t == "ACT_RUN" || t == "ACT_WALK_ON_FIRE") return HasActivity("ACT_WALK") ? "ACT_WALK" : act;
            return HasActivity(act) ? act : "ACT_IDLE";
        }

        protected override string IdleActivity => TranslateActivity("ACT_IDLE");
        protected override string WalkActivity => TranslateActivity("ACT_WALK");
        protected override string RunActivity => TranslateActivity("ACT_RUN");

        protected void HoldActivity(string act)
        {
            SetActivity(TranslateActivity(act), Activity != TranslateActivity(act));
            StopMoving();
            animDelay = Time.time + 9999;
        }

        protected void ReleaseActivity() => animDelay = 0;

        protected bool IsActivityFinished() => !Anim || Anim.SequenceFinished || Time.time >= animDelay;

        protected bool SequenceHasMoveYaw()
        {
            if (!Anim || Anim.Current == null) return false;
            int p = Anim.LookupPoseParameter("move_yaw");
            return p >= 0 && (Anim.Current.param0 == p || Anim.Current.param1 == p);
        }

        protected virtual float MaxYawSpeed()
        {
            if (m_fIsTorso) return 60;
            if (IsMoving && SequenceHasMoveYaw()) return 15;
            switch (Activity)
            {
                case "ACT_TURN_LEFT":
                case "ACT_TURN_RIGHT": return 100;
                case "ACT_RUN": return 15;
                case "ACT_WALK":
                case "ACT_IDLE": return 25;
                case "ACT_RANGE_ATTACK1":
                case "ACT_RANGE_ATTACK2":
                case "ACT_MELEE_ATTACK1":
                case "ACT_MELEE_ATTACK2": return 120;
                default: return 90;
            }
        }

        protected void OverrideMoveFacing()
        {
            if (!moving || !SequenceHasMoveYaw() || !OnMesh) return;
            Vector3 dir = Flat(DesiredVelocity);
            if (dir.sqrMagnitude < 1e-4f) return;
            float flMoveYaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            float ideal = flMoveYaw;
            if (m_hEnemy)
            {
                Vector3 to = Flat(AGrunt.AimPoint(m_hEnemy) - WorldSpaceCenter());
                float flEDist = to.magnitude / HU;
                if (flEDist < 256)
                {
                    float flEYaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                    ideal = flEDist < 128 ? flEYaw : flMoveYaw + Mathf.DeltaAngle(flMoveYaw, flEYaw) * (2 - flEDist / 128f);
                }
            }
            idealYaw = ideal;
            hasIdealYaw = true;
        }


        protected override void HandleAnimEvent(StudioAnimLibrary.Event e)
        {
            if (IsNetworkReplica) { ReplicaAnimEvent(e); return; }
            switch (e.name)
            {
                case "AE_NPC_ATTACK_BROADCAST":
                    return;
                case "AE_ZOMBIE_POUND": PoundSound(); return;
                case "AE_ZOMBIE_ALERTSOUND": AlertSound(); return;
                case "AE_ZOMBIE_STEP_LEFT": FootstepSound(false); return;
                case "AE_ZOMBIE_STEP_RIGHT": FootstepSound(true); return;
                case "AE_ZOMBIE_GET_UP":
                    if (!IsOnFire())
                    {
                        m_flNextMoanSound = Time.time;
                        MoanSound(envDefaultZombieMoanVolumeFast);
                    }
                    return;
                case "AE_ZOMBIE_SCUFF_LEFT": FootscuffSound(false); return;
                case "AE_ZOMBIE_SCUFF_RIGHT": FootscuffSound(true); return;
                case "AE_ZOMBIE_STARTSWAT": AttackSound(); return;
                case "AE_ZOMBIE_ATTACK_SCREAM": AttackSound(); return;
                case "AE_ZOMBIE_SWATITEM": SwatItem(); return;
                case "AE_ZOMBIE_ATTACK_RIGHT":
                {
                    Vector3 right = transform.right * 100, forward = transform.forward * 200;
                    ClawAttack(GetClawAttackRange(), sk_zombie_dmg_one_slash.GetFloat(), right + forward, BloodOrigin.RightHand);
                    return;
                }
                case "AE_ZOMBIE_ATTACK_LEFT":
                {
                    Vector3 right = transform.right * -100, forward = transform.forward * 200;
                    ClawAttack(GetClawAttackRange(), sk_zombie_dmg_one_slash.GetFloat(), right + forward, BloodOrigin.LeftHand);
                    return;
                }
                case "AE_ZOMBIE_ATTACK_BOTH":
                    ClawAttack(GetClawAttackRange(), sk_zombie_dmg_one_slash.GetFloat(), transform.forward * 200, BloodOrigin.BothHands);
                    return;
                case "AE_ZOMBIE_POPHEADCRAB":
                    return;
            }
            base.HandleAnimEvent(e);
        }

        void ReplicaAnimEvent(StudioAnimLibrary.Event e)
        {
            switch (e.name)
            {
                case "AE_ZOMBIE_STEP_LEFT": FootstepSound(false); break;
                case "AE_ZOMBIE_STEP_RIGHT": FootstepSound(true); break;
                case "AE_ZOMBIE_SCUFF_LEFT": FootscuffSound(false); break;
                case "AE_ZOMBIE_SCUFF_RIGHT": FootscuffSound(true); break;
                case "AE_ZOMBIE_ATTACK_SCREAM":
                case "AE_ZOMBIE_STARTSWAT": AttackSound(); break;
                default: ReplicaEvent(e); break;
            }
        }

        protected virtual void ReplicaEvent(StudioAnimLibrary.Event e) { }


        protected enum BloodOrigin { LeftHand, RightHand, BothHands, Bite }

        protected Transform ClawAttack(float flDist, float iDamage, Vector3 vecVelocityPunch, BloodOrigin bloodOrigin)
        {
            if (m_hEnemy && !isBeingMindControlled)
            {
                Vector3 c = WorldSpaceCenter(), to = AGrunt.AimPoint(m_hEnemy) - c;
                if (to.sqrMagnitude > 1e-6f && WorldBlocked(c, to.normalized, to.magnitude, 8 * HU)) return null;
            }

            Transform pHurt = CheckTraceHullAttack(flDist, iDamage, DamageType.Slash, out Collider hitCol, out Vector3 hitPoint);

            if (!pHurt && m_hPhysicsEnt && IsCurSchedule(Sched.ZombieAttackItem))
            {
                Vector3 vForce = (m_hPhysicsEnt.worldCenterOfMass - WorldSpaceCenter()).normalized * 5 * 24 * HU;
                m_hPhysicsEnt.AddForce(vForce, ForceMode.VelocityChange);
                pHurt = m_hPhysicsEnt.transform;
            }

            if (pHurt)
            {
                AttackHitSound();
                if (pHurt == GlobalGorillaTransform)
                {
                    if (GTHealth.Instance) GTHealth.Instance.DoLaunch(vecVelocityPunch * HU);
                }
                else if (pHurt.TryGetComponent<GNPC>(out var victim) && victim.CanBleed)
                {
                    float size = Mathf.Min(iDamage, 30) / 30f;
                    if (bloodOrigin == BloodOrigin.LeftHand || bloodOrigin == BloodOrigin.BothHands)
                        if (GetAttachment("Blood_Left", out var p, out _)) victim.OnBleedEffect(p, size);
                    if (bloodOrigin == BloodOrigin.RightHand || bloodOrigin == BloodOrigin.BothHands)
                        if (GetAttachment("Blood_Right", out var p, out _)) victim.OnBleedEffect(p, size);
                }
            }
            else AttackMissSound();

            if (m_hPhysicsEnt && pHurt == m_hPhysicsEnt.transform && IsCurSchedule(Sched.ZombieAttackItem))
            {
                m_hPhysicsEnt = null;
                m_flNextSwat = Time.time + Random.Range(2f, 4f);
            }
            return pHurt;
        }

        protected Transform CheckTraceHullAttack(float flDist, float iDamage, DamageType type, out Collider hitCol, out Vector3 hitPoint)
        {
            hitCol = null;
            hitPoint = default;
            float r = HullRadius;
            Vector3 start = transform.position + Vector3.up * HullHeight * .5f;
            Vector3 dir = transform.forward;
            Vector3 half = new Vector3(r, r, r);
            int n = Physics.BoxCastNonAlloc(start - dir * r, half, dir, airHits, transform.rotation, flDist * HU + r, Physics.AllLayers, QueryTriggerInteraction.Collide);
            Transform best = null;
            float bestDist = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var h = airHits[i];
                if (!h.collider || h.collider.transform.IsChildOf(transform) || !RetroPlayerTargets.IsAttackCollider(h.collider)) continue;
                var t = DamageableTarget(h.collider);
                if (!t || h.distance >= bestDist) continue;
                best = t;
                bestDist = h.distance;
                hitCol = h.collider;
                hitPoint = h.point == Vector3.zero ? h.collider.ClosestPoint(start) : h.point;
            }
            if (!best) return null;
            DealDamage(best, hitCol, iDamage, type, hitPoint);
            return best;
        }

        Transform DamageableTarget(Collider c)
        {
            var npc = c.GetComponentInParent<GNPC>();
            if (npc) return npc != this && !npc.IsDeadNPC() && (!(npc is BaseZombie) || isBeingMindControlled) ? npc.transform : null;
            // everyone's rig hangs off the same root, so ask the rig and not the root.
            var player = AGrunt.HitTarget(c);
            if (player) return player == GlobalGorillaTransform && NpcPossession.Controls(this) ? null : player;
            var body = c.attachedRigidbody;
            if (body && !body.isKinematic && c.GetComponentInParent<PhysicObject>()) return body.transform;
            return null;
        }

        protected void DealDamage(Transform target, Collider col, float dmg, DamageType type, Vector3 point)
        {
            if (dmg <= 0 || !target) return;
            if (target == GlobalGorillaTransform)
            {
                if (GTHealth.Instance && !noTarget.GetBool()) GTHealth.Instance.Damage(dmg, type, "Zombie");
                return;
            }
            if (target.TryGetComponent<GNPC>(out var npc))
            {
                if (!PhysNetworking.RouteDamageToPossession(npc, dmg, type)) npc.TakeDamage(dmg, type, point, -transform.forward, "Zombie");
                return;
            }
            if (RetroPlayerTargets.DamageRemote(target, dmg, "Zombie", this, type)) return;
            var body = col ? col.attachedRigidbody : null;
            if (body && !body.isKinematic) body.AddForceAtPosition(transform.forward * dmg * .2f, point, ForceMode.Impulse);
        }

        protected bool WorldBlocked(Vector3 from, Vector3 dir, float dist, float halfExtent)
        {
            int n = Physics.BoxCastNonAlloc(from, Vector3.one * halfExtent, dir, airHits, Quaternion.identity, dist, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = airHits[i].collider;
                if (!c || c.transform.IsChildOf(transform) || c.attachedRigidbody || c.GetComponentInParent<GNPC>()) continue;
                if (GTPlayer.Instance != null && c.transform.IsChildOf(GTPlayer.Instance.transform)) continue;
                return true;
            }
            return false;
        }


        protected bool FindNearestPhysicsObject(float iMaxMass)
        {
            if (!CanSwatPhysicsObjects() || !m_hEnemy) { m_hPhysicsEnt = null; return false; }
            Vector3 vecDirToEnemy = m_hEnemy.position - transform.position;
            float dist = vecDirToEnemy.magnitude / HU;
            vecDirToEnemy = Flat(vecDirToEnemy).normalized;
            if (dist > ZOMBIE_PLAYER_MAX_SWAT_DIST) return false;

            float flNearestDist = Mathf.Min(dist, ZOMBIE_FARTHEST_PHYSICS_OBJECT * .5f);
            Vector3 delta = new Vector3(flNearestDist * HU, HullHeight * 2, flNearestDist * HU);
            var cols = Physics.OverlapBox(transform.position, delta, Quaternion.identity, Physics.AllLayers, QueryTriggerInteraction.Ignore);
            float knees = transform.position.y + HullHeight * .25f;
            float eyes = EyePosition().y;
            Rigidbody pNearest = null;
            var seen = new HashSet<Rigidbody>();
            foreach (var c in cols)
            {
                var body = c.attachedRigidbody;
                if (!body || !seen.Add(body) || body.isKinematic || body.mass > iMaxMass || !body.IsSleeping()) continue;
                if (body.GetComponentInParent<GNPC>() || body.GetComponentInParent<GPhys.Types.Objects.Ragdoll>()) continue;
                if (GTPlayer.Instance != null && body.transform.IsChildOf(GTPlayer.Instance.transform)) continue;
                Vector3 center = body.worldCenterOfMass;
                float flDist = Flat(center - transform.position).magnitude / HU;
                if (flDist >= flNearestDist) continue;
                Vector3 vecDirToObject = Flat(center - transform.position).normalized;
                if (Vector3.Dot(vecDirToEnemy, vecDirToObject) < .8f) continue;
                if (flDist >= Flat(center - m_hEnemy.position).magnitude / HU) continue;
                var bounds = c.bounds;
                foreach (var other in body.GetComponentsInChildren<Collider>()) bounds.Encapsulate(other.bounds);
                if (center.y + bounds.extents.magnitude < knees) continue;
                if (center.y > eyes) continue;
                if (bounds.max.y < knees) continue;
                if (!ClearLine(EyePosition(), center, body.transform)) continue;
                if (!ClearLine(EyeOf(m_hEnemy), center, body.transform)) continue;
                pNearest = body;
                flNearestDist = flDist;
            }
            m_hPhysicsEnt = pNearest;
            return m_hPhysicsEnt;
        }

        protected float DistToPhysicsEnt() =>
            m_hPhysicsEnt ? Flat(m_hPhysicsEnt.worldCenterOfMass - transform.position).magnitude / HU : ZOMBIE_PHYSOBJ_SWATDIST + 1;

        protected string GetSwatActivity()
        {
            Vector3 vecRight = Flat(transform.right);
            Vector3 vecDirToObj = Flat(m_hPhysicsEnt.position - transform.position).normalized;
            float flDot = Vector3.Dot(vecRight, vecDirToObj);
            float flZDiff = WorldSpaceCenter().y - m_hPhysicsEnt.worldCenterOfMass.y;
            if (flDot >= 0) return flZDiff < 0 ? "ACT_ZOM_SWATRIGHTMID" : "ACT_ZOM_SWATRIGHTLOW";
            return flZDiff < 0 ? "ACT_ZOM_SWATLEFTMID" : "ACT_ZOM_SWATLEFTLOW";
        }

        void SwatItem()
        {
            if (!m_hEnemy && !isBeingMindControlled) return;
            if (!m_hPhysicsEnt) { Log.Chatty("zombie lost its swat item mid swing, rude"); return; }
            EmitSound("NPC_BaseZombie.Swat");
            Vector3 physicsCenter = m_hPhysicsEnt.worldCenterOfMass;
            Vector3 v = ((isBeingMindControlled ? PossessedTarget() : AGrunt.AimPoint(m_hEnemy)) - physicsCenter).normalized * 800;
            v.y += 200;
            m_hPhysicsEnt.WakeUp();
            m_hPhysicsEnt.AddForce(v * HU, ForceMode.VelocityChange);
            m_hPhysicsEnt.AddTorque(new Vector3(Random.Range(-180f, 180f), 20, Random.Range(-360f, 360f)) * Mathf.Deg2Rad, ForceMode.VelocityChange);
            m_hPhysicsEnt = null;
            m_flNextSwatScan = Time.time + ZOMBIE_SWAT_DELAY;
        }


        public override void TakeDamage(float damage)
        {
            m_eDamageType = DamageType.Normal;
            m_bDamageHasPoint = false;
            m_bHeadShot = false;
            base.TakeDamage(damage);
        }

        public override void TakeDamage(float damage, DamageType type)
        {
            m_eDamageType = type;
            m_bDamageHasPoint = false;
            m_bHeadShot = false;
            base.TakeDamage(damage, type);
        }

        public override void TakeDamage(float damage, DamageType type, Vector3 hitPoint, Vector3 normalHit)
        {
            m_eDamageType = type;
            m_bDamageHasPoint = true;
            m_vecDamagePoint = hitPoint;
            m_vecDamageNormal = normalHit;
            m_bHeadShot = !isDead && Actor && ZombieHitTest.IsHead(Actor.Rig, hitPoint);
            base.TakeDamage(damage, type, hitPoint, normalHit);
        }

        protected virtual float GetHitgroupDamageMultiplier() => m_bHeadShot ? 2f : 1f;

        public override void OnHitByObject(float mass, Vector3 basePos)
        {
            if (isDead || IsNetworkReplica) return;
            float speed = 0;
            foreach (var c in Physics.OverlapSphere(basePos, .3f, Physics.AllLayers, QueryTriggerInteraction.Ignore))
            {
                var b = c.attachedRigidbody;
                if (b && !b.isKinematic && !b.transform.IsChildOf(transform)) speed = Mathf.Max(speed, b.linearVelocity.magnitude / HU);
            }
            float dmg = speed >= 1000 ? 500 : speed >= 500 ? 100 : speed >= 350 ? 50 : speed >= 250 ? 10 : speed >= 150 ? 5 : 0;
            if (mass < 15) dmg *= mass / 15f;
            if (dmg <= 0) return;
            m_flCrusherMass = mass;
            m_vecCrusherPos = basePos;
            COND_PHYSICS_DAMAGE = true;
            TakeDamage(dmg, DamageType.Crush, basePos, (transform.position - basePos).normalized);
            m_flCrusherMass = 0;
        }

        protected override void ApplyDamageAmount(float amount, string context)
        {
            if (isDead || IsNetworkReplica) { base.ApplyDamageAmount(amount, context); return; }
            OnTakeDamage_Alive(amount * GetHitgroupDamageMultiplier());
        }

        protected virtual void OnTakeDamage_Alive(float flDamage)
        {
            DamageType type = m_eDamageType;
            bool direct = lastAttacker == "Fire";
            if (type == DamageType.Burn)
            {
                if (IsOnFire() && !direct) { m_bHeadShot = false; return; }
                Scorch();
            }
            if (!m_bHeadShot && type == DamageType.Bullet) flDamage *= ZOMBIE_BULLET_DAMAGE_SCALE;
            if (ShouldIgnite(flDamage)) Ignite(100);

            if (flDamage > 0)
            {
                currentHealth -= flDamage;
                COND_LIGHT_DAMAGE = true;
                if (IsHeavyDamage(flDamage)) COND_HEAVY_DAMAGE = true;
                if (m_bDamageHasPoint) m_vecDamageDir = m_vecDamagePoint - m_vecDamageNormal;
                ReactToDamage();
                if (currentHealth > 0) PainSound();
                OnTakeDamage(flDamage);
            }
            if (m_bHeadShot && currentHealth <= 0) wasHeadshotted = true;

            float flDamageThreshold = Mathf.Min(1, flDamage / maxHealth);
            bool bChopped = IsChopped(flDamage);
            bool bSquashed = IsSquashed();
            if (!m_fIsTorso && (bChopped || bSquashed))
            {
                if (bChopped) EmitSound("E3_Phystown.Slicer");
                DieChopped(bSquashed);
            }
            else
            {
                switch (ShouldReleaseHeadcrab(flDamageThreshold, flDamage))
                {
                    case HeadcrabRelease.Immediate:
                        ReleaseHeadcrab(EyePosition(), Vector3.zero, true, true, false);
                        break;
                    case HeadcrabRelease.Ragdoll:
                        ReleaseHeadcrab(EyePosition(), DamageForce(flDamage) * .25f, true, false, true);
                        break;
                    case HeadcrabRelease.RagdollSlicedOff:
                        EmitSound("E3_Phystown.Slicer");
                        ReleaseHeadcrab(EyePosition(), DamageForce(flDamage) * .1f + new Vector3(0, 2000, 0), true, false, true);
                        break;
                    case HeadcrabRelease.Scheduled:
                        COND_ZOMBIE_RELEASECRAB = true;
                        break;
                }
                if (ShouldBecomeTorso(flDamageThreshold))
                {
                    if (CanBecomeLiveTorso())
                    {
                        bool ignite = type == DamageType.Blast && Random.Range(0, 2) == 0;
                        BecomeTorso(Vector3.zero, DamageForce(flDamage) * .5f, flDamageThreshold >= 1, ignite);
                    }
                    else if (Random.Range(1, 4) == 1) DieChopped(false);
                }
            }
            m_bHeadShot = false;
            if (currentHealth <= 0 && !isDead) Die();
        }

        protected Vector3 DamageForce(float flDamage)
        {
            Vector3 dir = m_bDamageHasPoint && m_vecDamageNormal.sqrMagnitude > 1e-4f ? -m_vecDamageNormal : -transform.forward;
            return dir.normalized * flDamage * 300;
        }

        protected virtual bool IsHeavyDamage(float flDamage) => flDamage > 20;

        void Scorch()
        {
            if (!Actor || !Actor.Rig) return;
            foreach (var r in Actor.Rig.Renderers)
            {
                if (!r) continue;
                var m = r.material;
                if (!m.HasProperty("_Color")) continue;
                Color c = m.color;
                float step = 8f / 255f, min = 50f / 255f;
                m.color = new Color(Mathf.Max(min, c.r - step), Mathf.Max(min, c.g - step), Mathf.Max(min, c.b - step), c.a);
            }
        }

        void ReactToDamage()
        {
            if (State == NpcState.Idle) SetState(NpcState.Alert);
            COND_PROVOKED = true;
            if (m_hEnemy) return;
            Transform best = null;
            float bestD = DIST_LOOK * HU;
            foreach (var t in Candidates())
            {
                if (!Hostile(t)) continue;
                float d = Vector3.Distance(t.position, transform.position);
                if (d < bestD && ClearLine(EyePosition(), AGrunt.AimPoint(t), t)) { best = t; bestD = d; }
            }
            if (best) SetEnemy(best);
        }

        protected virtual bool ShouldBecomeTorso(float flDamageThreshold)
        {
            if (m_fIsTorso) return false;
            return m_eDamageType == DamageType.Blast && flDamageThreshold >= .5f;
        }

        protected enum HeadcrabRelease { No, Immediate, Ragdoll, RagdollSlicedOff, Vaporize, Scheduled }

        protected virtual HeadcrabRelease ShouldReleaseHeadcrab(float flDamageThreshold, float flDamage)
        {
            if (currentHealth > 0) return HeadcrabRelease.No;
            if (m_eDamageType == DamageType.Bullet)
            {
                if (m_bHeadShot) { if (flDamageThreshold > .25f) return HeadcrabRelease.Ragdoll; }
                else return HeadcrabRelease.Immediate;
            }
            if (m_eDamageType == DamageType.Blast) return HeadcrabRelease.Ragdoll;
            if (m_fIsTorso && IsChopped(flDamage)) return HeadcrabRelease.RagdollSlicedOff;
            return HeadcrabRelease.No;
        }

        protected virtual bool IsChopped(float flDamage)
        {
            float flDamageThreshold = Mathf.Min(1, flDamage / maxHealth);
            if (currentHealth > 0 || flDamageThreshold <= .5f) return false;
            return false;
        }

        protected virtual bool IsSquashed() => false;

        protected bool ShouldIgnite(float flDamage)
        {
            if (IsOnFire()) return false;
            if (m_eDamageType == DamageType.Burn)
            {
                m_flBurnDamage += flDamage;
                m_flBurnDamageResetTime = Time.time + 5;
                if (m_flBurnDamage >= maxHealth * .1f) return true;
            }
            return false;
        }

        public virtual void Ignite(float flFlameLifetime)
        {
            if (IsOnFire() || isDead) return;
            FlameManager.IgniteEntity(gameObject, false);
            float burn = FLAME_DIRECT_DAMAGE_PER_SEC * (ZOMBIE_BURN_TIME + Random.Range(-ZOMBIE_BURN_TIME_NOISE, ZOMBIE_BURN_TIME_NOISE));
            currentHealth = Mathf.Min(currentHealth, burn);
            m_bWasOnFire = true;
            OnIgnited();
        }

        protected virtual void OnIgnited() { }
        protected virtual void Extinguish() { }

        protected bool ShouldIgniteZombieGib() => IsOnFire();

        protected void DieChopped(bool bSquashed)
        {
            if (isDead) return;
            Vector3 forceVector = DamageForce(Mathf.Max(1, maxHealth));
            if (!m_fIsHeadless && !bSquashed && Random.Range(0, 2) == 0)
                ReleaseHeadcrab(EyePosition(), forceVector * .005f, true, false, false);

            Vector3 vecLegsForce = new Vector3(Random.Range(-400f, 400f), Random.Range(0f, 250f), Random.Range(-400f, 400f));
            if (bSquashed && vecLegsForce.y > 0) vecLegsForce.y *= -10;
            CreateRagGib(LegsKey, transform.position, transform.rotation, vecLegsForce, ShouldIgniteZombieGib(), null);

            forceVector *= Random.Range(.04f, .06f);
            forceVector.y = 100 * 12 * 5 * Random.Range(.8f, 1.2f);
            if (bSquashed && forceVector.y > 0) forceVector.y *= -1;
            Quaternion torsoRot = transform.rotation * Quaternion.Euler(-90, 0, 0);
            bool headcrab = !m_fIsHeadless;
            CreateRagGib(TorsoKey, transform.position + Vector3.up * 64 * HU, torsoRot, forceVector, ShouldIgniteZombieGib(),
                a => SetGibBodygroup(a, HEADCRAB_BODYGROUP, headcrab));

            for (int i = 0; i < 4; i++)
            {
                Vector3 spot = WorldSpaceCenter() + new Vector3(Random.Range(-12f, 12f), Random.Range(-4f, 16f), Random.Range(-12f, 12f)) * HU;
                BloodSystem.SplashBlood(spot, .5f, new[] { ZombieBlood.r, ZombieBlood.g, ZombieBlood.b });
            }
            for (int i = 0; i < 4; i++)
            {
                Vector3 spot = WorldSpaceCenter() + new Vector3(Random.Range(-12f, 12f), Random.Range(-4f, 16f), Random.Range(-12f, 12f)) * HU;
                Vector3 dir = Flat(Random.insideUnitSphere).normalized;
                BloodSystem.SplashBlood(spot, 1f, new[] { ZombieBlood.r, ZombieBlood.g, ZombieBlood.b });
                GoreFX.DecalRay(spot, dir, 64 * HU, .25f, transform);
            }
            m_bRemoveSilently = true;
            currentHealth = 0;
            if (!isDead) Die();
        }

        static void SetGibBodygroup(StudioActor a, string bodypart, bool on)
        {
            if (!a || !a.Rig) return;
            foreach (var r in a.Rig.Renderers)
                if (r && r.name.StartsWith(bodypart + "/", StringComparison.OrdinalIgnoreCase)) r.enabled = on;
        }

        protected static GameObject CreateRagGib(string key, Vector3 origin, Quaternion angles, Vector3 force, bool ignite, Action<StudioActor> setup)
        {
            var host = new GameObject("zombie gib " + key);
            host.transform.SetPositionAndRotation(origin, angles);
            var actor = StudioActor.Create(host, key + "Face", key + "Anims");
            if (!actor) { Destroy(host); return null; }
            setup?.Invoke(actor);
            actor.Animator.FootIK = false;
            if (!actor.Animator.SetSequence("ragdoll", true)) Log.Chatty($"{key} has no ragdoll sequence, it'll flop from the ref pose");
            actor.Animator.Tick(0);
            var doll = actor.Ragdoll(force / 50f * HU);
            Destroy(host);
            if (!doll) return null;
            PhysNetwork.PhysNetworking.MarkLocalOnly(doll);
            Plugin.Instance?.createdObjects.Add(doll);
            if (ignite) FlameManager.IgniteEntity(doll, false);
            return doll;
        }

        protected virtual void BecomeTorso(Vector3 vecTorsoForce, Vector3 vecLegsForce, bool deadOnArrival, bool igniteBlast)
        {
            if (m_fIsTorso || isDead) return;
            bool burning = IsOnFire();
            if (!m_fIsHeadless)
            {
                Vector3 origin = transform.position + Vector3.up * 40 * HU;
                if (deadOnArrival)
                    CreateRagGib(TorsoKey, origin, transform.rotation, vecTorsoForce, burning || igniteBlast, null);
                else
                {
                    var torso = SpawnLiveTorso(origin, transform.rotation);
                    if (torso)
                    {
                        torso.startHealth = ZOMBIE_TORSO_HEALTH_FACTOR * maxHealth;
                        torso.startEnemy = m_hEnemy;
                        torso.startVelocity = vecTorsoForce * (1f / 100f) * HU + Vector3.up * .01f;
                        torso.startIgnite = burning || igniteBlast;
                    }
                }
                CreateRagGib(LegsKey, transform.position, transform.rotation, vecLegsForce, false, null);
                m_bRemoveSilently = true;
                currentHealth = 0;
                if (!isDead) Die();
            }
        }


        protected bool HeadcrabFits(Vector3 spot)
        {
            float h = 12 * HU * 1.1f;
            var cols = Physics.OverlapBox(spot + Vector3.up * h, Vector3.one * h, Quaternion.identity, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            foreach (var c in cols)
            {
                if (c.transform.IsChildOf(transform) || c.attachedRigidbody) continue;
                return false;
            }
            return true;
        }

        protected void ReleaseHeadcrab(Vector3 vecOrigin, Vector3 vecVelocity, bool fRemoveHead, bool fRagdollBody, bool fRagdollCrab)
        {
            Vector3 vecSpot = vecOrigin;
            if (!m_fIsTorso) vecSpot.y -= 16 * HU;
            float yaw = transform.eulerAngles.y;
            if (GetAttachment("headcrab", out var crabPos, out var crabRot))
            {
                vecSpot = crabPos;
                yaw = crabRot.eulerAngles.y;
            }
            if (HeadcrabFits(vecSpot))
            {
                var crab = Plugin.Instance.SpawnHeadcrab(vecSpot, Quaternion.Euler(0, yaw, 0), HeadcrabKind) as Headcrab;
                if (crab)
                {
                    if (fRagdollCrab)
                    {
                        bool ignite = ShouldIgniteZombieGib();
                        Vector3 v = vecVelocity / 50f * HU;
                        crab.StartCoroutine(KillCrabNextFrame(crab, v, ignite));
                        BloodSystem.SplashBlood(vecSpot, 1f, new[] { ZombieBlood.r, ZombieBlood.g, ZombieBlood.b });
                        for (int i = 0; i < 3; i++)
                            BloodSystem.SplashBlood(vecSpot + Random.insideUnitSphere * 8 * HU, .5f, new[] { ZombieBlood.r, ZombieBlood.g, ZombieBlood.b });
                    }
                    else crab.ReleasedFromZombie(m_hEnemy, vecVelocity * HU, yaw, ShouldIgniteZombieGib());
                }
            }
            if (fRemoveHead) RemoveHead();
            if (fRagdollBody)
            {
                currentHealth = Mathf.Min(currentHealth, 0);
                if (!isDead) Die();
            }
        }

        static IEnumerator KillCrabNextFrame(Headcrab crab, Vector3 v, bool ignite)
        {
            yield return null;
            yield return null;
            if (!crab || crab.IsDead) yield break;
            if (ignite) FlameManager.IgniteEntity(crab.gameObject, false);
            crab.KillWithVelocity(v);
        }

        protected void RemoveHead()
        {
            m_fIsHeadless = true;
            SetZombieModel();
        }


        protected IEnumerable<Transform> Candidates()
        {
            var player = GlobalGorillaTransform;
            if (player) yield return player;
            foreach (var h in RetroPlayerTargets.RemoteHeads()) if (h) yield return h;
            foreach (var npc in GNPC.TargetableNPCs)
                if (npc && npc != this && !npc.IsDeadNPC()) yield return npc.transform;
        }

        protected virtual bool Hostile(Transform t)
        {
            if (!t || t == transform || !AGrunt.IsAlive(t)) return false;
            if (SourceMapCanTarget?.Invoke(t) is bool hostile) return hostile;
            if (t == GlobalGorillaTransform) return !noTarget.GetBool();
            if (!t.TryGetComponent<GNPC>(out var npc)) return RetroPlayerTargets.IsPlayer(t);
            if (npc is BaseZombie || npc is Headcrab || npc is RetroZombie) return false;
            if (IsFriendlyAlliance(npc) || npc.IsCombine || npc is CombineSoldier || npc is Metropolice) return true;
            return npc.IsDangerous;
        }

        public override bool CanSee(Transform target) => Hostile(target) && base.CanSee(target);

        public override Transform Look()
        {
            float best = DIST_LOOK * HU;
            best *= best;
            Transform found = null;
            foreach (var t in Candidates())
            {
                if (!Hostile(t)) continue;
                Vector3 d = t.position - transform.position;
                if (d.sqrMagnitude >= best) continue;
                if (!InViewCone(AGrunt.AimPoint(t), m_flFieldOfView)) continue;
                if (!base.CanSee(t)) continue;
                best = d.sqrMagnitude;
                found = t;
            }
            return found;
        }

        protected void SetEnemy(Transform t)
        {
            if (t == m_hEnemy) return;
            m_hEnemy = t;
            if (!t) return;
            COND_NEW_ENEMY = true;
            m_flEnemyFirstSeen = m_flEnemyLastSeen = Time.time;
            m_vecEnemyLKP = t.position;
            if (Actor) Actor.Enemy = t;
        }

        void UpdateEnemy()
        {
            COND_ENEMY_DEAD = m_hEnemy && !AGrunt.IsAlive(m_hEnemy);
            if (m_hEnemy && !COND_ENEMY_DEAD && !Hostile(m_hEnemy)) { m_hEnemy = null; }
            if (COND_ENEMY_DEAD) m_hEnemy = null;

            var seen = Look();
            if (m_hEnemy && seen != m_hEnemy && base.CanSee(m_hEnemy) && InViewCone(AGrunt.AimPoint(m_hEnemy), m_flFieldOfView)) seen = m_hEnemy;
            if (seen && (!m_hEnemy || (seen != m_hEnemy && Time.time - m_flEnemyLastSeen > 1.5f))) SetEnemy(seen);

            COND_SEE_ENEMY = m_hEnemy && seen == m_hEnemy;
            COND_LOST_ENEMY = false;
            if (COND_SEE_ENEMY)
            {
                m_flEnemyLastSeen = Time.time;
                m_vecEnemyLKP = m_hEnemy.position;
            }
            else if (m_hEnemy)
            {
                if (Time.time - m_flEnemyLastSeen < FREE_KNOWLEDGE) m_vecEnemyLKP = m_hEnemy.position;
                else if (Time.time - m_flEnemyLastSeen > ENEMY_DISCARD_TIME)
                {
                    m_hEnemy = null;
                    COND_LOST_ENEMY = true;
                }
            }
            COND_ENEMY_OCCLUDED = m_hEnemy && !COND_SEE_ENEMY;
            COND_ENEMY_UNREACHABLE = m_hEnemy && Time.time < m_flUnreachableUntil;
            if (Actor) Actor.EnemyVisible = COND_SEE_ENEMY;

            if (m_hEnemy && State != NpcState.Combat) SetState(NpcState.Combat);
            else if (!m_hEnemy && State == NpcState.Combat) SetState(NpcState.Alert);
        }

        protected Vector3 EnemyCenter() => m_hEnemy ? AGrunt.AimPoint(m_hEnemy) : m_vecEnemyLKP;

        protected float EnemyDistance()
        {
            if (!m_hEnemy) return float.MaxValue;
            Vector3 d = EnemyCenter() - WorldSpaceCenter();
            float other = m_hEnemy.TryGetComponent<GActor>(out var a) ? 13 : 8;
            return Mathf.Max(0, Flat(d).magnitude / HU - HullRadius / HU - other);
        }

        void CheckAttacks()
        {
            COND_CAN_MELEE_ATTACK1 = COND_CAN_RANGE_ATTACK1 = COND_CAN_RANGE_ATTACK2 = false;
            COND_TOO_FAR_TO_ATTACK = COND_NOT_FACING_ATTACK = COND_TOO_CLOSE_TO_ATTACK = false;
            if (!m_hEnemy || !COND_SEE_ENEMY) return;
            Vector3 to = Flat(EnemyCenter() - transform.position);
            float flDot = to.sqrMagnitude > 1e-6f ? Vector3.Dot(Flat(transform.forward).normalized, to.normalized) : 1f;
            float flDist = EnemyDistance();
            Apply(MeleeAttack1Conditions(flDot, flDist), ref COND_CAN_MELEE_ATTACK1);
            Apply(RangeAttack1Conditions(flDot, flDist), ref COND_CAN_RANGE_ATTACK1);
            Apply(RangeAttack2Conditions(flDot, flDist), ref COND_CAN_RANGE_ATTACK2);
        }

        void Apply(int cond, ref bool can)
        {
            switch ((Cond)cond)
            {
                case Cond.CanAttack: can = true; break;
                case Cond.TooFar: COND_TOO_FAR_TO_ATTACK = true; break;
                case Cond.NotFacing: COND_NOT_FACING_ATTACK = true; break;
                case Cond.TooClose: COND_TOO_CLOSE_TO_ATTACK = true; break;
                case Cond.LocalMeleeObstruction: COND_ZOMBIE_LOCAL_MELEE_OBSTRUCTION = true; break;
            }
        }

        protected virtual int MeleeAttack1Conditions(float flDot, float flDist)
        {
            float range = GetClawAttackRange();
            if (flDist > range) return (int)Cond.TooFar;
            if (flDot < .7f) return (int)Cond.NotFacing;

            float r = HullRadius;
            Vector3 start = WorldSpaceCenter(), fwd = transform.forward;
            int n = Physics.BoxCastNonAlloc(start - fwd * r, new Vector3(r, r, r), fwd, airHits, transform.rotation, range * HU + r, Physics.AllLayers, QueryTriggerInteraction.Ignore);
            Collider hit = null;
            float bestDist = float.MaxValue;
            Vector3 hitPoint = default;
            for (int i = 0; i < n; i++)
            {
                var h = airHits[i];
                if (!h.collider || h.collider.transform.IsChildOf(transform) || h.distance >= bestDist) continue;
                hit = h.collider;
                bestDist = h.distance;
                hitPoint = h.point;
            }
            if (!hit) return (int)Cond.TooFar;
            var target = AGrunt.HitTarget(hit);
            if (target == m_hEnemy || hit.GetComponentInParent<GNPC>() || (hit.attachedRigidbody && hit.GetComponentInParent<PhysicObject>()))
                return (int)Cond.CanAttack;
            if (!hit.attachedRigidbody)
            {
                float lenTraceSq = Flat(hitPoint - start).sqrMagnitude;
                if (lenTraceSq < Flat(EnemyCenter() - start).sqrMagnitude) return (int)Cond.LocalMeleeObstruction;
            }
            return (int)Cond.TooFar;
        }


        protected Sched m_eSched = Sched.None;
        protected Sched m_eFailSched = Sched.None;
        IEnumerator m_pSchedule, m_pRunning;
        readonly Stack<IEnumerator> m_ScheduleStack = new Stack<IEnumerator>();
        protected bool m_bPathFailure;
        float m_flWaitFinished;

        protected bool IsCurSchedule(Sched s) => m_eSched == s;

        protected override void Think()
        {
            if (IsNetworkReplica || isDead || isBeingMindControlled || !Actor) return;
            NPCThink();
        }

        void NPCThink()
        {
            GatherConditions();
            PrescheduleThink();
            if (m_pSchedule == null || COND_TASK_FAILED || IsScheduleInterrupted())
            {
                Sched next;
                if (COND_TASK_FAILED)
                {
                    next = SelectFailSchedule(m_eSched, m_bPathFailure);
                    COND_TASK_FAILED = false;
                }
                else next = SelectSchedule();
                OnScheduleChange();
                SetSchedule(next);
                COND_LIGHT_DAMAGE = COND_HEAVY_DAMAGE = COND_PHYSICS_DAMAGE = COND_PROVOKED = false;
                COND_NEW_ENEMY = false;
            }
        }

        protected void SetSchedule(Sched s)
        {
            s = TranslateSchedule(s);
            m_eSched = s;
            m_eFailSched = Sched.None;
            m_bPathFailure = false;
            COND_TASK_FAILED = false;
            ReleaseActivity();
            m_pSchedule = BuildSchedule(s);
            m_pRunning = null;
        }

        void RunSchedule()
        {
            if (m_pSchedule == null) return;
            if (m_pRunning != m_pSchedule) { m_ScheduleStack.Clear(); m_ScheduleStack.Push(m_pSchedule); m_pRunning = m_pSchedule; }
            var owner = m_pSchedule;
            while (m_ScheduleStack.Count > 0)
            {
                var top = m_ScheduleStack.Peek();
                bool more = top.MoveNext();
                if (m_pSchedule != owner) return;
                if (!more) { m_ScheduleStack.Pop(); continue; }
                if (top.Current is IEnumerator nested) { m_ScheduleStack.Push(nested); continue; }
                return;
            }
            m_pSchedule = null;
            m_pRunning = null;
        }

        protected void TaskFail(string why, bool pathFailure = false)
        {
            Log.Chatty($"{name} task failed in {m_eSched}: {why}");
            COND_TASK_FAILED = true;
            m_bPathFailure = pathFailure;
            m_pSchedule = null;
        }

        protected void ChainSchedule(Sched s)
        {
            OnScheduleChange();
            SetSchedule(s);
        }

        protected virtual void GatherConditions()
        {
            COND_ZOMBIE_LOCAL_MELEE_OBSTRUCTION = false;
            UpdateEnemy();
            CheckAttacks();
            if (State == NpcState.Combat && !m_fIsTorso)
            {
                if (Time.time >= m_flNextSwatScan && !m_hPhysicsEnt)
                {
                    FindNearestPhysicsObject(ZOMBIE_MAX_PHYSOBJ_MASS);
                    m_flNextSwatScan = Time.time + 2;
                }
            }
            COND_ZOMBIE_CAN_SWAT_ATTACK = m_hPhysicsEnt && Time.time >= m_flNextSwat && COND_SEE_ENEMY && !COND_ZOMBIE_RELEASECRAB;
        }

        protected virtual void PrescheduleThink()
        {
            if (m_flBurnDamageResetTime > 0 && Time.time >= m_flBurnDamageResetTime) m_flBurnDamage = 0;
            if (ShouldPlayIdleSound() && (State == NpcState.Idle || State == NpcState.Alert) && Random.Range(0, 100) == 0 && !SuppressSourceIdleVoice)
                IdleSound();
            bool fire = IsOnFire();
            if (m_bWasOnFire && !fire) Extinguish();
            m_bWasOnFire = fire;
        }

        protected virtual void OnScheduleChange()
        {
            if (COND_LIGHT_DAMAGE || COND_HEAVY_DAMAGE) m_flNextFlinch = Time.time + ZOMBIE_FLINCH_DELAY;
        }

        protected virtual Sched SelectSchedule()
        {
            if (COND_ZOMBIE_RELEASECRAB) return Sched.ZombieReleaseCrab;
            switch (State)
            {
                case NpcState.Combat:
                    if (COND_NEW_ENEMY && m_hEnemy)
                    {
                        float flDist = (transform.position - m_hEnemy.position).magnitude / HU;
                        if (flDist >= zombie_ambushdist.GetFloat() && MustCloseToAttack()) return Sched.ZombieMoveToAmbush;
                    }
                    if (COND_LOST_ENEMY || (COND_ENEMY_UNREACHABLE && MustCloseToAttack())) return Sched.ZombieWanderMedium;
                    if (COND_ZOMBIE_CAN_SWAT_ATTACK) return Sched.ZombieSwatItem;
                    break;
                case NpcState.Alert:
                    if (COND_LOST_ENEMY || COND_ENEMY_DEAD || (COND_ENEMY_UNREACHABLE && MustCloseToAttack()))
                    {
                        COND_LOST_ENEMY = false;
                        m_flUnreachableUntil = 0;
                        return Sched.ZombieWanderMedium;
                    }
                    break;
            }
            return BaseSelectSchedule();
        }

        protected Sched BaseSelectSchedule()
        {
            if (m_bAirborne) return Sched.FallToGround;
            switch (State)
            {
                case NpcState.Combat: return SelectCombatSchedule();
                case NpcState.Alert:
                    if (Time.time - m_flEnemyLastSeen < 5) return Sched.AlertFace;
                    return COND_PROVOKED ? Sched.AlertFace : Sched.AlertStand;
                default: return Sched.IdleStand;
            }
        }

        protected virtual Sched SelectCombatSchedule()
        {
            if (COND_NEW_ENEMY && Time.time - m_flEnemyFirstSeen < 2) return Sched.WakeAngry;
            if (COND_ENEMY_DEAD)
            {
                m_hEnemy = null;
                SetState(NpcState.Alert);
                return SelectSchedule();
            }
            if (!COND_SEE_ENEMY)
            {
                if (!COND_ENEMY_OCCLUDED) return Sched.CombatFace;
                if (HasInnateRange()) return Sched.EstablishLineOfFire;
                return Sched.ChaseEnemy;
            }
            if (COND_TOO_CLOSE_TO_ATTACK) return Sched.BackAwayFromEnemy;
            if (COND_CAN_RANGE_ATTACK1) return Sched.RangeAttack1;
            if (COND_CAN_RANGE_ATTACK2) return Sched.RangeAttack2;
            if (COND_CAN_MELEE_ATTACK1) return Sched.MeleeAttack1;
            if (COND_NOT_FACING_ATTACK) return Sched.CombatFace;
            if (COND_TOO_FAR_TO_ATTACK && HasInnateRange()) return Sched.MoveToWeaponRange;
            return Sched.ChaseEnemy;
        }

        protected virtual bool HasInnateRange() => false;

        protected virtual Sched SelectFailSchedule(Sched failedSchedule, bool pathFailure)
        {
            if (failedSchedule == Sched.ZombieWanderMedium) return Sched.ZombieWanderFail;
            return m_eFailSched != Sched.None ? m_eFailSched : Sched.Fail;
        }

        protected virtual Sched TranslateSchedule(Sched s)
        {
            switch (s)
            {
                case Sched.ChaseEnemy:
                    if (COND_ZOMBIE_LOCAL_MELEE_OBSTRUCTION && !COND_TASK_FAILED && IsCurSchedule(Sched.ZombieChaseEnemy)) return Sched.ZombieWanderAngrily;
                    return Sched.ZombieChaseEnemy;
                case Sched.ZombieSwatItem:
                    return DistToPhysicsEnt() > ZOMBIE_PHYSOBJ_SWATDIST ? Sched.ZombieMoveSwatItem : Sched.ZombieSwatItem;
                case Sched.MeleeAttack1: return Sched.ZombieMeleeAttack1;
                case Sched.MoveToWeaponRange: return Sched.ZombieChaseEnemy;
                case Sched.EstablishLineOfFire: return Sched.ZombieChaseEnemy;
                case Sched.BackAwayFromEnemy: return Sched.CombatFace;
            }
            return s;
        }

        protected virtual bool IsScheduleInterrupted()
        {
            bool dmg = COND_LIGHT_DAMAGE || COND_HEAVY_DAMAGE;
            if (Activity == "ACT_MELEE_ATTACK1" || m_flNextFlinch >= Time.time) dmg = false;
            if (COND_ZOMBIE_RELEASECRAB && m_eSched != Sched.ZombieReleaseCrab) return true;
            switch (m_eSched)
            {
                case Sched.ZombieMoveSwatItem:
                case Sched.ZombieSwatItem:
                case Sched.ZombieAttackItem:
                    return COND_ENEMY_DEAD || COND_NEW_ENEMY;
                case Sched.ZombieChaseEnemy:
                    return COND_NEW_ENEMY || COND_ENEMY_DEAD || COND_ENEMY_UNREACHABLE || COND_CAN_RANGE_ATTACK1 || COND_CAN_MELEE_ATTACK1 ||
                           COND_CAN_RANGE_ATTACK2 || COND_TOO_CLOSE_TO_ATTACK || COND_ZOMBIE_CAN_SWAT_ATTACK || ChaseExtraInterrupt(dmg);
                case Sched.ZombieMoveToAmbush: return COND_NEW_ENEMY;
                case Sched.ZombieWaitAmbush: return COND_NEW_ENEMY || COND_SEE_ENEMY;
                case Sched.ZombieWanderMedium: return COND_NEW_ENEMY || COND_SEE_ENEMY || dmg;
                case Sched.ZombieWanderStandoff:
                case Sched.ZombieWanderFail:
                    return COND_NEW_ENEMY || dmg || COND_ENEMY_DEAD || COND_CAN_RANGE_ATTACK1 || COND_CAN_MELEE_ATTACK1 || COND_CAN_RANGE_ATTACK2;
                case Sched.ZombieMeleeAttack1: return dmg;
                case Sched.IdleStand:
                case Sched.AlertStand:
                case Sched.AlertFace:
                    return COND_NEW_ENEMY || COND_SEE_ENEMY || dmg || COND_PROVOKED || COND_CAN_MELEE_ATTACK1 || COND_CAN_RANGE_ATTACK1;
                case Sched.CombatFace:
                    return COND_CAN_RANGE_ATTACK1 || COND_CAN_RANGE_ATTACK2 || COND_CAN_MELEE_ATTACK1 || COND_ENEMY_DEAD || COND_NEW_ENEMY || dmg;
                case Sched.ChaseEnemyFailed:
                    return COND_CAN_RANGE_ATTACK1 || COND_CAN_MELEE_ATTACK1 || COND_NEW_ENEMY || COND_ENEMY_DEAD;
            }
            return ExtraInterrupt(dmg);
        }

        protected virtual bool ChaseExtraInterrupt(bool dmg) => false;
        protected virtual bool ExtraInterrupt(bool dmg) => false;

        protected virtual IEnumerator BuildSchedule(Sched s)
        {
            switch (s)
            {
                case Sched.IdleStand: return SchedIdleStand();
                case Sched.AlertStand: return SchedIdleStand();
                case Sched.AlertFace: return SchedAlertFace();
                case Sched.WakeAngry: return SchedWakeAngry();
                case Sched.CombatFace: return SchedCombatFace();
                case Sched.ChaseEnemyFailed: return SchedChaseEnemyFailed();
                case Sched.FallToGround: return SchedFallToGround();
                case Sched.TakeCoverFromEnemy: return SchedTakeCoverFromEnemy();
                case Sched.Fail: return SchedFail();
                case Sched.ZombieMoveSwatItem: return SchedMoveSwatItem();
                case Sched.ZombieSwatItem: return SchedSwatItem();
                case Sched.ZombieAttackItem: return SchedAttackItem();
                case Sched.ZombieChaseEnemy: return SchedChaseEnemy();
                case Sched.ZombieReleaseCrab: return SchedReleaseCrab();
                case Sched.ZombieMoveToAmbush: return SchedMoveToAmbush();
                case Sched.ZombieWaitAmbush: return SchedWaitAmbush();
                case Sched.ZombieWanderMedium: return SchedWander(true, true);
                case Sched.ZombieWanderStandoff: return SchedWander(false, true);
                case Sched.ZombieWanderFail: return SchedWanderFail();
                case Sched.ZombieMeleeAttack1: return SchedMeleeAttack1();
                case Sched.ZombiePostMeleeWait: return TaskWaitPostMelee();
            }
            Log.Chatty($"{name} has no schedule {s}, standing around instead");
            return SchedIdleStand();
        }


        IEnumerator SchedMoveSwatItem()
        {
            m_flNextSwat = Time.time + 3;
            m_eFailSched = Sched.ChaseEnemy;
            if (!m_hPhysicsEnt) { TaskFail("Physics ent NULL"); yield break; }
            if (!MoveTo(m_hPhysicsEnt.worldCenterOfMass, TranslateActivity("ACT_WALK"), 30 * HU)) { if (DistToPhysicsEnt() > ZOMBIE_PHYSOBJ_SWATDIST) { TaskFail("no route to swat item", true); yield break; } }
            yield return TaskWaitForMovement(null);
            yield return TaskFaceEnemy();
            yield return TaskSwatItem();
        }

        IEnumerator SchedSwatItem()
        {
            m_flNextSwat = Time.time + 3;
            m_eFailSched = Sched.ChaseEnemy;
            yield return TaskFaceEnemy();
            yield return TaskSwatItem();
        }

        IEnumerator SchedAttackItem()
        {
            yield return TaskFaceEnemy();
            yield return TaskMeleeAttack1();
        }

        IEnumerator SchedChaseEnemy()
        {
            m_eFailSched = Sched.ChaseEnemyFailed;
            yield return TaskChaseEnemy(24, "ACT_RUN");
            yield return TaskFaceEnemy();
        }

        IEnumerator SchedReleaseCrab()
        {
            yield return TaskPlayActivity("ACT_ZOM_RELEASECRAB", true);
            Vector3 vecVelocity = transform.forward * 30;
            vecVelocity.y += 100;
            ReleaseHeadcrab(EyePosition(), vecVelocity, true, true, false);
            if (!isDead) { currentHealth = 0; Die(); }
        }

        IEnumerator SchedMoveToAmbush()
        {
            yield return TaskWait(1);
            if (!FindCoverFromEnemy(out var cover)) { TaskFail("no ambush spot"); yield break; }
            MoveTo(cover, TranslateActivity("ACT_WALK"), 16 * HU);
            yield return TaskWaitForMovement(null);
            StopMoving();
            idealYaw = transform.eulerAngles.y + 180;
            yield return TaskFaceIdeal();
            ChainSchedule(Sched.ZombieWaitAmbush);
        }

        IEnumerator SchedWaitAmbush()
        {
            while (true)
            {
                FaceTowards(EnemyCenter());
                yield return null;
            }
        }

        IEnumerator SchedWander(bool repeat, bool waitPvs)
        {
            StopMoving();
            if (!TaskWander(48, 384)) { TaskFail("nowhere to wander"); yield break; }
            yield return TaskWaitForMovement(null);
            StopMoving();
            if (repeat) ChainSchedule(Sched.ZombieWanderMedium);
        }

        IEnumerator SchedWanderFail()
        {
            StopMoving();
            yield return TaskWait(1);
            ChainSchedule(Sched.ZombieWanderMedium);
        }

        IEnumerator SchedMeleeAttack1()
        {
            StopMoving();
            yield return TaskFaceEnemy();
            yield return TaskMeleeAttack1();
            ChainSchedule(Sched.ZombiePostMeleeWait);
        }

        IEnumerator TaskWaitPostMelee()
        {
            yield break;
        }


        IEnumerator SchedIdleStand()
        {
            StopMoving();
            SetActivity(IdleActivity);
            yield return TaskWait(Random.Range(5f, 8f));
        }

        IEnumerator SchedAlertFace()
        {
            StopMoving();
            Vector3 look = m_hEnemy ? m_vecEnemyLKP : m_vecDamageDir;
            if (look != Vector3.zero)
            {
                FaceTowards(look);
                yield return TaskFaceIdeal();
            }
            yield return TaskWait(Random.Range(1f, 2f));
        }

        IEnumerator SchedWakeAngry()
        {
            StopMoving();
            SetActivity(IdleActivity);
            AlertSound();
            yield return TaskFaceEnemy();
        }

        IEnumerator SchedCombatFace()
        {
            StopMoving();
            yield return TaskFaceEnemy();
            yield return TaskWait(Random.Range(.5f, 1f));
        }

        IEnumerator SchedChaseEnemyFailed()
        {
            StopMoving();
            yield return TaskWait(.2f);
            if (FindCoverFromEnemy(out var cover) && MoveTo(cover, TranslateActivity("ACT_RUN"), 16 * HU))
                yield return TaskWaitForMovement(null);
            yield return TaskFaceEnemy();
            yield return TaskWait(1);
        }

        IEnumerator SchedTakeCoverFromEnemy()
        {
            m_eFailSched = Sched.ChaseEnemyFailed;
            StopMoving();
            if (!FindCoverFromEnemy(out var cover)) { TaskFail("no cover"); yield break; }
            MoveTo(cover, TranslateActivity("ACT_RUN"), 16 * HU);
            yield return TaskWaitForMovement(null);
            yield return TaskFaceEnemy();
            yield return TaskWait(1);
        }

        IEnumerator SchedFallToGround()
        {
            while (m_bAirborne) yield return null;
        }

        IEnumerator SchedFail()
        {
            StopMoving();
            SetActivity(IdleActivity);
            yield return TaskWait(1);
        }


        protected IEnumerator TaskWait(float t)
        {
            m_flWaitFinished = Time.time + t;
            while (Time.time < m_flWaitFinished) yield return null;
        }

        protected IEnumerator TaskFaceEnemy()
        {
            float give = Time.time + 2;
            while (Time.time < give)
            {
                Vector3 target = m_hEnemy ? m_vecEnemyLKP : transform.position + transform.forward;
                FaceTowards(target);
                Vector3 d = Flat(target - transform.position);
                if (d.sqrMagnitude < 1e-4f) yield break;
                float delta = Mathf.Abs(Mathf.DeltaAngle(transform.eulerAngles.y, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg));
                if (delta < 5) yield break;
                yield return null;
            }
        }

        protected IEnumerator TaskFaceIdeal()
        {
            float target = idealYaw;
            float give = Time.time + 2;
            while (Time.time < give && Mathf.Abs(Mathf.DeltaAngle(transform.eulerAngles.y, target)) > 5)
            {
                idealYaw = target;
                hasIdealYaw = true;
                yield return null;
            }
        }

        protected IEnumerator TaskPlayActivity(string act, bool faceEnemy)
        {
            string a = TranslateActivity(act);
            if (!HasActivity(a)) yield break;
            PlayActivityOnce(a);
            yield return null;
            while (PlayingOnce)
            {
                if (faceEnemy && m_hEnemy) FaceTowards(m_vecEnemyLKP);
                yield return null;
            }
        }

        protected IEnumerator TaskMeleeAttack1()
        {
            string a = TranslateActivity("ACT_MELEE_ATTACK1");
            PlayActivityOnce(a);
            yield return null;
            while (PlayingOnce && !(Anim && Anim.SequenceLooped))
            {
                if (m_hEnemy) FaceTowards(m_vecEnemyLKP);
                yield return null;
            }
        }

        IEnumerator TaskSwatItem()
        {
            if (!m_hPhysicsEnt) { TaskFail("Physics ent NULL"); yield break; }
            if (DistToPhysicsEnt() > ZOMBIE_PHYSOBJ_SWATDIST) { TaskFail("Physics swat item has moved"); yield break; }
            string act = GetSwatActivity();
            if (!HasActivity(act)) { TaskFail("no swat animation"); yield break; }
            PlayActivityOnce(act);
            yield return null;
            while (PlayingOnce) yield return null;
        }

        protected IEnumerator TaskChaseEnemy(float toleranceHU, string moveAct)
        {
            if (!m_hEnemy) { TaskFail("no enemy"); yield break; }
            string act = TranslateActivity(moveAct);
            if (!MoveTo(m_hEnemy.position, act, toleranceHU * HU))
            {
                if (Flat(m_hEnemy.position - transform.position).magnitude <= toleranceHU * HU + HullRadius) yield break;
                m_flUnreachableUntil = Time.time + AI_UNREACHABLE_TIME;
                TaskFail("no route to enemy", true);
                yield break;
            }
            float repath = Time.time + .4f;
            float stuckCheck = Time.time + 1.5f;
            Vector3 lastPos = transform.position;
            while (true)
            {
                if (!m_hEnemy) yield break;
                if (Arrived || !moving) yield break;
                if (Time.time >= repath)
                {
                    repath = Time.time + .4f;
                    if (!MoveTo(m_vecEnemyLKP, TranslateActivity(moveAct), toleranceHU * HU) &&
                        Flat(m_vecEnemyLKP - transform.position).magnitude > toleranceHU * HU + HullRadius)
                    {
                        m_flUnreachableUntil = Time.time + AI_UNREACHABLE_TIME;
                        TaskFail("lost the route to the enemy", true);
                        yield break;
                    }
                }
                if (Time.time >= stuckCheck)
                {
                    if ((transform.position - lastPos).sqrMagnitude < .01f && !PlayingOnce) { TaskFail("stuck chasing", true); yield break; }
                    lastPos = transform.position;
                    stuckCheck = Time.time + 1.5f;
                }
                OverrideMoveFacing();
                RunMovementTask();
                yield return null;
            }
        }

        protected virtual void RunMovementTask() { }

        protected void SetMovementActivity(string act)
        {
            if (HasActivity(act)) MovementActivity = act;
        }

        protected IEnumerator TaskWaitForMovement(Func<bool> stop)
        {
            float give = Time.time + 20;
            while (moving && !Arrived && Time.time < give)
            {
                if (stop != null && stop()) yield break;
                OverrideMoveFacing();
                RunMovementTask();
                yield return null;
            }
        }

        protected bool TaskWander(float minHU, float maxHU)
        {
            for (int i = 0; i < 8; i++)
            {
                Vector2 dir = Random.insideUnitCircle.normalized;
                float d = Random.Range(minHU, maxHU) * HU;
                Vector3 p = transform.position + new Vector3(dir.x, 0, dir.y) * d;
                if (MoveTo(p, TranslateActivity("ACT_WALK"), 16 * HU)) return true;
            }
            return false;
        }

        protected bool FindCoverFromEnemy(out Vector3 cover)
        {
            cover = default;
            Vector3 from = m_hEnemy ? EyeOf(m_hEnemy) : m_vecEnemyLKP + Vector3.up * 64 * HU;
            for (int i = 0; i < 12; i++)
            {
                Vector2 dir = Random.insideUnitCircle.normalized;
                Vector3 p = transform.position + new Vector3(dir.x, 0, dir.y) * Random.Range(96f, 512f) * HU;
                if (!TryPath(p, out var goal)) continue;
                if (!Physics.Linecast(from, goal + Vector3.up * HullHeight * .75f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                cover = goal;
                return true;
            }
            return false;
        }


        #region possession

        float nextPossessedThink, nextPossessedScream;

        protected internal override float PossessedAttackInterval => .1f;
        protected internal override bool PossessedMoveExternally => m_bAirborne;

        protected internal override void OnPossessed()
        {
            DropSchedule();
            base.OnPossessed();
            SetState(NpcState.Alert);
        }

        protected internal override void OnPossessionEnded()
        {
            DropSchedule();
            base.OnPossessionEnded();
            // let go mid leap and the agent would yank it back to where it jumped from.
            if (agent) agent.updatePosition = !m_bAirborne;
        }

        void DropSchedule()
        {
            m_pSchedule = m_pRunning = null;
            m_ScheduleStack.Clear();
            m_eSched = Sched.None;
            COND_TASK_FAILED = false;
            m_hEnemy = null;
            m_hPhysicsEnt = null;
            ReleaseActivity();
        }

        // moans, burning and idle noises still have to happen with nobody thinking.
        protected override void PossessedTick(float now)
        {
            if (now < nextPossessedThink) return;
            nextPossessedThink = now + .1f;
            PrescheduleThink();
        }

        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            if (PlayingOnce || m_bAirborne) return false;
            if (!reload) return PossessedClaw();
            if (Time.time < nextPossessedScream) return false;
            nextPossessedScream = Time.time + 2f;
            AlertSound();
            return true;
        }

        protected virtual bool PossessedClaw() => PlayActivityOnce(TranslateActivity("ACT_MELEE_ATTACK1"));

        protected internal override bool UsePossessedSecondary(Vector3 aim)
        {
            if (PlayingOnce || m_bAirborne) return true;
            if (!CanSwatPhysicsObjects() || !FindPossessedSwat()) return PossessedClaw();
            string act = GetSwatActivity();
            if (HasActivity(act) && PlayActivityOnce(act)) return true;
            m_hPhysicsEnt = null;
            return PossessedClaw();
        }

        // same rules as FindNearestPhysicsObject minus the bits about an enemy.
        bool FindPossessedSwat()
        {
            m_hPhysicsEnt = null;
            if (m_fIsTorso) return false;
            float nearest = ZOMBIE_PHYSOBJ_SWATDIST;
            foreach (var c in Physics.OverlapSphere(WorldSpaceCenter(), ZOMBIE_PHYSOBJ_SWATDIST * HU + .5f, Physics.AllLayers, QueryTriggerInteraction.Ignore))
            {
                var body = c.attachedRigidbody;
                if (!body || body.isKinematic || body.mass > ZOMBIE_MAX_PHYSOBJ_MASS || body.GetComponentInParent<GNPC>() ||
                    body.GetComponentInParent<GPhys.Types.Objects.Ragdoll>() || body.GetComponentInParent<VRRig>()) continue;
                if (GTPlayer.Instance != null && body.transform.IsChildOf(GTPlayer.Instance.transform)) continue;
                Vector3 to = body.worldCenterOfMass - transform.position;
                float distance = Flat(to).magnitude / HU;
                if (distance >= nearest || Vector3.Dot(Flat(transform.forward).normalized, Flat(to).normalized) < .5f ||
                    body.worldCenterOfMass.y > EyePosition().y || !ClearLine(EyePosition(), body.worldCenterOfMass, body.transform)) continue;
                nearest = distance;
                m_hPhysicsEnt = body;
            }
            return m_hPhysicsEnt;
        }

        #endregion possession

        protected override void Update()
        {
            if (!IsNetworkReplica && !isDead && Actor)
            {
                if (m_bAirborne) PhysicsAirborne(Time.deltaTime);
                if (!isBeingMindControlled && canThink) RunSchedule();
                yawSpeed = MaxYawSpeed() * 10;
            }
            TickSoundPatches();
            base.Update();
        }


        protected bool IsOnGround => !m_bAirborne;
        protected override bool OffGround => m_bAirborne;

        protected void LaunchAirborne(Vector3 velocity)
        {
            StopMoving();
            m_bAirborne = true;
            m_flAirStart = Time.time;
            m_vecAirVelocity = velocity;
            if (agent) agent.updatePosition = false;
            transform.position += Vector3.up * HU;
        }

        void PhysicsAirborne(float dt)
        {
            m_vecAirVelocity.y -= SV_GRAVITY * HU * dt;
            Vector3 delta = m_vecAirVelocity * dt;
            float dist = delta.magnitude;
            if (dist < 1e-6f) return;
            Vector3 dir = delta / dist;
            float r = HullRadius * .9f;
            Vector3 center = transform.position + Vector3.up * Mathf.Max(r, HullHeight * .5f);
            int n = Physics.SphereCastNonAlloc(center, r, dir, airHits, dist + .01f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            RaycastHit best = default;
            float bestDist = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var h = airHits[i];
                if (!h.collider || h.collider.transform.IsChildOf(transform) || h.distance >= bestDist) continue;
                if (h.distance <= 0 && h.point == Vector3.zero) continue;
                best = h;
                bestDist = h.distance;
            }
            OnAirborneProbe();
            if (!best.collider)
            {
                transform.position += delta;
                if (m_vecAirVelocity.y <= 0 && Physics.Raycast(transform.position + Vector3.up * .2f, Vector3.down, out var floor, .25f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                    && !floor.collider.transform.IsChildOf(transform) && floor.normal.y > .7f)
                    Land(floor.point);
                else if (Time.time - m_flAirStart > 6) Land(transform.position);
                return;
            }
            transform.position += dir * Mathf.Max(0, bestDist - .01f);
            OnAirborneTouch(best.collider);
            if (!m_bAirborne) return;
            if (best.normal.y > .7f && m_vecAirVelocity.y <= 0)
            {
                Land(transform.position);
                return;
            }
            m_vecAirVelocity -= best.normal * Vector3.Dot(m_vecAirVelocity, best.normal);
        }

        protected void Land(Vector3 at)
        {
            m_bAirborne = false;
            m_vecAirVelocity = Vector3.zero;
            if (agent)
            {
                agent.updatePosition = true;
                if (!agent.isActiveAndEnabled) transform.position = at;
                else if (NavMesh.SamplePosition(at, out var hit, 2f, Filter)) { agent.Warp(hit.position); transform.position = hit.position; }
                else agent.Warp(at);
            }
            OnLanded();
        }

        protected virtual void OnAirborneProbe() { }
        protected virtual void OnAirborneTouch(Collider other) { }
        protected virtual void OnLanded() { }


        protected override void OnStateChange(NpcState old, NpcState state)
        {
            base.OnStateChange(old, state);
            if (state == NpcState.Combat) s_iAngryZombies++;
            else if (old == NpcState.Combat) s_iAngryZombies = Mathf.Max(0, s_iAngryZombies - 1);
            ZombieStateChange(old, state);
        }

        protected virtual void ZombieStateChange(NpcState old, NpcState state) { }

        protected override void OnDie()
        {
            if (m_bRemoveSilently)
            {
                StopLoopingSounds();
                SetState(NpcState.Dead);
                if (hull) hull.enabled = false;
                if (agent) agent.enabled = false;
                if (Actor && Actor.Rig) foreach (var r in Actor.Rig.Renderers) if (r) r.enabled = false;
                Destroy(gameObject, .05f);
                return;
            }
            ZombieKilled();
            DeathSound();
            StopLoopingSounds();
            SetState(NpcState.Dead);
            var body = BecomeRagdoll();
            if (body && IsOnFire()) FlameManager.IgniteEntity(body, false);
            Destroy(gameObject, .05f);
        }

        protected virtual void ZombieKilled() { }

        public override string GetCurrentState() => $"{State} {m_eSched} {Activity}";
    }
}
