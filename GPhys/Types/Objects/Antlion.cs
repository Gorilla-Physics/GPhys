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
using System.Linq;
using UnityEngine;
using UnityEngine.AI;
using static GPhys.Types.GTHealth;
using Random = UnityEngine.Random;

namespace GPhys.Types.Objects
{
    public class Antlion : GNPC
    {
        const float HU = HL2Props.HU;
        const float SV_GRAVITY = 600f;

        public class AntlionSkin : INPCSkin
        {
            public string Name { get; }
            private Material material;
            public AntlionSkin(string name, Material material)
            {
                Name = name;
                this.material = material;
            }

            public void ApplyTo(GameObject npc) => npc.transform.GetChild(0).GetChild(1).GetComponent<SkinnedMeshRenderer>().material = material;

            [ExtremelyDeprecated]
            public void RemoveFrom(GameObject npc) => throw new NotImplementedException("This skin does not support removal. It is meant to be a permanent replacement for the original materials.");
        }

        public class LionSpit : TempEntity
        {
            public static GConsole.ConVar sk_antlion_worker_spit_grenade_dmg = new GConsole.ConVar("sk_antlion_worker_spit_grenade_dmg", "20", "Total damage done by an individual antlion worker loogie.");
            public static GConsole.ConVar sk_antlion_worker_spit_grenade_radius = new GConsole.ConVar("sk_antlion_worker_spit_grenade_radius", "40", "Radius of effect for an antlion worker spit grenade.");
            public static GConsole.ConVar sk_antlion_worker_spit_grenade_poison_ratio = new GConsole.ConVar("sk_antlion_worker_spit_grenade_poison_ratio", "0.3", "Percentage of an antlion worker's spit damage done as poison (which regenerates)");
            const float SPIT_GRAVITY = 600f;

            public Rigidbody body;
            public ParticleSystem loop;
            public ParticleSystem hit;
            public Vector3 velocity;
            public Vector3 targetPosition;
            public GNPC thrower;
            internal float gravity = SPIT_GRAVITY;
            internal string attacker = "Antlion";
            float m_flDamage;
            bool m_bPlaySound = true;
            bool m_bDetonated;
            float m_flDieTime;
            AudioSource m_pHissSound;

            public static LionSpit SpawnSpit(int type, Vector3 position, Vector3 velocity, bool useAddVelocity = false, Vector3 targetPosition = default) =>
                SpawnSpit(type, position, velocity, null, useAddVelocity, targetPosition);

            public static LionSpit SpawnSpit(int type, Vector3 position, Vector3 velocity, GNPC thrower, bool useAddVelocity = false, Vector3 targetPosition = default)
            {
                var prefab = PrecacheAsset<GameObject>("AcidSpit_P");
                if (!prefab) { Log.Warn("antlion spit prefab went missing, no loogie for you"); return null; }
                GameObject preCache = Instantiate(prefab, position, Quaternion.identity);
                LionSpit spit = preCache.AddComponent<LionSpit>();
                spit.thrower = thrower;
                spit.SetSpitSize(type);
                spit.hit = preCache.transform.FindBone("boom")?.GetComponent<ParticleSystem>();
                spit.body = preCache.GetComponent<Rigidbody>();
                var mine = preCache.GetComponentsInChildren<Collider>();
                foreach (var other in ActiveTempEntities)
                    if (other is LionSpit s && s)
                        foreach (var a in mine) foreach (var b in s.GetComponentsInChildren<Collider>()) Physics.IgnoreCollision(a, b);
                if (thrower)
                    foreach (var a in mine) foreach (var b in thrower.GetComponentsInChildren<Collider>()) Physics.IgnoreCollision(a, b);
                if (spit.body)
                {
                    spit.body.useGravity = false;
                    if (!useAddVelocity) spit.body.linearVelocity = velocity;
                    else spit.body.AddForce(velocity, ForceMode.VelocityChange);
                    spit.body.angularVelocity = new Vector3(RandomFloat(-250, -500), RandomFloat(-250, -500), RandomFloat(-250, -500)) * Mathf.Deg2Rad;
                }
                spit.velocity = velocity;
                spit.targetPosition = targetPosition;
                ActiveTempEntities.Add(spit);
                spit.Spawn();
                return spit;
            }

            void SetSpitSize(int nSize)
            {
                m_flDamage = sk_antlion_worker_spit_grenade_dmg.GetFloat();
                string keep, loopName;
                switch (nSize)
                {
                    case 3: m_bPlaySound = true; keep = "spitball_large"; loopName = "big"; break;
                    case 2: m_bPlaySound = true; m_flDamage *= 0.5f; keep = "spitball_medium"; loopName = "medium"; break;
                    default: m_bPlaySound = false; m_flDamage *= 0.25f; keep = "spitball_small"; loopName = "small"; break;
                }
                foreach (var n in new[] { "spitball_small", "spitball_medium", "spitball_large" })
                {
                    var t = transform.FindBone(n);
                    if (t) t.gameObject.SetActive(n == keep);
                }
                loop = transform.FindBone(loopName)?.GetComponent<ParticleSystem>();
            }

            public override void Start()
            {
                if (!ActiveTempEntities.Contains(this)) ActiveTempEntities.Add(this);
            }

            public override void Spawn()
            {
                m_flDieTime = Time.time + 10f;
                if (loop) loop.Play();
                InitHissSound();
                base.Spawn();
            }

            void InitHissSound()
            {
                m_pHissSound = GetComponent<AudioSource>();
                if (!m_pHissSound) return;
                if (!m_bPlaySound) { m_pHissSound.Stop(); return; }
                m_pHissSound.clip = GSounds.Get("antlion_poisonball" + Random.Range(1, 3));
                m_pHissSound.loop = true;
                m_pHissSound.pitch = Random.Range(95, 106) / 100f;
                m_pHissSound.dopplerLevel = 1f;
                m_pHissSound.maxDistance = CombineTurrets.SoundLevelRadius(90) * HU;
                if (m_pHissSound.clip) m_pHissSound.Play();
            }

            void FixedUpdate()
            {
                if (m_bDetonated) return;
                if (body) body.linearVelocity += Vector3.down * gravity * HU * Time.fixedDeltaTime;
                if (Time.time > m_flDieTime) { Detonate(); return; }

                var player = GlobalGorillaTransform;
                if (player && (player.position - transform.position).sqrMagnitude < (14 * HU + .25f) * (14 * HU + .25f))
                    GrenadeSpitTouch(null, player, transform.position, Vector3.up);
            }

            public override void Expire()
            {
                Detonate();
            }

            public void OnCollisionEnter(Collision collision)
            {
                if (m_bDetonated) return;
                var c = collision.collider;
                if (!c || c.GetComponentInParent<LionSpit>()) return;
                if (c.GetComponentInParent<Antlion>() is Antlion a && a == thrower) return;
                var contact = collision.contactCount > 0 ? collision.GetContact(0) : default;
                Vector3 n = collision.contactCount > 0 ? contact.normal : -velocity.normalized;
                Vector3 p = collision.contactCount > 0 ? contact.point : transform.position;
                GrenadeSpitTouch(c, c.transform, p, n);
            }

            void GrenadeSpitTouch(Collider other, Transform pOther, Vector3 point, Vector3 normal)
            {
                if (m_bDetonated) return;
                float poisonratio = sk_antlion_worker_spit_grenade_poison_ratio.GetFloat();
                float acid = m_flDamage * (1.0f - poisonratio), poison = m_flDamage * poisonratio;

                bool isPlayer = pOther == GlobalGorillaTransform || other && PhysGun.IsPlayerCollider(other);
                var npc = pOther ? pOther.GetComponentInParent<GNPC>() : null;
                if (isPlayer)
                {
                    if (GTHealth.Instance)
                    {
                        GTHealth.Instance.Damage(acid, DamageType.Acid, attacker);
                        GTHealth.Instance.Damage(poison, DamageType.Poison, attacker);
                    }
                }
                else if (pOther && !RetroPlayerTargets.DamageRemote(pOther, m_flDamage, attacker, thrower, DamageType.Acid) && npc && !npc.IsDead)
                {
                    npc.TakeDamage(acid, DamageType.Acid, point, normal, attacker);
                    npc.TakeDamage(poison, DamageType.Poison, point, normal, attacker);
                }

                if (!isPlayer && Physics.Raycast(point + normal * 4 * HU, -normal, out var tr, 12 * HU, ~0, QueryTriggerInteraction.Ignore))
                    DecalSystem.ProjectBlood(tr, new Color(.55f, .6f, .1f, .8f), .35f);

                Antlion.InsertSound(SoundType.Danger, transform.position, sk_antlion_worker_spit_grenade_radius.GetFloat() * 2.0f, 0.5f, thrower);
                Detonate();
            }

            void Detonate()
            {
                if (m_bDetonated) return;
                m_bDetonated = true;
                if (m_pHissSound) m_pHissSound.Stop();
                if (loop) { loop.transform.parent = null; loop.Stop(); Destroy(loop.gameObject, 5f); }
                if (hit) { hit.transform.parent = null; hit.Play(); Destroy(hit.gameObject, 5f); }
                Usings.EmitSound(transform.position, "antlion_shoot" + Random.Range(1, 4), .8f, Random.Range(145, 176) / 100f);
                ActiveTempEntities.Remove(this);
                Destroy(gameObject, 0.001f);
            }
        }

        public override string NpcClass => "Xen-AntlionSpecies";
        internal static List<Antlion> allAntlions = new List<Antlion>();

        public static GConsole.ConVar sk_antlion_health = new GConsole.ConVar("sk_antlion_health", "30", "Antlion health.");
        public static GConsole.ConVar sk_antlion_swipe_damage = new GConsole.ConVar("sk_antlion_swipe_damage", "5", "Antlion claw swipe damage.");
        public static GConsole.ConVar sk_antlion_jump_damage = new GConsole.ConVar("sk_antlion_jump_damage", "5", "Antlion jump damage (unused in HL2 too).");
        public static GConsole.ConVar sk_antlion_air_attack_dmg = new GConsole.ConVar("sk_antlion_air_attack_dmg", "10", "Damage when a gliding antlion bumps into its enemy.");
        public static GConsole.ConVar sk_antlion_worker_health = new GConsole.ConVar("sk_antlion_worker_health", "60", "Antlion worker health.");
        public static GConsole.ConVar sk_antlion_worker_spit_speed = new GConsole.ConVar("sk_antlion_worker_spit_speed", "600", "Speed at which an antlion spit grenade travels.");
        public static GConsole.ConVar sk_antlion_worker_burst_damage = new GConsole.ConVar("sk_antlion_worker_burst_damage", "50", "How much damage is inflicted by an antlion worker's death explosion.");
        public static GConsole.ConVar sk_antlion_worker_burst_radius = new GConsole.ConVar("sk_antlion_worker_burst_radius", "160", "Effect radius of an antlion worker's death explosion.");
        public static GConsole.ConVar antlion_easycrush = new GConsole.ConVar("antlion_easycrush", "1", "Heavy physics props (over 250kg) always crush antlions.");
        public static GConsole.ConVar g_antlion_cascade_push = new GConsole.ConVar("g_antlion_cascade_push", "1", "Shoving a flipped antlion knocks over its neighbours.");
        public static GConsole.ConVar bugbait_radius = new GConsole.ConVar("bugbait_radius", "512", "Antlions pick fights with NPCs this close to the bugbait.");
        public static GConsole.ConVar bugbait_hear_radius = new GConsole.ConVar("bugbait_hear_radius", "2500", "How far away antlions hear bugbait.");
        public static GConsole.ConVar bugbait_distract_time = new GConsole.ConVar("bugbait_distract_time", "5", "How long the bugbait smell lasts.");

        const float ANTLION_MELEE1_RANGE = 100.0f;
        const float MELEE_FORCE_SCALE = 5.0f;
        const float ANTLION_MELEE2_RANGE_MAX = 175.0f;
        const float ANTLION_MELEE2_RANGE_MIN = 64.0f;
        const float ANTLION_JUMP_MIN = 128.0f;
        const float ANTLION_JUMP_MAX_RISE = 512.0f;
        const float ANTLION_JUMP_MAX = 1024.0f;
        const float ANTLION_BUGBAIT_NAV_TOLERANCE = 200f;
        const float ANTLION_VIEW_FIELD_NARROW = 0.85f;
        const float VIEW_FIELD_WIDE = -0.7f;
        const float DOT_10DEGREE = 0.9848077530f;
        const float HULL_WIDTH = 32f, HULL_HEIGHT = 64f;
        const float THUMPER_RADIUS = 1000f;

        const float WALK_SPEED = 195f, RUN_SPEED = 355f;

        public Animator animator;
        public NavMeshAgent agent;
        public AudioSource audioSource;
        public bool isWorker = false;
        public bool unBorrowWhenSpawned = false;
        public Transform currentTarget;

        public bool canMove => IsLocomotion(m_Activity) && m_bOnGround && !m_bBurrowed;
        public bool isGliding => !m_bOnGround;


        AudioSource[] chans;
        Rigidbody rb;
        Renderer[] m_Renderers;
        Collider[] m_Colliders;
        Transform m_Wings, m_BodyBone, m_HeadBone;
        bool m_bHasRight, m_bHasUp;

        protected override void Start()
        {
            animator = GetComponentInChildren<Animator>();
            agent = GetComponent<NavMeshAgent>();
            audioSource = GetComponent<AudioSource>();
            rb = GetComponent<Rigidbody>();
            chans = CombineTurrets.MakeChannels(transform);
            m_Wings = transform.FindBone("wings_reference");
            m_BodyBone = transform.FindBone("Antlion.Body_Bone");
            m_HeadBone = transform.FindBone("Antlion.Head_Bone");
            m_Renderers = GetComponentsInChildren<Renderer>(true).Where(r => r.gameObject.activeInHierarchy).ToArray();
            m_Colliders = GetComponentsInChildren<Collider>(true).Where(c => c.gameObject.activeInHierarchy && c.enabled).ToArray();
            if (animator)
                foreach (var p in animator.parameters)
                {
                    if (p.name == "Right") m_bHasRight = true;
                    if (p.name == "Up") m_bHasUp = true;
                }

            Spawn();

            allAntlions.RemoveAll(a => a == null);
            allAntlions.Add(this);
            AutoSquad();

            if (!isWorker)
            {
                Plugin.Instance.antlionSkins.ForEach(s => availableSkins.Add(new AntlionSkin(s.name, s)));
                if (availableSkins.Count > 0) ApplySkin(availableSkins[Random.Range(0, availableSkins.Count)]);

                RagdollCounterpart = Plugin.Instance.AntlionCounterpart;
                CustomRagdollManag += (gameobject) =>
                {
                    GameObject obj = (GameObject)gameobject;
                    Vector3 vel = m_bOnGround && agent && agent.enabled ? agent.velocity : m_vecAbsVelocity * HU;
                    Rigidbody baseRB = transform.FindBone("Antlion.Body_Bone", obj.transform)?.GetComponent<Rigidbody>();
                    if (baseRB) baseRB.AddForce(vel, ForceMode.VelocityChange);
                    transform.FindBone("AntLion_reference")?.gameObject.SetActive(false);
                    m_Wings?.gameObject.SetActive(false);
                    foreach (var r in obj.GetComponentsInChildren<SkinnedMeshRenderer>()) r.updateWhenOffscreen = true;
                    var oa = obj.GetComponentInChildren<Animator>();
                    if (oa && animator)
                    {
                        oa.SetFloat("MoveX", animator.GetFloat("MoveX"));
                        oa.SetFloat("MoveZ", animator.GetFloat("MoveZ"));
                        oa.Play(animator.GetCurrentAnimatorStateInfo(0).fullPathHash, 0, animator.GetCurrentAnimatorStateInfo(0).normalizedTime);
                        oa.playbackTime = animator.playbackTime;
                        Destroy(oa, 0.01f);
                        this.DelayedAction(0.01f, () => { if (oa) oa.enabled = false; });
                    }
                    Destroy(obj.GetComponent<CapsuleCollider>());
                    Destroy(obj.GetComponent<Rigidbody>());
                    Destroy(gameObject.GetComponent<Rigidbody>());
                    Destroy(gameObject.GetComponent<CapsuleCollider>());
                };
            }
            else
            {
                CreateData(new NPCModelData("workerlion",
                    new[] { new NPCModelData.AttachPoint("spit", "Antlion.Head_Bone", Vector3.zero, Vector3.zero) }, transform.GetChild(0)));
            }

            base.Start();
        }

        void Spawn()
        {
            maxHealth = currentHealth = isWorker ? sk_antlion_worker_health.GetFloat() : sk_antlion_health.GetFloat();
            m_flDistLook = isWorker ? 6000f : 2048f;
            m_bDisableJump = false;
            m_NPCState = State.NPC_STATE_NONE;

            if (rb) { rb.isKinematic = true; rb.useGravity = false; }
            if (agent)
            {
                agent.updateRotation = false;
                agent.autoBraking = true;
                agent.speed = RUN_SPEED * HU;
                agent.acceleration = RUN_SPEED * 2 * HU;
                agent.angularSpeed = 0;
                agent.stoppingDistance = 0;
            }

            SetWings(false, true);
            SetActivity(Act.IDLE);

            if (unBorrowWhenSpawned)
            {
                m_bStartBurrowed = true;
                SetBurrowedVisible(false);
                m_bGag = true;
                m_bNoDamage = true;
                m_NPCState = State.NPC_STATE_IDLE;
                SetActivity(Act.BURROW_IDLE);
                m_flBurrowTime = Time.time + Random.Range(0.5f, 1.0f);
                BurrowUse(null);
            }
        }


        enum Chan { Voice, Weapon, Body, Static, Item }
        struct Snd { public string[] waves; public float volLo, volHi; public int pitchLo, pitchHi; public float db; public Chan chan; }
        static Snd S(Chan c, float volLo, float volHi, int lo, int hi, float db, params string[] w) => new Snd { waves = w, volLo = volLo, volHi = volHi, pitchLo = lo, pitchHi = hi, db = db, chan = c };
        static readonly string[] Feet = { "antlion_foot1", "antlion_foot2", "antlion_foot3", "antlion_foot4" };
        static readonly Dictionary<string, Snd> sounds = new()
        {
            ["NPC_Antlion.MeleeAttack"] = S(Chan.Weapon, 1, 1, 95, 105, 75, "claw_strike1", "claw_strike2", "claw_strike3"),
            ["NPC_Antlion.MeleeAttackSingle"] = S(Chan.Weapon, .25f, 1, 95, 105, 75, "antlion_attack_single1", "antlion_attack_single2", "antlion_attack_single3"),
            ["NPC_Antlion.MeleeAttackDouble"] = S(Chan.Weapon, .25f, 1, 95, 105, 75, "antlion_attack_double1", "antlion_attack_double2", "antlion_attack_double3"),
            ["NPC_Antlion.BurrowIn"] = S(Chan.Body, .75f, .75f, 95, 105, 75, "antlion_digdown1"),
            ["NPC_Antlion.BurrowOut"] = S(Chan.Body, .75f, .75f, 95, 105, 75, "antlion_digup1"),
            ["NPC_Antlion.Footstep"] = S(Chan.Body, .10f, .15f, 100, 100, 75, Feet),
            ["NPC_Antlion.FootstepSoft"] = S(Chan.Body, .03f, .05f, 100, 100, 75, Feet),
            ["NPC_Antlion.FootstepHeavy"] = S(Chan.Body, 1, 1, 100, 100, 75, Feet),
            ["NPC_Antlion.Distracted"] = S(Chan.Voice, .8f, .8f, 100, 100, 85, "antlion_distract1"),
            ["NPC_Antlion.Idle"] = S(Chan.Voice, .75f, 1, 95, 105, 75, "antlion_idle1", "antlion_idle2", "antlion_idle3", "antlion_idle4", "antlion_idle5"),
            ["NPC_Antlion.Pain"] = S(Chan.Voice, .75f, 1, 95, 105, 75, "antlion_pain1", "antlion_pain2"),
            ["NPC_Antlion.Land"] = S(Chan.Body, 1, 1, 95, 105, 75, "antlion_land1"),
            ["NPC_Antlion.WingsOpen"] = S(Chan.Static, 1, 1, 100, 100, 75, "antlion_fly1"),
            ["NPC_Antlion.LoopingAgitated"] = S(Chan.Item, .8f, .8f, 100, 100, 75, "antlion_charge_loop1"),
            ["NPC_Antlion.PoisonBurstScream"] = S(Chan.Voice, .8f, .8f, 95, 105, 90, "antlion_preburst_scream1", "antlion_preburst_scream2"),
            ["NPC_Antlion.PoisonBurstScreamSubmerged"] = S(Chan.Voice, .6f, .6f, 80, 100, 80, "antlion_preburst_scream_uw1", "antlion_preburst_scream_uw2"),
            ["NPC_Antlion.PoisonBurstExplode"] = S(Chan.Voice, .8f, .8f, 95, 105, 90, "antlion_burst1", "antlion_burst2"),
            ["NPC_Antlion.PoisonShoot"] = S(Chan.Weapon, .8f, .8f, 95, 105, 90, "antlion_shoot3", "antlion_shoot2"),
            ["NPC_Antlion.ZappedFlip"] = S(Chan.Voice, 1, 1, 115, 125, 80, "antlion_pain1", "antlion_pain2"),
        };

        void EmitSound(string name)
        {
            if (!sounds.TryGetValue(name, out var s) || chans == null) return;
            AudioClip clip = null;
            for (int tries = 0; tries < 4 && !clip; tries++) clip = GSounds.Get(s.waves[Random.Range(0, s.waves.Length)]);
            var src = chans[(int)s.chan];
            if (!clip || !src) return;
            src.Stop();
            src.loop = false;
            src.maxDistance = CombineTurrets.SoundLevelRadius(s.db) * HU;
            src.clip = clip;
            src.volume = Random.Range(s.volLo, s.volHi);
            src.pitch = Random.Range(s.pitchLo, s.pitchHi + 1) / 100f;
            src.Play();
        }

        void StartLoop(string name)
        {
            if (!sounds.TryGetValue(name, out var s) || chans == null) return;
            var src = chans[(int)s.chan];
            if (!src) return;
            src.clip = GSounds.Get(s.waves[0]);
            src.loop = true;
            src.maxDistance = CombineTurrets.SoundLevelRadius(s.db) * HU;
            src.volume = s.volHi;
            src.pitch = 1;
            if (src.clip) src.Play();
        }

        void StopSound(string name)
        {
            if (sounds.TryGetValue(name, out var s) && chans != null && chans[(int)s.chan]) chans[(int)s.chan].Stop();
        }


        enum Act { IDLE, WALK, RUN, RUN_AGITATED, MELEE_ATTACK1, RANGE_ATTACK1, POUNCE, POUNCE_MOVING, JUMP_START, GLIDE, LAND, DISTRACT, DISTRACT_ARRIVED, BURROW_IN, BURROW_OUT, BURROW_IDLE, FLIP, ZAP_FLIP, DROWN, WORKER_EXPLODE }
        enum AE { WALK_FOOTSTEP, FOOTSTEP_SOFT, FOOTSTEP_HEAVY, MELEE_HIT1, MELEE_POUNCE, MELEE1_SOUND, MELEE2_SOUND, OPEN_WINGS, CLOSE_WINGS, START_JUMP, BURROW_IN, BURROW_OUT, VANISH, WORKER_EXPLODE_SCREAM, WORKER_EXPLODE_WARN, WORKER_EXPLODE, WORKER_SPIT }
        struct AnimEvent { public float cycle; public AE ev; public AnimEvent(float c, AE e) { cycle = c; ev = e; } }

        static readonly AnimEvent[] LocomotionEvents = { new(.05f, AE.WALK_FOOTSTEP), new(.45f, AE.FOOTSTEP_SOFT), new(.55f, AE.WALK_FOOTSTEP), new(.95f, AE.FOOTSTEP_SOFT) };

        static readonly Dictionary<string, AnimEvent[]> s_Events = new()
        {
            ["Walk_antlion"] = LocomotionEvents,
            ["Run_antlion"] = LocomotionEvents,
            ["attack1"] = new AnimEvent[] { new(0, AE.MELEE1_SOUND), new(.432f, AE.MELEE_HIT1) },
            ["attack2"] = new AnimEvent[] { new(0, AE.MELEE2_SOUND), new(.321f, AE.MELEE_HIT1) },
            ["attack3"] = new AnimEvent[] { new(0, AE.MELEE1_SOUND), new(.34f, AE.MELEE_HIT1) },
            ["attack4"] = new AnimEvent[] { new(0, AE.MELEE1_SOUND), new(.34f, AE.MELEE_HIT1) },
            ["attack5"] = new AnimEvent[] { new(0, AE.MELEE1_SOUND), new(.364f, AE.MELEE_HIT1) },
            ["attack6"] = new AnimEvent[] { new(0, AE.MELEE1_SOUND), new(.314f, AE.MELEE_HIT1) },
            ["pounce1"] = new AnimEvent[] { new(.545f, AE.MELEE_POUNCE) },
            ["pounce2"] = new AnimEvent[] { new(.321f, AE.MELEE_POUNCE) },
            ["distract1"] = new AnimEvent[] { new(.476f, AE.OPEN_WINGS), new(.714f, AE.CLOSE_WINGS) },
            ["jump_stop"] = new AnimEvent[] { new(.476f, AE.CLOSE_WINGS) },
            ["DigIn_antlion"] = new AnimEvent[] { new(.222f, AE.BURROW_IN), new(.606f, AE.VANISH) },
            ["DigOut_antlion"] = new AnimEvent[] { new(.026f, AE.BURROW_OUT) },
            ["Explode"] = new AnimEvent[] { new(0, AE.WORKER_EXPLODE_SCREAM), new(.444f, AE.WORKER_EXPLODE_WARN), new(.815f, AE.WORKER_EXPLODE) },
            ["Spit"] = new AnimEvent[] { new(.729f, AE.WORKER_SPIT) },
        };
        static readonly AnimEvent[] FlyInEvents = { new(.515f, AE.START_JUMP), new(.515f, AE.OPEN_WINGS) };

        Act m_Activity = Act.IDLE;
        string m_ActState = "";
        float m_flActStart, m_flPrevCycle;
        AnimEvent[] m_CurEvents;

        static bool IsLocomotion(Act a) => a == Act.IDLE || a == Act.WALK || a == Act.RUN || a == Act.RUN_AGITATED;
        static bool IsLooping(Act a) => IsLocomotion(a) || a == Act.GLIDE || a == Act.BURROW_IDLE || a == Act.DROWN;

        string StateFor(Act a)
        {
            switch (a)
            {
                case Act.IDLE:
                case Act.WALK:
                case Act.BURROW_IDLE: return "Walk_antlion";
                case Act.RUN:
                case Act.RUN_AGITATED: return "Run_antlion";
                case Act.MELEE_ATTACK1: return "attack" + Random.Range(1, 7);
                case Act.RANGE_ATTACK1: return "Spit";
                case Act.POUNCE: return "pounce1";
                case Act.POUNCE_MOVING: return "pounce2";
                case Act.JUMP_START: return "jump_start";
                case Act.GLIDE: return "Glide_antlion";
                case Act.LAND: return "jump_stop";
                case Act.DISTRACT: return "distract1";
                case Act.DISTRACT_ARRIVED: return "distract_arrived";
                case Act.BURROW_IN: return "DigIn_antlion";
                case Act.BURROW_OUT: return "DigOut_antlion";
                case Act.WORKER_EXPLODE: return isWorker ? "Explode" : "Flip1";
                default: return "Flip1";
            }
        }

        void SetActivity(Act a, bool restart = false)
        {
            if (m_Activity == a && !restart) return;
            string st = StateFor(a);
            bool sameState = st == m_ActState;
            m_Activity = a;
            m_ActState = st;
            m_flActStart = Time.time;
            m_flPrevCycle = -0.0001f;
            m_bStateEntered = false;
            m_CurEvents = a == Act.JUMP_START ? FlyInEvents : s_Events.TryGetValue(st, out var ev) ? ev : null;
            if (!animator) return;
            if (sameState && IsLooping(a) && !restart) return;
            animator.CrossFadeInFixedTime(st, IsLocomotion(a) ? .2f : .1f, 0, 0f);
        }

        void ResetActivity() => m_flActStart = -1;

        bool m_bStateEntered;

        float Cycle()
        {
            if (!animator) return Time.time - m_flActStart;
            var cur = animator.GetCurrentAnimatorStateInfo(0);
            if (animator.IsInTransition(0))
            {
                var next = animator.GetNextAnimatorStateInfo(0);
                if (next.IsName(m_ActState) && !cur.IsName(m_ActState)) { m_bStateEntered = true; return next.normalizedTime; }
            }
            if (cur.IsName(m_ActState)) { m_bStateEntered = true; return cur.normalizedTime; }
            return m_bStateEntered && !IsLooping(m_Activity) ? 1.01f : 0f;
        }

        bool IsActivityFinished()
        {
            if (IsLooping(m_Activity)) return true;
            return Cycle() >= 1f || Time.time - m_flActStart > 6f;
        }

        void ProcessAnimEvents()
        {
            if (m_CurEvents == null) return;
            float cycle = Cycle();
            float prev = m_flPrevCycle;
            m_flPrevCycle = cycle;
            if (cycle <= prev) return;
            bool loop = IsLooping(m_Activity);
            foreach (var e in m_CurEvents)
            {
                if (loop)
                {
                    float a = prev - Mathf.Floor(prev), span = cycle - prev;
                    float t = e.cycle - a;
                    if (t <= 0) t += 1;
                    if (t <= span) HandleAnimEvent(e.ev);
                }
                else if (e.cycle > prev && e.cycle <= cycle) HandleAnimEvent(e.ev);
                else if (prev < 0 && e.cycle == 0 && cycle >= 0) HandleAnimEvent(e.ev);
            }
        }

        void HandleAnimEvent(AE ev)
        {
            switch (ev)
            {
                case AE.WORKER_SPIT: WorkerSpit(); return;
                case AE.WALK_FOOTSTEP: EmitSound("NPC_Antlion.Footstep"); return;
                case AE.MELEE_HIT1: MeleeAttack(ANTLION_MELEE1_RANGE, sk_antlion_swipe_damage.GetFloat(), new Vector3(20, 0, -12), new Vector3(-250, 1, 1)); return;
                case AE.MELEE_POUNCE: MeleeAttack(ANTLION_MELEE2_RANGE_MAX, sk_antlion_swipe_damage.GetFloat(), new Vector3(4, 0, 0), new Vector3(-250, 1, 1)); return;
                case AE.OPEN_WINGS: SetWings(true); return;
                case AE.CLOSE_WINGS: SetWings(false); return;
                case AE.VANISH:
                    SetSolid(false);
                    m_bNoDamage = true;
                    SetBurrowedVisible(false);
                    SetWings(false);
                    return;
                case AE.BURROW_IN:
                    EmitSound("NPC_Antlion.BurrowIn");
                    ScreenShake(transform.position, 0.5f, 80.0f, 1.0f, 256.0f);
                    CreateDust();
                    return;
                case AE.BURROW_OUT:
                    EmitSound("NPC_Antlion.BurrowOut");
                    ScreenShake(transform.position, 0.5f, 80.0f, 1.0f, 256.0f);
                    CreateDust();
                    SetBurrowedVisible(true);
                    m_bNoTarget = false;
                    return;
                case AE.FOOTSTEP_SOFT: EmitSound("NPC_Antlion.FootstepSoft"); return;
                case AE.FOOTSTEP_HEAVY: EmitSound("NPC_Antlion.FootstepHeavy"); return;
                case AE.MELEE1_SOUND: EmitSound("NPC_Antlion.MeleeAttackSingle"); return;
                case AE.MELEE2_SOUND: EmitSound("NPC_Antlion.MeleeAttackDouble"); return;
                case AE.START_JUMP: StartJump(); return;
                case AE.WORKER_EXPLODE_SCREAM:
                    EmitSound(GetWaterLevel() < 2 ? "NPC_Antlion.PoisonBurstScream" : "NPC_Antlion.PoisonBurstScreamSubmerged");
                    return;
                case AE.WORKER_EXPLODE_WARN:
                    InsertSound(SoundType.PhysicsDanger, transform.position, sk_antlion_worker_burst_radius.GetFloat(), 0.5f, this);
                    return;
                case AE.WORKER_EXPLODE:
                    if (!m_bGibbed) CorpseGib();
                    return;
            }
        }


        protected override void Update()
        {
            if (!IsNetworkReplica)
            {
                ProcessAnimEvents();
                UpdateMovement();
                UpdateFacing();
                UpdateAnimatorParams();
            }
            base.Update();
        }

        void UpdateAnimatorParams()
        {
            if (!animator) return;
            Vector3 vel = m_bOnGround && agent && agent.enabled ? agent.velocity : Vector3.zero;
            float speed = agent ? Mathf.Max(agent.speed, .01f) : 1f;
            Vector3 local = transform.InverseTransformDirection(vel);
            animator.SetFloat("MoveX", local.x / speed, 0.1f, Time.deltaTime);
            animator.SetFloat("MoveZ", local.z / speed, 0.1f, Time.deltaTime);
            if (m_bHasRight) animator.SetFloat("Right", -m_flHeadYaw / 40f, 0.1f, Time.deltaTime);
            if (m_bHasUp) animator.SetFloat("Up", -m_flHeadPitch / 40f, 0.1f, Time.deltaTime);
        }

        float MaxYawSpeed()
        {
            switch (m_Activity)
            {
                case Act.IDLE: return 32.0f;
                case Act.WALK: return 16.0f;
                default: return 32.0f;
            }
        }

        float m_flIdealYaw;
        bool m_bHasIdealYaw;
        Vector3? m_vecFacingTarget;
        float m_flFacingWeightUntil;

        void SetIdealYawToTarget(Vector3 pos)
        {
            Vector3 d = pos - transform.position;
            d.y = 0;
            if (d.sqrMagnitude < 1e-6f) return;
            m_flIdealYaw = Quaternion.LookRotation(d).eulerAngles.y;
            m_bHasIdealYaw = true;
        }

        float DeltaIdealYaw() => Mathf.Abs(Mathf.DeltaAngle(transform.eulerAngles.y, m_flIdealYaw));
        bool FacingIdeal() => DeltaIdealYaw() <= 1f;

        void UpdateFacing()
        {
            if (isDead || !m_bOnGround || isBeingMindControlled) return;
            float yaw = transform.eulerAngles.y;
            float ideal = yaw;
            bool turn = false;

            if (m_bMoving && agent && agent.enabled && agent.hasPath)
            {
                if (m_vecFacingTarget.HasValue && Time.time < m_flFacingWeightUntil)
                {
                    Vector3 d = m_vecFacingTarget.Value - transform.position; d.y = 0;
                    if (d.sqrMagnitude > 1e-4f) { ideal = Quaternion.LookRotation(d).eulerAngles.y; turn = true; }
                }
                else
                {
                    Vector3 v = agent.desiredVelocity; v.y = 0;
                    if (v.sqrMagnitude > 1e-4f) { ideal = Quaternion.LookRotation(v).eulerAngles.y; turn = true; }
                }
            }
            else if (m_bHasIdealYaw)
            {
                ideal = m_flIdealYaw;
                turn = true;
            }
            if (!turn) return;
            float step = MaxYawSpeed() * 10f * Time.deltaTime;
            transform.rotation = Quaternion.Euler(0, Mathf.MoveTowardsAngle(yaw, ideal, step), 0);
        }


        bool m_bMoving;
        bool m_bOnGround = true;
        Vector3 m_vecAbsVelocity;
        Act m_MovementActivity = Act.RUN;
        Act? m_ArrivalActivity;
        Vector3? m_vecArrivalDirection;
        float m_flGoalTolerance;
        Vector3 m_vecGoal;

        bool AgentReady() => agent && agent.enabled && agent.isOnNavMesh;

        bool SetGoal(Vector3 pos, float toleranceHU, Act moveAct)
        {
            if (!AgentReady()) { PlaceNavMeshAgent(false); if (!AgentReady()) return false; }
            if (!NavMesh.SamplePosition(pos, out var hit, 128 * HU, NavMesh.AllAreas)) return false;
            if (SourceMapCanTarget != null && !Maps.Source.SourceEntityIO.AntlionGoalAllowed(hit.position)) return false;
            var path = new NavMeshPath();
            if (!agent.CalculatePath(hit.position, path) || path.status == NavMeshPathStatus.PathInvalid ||
                !Maps.Source.SourceGroundRoute.Allows(this, agent.nextPosition, path)) return false;
            if (path.status == NavMeshPathStatus.PathPartial)
            {
                var end = path.corners.Length > 0 ? path.corners[path.corners.Length - 1] : transform.position;
                if ((end - hit.position).magnitude > Mathf.Max(toleranceHU, 24) * HU) return false;
            }
            agent.isStopped = true;
            agent.SetPath(path);
            m_vecGoal = hit.position;
            m_flGoalTolerance = Mathf.Max(toleranceHU, 8) * HU;
            m_MovementActivity = moveAct;
            m_ArrivalActivity = null;
            m_vecArrivalDirection = null;
            return true;
        }

        void ClearGoal()
        {
            m_bMoving = false;
            if (AgentReady()) { agent.isStopped = true; agent.ResetPath(); agent.velocity = Vector3.zero; }
        }

        float GroundSpeed(Act a) => a == Act.WALK ? WALK_SPEED : RUN_SPEED;

        void RunPath()
        {
            if (!AgentReady()) return;
            m_bMoving = true;
            agent.speed = GroundSpeed(m_MovementActivity) * HU;
            agent.acceleration = agent.speed * 2;
            agent.isStopped = false;
            SetActivity(m_MovementActivity);
        }

        bool GoalReached()
        {
            if (!AgentReady() || agent.pathPending) return false;
            return agent.remainingDistance <= m_flGoalTolerance || !agent.hasPath;
        }

        void UpdateMovement()
        {
            if (m_bMoving && AgentReady() && agent.hasPath &&
                !Maps.Source.SourceGroundRoute.Allows(this, agent.nextPosition, agent.steeringTarget)) ClearGoal();
            if (isDead) return;
            if (!m_bOnGround) { AirMove(); return; }
            if (isBeingMindControlled) return;
            if (!m_bMoving && AgentReady() && !agent.isStopped) agent.isStopped = true;
        }

        void AirMove()
        {
            float dt = Time.deltaTime;
            m_vecAbsVelocity += Vector3.down * SV_GRAVITY * dt;
            Vector3 step = m_vecAbsVelocity * HU * dt;
            float radius = HULL_WIDTH * 0.5f * HU;
            Vector3 center = transform.position + Vector3.up * (radius + 2 * HU);
            if (step.sqrMagnitude > 1e-8f && SweepHull(center, radius, step, out var hit))
            {
                transform.position += step.normalized * Mathf.Max(0, hit.distance - 0.005f);
                if (hit.normal.y > 0.7f)
                {
                    Land();
                    return;
                }
                m_vecAbsVelocity -= Vector3.Project(m_vecAbsVelocity, hit.normal) * 1.01f;
                return;
            }
            transform.position += step;
            if (transform.position.y < -2000f) { m_bDontExplode = true; TakeDamage(currentHealth + 1, DamageType.Fall); }
        }

        bool SweepHull(Vector3 center, float radius, Vector3 step, out RaycastHit best)
        {
            best = default;
            float bestDist = float.MaxValue;
            foreach (var h in Physics.SphereCastAll(center, radius, step.normalized, step.magnitude, groundLayer, QueryTriggerInteraction.Ignore))
            {
                if (h.collider.transform.IsChildOf(transform) || h.distance <= 0) continue;
                if (h.distance < bestDist) { bestDist = h.distance; best = h; }
            }
            return bestDist < float.MaxValue;
        }

        void SetGroundEntity(bool onGround)
        {
            if (!onGround)
            {
                if (!m_bOnGround) return;
                m_bOnGround = false;
                m_bMoving = false;
                if (agent) agent.enabled = false;
                return;
            }
            Land();
        }

        void Land()
        {
            m_bOnGround = true;
            if (!agent) return;
            agent.enabled = true;
            if (NavMesh.SamplePosition(transform.position, out var nh, 96 * HU, NavMesh.AllAreas)) agent.Warp(nh.position);
            m_vecAbsVelocity = Vector3.zero;
        }

        void ApplyAbsVelocityImpulse(Vector3 impulseHU)
        {
            if (m_bOnGround) m_vecAbsVelocity = agent && agent.enabled ? agent.velocity / HU : Vector3.zero;
            m_vecAbsVelocity += impulseHU;
        }


        public enum SoundType { Thumper, PhysicsDanger, Bugbait, Danger }
        struct HeardSound { public Vector3 origin; public float volume, expire; }
        readonly Dictionary<SoundType, HeardSound> m_HeardSounds = new();

        public static void InsertSound(SoundType type, Vector3 origin, float volumeHU, float duration, GNPC owner = null)
        {
            foreach (var a in allAntlions)
            {
                if (!a || a.isDead || a == owner) continue;
                if ((a.transform.position - origin).magnitude > volumeHU * HU) continue;
                a.QueryHearSound(type, origin, volumeHU, duration);
            }
        }

        internal void QueryHearSound(SoundType type, Vector3 origin, float volume, float duration)
        {
            float expire = Time.time + duration;
            if (type == SoundType.Bugbait)
            {
                if (expire <= m_flIgnoreSoundTime) return;
                m_bHasHeardSound = true;
                m_vecHeardSound = origin;
                m_flIgnoreSoundTime = expire;
            }
            m_HeardSounds[type] = new HeardSound { origin = origin, volume = volume, expire = expire };
        }

        bool GetLoudestSoundOfType(SoundType type, out HeardSound s) =>
            m_HeardSounds.TryGetValue(type, out s) && s.expire > Time.time;


        public enum State { NPC_STATE_NONE, NPC_STATE_IDLE, NPC_STATE_ALERT, NPC_STATE_COMBAT, NPC_STATE_DEAD }
        State m_NPCState = State.NPC_STATE_NONE;
        State m_IdealNPCState = State.NPC_STATE_NONE;
        enum Disposition_t { D_NU, D_HT, D_FR, D_LI }

        float m_flDistLook = 2048f;
        Transform m_hEnemy;
        float m_flEnemyLastSeen, m_flEnemyFirstSeen;
        Vector3 m_vecEnemyLKP, m_vecEnemyVelocity, m_vecEnemyPrevPos;
        float m_flEnemyPrevTime;
        float m_flGoIdleTime;
        bool m_bAllied;

        Transform GetEnemy() => m_hEnemy;

        Disposition_t IRelationType(Transform t)
        {
            if (!t) return Disposition_t.D_NU;
            if (SourceMapCanTarget?.Invoke(t) is bool hostile) return hostile ? Disposition_t.D_HT : Disposition_t.D_NU;
            bool isPlayer = t == GlobalGorillaTransform || IsRemoteHead(t);
            if (isPlayer) return m_bAllied ? Disposition_t.D_LI : Disposition_t.D_HT;
            var npc = t.GetComponentInParent<GNPC>();
            if (!npc || npc == this) return Disposition_t.D_NU;
            if (npc.NpcClass == NpcClass || npc is AntlionGuard || npc is AntlionGrub || npc is ClassicAntlion) return Disposition_t.D_LI;
            if (npc is Barnacle) return Disposition_t.D_FR;
            if (npc is FloorTurret && npc.NpcClass == "Machine") return Disposition_t.D_NU;
            if (m_bAllied && IsFriendlyAlliance(npc)) return Disposition_t.D_LI;
            return Disposition_t.D_HT;
        }

        static bool IsRemoteHead(Transform t)
        {
            foreach (var h in RetroPlayerTargets.RemoteHeads()) if (h == t) return true;
            return false;
        }

        bool IsValidEnemy(Transform pEnemy)
        {
            if (!pEnemy) return false;
            if (m_bAllied && (pEnemy == GlobalGorillaTransform || IsRemoteHead(pEnemy))) return false;
            var npc = pEnemy.GetComponentInParent<GNPC>();
            if (npc && (npc.IsDead || npc is Antlion a && a.m_bNoTarget || npc is FloorTurret turret && turret.OnSide())) return false;
            if (IsCurSchedule(Sched.ANTLION_CHASE_BUGBAIT) && m_bMoving && (m_vecGoal - pEnemy.position).magnitude / HU > bugbait_radius.GetFloat())
                return false;
            return IRelationType(pEnemy) == Disposition_t.D_HT;
        }

        IEnumerable<Transform> Candidates()
        {
            foreach (var npc in TargetableNPCs)
                if (npc && npc != this && !npc.IsDead) yield return npc.transform;
            if (GlobalGorillaTransform) yield return GlobalGorillaTransform;
            foreach (var h in RetroPlayerTargets.RemoteHeads()) if (h) yield return h;
        }

        Vector3 TargetCenter(Transform t)
        {
            var npc = t.GetComponentInParent<GNPC>();
            if (npc) return npc.WorldSpaceCenter();
            if (t == GlobalGorillaTransform || IsRemoteHead(t)) return t.position - Vector3.up * .35f;
            return t.position;
        }

        bool FInViewCone(Vector3 spot)
        {
            float fov = m_hEnemy ? ANTLION_VIEW_FIELD_NARROW : VIEW_FIELD_WIDE;
            Vector3 d = spot - transform.position; d.y = 0;
            if (d.sqrMagnitude < 1e-6f) return true;
            return Vector3.Dot(transform.forward, d.normalized) > fov;
        }

        bool FVisible(Vector3 from, Transform t)
        {
            Vector3 to = TargetCenter(t);
            Vector3 d = to - from;
            foreach (var h in Physics.RaycastAll(from, d.normalized, d.magnitude, groundLayer, QueryTriggerInteraction.Ignore))
            {
                if (h.collider.transform.IsChildOf(transform) || h.collider.transform.IsChildOf(t.root)) continue;
                if (h.rigidbody && !h.rigidbody.isKinematic) continue;
                return false;
            }
            return true;
        }

        public override Vector3 EyePosition() => transform.position + Vector3.up * (isWorker ? 32 : 24) * HU;

        public override Vector3 WorldSpaceCenter() => transform.position + Vector3.up * HULL_HEIGHT * 0.5f * HU;

        Vector3 BodyTarget(bool bNoisy = false)
        {
            Vector3 v = m_BodyBone ? m_BodyBone.position : WorldSpaceCenter();
            return bNoisy ? v + Random.insideUnitSphere * 8 * HU : v;
        }

        public override Transform Look() => m_hEnemy;

        void SetEnemy(Transform t)
        {
            if (t == m_hEnemy) return;
            m_hEnemy = t;
            currentTarget = t;
            if (t)
            {
                SetCondition(Cond.NEW_ENEMY);
                m_flEnemyFirstSeen = m_flEnemyLastSeen = Time.time;
                m_vecEnemyLKP = t.position;
                m_vecEnemyPrevPos = t.position;
                m_flEnemyPrevTime = Time.time;
                m_vecEnemyVelocity = Vector3.zero;
            }
        }

        Vector3 PredictedPosition(float t) => m_hEnemy ? m_hEnemy.position + m_vecEnemyVelocity * t : m_vecEnemyLKP;

        bool SeenEnemyWithinTime(float flTime) => m_flEnemyLastSeen != 0 && Time.time - m_flEnemyLastSeen < flTime;


        [Flags]
        enum Cond : long
        {
            None = 0,
            NEW_ENEMY = 1L << 0, SEE_ENEMY = 1L << 1, ENEMY_OCCLUDED = 1L << 2, ENEMY_DEAD = 1L << 3, ENEMY_UNREACHABLE = 1L << 4,
            LIGHT_DAMAGE = 1L << 5, HEAVY_DAMAGE = 1L << 6, CAN_RANGE_ATTACK1 = 1L << 7, CAN_MELEE_ATTACK1 = 1L << 8, CAN_MELEE_ATTACK2 = 1L << 9,
            TOO_CLOSE_TO_ATTACK = 1L << 10, TOO_FAR_TO_ATTACK = 1L << 11, NOT_FACING_ATTACK = 1L << 12, TASK_FAILED = 1L << 13, LOST_ENEMY = 1L << 14,
            HEAR_THUMPER = 1L << 15, HEAR_PHYSICS_DANGER = 1L << 16, HEAR_BUGBAIT = 1L << 17, HEAR_DANGER = 1L << 18, HEAR_COMBAT = 1L << 19,
            ANTLION_FLIPPED = 1L << 20, ANTLION_ON_NPC = 1L << 21, ANTLION_CAN_JUMP = 1L << 22, ANTLION_CAN_JUMP_AT_TARGET = 1L << 23,
            ANTLION_IN_WATER = 1L << 24, ANTLION_SQUADMATE_KILLED = 1L << 25, ANTLION_FOLLOW_TARGET_TOO_FAR = 1L << 26, ENEMY_FACING_ME = 1L << 27,
            BEHIND_ENEMY = 1L << 28, SEE_PLAYER = 1L << 29, WEAPON_SIGHT_OCCLUDED = 1L << 30,
        }
        Cond m_Conditions;
        void SetCondition(Cond c) => m_Conditions |= c;
        void ClearCondition(Cond c) => m_Conditions &= ~c;
        bool HasCondition(Cond c) => (m_Conditions & c) != 0;

        const Cond Recomputed = Cond.SEE_ENEMY | Cond.ENEMY_OCCLUDED | Cond.CAN_RANGE_ATTACK1 | Cond.CAN_MELEE_ATTACK1 | Cond.CAN_MELEE_ATTACK2 |
            Cond.TOO_CLOSE_TO_ATTACK | Cond.TOO_FAR_TO_ATTACK | Cond.NOT_FACING_ATTACK | Cond.HEAR_THUMPER | Cond.HEAR_PHYSICS_DANGER |
            Cond.HEAR_DANGER | Cond.ANTLION_ON_NPC | Cond.ANTLION_IN_WATER | Cond.ENEMY_FACING_ME | Cond.BEHIND_ENEMY | Cond.SEE_PLAYER |
            Cond.ANTLION_FOLLOW_TARGET_TOO_FAR | Cond.WEAPON_SIGHT_OCCLUDED;

        void GatherConditions()
        {
            m_Conditions &= ~Recomputed;

            if (!m_bBurrowed && !m_bNoTarget)
            {
                Vector3 eye = EyePosition();
                Transform best = null;
                float bestDist = float.MaxValue;
                foreach (var t in Candidates())
                {
                    float dist = Vector3.Distance(transform.position, t.position) / HU;
                    if (dist > m_flDistLook) continue;
                    if (t == GlobalGorillaTransform && FVisible(eye, t)) SetCondition(Cond.SEE_PLAYER);
                    if (!IsValidEnemy(t)) continue;
                    if (t != m_hEnemy && !FInViewCone(t.position)) continue;
                    if (dist < bestDist && FVisible(eye, t)) { bestDist = dist; best = t; }
                }

                if (m_hEnemy && !IsValidEnemy(m_hEnemy))
                {
                    var npc = m_hEnemy ? m_hEnemy.GetComponentInParent<GNPC>() : null;
                    if (npc && npc.IsDead) SetCondition(Cond.ENEMY_DEAD);
                    SetEnemy(null);
                }
                if (best && (!m_hEnemy || best != m_hEnemy && bestDist < Vector3.Distance(transform.position, m_hEnemy.position) / HU - 128f))
                    SetEnemy(best);
            }

            if (m_hEnemy) GatherEnemyConditions();

            if (GetLoudestSoundOfType(SoundType.Thumper, out _)) SetCondition(Cond.HEAR_THUMPER);
            if (GetLoudestSoundOfType(SoundType.PhysicsDanger, out _)) SetCondition(Cond.HEAR_PHYSICS_DANGER);
            if (GetLoudestSoundOfType(SoundType.Danger, out _)) SetCondition(Cond.HEAR_DANGER);
            if (m_bHasHeardSound && GetLoudestSoundOfType(SoundType.Bugbait, out _) && m_flLastBugbaitCond < m_flIgnoreSoundTime)
            {
                m_flLastBugbaitCond = m_flIgnoreSoundTime;
                SetCondition(Cond.HEAR_BUGBAIT);
            }

            if (m_bOnGround && !m_bBurrowed && Physics.Raycast(transform.position + Vector3.up * 4 * HU, Vector3.down, out var gh, 12 * HU, ~0, QueryTriggerInteraction.Ignore))
            {
                var under = gh.collider.GetComponentInParent<GNPC>();
                if (under && under != this && !under.IsDead) SetCondition(Cond.ANTLION_ON_NPC);
            }

            if (!IsCurSchedule(Sched.ANTLION_BURROW_WAIT) && !IsCurSchedule(Sched.ANTLION_BURROW_IN) && !IsCurSchedule(Sched.ANTLION_BURROW_OUT) && !m_bBurrowed)
            {
                if (!isDead && GetWaterLevel() > 1) SetCondition(Cond.ANTLION_IN_WATER);
            }

            if (m_bAllied && GlobalGorillaTransform && (GlobalGorillaTransform.position - transform.position).magnitude / HU > 1500)
                SetCondition(Cond.ANTLION_FOLLOW_TARGET_TOO_FAR);
        }

        float m_flLastBugbaitCond;

        void GatherEnemyConditions()
        {
            var e = m_hEnemy;
            float now = Time.time;
            if (now - m_flEnemyPrevTime >= 0.1f)
            {
                Vector3 v = (e.position - m_vecEnemyPrevPos) / Mathf.Max(now - m_flEnemyPrevTime, 0.01f);
                m_vecEnemyVelocity = Vector3.Lerp(m_vecEnemyVelocity, v, 0.5f);
                m_vecEnemyPrevPos = e.position;
                m_flEnemyPrevTime = now;
            }

            bool see = FVisible(EyePosition(), e);
            if (see)
            {
                SetCondition(Cond.SEE_ENEMY);
                m_flEnemyLastSeen = now;
                m_vecEnemyLKP = e.position;
            }
            else
            {
                SetCondition(Cond.ENEMY_OCCLUDED);
                if (now - m_flEnemyLastSeen > 20f)
                {
                    SetCondition(Cond.LOST_ENEMY);
                    SetEnemy(null);
                    return;
                }
            }

            Vector3 toMe = (WorldSpaceCenter() - TargetCenter(e)).normalized;
            if (Vector3.Dot(e.forward, toMe) > 0.5f) SetCondition(Cond.ENEMY_FACING_ME);
            else SetCondition(Cond.BEHIND_ENEMY);

            if (!FCanCheckAttacks()) return;
            Vector3 d = e.position - transform.position;
            float flDist = d.magnitude / HU;
            Vector3 d2 = d; d2.y = 0;
            float flDot = d2.sqrMagnitude > 1e-6f ? Vector3.Dot(transform.forward, d2.normalized) : 1f;

            if (isWorker) SetCondition(RangeAttack1Conditions(flDot, flDist));
            SetCondition(MeleeAttack1Conditions(flDot, flDist));
            SetCondition(MeleeAttack2Conditions(flDot, flDist));
        }

        bool FCanCheckAttacks()
        {
            if (isWorker && SeenEnemyWithinTime(3.0f) && InterruptsCurSchedule(Cond.CAN_RANGE_ATTACK1))
                return FInViewCone(m_hEnemy.position);
            return HasCondition(Cond.SEE_ENEMY);
        }

        Cond RangeAttack1Conditions(float flDot, float flDist)
        {
            if (m_flNextAttack > Time.time) return Cond.NOT_FACING_ATTACK;
            if (flDot < DOT_10DEGREE) return Cond.NOT_FACING_ATTACK;
            if (flDist > 150 * 12) return Cond.TOO_FAR_TO_ATTACK;
            if (flDist < 20 * 12) return Cond.TOO_CLOSE_TO_ATTACK;
            if (!SeenEnemyWithinTime(3.0f) || !GetSpitVector(SpitPosition(), BodyTargetOf(m_hEnemy), out m_vecSaveSpitVelocity))
                return Cond.WEAPON_SIGHT_OCCLUDED;
            return Cond.CAN_RANGE_ATTACK1;
        }

        Cond MeleeAttack1Conditions(float flDot, float flDist)
        {
            Vector3 vecPrPos = PredictedPosition(0.5f);
            Vector3 pr = vecPrPos - transform.position;
            if ((pr / HU).sqrMagnitude > ANTLION_MELEE1_RANGE * ANTLION_MELEE1_RANGE) return Cond.TOO_FAR_TO_ATTACK;
            pr.y = 0;
            float flPrDot = Vector3.Dot(pr.normalized, transform.forward);
            if (flPrDot < 0.5f) return Cond.NOT_FACING_ATTACK;
            if (HullBlocked(WorldSpaceCenter(), TargetCenter(m_hEnemy), 8, true)) return Cond.None;
            return Cond.CAN_MELEE_ATTACK1;
        }

        Cond MeleeAttack2Conditions(float flDot, float flDist)
        {
            if (m_flPounceTime > Time.time) return Cond.None;
            Vector3 vecPrPos = PredictedPosition(0.25f);
            float flPrDist = (vecPrPos - transform.position).magnitude / HU;
            if (flPrDist > ANTLION_MELEE2_RANGE_MAX) { m_flPounceTime = Time.time + 0.2f; return Cond.TOO_FAR_TO_ATTACK; }
            if (flPrDist < ANTLION_MELEE2_RANGE_MIN) { m_flPounceTime = Time.time + 0.2f; return Cond.TOO_CLOSE_TO_ATTACK; }
            if (HullBlocked(WorldSpaceCenter(), TargetCenter(m_hEnemy), 8, false)) return Cond.None;
            m_bLeapAttack = m_bMoving;
            return Cond.CAN_MELEE_ATTACK2;
        }

        bool HullBlocked(Vector3 from, Vector3 to, float halfHU, bool allowHated)
        {
            Vector3 d = to - from;
            foreach (var h in Physics.SphereCastAll(from, halfHU * HU, d.normalized, d.magnitude, groundLayer, QueryTriggerInteraction.Ignore))
            {
                if (h.collider.transform.IsChildOf(transform) || m_hEnemy && h.collider.transform.IsChildOf(m_hEnemy.root)) continue;
                if (h.distance <= 0) continue;
                if (!allowHated && h.rigidbody && !h.rigidbody.isKinematic) continue;
                if (allowHated && IRelationType(h.collider.transform) == Disposition_t.D_HT) continue;
                return true;
            }
            return false;
        }


        void SetIdealState(State s) => m_IdealNPCState = s;

        State SelectIdealState()
        {
            if (m_hEnemy) return State.NPC_STATE_COMBAT;
            if (m_NPCState == State.NPC_STATE_COMBAT) { m_flGoIdleTime = Time.time + 20; return State.NPC_STATE_ALERT; }
            if (m_IdealNPCState != State.NPC_STATE_NONE) return m_IdealNPCState;
            if (m_NPCState == State.NPC_STATE_NONE) return State.NPC_STATE_IDLE;
            if (HasCondition(Cond.LIGHT_DAMAGE | Cond.HEAVY_DAMAGE | Cond.HEAR_DANGER | Cond.HEAR_COMBAT) && m_NPCState == State.NPC_STATE_IDLE)
            {
                m_flGoIdleTime = Time.time + 20;
                return State.NPC_STATE_ALERT;
            }
            return m_NPCState;
        }


        protected override void Think()
        {
            if (disableThinking || globalDisableThinking || isBeingMindControlled || IsNetworkReplica || isDead) return;

            GatherConditions();
            var ideal = SelectIdealState();
            if (ideal != m_NPCState)
            {
                m_NPCState = ideal;
                m_IdealNPCState = State.NPC_STATE_NONE;
                if (!IsCurSchedule(Sched.ANTLION_JUMP) && !IsCurSchedule(Sched.ANTLION_FLIP) && !m_bBurrowed) ClearSchedule();
            }

            PrescheduleThink();
            MaintainSchedule();

            if (ShouldPlayIdleSound()) IdleSound();
        }

        void PrescheduleThink()
        {
            UpdateHead();

            if (m_Activity == Act.RUN_AGITATED && m_bMoving && !m_bAgitatedSound)
            {
                StartLoop("NPC_Antlion.LoopingAgitated");
                m_bAgitatedSound = true;
            }
            else if ((m_Activity != Act.RUN_AGITATED || !m_bMoving) && m_bAgitatedSound)
            {
                StopSound("NPC_Antlion.LoopingAgitated");
                m_bAgitatedSound = false;
            }

            if (m_bWingsOpen && m_Activity != Act.JUMP_START && m_Activity != Act.GLIDE && m_Activity != Act.LAND && m_Activity != Act.DISTRACT)
                SetWings(false);

            if (m_bBurrowed && m_Activity != Act.BURROW_IDLE && m_Activity != Act.BURROW_OUT && m_Activity != Act.BURROW_IN)
            {
                Log.Chatty("antlion failed to unburrow properly, popping it out anyway");
                SetBurrowedVisible(true);
                SetSolid(true);
                m_bNoDamage = false;
                m_bNoTarget = false;
                m_bGag = false;
            }

            if (HasCondition(Cond.NEW_ENEMY)) m_flJumpTime = 0.0f;

            if (ShouldJump()) SetCondition(Cond.ANTLION_CAN_JUMP);
            else ClearCondition(Cond.ANTLION_CAN_JUMP);
        }

        float m_flHeadYaw, m_flHeadPitch;
        void UpdateHead()
        {
            Transform pTarget = m_hEnemy;
            if (pTarget)
            {
                Vector3 enemyDir = (TargetCenter(pTarget) - WorldSpaceCenter()).normalized;
                if (Vector3.Dot(enemyDir, transform.forward) < 0.0f)
                {
                    m_flHeadYaw = Mathf.MoveTowards(m_flHeadYaw, 0, 10);
                    m_flHeadPitch = Mathf.MoveTowards(m_flHeadPitch, 0, 10);
                    return;
                }
                Vector3 local = transform.InverseTransformDirection(enemyDir);
                float wantYaw = -Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
                float wantPitch = -Mathf.Asin(Mathf.Clamp(local.y, -1, 1)) * Mathf.Rad2Deg;
                m_flHeadYaw = Mathf.Clamp(Mathf.MoveTowards(m_flHeadYaw, wantYaw, 50), -40, 40);
                m_flHeadPitch = Mathf.Clamp(Mathf.MoveTowards(m_flHeadPitch, wantPitch, 50), -40, 40);
            }
            else
            {
                m_flHeadYaw = Mathf.MoveTowards(m_flHeadYaw, 0, 10);
                m_flHeadPitch = Mathf.MoveTowards(m_flHeadPitch, 0, 10);
            }
        }

        bool ShouldPlayIdleSound()
        {
            if (m_NPCState != State.NPC_STATE_IDLE && m_NPCState != State.NPC_STATE_ALERT) return false;
            if (m_bGag) return false;
            if (m_flIdleDelay > Time.time) return false;
            if (Random.Range(0, 21) != 0) return false;
            return true;
        }

        public void IdleSound()
        {
            EmitSound("NPC_Antlion.Idle");
            m_flIdleDelay = Time.time + 4.0f;
        }

        public void PainSound() => EmitSound("NPC_Antlion.Pain");


        enum Sched
        {
            NONE, IDLE_STAND, ALERT_STAND, COMBAT_FACE, CHASE_ENEMY, CHASE_ENEMY_FAILED, MELEE_ATTACK1, ESTABLISH_LINE_OF_FIRE, FAIL_TAKE_COVER,
            ANTLION_JUMP, ANTLION_WAIT_UNBORROW, ANTLION_BURROW_WAIT, ANTLION_BURROW_IN, ANTLION_RUN_TO_BURROW_IN, ANTLION_BURROW_OUT,
            ANTLION_WAIT_FOR_UNBORROW_TRIGGER, ANTLION_WAIT_FOR_CLEAR_UNBORROW, ANTLION_FLEE_THUMPER, ANTLION_CHASE_BUGBAIT, ANTLION_ZAP_FLIP,
            ANTLION_FLIP, ANTLION_DISMOUNT_NPC, ANTLION_RUN_TO_FOLLOW_GOAL, ANTLION_BUGBAIT_IDLE_STAND, ANTLION_BURROW_AWAY,
            ANTLION_FLEE_PHYSICS_DANGER, ANTLION_POUNCE, ANTLION_POUNCE_MOVING, ANTLION_DROWN, ANTLION_WORKER_RANGE_ATTACK1,
            ANTLION_WORKER_FLANK_RANDOM, ANTLION_WORKER_RUN_RANDOM, ANTLION_TAKE_COVER_FROM_ENEMY, ANTLION_TAKE_COVER_FROM_SAVEPOSITION,
            POSSESSED,
        }

        enum TaskId
        {
            STOP_MOVING, WAIT, SET_ACTIVITY, PLAY_SEQUENCE, RESET_ACTIVITY, FACE_ENEMY, FACE_PLAYER, FACE_REASONABLE, ANNOUNCE_ATTACK,
            MELEE_ATTACK1, RANGE_ATTACK1, SET_FAIL_SCHEDULE, SET_SCHEDULE, SET_TOLERANCE_DISTANCE, GET_CHASE_PATH_TO_ENEMY, GET_PATH_TO_ENEMY_LOS,
            GET_FLANK_ARC_PATH_TO_ENEMY_LOS, GET_PATH_TO_RANDOM_NODE, GET_PATH_TO_SAVEPOSITION, FIND_COVER_FROM_ENEMY, RUN_PATH, WAIT_FOR_MOVEMENT,
            SUGGEST_STATE_IDLE,
            ANTLION_FIND_COVER_FROM_SAVEPOSITION, ANTLION_FACE_JUMP, ANTLION_DROWN, ANTLION_DISMOUNT_NPC, ANTLION_FACE_BUGBAIT,
            ANTLION_GET_PATH_TO_BUGBAIT, ANTLION_WAIT_FOR_TRIGGER, ANTLION_JUMP, ANTLION_CHECK_FOR_UNBORROW, ANTLION_BURROW_WAIT,
            ANTLION_FIND_BURROW_IN_POINT, ANTLION_FIND_BURROW_OUT_POINT, ANTLION_BURROW, ANTLION_UNBURROW, ANTLION_VANISH,
            ANTLION_GET_THUMPER_ESCAPE_PATH, ANTLION_GET_PHYSICS_DANGER_ESCAPE_PATH,
        }

        readonly struct Task
        {
            public readonly TaskId id; public readonly float data; public readonly Act act; public readonly Sched sched;
            public Task(TaskId id, float data = 0) { this.id = id; this.data = data; act = Act.IDLE; sched = Sched.NONE; }
            public Task(TaskId id, Act act) { this.id = id; data = 0; this.act = act; sched = Sched.NONE; }
            public Task(TaskId id, Sched s) { this.id = id; data = 0; act = Act.IDLE; sched = s; }
        }

        class Schedule { public Task[] tasks; public Cond interrupts; }
        static Task T(TaskId id, float d = 0) => new Task(id, d);
        static Task T(TaskId id, Act a) => new Task(id, a);
        static Task T(TaskId id, Sched s) => new Task(id, s);

        const Cond IdleInterrupts = Cond.NEW_ENEMY | Cond.LIGHT_DAMAGE | Cond.HEAVY_DAMAGE | Cond.HEAR_DANGER | Cond.HEAR_COMBAT;

        static readonly Dictionary<Sched, Schedule> schedules = new()
        {
            [Sched.IDLE_STAND] = new() { tasks = new[] { T(TaskId.STOP_MOVING, 1), T(TaskId.SET_ACTIVITY, Act.IDLE), T(TaskId.WAIT, 5) }, interrupts = IdleInterrupts },
            [Sched.ALERT_STAND] = new() { tasks = new[] { T(TaskId.STOP_MOVING), T(TaskId.FACE_REASONABLE), T(TaskId.SET_ACTIVITY, Act.IDLE), T(TaskId.WAIT, 20), T(TaskId.SUGGEST_STATE_IDLE) }, interrupts = IdleInterrupts | Cond.SEE_ENEMY },
            [Sched.COMBAT_FACE] = new() { tasks = new[] { T(TaskId.STOP_MOVING), T(TaskId.SET_ACTIVITY, Act.IDLE), T(TaskId.FACE_ENEMY) }, interrupts = Cond.CAN_RANGE_ATTACK1 | Cond.CAN_MELEE_ATTACK1 | Cond.CAN_MELEE_ATTACK2 | Cond.NEW_ENEMY | Cond.ENEMY_DEAD },
            [Sched.CHASE_ENEMY] = new() { tasks = new[] { T(TaskId.STOP_MOVING), T(TaskId.SET_FAIL_SCHEDULE, Sched.CHASE_ENEMY_FAILED), T(TaskId.GET_CHASE_PATH_TO_ENEMY, 300), T(TaskId.RUN_PATH), T(TaskId.WAIT_FOR_MOVEMENT), T(TaskId.FACE_ENEMY) }, interrupts = Cond.NEW_ENEMY | Cond.ENEMY_DEAD | Cond.ENEMY_UNREACHABLE | Cond.CAN_RANGE_ATTACK1 | Cond.CAN_MELEE_ATTACK1 | Cond.CAN_MELEE_ATTACK2 | Cond.TOO_CLOSE_TO_ATTACK | Cond.TASK_FAILED | Cond.LOST_ENEMY },
            [Sched.CHASE_ENEMY_FAILED] = new() { tasks = new[] { T(TaskId.STOP_MOVING), T(TaskId.WAIT, 0.2f), T(TaskId.SET_FAIL_SCHEDULE, Sched.FAIL_TAKE_COVER), T(TaskId.FIND_COVER_FROM_ENEMY), T(TaskId.RUN_PATH), T(TaskId.WAIT_FOR_MOVEMENT), T(TaskId.FACE_ENEMY), T(TaskId.SET_ACTIVITY, Act.IDLE), T(TaskId.WAIT, 1) }, interrupts = Cond.NEW_ENEMY | Cond.ENEMY_DEAD | Cond.CAN_RANGE_ATTACK1 | Cond.CAN_MELEE_ATTACK1 | Cond.CAN_MELEE_ATTACK2 | Cond.HEAR_DANGER },
            [Sched.MELEE_ATTACK1] = new() { tasks = new[] { T(TaskId.STOP_MOVING), T(TaskId.FACE_ENEMY), T(TaskId.ANNOUNCE_ATTACK, 1), T(TaskId.MELEE_ATTACK1) }, interrupts = Cond.NEW_ENEMY | Cond.ENEMY_DEAD | Cond.LIGHT_DAMAGE | Cond.HEAVY_DAMAGE | Cond.ENEMY_OCCLUDED },
            [Sched.ESTABLISH_LINE_OF_FIRE] = new() { tasks = new[] { T(TaskId.SET_FAIL_SCHEDULE, Sched.ANTLION_WORKER_FLANK_RANDOM), T(TaskId.GET_PATH_TO_ENEMY_LOS), T(TaskId.RUN_PATH), T(TaskId.WAIT_FOR_MOVEMENT), T(TaskId.SET_SCHEDULE, Sched.COMBAT_FACE) }, interrupts = Cond.NEW_ENEMY | Cond.ENEMY_DEAD | Cond.LOST_ENEMY | Cond.CAN_RANGE_ATTACK1 | Cond.CAN_MELEE_ATTACK1 | Cond.CAN_MELEE_ATTACK2 | Cond.HEAR_DANGER },
            [Sched.FAIL_TAKE_COVER] = new() { tasks = new[] { T(TaskId.STOP_MOVING), T(TaskId.SET_ACTIVITY, Act.IDLE), T(TaskId.FACE_ENEMY), T(TaskId.WAIT, 1) }, interrupts = Cond.NEW_ENEMY | Cond.CAN_MELEE_ATTACK1 | Cond.CAN_MELEE_ATTACK2 },

            [Sched.ANTLION_JUMP] = new() { tasks = new[] { T(TaskId.STOP_MOVING), T(TaskId.ANTLION_FACE_JUMP), T(TaskId.PLAY_SEQUENCE, Act.JUMP_START), T(TaskId.ANTLION_JUMP) }, interrupts = Cond.TASK_FAILED },
            [Sched.ANTLION_WAIT_UNBORROW] = new() { tasks = new[] { T(TaskId.ANTLION_BURROW_WAIT), T(TaskId.SET_SCHEDULE, Sched.ANTLION_WAIT_FOR_CLEAR_UNBORROW) }, interrupts = Cond.TASK_FAILED },
            [Sched.ANTLION_BURROW_WAIT] = new() { tasks = new[] { T(TaskId.SET_FAIL_SCHEDULE, Sched.ANTLION_BURROW_WAIT), T(TaskId.ANTLION_BURROW_WAIT, 1), T(TaskId.ANTLION_FIND_BURROW_OUT_POINT, 1024), T(TaskId.SET_SCHEDULE, Sched.ANTLION_WAIT_FOR_CLEAR_UNBORROW) }, interrupts = Cond.TASK_FAILED },
            [Sched.ANTLION_BURROW_IN] = new() { tasks = new[] { T(TaskId.SET_FAIL_SCHEDULE, Sched.CHASE_ENEMY_FAILED), T(TaskId.ANTLION_BURROW), T(TaskId.PLAY_SEQUENCE, Act.BURROW_IN), T(TaskId.ANTLION_VANISH), T(TaskId.SET_SCHEDULE, Sched.ANTLION_BURROW_WAIT) }, interrupts = Cond.TASK_FAILED },
            [Sched.ANTLION_RUN_TO_BURROW_IN] = new() { tasks = new[] { T(TaskId.SET_FAIL_SCHEDULE, Sched.CHASE_ENEMY_FAILED), T(TaskId.SET_TOLERANCE_DISTANCE, 8), T(TaskId.ANTLION_FIND_BURROW_IN_POINT, 512), T(TaskId.RUN_PATH), T(TaskId.WAIT_FOR_MOVEMENT), T(TaskId.SET_SCHEDULE, Sched.ANTLION_BURROW_IN) }, interrupts = Cond.TASK_FAILED | Cond.CAN_MELEE_ATTACK1 | Cond.CAN_MELEE_ATTACK2 },
            [Sched.ANTLION_BURROW_OUT] = new() { tasks = new[] { T(TaskId.SET_FAIL_SCHEDULE, Sched.ANTLION_BURROW_WAIT), T(TaskId.ANTLION_UNBURROW), T(TaskId.PLAY_SEQUENCE, Act.BURROW_OUT) }, interrupts = Cond.TASK_FAILED },
            [Sched.ANTLION_WAIT_FOR_UNBORROW_TRIGGER] = new() { tasks = new[] { T(TaskId.ANTLION_WAIT_FOR_TRIGGER) }, interrupts = Cond.TASK_FAILED },
            [Sched.ANTLION_WAIT_FOR_CLEAR_UNBORROW] = new() { tasks = new[] { T(TaskId.SET_FAIL_SCHEDULE, Sched.ANTLION_BURROW_WAIT), T(TaskId.ANTLION_CHECK_FOR_UNBORROW, 1), T(TaskId.SET_SCHEDULE, Sched.ANTLION_BURROW_OUT) }, interrupts = Cond.TASK_FAILED },
            [Sched.ANTLION_FLEE_THUMPER] = new() { tasks = new[] { T(TaskId.SET_FAIL_SCHEDULE, Sched.IDLE_STAND), T(TaskId.ANTLION_GET_THUMPER_ESCAPE_PATH), T(TaskId.RUN_PATH), T(TaskId.WAIT_FOR_MOVEMENT), T(TaskId.STOP_MOVING), T(TaskId.PLAY_SEQUENCE, Act.DISTRACT_ARRIVED) }, interrupts = Cond.TASK_FAILED | Cond.ANTLION_FLIPPED },
            [Sched.ANTLION_CHASE_BUGBAIT] = new() { tasks = new[] { T(TaskId.STOP_MOVING), T(TaskId.ANTLION_GET_PATH_TO_BUGBAIT), T(TaskId.RUN_PATH), T(TaskId.WAIT_FOR_MOVEMENT), T(TaskId.STOP_MOVING), T(TaskId.ANTLION_FACE_BUGBAIT) }, interrupts = Cond.CAN_MELEE_ATTACK1 | Cond.SEE_ENEMY | Cond.LIGHT_DAMAGE | Cond.HEAVY_DAMAGE },
            [Sched.ANTLION_ZAP_FLIP] = new() { tasks = new[] { T(TaskId.STOP_MOVING), T(TaskId.RESET_ACTIVITY), T(TaskId.PLAY_SEQUENCE, Act.ZAP_FLIP) }, interrupts = Cond.TASK_FAILED },
            [Sched.ANTLION_FLIP] = new() { tasks = new[] { T(TaskId.STOP_MOVING), T(TaskId.RESET_ACTIVITY), T(TaskId.PLAY_SEQUENCE, Act.FLIP) }, interrupts = Cond.TASK_FAILED },
            [Sched.ANTLION_DISMOUNT_NPC] = new() { tasks = new[] { T(TaskId.STOP_MOVING), T(TaskId.ANTLION_DISMOUNT_NPC) }, interrupts = Cond.None },
            [Sched.ANTLION_RUN_TO_FOLLOW_GOAL] = new() { tasks = new[] { T(TaskId.SET_TOLERANCE_DISTANCE, 128), T(TaskId.GET_PATH_TO_SAVEPOSITION), T(TaskId.RUN_PATH), T(TaskId.WAIT_FOR_MOVEMENT) }, interrupts = Cond.NEW_ENEMY | Cond.HEAVY_DAMAGE | Cond.ANTLION_CAN_JUMP | Cond.ANTLION_FOLLOW_TARGET_TOO_FAR },
            [Sched.ANTLION_BUGBAIT_IDLE_STAND] = new() { tasks = new[] { T(TaskId.STOP_MOVING), T(TaskId.FACE_PLAYER), T(TaskId.SET_ACTIVITY, Act.IDLE), T(TaskId.WAIT, 2) }, interrupts = Cond.NEW_ENEMY | Cond.HEAVY_DAMAGE | Cond.LIGHT_DAMAGE | Cond.HEAR_DANGER | Cond.HEAR_COMBAT | Cond.ANTLION_CAN_JUMP | Cond.ANTLION_FOLLOW_TARGET_TOO_FAR },
            [Sched.ANTLION_BURROW_AWAY] = new() { tasks = new[] { T(TaskId.STOP_MOVING), T(TaskId.ANTLION_BURROW), T(TaskId.PLAY_SEQUENCE, Act.BURROW_IN), T(TaskId.ANTLION_VANISH, 1) }, interrupts = Cond.None },
            [Sched.ANTLION_FLEE_PHYSICS_DANGER] = new() { tasks = new[] { T(TaskId.SET_FAIL_SCHEDULE, Sched.CHASE_ENEMY), T(TaskId.ANTLION_GET_PHYSICS_DANGER_ESCAPE_PATH, 1024), T(TaskId.RUN_PATH), T(TaskId.WAIT_FOR_MOVEMENT), T(TaskId.STOP_MOVING) }, interrupts = Cond.TASK_FAILED },
            [Sched.ANTLION_POUNCE] = new() { tasks = new[] { T(TaskId.STOP_MOVING), T(TaskId.FACE_ENEMY), T(TaskId.ANNOUNCE_ATTACK, 1), T(TaskId.RESET_ACTIVITY), T(TaskId.PLAY_SEQUENCE, Act.POUNCE) }, interrupts = Cond.TASK_FAILED },
            [Sched.ANTLION_POUNCE_MOVING] = new() { tasks = new[] { T(TaskId.STOP_MOVING), T(TaskId.FACE_ENEMY), T(TaskId.ANNOUNCE_ATTACK, 1), T(TaskId.RESET_ACTIVITY), T(TaskId.PLAY_SEQUENCE, Act.POUNCE_MOVING) }, interrupts = Cond.TASK_FAILED },
            [Sched.ANTLION_DROWN] = new() { tasks = new[] { T(TaskId.SET_ACTIVITY, Act.DROWN), T(TaskId.ANTLION_DROWN) }, interrupts = Cond.None },
            [Sched.ANTLION_WORKER_RANGE_ATTACK1] = new() { tasks = new[] { T(TaskId.STOP_MOVING), T(TaskId.FACE_ENEMY), T(TaskId.ANNOUNCE_ATTACK, 1), T(TaskId.RANGE_ATTACK1) }, interrupts = Cond.TASK_FAILED | Cond.NEW_ENEMY | Cond.ENEMY_DEAD },
            [Sched.ANTLION_WORKER_FLANK_RANDOM] = new() { tasks = new[] { T(TaskId.SET_FAIL_SCHEDULE, Sched.ANTLION_WORKER_RUN_RANDOM), T(TaskId.SET_TOLERANCE_DISTANCE, 48), T(TaskId.GET_FLANK_ARC_PATH_TO_ENEMY_LOS, 30), T(TaskId.RUN_PATH), T(TaskId.WAIT_FOR_MOVEMENT) }, interrupts = Cond.TASK_FAILED | Cond.HEAVY_DAMAGE | Cond.ANTLION_SQUADMATE_KILLED | Cond.CAN_RANGE_ATTACK1 | Cond.CAN_MELEE_ATTACK1 },
            [Sched.ANTLION_WORKER_RUN_RANDOM] = new() { tasks = new[] { T(TaskId.SET_FAIL_SCHEDULE, Sched.ANTLION_TAKE_COVER_FROM_ENEMY), T(TaskId.SET_TOLERANCE_DISTANCE, 48), T(TaskId.GET_PATH_TO_RANDOM_NODE, 128), T(TaskId.RUN_PATH), T(TaskId.WAIT_FOR_MOVEMENT) }, interrupts = Cond.TASK_FAILED | Cond.CAN_RANGE_ATTACK1 },
            [Sched.ANTLION_TAKE_COVER_FROM_ENEMY] = new() { tasks = new[] { T(TaskId.SET_FAIL_SCHEDULE, Sched.FAIL_TAKE_COVER), T(TaskId.FIND_COVER_FROM_ENEMY), T(TaskId.RUN_PATH), T(TaskId.WAIT_FOR_MOVEMENT), T(TaskId.STOP_MOVING) }, interrupts = Cond.TASK_FAILED | Cond.NEW_ENEMY },
            [Sched.ANTLION_TAKE_COVER_FROM_SAVEPOSITION] = new() { tasks = new[] { T(TaskId.SET_FAIL_SCHEDULE, Sched.FAIL_TAKE_COVER), T(TaskId.ANTLION_FIND_COVER_FROM_SAVEPOSITION), T(TaskId.RUN_PATH), T(TaskId.WAIT_FOR_MOVEMENT), T(TaskId.STOP_MOVING) }, interrupts = Cond.TASK_FAILED | Cond.NEW_ENEMY },
            [Sched.POSSESSED] = new() { tasks = new[] { T(TaskId.WAIT, 1e9f) }, interrupts = Cond.None },
        };

        Sched m_CurSchedule = Sched.NONE;
        Sched m_failSchedule = Sched.NONE;
        int m_iTask;
        bool m_bTaskStarted, m_bTaskComplete, m_bTaskFailed;
        float m_flWaitFinished;
        float m_flToleranceHU = 24;

        bool IsCurSchedule(Sched s) => m_CurSchedule == s;

        void SetSchedule(Sched s)
        {
            m_CurSchedule = TranslateSchedule(s);
            m_failSchedule = Sched.NONE;
            m_iTask = 0;
            m_bTaskStarted = false;
            m_flToleranceHU = 24;
            ClearCondition(Cond.TASK_FAILED);
        }

        void ClearSchedule()
        {
            if (m_bMoving) ClearGoal();
            m_CurSchedule = Sched.NONE;
        }

        void TaskComplete() => m_bTaskComplete = true;
        void TaskFail(string why)
        {
            m_bTaskFailed = true;
            SetCondition(Cond.TASK_FAILED);
            Log.Chatty($"antlion task failed: {why}");
        }

        Cond CustomInterrupts()
        {
            Cond c = Cond.None;
            if (IsCurSchedule(Sched.CHASE_ENEMY)) c |= Cond.ANTLION_CAN_JUMP | Cond.ENEMY_UNREACHABLE;
            if (!IsCurSchedule(Sched.ANTLION_DROWN)) c |= Cond.ANTLION_IN_WATER;
            if (!IsCurSchedule(Sched.ANTLION_FLEE_THUMPER) && !IsCurSchedule(Sched.ANTLION_FLEE_PHYSICS_DANGER) && !IsCurSchedule(Sched.ANTLION_BURROW_IN) &&
                !IsCurSchedule(Sched.ANTLION_WAIT_UNBORROW) && !IsCurSchedule(Sched.ANTLION_BURROW_OUT) && !IsCurSchedule(Sched.ANTLION_BURROW_WAIT) &&
                !IsCurSchedule(Sched.ANTLION_WAIT_FOR_UNBORROW_TRIGGER) && !IsCurSchedule(Sched.ANTLION_WAIT_FOR_CLEAR_UNBORROW) &&
                !IsCurSchedule(Sched.ANTLION_JUMP) && !IsCurSchedule(Sched.ANTLION_FLIP) && !IsCurSchedule(Sched.ANTLION_DISMOUNT_NPC) && m_bOnGround)
            {
                if (!m_hEnemy) c |= Cond.HEAR_PHYSICS_DANGER;
                c |= Cond.HEAR_THUMPER | Cond.HEAR_BUGBAIT | Cond.ANTLION_FLIPPED | Cond.ANTLION_CAN_JUMP_AT_TARGET | Cond.ANTLION_ON_NPC;
            }
            if (m_bBurrowed || IsCurSchedule(Sched.ANTLION_DROWN) || IsCurSchedule(Sched.ANTLION_BURROW_AWAY)) c &= ~Cond.ANTLION_IN_WATER;
            return c;
        }

        bool InterruptsCurSchedule(Cond c)
        {
            if (m_CurSchedule == Sched.NONE) return true;
            return ((schedules[m_CurSchedule].interrupts | CustomInterrupts()) & c) != 0;
        }

        void MaintainSchedule()
        {
            for (int guard = 0; guard < 8; guard++)
            {
                if (m_CurSchedule != Sched.NONE)
                {
                    var interrupts = schedules[m_CurSchedule].interrupts | CustomInterrupts();
                    if ((m_Conditions & interrupts & ~Cond.TASK_FAILED) != 0) ClearSchedule();
                }

                if (m_CurSchedule == Sched.NONE)
                {
                    SetSchedule(SelectSchedule());
                    ClearCondition(Cond.LIGHT_DAMAGE | Cond.HEAVY_DAMAGE | Cond.NEW_ENEMY | Cond.ENEMY_DEAD | Cond.LOST_ENEMY | Cond.ENEMY_UNREACHABLE);
                }

                var sched = schedules[m_CurSchedule];
                if (m_iTask >= sched.tasks.Length) { ClearSchedule(); continue; }

                var task = sched.tasks[m_iTask];
                if (!m_bTaskStarted)
                {
                    m_bTaskStarted = true;
                    m_bTaskComplete = m_bTaskFailed = false;
                    var before = m_CurSchedule;
                    StartTask(task);
                    if (m_CurSchedule != before) continue;
                }
                if (!m_bTaskComplete && !m_bTaskFailed) RunTask(task);

                if (m_bTaskFailed)
                {
                    var fail = SelectFailSchedule(m_CurSchedule, m_failSchedule);
                    ClearSchedule();
                    if (fail != Sched.NONE) SetSchedule(fail);
                    return;
                }
                if (m_bTaskComplete)
                {
                    m_iTask++;
                    m_bTaskStarted = false;
                    if (m_iTask >= sched.tasks.Length) { ClearSchedule(); return; }
                    continue;
                }
                return;
            }
        }

        Sched SelectFailSchedule(Sched failedSchedule, Sched failSchedule)
        {
            if (failedSchedule == Sched.ESTABLISH_LINE_OF_FIRE) return Sched.ANTLION_WORKER_FLANK_RANDOM;
            if (failSchedule != Sched.NONE) return failSchedule;
            return m_hEnemy ? Sched.CHASE_ENEMY_FAILED : Sched.IDLE_STAND;
        }

        Sched TranslateSchedule(Sched scheduleType)
        {
            if (m_bAllied && (scheduleType == Sched.IDLE_STAND || scheduleType == Sched.ALERT_STAND))
                return Sched.ANTLION_BUGBAIT_IDLE_STAND;
            return scheduleType;
        }

        Sched SelectSchedule()
        {
            if (isBeingMindControlled) return Sched.POSSESSED;
            m_bDontExplode = false;

            if (m_bStartBurrowed) return Sched.ANTLION_WAIT_FOR_UNBORROW_TRIGGER;


            if (HasCondition(Cond.ANTLION_FLIPPED))
            {
                ClearCondition(Cond.ANTLION_FLIPPED);
                if (m_flZapDuration > Time.time) return Sched.ANTLION_ZAP_FLIP;
                return Sched.ANTLION_FLIP;
            }

            if (HasCondition(Cond.ANTLION_IN_WATER)) return Sched.ANTLION_DROWN;

            if (HasCondition(Cond.HEAR_THUMPER) && GetLoudestSoundOfType(SoundType.Thumper, out _))
            {
                PainSound();
                ClearCondition(Cond.HEAR_THUMPER);
                return Sched.ANTLION_FLEE_THUMPER;
            }

            if (HasCondition(Cond.HEAR_PHYSICS_DANGER))
            {
                PainSound();
                return Sched.ANTLION_FLEE_PHYSICS_DANGER;
            }

            if (HasCondition(Cond.ANTLION_ON_NPC)) return Sched.ANTLION_DISMOUNT_NPC;

            if (HasCondition(Cond.ANTLION_CAN_JUMP_AT_TARGET))
            {
                ClearCondition(Cond.ANTLION_CAN_JUMP_AT_TARGET);
                return Sched.ANTLION_JUMP;
            }

            if (HasCondition(Cond.HEAR_BUGBAIT) && !m_bIgnoreBugbait)
            {
                if (m_flNextAcknowledgeTime < Time.time)
                {
                    EmitSound("NPC_Antlion.Distracted");
                    m_flNextAcknowledgeTime = Time.time + 1.0f;
                }
                m_flIdleDelay = Time.time + 4.0f;

                if (m_bHasHeardSound)
                {
                    Transform pNewEnemy = null;
                    foreach (var npc in TargetableNPCs)
                    {
                        if (!npc || npc.IsDead || npc == this) continue;
                        if ((npc.transform.position - m_vecHeardSound).magnitude / HU > bugbait_radius.GetInt()) continue;
                        if (IRelationType(npc.transform) == Disposition_t.D_HT && (pNewEnemy == null || Random.Range(0, 2) == 1))
                            pNewEnemy = npc.transform;
                    }
                    if (pNewEnemy) SetEnemy(pNewEnemy);
                    ClearCondition(Cond.HEAR_BUGBAIT);
                    return Sched.ANTLION_CHASE_BUGBAIT;
                }
            }

            switch (m_NPCState)
            {
                case State.NPC_STATE_COMBAT:
                    if (isWorker)
                    {
                        if (HasCondition(Cond.CAN_MELEE_ATTACK1)) return Sched.MELEE_ATTACK1;
                        if (HasCondition(Cond.CAN_MELEE_ATTACK2))
                        {
                            m_flPounceTime = Time.time + 1.5f;
                            return m_bLeapAttack ? Sched.ANTLION_POUNCE_MOVING : Sched.ANTLION_POUNCE;
                        }
                        if (HasCondition(Cond.ANTLION_SQUADMATE_KILLED))
                        {
                            SetNextAttack(Time.time + Random.Range(2.0f, 4.0f));
                            ClearCondition(Cond.ANTLION_SQUADMATE_KILLED);
                            return Sched.ANTLION_TAKE_COVER_FROM_ENEMY;
                        }
                        if (HasCondition(Cond.HEAVY_DAMAGE))
                        {
                            SetNextAttack(Time.time + Random.Range(2.0f, 4.0f));
                            return Sched.ANTLION_TAKE_COVER_FROM_ENEMY;
                        }
                        if (HasCondition(Cond.CAN_RANGE_ATTACK1) && OccupyStrategySlot())
                        {
                            EmitSound("NPC_Antlion.PoisonBurstScream");
                            SetNextAttack(Time.time + Random.Range(0.5f, 2.5f));
                            if (m_hEnemy) m_vSavePosition = BodyTargetOf(m_hEnemy);
                            return Sched.ANTLION_WORKER_RANGE_ATTACK1;
                        }
                        if (HasCondition(Cond.TOO_CLOSE_TO_ATTACK) || HasCondition(Cond.ENEMY_OCCLUDED)) return Sched.ESTABLISH_LINE_OF_FIRE;
                        if (HasCondition(Cond.WEAPON_SIGHT_OCCLUDED)) return Sched.ESTABLISH_LINE_OF_FIRE;
                        if (!HasCondition(Cond.BEHIND_ENEMY)) return Sched.ANTLION_WORKER_FLANK_RANDOM;
                        return Sched.COMBAT_FACE;
                    }
                    else
                    {
                        if (HasCondition(Cond.CAN_MELEE_ATTACK2))
                        {
                            m_flPounceTime = Time.time + 1.5f;
                            return m_bLeapAttack ? Sched.ANTLION_POUNCE_MOVING : Sched.ANTLION_POUNCE;
                        }
                        if (HasCondition(Cond.ANTLION_CAN_JUMP)) return Sched.ANTLION_JUMP;
                    }
                    break;

                default:
                {
                    var moveSched = ChooseMoveSchedule();
                    if (moveSched != Sched.NONE) return moveSched;

                    if (!m_hEnemy && (HasCondition(Cond.LIGHT_DAMAGE) || HasCondition(Cond.HEAVY_DAMAGE)))
                    {
                        Vector3 vecEnemyLKP = m_vecEnemyLKP != Vector3.zero && Time.time - m_flEnemyLastSeen < 10f
                            ? m_vecEnemyLKP : WorldSpaceCenter() + m_vecAttackDir * 128 * HU;
                        if (FInViewCone(vecEnemyLKP))
                        {
                            m_vSavePosition = vecEnemyLKP;
                            return Sched.ANTLION_TAKE_COVER_FROM_SAVEPOSITION;
                        }
                    }
                    break;
                }
            }

            return BaseSelectSchedule();
        }

        Sched BaseSelectSchedule()
        {
            switch (m_NPCState)
            {
                case State.NPC_STATE_COMBAT:
                    if (HasCondition(Cond.CAN_RANGE_ATTACK1)) return Sched.ANTLION_WORKER_RANGE_ATTACK1;
                    if (HasCondition(Cond.CAN_MELEE_ATTACK1)) return Sched.MELEE_ATTACK1;
                    if (HasCondition(Cond.NOT_FACING_ATTACK) && HasCondition(Cond.SEE_ENEMY)) return Sched.COMBAT_FACE;
                    return Sched.CHASE_ENEMY;
                case State.NPC_STATE_ALERT:
                    return Sched.ALERT_STAND;
                default:
                    return Sched.IDLE_STAND;
            }
        }

        Sched ChooseMoveSchedule()
        {
            if (!m_bAllied || !GlobalGorillaTransform) return Sched.NONE;
            float flDistance = (GlobalGorillaTransform.position - transform.position).magnitude / HU;
            if (flDistance > 1500 * 2.0f && !FVisible(EyePosition(), GlobalGorillaTransform)) return Sched.ANTLION_BURROW_AWAY;
            if (flDistance > 256)
            {
                m_vSavePosition = GlobalGorillaTransform.position;
                return Sched.ANTLION_RUN_TO_FOLLOW_GOAL;
            }
            return Sched.NONE;
        }


        void StartTask(Task pTask)
        {
            switch (pTask.id)
            {
                case TaskId.STOP_MOVING:
                    ClearGoal();
                    if (pTask.data != 0 || IsLocomotion(m_Activity)) SetActivity(Act.IDLE);
                    TaskComplete();
                    break;
                case TaskId.WAIT:
                    m_flWaitFinished = Time.time + pTask.data;
                    break;
                case TaskId.SET_ACTIVITY:
                    SetActivity(pTask.act);
                    TaskComplete();
                    break;
                case TaskId.RESET_ACTIVITY:
                    ResetActivity();
                    TaskComplete();
                    break;
                case TaskId.PLAY_SEQUENCE:
                    SetActivity(pTask.act, true);
                    break;
                case TaskId.FACE_ENEMY:
                    if (!m_hEnemy) { TaskComplete(); break; }
                    SetIdealYawToTarget(m_hEnemy.position);
                    break;
                case TaskId.FACE_PLAYER:
                    if (GlobalGorillaTransform) SetIdealYawToTarget(GlobalGorillaTransform.position);
                    break;
                case TaskId.FACE_REASONABLE:
                    m_bHasIdealYaw = false;
                    TaskComplete();
                    break;
                case TaskId.ANNOUNCE_ATTACK:
                    EmitSound("NPC_Antlion.MeleeAttackSingle");
                    TaskComplete();
                    break;
                case TaskId.MELEE_ATTACK1:
                    SetActivity(Act.MELEE_ATTACK1, true);
                    break;
                case TaskId.RANGE_ATTACK1:
                    SetActivity(isWorker ? Act.RANGE_ATTACK1 : Act.MELEE_ATTACK1, true);
                    break;
                case TaskId.SET_FAIL_SCHEDULE:
                    m_failSchedule = pTask.sched;
                    TaskComplete();
                    break;
                case TaskId.SET_SCHEDULE:
                {
                    var s = pTask.sched;
                    SetSchedule(s);
                    break;
                }
                case TaskId.SET_TOLERANCE_DISTANCE:
                    m_flToleranceHU = pTask.data;
                    TaskComplete();
                    break;
                case TaskId.SUGGEST_STATE_IDLE:
                    SetIdealState(State.NPC_STATE_IDLE);
                    TaskComplete();
                    break;

                case TaskId.GET_CHASE_PATH_TO_ENEMY:
                {
                    if (!m_hEnemy) { TaskFail("FAIL_NO_ENEMY"); break; }
                    Vector3 goal = SeenEnemyWithinTime(1f) ? m_hEnemy.position : m_vecEnemyLKP;
                    if (SetGoal(goal, m_flToleranceHU, Act.RUN)) TaskComplete();
                    else { SetCondition(Cond.ENEMY_UNREACHABLE); TaskFail("FAIL_NO_ROUTE"); }
                    break;
                }
                case TaskId.GET_PATH_TO_ENEMY_LOS:
                    if (!m_hEnemy) { TaskFail("FAIL_NO_ENEMY"); break; }
                    if (FindLosPosition(0, out var los) && SetGoal(los, m_flToleranceHU, Act.RUN)) TaskComplete();
                    else TaskFail("FAIL_NO_SHOOT");
                    break;
                case TaskId.GET_FLANK_ARC_PATH_TO_ENEMY_LOS:
                    if (!m_hEnemy) { TaskFail("FAIL_NO_ENEMY"); break; }
                    if (FindLosPosition(pTask.data, out var flank) && SetGoal(flank, m_flToleranceHU, Act.RUN)) TaskComplete();
                    else TaskFail("FAIL_NO_SHOOT");
                    break;
                case TaskId.GET_PATH_TO_RANDOM_NODE:
                {
                    bool ok = false;
                    for (int i = 0; i < 8 && !ok; i++)
                    {
                        Vector2 c = Random.insideUnitCircle * pTask.data * 4 * HU;
                        ok = SetGoal(transform.position + new Vector3(c.x, 0, c.y), m_flToleranceHU, Act.RUN);
                    }
                    if (ok) TaskComplete(); else TaskFail("FAIL_NO_REACHABLE_NODE");
                    break;
                }
                case TaskId.GET_PATH_TO_SAVEPOSITION:
                    if (SetGoal(m_vSavePosition, m_flToleranceHU, Act.RUN)) TaskComplete();
                    else TaskFail("FAIL_NO_ROUTE");
                    break;
                case TaskId.FIND_COVER_FROM_ENEMY:
                    if (!m_hEnemy) { TaskFail("FAIL_NO_ENEMY"); break; }
                    if (FindCoverPos(TargetCenter(m_hEnemy), out var cover) && SetGoal(cover, AIN_HULL_TOLERANCE, Act.RUN)) TaskComplete();
                    else TaskFail("FAIL_NO_COVER");
                    break;
                case TaskId.RUN_PATH:
                    RunPath();
                    TaskComplete();
                    break;
                case TaskId.WAIT_FOR_MOVEMENT:
                    if (!m_bMoving) { TaskComplete(); break; }
                    break;

                case TaskId.ANTLION_FIND_COVER_FROM_SAVEPOSITION:
                    if (FindCoverPos(m_vSavePosition + Vector3.up * 24 * HU, out var coverPos) && SetGoal(coverPos, AIN_HULL_TOLERANCE, Act.RUN))
                    {
                        m_flMoveWaitFinished = Time.time + pTask.data;
                        TaskComplete();
                    }
                    else TaskFail("FAIL_NO_COVER");
                    break;
                case TaskId.ANTLION_FACE_JUMP:
                    break;
                case TaskId.ANTLION_DROWN:
                    m_vecAbsVelocity = Vector3.zero;
                    m_flTimeDrownSplash = Time.time + Random.Range(0, 0.5f);
                    m_flTimeDrown = Time.time + 4;
                    break;
                case TaskId.ANTLION_DISMOUNT_NPC:
                    if (HasCondition(Cond.ANTLION_ON_NPC))
                    {
                        Vector3 vecJumpDir = transform.forward;
                        SetGroundEntity(false);
                        transform.position += Vector3.up * HU;
                        m_vecAbsVelocity = vecJumpDir * -200 + Vector3.up * 100;
                        ResetActivity();
                        SetActivity(Act.FLIP, true);
                    }
                    else TaskComplete();
                    break;
                case TaskId.ANTLION_FACE_BUGBAIT:
                    if (!m_bHasHeardSound) { TaskFail("No remembered bug bait sound to run to!"); return; }
                    SetIdealYawToTarget(m_vecHeardSound);
                    break;
                case TaskId.ANTLION_GET_PATH_TO_BUGBAIT:
                {
                    if (!m_bHasHeardSound) { TaskFail("No remembered bug bait sound to run to!"); return; }
                    if (FindChasePosition(m_vecHeardSound, out var goalPos))
                    {
                        if (SetGoal(goalPos, ANTLION_BUGBAIT_NAV_TOLERANCE, Act.RUN_AGITATED) ||
                            SetGoal(m_vecHeardSound, ANTLION_BUGBAIT_NAV_TOLERANCE, Act.RUN_AGITATED))
                        {
                            ClearCondition(Cond.TASK_FAILED);
                            TaskComplete();
                            return;
                        }
                    }
                    TaskFail("Antlion failed to find path to bugbait position");
                    break;
                }
                case TaskId.ANTLION_WAIT_FOR_TRIGGER:
                    m_flIdleDelay = Time.time + 1.0f;
                    break;
                case TaskId.ANTLION_JUMP:
                    if (!m_bOnGround) SetActivity(Act.GLIDE);
                    if (CheckLanding()) TaskComplete();
                    break;
                case TaskId.ANTLION_CHECK_FOR_UNBORROW:
                    m_iUnBurrowAttempts = 0;
                    if (ValidBurrowPoint(transform.position))
                    {
                        m_bGag = false;
                        SetSolid(true);
                        TaskComplete();
                    }
                    break;
                case TaskId.ANTLION_BURROW_WAIT:
                    if (pTask.data == 1.0f) m_flBurrowTime = Time.time + Random.Range(1f, 6f);
                    break;
                case TaskId.ANTLION_FIND_BURROW_IN_POINT:
                    if (!FindBurrow(transform.position, pTask.data, true)) TaskFail("TASK_ANTLION_FIND_BURROW_IN_POINT: Unable to find burrow in position");
                    else TaskComplete();
                    break;
                case TaskId.ANTLION_FIND_BURROW_OUT_POINT:
                    if (!FindBurrow(transform.position, pTask.data, false)) TaskFail("TASK_ANTLION_FIND_BURROW_OUT_POINT: Unable to find burrow out position");
                    else TaskComplete();
                    break;
                case TaskId.ANTLION_BURROW:
                    Burrow();
                    TaskComplete();
                    break;
                case TaskId.ANTLION_UNBURROW:
                    Unburrow();
                    TaskComplete();
                    break;
                case TaskId.ANTLION_VANISH:
                    SetBurrowedVisible(false);
                    m_bNoTarget = true;
                    m_bGag = true;
                    if (pTask.data != 0)
                    {
                        allAntlions.Remove(this);
                        Destroy(gameObject, 0.1f);
                    }
                    TaskComplete();
                    break;
                case TaskId.ANTLION_GET_THUMPER_ESCAPE_PATH:
                    if (GetPathToSoundFleePoint(SoundType.Thumper)) TaskComplete();
                    else TaskFail("FAIL_NO_REACHABLE_NODE");
                    break;
                case TaskId.ANTLION_GET_PHYSICS_DANGER_ESCAPE_PATH:
                    if (GetPathToSoundFleePoint(SoundType.PhysicsDanger)) TaskComplete();
                    else TaskFail("FAIL_NO_REACHABLE_NODE");
                    break;
            }
        }

        const float AIN_HULL_TOLERANCE = 24f;

        void RunTask(Task pTask)
        {
            if (m_bOnGround) m_bHasDoneAirAttack = false;

            switch (pTask.id)
            {
                case TaskId.WAIT:
                    if (Time.time >= m_flWaitFinished) TaskComplete();
                    break;
                case TaskId.PLAY_SEQUENCE:
                case TaskId.MELEE_ATTACK1:
                case TaskId.RANGE_ATTACK1:
                    if (m_Activity == Act.FLIP && !m_bOnGround) break;
                    if (IsActivityFinished())
                    {
                        if (pTask.id != TaskId.PLAY_SEQUENCE) SetActivity(Act.IDLE);
                        TaskComplete();
                    }
                    break;
                case TaskId.FACE_ENEMY:
                    if (!m_hEnemy) { TaskComplete(); break; }
                    SetIdealYawToTarget(m_hEnemy.position);
                    if (DeltaIdealYaw() < 10f) { m_bHasIdealYaw = false; TaskComplete(); }
                    break;
                case TaskId.FACE_PLAYER:
                    if (!GlobalGorillaTransform) { TaskComplete(); break; }
                    SetIdealYawToTarget(GlobalGorillaTransform.position);
                    if (DeltaIdealYaw() < 10f) { m_bHasIdealYaw = false; TaskComplete(); }
                    break;
                case TaskId.WAIT_FOR_MOVEMENT:
                    if (!m_bMoving) { TaskComplete(); break; }
                    UpdateMoveFacing();
                    if (GoalReached())
                    {
                        ClearGoal();
                        if (m_ArrivalActivity.HasValue) SetActivity(m_ArrivalActivity.Value, true);
                        else SetActivity(Act.IDLE);
                        if (m_vecArrivalDirection.HasValue) SetIdealYawToTarget(transform.position + m_vecArrivalDirection.Value);
                        TaskComplete();
                    }
                    else if (AgentReady() && !agent.pathPending && agent.pathStatus == NavMeshPathStatus.PathInvalid)
                    {
                        ClearGoal();
                        TaskFail("FAIL_NO_ROUTE");
                    }
                    break;

                case TaskId.ANTLION_FACE_JUMP:
                {
                    Vector3 jumpDir = m_vecSavedJump; jumpDir.y = 0;
                    if (jumpDir.sqrMagnitude > 1e-6f) SetIdealYawToTarget(transform.position + jumpDir);
                    if (DeltaIdealYaw() < 2) { m_bHasIdealYaw = false; TaskComplete(); }
                    break;
                }
                case TaskId.ANTLION_DROWN:
                    if (Time.time > m_flTimeDrownSplash)
                    {
                        if (GetWaterSurface(out float flWaterZ))
                            WaterEffects.Splash(new Vector3(transform.position.x, flWaterZ, transform.position.z), Random.Range(12f, 16f));
                        m_flTimeDrownSplash = Time.time + Random.Range(0.5f, 2.5f);
                    }
                    if (Time.time > m_flTimeDrown)
                    {
                        m_bDontExplode = true;
                        TakeDamage(currentHealth + 1, DamageType.Drown);
                        TaskComplete();
                    }
                    break;
                case TaskId.ANTLION_DISMOUNT_NPC:
                    if (m_bOnGround)
                    {
                        if (HasCondition(Cond.ANTLION_ON_NPC))
                        {
                            SetGroundEntity(false);
                            transform.position += Vector3.up * HU;
                            Vector3 vecRandom = new Vector3(Random.Range(-250f, 250f), Random.Range(100f, 200f), Random.Range(-250f, 250f));
                            m_vecAbsVelocity = vecRandom;
                            ResetActivity();
                            SetActivity(Act.FLIP, true);
                        }
                        else if (IsActivityFinished()) TaskComplete();
                    }
                    break;
                case TaskId.ANTLION_FACE_BUGBAIT:
                    if (!m_bHasHeardSound) { TaskFail("No remembered bug bait sound to run to!"); return; }
                    SetIdealYawToTarget(m_vecHeardSound);
                    if (FacingIdeal() || DeltaIdealYaw() < 10f) { m_bHasIdealYaw = false; TaskComplete(); }
                    break;
                case TaskId.ANTLION_WAIT_FOR_TRIGGER:
                    if (m_flIdleDelay > Time.time) return;
                    if (m_bStartBurrowed) return;
                    TaskComplete();
                    break;
                case TaskId.ANTLION_JUMP:
                    if (!m_bOnGround && m_Activity != Act.GLIDE && m_Activity != Act.LAND) SetActivity(Act.GLIDE);
                    if (CheckLanding()) TaskComplete();
                    break;
                case TaskId.ANTLION_CHECK_FOR_UNBORROW:
                    if (m_flBurrowTime > Time.time) return;
                    if (ValidBurrowPoint(transform.position))
                    {
                        m_bGag = false;
                        SetSolid(true);
                        TaskComplete();
                        return;
                    }
                    m_flBurrowTime = Time.time + Random.Range(0.5f, 1.0f);
                    m_iUnBurrowAttempts++;
                    if (m_iUnBurrowAttempts >= 10)
                    {
                        m_bDontExplode = true;
                        m_bNoDamage = false;
                        TakeDamage(currentHealth + 1, DamageType.Normal);
                    }
                    break;
                case TaskId.ANTLION_BURROW_WAIT:
                    if (m_flBurrowTime < Time.time) TaskComplete();
                    break;
            }
        }

        void UpdateMoveFacing()
        {
            m_vecFacingTarget = null;
            if (isWorker && m_hEnemy)
            {
                m_vecFacingTarget = TargetCenter(m_hEnemy);
                m_flFacingWeightUntil = Time.time + 0.2f;
                return;
            }
            if (IsCurSchedule(Sched.ANTLION_FLEE_THUMPER))
            {
                if (GetLoudestSoundOfType(SoundType.Thumper, out var s)) { m_vecFacingTarget = s.origin; m_flFacingWeightUntil = Time.time + 0.5f; }
            }
            else if (m_hEnemy && m_MovementActivity == Act.RUN && (m_vecEnemyLKP - transform.position).magnitude / HU < 512)
            {
                m_vecFacingTarget = m_vecEnemyLKP;
                m_flFacingWeightUntil = Time.time + 0.2f;
            }
        }


        bool FindChasePosition(Vector3 targetPos, out Vector3 result)
        {
            Vector3 runDir = targetPos - transform.position; runDir.y = 0;
            runDir = runDir.sqrMagnitude > 1e-6f ? runDir.normalized : transform.forward;
            Vector3 vRight = Vector3.Cross(Vector3.up, runDir);
            for (int i = 0; i < 3; i++)
            {
                result = targetPos;
                result += -runDir * Random.Range(64, 129) * HU;
                result += vRight * Random.Range(-128, 129) * HU;
                if (GetGroundPosition(result, out result)) return true;
            }
            result = targetPos;
            return false;
        }

        bool GetGroundPosition(Vector3 testPos, out Vector3 result)
        {
            result = testPos;
            float r = HULL_WIDTH * 0.5f * HU;
            if (Physics.CheckSphere(testPos + Vector3.up * (r + 2 * HU), r, groundLayer, QueryTriggerInteraction.Ignore)) return false;
            if (Physics.SphereCast(testPos + Vector3.up * (64 * HU + r), r, Vector3.down, out var tr, 128 * HU + 64 * HU, groundLayer, QueryTriggerInteraction.Ignore))
            {
                result = tr.point;
                return true;
            }
            return false;
        }

        bool FindCoverPos(Vector3 threatEye, out Vector3 result)
        {
            result = transform.position;
            float maxDist = 1024 * HU;
            for (int ring = 1; ring <= 4; ring++)
            {
                float rad = maxDist * ring / 4f;
                int n = 6 + ring * 2;
                float start = Random.Range(0f, 360f);
                for (int i = 0; i < n; i++)
                {
                    float ang = (start + 360f * i / n) * Mathf.Deg2Rad;
                    Vector3 p = transform.position + new Vector3(Mathf.Sin(ang), 0, Mathf.Cos(ang)) * rad;
                    if (!NavMesh.SamplePosition(p, out var nh, 64 * HU, NavMesh.AllAreas)) continue;
                    Vector3 eye = nh.position + Vector3.up * 24 * HU;
                    if ((nh.position - threatEye).magnitude < 128 * HU) continue;
                    if (!Physics.Linecast(threatEye, eye, groundLayer, QueryTriggerInteraction.Ignore)) continue;
                    result = nh.position;
                    return true;
                }
            }
            return false;
        }

        bool FindLosPosition(float arcDegrees, out Vector3 result)
        {
            result = transform.position;
            Vector3 enemyPos = m_hEnemy.position;
            Vector3 fromEnemy = transform.position - enemyPos; fromEnemy.y = 0;
            float dist = Mathf.Clamp(fromEnemy.magnitude, 20 * 12 * HU + 1, 150 * 12 * HU * .5f);
            float baseYaw = Mathf.Atan2(fromEnemy.x, fromEnemy.z) * Mathf.Rad2Deg;
            for (int i = 0; i < 10; i++)
            {
                float yaw = baseYaw + (arcDegrees > 0 ? (i % 2 == 0 ? 1 : -1) * arcDegrees * (1 + i / 2) : Random.Range(-60f, 60f));
                float d = arcDegrees > 0 ? dist : Mathf.Max(20 * 12 * HU + 1, dist * Random.Range(.7f, 1.1f));
                Vector3 p = enemyPos + Quaternion.Euler(0, yaw, 0) * Vector3.forward * d;
                if (!NavMesh.SamplePosition(p, out var nh, 96 * HU, NavMesh.AllAreas)) continue;
                Vector3 eye = nh.position + Vector3.up * 32 * HU;
                if (Physics.Linecast(eye, TargetCenter(m_hEnemy), groundLayer, QueryTriggerInteraction.Ignore)) continue;
                result = nh.position;
                return true;
            }
            return false;
        }

        bool GetPathToSoundFleePoint(SoundType soundType)
        {
            if (!GetLoudestSoundOfType(soundType, out var pSound))
            {
                TaskFail("Unable to find thumper sound!");
                return false;
            }

            Vector3 vecSoundPos = pSound.origin;
            vecSoundPos.y = transform.position.y;
            Vector3 vecFleeDir = transform.position - vecSoundPos; vecFleeDir.y = 0;
            vecFleeDir = vecFleeDir.sqrMagnitude > 1e-6f ? vecFleeDir.normalized : -transform.forward;

            Hint pHint = null;
            float best = 2500 * HU;
            foreach (var h in Hint.activeHints)
            {
                if (!h || h.hintType != Hint.Hint_e.HINT_ANTLION_THUMPER_FLEE_POINT) continue;
                float d = Vector3.Distance(h.transform.position, WorldSpaceCenter());
                if (d < best) { best = d; pHint = h; }
            }
            if (pHint && SetGoal(pHint.transform.position, 128, Act.RUN_AGITATED))
            {
                m_ArrivalActivity = Act.DISTRACT_ARRIVED;
                m_vecArrivalDirection = -vecFleeDir;
                return true;
            }

            float flFleeYaw = Mathf.Atan2(vecFleeDir.x, vecFleeDir.z) * Mathf.Rad2Deg + Random.Range(-20, 21);
            vecFleeDir = Quaternion.Euler(0, flFleeYaw, 0) * Vector3.forward;
            Vector3 vecFleeGoal = vecSoundPos + vecFleeDir * (pSound.volume + Random.Range(32, 65)) * HU;
            if (SetGoal(vecFleeGoal + Vector3.up * 8 * HU, 512, Act.RUN_AGITATED))
            {
                m_ArrivalActivity = Act.DISTRACT_ARRIVED;
                m_vecArrivalDirection = -vecFleeDir;
                return true;
            }
            return false;
        }


        float m_flJumpTime;
        Vector3 m_vecSavedJump, m_vecLastJumpAttempt;
        bool m_bForcedStuckJump, m_bDisableJump, m_bHasDoneAirAttack;

        bool ShouldJump()
        {
            if (!m_hEnemy) return false;
            if (m_flJumpTime > Time.time) return false;
            if (!m_bOnGround || m_bDisableJump || m_bBurrowed) return false;

            Vector3 vEnemyForward = m_hEnemy.forward, vForward = transform.forward;
            float flDot = Vector3.Dot(vForward, vEnemyForward);
            if (flDot < 0.5f) flDot = 0.5f;
            Vector3 vecPredictedPos = PredictedPosition(flDot * 2.5f);

            if ((transform.position - vecPredictedPos).sqrMagnitude < 512 * 512 * HU * HU) return false;
            if ((m_vecLastJumpAttempt - vecPredictedPos).sqrMagnitude < 128 * 128 * HU * HU)
            {
                m_flJumpTime = Time.time + Random.Range(1.0f, 2.0f);
                return false;
            }

            Vector3 targetDir = vecPredictedPos - transform.position;
            float flDist = targetDir.magnitude / HU;
            if (flDist < ANTLION_JUMP_MIN) return false;
            targetDir.Normalize();

            Vector3 targetPos = vecPredictedPos + targetDir * (HULL_WIDTH * 4.0f) * HU;
            if (!GetGroundPosition(targetPos, out targetPos) || !JumpMoveLimit(transform.position, targetPos, out var jumpVel))
            {
                m_flJumpTime = Time.time + Random.Range(1.0f, 2.0f);
                return false;
            }

            m_vecSavedJump = jumpVel;
            m_vecLastJumpAttempt = targetPos;
            return true;
        }

        static Vector3 CalcJumpLaunchVelocity(Vector3 startPos, Vector3 endPos, float flGravity, ref float pminHeight, float maxHorzVelocity, out Vector3 apex)
        {
            float stepHeight = endPos.y - startPos.y;
            Vector3 targetDir2D = endPos - startPos; targetDir2D.y = 0;
            float distance = targetDir2D.magnitude;
            targetDir2D = distance > 1e-4f ? targetDir2D / distance : Vector3.zero;

            float minHorzTime = distance / maxHorzVelocity;
            float minHorzHeight = 0.5f * flGravity * (minHorzTime * 0.5f) * (minHorzTime * 0.5f);
            pminHeight = Mathf.Max(pminHeight, minHorzHeight);
            pminHeight = Mathf.Max(pminHeight, stepHeight);

            float t0 = Mathf.Sqrt((2.0f * pminHeight) / flGravity);
            float t1 = Mathf.Sqrt((2.0f * Mathf.Abs(pminHeight - stepHeight)) / flGravity);
            float velHorz = distance / (t0 + t1);

            Vector3 jumpVel = targetDir2D * velHorz;
            jumpVel.y = Mathf.Sqrt(2.0f * flGravity * pminHeight);
            apex = startPos + targetDir2D * velHorz * t0 + Vector3.up * pminHeight;
            return jumpVel;
        }

        bool IsJumpLegal(Vector3 startPos, Vector3 apex, Vector3 endPos)
        {
            if (SourceMapCanTarget != null && !Maps.Source.SourceEntityIO.AntlionGoalAllowed(endPos)) return false;
            const float MAX_JUMP_RISE = 512, MAX_JUMP_DROP = 512, MAX_JUMP_DISTANCE = 1024, MIN_JUMP_DISTANCE = 128;
            if ((endPos - startPos).magnitude < MIN_JUMP_DISTANCE) return false;
            if (endPos.y - startPos.y > MAX_JUMP_RISE + 0.1f) return false;
            if (startPos.y - endPos.y > MAX_JUMP_DROP + 0.1f) return false;
            if (apex.y - startPos.y > MAX_JUMP_RISE * 1.25f) return false;
            if ((startPos - endPos).magnitude > MAX_JUMP_DISTANCE + 0.1f) return false;
            return true;
        }

        bool JumpMoveLimit(Vector3 fromWorld, Vector3 toWorld, out Vector3 jumpVelHU)
        {
            jumpVelHU = Vector3.zero;
            Vector3 vecFrom = fromWorld / HU, vecTo = toWorld / HU;
            float gravity = SV_GRAVITY;
            const float maxHorzVel = 350.0f;

            float minSuccessfulJumpHeight = 1024.0f;
            float minJumpHeight = 0.0f;
            float minJumpStep = 1024.0f;
            CalcJumpLaunchVelocity(vecFrom, vecTo, gravity, ref minJumpHeight, maxHorzVel, out _);
            float baselineJumpHeight = minJumpHeight;
            float radius = HULL_WIDTH * 0.5f * HU;

            do
            {
                Vector3 rawJumpVel = CalcJumpLaunchVelocity(vecFrom, vecTo, gravity, ref minJumpHeight, maxHorzVel, out var vecApex);
                if (!IsJumpLegal(vecFrom, vecApex, vecTo))
                {
                    minJumpStep /= 2.0f;
                    minJumpHeight -= minJumpStep;
                }
                else
                {
                    Vector3 flat = vecFrom - vecTo; flat.y = 0;
                    Vector3 rv2 = rawJumpVel; rv2.y = 0;
                    float jumpTime = flat.magnitude / Mathf.Max(rv2.magnitude, 1f);
                    float timeStep = jumpTime / 10.0f;
                    Vector3 vecTest = vecFrom;
                    bool bMadeIt = true;
                    for (float flTime = 0; flTime < jumpTime - 0.01f; flTime += timeStep)
                    {
                        Vector3 nextPos = vecTest + (rawJumpVel - 0.5f * Vector3.down * -gravity * timeStep) * timeStep;
                        Vector3 a = vecTest * HU + Vector3.up * (radius + 2 * HU), b = nextPos * HU + Vector3.up * (radius + 2 * HU);
                        if (SweepHull(a, radius, b - a, out var hit) && hit.distance < (b - a).magnitude * 0.99f)
                        {
                            minJumpStep /= 2.0f;
                            if (hit.normal.y < 0.0f) minJumpHeight -= minJumpStep;
                            else minJumpHeight += minJumpStep;
                            bMadeIt = false;
                            break;
                        }
                        rawJumpVel += Vector3.down * gravity * timeStep;
                        vecTest = nextPos;
                    }
                    if (bMadeIt)
                    {
                        minSuccessfulJumpHeight = minJumpHeight;
                        minJumpStep /= 2.0f;
                        minJumpHeight -= minJumpStep;
                    }
                }
            }
            while (minJumpHeight > baselineJumpHeight && minJumpHeight <= 1024.0f && minJumpStep >= 16.0f);

            if (minSuccessfulJumpHeight == 1024.0f) return false;
            jumpVelHU = CalcJumpLaunchVelocity(vecFrom, vecTo, gravity, ref minSuccessfulJumpHeight, maxHorzVel, out _);
            return true;
        }

        void StartJump()
        {
            if (!m_bForcedStuckJump && !m_bOnGround) return;
            SetGroundEntity(false);
            m_vecAbsVelocity = m_vecSavedJump;
            m_bForcedStuckJump = false;
            m_bHasDoneAirAttack = false;
            m_flJumpTime = Time.time + Random.Range(2, 7);
        }

        bool CheckLanding()
        {
            const float timeStep = 0.1f;
            bool hitSomething = false;
            if (!m_bOnGround)
            {
                Vector3 testPos = m_vecAbsVelocity * timeStep;
                testPos.y -= 0.5f * SV_GRAVITY * timeStep * timeStep;
                float radius = HULL_WIDTH * 0.5f * HU;
                Vector3 c = transform.position + Vector3.up * (radius + 2 * HU);
                hitSomething = SweepHull(c, radius, testPos * HU, out _);
            }

            if (hitSomething || m_bOnGround)
            {
                if (m_Activity != Act.LAND)
                {
                    SetWings(false);
                    VacateStrategySlot();
                    SetActivity(Act.LAND, true);
                    CreateDust(false);
                    EmitSound("NPC_Antlion.Land");
                    if (m_hEnemy && (m_hEnemy == GlobalGorillaTransform || IsRemoteHead(m_hEnemy)) && !GPhysGorTag.isInVehicle)
                        MeleeAttack(ANTLION_MELEE1_RANGE, sk_antlion_swipe_damage.GetFloat(), new Vector3(4, 0, 0), new Vector3(-250, 1, 1));
                    m_vecAbsVelocity *= 0.33f;
                    return false;
                }
                return IsActivityFinished();
            }
            return false;
        }

        public override void FixedUpdate()
        {
            base.FixedUpdate();
            if (isDead || IsNetworkReplica || m_bOnGround || m_Activity != Act.GLIDE || m_bHasDoneAirAttack) return;
            foreach (var c in Physics.OverlapSphere(WorldSpaceCenter(), 24 * HU, ~0, QueryTriggerInteraction.Ignore))
            {
                if (c.transform.IsChildOf(transform)) continue;
                bool isPlayer = PhysGun.IsPlayerCollider(c);
                Transform t = isPlayer ? GlobalGorillaTransform : c.transform;
                if (!isPlayer && !IsValidEnemy(c.GetComponentInParent<GNPC>() ? c.GetComponentInParent<GNPC>().transform : null)) continue;
                if (isPlayer && !IsValidEnemy(GlobalGorillaTransform)) continue;
                DealDamage(t, sk_antlion_air_attack_dmg.GetFloat(), DamageType.Slash, Vector3.up, 1f, transform.position);
                if (isPlayer) ScreenShake(t.position, 4, 1, .3f, 16);
                m_bHasDoneAirAttack = true;
                break;
            }
        }


        float m_flPounceTime, m_flNextAttack;
        bool m_bLeapAttack;
        Vector3 m_vSavePosition, m_vecSaveSpitVelocity;
        Vector3? m_vecPossessedAim;

        void SetNextAttack(float t) => m_flNextAttack = t;

        void MeleeAttack(float distance, float damage, Vector3 viewPunch, Vector3 shove)
        {
            if (IsNetworkReplica) return;
            Vector3 fwd = transform.forward;
            if (m_vecPossessedAim.HasValue) { fwd = m_vecPossessedAim.Value; fwd.y = 0; fwd.Normalize(); }
            Vector3 start = WorldSpaceCenter();
            Vector3 half = new Vector3(16, 32, 16) * HU;
            Transform pHurt = null;
            bool hurtIsPlayer = false;
            float bestDist = float.MaxValue;
            foreach (var h in Physics.BoxCastAll(start, half, fwd, Quaternion.LookRotation(fwd), distance * HU, ~0, QueryTriggerInteraction.Ignore))
            {
                if (h.collider.transform.IsChildOf(transform) || h.distance > bestDist) continue;
                bool isPlayer = PhysGun.IsPlayerCollider(h.collider);
                var rig = h.collider.GetComponentInParent<VRRig>();
                Transform t = isPlayer ? GlobalGorillaTransform : rig && !rig.isLocal ? rig.head?.rigTarget ?? rig.transform : h.collider.GetComponentInParent<GNPC>()?.transform;
                if (!t) continue;
                if (IRelationType(t) is Disposition_t.D_LI or Disposition_t.D_NU && !m_vecPossessedAim.HasValue) continue;
                if (t.GetComponentInParent<GNPC>() == this) continue;
                bestDist = h.distance;
                pHurt = t;
                hurtIsPlayer = isPlayer;
            }
            if (!pHurt) return;

            Vector3 vecForceDir = (TargetCenter(pHurt) - WorldSpaceCenter()).normalized;
            var npc = pHurt.GetComponentInParent<GNPC>();
            if (npc is CombineSoldier)
            {
                npc.TakeDamage(npc.CurrentHealth + 25, DamageType.Slash, TargetCenter(pHurt), -vecForceDir, "Antlion");
                return;
            }

            DealDamage(pHurt, damage, DamageType.Slash, vecForceDir, MELEE_FORCE_SCALE, start);
            if (hurtIsPlayer && GTHealth.Instance)
            {
                Vector3 dir = pHurt.position - transform.position; dir.y = 0; dir.Normalize();
                Vector3 right = Vector3.Cross(Vector3.up, dir);
                GTHealth.Instance.DoLaunch((-right * shove.y - dir * shove.x) * HU);
                ScreenShake(pHurt.position, viewPunch.magnitude * .25f, 1.5f, .25f, 16);
            }
            EmitSound("NPC_Antlion.MeleeAttack");
        }

        void DealDamage(Transform victim, float damage, DamageType type, Vector3 dir, float forceScale, Vector3 forceOrigin)
        {
            if (!victim) return;
            var npc = victim.GetComponentInParent<GNPC>();
            if (npc)
            {
                if (npc == this) return;
                if (npc is FloorTurret turret) { turret.TakeMeleeHit(damage, dir, forceOrigin, forceScale, "Antlion"); return; }
                npc.TakeDamage(damage, type, npc.WorldSpaceCenter(), -dir, "Antlion");
                return;
            }
            var rig = victim.GetComponentInParent<VRRig>();
            if (rig && !rig.isLocal) { RetroPlayerTargets.DamageRemote(victim, damage, "Antlion", this, type); return; }
            if (victim != GlobalGorillaTransform && !rig) return;
            if (PhysNetworking.DamageFromPossession(this, rig, damage, type)) return;
            if (GTHealth.Instance) GTHealth.Instance.Damage(damage, type, "Antlion");
        }

        Vector3 SpitPosition() => NPCModelData != null ? NPCModelData.GetPointPosition("spit") : (m_HeadBone ? m_HeadBone.position : EyePosition());

        Vector3 BodyTargetOf(Transform t) => t ? (t.GetComponentInParent<Antlion>() is Antlion a ? a.BodyTarget() : TargetCenter(t)) : m_vSavePosition;

        Vector3 VecCheckThrowTolerance(Vector3 vecSpot1, Vector3 vecSpot2, float flSpeed, float flTolerance)
        {
            flSpeed = Mathf.Max(1.0f, flSpeed);
            float flGravity = SV_GRAVITY;
            Vector3 vecGrenadeVel = vecSpot2 - vecSpot1;
            float time = vecGrenadeVel.magnitude / flSpeed;
            vecGrenadeVel *= 1.0f / time;
            vecGrenadeVel.y += flGravity * time * 0.5f;

            Vector3 vecApex = vecSpot1 + (vecSpot2 - vecSpot1) * 0.5f;
            vecApex.y += 0.5f * flGravity * (time * 0.5f) * (time * 0.5f);

            if (Blocked(vecSpot1 * HU, vecApex * HU, false, out _)) return Vector3.zero;
            if (Blocked(vecApex * HU, vecSpot2 * HU, true, out var hit))
            {
                bool bFail = true;
                if (flTolerance > 0.0f && (hit.point / HU - vecSpot2).sqrMagnitude < flTolerance * flTolerance) bFail = false;
                if (bFail) return Vector3.zero;
            }
            return vecGrenadeVel;
        }

        bool Blocked(Vector3 a, Vector3 b, bool brushOnly, out RaycastHit first)
        {
            first = default;
            Vector3 d = b - a;
            float best = float.MaxValue;
            foreach (var h in Physics.RaycastAll(a, d.normalized, d.magnitude, groundLayer, QueryTriggerInteraction.Ignore))
            {
                if (h.collider.transform.IsChildOf(transform)) continue;
                if (m_hEnemy && h.collider.transform.IsChildOf(m_hEnemy.root)) continue;
                if (brushOnly && h.rigidbody && !h.rigidbody.isKinematic) continue;
                if (h.collider.GetComponentInParent<GNPC>()) continue;
                if (h.distance < best) { best = h.distance; first = h; }
            }
            return best < float.MaxValue;
        }

        bool GetSpitVector(Vector3 vecStartPos, Vector3 vecTarget, out Vector3 vecOut)
        {
            vecOut = Vector3.zero;
            Vector3 vecToss = VecCheckThrowTolerance(vecStartPos / HU, vecTarget / HU, sk_antlion_worker_spit_speed.GetFloat(), 10.0f * 12.0f);
            if (vecToss == Vector3.zero)
            {
                vecToss = VecCheckThrowTolerance(vecStartPos / HU, vecTarget / HU, sk_antlion_worker_spit_speed.GetFloat() * 1.5f, 10.0f * 12.0f);
                if (vecToss == Vector3.zero) return false;
            }
            vecOut = vecToss * HU;
            return true;
        }

        void WorkerSpit()
        {
            if (IsNetworkReplica || !isWorker) return;
            if (!m_hEnemy && !m_vecPossessedAim.HasValue) return;

            Vector3 vSpitPos = SpitPosition();
            Vector3 vTarget;
            if (m_vecPossessedAim.HasValue) vTarget = m_vSavePosition;
            else if (HasCondition(Cond.ENEMY_FACING_ME) && (m_hEnemy.position - transform.position).magnitude / HU > 40 * 12)
            {
                vTarget = PredictedPosition(0.5f);
                vTarget.y = m_hEnemy.position.y;
            }
            else vTarget = BodyTargetOf(m_hEnemy) + Random.insideUnitSphere * 8 * HU;
            vTarget.y += Random.Range(0.0f, 32.0f) * HU;

            if (!GetSpitVector(vSpitPos, vTarget, out var vecToss))
            {
                if (!GetSpitVector(vSpitPos, m_vSavePosition, out vecToss))
                {
                    vecToss = m_vecSaveSpitVelocity;
                    if (vecToss == Vector3.zero) vecToss = (vTarget - vSpitPos).normalized * sk_antlion_worker_spit_speed.GetFloat() * HU;
                }
            }

            Vector3 vecToTarget = (vTarget - vSpitPos).normalized;
            float flVelocity = vecToss.magnitude;
            vecToss /= Mathf.Max(flVelocity, 1e-4f);
            float flCosTheta = Mathf.Max(Vector3.Dot(vecToTarget, vecToss), 0.05f);
            Vector3 flat = vSpitPos - vTarget; flat.y = 0;
            float flTime = flat.magnitude / (flVelocity * flCosTheta);

            InsertSound(SoundType.Danger, vTarget, 15 * 12, flTime, this);
            SetNextAttack(Time.time + flTime + Random.Range(0.5f, 2.0f));
            DelaySquadAttack(flTime);

            for (int i = 0; i < 6; i++)
            {
                if (i == 0) LionSpit.SpawnSpit(3, vSpitPos, vecToss * flVelocity, this);
                else
                {
                    Vector3 jitter = new Vector3(Random.Range(-0.035f, 0.035f), Random.Range(-0.035f, 0.035f), Random.Range(-0.035f, 0.035f));
                    LionSpit.SpawnSpit(Random.Range(1, 3), vSpitPos, (vecToss + jitter) * flVelocity, this);
                }
            }

            for (int i = 0; i < 8; i++)
                BloodSystem.SplashBlood(vSpitPos + Random.insideUnitSphere * 12 * HU, .25f, new[] { .8f, .75f, .1f });

            EmitSound("NPC_Antlion.PoisonShoot");
        }


        string m_SquadName = "";
        static readonly Dictionary<string, Antlion> s_FireSlot = new();

        void AutoSquad()
        {
            var near = allAntlions.Where(a => a && a != this && Vector3.Distance(a.transform.position, transform.position) <= 30f).ToList();
            var withSquad = near.FirstOrDefault(a => !string.IsNullOrEmpty(a.m_SquadName));
            if (withSquad) { m_SquadName = withSquad.m_SquadName; return; }
            if (near.Count == 0) return;
            m_SquadName = $"antlions_{Mathf.RoundToInt(transform.position.x)}_{Mathf.RoundToInt(transform.position.z)}";
            foreach (var a in near) a.m_SquadName = m_SquadName;
        }

        IEnumerable<Antlion> SquadMembers()
        {
            if (string.IsNullOrEmpty(m_SquadName)) yield break;
            foreach (var a in allAntlions) if (a && a != this && !a.isDead && a.m_SquadName == m_SquadName) yield return a;
        }

        bool OccupyStrategySlot()
        {
            if (string.IsNullOrEmpty(m_SquadName)) return true;
            if (s_FireSlot.TryGetValue(m_SquadName, out var holder) && holder && holder != this && !holder.isDead && holder.IsCurSchedule(Sched.ANTLION_WORKER_RANGE_ATTACK1))
                return false;
            s_FireSlot[m_SquadName] = this;
            return true;
        }

        void VacateStrategySlot()
        {
            if (!string.IsNullOrEmpty(m_SquadName) && s_FireSlot.TryGetValue(m_SquadName, out var holder) && holder == this) s_FireSlot.Remove(m_SquadName);
        }

        void DelaySquadAttack(float flDuration)
        {
            float flAdjDuration = flDuration - Random.Range(0.0f, flDuration * 0.5f);
            foreach (var a in SquadMembers()) if (a.isWorker) a.SetNextAttack(Time.time + flAdjDuration);
        }

        void NotifyDeadFriend()
        {
            foreach (var a in SquadMembers()) a.SetCondition(Cond.ANTLION_SQUADMATE_KILLED);
        }


        bool m_bWingsOpen, m_bAgitatedSound;

        void SetWings(bool state, bool force = false)
        {
            if (m_bWingsOpen == state && !force) return;
            m_bWingsOpen = state;
            if (m_Wings) m_Wings.gameObject.SetActive(state);
            if (state) StartLoop("NPC_Antlion.WingsOpen");
            else StopSound("NPC_Antlion.WingsOpen");
        }

        public void ToggleWings(bool enable) => SetWings(enable);

        bool m_bStartBurrowed, m_bBurrowed, m_bGag, m_bNoTarget, m_bNoDamage, m_bDontExplode, m_bIgnoreBugbait;
        float m_flBurrowTime, m_flIdleDelay, m_flNextAcknowledgeTime, m_flIgnoreSoundTime;
        float m_flTimeDrown, m_flTimeDrownSplash, m_flZapDuration, m_flMoveWaitFinished;
        int m_iUnBurrowAttempts;
        bool m_bHasHeardSound;
        Vector3 m_vecHeardSound;

        void SetBurrowedVisible(bool visible)
        {
            m_bBurrowed = !visible;
            if (m_Renderers != null) foreach (var r in m_Renderers) if (r) r.enabled = visible;
            if (!visible && m_Wings) m_Wings.gameObject.SetActive(false);
        }

        void SetSolid(bool solid)
        {
            if (m_Colliders == null) return;
            foreach (var c in m_Colliders) if (c) c.enabled = solid;
        }

        void BurrowUse(Transform pActivator)
        {
            m_bGag = false;
            if (pActivator && (pActivator == GlobalGorillaTransform)) SetEnemy(pActivator);
            SetSchedule(Sched.ANTLION_WAIT_UNBORROW);
        }

        void Burrow()
        {
            SetWings(false);
            m_bGag = true;
        }

        void Unburrow()
        {
            m_bStartBurrowed = false;
            SetWings(false);
            m_bGag = false;
            SetSolid(true);
            m_bNoDamage = false;
            SetGroundEntity(true);
            if (m_hEnemy)
            {
                Vector3 dir = m_hEnemy.position - transform.position; dir.y = 0;
                if (dir.sqrMagnitude > 1e-6f) transform.rotation = Quaternion.LookRotation(dir);
            }
        }

        bool ValidBurrowPoint(Vector3 point)
        {
            Vector3 half = new Vector3(HULL_WIDTH * 0.5f, HULL_HEIGHT * 0.5f, HULL_WIDTH * 0.5f) * HU;
            Vector3 center = point + Vector3.up * (HULL_HEIGHT * 0.5f + 2) * HU;
            bool blocked = false, physics = false;
            foreach (var c in Physics.OverlapBox(center, half, transform.rotation, ~0, QueryTriggerInteraction.Ignore))
            {
                if (c.transform.IsChildOf(transform)) continue;
                if (PhysGun.IsPlayerCollider(c)) continue;
                blocked = true;
                if (c.attachedRigidbody && !c.attachedRigidbody.isKinematic && !c.GetComponentInParent<GVehicle>()) physics = true;
            }
            if (blocked && physics) ClearBurrowPoint(point);
            return !blocked;
        }

        void ClearBurrowPoint(Vector3 origin)
        {
            bool bPlayerInSphere = false;
            foreach (var c in Physics.OverlapSphere(origin, 128 * HU, ~0, QueryTriggerInteraction.Ignore))
            {
                if (PhysGun.IsPlayerCollider(c)) { bPlayerInSphere = true; continue; }
                var body = c.attachedRigidbody;
                if (!body || body.isKinematic) continue;
                Vector3 vecForce = body.worldCenterOfMass - origin + Vector3.up * 16 * HU;
                if (vecForce.magnitude <= 128 * HU)
                    body.AddForce(vecForce.normalized * 250 * HU * body.mass, ForceMode.Impulse);
            }
            if (!bPlayerInSphere) ScreenShake(origin, 1.0f, 80.0f, 1.0f, 256.0f);
        }

        bool FindBurrow(Vector3 origin, float distance, bool burrowIn)
        {
            Vector3 around = burrowIn || !m_hEnemy ? origin : m_hEnemy.position;
            Hint best = null;
            float bestDist = distance * HU;
            foreach (var h in Hint.activeHints)
            {
                if (!h || h.hintType != Hint.Hint_e.HINT_ANTLION_BURROW_POINT) continue;
                float d = Vector3.Distance(h.transform.position, around);
                if (d < bestDist) { bestDist = d; best = h; }
            }
            if (!best) return false;
            if (burrowIn) return SetGoal(best.transform.position, m_flToleranceHU, Act.RUN);
            transform.position = best.transform.position;
            if (agent && agent.enabled) agent.Warp(best.transform.position);
            return true;
        }

        void CreateDust(bool placeDecal = true)
        {
            if (!Physics.Raycast(transform.position + Vector3.up * HU, Vector3.down, out var tr, 65 * HU, groundLayer, QueryTriggerInteraction.Ignore)) return;
            if (HL2FXLibrary.Ready) HL2FXLibrary.Instance.Dust(tr.point + Vector3.up * 24 * HU, Vector3.up, 64f, 128f);
            if (placeDecal) DecalSystem.ProjectBlood(tr, new Color(.25f, .2f, .15f, .6f), 1.2f);
            if (!IsNetworkReplica) PhysNetworking.PublishNpcEffect(this, "antlion_dust", tr.point, Vector3.up);
        }

        internal override void ReplayNpcEffect(string effect, Vector3 point, Vector3 direction, Vector3 extra)
        {
            switch (effect)
            {
                case "antlion_dust":
                    if (HL2FXLibrary.Ready) HL2FXLibrary.Instance.Dust(point + Vector3.up * 24 * HU, Vector3.up, 64f, 128f);
                    break;
                case "antlion_burst":
                    if (!BurstEffect(point)) BloodSystem.SplashBlood(point, 3f, new[] { .8f, .75f, .1f });
                    break;
                default:
                    base.ReplayNpcEffect(effect, point, direction, extra);
                    break;
            }
        }

        static GPhysWaterVolume[] s_WaterVolumes = Array.Empty<GPhysWaterVolume>();
        static float s_flNextWaterScan;

        int GetWaterLevel()
        {
            if (Time.time > s_flNextWaterScan)
            {
                s_flNextWaterScan = Time.time + 2f;
                s_WaterVolumes = FindObjectsByType<GPhysWaterVolume>(FindObjectsSortMode.None);
            }
            if (s_WaterVolumes.Length == 0) return 0;
            if (!GetWaterSurface(out float y)) return 0;
            if (EyePosition().y < y) return 3;
            if (WorldSpaceCenter().y < y) return 2;
            if (transform.position.y < y) return 1;
            return 0;
        }

        bool GetWaterSurface(out float y)
        {
            y = 0;
            foreach (var w in s_WaterVolumes)
            {
                if (!w || !w.IsPointInsideXZ(transform.position)) continue;
                y = w.GetSurfaceY();
                if (transform.position.y < y) return true;
            }
            return false;
        }

        static void ScreenShake(Vector3 at, float amplitude, float frequency, float duration, float radiusHU) =>
            GlobalEffects.ScreenEffects.Instance?.INTERN_SCREENSHAKE(at, amplitude, frequency, duration, radiusHU * HU, false);


        DamageType m_LastDamageType = DamageType.Normal;
        Vector3 m_vecAttackDir = Vector3.forward;
        float m_flLastDamageTime, m_nSustainedDamage;
        bool m_bGibOnDeath, m_bGibbed;

        public override bool CanTakeDamageOfType(DamageType type) => !m_bNoDamage && base.CanTakeDamageOfType(type);

        public override void TakeDamage(float damage) => TakeDamage(damage, DamageType.Normal);

        public override void TakeDamage(float damage, DamageType type)
        {
            if (isDead || m_bNoDamage) { if (isDead) base.TakeDamage(damage, type); return; }
            damage = TraceAttack(damage, type, transform.position - transform.forward);
            base.TakeDamage(damage, type);
        }

        public override void TakeDamage(float damage, DamageType type, Vector3 hitPoint, Vector3 normalHit)
        {
            if (isDead || m_bNoDamage) { if (isDead) base.TakeDamage(damage, type, hitPoint, normalHit); return; }
            damage = TraceAttack(damage, type, hitPoint + normalHit);
            base.TakeDamage(damage, type, hitPoint, normalHit);
        }

        bool IsFlipped() => m_Activity == Act.FLIP || m_Activity == Act.ZAP_FLIP;

        float TraceAttack(float damage, DamageType type, Vector3 from)
        {
            m_LastDamageType = type;
            Vector3 vecShoveDir = transform.position - from; vecShoveDir.y = 0;
            vecShoveDir = vecShoveDir.sqrMagnitude > 1e-6f ? vecShoveDir.normalized : -transform.forward;
            m_vecAttackDir = -vecShoveDir;
            bool physgun = type == DamageType.Normal && m_bPhysgunHit;

            if (IsFlipped())
            {
                if (type == DamageType.Crush || physgun)
                {
                    PainSound();
                    Vector3 vecForce = vecShoveDir * Random.Range(500, 1001) + Vector3.up * 64.0f;
                    CascadePush(vecForce);
                    ApplyAbsVelocityImpulse(vecForce);
                    SetGroundEntity(false);
                }
                damage *= 4.0f;
            }
            else if (physgun || ((type == DamageType.Blast || type == DamageType.Crush) && damage >= 25.0f))
            {
                PainSound();
                if (m_bOnGround) SetCondition(Cond.ANTLION_FLIPPED);
                Vector3 vecForce = vecShoveDir * Random.Range(500, 1001) + Vector3.up * 64.0f;
                CascadePush(vecForce);
                ApplyAbsVelocityImpulse(vecForce);
                SetGroundEntity(false);
            }
            return damage;
        }

        bool m_bPhysgunHit;

        public void PhysCannonPunt(Vector3 direction)
        {
            if (isDead || m_bNoDamage) return;
            m_bPhysgunHit = true;
            TakeDamage(1.0f, DamageType.Normal, transform.position - direction, -direction);
            m_bPhysgunHit = false;
        }

        public override void OnHitByObject(float mass, Vector3 basePos)
        {
            if (isDead || m_bNoDamage) return;
            float damage = mass * 5f;
            if (antlion_easycrush.GetInt() != 0 && mass > 250.0f && damage < currentHealth) damage = currentHealth;
            TakeDamage(damage, DamageType.Crush, transform.position + Vector3.up * .3f, (basePos - transform.position).normalized);
        }

        void CascadePush(Vector3 vecForce)
        {
            if (g_antlion_cascade_push.GetInt() == 0) return;
            float flMagnitude = vecForce.magnitude;
            Vector3 vecForceDir = vecForce / Mathf.Max(flMagnitude, 1e-4f);
            Vector3 vecPushBack = transform.position + vecForceDir * (flMagnitude * 0.1f) * HU;
            foreach (var a in allAntlions)
            {
                if (!a || a == this || a.isDead) continue;
                Vector3 rel = a.transform.position - vecPushBack;
                if (Mathf.Abs(rel.x) > (48 + 16) * HU || Mathf.Abs(rel.z) > (48 + 16) * HU || rel.y < -64 * HU || rel.y > 64 * HU) continue;
                Vector3 vecDir = a.transform.position - transform.position; vecDir.y = 0;
                float flDist = vecDir.magnitude / HU;
                vecDir = vecDir.sqrMagnitude > 1e-6f ? vecDir.normalized : Vector3.forward;
                float flFalloff = Mathf.Lerp(1.0f, 0.1f, Mathf.InverseLerp(0, 256, flDist));
                vecDir *= flMagnitude * flFalloff;
                vecDir.y += flMagnitude * 0.25f * flFalloff;
                a.ApplyAbsVelocityImpulse(vecDir);
                a.Flip();
            }
        }

        System.Collections.IEnumerator ZapThink()
        {
            var renderers = GetComponentsInChildren<Renderer>();
            while (!isDead && Time.time < m_flZapDuration)
            {
                FizzleManager.TeslaHitboxes(renderers, 4);
                yield return new WaitForSeconds(Random.Range(.05f, .25f));
            }
        }

        void Flip(bool bZapped = false)
        {
            if (IsFlipped() || !m_bOnGround) return;
            SetCondition(Cond.ANTLION_FLIPPED);
            if (bZapped)
            {
                m_flZapDuration = Time.time + 3.9f + 0.1f;
                EmitSound("NPC_Antlion.ZappedFlip");
                StartCoroutine(ZapThink());
            }
            SetGroundEntity(false);
        }

        protected override void OnTakeDamage(float damage)
        {
            base.OnTakeDamage(damage);
            if (isDead) return;
            if (IsBarnacleCaptive) return;

            if (Time.time - m_flLastDamageTime < 0.5f) m_nSustainedDamage += damage;
            else m_nSustainedDamage = damage;
            m_flLastDamageTime = Time.time;

            if (Random.Range(0, 2) == 1 && damage > 3) SetCondition(Cond.LIGHT_DAMAGE);
            if (isWorker ? m_nSustainedDamage > 6 : damage > 20) SetCondition(Cond.HEAVY_DAMAGE);

            if (m_LastDamageType == DamageType.Shock && damage > 0) Flip(true);
            if (!m_hEnemy && !string.IsNullOrEmpty(lastAttacker) && lastAttacker.ToLowerInvariant().Contains("player") && IRelationType(GlobalGorillaTransform) == Disposition_t.D_HT)
                SetEnemy(GlobalGorillaTransform);
            PainSound();
        }

        protected override void ApplyDamageAmount(float amount, string context)
        {
            if (!isDead && currentHealth - amount <= 0)
            {
                m_bGibOnDeath = ShouldGib(currentHealth - amount);
                if (m_bGibOnDeath) deathCreatesRagdoll = false;
                else deathCreatesRagdoll = RagdollCounterpart != null;
            }
            base.ApplyDamageAmount(amount, context);
        }

        bool ShouldGib(float healthAfter)
        {
            if (IsBarnacleCaptive) return true;
            if (isWorker) return !m_bDontExplode;
            if (m_LastDamageType == DamageType.Blast) return true;
            if (healthAfter < -20) return true;
            return false;
        }

        public override Color GetBloodColor() => isWorker ? new Color(.8f, .75f, .1f, 1f) : new Color(0.5f, 1f, 0.5f, 1f);

        protected override void OnDie()
        {
            SetWings(false);
            VacateStrategySlot();
            StopLoopingSounds();
            ClearGoal();
            NotifyDeadFriend();
            m_NPCState = State.NPC_STATE_DEAD;

            if (m_LastDamageType == DamageType.Crush) InsertSound(SoundType.PhysicsDanger, transform.position, 256, 0.5f, this);
            allAntlions.Remove(this);

            if (!m_bGibOnDeath) return;
            if (isWorker && !m_bDontExplode)
            {
                m_bOnGround = true;
                SetActivity(Act.WORKER_EXPLODE, true);
                this.DelayedAction(2.5f, () => { if (this && !m_bGibbed) CorpseGib(); });
                return;
            }
            CorpseGib();
        }

        public override void Gib()
        {
            if (m_bGibbed) return;
            if (!isDead) { m_bGibOnDeath = true; deathCreatesRagdoll = false; TakeDamage(currentHealth + 1, DamageType.Blast); return; }
            CorpseGib();
        }

        void CorpseGib()
        {
            if (m_bGibbed) return;
            m_bGibbed = true;
            if (isWorker) DoPoisonBurst();
            else
            {
                Vector3 vecOrigin = m_BodyBone ? m_BodyBone.position : WorldSpaceCenter();
                if (!BurstEffect(vecOrigin)) BloodSystem.SplashBlood(vecOrigin, 3f, new[] { .5f, 1f, .5f });
                if (!IsNetworkReplica) PhysNetworking.PublishNpcEffect(this, "antlion_burst", vecOrigin, Vector3.up);
                Usings.EmitSound(transform.position, "antlion_pain" + Random.Range(1, 3));
            }
            Boom();
        }

        // npc_antlion.cpp: workers burst with their own effect, everyone else shares one.
        bool BurstEffect(Vector3 point) =>
            SourceEffects.Play(isWorker ? "antlion_gib_02" : "AntlionGib", point, isWorker ? transform.rotation : Quaternion.identity) != null;

        void DoPoisonBurst()
        {
            if (GetWaterLevel() < 2)
            {
                float radius = sk_antlion_worker_burst_radius.GetFloat();
                float dmg = sk_antlion_worker_burst_damage.GetFloat();
                Vector3 origin = transform.position;
                foreach (var npc in Plugin.SpawnedGNPCs_GNPCType.ToArray())
                {
                    if (!npc || npc == this || npc.IsDead) continue;
                    float d = Vector3.Distance(npc.WorldSpaceCenter(), origin) / HU;
                    if (d > radius) continue;
                    npc.TakeDamage(dmg * (1 - d / radius), DamageType.Poison, npc.WorldSpaceCenter(), (npc.WorldSpaceCenter() - origin).normalized, "Antlion");
                }
                if (GlobalGorillaTransform)
                {
                    float d = Vector3.Distance(GlobalGorillaTransform.position, origin) / HU;
                    if (d <= radius && GTHealth.Instance) GTHealth.Instance.Damage(dmg * (1 - d / radius), DamageType.Poison, "Antlion");
                }
                foreach (var h in RetroPlayerTargets.RemoteHeads())
                {
                    if (!h) continue;
                    float d = Vector3.Distance(h.position, origin) / HU;
                    if (d <= radius) RetroPlayerTargets.DamageRemote(h, dmg * (1 - d / radius), "Antlion", this, DamageType.Poison);
                }
                if (!BurstEffect(WorldSpaceCenter())) BloodSystem.SplashBlood(WorldSpaceCenter(), 4f, new[] { .8f, .75f, .1f });
                if (!IsNetworkReplica) PhysNetworking.PublishNpcEffect(this, "antlion_burst", WorldSpaceCenter(), Vector3.up);
            }
            else if (GetWaterSurface(out float y))
            {
                WaterEffects.Splash(new Vector3(transform.position.x, y, transform.position.z), 32f);
            }
            Usings.EmitSound(transform.position, "antlion_burst" + Random.Range(1, 3), .8f, Random.Range(95, 106) / 100f);
        }

        public void Boom()
        {
            var gibs = transform.FindBone("Antgibbies");
            if (!gibs) { Destroy(gameObject, 0.001f); return; }
            gibs.gameObject.SetActive(true);
            Plugin.Instance.createdObjects.Add(gibs.gameObject);
            gibs.gameObject.AddComponent<Ragdoll>();
            var root = transform.FindBone(!isWorker ? "Antgibbies" : "gibblines") ?? gibs;
            foreach (var body in root.GetComponentsInChildren<Rigidbody>())
            {
                body.AddExplosionForce(isWorker ? 1200f : 150f * HU * 10f, transform.position, 5f);
                body.angularVelocity = Random.insideUnitSphere * 150f * Mathf.Deg2Rad;
            }
            gibs.parent = null;
            Destroy(gameObject, 0.001f);
        }

        void StopLoopingSounds()
        {
            StopSound("NPC_Antlion.WingsOpen");
            StopSound("NPC_Antlion.LoopingAgitated");
            m_bAgitatedSound = false;
        }

        protected override void OnDestroy()
        {
            allAntlions.Remove(this);
            VacateStrategySlot();
            base.OnDestroy();
        }


        public void FleeFromThumper(Vector3 thumperPos)
        {
            if (isDead) return;
            QueryHearSound(SoundType.Thumper, thumperPos, THUMPER_RADIUS, 1.0f);
        }

        public static Antlion CreateAntlionBurrow(Vector3 pos) => (Antlion)Plugin.Instance.SpawnAntlion(pos, Quaternion.identity, true);

        public static Antlion[] BugbaitHit(Vector3 bugPos)
        {
            var heard = new List<Antlion>();
            foreach (var a in allAntlions.ToArray())
            {
                if (!a || a.isDead) continue;
                if ((a.transform.position - bugPos).magnitude / HU > bugbait_hear_radius.GetFloat()) continue;
                a.QueryHearSound(SoundType.Bugbait, bugPos, bugbait_hear_radius.GetFloat(), bugbait_distract_time.GetFloat());
                a.m_bAllied = true;
                if (a.m_hEnemy == GlobalGorillaTransform) a.SetEnemy(null);
                heard.Add(a);
            }
            return heard.Count > 0 ? heard.ToArray() : CreateBaitlions(bugPos);
        }

        public static Antlion[] CreateBaitlions(Vector3 bugPos)
        {
            const int numAntlions = 3;
            var spawned = new List<Antlion>();
            for (int i = 0; i < numAntlions; i++)
            {
                Vector3 spawnPos = bugPos + Random.insideUnitSphere * 5f;
                spawnPos.y += 1f;
                if (!NavMesh.SamplePosition(spawnPos, out NavMeshHit hit, 5f, NavMesh.AllAreas)) continue;
                var antlion = CreateAntlionBurrow(hit.position);
                if (!antlion) continue;
                antlion.m_bAllied = true;
                antlion.QueryHearSound(SoundType.Bugbait, bugPos, bugbait_hear_radius.GetFloat(), bugbait_distract_time.GetFloat());
                spawned.Add(antlion);
            }
            return spawned.ToArray();
        }

        public override string GetCurrentState() => $"{m_NPCState} / {m_CurSchedule} / {m_Activity}";

        public override void HandleForceChangeState(string newState)
        {
            if (Enum.TryParse(newState, out Sched s)) { ClearSchedule(); SetSchedule(s); return; }
            if (Enum.TryParse(newState, out State st)) { m_NPCState = st; return; }
            switch (newState.ToLowerInvariant())
            {
                case "burrow": SetSchedule(Sched.ANTLION_BURROW_IN); return;
                case "burrowaway": SetSchedule(Sched.ANTLION_BURROW_AWAY); return;
                case "unburrow": if (m_bBurrowed || m_bStartBurrowed) SetSchedule(Sched.ANTLION_WAIT_UNBORROW); return;
                case "disablejump": m_bDisableJump = true; return;
                case "enablejump": m_bDisableJump = false; return;
                case "ignorebugbait": m_bIgnoreBugbait = true; return;
                case "hearbugbait": m_bIgnoreBugbait = false; return;
            }
            Log.Warn($"antlion doesn't know the state '{newState}'");
        }

        protected override void HandleStateChange() { }


        protected internal override bool UsesNativePossessedGait => true;
        protected internal override bool PossessedMovementLocked => !canMove;
        protected internal override bool PossessedMoveExternally => isGliding;
        protected internal override float PossessedAttackInterval => 1.65f;
        protected internal override float PossessedGroundSpeed(float speed, bool sprint) => (sprint ? RUN_SPEED : WALK_SPEED) * HU;

        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            if (reload) return false;
            if (!canMove) return true;
            if (!isWorker) return UsePossessedSecondary(aim);
            m_vecPossessedAim = aim;
            m_vSavePosition = PossessionAimPoint(aim, 150 * 12 * HU);
            FaceInstant(aim);
            EmitSound("NPC_Antlion.PoisonBurstScream");
            SetActivity(Act.RANGE_ATTACK1, true);
            this.DelayedAction(3f, () => { if (this && m_Activity == Act.RANGE_ATTACK1) SetActivity(Act.IDLE); });
            return true;
        }

        protected internal override bool UsePossessedSecondary(Vector3 aim)
        {
            if (!canMove) return true;
            m_vecPossessedAim = aim;
            FaceInstant(aim);
            SetActivity(Act.MELEE_ATTACK1, true);
            this.DelayedAction(2f, () => { if (this && m_Activity == Act.MELEE_ATTACK1) SetActivity(Act.IDLE); });
            return true;
        }

        protected internal override void UpdatePossessedMotion(Vector3 localVelocity)
        {
            if (!IsLocomotion(m_Activity) && IsActivityFinished()) SetActivity(Act.IDLE);
            if (IsLocomotion(m_Activity))
            {
                bool moving = localVelocity.sqrMagnitude > .01f;
                SetActivity(!moving ? Act.IDLE : localVelocity.magnitude > WALK_SPEED * HU * 1.2f ? Act.RUN : Act.WALK);
            }
            if (!isBeingMindControlled) m_vecPossessedAim = null;
        }

        void FaceInstant(Vector3 dir)
        {
            dir.y = 0;
            if (dir.sqrMagnitude > 1e-6f) transform.rotation = Quaternion.LookRotation(dir);
        }
    }
}
