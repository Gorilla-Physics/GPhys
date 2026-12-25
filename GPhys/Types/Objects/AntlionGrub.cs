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
using GPhys.Abstracts;
using GPhys.Types.Objects.Healers;
using UnityEngine;
using UnityEngine.Rendering;
using DamageType = GPhys.Types.GTHealth.DamageType;
using Random = UnityEngine.Random;

namespace GPhys.Types.Objects
{
    public class AntlionGrub : GNPC
    {
        const float HU = HL2Props.HU;

        public static readonly GConsole.ConVar sk_grubnugget_health_small = new("sk_grubnugget_health_small", "1", "");
        public static readonly GConsole.ConVar sk_grubnugget_health_medium = new("sk_grubnugget_health_medium", "4", "");
        public static readonly GConsole.ConVar sk_grubnugget_health_large = new("sk_grubnugget_health_large", "6", "");
        public static readonly GConsole.ConVar sk_grubnugget_enabled = new("sk_grubnugget_enabled", "1", "");

        const string ANTLIONGRUB_SQUASHED_MODEL = "AntlionGrubRagdoll_P";
        internal static readonly string[] NuggetModels = { "AntlionGrub/grub_nugget_small", "AntlionGrub/grub_nugget_medium", "AntlionGrub/grub_nugget_large" };
        const string GlowTexture = "Assets/BundledAssets/GPhys/Materials/AntlionGrub/grubflare1.png";

        internal static readonly Color BloodYellow = new(0.95f, 0.85f, 0.2f, 1f);

        enum GrubState_e { GRUB_STATE_IDLE, GRUB_STATE_AGITATED }
        internal const int NUGGET_NONE = 0, NUGGET_SMALL = 1, NUGGET_MEDIUM = 2, NUGGET_LARGE = 3;

        static AudioClip[] _idle, _alert, _stimulated, _die, _squish;
        static AudioClip[] NPC_Antlion_Grub_Idle => _idle ??= Clips("agrub_idle1", "agrub_idle3", "agrub_idle6", "agrub_idle8");
        static AudioClip[] NPC_Antlion_Grub_Alert => _alert ??= Clips("agrub_alert1", "agrub_alert2", "agrub_alert3");
        static AudioClip[] NPC_Antlion_Grub_Stimulated => _stimulated ??= Clips("agrub_stimulated1", "agrub_stimulated2", "agrub_stimulated3");
        static AudioClip[] NPC_Antlion_Grub_Die => _die ??= Clips("agrub_die1", "agrub_die2");
        static AudioClip[] NPC_Antlion_Grub_Squish => _squish ??= Clips("agrub_squish1", "agrub_squish2", "agrub_squish3");
        static AudioClip[] Clips(params string[] names) => Array.ConvertAll(names, GSounds.Get);

        static readonly (string, int)[] ACT_IDLE = { ("idle", 3), ("idle2", 2), ("idle3", 1) };
        static readonly (string, int)[] ACT_SMALL_FLINCH = { ("alert", 2), ("alert2", 1), ("alert3", 3) };

        public override string NpcClass => "Antlion";

        Animator animator;
        Transform m_glowAttachment;
        MeshRenderer m_hGlowSprite;
        Material glowMaterial;
        AudioSource voiceChan, bodyChan;
        BoxCollider hull;

        float m_flFlinchTime;
        float m_flNextIdleSoundTime;
        float m_flNextSquealSoundTime;
        bool m_bOutsidePVS;
        GrubState_e m_State;
        bool m_bNoDraw;
        bool m_bTouchEnabled;
        float m_flGlowFadeStart = -1f;

        Action m_pfnThink;
        float m_flNextThink = float.MaxValue;
        void SetThink(Action think) => m_pfnThink = think;
        void SetNextThink(float time) => m_flNextThink = time;

        public static event Action<AntlionGrub, string> OnGrubDeath;

        protected override void Start()
        {
            maxHealth = 1;
            currentHealth = 1;
            deathCreatesRagdoll = false;
            animator = GetComponentInChildren<Animator>();
            hull = GetComponent<BoxCollider>();
            foreach (var t in GetComponentsInChildren<Transform>())
                if (t.name == "glow") { m_glowAttachment = t; break; }
            AlignModelToAnimation();
            IncludeAllLayers(gameObject);
            base.Start();
            Spawn();
            Activate();
        }

        void AlignModelToAnimation()
        {
            if (!animator) return;
            animator.Update(0f);
            Transform head = transform.FindBone("antlionGrub.head"), tail = transform.FindBone("antlionGrub.tail3") ?? transform.FindBone("antlionGrub.tail2");
            if (!head || !tail) return;
            Vector3 local = transform.InverseTransformDirection(head.position - tail.position);
            local.y = 0;
            if (local.sqrMagnitude < 1e-6f) return;
            float yaw = Vector3.SignedAngle(local, Vector3.forward, Vector3.up);
            yaw = Mathf.Round(yaw / 90f) * 90f;
            if (Mathf.Approximately(yaw, 0f)) return;
            var model = animator.transform;
            model.RotateAround(transform.position, transform.up, yaw);
            Log.Chatty($"antlion grub model turned {yaw} degrees to match its animations");
        }

        internal static void IncludeAllLayers(GameObject go)
        {
            foreach (var c in go.GetComponentsInChildren<Collider>(true))
            {
                c.includeLayers = ~0;
                c.excludeLayers = 0;
                c.layerOverridePriority = 1000;
            }
            foreach (var body in go.GetComponentsInChildren<Rigidbody>(true))
            {
                body.includeLayers = ~0;
                body.excludeLayers = 0;
            }
        }

        public override bool DeflectProjectiles() => false;
        public override Color GetBloodColor() => BloodYellow;
        protected override void Think() { }

        // it's a grub. it can squirm and it can squeal.
        protected internal override float PossessedAttackInterval => 2f;
        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            if (m_bNoDraw) return false;
            InputAgitate(2f);
            return true;
        }
        protected override void HandleStateChange() { }
        public override string GetCurrentState() => m_bNoDraw ? "Squashed" : m_State.ToString();
        public override void HandleForceChangeState(string newState)
        {
            if (newState == "Squashed") InputSquash(null);
            else if (newState == "GRUB_STATE_AGITATED") InputAgitate(2f);
        }

        protected override void Update()
        {
            base.Update();
            if (m_hGlowSprite)
            {
                Controller.OrientSprite(m_hGlowSprite.transform);
                if (m_flGlowFadeStart >= 0f)
                {
                    float a = 1f - (Time.time - m_flGlowFadeStart) / 0.25f;
                    if (a <= 0f) { Destroy(m_hGlowSprite.gameObject); m_hGlowSprite = null; }
                    else SetGlowAlpha(a);
                }
            }
            if (IsNetworkReplica) return;
            if (m_pfnThink != null && Time.time >= m_flNextThink)
            {
                var think = m_pfnThink;
                m_flNextThink = float.MaxValue;
                think();
            }
        }

        AudioSource MakeChannel(string name, float maxDistance)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = 1f;
            src.rolloffMode = AudioRolloffMode.Logarithmic;
            src.minDistance = 1f;
            src.maxDistance = maxDistance;
            return src;
        }

        static void EmitSound(AudioSource chan, AudioClip[] clips, float volume, float pitchMin, float pitchMax)
        {
            if (!chan || clips == null || clips.Length == 0) return;
            var clip = clips[Random.Range(0, clips.Length)];
            if (!clip) return;
            chan.Stop();
            chan.clip = clip;
            chan.volume = volume;
            chan.pitch = Random.Range(pitchMin, pitchMax) / 100f;
            chan.Play();
        }

        // the guardian wears the same sprite, just bigger
        internal static Material MakeGlowMaterial()
        {
            var tex = PrecacheAsset<Texture2D>(GlowTexture);
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (!tex || !shader) return null;
            var glowMaterial = new Material(shader);
            glowMaterial.SetTexture("_BaseMap", tex);
            glowMaterial.SetFloat("_Surface", 1f);
            glowMaterial.SetFloat("_Blend", 2f);
            glowMaterial.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            glowMaterial.SetFloat("_DstBlend", (float)BlendMode.One);
            glowMaterial.SetFloat("_ZWrite", 0f);
            glowMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            glowMaterial.SetOverrideTag("RenderType", "Transparent");
            glowMaterial.renderQueue = (int)RenderQueue.Transparent;
            return glowMaterial;
        }

        void CreateGlow()
        {
            glowMaterial = MakeGlowMaterial();
            if (!glowMaterial) { Log.Chatty("grub glow sprite missing, no butt light today"); return; }
            m_hGlowSprite = Controller.CreateSprite("grubflare1", glowMaterial, m_glowAttachment ? m_glowAttachment.position : transform.position, 128f * 0.5f * HU);
            if (!m_hGlowSprite) return;
            if (m_glowAttachment) m_hGlowSprite.transform.SetParent(m_glowAttachment, true);
            SetGlowAlpha(1f);
        }

        void SetGlowAlpha(float scale)
        {
            if (glowMaterial) glowMaterial.SetColor("_BaseColor", new Color(156f / 255f, 169f / 255f, 121f / 255f, 164f / 255f * scale));
        }

        void FadeGlow()
        {
            if (m_hGlowSprite && m_flGlowFadeStart < 0f) m_flGlowFadeStart = Time.time;
        }

        protected override void OnDestroy()
        {
            if (m_hGlowSprite) Destroy(m_hGlowSprite.gameObject);
            if (glowMaterial) Destroy(glowMaterial);
            base.OnDestroy();
        }

        static int GetNuggetDenomination()
        {
            const float flDesiredHealthPerc = 1f;
            var health = GTHealth.Instance;
            if (health == null) return -1;

            float flPlayerHealthPerc = health.currentHealth / health.maxHealth;
            if (flPlayerHealthPerc >= flDesiredHealthPerc) return NUGGET_SMALL;

            float flPercDelta = flPlayerHealthPerc / flDesiredHealthPerc;
            float flSeed = Random.Range(0f, 1f);
            float flRandomPerc = Bias(flSeed, 1f - flPercDelta);

            if (flRandomPerc < 0.25f) return NUGGET_SMALL;
            if (flRandomPerc < 0.625f) return NUGGET_MEDIUM;
            return NUGGET_LARGE;
        }

        static float Bias(float x, float biasAmt)
        {
            biasAmt = Mathf.Clamp(biasAmt, 0.0001f, 0.9999f);
            float exponent = Mathf.Log(biasAmt) / Mathf.Log(0.5f);
            return Mathf.Pow(x, exponent);
        }

        void CreateNugget()
        {
            Vector3 vecOrigin = m_glowAttachment ? m_glowAttachment.position : WorldSpaceCenter();
            int nDenomination = GetNuggetDenomination();
            var pNugget = GrubNugget.Create(nDenomination, vecOrigin, Random.rotationUniform);
            if (!pNugget) return;

            var pPhys = pNugget.GetComponent<Rigidbody>();
            if (pPhys)
            {
                Vector3 vecForward = transform.forward;
                Vector3 vecVelocity = new Vector3(Random.Range(-35f, 35f), Random.Range(-35f, 35f), Random.Range(-35f, 35f))
                                      + vecForward * -Random.Range(50f, 75f);
                pPhys.linearVelocity = vecVelocity * HU;
                pPhys.angularVelocity = Random.insideUnitSphere * (100f * Mathf.Deg2Rad);
            }
        }

        protected override void OnDie()
        {
            string attacker = lastAttacker;
            OnGrubDeath?.Invoke(this, attacker);

            Squash(null, false, true);

            if (sk_grubnugget_enabled.GetBool() && !IsNetworkReplica)
                CreateNugget();

            m_pfnThink = null;
            Destroy(gameObject, 0.1f);
        }

        protected override void OnTakeDamage(float damage)
        {
            if (!m_bNoDraw)
            {
                SetSequence(SelectWeightedSequence(ACT_SMALL_FLINCH));
                m_flFlinchTime = Time.time + Random.Range(0.5f, 1.0f);
                SetThink(FlinchThink);
                SetNextThink(Time.time + 0.05f);
            }
        }

        public override void OnBleedEffect(Vector3 hit, float size = 1f)
        {
            BloodSystem.SplashBlood(hit, 0.5f * size, new[] { BloodYellow.r, BloodYellow.g, BloodYellow.b });
        }

        bool InPVS() => true;

        static Vector3 PlayerOrigin()
        {
            var p = GlobalGorillaTransform;
            if (!p) return new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
            foreach (var h in Physics.RaycastAll(p.position, Vector3.down, 64f * HU, ~0, QueryTriggerInteraction.Ignore))
                if (!PhysGun.IsPlayerCollider(h.collider) && !h.collider.GetComponentInParent<GNPC>()) return p.position + Vector3.down * Mathf.Min(h.distance, 64f * HU);
            return p.position + Vector3.down * (64f * HU);
        }

        void SetNextThinkByDistance()
        {
            if (!GlobalGorillaTransform)
            {
                SetNextThink(Time.time + Random.Range(0.5f, 3.0f));
                return;
            }
            float flDistToPlayerSqr = ((transform.position - PlayerOrigin()) / HU).sqrMagnitude;
            float scale = RemapValClamped(flDistToPlayerSqr, 400f * 400f, 5000f * 5000f, 1f, 5f);
            float time = Random.Range(1f, 3f);
            SetNextThink(Time.time + time * scale);
        }

        static float RemapValClamped(float val, float a, float b, float c, float d)
        {
            float t = Mathf.Clamp01((val - a) / (b - a));
            return c + (d - c) * t;
        }

        void Spawn()
        {
            voiceChan = MakeChannel("CHAN_VOICE", 40f);
            bodyChan = MakeChannel("CHAN_BODY", 25f);

            CreateGlow();

            var rb = (TryGetComponent<Rigidbody>(out var existingRigidbody) ? existingRigidbody : gameObject.AddComponent<Rigidbody>());
            rb.isKinematic = true;
            rb.useGravity = false;
            FitHullToModel();
            if (hull) hull.isTrigger = true;
            m_bTouchEnabled = true;

            AttachToSurface();
            if (!this) return;

            SetSequence(SelectWeightedSequence(ACT_IDLE), Random.Range(0f, 1f));
            m_State = GrubState_e.GRUB_STATE_IDLE;

            m_flFlinchTime = 0f;
            m_flNextIdleSoundTime = Time.time + Random.Range(4f, 8f);
        }

        void FitHullToModel()
        {
            var smr = GetComponentInChildren<SkinnedMeshRenderer>();
            if (!hull || !smr || !smr.sharedMesh) return;
            var b = smr.sharedMesh.bounds;
            hull.center = transform.InverseTransformPoint(smr.transform.TransformPoint(b.center));
            Vector3 s = transform.InverseTransformVector(smr.transform.TransformVector(b.size));
            hull.size = new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z)) + Vector3.one * (2f * HU);
        }

        public override Vector3 WorldSpaceCenter() => hull ? hull.bounds.center : transform.position;

        void Activate()
        {
            SetThink(IdleThink);
            SetNextThinkByDistance();
        }

        readonly RaycastHit[] probeHits = new RaycastHit[16];
        bool ProbeSurface(Vector3 vecTestPos, Vector3 vecDir, out Vector3 vecResult, out Vector3 vecNormal)
        {
            float dist = 256f * HU;
            int n = Physics.RaycastNonAlloc(vecTestPos, vecDir, probeHits, dist, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            vecResult = vecTestPos + vecDir * dist;
            vecNormal = Vector3.zero;
            bool found = false;
            for (int i = 0; i < n; i++)
            {
                var h = probeHits[i];
                if (h.distance >= best || h.collider.transform.IsChildOf(transform) || h.collider.GetComponentInParent<GNPC>() ||
                    PhysGun.IsPlayerCollider(h.collider)) continue;
                best = h.distance; vecResult = h.point; vecNormal = h.normal; found = true;
            }
            return found;
        }

        void AttachToSurface()
        {
            Physics.SyncTransforms();
            Vector3 vecForward = transform.forward;
            Vector3 vecDown = -transform.up;
            Vector3 vecOffset = vecDown * (-8f * HU);

            if (!ProbeSurface(WorldSpaceCenter() + vecOffset, vecDown, out var vecMid, out var vecMidNormal))
            {
                Log.Warn($"antlion grub stranded in space at {transform.position}, bye");
                Destroy(gameObject);
                return;
            }

            transform.position = vecMid;

            bool bNegate = true;
            if (!ProbeSurface(WorldSpaceCenter() - vecForward * (12f * HU) + vecOffset, vecDown, out var vecPivot, out var vecPivotNormal))
            {
                if (!ProbeSurface(WorldSpaceCenter() + vecForward * (12f * HU) + vecOffset, vecDown, out vecPivot, out vecPivotNormal))
                {
                    transform.position = vecMid;
                    transform.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(vecForward, vecMidNormal), vecMidNormal);
                    return;
                }
                bNegate = false;
            }

            Vector3 vecLieDir = (vecPivot - vecMid).normalized;
            if (bNegate) vecLieDir = -vecLieDir;
            if (vecLieDir.sqrMagnitude < 1e-6f) vecLieDir = vecForward;

            Vector3 vecPseudoUp = (vecMidNormal + vecPivotNormal) * 0.5f;
            transform.rotation = Quaternion.LookRotation(vecLieDir, vecPseudoUp);
        }

        void MakeIdleSounds()
        {
            if (m_State == GrubState_e.GRUB_STATE_AGITATED)
            {
                if (m_flNextSquealSoundTime < Time.time)
                {
                    EmitSound(voiceChan, NPC_Antlion_Grub_Stimulated, 1.0f, 90, 110);
                    m_flNextSquealSoundTime = Time.time + Random.Range(1.5f, 3.0f);
                    m_flNextIdleSoundTime = Time.time + Random.Range(4.0f, 8.0f);
                }
            }
            else if (m_flNextIdleSoundTime < Time.time)
            {
                EmitSound(voiceChan, NPC_Antlion_Grub_Idle, 0.6f, 90, 120);
                m_flNextIdleSoundTime = Time.time + Random.Range(8.0f, 12.0f);
            }
        }

        void IdleThink()
        {
            if (!InPVS())
            {
                SetNextThinkByDistance();
                m_bOutsidePVS = true;
                return;
            }

            if (m_bOutsidePVS)
            {
                m_flNextIdleSoundTime = Time.time + Random.Range(1.0f, 4.0f);
                m_bOutsidePVS = false;
            }

            float flDistToPlayerSqr = ((transform.position - PlayerOrigin()) / HU).sqrMagnitude;
            bool bFlinching = m_flFlinchTime > Time.time;

            if (flDistToPlayerSqr > Square(40 * 12) && !bFlinching)
            {
                SetNextThinkByDistance();
                return;
            }

            bool bPlayerWithinAgitationRange = flDistToPlayerSqr <= Square(6 * 12);
            bool bAgitated = bPlayerWithinAgitationRange || bFlinching;

            if (m_State == GrubState_e.GRUB_STATE_IDLE && bAgitated)
            {
                SetSequence(SelectWeightedSequence(ACT_SMALL_FLINCH));
                m_State = GrubState_e.GRUB_STATE_AGITATED;
            }
            else if (IsSequenceFinished())
            {
                if (bAgitated)
                {
                    SetSequence(SelectWeightedSequence(ACT_SMALL_FLINCH));
                    m_State = GrubState_e.GRUB_STATE_AGITATED;
                }
                else
                {
                    SetSequence(SelectWeightedSequence(ACT_IDLE));
                    m_State = GrubState_e.GRUB_STATE_IDLE;
                }
                if (animator) animator.speed = Random.Range(0.8f, 1.2f);
            }

            MakeIdleSounds();
            SetNextThink(Time.time + 0.1f);
        }

        static float Square(float x) => x * x;

        void FlinchThink()
        {
            SetNextThink(Time.time + 0.1f);
            if (m_flFlinchTime < Time.time)
            {
                SetSequence(SelectWeightedSequence(ACT_IDLE));
                SetThink(IdleThink);
            }
        }

        static string SelectWeightedSequence((string, int)[] act)
        {
            int total = 0;
            foreach (var (_, w) in act) total += w;
            int pick = Random.Range(0, total);
            foreach (var (name, w) in act)
            {
                if (pick < w) return name;
                pick -= w;
            }
            return act[0].Item1;
        }

        void SetSequence(string state, float cycle = 0f)
        {
            if (animator && animator.isActiveAndEnabled) animator.Play(state, 0, cycle);
        }

        bool IsSequenceFinished()
        {
            if (!animator || !animator.isActiveAndEnabled) return true;
            var info = animator.GetCurrentAnimatorStateInfo(0);
            return !animator.IsInTransition(0) && info.normalizedTime >= 1f;
        }

        void OnTriggerEnter(Collider other) => GrubTouch(other, other.attachedRigidbody ? other.attachedRigidbody.linearVelocity : Vector3.zero);
        void OnCollisionEnter(Collision collision) => GrubTouch(collision.collider, collision.relativeVelocity);

        void GrubTouch(Collider pOther, Vector3 relVel)
        {
            if (!m_bTouchEnabled || isDead || IsNetworkReplica || !pOther || pOther.transform.IsChildOf(transform)) return;

            bool isPlayer = Battery.IsLocalPlayer(pOther) || PhysGun.IsPlayerCollider(pOther);
            var npc = pOther.GetComponentInParent<GNPC>();
            bool isVort = npc && npc is Vortigaunt;
            var body = pOther.attachedRigidbody;
            bool bThrown = body && !body.isKinematic && !npc && relVel.magnitude >= 300f * HU;

            if (isPlayer || isVort || bThrown)
            {
                string who = isPlayer ? "Player" : isVort ? npc.name : body.name;
                Squash(who, true, true);
            }
        }

        public void InputSquash(string activator) => Squash(activator, true, true);

        // same skeleton as the live one, so it goes splat exactly where it was lying
        void SpawnSquashedGrub()
        {
            if (m_bNoDraw) return;
            var prefab = PrecacheAsset<GameObject>(ANTLIONGRUB_SQUASHED_MODEL);
            if (!prefab) { Log.Error($"{ANTLIONGRUB_SQUASHED_MODEL} isn't in the bundle, the grub leaves no body."); return; }

            // joints remember the pose they wake up in. bend the bones after that and it ties itself in a knot, so pose it asleep
            var asleep = new GameObject("grub morgue");
            asleep.SetActive(false);
            var pGib = Instantiate(prefab, transform.position, transform.rotation, asleep.transform);
            pGib.name = "antlion_grub_squashed";
            var live = new Dictionary<string, Transform>();
            foreach (var bone in GetComponentsInChildren<Transform>()) live[bone.name] = bone;
            foreach (var bone in pGib.GetComponentsInChildren<Transform>(true))
                if (bone != pGib.transform && live.TryGetValue(bone.name, out var from))
                    bone.SetPositionAndRotation(from.position, from.rotation);

            LiftOffSurface(pGib);
            pGib.transform.SetParent(null, true);
            Destroy(asleep);

            IncludeAllLayers(pGib);
            pGib.AddComponent<Ragdoll>().Initialize();
            foreach (var body in pGib.GetComponentsInChildren<Rigidbody>()) body.linearVelocity = transform.up * (16f * HU);
            pGib.AddComponent<SquashedGrub>();

            PhysNetwork.PhysNetworking.MarkLocalOnly(pGib);
            Plugin.Instance.createdObjects.Add(pGib);
        }

        // the grub sits on whatever it was stuck to, wall or floor, so push the body out along its own up
        void LiftOffSurface(GameObject body)
        {
            float lowest = 0f;
            foreach (var box in body.GetComponentsInChildren<BoxCollider>(true))
                for (int i = 0; i < 8; i++)
                {
                    var corner = new Vector3((i & 1) - .5f, (i >> 1 & 1) - .5f, (i >> 2) - .5f);
                    Vector3 at = box.transform.TransformPoint(box.center + Vector3.Scale(box.size, corner));
                    lowest = Mathf.Min(lowest, Vector3.Dot(at - transform.position, transform.up));
                }
            if (lowest < 0f) body.transform.position += transform.up * (0.5f * HU - lowest);
        }

        void MakeSquashDecals(Vector3 vecOrigin)
        {
            Vector3 vecTraceDir = -transform.up;
            for (int i = 0; i < 8; i++)
            {
                Vector3 vecStart = vecOrigin + transform.right * (Random.Range(-16f, 16f) * HU) + transform.forward * (Random.Range(-16f, 16f) * HU)
                                   + transform.up * (4f * HU);
                if (Physics.Raycast(vecStart, vecTraceDir, out var tr, 5 * 12 * HU, groundLayer, QueryTriggerInteraction.Ignore))
                    DecalSystem.ProjectBlood(tr, BloodYellow, 0.15f);
            }
        }

        void Squash(string pOther, bool bDealDamage, bool bSpawnBlood)
        {
            if (m_bNoDraw) return;

            SpawnSquashedGrub();
            m_bNoDraw = true;
            foreach (var r in GetComponentsInChildren<Renderer>())
                if (!m_hGlowSprite || r != m_hGlowSprite) r.enabled = false;
            foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;

            if (m_hGlowSprite)
            {
                FadeGlow();
                m_hGlowSprite.transform.SetParent(null, true);
            }

            EmitSound(voiceChan, NPC_Antlion_Grub_Die, 1.0f, 90, 110);
            EmitSound(bodyChan, NPC_Antlion_Grub_Squish, 1.0f, 100, 115);

            m_bTouchEnabled = false;

            Vector3 vecForward = transform.forward;
            var yellow = new[] { BloodYellow.r, BloodYellow.g, BloodYellow.b };
            BloodSystem.SplashBlood(transform.position + vecForward * (14f * HU), 1f, yellow);
            BloodSystem.SplashBlood(transform.position - vecForward * (16f * HU), 1f, yellow);
            MakeSquashDecals(transform.position + vecForward * (32f * HU));
            MakeSquashDecals(transform.position - vecForward * (32f * HU));

            if (bDealDamage)
                TakeDamage(currentHealth + 1, DamageType.Crush, string.IsNullOrEmpty(pOther) ? "Antlion Grub" : pOther);
        }

        public void InputAgitate(float seconds)
        {
            SetSequence(SelectWeightedSequence(ACT_SMALL_FLINCH));
            m_State = GrubState_e.GRUB_STATE_AGITATED;
            m_flNextSquealSoundTime = Time.time;
            m_flFlinchTime = Time.time + seconds;
            SetNextThink(Time.time);
        }
    }

    public class SquashedGrub : MonoBehaviour
    {
        internal const float Lifetime = 30f, FadeTime = 1f;

        IEnumerator Start()
        {
            yield return new WaitForSeconds(Lifetime);
            // every bone hangs off the first body, so shrinking that shrinks the grub where it lies
            var bodies = GetComponentsInChildren<Rigidbody>();
            foreach (var body in bodies) body.isKinematic = true;
            for (float t = 0f; t < FadeTime && bodies.Length > 0; t += Time.deltaTime)
            {
                bodies[0].transform.localScale = Vector3.one * (1f - t / FadeTime);
                yield return null;
            }
            Destroy(gameObject);
        }
    }

    public class GrubNugget : Battery
    {
        const float HU = HL2Props.HU;
        int m_nDenomination = AntlionGrub.NUGGET_SMALL;
        bool killed;
        static AudioClip _explode;
        static AudioClip NPC_Antlion_Grub_Explode => _explode ??= GSounds.Get("antlion_shoot1");
        const string GrubNugget_Touch = "Assets/BundledAssets/GPhys/Audio/Player/HEV/smallmedkit1.wav";

        internal static GrubNugget Create(int nDenomination, Vector3 position, Quaternion rotation)
        {
            nDenomination = Mathf.Clamp(nDenomination, AntlionGrub.NUGGET_SMALL, AntlionGrub.NUGGET_LARGE);
            var item = HL2Props.Spawn(AntlionGrub.NuggetModels[nDenomination - 1], position, rotation, 0.5f, "item_grubnugget",
                ImpactSoundManager.SurfaceType.Flesh);
            if (!item) return null;
            var bounds = new Bounds(item.transform.position, Vector3.zero);
            foreach (var r in item.GetComponentsInChildren<Renderer>())
            {
                bounds.Encapsulate(r.bounds);
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            var trigger = item.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.center = item.transform.InverseTransformPoint(bounds.center);
            trigger.size = item.transform.InverseTransformVector(bounds.size) + Vector3.one * 0.1f;
            AntlionGrub.IncludeAllLayers(item);
            var nugget = item.AddComponent<GrubNugget>();
            nugget.m_nDenomination = nDenomination;
            Plugin.Instance?.createdObjects.Add(item);
            return nugget;
        }

        protected override bool MyTouch()
        {
            if (killed) return false;
            int nHealthToGive = m_nDenomination switch
            {
                AntlionGrub.NUGGET_SMALL => AntlionGrub.sk_grubnugget_health_small.GetInt(),
                AntlionGrub.NUGGET_LARGE => AntlionGrub.sk_grubnugget_health_large.GetInt(),
                _ => AntlionGrub.sk_grubnugget_health_medium.GetInt(),
            };
            var health = GTHealth.Instance;
            if (health == null || health.currentHealth <= 0f || health.currentHealth >= health.maxHealth) return false;
            health.Heal(nHealthToGive);
            PlayPickup(GrubNugget_Touch);
            return true;
        }

        void OnCollisionEnter(Collision collision)
        {
            if (killed) return;
            if (IsLocalPlayer(collision.collider)) return;
            if (collision.relativeVelocity.magnitude >= 400f * HU) Event_Killed();
        }

        void Event_Killed()
        {
            killed = true;
            BloodSystem.SplashBlood(transform.position, 0.6f, new[] { 0.7f, 0.9f, 0.2f });
            var clip = NPC_Antlion_Grub_Explode;
            if (clip)
            {
                var go = new GameObject("NPC_Antlion_Grub.Explode");
                go.transform.position = transform.position;
                var src = go.AddComponent<AudioSource>();
                src.spatialBlend = 1f;
                src.rolloffMode = AudioRolloffMode.Logarithmic;
                src.maxDistance = 20f;
                src.pitch = Random.Range(100f, 140f) / 100f;
                src.PlayOneShot(clip);
                Destroy(go, clip.length / src.pitch + 0.1f);
            }
            Destroy(gameObject);
        }
    }
}
