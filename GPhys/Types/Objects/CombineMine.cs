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
using System;
using System.Collections.Generic;
using UnityEngine;
using static GPhys.Types.GTHealth;
using Random = UnityEngine.Random;

namespace GPhys.Types.Objects
{
    public class CombineMine : GNPC
    {
        public override string NpcClass => "Combine";
        public override bool CanBeTargeted => false;

        const float HU = HL2Props.HU;

        public enum State
        {
            Dormant = 0,
            Deploy,
            Captive,
            Armed,
            Triggered,
            Launched,
            Idle = Deploy,
            Carried = Deploy,
        }

        public const int MINE_MODIFICATION_NORMAL = 0;
        public const int MINE_MODIFICATION_CAVERN = 1;

        const int BOUNCEBOMB_MAX_FLIPS = 5;
        const float BOUNCEBOMB_RADIUS = 24f;
        const float BOUNCEBOMB_HOOK_RANGE = 64f;
        const float BOUNCEBOMB_WARN_RADIUS = 245f;
        const float BOUNCEBOMB_DETONATE_RADIUS = 100f;
        const float BOUNCEBOMB_EXPLODE_RADIUS = 125f;
        const float BOUNCEBOMB_EXPLODE_DAMAGE = 150f;
        const float BOUNCEBOMB_DANGER_RADIUS = 300f;
        const float BOUNCEBOMB_DANGER_TIME = 1f;
        const float MINE_MIN_PROXIMITY_SQR = 676f;

        const float PHYS_MASS = 10f;
        const float PHYS_INERTIA = 0.4f * PHYS_MASS * 0.253f * 0.253f;

        enum PhysGunPickup_t { PICKED_UP_BY_CANNON, PUNTED_BY_CANNON, PICKED_UP_BY_PLAYER }
        enum PhysGunDrop_t { DROPPED_BY_PLAYER, THROWN_BY_PLAYER, DROPPED_BY_CANNON, LAUNCHED_BY_CANNON }

        static readonly Dictionary<string, string> sounds = new()
        {
            ["NPC_CombineMine.Hop"] = "rm_rmine_blip3",
            ["NPC_CombineMine.FlipOver"] = "rm_rmine_blip3",
            ["NPC_CombineMine.TurnOn"] = "rm_combine_mine_deploy1",
            ["NPC_CombineMine.TurnOff"] = "rm_combine_mine_deactivate1",
            ["NPC_CombineMine.OpenHooks"] = "blade_in",
            ["NPC_CombineMine.CloseHooks"] = "blade_cut",
        };

        public int m_iMineState;
        public float m_flExplosionDelay = 0.5f;
        public bool m_bBounce = true;
        public bool m_bAwake;
        public Transform m_hNearestNPC;
        public float m_flHookPositions;
        public bool m_bLockSilently = true;
        public bool m_bFoeNearest;
        public float m_flIgnoreWorldTime;
        public bool m_bDisarmed;
        public int m_iModification = MINE_MODIFICATION_NORMAL;
        public bool m_bPlacedByPlayer;
        public event Action PulledUp;
        public bool m_bHeldByPhysgun;
        public int m_iFlipAttempts;
        public float m_flTimeGrabbed = float.MaxValue;
        public float m_flLastPhysicsInfluenceTime = -100f;
        public string m_hPhysicsAttacker;
        public Color32 m_LastSpriteColor;

        ConfigurableJoint m_pConstraint;
        Action m_pfnThink;
        Action<Collider> m_pfnTouch;
        float m_flNextThink;

        public Rigidbody rb;
        public Animator animator;
        ParticleSystem m_hSprite;
        AudioSource m_pWarnSound, weaponChan;
        float warnVolTarget, warnVolRate;
        float poseHooks;

        public State currentState
        {
            get => (State)m_iMineState;
            set => SetMineState((int)value);
        }

        public bool launchedByPhysGun
        {
            get => m_iMineState == (int)State.Launched;
            set { if (value) OnPhysGunDrop(PhysGunDrop_t.LAUNCHED_BY_CANNON); }
        }
        public void TryPickupPhysgun() => OnPhysGunPickup(PhysGunPickup_t.PICKED_UP_BY_CANNON);
        public void TryDropPhysgun() => OnPhysGunDrop(PhysGunDrop_t.DROPPED_BY_CANNON);

        protected override void Start()
        {
            maxHealth = int.MaxValue;
            isCombine = true;
            isMachineryOrPowerful = true;
            deathCreatesRagdoll = false;
            rb = GetComponent<Rigidbody>();
            animator = GetComponentInChildren<Animator>();
            m_hSprite = GetComponentInChildren<ParticleSystem>();
            base.Start();
            Spawn();
        }

        public override bool CanBleed => false;
        public override bool DeflectProjectiles() => true;

        void Spawn()
        {
            weaponChan = MakeSource("CHAN_WEAPON");
            m_pWarnSound = MakeSource("CHAN_STATIC");
            m_pWarnSound.clip = GSounds.Get("rm_combine_mine_active_loop1");
            m_pWarnSound.loop = true;

            Wake(false);
            m_flHookPositions = 0;
            SetHealth(100);
            m_bBounce = true;
            OpenHooks(true);
            m_bHeldByPhysgun = false;
            m_iFlipAttempts = 0;

            if (!transform.parent) CreateVPhysics();
            m_flTimeGrabbed = float.MaxValue;

            SetMineState(m_bDisarmed ? (int)State.Dormant : (int)State.Deploy);

            if (m_iModification == MINE_MODIFICATION_CAVERN)
            {
                m_bPlacedByPlayer = true;
            }
        }

        void CreateVPhysics()
        {
            if (!rb) return;
            rb.isKinematic = false;
            rb.mass = PHYS_MASS;
            rb.linearDamping = 0f;
            rb.angularDamping = 0f;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.WakeUp();
        }

        AudioSource MakeSource(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.spatialBlend = 1f;
            s.playOnAwake = false;
            s.dopplerLevel = 0f;
            s.rolloffMode = AudioRolloffMode.Logarithmic;
            s.minDistance = 1f;
            s.maxDistance = CombineTurrets.SoundLevelRadius(80f) * HU;
            try { s.outputAudioMixerGroup = Plugin.Instance.mainMixer.FindMatchingGroups("Sounds")[0]; }
            catch (Exception e) { Log.Chatty($"combine mine couldnt find the sounds mixer: {e.Message}"); }
            return s;
        }

        void EmitSound(string name)
        {
            if (!sounds.TryGetValue(name, out var wave) || !weaponChan) return;
            var clip = GSounds.Get(wave);
            if (!clip) return;
            weaponChan.Stop();
            weaponChan.clip = clip;
            weaponChan.volume = 0.8f;
            weaponChan.pitch = Random.Range(95, 106) / 100f;
            weaponChan.Play();
        }

        void SoundChangeVolume(float volume, float deltaTime)
        {
            warnVolTarget = volume;
            warnVolRate = deltaTime > 0f ? Mathf.Abs(volume - (m_pWarnSound ? m_pWarnSound.volume : 0f)) / deltaTime : float.MaxValue;
        }

        void SetThink(Action think) => m_pfnThink = think;
        void SetTouch(Action<Collider> touch) => m_pfnTouch = touch;
        void SetNextThinkTime(float time) => m_flNextThink = time;

        protected override void Think() { }

        protected override void Update()
        {
            base.Update();
            if (IsNetworkReplica || isDead) return;

            if (m_pWarnSound)
            {
                m_pWarnSound.volume = Mathf.MoveTowards(m_pWarnSound.volume, warnVolTarget, warnVolRate * Time.deltaTime);
                m_pWarnSound.pitch = 1f;
            }

            poseHooks = Mathf.MoveTowards(poseHooks, m_flHookPositions / BOUNCEBOMB_HOOK_RANGE, 10f * Time.deltaTime);
            if (animator) animator.SetFloat("Height", poseHooks);

            if (m_pfnThink != null && Time.time >= m_flNextThink)
            {
                var think = m_pfnThink;
                m_flNextThink = float.MaxValue;
                think();
            }
        }

        void SetPoseParameterAllHooks(float value) => m_flHookPositions = value;

        public override string GetCurrentState() => ((State)m_iMineState).ToString();

        public override void HandleForceChangeState(string newState)
        {
            if (Enum.TryParse(newState, out State parsed)) SetMineState((int)parsed);
        }

        protected override void HandleStateChange() { }

        public void SetMineState(int iState)
        {
            m_iMineState = iState;
            switch ((State)iState)
            {
                case State.Dormant:
                    SoundChangeVolume(0f, 0.1f);
                    UpdateLight(false, 0, 0, 0, 0);
                    SetThink(null);
                    break;

                case State.Captive:
                    SoundChangeVolume(0f, 0.2f);
                    OpenHooks();
                    DestroyConstraint();
                    UpdateLight(true, 0, 0, 255, 190);
                    SetThink(CaptiveThink);
                    SetNextThinkTime(Time.time + 0.1f);
                    SetTouch(null);
                    break;

                case State.Deploy:
                    OpenHooks(true);
                    UpdateLight(true, 0, 0, 255, 190);
                    SetThink(SettleThink);
                    SetTouch(null);
                    SetNextThinkTime(Time.time + 0.1f);
                    break;

                case State.Armed:
                    UpdateLight(false, 0, 0, 0, 0);
                    SetThink(SearchThink);
                    SetNextThinkTime(Time.time + 0.1f);
                    break;

                case State.Triggered:
                {
                    OpenHooks();
                    DestroyConstraint();

                    ScentManager.CreateScent(ScentManager.ScentType.Position, ScentManager.Scents.SmellDanger, transform.position, BOUNCEBOMB_DANGER_RADIUS * HU, BOUNCEBOMB_DANGER_TIME, true);
                    Antlion.InsertSound(Antlion.SoundType.Danger, transform.position, BOUNCEBOMB_DANGER_RADIUS, BOUNCEBOMB_DANGER_TIME, this);
                    SoundChangeVolume(0f, 0.2f);
                    SetTouch(ExplodeTouch);

                    Vector3 vecNudge = new Vector3(Random.Range(-1f, 1f), Random.Range(-1f, 1f), 1.5f) * 350f;
                    if (rb) rb.WakeUp();
                    ApplyForceCenter(vecNudge);
                    ApplyTorqueCenter(new Vector3(10 + Random.Range(0f, 20f), 10 + Random.Range(0f, 20f), 0));

                    m_flIgnoreWorldTime = Time.time + 1.0f;
                    UpdateLight(true, 255, 0, 0, 190);

                    if (m_iModification == MINE_MODIFICATION_CAVERN)
                    {
                        SetThink(CavernBounceThink);
                        SetNextThinkTime(Time.time + 0.15f);
                    }
                    else
                    {
                        SetThink(BounceThink);
                        SetNextThinkTime(Time.time + 0.5f);
                    }
                    break;
                }

                case State.Launched:
                    UpdateLight(true, 255, 0, 0, 190);
                    SetThink(null);
                    SetNextThinkTime(Time.time + 0.5f);
                    SetTouch(ExplodeTouch);
                    break;

                default:
                    Log.Chatty($"**unknown mine state: {iState}");
                    break;
            }
        }

        static Vector3 HL2ToUnity(Vector3 v) => new Vector3(-v.y, v.z, v.x);

        void ApplyForceCenter(Vector3 hl2Force)
        {
            if (!rb || rb.isKinematic) return;
            rb.AddForce(HL2ToUnity(hl2Force) / PHYS_MASS * HU, ForceMode.VelocityChange);
        }

        void ApplyTorqueCenter(Vector3 hl2Torque)
        {
            if (!rb || rb.isKinematic) return;
            Vector3 w = -HL2ToUnity(hl2Torque) * Mathf.Deg2Rad / PHYS_INERTIA;
            rb.AddTorque(w, ForceMode.VelocityChange);
        }

        static float CurrentGravity => Mathf.Abs(Physics.gravity.y) / HU;

        public void Flip(Vector3 vecForce, Vector3 torque)
        {
            if (m_iFlipAttempts > BOUNCEBOMB_MAX_FLIPS)
            {
                SetThink(null);
                return;
            }
            EmitSound("NPC_CombineMine.FlipOver");
            ApplyForceCenter(vecForce);
            ApplyTorqueCenter(torque);
            m_iFlipAttempts++;
        }

        bool IsValidLocation()
        {
            Transform pAvoidObject = null;
            float flAvoidForce = 0f;

            Vector3 vecMyPosition = transform.position;
            foreach (var npc in Plugin.SpawnedGNPCs_GNPCType)
            {
                if (npc is CombineMine other && other != this && other)
                {
                    if ((vecMyPosition - other.transform.position).sqrMagnitude / (HU * HU) < MINE_MIN_PROXIMITY_SQR)
                    {
                        pAvoidObject = other.transform;
                        flAvoidForce = 60f;
                        break;
                    }
                }
            }

            if (pAvoidObject)
            {
                Vector3 vecForce = new Vector3(0, 0, PHYS_MASS * 200f);
                Vector3 d = transform.position - pAvoidObject.position;
                Vector3 vecDir = new Vector3(d.z, -d.x, 0f).normalized;
                vecForce += vecDir * PHYS_MASS * flAvoidForce;
                Flip(vecForce, new Vector3(100, 0, 0));
                return false;
            }
            return true;
        }

        static readonly RaycastHit[] traceHits = new RaycastHit[16];
        bool TraceLine(Vector3 start, Vector3 end, out RaycastHit tr, int mask)
        {
            Vector3 d = end - start;
            int n = Physics.RaycastNonAlloc(start, d.normalized, traceHits, d.magnitude, mask, QueryTriggerInteraction.Ignore);
            tr = default;
            float best = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var h = traceHits[i];
                if (h.collider.transform.IsChildOf(transform)) continue;
                if (h.distance < best) { best = h.distance; tr = h; }
            }
            return best < float.MaxValue;
        }

        void Hop(float MINE_MAX_JUMP_HEIGHT, out Vector3 up)
        {
            float height;
            Vector3 origin = transform.position;
            if (TraceLine(origin, origin + Vector3.up * MINE_MAX_JUMP_HEIGHT * HU, out var tr, groundLayer)
                && tr.rigidbody && !tr.rigidbody.isKinematic)
            {
                height = MINE_MAX_JUMP_HEIGHT;
            }
            else
            {
                float endZ = tr.collider ? tr.point.y : origin.y + MINE_MAX_JUMP_HEIGHT * HU;
                height = (endZ - origin.y) / HU - BOUNCEBOMB_RADIUS;
                if (height < 0.1f) height = 0.1f;
            }

            float time = Mathf.Sqrt(height / (0.5f * CurrentGravity));
            float velocity = CurrentGravity * time;
            up = transform.up;
            if (rb)
            {
                rb.WakeUp();
                rb.AddForce(up * velocity * HU, ForceMode.VelocityChange);
            }
        }

        Vector3 NearestSmoothedVelocity()
        {
            if (!m_hNearestNPC) return Vector3.zero;
            var body = m_hNearestNPC.GetComponentInParent<Rigidbody>();
            Vector3 v = body ? body.linearVelocity : Vector3.zero;
            if (m_hNearestNPC == GlobalGorillaTransform && GorillaLocomotion.GTPlayer.Instance)
                v = GorillaLocomotion.GTPlayer.Instance.RigidbodyVelocity;
            return v;
        }

        void BounceThink()
        {
            SetNextThinkTime(Time.time + 0.1f);
            if (!rb) return;

            Hop(200f, out _);
            ApplyTorqueCenter(new Vector3(Random.Range(5f, 25f), Random.Range(5f, 25f), 0));

            if (m_hNearestNPC) rb.AddForce(NearestSmoothedVelocity() * 10f / PHYS_MASS, ForceMode.VelocityChange);

            EmitSound("NPC_CombineMine.Hop");
            SetThink(null);
        }

        void CavernBounceThink()
        {
            SetNextThinkTime(Time.time + 0.1f);
            if (!rb) return;

            Hop(78f, out _);
            if (m_hNearestNPC) rb.AddForce(NearestSmoothedVelocity() * 0.65f, ForceMode.VelocityChange);
            ApplyTorqueCenter(new Vector3(Random.Range(15f, 40f), Random.Range(15f, 40f), Random.Range(30f, 60f)));

            EmitSound("NPC_CombineMine.Hop");
            SetThink(ExplodeThink);
            SetNextThinkTime(Time.time + 0.33f);
        }

        void CaptiveThink()
        {
            SetNextThinkTime(Time.time + 0.05f);
            float phase = Mathf.Abs(Mathf.Sin(Time.time * 4.0f)) * BOUNCEBOMB_HOOK_RANGE;
            SetPoseParameterAllHooks(phase);
        }

        bool IsAsleep() => rb && (rb.IsSleeping() || (rb.linearVelocity.sqrMagnitude < 0.0004f && rb.angularVelocity.sqrMagnitude < 0.0025f));

        void SettleThink()
        {
            SetNextThinkTime(Time.time + 0.05f);

            if (transform.parent) return;

            if (!rb || rb.isKinematic && !m_pConstraint)
            {
                CreateVPhysics();
                return;
            }

            if (m_bDisarmed) return;
            if (!IsAsleep() || m_bHeldByPhysgun) return;

            if (TraceLine(transform.position, transform.position - Vector3.up * 1024f * HU, out var tr, groundLayer))
            {
                bool bHop = false;
                var hitBody = tr.rigidbody;
                if (hitBody && !hitBody.isKinematic && hitBody.mass <= 1000f)
                    bHop = true;
                else if (tr.collider.GetComponentInParent<GNPC>() || tr.collider.GetComponentInParent<ExplosiveObject>())
                    bHop = true;

                if (bHop)
                {
                    Vector3 vecForce = new Vector3(Random.Range(-1000f, 1000f), Random.Range(-1000f, 1000f), 2500f);
                    Flip(vecForce, new Vector3(160, 0, 160));
                    return;
                }

                if (transform.up.y <= 0.8f)
                {
                    Flip(new Vector3(0, 0, 2500), new Vector3(60, 0, 0));
                    return;
                }
            }

            if (!IsValidLocation()) return;

            m_pConstraint = gameObject.AddComponent<ConfigurableJoint>();
            m_pConstraint.connectedBody = null;
            m_pConstraint.xMotion = m_pConstraint.yMotion = m_pConstraint.zMotion = ConfigurableJointMotion.Locked;
            m_pConstraint.angularXMotion = m_pConstraint.angularYMotion = m_pConstraint.angularZMotion = ConfigurableJointMotion.Free;
            m_pConstraint.breakForce = 453.6f * 9.81f;
            m_pConstraint.breakTorque = 453.6f * 9.81f;
            CloseHooks();
            SetMineState((int)State.Armed);
        }

        void DestroyConstraint()
        {
            if (m_pConstraint) Destroy(m_pConstraint);
            m_pConstraint = null;
        }

        void OnJointBreak(float force)
        {
            m_pConstraint = null;
            if (rb) rb.isKinematic = false;
        }

        public override bool CanTakeDamageOfType(DamageType type) => false;

        public override void OnHitByObject(float mass, Vector3 basePos)
        {
            if (m_pConstraint || !rb) return;
            base.OnHitByObject(mass, basePos);
        }

        void UpdateLight(bool bTurnOn, byte r, byte g, byte b, byte a)
        {
            if (bTurnOn)
            {
                if (m_hSprite)
                {
                    var main = m_hSprite.main;
                    main.startColor = (Color)new Color32(r, g, b, a);
                    m_hSprite.Clear();
                    m_hSprite.Play();
                }
                m_LastSpriteColor = new Color32(r, g, b, a);
            }
            else
            {
                if (m_hSprite)
                {
                    m_hSprite.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                }
                m_LastSpriteColor = default;
            }
        }

        void Wake(bool bAwake)
        {
            if (m_pWarnSound && !m_pWarnSound.isPlaying)
            {
                m_pWarnSound.volume = 0.8f;
                m_pWarnSound.Play();
            }

            if (bAwake)
            {
                if (m_bFoeNearest)
                {
                    EmitSound("NPC_CombineMine.TurnOn");
                    SoundChangeVolume(0.8f, 0.1f);
                }
                byte r = 0, g = 0;
                if (m_bFoeNearest) r = 255; else g = 255;
                UpdateLight(true, r, g, 0, 190);
            }
            else
            {
                if (m_bFoeNearest) EmitSound("NPC_CombineMine.TurnOff");
                m_hNearestNPC = null;
                SoundChangeVolume(0f, 0.1f);
                UpdateLight(false, 0, 0, 0, 0);
            }
            m_bAwake = bAwake;
        }

        bool IsAwake() => m_bAwake;

        bool FVisible(Vector3 target, Transform who)
        {
            if (!TraceLine(transform.position, target, out var tr, groundLayer)) return true;
            if (tr.collider.transform.IsChildOf(who) || who.IsChildOf(tr.collider.transform.root)) return true;
            return tr.rigidbody && !tr.rigidbody.isKinematic;
        }

        float FindNearestNPC()
        {
            float flNearest = (BOUNCEBOMB_WARN_RADIUS * BOUNCEBOMB_WARN_RADIUS) + 1.0f;
            m_hNearestNPC = null;
            Vector3 origin = transform.position;

            foreach (var pNPC in Plugin.SpawnedGNPCs_GNPCType)
            {
                if (!pNPC || pNPC.IsDead || pNPC == this) continue;
                if (!pNPC.gameObject.activeInHierarchy) continue;
                if (pNPC.EyePosition().y < origin.y) continue;
                if (pNPC is CombineMine) continue;
                if (pNPC is FloorTurret || pNPC is CombineTurrets) continue;

                float flDist = (origin - pNPC.transform.position).sqrMagnitude / (HU * HU);
                if (flDist < flNearest && FVisible(pNPC.WorldSpaceCenter(), pNPC.transform))
                {
                    flNearest = flDist;
                    m_hNearestNPC = pNPC.transform;
                }
            }

            var local = GlobalGorillaTransform;
            if (local && noTarget.GetInt() == 0)
            {
                float flDist = (local.position - origin).sqrMagnitude / (HU * HU);
                if (flDist < flNearest && FVisible(local.position, local))
                {
                    flNearest = flDist;
                    m_hNearestNPC = local;
                }
            }
            foreach (var head in RetroPlayerTargets.RemoteHeads())
            {
                if (!head) continue;
                float flDist = (head.position - origin).sqrMagnitude / (HU * HU);
                if (flDist < flNearest && FVisible(head.position, head))
                {
                    flNearest = flDist;
                    m_hNearestNPC = head;
                }
            }

            if (m_hNearestNPC)
            {
                if (IsFriend(m_hNearestNPC))
                {
                    if (m_bFoeNearest)
                    {
                        UpdateLight(true, 0, 255, 0, 190);
                        m_bFoeNearest = false;
                    }
                }
                else if (!m_bFoeNearest)
                {
                    UpdateLight(true, 255, 0, 0, 190);
                    m_bFoeNearest = true;
                }
            }

            return Mathf.Sqrt(flNearest);
        }

        bool IsFriend(Transform pEntity)
        {
            var npc = pEntity ? pEntity.GetComponentInParent<GNPC>() : null;
            bool bIsCombine = false;
            if (npc)
            {
                if (npc.isNPCTypeThis("Zombie") || npc.isNPCTypeThis("Headcrab") || npc.isNPCTypeThis("Antlion")) return false;
                bIsCombine = npc.IsCombine || npc.NpcClass == "Combine";
            }
            return m_bPlacedByPlayer ? !bIsCombine : bIsCombine;
        }

        void SearchThink()
        {
            if (globalDisableThinking || disableThinking)
            {
                if (IsAwake()) Wake(false);
                SetNextThinkTime(Time.time + 0.5f);
                return;
            }

            SetNextThinkTime(Time.time + 0.1f);

            if (m_pConstraint && Time.time - m_flTimeGrabbed >= 1.0f)
            {
                PulledUp?.Invoke();
                SetMineState((int)State.Captive);
                return;
            }

            float flNearestNPCDist = FindNearestNPC();

            if (flNearestNPCDist <= BOUNCEBOMB_WARN_RADIUS)
            {
                if (!IsAwake()) Wake(true);
            }
            else
            {
                if (IsAwake()) Wake(false);
                return;
            }

            if (flNearestNPCDist <= BOUNCEBOMB_DETONATE_RADIUS && !IsFriend(m_hNearestNPC))
            {
                if (m_bBounce)
                {
                    SetMineState((int)State.Triggered);
                }
                else
                {
                    SetThink(ExplodeThink);
                    SetNextThinkTime(Time.time + m_flExplosionDelay);
                }
            }
        }

        void OnCollisionEnter(Collision c)
        {
            if (IsNetworkReplica || isDead || m_pfnTouch == null) return;
            m_pfnTouch(c.collider);
        }

        bool IsCombatCharacter(Collider c) => c.GetComponentInParent<GNPC>() || PhysGun.IsPlayerCollider(c);

        void ExplodeTouch(Collider pOther)
        {
            if (m_bHeldByPhysgun) return;
            if (pOther.isTrigger) return;

            if (pOther.GetComponentInParent<GPhys.Types.Gore.GibPiece>())
            {
                if (rb && rb.linearVelocity == Vector3.zero) ExplodeThink();
                return;
            }

            if (m_flIgnoreWorldTime > Time.time && !IsCombatCharacter(pOther)) return;

            ExplodeThink();
        }

        string HasPhysicsAttacker(float dt) => Time.time - dt <= m_flLastPhysicsInfluenceTime ? m_hPhysicsAttacker : null;

        void ExplodeThink()
        {
            if (isDead) return;
            UpdateLight(false, 0, 0, 0, 0);
            if (m_pWarnSound) m_pWarnSound.Stop();
            string thrower = HasPhysicsAttacker(0.5f);
            ForceKill(thrower ?? "combine_mine");
        }

        protected override void OnDie()
        {
            foreach (var col in GetComponentsInChildren<Collider>()) col.enabled = false;

            Vector3 origin = transform.position;
            ExplosionLibrary.Instance.ExplodeVisualOnly("Default", origin);
            if (!IsNetworkReplica)
                ExplosionCreate(this, origin, BOUNCEBOMB_EXPLODE_DAMAGE, BOUNCEBOMB_EXPLODE_RADIUS, string.IsNullOrEmpty(lastAttacker) ? "combine_mine" : lastAttacker,
                    m_iModification == MINE_MODIFICATION_CAVERN ? IsFriendlyAlliance : null);
            Destroy(gameObject, 0.001f);
        }

        internal static void ExplosionCreate(GNPC self, Vector3 origin, float damage, float radiusHU, string who, Func<GNPC, bool> ignore = null)
        {
            float radius = radiusHU * HU;
            foreach (var npc in Plugin.SpawnedGNPCs_GNPCType.ToArray())
            {
                if (!npc || npc == self || npc.IsDead) continue;
                if (ignore != null && ignore(npc)) continue;
                float d = damage * Mathf.Clamp01(1f - Vector3.Distance(npc.WorldSpaceCenter(), origin) / radius);
                if (d > 0f) npc.TakeDamage(d, DamageType.Blast, who);
            }
            if (GlobalGorillaTransform && GTHealth.Instance)
            {
                float d = damage * Mathf.Clamp01(1f - Vector3.Distance(GlobalGorillaTransform.position, origin) / radius);
                if (d > 0f) GTHealth.Instance.Damage(d, DamageType.Blast, who);
            }
            foreach (var head in RetroPlayerTargets.RemoteHeads())
            {
                float d = damage * Mathf.Clamp01(1f - Vector3.Distance(head.position, origin) / radius);
                if (d > 0f) RetroPlayerTargets.DamageRemote(head, d, who, self, DamageType.Blast);
            }
            foreach (var c in Physics.OverlapSphere(origin, radius, self.groundLayer, QueryTriggerInteraction.Ignore))
            {
                var body = c.attachedRigidbody;
                if (body && !body.isKinematic && !body.transform.IsChildOf(self.transform))
                    body.AddExplosionForce(damage * 0.05f * body.mass, origin, radius, 0.3f, ForceMode.Impulse);
            }
        }

        void OpenHooks(bool bSilent = false)
        {
            if (!bSilent) EmitSound("NPC_CombineMine.OpenHooks");
            if (rb && !transform.parent) rb.isKinematic = false;
            SetPoseParameterAllHooks(BOUNCEBOMB_HOOK_RANGE);
        }

        void CloseHooks()
        {
            if (!m_bLockSilently) EmitSound("NPC_CombineMine.CloseHooks");
            m_bLockSilently = false;
            SetPoseParameterAllHooks(0);
            if (rb) rb.isKinematic = true;
            m_iFlipAttempts = 0;
        }

        public void InputDisarm()
        {
            if (!m_bPlacedByPlayer && m_iMineState == (int)State.Armed)
            {
                DestroyConstraint();
                m_bDisarmed = true;
                OpenHooks(false);
                SetMineState((int)State.Dormant);
            }
        }

        void OnPhysGunDrop(PhysGunDrop_t Reason)
        {
            m_hPhysicsAttacker = "player";
            m_flLastPhysicsInfluenceTime = Time.time;
            m_flTimeGrabbed = float.MaxValue;
            m_bHeldByPhysgun = false;

            if (m_iMineState == (int)State.Armed)
            {
                if (m_pConstraint && rb) rb.isKinematic = true;
                Wake(false);
                return;
            }

            if (Reason == PhysGunDrop_t.DROPPED_BY_CANNON)
            {
                m_bPlacedByPlayer = true;
                OpenHooks(true);
                SetMineState((int)State.Deploy);
            }
            else if (Reason == PhysGunDrop_t.LAUNCHED_BY_CANNON)
            {
                SetMineState((int)State.Launched);
            }
        }

        void OnPhysGunPickup(PhysGunPickup_t reason)
        {
            m_hPhysicsAttacker = "player";
            m_flLastPhysicsInfluenceTime = Time.time;
            m_iFlipAttempts = 0;

            if (reason != PhysGunPickup_t.PUNTED_BY_CANNON)
            {
                if (m_iMineState == (int)State.Armed)
                {
                    UpdateLight(true, 255, 255, 0, 190);
                    m_flTimeGrabbed = Time.time;
                    m_bHeldByPhysgun = true;
                    if (rb) rb.isKinematic = false;
                    return;
                }

                m_bHeldByPhysgun = true;
                if (m_iMineState == (int)State.Triggered) return;

                m_bDisarmed = false;
                SetMineState((int)State.Deploy);
                return;
            }

            m_bHeldByPhysgun = false;
            if (m_iMineState == (int)State.Triggered || m_iMineState == (int)State.Armed) return;

            m_bDisarmed = false;
            m_bPlacedByPlayer = true;
            SetTouch(null);
            SetThink(SettleThink);
            SetNextThinkTime(Time.time + 0.1f);
            m_flIgnoreWorldTime = Time.time + 0.1f;
        }

        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            if (reload) return false;
            if (m_iMineState == (int)State.Triggered || m_iMineState == (int)State.Launched) ExplodeThink();
            else SetMineState((int)State.Triggered);
            return true;
        }
    }
}
