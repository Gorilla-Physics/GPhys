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

using System.Collections.Generic;
using GorillaLocomotion;
using GPhys.Abstracts;
using UnityEngine;
using UnityEngine.AI;
using DamageType = GPhys.Types.GTHealth.DamageType;

namespace GPhys.Types.Objects
{
    public class Barnacle : GNPC
    {
        const float HU = HL2Props.HU;

        public static GConsole.ConVar sk_barnacle_health = new GConsole.ConVar("sk_barnacle_health", "35", "Barnacle health.");
        public static GConsole.ConVar npc_barnacle_swallow = new GConsole.ConVar("npc_barnacle_swallow", "0", "Use prototype swallow code.");

        const float BARNACLE_PULL_SPEED = 80f;
        const float BARNACLE_MIN_PULL_TIME = 3.0f;
        const int SF_BARNACLE_CHEAP_DEATH = 1 << 16;
        const int SF_BARNACLE_AMBUSH = 1 << 17;

        const float BARNACLE_TONGUE_SPRING_CONSTANT_HANGING = 10000f;
        const float BARNACLE_TONGUE_SPRING_CONSTANT_LIFTING = 10000f;
        const float BARNACLE_TONGUE_SPRING_CONSTANT_LOWERING = 7000f;
        const float BARNACLE_TONGUE_SPRING_DAMPING = 20f;
        const float BARNACLE_TONGUE_TIP_MASS = 100f;
        const float BARNACLE_TONGUE_MAX_LIFT_MASS = 70f;
        const float BARNACLE_BITE_DAMAGE_TO_PLAYER = 15f;
        const float BARNACLE_DEAD_TONGUE_ALTITUDE = 164f;
        const float BARNACLE_MIN_DEAD_TONGUE_CLEARANCE = 78f;
        const float BARNACLE_CHECK_SPACING = 12f;
        const float PLAYER_SHADOW_MASS = 85f;

        public const int BARNACLE_AE_PUKEGIB = 2;
        public const int BARNACLE_AE_BITE = 3;
        public const int BARNACLE_AE_SPIT = 4;
        const int AE_CL_CREATE_PARTICLE_EFFECT = 31;

        const string ACT_IDLE = "ACT_IDLE";
        const string ACT_SMALL_FLINCH = "ACT_SMALL_FLINCH";
        const string ACT_DIESIMPLE = "ACT_DIESIMPLE";
        const string ACT_BARNACLE_SLURP = "ACT_BARNACLE_SLURP";
        const string ACT_BARNACLE_BITE_HUMAN = "ACT_BARNACLE_BITE_HUMAN";
        const string ACT_BARNACLE_BITE_PLAYER = "ACT_BARNACLE_BITE_PLAYER";
        const string ACT_BARNACLE_CHEW_HUMAN = "ACT_BARNACLE_CHEW_HUMAN";
        const string ACT_BARNACLE_TASTE_SPIT = "ACT_BARNACLE_TASTE_SPIT";
        const string ACT_BARNACLE_BITE_SMALL_THINGS = "ACT_BARNACLE_BITE_SMALL_THINGS";
        const string ACT_BARNACLE_CHEW_SMALL_THINGS = "ACT_BARNACLE_CHEW_SMALL_THINGS";

        static readonly (string seq, string act, int weight, bool loop)[] Sequences =
        {
            ("idle01", ACT_IDLE, 1, true), ("eat_humanoid", ACT_BARNACLE_BITE_HUMAN, 1, false),
            ("attack_player", ACT_BARNACLE_BITE_PLAYER, 1, true), ("death", ACT_DIESIMPLE, 1, false),
            ("flinch1", ACT_SMALL_FLINCH, 1, false), ("flinch2", ACT_SMALL_FLINCH, 1, false),
            ("slurp", ACT_BARNACLE_SLURP, 1, true), ("chew_humanoid", ACT_BARNACLE_CHEW_HUMAN, 1, true),
            ("barf_humanoid", "ACT_BARNACLE_BARF_HUMAN", 1, false), ("tongue_wrap", "ACT_BARNACLE_TONGUE_WRAP", 1, false),
            ("taste_spit", ACT_BARNACLE_TASTE_SPIT, 1, false), ("attackplayer_transition", "ACT_TRANSITION", 1, false),
            ("attack_smallthings", ACT_BARNACLE_BITE_SMALL_THINGS, 1, false), ("reset_tongue", "ACT_RESET", 1, false),
            ("death2", ACT_DIESIMPLE, 1, false), ("chew_smallthings", ACT_BARNACLE_CHEW_SMALL_THINGS, 1, false),
        };

        static readonly string[] m_szGibNames = { "Gibs/hgibs", "Gibs/hgibs_scapula", "Gibs/hgibs_rib", "Gibs/hgibs_spine" };

        static AudioClip[] _digest, _scream, _pullPant, _tongueStretch, _finalBite, _die, _breakNeck;
        internal static AudioClip[] NPC_Barnacle_Digest => _digest ??= Clips("barnacle_digesting1", "barnacle_digesting2", "barnacle_gulp1", "barnacle_gulp2");
        internal static AudioClip[] NPC_Barnacle_Scream => _scream ??= Clips("barnacle_bark1", "barnacle_bark2");
        internal static AudioClip[] NPC_Barnacle_PullPant => _pullPant ??= Clips("barnacle_pull1", "barnacle_pull2", "barnacle_pull3", "barnacle_pull4");
        internal static AudioClip[] NPC_Barnacle_TongueStretch => _tongueStretch ??= Clips("barnacle_tongue_pull1", "barnacle_tongue_pull2", "barnacle_tongue_pull3");
        internal static AudioClip[] NPC_Barnacle_FinalBite => _finalBite ??= Clips("barnacle_crunch2", "barnacle_crunch3");
        internal static AudioClip[] NPC_Barnacle_Die => _die ??= Clips("barnacle_die1", "barnacle_die2");
        internal static AudioClip[] NPC_Barnacle_BreakNeck => _breakNeck ??= Clips("neck_snap1", "neck_snap2");
        static AudioClip[] Clips(params string[] names)
        {
            var list = new List<AudioClip>();
            foreach (var n in names) { var c = GSounds.Get(n); if (c) list.Add(c); }
            return list.ToArray();
        }

        internal static readonly HashSet<Object> Lifted = new HashSet<Object>();
        public static bool isABarnacleAttackingAlready;

        public override string NpcClass => "Xen-Barnacle";
        public override Color GetBloodColor() => new Color(0.85f, 0.8f, 0.1f);

        public float m_flAltitude;
        int m_cGibs;
        bool m_bLiftingPrey, m_bSwallowingPrey, m_bSwallowingBomb, m_bSwallowingPoison;
        float m_flDigestFinish;
        float m_flVictimHeight;
        bool m_bPlayedPullSound;
        public Vector3 m_vecRoot, m_vecTip, m_vecTipDrawOffset;
        internal BarnacleTongueTip m_hTongueRoot, m_hTongueTip;
        public float m_flRestUnitsAboveGround = 16f;
        Transform m_nSpitAttachment;
        Object m_hLastSpitEnemy;
        int m_nShakeCount;
        float m_flNextBloodTime = -1f;
        Color m_nBloodColor;
        Vector3 m_vecBloodPos;
        float m_flBarnaclePullSpeed = BARNACLE_PULL_SPEED;
        float m_flLocalTimer;
        Vector3 m_vLastEnemyPos;
        float m_flLastPull;
        float m_StuckTimer;
        float lastThink;
        bool dying, dead;
        float nextDeathThink;

        bool enemyIsPlayer;
        GNPC enemyNpc;
        Rigidbody enemyBody;
        Transform enemyRoot;
        GameObject m_hRagdoll;
        Rigidbody grabbedBone;
        ConfigurableJoint ragdollJoint;
        FixedJoint m_pConstraint;
        readonly Dictionary<Rigidbody, (Transform anim, Vector3 pos, Quaternion rot)> ragdollBones = new();
        bool victimWasThinking, victimAgentWasOn, victimBodyWasKinematic;
        Renderer[] hiddenRenderers; Collider[] hiddenColliders;
        Vector3 victimFollowOffset;
        Quaternion playerRotation; LayerMask playerLocomotionLayers; bool playerWasInVehicle;

        Transform model;
        Animator animator;
        string m_Activity = ACT_IDLE;
        int activityHash;
        float activityStart;
        Collider[] myColliders;
        Rigidbody shadow;
        AudioSource voice;
        Transform[] tongueBones;
        Transform baseBone, innards;
        readonly BarnacleRope rope = new BarnacleRope();

        public int SpawnFlagsBits;

        protected override void InitializeGNPC()
        {
            maxHealth = sk_barnacle_health.GetFloat();
            base.InitializeGNPC();
        }

        protected override void Start()
        {
            Spawn();
            base.Start();
        }

        void Spawn()
        {
            model = transform.Find("barnacle");
            animator = model ? model.GetComponent<Animator>() : GetComponentInChildren<Animator>();
            if (animator)
            {
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                if (!animator.TryGetComponent<BarnacleAnimEvents>(out var relay)) relay = animator.gameObject.AddComponent<BarnacleAnimEvents>();
                relay.owner = this;
            }
            if (!TryGetComponent(out voice)) voice = gameObject.AddComponent<AudioSource>();
            voice.spatialBlend = 1f; voice.playOnAwake = false;
            voice.rolloffMode = AudioRolloffMode.Logarithmic; voice.minDistance = 1.5f; voice.maxDistance = 30f;
            baseBone = FindDeep(model, "Barnacle.base");
            innards = FindDeep(model, "innards");
            tongueBones = new Transform[8];
            for (int i = 0; i < 8; i++) tongueBones[i] = FindDeep(model, "Barnacle.tongue" + (i + 1));

            myColliders = GetComponentsInChildren<Collider>();
            if (!TryGetComponent(out shadow)) shadow = gameObject.AddComponent<Rigidbody>();
            shadow.isKinematic = true; shadow.mass = 500f; shadow.useGravity = false;

            deathCreatesRagdoll = false;
            m_cGibs = 0;
            m_bLiftingPrey = m_bSwallowingPrey = m_bSwallowingBomb = false;
            m_flDigestFinish = 0;
            m_nShakeCount = 0;
            InitTonguePosition();

            SetActivity(ACT_IDLE);
            SetPlaybackRate(Random.Range(0.8f, 1.2f));
            lastThink = Time.time;
            Activate();
        }

        static Transform FindDeep(Transform t, string name)
        {
            if (!t) return null;
            if (t.name == name) return t;
            foreach (Transform c in t) { var r = FindDeep(c, name); if (r) return r; }
            return null;
        }

        Vector3 Up => Vector3.up;
        Vector3 Origin => transform.position;
        public override Vector3 WorldSpaceCenter() => Origin - Up * (20f * HU);
        public override Vector3 EyePosition() => Origin - Up * (30f * HU);
        public override string GetCurrentState() =>
            dead ? "Dead" : dying ? "Dying" : m_bSwallowingPrey ? "Swallowing" : m_bLiftingPrey ? "Lifting" :
            m_flDigestFinish > 0 ? "Digesting" : HasEnemy ? "Biting" : "Idle";
        public override void HandleForceChangeState(string newState)
        {
            if (newState == "DropTongue") DropTongue();
            else if (newState == "LetGo") InputLetGo();
        }
        protected override void HandleStateChange() { }

        void SetAltitude(float flAltitude)
        {
            if ((SpawnFlagsBits & SF_BARNACLE_AMBUSH) != 0) return;
            m_flAltitude = flAltitude;
        }

        public void DropTongue()
        {
            if (m_hTongueRoot || dying) return;
            SpawnFlagsBits &= ~SF_BARNACLE_AMBUSH;
            if (!model) return;
            m_hTongueRoot = BarnacleTongueTip.CreateTongueRoot(m_vecRoot);
            m_hTongueTip = BarnacleTongueTip.CreateTongueTip(this, m_hTongueRoot, m_vecTip);
            m_nSpitAttachment = FindDeep(model, "StrikeHeadAttach");
        }

        void Activate()
        {
            if ((SpawnFlagsBits & SF_BARNACLE_AMBUSH) != 0) return;
            if (!m_hTongueRoot) DropTongue();
        }

        public void InputSetDropTongueSpeed(int speed) => m_flBarnaclePullSpeed = speed;
        public void InputDropTongue() => DropTongue();

        void InitTonguePosition()
        {
            TongueTouchEnt(out float flLength);
            SetAltitude(flLength);
            var end = FindDeep(model, "TongueEnd");
            Vector3 origin = end ? end.position : Origin;
            float flTongueAdj = origin.y - Origin.y;
            m_vecRoot = origin - Up * flTongueAdj;
            m_vecTip = m_vecRoot - Up * (m_flAltitude * HU);
            rope.Init(m_vecRoot, m_flAltitude);
        }

        bool HasEnemy => enemyIsPlayer || enemyNpc || enemyBody || enemyRoot;
        bool IsEnemyAPlayer() => enemyIsPlayer;
        bool IsEnemyARagdoll() => m_hRagdoll;
        bool IsEnemyAPhysicsObject() => !m_hRagdoll && enemyBody && !enemyNpc && !enemyIsPlayer;
        // nested ternaries, three deep. this looks so much like claude, but honestly even it would've tapped out before EnemyOrigin. rancid. love her tho
        bool IsEnemyAnNPC() => !IsEnemyARagdoll() && enemyNpc;

        Vector3 EnemyOrigin() => enemyIsPlayer ? PlayerOrigin() : enemyNpc ? enemyNpc.transform.position :
            enemyBody ? enemyBody.position : enemyRoot ? enemyRoot.position : Origin;
        Vector3 EnemyCenter() => enemyIsPlayer ? PlayerEye() - Up * (28f * HU) : enemyNpc ? enemyNpc.WorldSpaceCenter() :
            enemyBody ? enemyBody.worldCenterOfMass : enemyRoot ? enemyRoot.position : Origin;
        bool EnemyAlive() => enemyIsPlayer ? PlayerAlive : enemyNpc ? !enemyNpc.IsDead : true;
        Object EnemyHandle() => enemyIsPlayer ? (Object)GorillaTagger.Instance : enemyNpc ? enemyNpc : enemyBody ? enemyBody : (Object)enemyRoot;

        static bool PlayerAlive => GTHealth.Instance && GTHealth.Instance.currentHealth > 0f;
        static Vector3 PlayerEye()
        {
            var cam = Camera.main;
            if (cam) return cam.transform.position;
            var t = GorillaTagger.Instance;
            return t && t.headCollider ? t.headCollider.transform.position : Vector3.zero;
        }
        static Vector3 PlayerOrigin() => GTPlayer.Instance ? GTPlayer.Instance.transform.position : PlayerEye();
        static bool IsPlayerCollider(Collider c)
        {
            var t = GorillaTagger.Instance;
            return t && c && (c == t.bodyCollider || c == t.headCollider || c.transform.IsChildOf(GTPlayer.Instance ? GTPlayer.Instance.transform : t.transform));
        }

        protected override void Think() => BarnacleThink();

        void BarnacleThink()
        {
            if (dying) return;
            SetNextThink(0.1f);
            UpdateTongue();

            if (m_hRagdoll)
            {
                if (m_bLiftingPrey)
                {
                    if (HasEnemy) LiftPrey();
                    else LostPrey(true);
                }
                else if (m_bSwallowingPrey) SwallowPrey();
                else if (m_flDigestFinish != 0) Digest();
            }
            else if (HasEnemy)
            {
                if (m_bLiftingPrey || m_bSwallowingBomb) LiftPrey();
                else if (m_flDigestFinish != 0) Digest();
            }
            else
            {
                if (m_bSwallowingPrey || m_bLiftingPrey) LostPrey(false);

                if (IsActivityFinished() && m_Activity != ACT_IDLE)
                {
                    SetActivity(ACT_IDLE);
                    SetPlaybackRate(Random.Range(0.8f, 1.2f));
                }

                if (m_cGibs > 0 && Random.Range(0, 100) == 1)
                {
                    SpawnGib("Gibs/hgibs_rib", 50);
                    m_cGibs--;
                    EmitSound(NPC_Barnacle_Digest);
                }

                var pTouchEnt = TongueTouchEnt(out float flLength);
                if (m_flAltitude < flLength)
                {
                    float dt = Time.time - lastThink;
                    SetAltitude(m_flAltitude + m_flBarnaclePullSpeed * dt);
                }

                if (m_flAltitude >= flLength)
                {
                    bool bGrabbedTarget = false;
                    if (pTouchEnt.valid && pTouchEnt.handle != m_hLastSpitEnemy && CanPickup(pTouchEnt))
                    {
                        Vector3 vecGrabPos = pTouchEnt.player ? PlayerEye() : pTouchEnt.npc ? pTouchEnt.npc.EyePosition() :
                            pTouchEnt.body ? pTouchEnt.body.worldCenterOfMass : pTouchEnt.root.position;
                        EmitSound(NPC_Barnacle_BreakNeck);
                        AttachTongueToTarget(pTouchEnt, vecGrabPos);
                        m_flLocalTimer = 60.0f;
                        m_vLastEnemyPos = EnemyOrigin();
                        m_flLastPull = 0;
                        m_StuckTimer = Time.time + 3.0f;
                        bGrabbedTarget = true;
                        Lifted.Add(pTouchEnt.handle);
                    }

                    if (!bGrabbedTarget)
                    {
                        if (m_hTongueTip) m_hTongueTip.SetSpringConstant(BARNACLE_TONGUE_SPRING_CONSTANT_HANGING);
                        SetAltitude(flLength);
                    }
                }
            }
            lastThink = Time.time;
        }

        void Digest()
        {
            if (m_flDigestFinish > Time.time)
            {
                if (IsActivityFinished()) SetActivity(ACT_IDLE);
                if (Random.Range(0, 26) == 0) EmitSound(NPC_Barnacle_Digest);
            }
            else
            {
                bool poisoned = m_bSwallowingPoison;
                LostPrey(true);
                m_flDigestFinish = 0;
                if (poisoned) base.TakeDamage(CurrentHealth, DamageType.Acid);
            }
        }

        bool CanPickup(TouchTarget t)
        {
            if (!t.npc && !t.player) return true;
            if (SourceMapCanTarget?.Invoke(t.player ? GorillaTagger.Instance.headCollider.transform : t.root) == false) return false;
            if (t.npc)
            {
                if (t.npc.IsDead || t.npc.isMachineryOrPowerful) return false;
                return true;
            }
            return PlayerAlive && !isABarnacleAttackingAlready;
        }

        bool WaitForRagdollToSettle(float flBiteZOffset)
        {
            Vector3 vecVictimPos = EnemyOrigin();
            Vector3 vecCheckPos = grabbedBone ? grabbedBone.position : m_vecTip;
            SetActivity(ACT_IDLE);
            const float flDelta = 4.0f;
            Vector3 vecBitePoint = Origin - Up * (flBiteZOffset * HU);
            Vector3 hBite = ToHL2(vecBitePoint), hCheck = ToHL2(vecCheckPos), hVictim = ToHL2(vecVictimPos);
            if (hBite.x - hCheck.x > flDelta || hBite.y - hCheck.y > flDelta)
            {
                if (hBite.z - hVictim.z < 72.0f) SpitPrey();
                return false;
            }
            if (hBite.z - hCheck.z > flDelta)
            {
                if (hBite.z > hCheck.z) { SetAltitude(m_flAltitude - 1); vecVictimPos += Up * HU; }
                else { SetAltitude(m_flAltitude + 1); vecVictimPos -= Up * HU; }
                if (enemyNpc) enemyNpc.transform.position = vecVictimPos;
                return false;
            }
            if (!grabbedBone) return true;
            return (grabbedBone.linearVelocity / HU).sqrMagnitude < 20f;
        }

        static Vector3 ToHL2(Vector3 u) => new Vector3(u.z, -u.x, u.y) / HU;

        bool WaitForPhysicsObjectToSettle(float flBiteZOffset)
        {
            --m_nShakeCount;
            SetAltitude((m_nShakeCount & 1) != 0 ? flBiteZOffset + 15 : flBiteZOffset);
            return m_nShakeCount <= 0;
        }

        void PlayLiftingScream(float flBiteZOffset)
        {
            if (!m_bPlayedPullSound && m_flAltitude < flBiteZOffset + 100)
            {
                EmitSound(NPC_Barnacle_Scream);
                m_bPlayedPullSound = true;
            }
        }

        void PullEnemyTorwardsMouth(bool bAdjustEnemyOrigin)
        {
            float dt = Time.time - lastThink;
            m_flLocalTimer += dt;
            float flPull = Mathf.Abs(Mathf.Sin(m_flLocalTimer * 5)) * m_flBarnaclePullSpeed * dt;
            SetAltitude(m_flAltitude - flPull);

            if (!bAdjustEnemyOrigin) return;
            Vector3 enemyPos = EnemyOrigin();
            if (m_flLastPull > 1.0f)
            {
                if ((enemyPos - m_vLastEnemyPos).sqrMagnitude < Sq((m_flLastPull - 1.0f) * HU))
                {
                    if (Time.time >= m_StuckTimer) { LostPrey(false); return; }
                }
                else m_StuckTimer = Time.time + 3.0f;
            }
            else m_StuckTimer += dt;
            m_vLastEnemyPos = enemyPos;
            m_flLastPull = flPull;
        }

        static float Sq(float x) => x * x;

        void LiftPlayer(float flBiteZOffset)
        {
            flBiteZOffset += 25.0f;
            PlayLiftingScream(flBiteZOffset);
            if ((Origin.y - PlayerEye().y) / HU < flBiteZOffset)
            {
                m_bLiftingPrey = false;
                SetActivity(ACT_BARNACLE_BITE_PLAYER);
            }
            else PullEnemyTorwardsMouth(true);
        }

        void LiftNPC(float flBiteZOffset)
        {
            PlayLiftingScream(flBiteZOffset);
            if ((Origin.y - m_vecTip.y) / HU < flBiteZOffset)
            {
                m_bLiftingPrey = false;
                SetActivity(VictimHeightHU() < 40 ? ACT_BARNACLE_BITE_SMALL_THINGS : ACT_BARNACLE_BITE_HUMAN);
            }
            else PullEnemyTorwardsMouth(true);
        }

        float VictimHeightHU()
        {
            if (!enemyNpc) return 0;
            var c = enemyNpc.GetComponent<Collider>();
            return c ? c.bounds.size.y / HU : (enemyNpc.EyePosition().y - enemyNpc.transform.position.y) / HU;
        }

        void LiftRagdoll(float flBiteZOffset)
        {
            PlayLiftingScream(flBiteZOffset);
            if ((Origin.y - m_vecTip.y) / HU < flBiteZOffset)
            {
                if (!WaitForRagdollToSettle(flBiteZOffset)) return;
                if (IsZombie(enemyNpc))
                {
                    m_bLiftingPrey = false;
                    SetActivity(ACT_BARNACLE_BITE_SMALL_THINGS);
                    return;
                }
                m_bLiftingPrey = false;
                SetActivity(VictimHeightHU() < 40 ? ACT_BARNACLE_BITE_SMALL_THINGS : ACT_BARNACLE_BITE_HUMAN);
            }
            else
            {
                PullEnemyTorwardsMouth(false);
                if (EnemyAlive()) RagdollApplyAnimationAsVelocity(0.2f);
            }
        }

        void RagdollApplyAnimationAsVelocity(float dt)
        {
            var keys = new List<Rigidbody>(ragdollBones.Keys);
            foreach (var rb in keys)
            {
                var (anim, prevPos, prevRot) = ragdollBones[rb];
                if (!rb || !anim) continue;
                Vector3 vel = (anim.position - prevPos) / dt;
                (anim.rotation * Quaternion.Inverse(prevRot)).ToAngleAxis(out float ang, out Vector3 axis);
                if (ang > 180f) ang -= 360f;
                rb.AddForce(vel, ForceMode.VelocityChange);
                if (!float.IsNaN(axis.x)) rb.AddTorque(axis * (ang * Mathf.Deg2Rad / dt), ForceMode.VelocityChange);
                ragdollBones[rb] = (anim, anim.position, anim.rotation);
            }
        }

        void LiftPhysicsObject(float flBiteZOffset)
        {
            flBiteZOffset -= 5.0f;
            PlayLiftingScream(flBiteZOffset);
            if ((Origin.y - m_vecTip.y) / HU < flBiteZOffset)
            {
                if (m_hTongueTip) m_hTongueTip.SetSpringConstant(BARNACLE_TONGUE_SPRING_CONSTANT_HANGING);
                if (!WaitForPhysicsObjectToSettle(flBiteZOffset)) return;
                Lifted.Remove(EnemyHandle());
                m_bLiftingPrey = false;
                SetActivity(ACT_BARNACLE_TASTE_SPIT);
            }
            else
            {
                Lifted.Add(EnemyHandle());
                PullEnemyTorwardsMouth(false);
            }
        }

        void LiftPrey()
        {
            bool bEnemyIsNPC = IsEnemyAnNPC() && !IsEnemyARagdoll();
            bool blocked = Blocked(WorldSpaceCenter(), EnemyCenter());
            if ((bEnemyIsNPC && !EnemyAlive()) || blocked)
            {
                if (!enemyIsPlayer) m_hLastSpitEnemy = EnemyHandle();
                LostPrey(false);
                return;
            }

            const float flBiteZOffset = 60.0f;
            if (IsEnemyAPlayer()) LiftPlayer(flBiteZOffset);
            else if (IsEnemyARagdoll()) LiftRagdoll(flBiteZOffset);
            else if (bEnemyIsNPC) LiftNPC(flBiteZOffset);
            else LiftPhysicsObject(flBiteZOffset);

            if (m_hRagdoll && enemyNpc) FollowRagdoll();
        }

        void FollowRagdoll()
        {
            var torso = enemyNpc.TryFindTorsoOrPelvisFromRagdoll(m_hRagdoll.transform);
            Vector3 center = torso ? torso.position : m_hRagdoll.transform.position;
            Vector3 centerDelta = center - enemyNpc.WorldSpaceCenter();
            enemyNpc.transform.position += centerDelta;
            Vector3 fwd = m_hRagdoll.transform.forward; fwd.y = 0;
            if (fwd.sqrMagnitude > 1e-4f) enemyNpc.transform.rotation = Quaternion.LookRotation(fwd);
        }

        bool Blocked(Vector3 from, Vector3 to)
        {
            var hits = Physics.RaycastAll(from, to - from, Vector3.Distance(from, to), Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            foreach (var h in hits)
            {
                if (IsMine(h.collider) || IsPlayerCollider(h.collider) || IsEnemyCollider(h.collider)) continue;
                return true;
            }
            return false;
        }

        bool IsMine(Collider c) => c.transform.IsChildOf(transform) || (m_hTongueTip && c.transform.IsChildOf(m_hTongueTip.transform));
        bool IsEnemyCollider(Collider c) =>
            (enemyNpc && c.transform.IsChildOf(enemyNpc.transform)) || (m_hRagdoll && c.transform.IsChildOf(m_hRagdoll.transform)) ||
            (enemyBody && c.attachedRigidbody == enemyBody) || (enemyRoot && c.transform.IsChildOf(enemyRoot)) || (enemyIsPlayer && IsPlayerCollider(c));

        static readonly string[] HeadBones = { "Bip01 Head", "ValveBiped.Bip01_Head1", "ValveBiped.head", "Bullsquid.Head_Bone1" };

        GameObject AttachRagdollToTongue(GNPC victim)
        {
            bool keepColliders = victim.destroyRagdoll;
            victim.destroyRagdoll = false;
            Vector3 groundVel = victim.TryGetComponent<NavMeshAgent>(out var agent) && agent.enabled ? agent.velocity : Vector3.zero;
            var ragdoll = victim.CreateRagdoll(groundVel * 0.5f);
            victim.destroyRagdoll = keepColliders;
            if (!ragdoll) return null;

            grabbedBone = null;
            foreach (var name in HeadBones)
            {
                var t = FindDeep(ragdoll.transform, name);
                if (t) { grabbedBone = t.GetComponentInParent<Rigidbody>(); if (grabbedBone) break; }
            }
            ragdollBones.Clear();
            bool foundHead = grabbedBone;
            foreach (var rb in ragdoll.GetComponentsInChildren<Rigidbody>())
            {
                if (!foundHead && (!grabbedBone || rb.position.y > grabbedBone.position.y)) grabbedBone = rb;
                var anim = FindDeep(victim.transform, rb.name);
                if (anim) ragdollBones[rb] = (anim, anim.position, anim.rotation);
                foreach (var c in rb.GetComponents<Collider>()) foreach (var mine in myColliders) if (mine) Physics.IgnoreCollision(c, mine);
            }
            if (!grabbedBone)
            {
                Destroy(ragdoll);
                return null;
            }

            if (m_hTongueTip) m_hTongueTip.Teleport(grabbedBone.position);
            ragdollJoint = grabbedBone.gameObject.AddComponent<ConfigurableJoint>();
            ragdollJoint.connectedBody = m_hTongueTip.body;
            ragdollJoint.autoConfigureConnectedAnchor = false;
            ragdollJoint.anchor = Vector3.zero;
            ragdollJoint.connectedAnchor = Vector3.zero;
            ragdollJoint.xMotion = ragdollJoint.yMotion = ragdollJoint.zMotion = ConfigurableJointMotion.Locked;
            ragdollJoint.enableCollision = false;
            ragdollJoint.projectionMode = JointProjectionMode.PositionAndRotation;
            return ragdoll;
        }

        void AttachTongueToTarget(TouchTarget t, Vector3 vecGrabPos)
        {
            m_flBarnaclePullSpeed = BARNACLE_PULL_SPEED;
            EmitSound(Random.value > 0.5f ? NPC_Barnacle_PullPant : NPC_Barnacle_TongueStretch);
            SetActivity(ACT_BARNACLE_SLURP);

            enemyIsPlayer = t.player; enemyNpc = t.npc; enemyBody = t.npc ? null : t.body; enemyRoot = t.root;
            SetEnemyCollisions(false);

            if (enemyNpc)
            {
                Vector3 o = Origin; o.y = enemyNpc.transform.position.y;
                if (!enemyNpc.GetComponent<Collider>() || RoomFor(enemyNpc, o)) enemyNpc.transform.position = o;
                else if (RoomFor(enemyNpc, o + Up * (24 * HU))) enemyNpc.transform.position = o + Up * (24 * HU);
            }

            m_nShakeCount = 6;
            m_bLiftingPrey = true;
            SetAltitude((Origin.y - vecGrabPos.y) / HU);
            m_bPlayedPullSound = false;

            if (IsEnemyAPlayer() || IsEnemyAPhysicsObject())
            {
                Vector3 grab;
                if (enemyIsPlayer)
                {
                    grab = PlayerEye();
                    var p = GTPlayer.Instance;
                    float yaw = p ? p.transform.eulerAngles.y : 0f;
                    Vector3 off = Quaternion.Euler(0, yaw, 0) * new Vector3(0, 0, 24 * HU);
                    m_vecTipDrawOffset = off - Up * (8 * HU);
                    HoldPlayer();
                }
                else
                {
                    Vector3 dir = (m_vecTip - enemyBody.position).normalized;
                    grab = enemyBody.worldCenterOfMass;
                    foreach (var c in enemyBody.GetComponentsInChildren<Collider>())
                        if (!c.isTrigger && c.attachedRigidbody == enemyBody) { grab = c.ClosestPoint(enemyBody.position + dir * 100f); break; }
                    m_vecTipDrawOffset = Vector3.zero;
                }
                m_hTongueTip.Teleport(grab);
                float flDist = (grab - Origin).magnitude / HU;
                float flTime = flDist / m_flBarnaclePullSpeed;
                if (flTime < BARNACLE_MIN_PULL_TIME) m_flBarnaclePullSpeed = flDist / BARNACLE_MIN_PULL_TIME;

                if (enemyBody)
                {
                    m_pConstraint = m_hTongueTip.gameObject.AddComponent<FixedJoint>();
                    m_pConstraint.connectedBody = enemyBody;
                    m_pConstraint.enableCollision = false;
                }
                m_hTongueTip.SetSpringConstant(BARNACLE_TONGUE_SPRING_CONSTANT_LIFTING);
                UpdateTongue();
                return;
            }

            if (!enemyNpc) return;
            Lifted.Add(enemyNpc);
            m_hRagdoll = enemyNpc.RagdollCounterpart ? AttachRagdollToTongue(enemyNpc) : null;
            CaptureNpc(enemyNpc, hide: m_hRagdoll);
            if (!m_hRagdoll)
            {
                victimFollowOffset = enemyNpc.transform.position - enemyNpc.EyePosition();
                m_hTongueTip.Teleport(enemyNpc.EyePosition());
            }
            m_hTongueTip.SetSpringConstant(BARNACLE_TONGUE_SPRING_CONSTANT_LIFTING);
            UpdateTongue();
        }

        static bool RoomFor(GNPC npc, Vector3 at)
        {
            var c = npc.GetComponent<Collider>();
            if (!c) return true;
            var b = c.bounds; Vector3 center = b.center - npc.transform.position + at;
            foreach (var hit in Physics.OverlapBox(center, b.extents * 0.95f, Quaternion.identity, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                if (!hit.transform.IsChildOf(npc.transform) && !IsPlayerCollider(hit)) return false;
            return true;
        }

        void CaptureNpc(GNPC npc, bool hide)
        {
            victimWasThinking = npc.disableThinking;
            npc.disableThinking = true;
            npc.IsBarnacleCaptive = true;
            if (npc.TryGetComponent<NavMeshAgent>(out var agent)) { victimAgentWasOn = agent.enabled; agent.enabled = false; }
            if (npc.TryGetComponent<Rigidbody>(out var rb)) { victimBodyWasKinematic = rb.isKinematic; rb.isKinematic = true; }
            if (!hide) return;
            hiddenRenderers = System.Array.FindAll(npc.GetComponentsInChildren<Renderer>(), r => r.enabled);
            hiddenColliders = System.Array.FindAll(npc.GetComponentsInChildren<Collider>(), c => c.enabled);
            foreach (var r in hiddenRenderers) if (r) r.enabled = false;
            foreach (var c in hiddenColliders) if (c) c.enabled = false;
        }

        void ReleaseNpc(GNPC npc)
        {
            if (!npc) return;
            if (hiddenRenderers != null) foreach (var r in hiddenRenderers) if (r) r.enabled = true;
            if (hiddenColliders != null) foreach (var c in hiddenColliders) if (c) c.enabled = true;
            hiddenRenderers = null; hiddenColliders = null;
            npc.IsBarnacleCaptive = false;
            npc.disableThinking = victimWasThinking;
            if (npc.TryGetComponent<Rigidbody>(out var rb)) rb.isKinematic = victimBodyWasKinematic;
            if (npc.TryGetComponent<NavMeshAgent>(out var agent) && victimAgentWasOn && !npc.IsDead &&
                NavMesh.SamplePosition(npc.transform.position, out var hit, 1f, NavMesh.AllAreas))
            {
                agent.enabled = true;
                agent.Warp(hit.position);
            }
        }

        void HoldPlayer()
        {
            var p = GTPlayer.Instance;
            isABarnacleAttackingAlready = true;
            playerWasInVehicle = GPhysGorTag.isInVehicle;
            GPhysGorTag.isInVehicle = true;
            if (!p) return;
            playerRotation = p.turnParent ? p.turnParent.transform.rotation : Quaternion.identity;
            playerLocomotionLayers = p.locomotionEnabledLayers;
            p.locomotionEnabledLayers = 0;
            EZBHaptic.GPhysHaptics.PlayNPCHaptic("barnacle", "grab");
        }

        void ReleasePlayer()
        {
            isABarnacleAttackingAlready = false;
            GPhysGorTag.isInVehicle = playerWasInVehicle;
            var p = GTPlayer.Instance;
            if (!p) return;
            p.locomotionEnabledLayers = playerLocomotionLayers;
            if (p.turnParent) p.turnParent.transform.rotation = playerRotation;
        }

        // a ternary inside an array inside a ternary. good afternoon!! who let me cook
        void SetEnemyCollisions(bool enable)
        {
            IEnumerable<Collider> theirs = enemyIsPlayer
                ? new Collider[] { GorillaTagger.Instance ? GorillaTagger.Instance.bodyCollider : null, GorillaTagger.Instance ? GorillaTagger.Instance.headCollider : null }
                : enemyNpc ? enemyNpc.GetComponentsInChildren<Collider>(true) : enemyBody ? enemyBody.GetComponentsInChildren<Collider>(true) :
                enemyRoot ? enemyRoot.GetComponentsInChildren<Collider>(true) : new Collider[0];
            foreach (var c in theirs)
                foreach (var mine in myColliders)
                    if (c && mine) Physics.IgnoreCollision(c, mine, !enable);
        }

        void SpitPrey()
        {
            if (HasEnemy)
            {
                var body = enemyBody ? enemyBody : grabbedBone;
                if (body && m_nSpitAttachment)
                {
                    body.AddForce(m_nSpitAttachment.forward * (50f * HU), ForceMode.VelocityChange);
                }
                m_hLastSpitEnemy = EnemyHandle();
            }
            LostPrey(false);
        }

        void BitePrey()
        {
            if (!HasEnemy || (!enemyIsPlayer && !enemyNpc)) return;
            EmitSound(NPC_Barnacle_FinalBite);
            m_flVictimHeight = enemyIsPlayer ? 72f : VictimHeightHU();

            if (enemyIsPlayer)
            {
                if (GTHealth.Instance) GTHealth.Instance.Damage(BARNACLE_BITE_DAMAGE_TO_PLAYER, DamageType.Slash, "Barnacle");
            }
            else
            {
                m_bSwallowingPoison = IsPoisonous(enemyNpc);
                if (m_hRagdoll) enemyNpc.deathCreatesRagdoll = false;
                enemyNpc.TakeDamage(enemyNpc.CurrentHealth + 1f, DamageType.Slash, "Barnacle");
            }
            m_cGibs = 3;

            if (enemyNpc && IsZombie(enemyNpc))
            {
                if (m_hRagdoll)
                {
                    DetachRagdoll();
                    m_hLastSpitEnemy = m_hRagdoll;
                    EmitSound(new[] { GSounds.Get("hc_die1"), GSounds.Get("hc_die2") });
                    m_hRagdoll = null;
                }
                BloodSpray(Origin - Up * (20 * HU), Vector3.down, enemyNpc.GetBloodColor(), 8);
                m_flDigestFinish = Time.time + 10.0f;
                return;
            }
            if (enemyNpc && enemyNpc is Antlion)
            {
                m_nBloodColor = enemyNpc.GetBloodColor();
                m_flNextBloodTime = 0.0f;
                m_vecBloodPos = Origin - Up * (20 * HU);
                SprayBlood();
                m_flDigestFinish = Time.time + 10.0f;
                if (m_hRagdoll) { DetachRagdoll(); Destroy(m_hRagdoll); m_hRagdoll = null; }
                if (m_bSwallowingPoison) base.TakeDamage(CurrentHealth, DamageType.Acid);
                return;
            }

            if (!m_hRagdoll || enemyIsPlayer)
            {
                if (!enemyIsPlayer || !PlayerAlive)
                {
                    if (enemyIsPlayer) DeathMGR.KillPlayer();
                    LostPrey(false);
                }
                return;
            }

            m_bSwallowingPrey = true;
            foreach (var c in m_hRagdoll.GetComponentsInChildren<Collider>()) c.excludeLayers = ~0;
            m_hTongueTip.SetSpringConstant(0);
            m_hTongueTip.SetShadow(Up * (32f * HU));
            SetAltitude((Origin.y - m_hTongueTip.transform.position.y) / HU);

            if (!npc_barnacle_swallow.GetBool()) return;
            m_flNextBloodTime = 0.0f;
            m_nBloodColor = enemyNpc.GetBloodColor();
            m_vecBloodPos = Origin - Up * (20 * HU);
            SprayBlood();
        }

        static bool IsZombie(GNPC npc) => npc && (npc.NpcClass.IndexOf("Zombie", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
            npc.GetType().Name.IndexOf("Zombie", System.StringComparison.OrdinalIgnoreCase) >= 0);

        static bool IsPoisonous(GNPC victim)
        {
            if (!victim) return false;
            if (victim is Headcrab hc && hc.headcrabType == HeadcrabType.Poison) return true;
            if (victim is Antlion a && a.isWorker) return true;
            return false;
        }

        void SprayBlood()
        {
            if (Time.time < m_flNextBloodTime) return;
            m_flNextBloodTime = Time.time + 0.2f;
            Vector3 jitter = Random.insideUnitSphere * (8 * HU); jitter.y = 0;
            BloodSpray(m_vecBloodPos + jitter, Vector3.down, m_nBloodColor, Random.Range(4, 9));
        }

        static void BloodSpray(Vector3 pos, Vector3 dir, Color color, int amount)
        {
            BloodSystem.SplashBlood(pos, amount * 0.25f, color == Color.clear ? null : new[] { color.r, color.g, color.b });
        }

        void SwallowPrey()
        {
            if (IsActivityFinished())
                SetActivity(m_Activity == ACT_BARNACLE_BITE_HUMAN ? ACT_BARNACLE_CHEW_HUMAN : ACT_BARNACLE_CHEW_SMALL_THINGS);

            Vector3 vecSwallowPos = m_hTongueTip.transform.position - Up * (m_flVictimHeight * HU);
            if (Random.Range(0, 26) == 0) EmitSound(NPC_Barnacle_Digest);

            if (Origin.y - vecSwallowPos.y <= 0)
            {
                m_bSwallowingPrey = false;
                m_hTongueTip.SetShadow(Vector3.zero);
                m_flDigestFinish = 0.48f;
            }
            if (npc_barnacle_swallow.GetBool()) SprayBlood();
        }

        void DetachRagdoll()
        {
            if (ragdollJoint) Destroy(ragdollJoint);
            ragdollJoint = null;
            grabbedBone = null;
            ragdollBones.Clear();
        }

        void RemoveRagdoll(bool bDestroyRagdoll)
        {
            if (m_pConstraint) Destroy(m_pConstraint);
            m_pConstraint = null;
            if (!m_hRagdoll) return;
            DetachRagdoll();
            if (bDestroyRagdoll || (enemyNpc && !enemyNpc.IsDead)) Destroy(m_hRagdoll);
            else foreach (var c in m_hRagdoll.GetComponentsInChildren<Collider>()) c.excludeLayers = 0;
            m_hRagdoll = null;
            if (m_hTongueTip) m_hTongueTip.SetSpringConstant(BARNACLE_TONGUE_SPRING_CONSTANT_LOWERING);
            if (enemyNpc) ReleaseNpc(enemyNpc);
        }

        void LostPrey(bool bRemoveRagdoll)
        {
            if (HasEnemy)
            {
                SetEnemyCollisions(true);
                Lifted.Remove(EnemyHandle());
                if (enemyNpc)
                {
                    if (m_hRagdoll) FollowRagdoll();
                    else ReleaseNpc(enemyNpc);
                    if (enemyNpc.IsDead && bRemoveRagdoll) Destroy(enemyNpc.gameObject, 0.01f);
                }
                if (enemyIsPlayer) ReleasePlayer();
            }
            RemoveRagdoll(bRemoveRagdoll);
            m_bLiftingPrey = false;
            m_bSwallowingPrey = false;
            m_bSwallowingPoison = false;
            enemyIsPlayer = false; enemyNpc = null; enemyBody = null; enemyRoot = null;
            m_vecTipDrawOffset = Vector3.zero;

            if (m_hTongueTip && m_hTongueTip.InShadow)
            {
                m_hTongueTip.Teleport(WorldSpaceCenter());
                m_hTongueTip.SetSpringConstant(BARNACLE_TONGUE_SPRING_CONSTANT_LOWERING);
                m_hTongueTip.RemoveShadow();
            }
        }

        public void InputLetGo()
        {
            if (!HasEnemy) return;
            if (!enemyIsPlayer) m_hLastSpitEnemy = EnemyHandle();
            LostPrey(false);
        }

        internal void OnTongueTipUpdated()
        {
            m_vecTip = m_hTongueTip.transform.position;
        }

        void UpdateTongue()
        {
            if (!m_hTongueTip) return;
            float flRestStretch = BARNACLE_TONGUE_TIP_MASS * (Physics.gravity.magnitude / HU) / BARNACLE_TONGUE_SPRING_CONSTANT_HANGING;
            flRestStretch += 4;
            m_hTongueTip.SetSpringLength((m_flAltitude - flRestStretch) * HU);
        }

        void SpawnDeathGibs()
        {
            bool bDroppedAny = false;
            foreach (var g in m_szGibNames)
                if (Random.Range(0, 2) == 1) { SpawnGib(g, 32); bDroppedAny = true; }
            if (!bDroppedAny) SpawnGib(m_szGibNames[0], 32);
        }

        void SpawnGib(string path, float velocity)
        {
            var b = new Bounds(Origin - Up * (20 * HU), new Vector3(32, 40, 32) * HU);
            HL2Props.SpawnSpecificGibs(b, Vector3.zero, velocity, velocity, new[] { path });
        }

        public void TakeDamageClub(float damage) => base.TakeDamage(Mathf.Max(damage, CurrentHealth), DamageType.Normal);

        protected override void ApplyDamageAmount(float amount, string context)
        {
            if (IsDead || dying) return;
            if (m_Activity == ACT_IDLE) SetActivity(ACT_SMALL_FLINCH);
            if (!string.IsNullOrEmpty(lastAttacker) && lastAttacker.IndexOf("Alyx", System.StringComparison.OrdinalIgnoreCase) >= 0) amount *= 2f;
            DropTongue();
            base.ApplyDamageAmount(amount, context);
        }

        public override void OnBleedEffect(Vector3 hit, float size = 1f) => BloodSpray(hit, Vector3.down, GetBloodColor(), Mathf.RoundToInt(4 * size));

        protected override void OnDie()
        {
            dying = true;
            foreach (var c in myColliders) if (c && !c.isTrigger && c.transform == transform) c.enabled = false;

            if (HasEnemy) LostPrey(false);
            else if (m_bSwallowingPrey && m_hRagdoll)
            {
                m_hTongueTip.SetShadow(Vector3.zero);
                DetachRagdoll();
                foreach (var c in m_hRagdoll.GetComponentsInChildren<Collider>()) c.excludeLayers = 0;
            }
            else LostPrey(true);

            if ((SpawnFlagsBits & SF_BARNACLE_CHEAP_DEATH) == 0 || Random.Range(0, 2) == 1) SpawnDeathGibs();

            BloodSpray(Origin, Vector3.down, new Color(.55f, 0, 0), 8);
            if (Physics.Raycast(Origin, Vector3.down, out var bloodTrace, 256 * HU, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                DecalSystem.ProjectBlood(bloodTrace, new Color(.55f, 0, 0), 1f);

            EmitSound(NPC_Barnacle_Die);
            SetActivity(ACT_DIESIMPLE);
            nextDeathThink = Time.time + 0.1f;
            lastThink = Time.time;
        }

        void WaitTillDead()
        {
            if (IsActivityFinished() && animator) animator.speed = 0f;
            float goalAltitude = BARNACLE_DEAD_TONGUE_ALTITUDE;
            if (Physics.Raycast(m_vecRoot, Vector3.down, out var tr, 256 * HU, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                float distToFloor = (m_vecRoot - tr.point).magnitude / HU;
                float clearance = distToFloor - goalAltitude;
                if (clearance < BARNACLE_MIN_DEAD_TONGUE_CLEARANCE)
                    goalAltitude = distToFloor - BARNACLE_MIN_DEAD_TONGUE_CLEARANCE > distToFloor * .5f
                        ? distToFloor - BARNACLE_MIN_DEAD_TONGUE_CLEARANCE : distToFloor * .5f;
            }

            bool bTongueInPosition = false;
            float flDist = (m_vecRoot.y - m_vecTip.y) / HU;
            if (Mathf.Abs(flDist - goalAltitude) > 20.0f)
            {
                float dt = Time.time - lastThink;
                SetAltitude(m_flAltitude >= goalAltitude
                    ? Mathf.Max(goalAltitude, m_flAltitude - m_flBarnaclePullSpeed * dt)
                    : Mathf.Min(goalAltitude, m_flAltitude + m_flBarnaclePullSpeed * dt));
            }
            else if (m_hTongueTip)
            {
                Vector3 vel = m_hTongueTip.body.linearVelocity / HU;
                if (vel.sqrMagnitude < 1.0f)
                {
                    m_hTongueTip.SetSpringConstant(BARNACLE_TONGUE_SPRING_CONSTANT_HANGING);
                    if (Mathf.Abs(flDist - goalAltitude) > 1.0f) SetAltitude(m_flAltitude + (flDist > goalAltitude ? -1f : 1f));
                    else if (vel.sqrMagnitude < 0.01f) bTongueInPosition = Mathf.Abs(flDist - goalAltitude) <= 1.0f;
                }
            }

            if (IsActivityFinished() && bTongueInPosition)
            {
                if (m_hTongueTip) Destroy(m_hTongueTip.gameObject);
                if (m_hTongueRoot) Destroy(m_hTongueRoot.gameObject);
                m_hTongueTip = m_hTongueRoot = null;
                dead = true;
            }
            else UpdateTongue();
            lastThink = Time.time;
        }

        internal struct TouchTarget
        {
            public bool valid, player; public GNPC npc; public Rigidbody body; public Transform root; public Object handle;
        }

        TouchTarget TongueTouchEnt(out float pflLength)
        {
            float length = 2048f;
            var hits = Physics.RaycastAll(Origin, Vector3.down, 2048f * HU, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (var h in hits)
            {
                if (IsMine(h.collider)) continue;
                bool lastSpit = m_hLastSpitEnemy && (h.collider.attachedRigidbody == m_hLastSpitEnemy ||
                    (m_hLastSpitEnemy is GameObject go && h.collider.transform.IsChildOf(go.transform)) ||
                    (m_hLastSpitEnemy is Component comp && h.collider.transform.IsChildOf(comp.transform)));
                bool world = !h.collider.attachedRigidbody && !h.collider.GetComponentInParent<GNPC>() && !IsPlayerCollider(h.collider);
                if (!world && !lastSpit) continue;
                length = h.distance / HU;
                break;
            }
            length = Mathf.Max(8, length - m_flRestUnitsAboveGround);
            pflLength = length;

            var result = new TouchTarget();
            Vector3 center = Origin - Up * (length * HU * 0.5f);
            Vector3 half = new Vector3(BARNACLE_CHECK_SPACING, length * 0.5f, BARNACLE_CHECK_SPACING) * HU;
            var found = Physics.OverlapBox(center, half, Quaternion.identity, Physics.AllLayers, QueryTriggerInteraction.Collide);
            int count = 0;
            foreach (var col in found)
            {
                if (count++ >= 10) break;
                if (IsMine(col)) continue;
                if (IsPlayerCollider(col))
                {
                    if (col.isTrigger || Lifted.Contains(GorillaTagger.Instance) || GNPC.noTarget.GetBool() || !PlayerAlive) continue;
                    result = new TouchTarget { valid = true, player = true, handle = GorillaTagger.Instance };
                    break;
                }
                var npc = col.GetComponentInParent<GNPC>();
                if (npc && npc.CanBeTargeted)
                {
                    if (npc == this || npc is Barnacle || npc is RetroBarnacle || Lifted.Contains(npc) || npc.IsDead || col.isTrigger) continue;
                    if (!npc.RagdollCounterpart && npc.TryGetComponent<Rigidbody>(out var nb) && !nb.isKinematic && nb.mass > BARNACLE_TONGUE_MAX_LIFT_MASS) continue;
                    pflLength = Mathf.Max(8, Mathf.Abs(Origin.y - npc.WorldSpaceCenter().y) / HU - m_flRestUnitsAboveGround);
                    result = new TouchTarget { valid = true, npc = npc, root = npc.transform, handle = npc };
                    break;
                }
                var body = col.attachedRigidbody;
                if (body && !body.isKinematic && body.mass <= BARNACLE_TONGUE_MAX_LIFT_MASS && !Lifted.Contains(body))
                {
                    if (col.isTrigger && Vector2.Distance(new Vector2(Origin.x, Origin.z), new Vector2(body.worldCenterOfMass.x, body.worldCenterOfMass.z)) > 16 * HU) continue;
                    if (col.isTrigger) continue;
                    pflLength = Mathf.Max(8, Mathf.Abs(Origin.y - body.worldCenterOfMass.y) / HU - m_flRestUnitsAboveGround);
                    result = new TouchTarget { valid = true, body = body, root = body.transform, handle = body };
                    break;
                }
            }
            return result;
        }

        void EmitSound(AudioClip[] set)
        {
            if (set == null || set.Length == 0 || !voice) return;
            var clip = set[Random.Range(0, set.Length)];
            if (clip) voice.PlayOneShot(clip);
        }

        void SetActivity(string act)
        {
            if (m_Activity == act && !IsActivityFinished()) return;
            int total = 0;
            foreach (var s in Sequences) if (s.act == act) total += s.weight;
            if (total == 0) return;
            int pick = Random.Range(0, total);
            foreach (var s in Sequences)
            {
                if (s.act != act) continue;
                if ((pick -= s.weight) >= 0) continue;
                m_Activity = act;
                activityHash = Animator.StringToHash(s.seq);
                activityStart = Time.time;
                if (animator && animator.isActiveAndEnabled) { animator.speed = 1f; animator.Play(activityHash, 0, 0f); animator.Update(0f); }
                return;
            }
        }

        void SetPlaybackRate(float rate) { if (animator) animator.speed = rate; }

        bool IsActivityFinished()
        {
            if (!animator || !animator.isActiveAndEnabled) return Time.time - activityStart > 1f;
            var st = animator.GetCurrentAnimatorStateInfo(0);
            if (st.shortNameHash != activityHash) return Time.time - activityStart > 0.2f;
            return st.normalizedTime >= 1f;
        }

        internal void HandleAnimEvent(AnimationEvent e)
        {
            if (IsNetworkReplica) return;
            switch (e.intParameter)
            {
                case BARNACLE_AE_PUKEGIB: SpawnGib("Gibs/hgibs_rib", 50); break;
                case BARNACLE_AE_BITE: BitePrey(); break;
                case BARNACLE_AE_SPIT: SpitPrey(); break;
                case AE_CL_CREATE_PARTICLE_EFFECT:
                    if (innards) for (int i = 0; i < 3; i++) this.DelayedAction(i * 0.25f, () => { if (innards) BloodSpray(innards.position, Vector3.down, GetBloodColor(), 6); });
                    break;
            }
        }

        // valve's barnacle has no driver's seat. you get to be the ceiling, little treat
        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            if (HasEnemy) { InputLetGo(); return true; }
            DropTongue();
            return true;
        }

        public override void FixedUpdate()
        {
            if (dying && !dead && Time.time >= nextDeathThink)
            {
                nextDeathThink = Time.time + 0.1f;
                WaitTillDead();
            }
            if (IsNetworkReplica || !m_hTongueTip) return;

            if (enemyIsPlayer && GTPlayer.Instance)
            {
                m_hTongueTip.body.AddForce(Physics.gravity * PLAYER_SHADOW_MASS, ForceMode.Force);
                var p = GTPlayer.Instance;
                Vector3 headOffset = PlayerEye() - p.transform.position;
                Vector3 target = m_hTongueTip.transform.position - headOffset;
                p.transform.position = target;
                p.lastHeadPosition = target;
                if (p.turnParent) p.turnParent.transform.rotation = playerRotation;
                if (GTHealth.Instance) GTHealth.Instance.DoLaunch(Vector3.zero);
            }
            else if (enemyNpc && !m_hRagdoll && m_hTongueTip)
            {
                var rb = enemyNpc.GetComponent<Rigidbody>();
                float mass = rb ? rb.mass : 60f;
                m_hTongueTip.body.AddForce(Physics.gravity * mass, ForceMode.Force);
                enemyNpc.transform.position = m_hTongueTip.transform.position + victimFollowOffset;
            }
        }

        internal Vector3 ReplicaTip;
        internal float ReplicaAltitude, ReplicaUntil;

        void LateUpdate()
        {
            bool remote = IsNetworkReplica && Time.unscaledTime < ReplicaUntil;
            if (!remote && !m_hTongueTip && !dead) return;
            rope.root = m_vecRoot;
            rope.tipIdeal = remote ? ReplicaTip : m_vecTip + m_vecTipDrawOffset;
            rope.Simulate(Time.deltaTime, remote ? ReplicaAltitude : m_flAltitude);
            if (tongueBones == null || tongueBones[0] == null) return;
            Vector3 prev = baseBone ? baseBone.position : m_vecRoot;
            Vector3 prevRight = transform.right;
            Vector3 fwd = Vector3.down;
            for (int i = 0; i <= BarnacleRope.Points; i++)
            {
                Vector3 cur = i == BarnacleRope.Points ? rope.nodes[BarnacleRope.Points - 1] : rope.nodes[i];
                var bone = tongueBones[i];
                if (!bone) continue;
                bone.position = cur;
                if (i != BarnacleRope.Points)
                {
                    fwd = cur - prev;
                    if (fwd.magnitude < 1e-3f * HU) fwd = Vector3.up; else fwd.Normalize();
                }
                Vector3 right = (prevRight - Vector3.Dot(prevRight, fwd) * fwd).normalized;
                if (right.sqrMagnitude < 1e-6f) right = transform.right;
                bone.rotation = Quaternion.LookRotation(fwd, Vector3.Cross(fwd, right));
                prev = cur;
                prevRight = right;
            }
        }

        protected override void OnDestroy()
        {
            if (HasEnemy) LostPrey(true);
            if (m_hTongueTip) Destroy(m_hTongueTip.gameObject);
            if (m_hTongueRoot) Destroy(m_hTongueRoot.gameObject);
            base.OnDestroy();
        }

        static readonly (float speedSq, float damage)[] barnacleLinearTable = { (150 * 150, 5), (250 * 250, 10), (350 * 350, 50), (500 * 500, 100), (1000 * 1000, 500) };
        static readonly (float speedSq, float damage)[] barnacleAngularTable = { (100 * 100, 35), (200 * 200, 50), (250 * 250, 500) };

        void OnCollisionEnter(Collision c)
        {
            if (dying || IsDead || !c.rigidbody || c.rigidbody.isKinematic) return;
            float mass = c.rigidbody.mass;
            if (mass < 2) return;
            float linSq = (c.relativeVelocity / HU).sqrMagnitude;
            float angSq = (c.rigidbody.angularVelocity * Mathf.Rad2Deg).sqrMagnitude;
            float damage = 0;
            if (linSq >= 24 * 24)
            {
                float scaled = linSq * (mass >= 500 ? 4f : 1f);
                foreach (var e in barnacleLinearTable) if (scaled >= e.speedSq) damage = e.damage;
                if (mass < 5) { damage = linSq > 36 * 36 ? Mathf.Min(damage, 5) : 0; }
            }
            if (angSq >= 360 * 360) foreach (var e in barnacleAngularTable) if (angSq >= e.speedSq) damage = Mathf.Max(damage, e.damage);
            if (damage > 0) TakeDamage(damage, DamageType.Crush, c.GetContact(0).point, c.GetContact(0).normal, "PhysicsImpact");
        }
    }

    public class BarnacleTongueTip : MonoBehaviour
    {
        internal Rigidbody body;
        internal BarnacleTongueTip root;
        Barnacle m_hBarnacle;
        float constant, damping, relativeDamping, naturalLength;
        Vector3 shadowVelocity;
        internal bool InShadow { get; private set; }

        static BarnacleTongueTip Make(string name, Vector3 at)
        {
            var go = new GameObject(name);
            go.transform.position = at;
            var tip = go.AddComponent<BarnacleTongueTip>();
            tip.body = go.AddComponent<Rigidbody>();
            tip.body.automaticInertiaTensor = false;
            tip.body.automaticCenterOfMass = false;
            tip.body.centerOfMass = Vector3.zero;
            tip.body.inertiaTensor = Vector3.one;
            tip.body.interpolation = RigidbodyInterpolation.Interpolate;
            return tip;
        }

        internal static BarnacleTongueTip CreateTongueRoot(Vector3 origin)
        {
            var r = Make("npc_barnacle_tongue_root", origin);
            r.body.isKinematic = true;
            r.body.mass = 50000f;
            return r;
        }

        internal static BarnacleTongueTip CreateTongueTip(Barnacle barnacle, BarnacleTongueTip tongueRoot, Vector3 origin)
        {
            var t = Make("npc_barnacle_tongue_tip", origin);
            t.m_hBarnacle = barnacle;
            t.root = tongueRoot;
            t.body.mass = 100f;
            t.body.linearDamping = 3f;
            t.body.angularDamping = 3f;
            t.body.useGravity = true;
            t.constant = 10000f;
            t.damping = 20f;
            t.relativeDamping = 10f;
            t.naturalLength = (origin - tongueRoot.transform.position).magnitude;
            return t;
        }

        internal void SetSpringConstant(float k) => constant = k;
        internal void SetSpringLength(float meters) => naturalLength = Mathf.Max(0f, meters);

        internal void Teleport(Vector3 pos)
        {
            body.position = pos; transform.position = pos;
            body.linearVelocity = Vector3.zero;
        }

        internal void SetShadow(Vector3 velocity)
        {
            InShadow = true;
            shadowVelocity = velocity;
            body.isKinematic = true;
        }

        internal void RemoveShadow()
        {
            InShadow = false;
            shadowVelocity = Vector3.zero;
            body.isKinematic = false;
            body.useGravity = true;
            body.linearVelocity = Vector3.zero;
        }

        void FixedUpdate()
        {
            if (!root || !m_hBarnacle) return;
            if (InShadow)
            {
                body.MovePosition(body.position + shadowVelocity * Time.fixedDeltaTime);
            }
            else if (!body.isKinematic)
            {
                Vector3 d = root.body.position - body.position;
                float len = d.magnitude;
                if (len > 1e-5f)
                {
                    Vector3 dir = d / len;
                    float stretch = len - naturalLength;
                    float relSpeed = Vector3.Dot(body.linearVelocity - root.body.linearVelocity, dir);
                    float force = constant * stretch - (damping + relativeDamping) * relSpeed;
                    body.AddForce(dir * force, ForceMode.Force);
                }
            }
            m_hBarnacle.OnTongueTipUpdated();
        }
    }

    public class BarnacleRope
    {
        public const int Points = 7;
        public readonly Vector3[] nodes = new Vector3[Points];
        readonly Vector3[] prev = new Vector3[Points];
        public Vector3 root, tipIdeal;
        Vector3 tipPrevious;
        float springDist, predictedTime;
        int curStep;
        const float TimeStep = 1f / 50f, Damp = 0.98f;
        const float TONGUE_GRAVITY = -1000f, TIP_SNAP_FACTOR = 200f;
        float frametime;

        public void Init(Vector3 rootPos, float altitude)
        {
            root = rootPos;
            springDist = altitude / (Points - 1) * HL2Props.HU;
            nodes[0] = prev[0] = rootPos;
            float a = altitude;
            for (int i = 1; i < Points; i++)
            {
                a *= 0.5f;
                nodes[i] = prev[i] = nodes[i - 1] - Vector3.up * (a * HL2Props.HU);
            }
            tipPrevious = nodes[Points - 1];
            tipIdeal = tipPrevious;
        }

        Vector3 VisualTip()
        {
            float move = TIP_SNAP_FACTOR * HL2Props.HU * frametime;
            Vector3 d = tipIdeal - tipPrevious;
            return d.sqrMagnitude > move * move ? tipPrevious + d.normalized * move : tipIdeal;
        }

        public void Simulate(float dt, float altitude)
        {
            frametime = dt;
            predictedTime += dt;
            int newStep = Mathf.CeilToInt(predictedTime / TimeStep);
            int steps = Mathf.Min(newStep - curStep, 20);
            float mul = TimeStep * TimeStep * 0.5f;
            Vector3 accel = new Vector3(0, TONGUE_GRAVITY * HL2Props.HU, 0);
            for (int s = 0; s < steps; s++)
            {
                for (int i = 0; i < Points; i++)
                {
                    Vector3 p = nodes[i];
                    nodes[i] = nodes[i] + (nodes[i] - prev[i]) * Damp + accel * mul;
                    prev[i] = p;
                }
                ApplyConstraints();
            }
            curStep = newStep;
            springDist = Mathf.Max(altitude / (Points - 1), 0) * HL2Props.HU;
            tipPrevious = VisualTip();
        }

        void ApplyConstraints()
        {
            for (int it = 0; it < 3; it++)
            {
                for (int i = 0; i < Points - 1; i++)
                {
                    Vector3 to = nodes[i] - nodes[i + 1];
                    float distSq = to.sqrMagnitude;
                    if (distSq > springDist * springDist)
                    {
                        float dist = Mathf.Sqrt(distSq);
                        to *= 1 - springDist / dist;
                        nodes[i] -= to * 0.5f;
                        nodes[i + 1] += to * 0.5f;
                    }
                }
                nodes[0] = root;
                nodes[Points - 1] = VisualTip();
            }
        }
    }

    public class BarnacleAnimEvents : MonoBehaviour
    {
        internal Barnacle owner;
        public void HandleAnimEvent(AnimationEvent e) { if (owner) owner.HandleAnimEvent(e); }
    }
}
