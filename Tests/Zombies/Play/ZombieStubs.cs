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

// Unity play-mode harness only. The NPC implementations are copied unchanged by Run.ps1.
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using GPhys.Abstracts;
using GPhys.Types;
using GPhys.Types.Objects;
using DamageType = GPhys.Types.GTHealth.DamageType;

public static class Log
{
    public static void Warn(string text) => Debug.LogWarning(text);
    public static void Error(string text) => Debug.LogError(text);
    public static void Info(string text) => Debug.Log(text);
    public static void Chatty(string text) { }
}
public class GorillaTagger : MonoBehaviour
{
    public static GorillaTagger Instance;
    public Collider headCollider, bodyCollider;
}
namespace GorillaLocomotion
{
    public class GTPlayer : MonoBehaviour
    {
        public static GTPlayer Instance;
        public Vector3 RigidbodyVelocity;
    }
}
namespace GPhys
{
    public class Plugin
    {
        public static Plugin Instance = new Plugin();
        public static List<GNPC> SpawnedGNPCs_GNPCType = new List<GNPC>();
        public static IEnumerable<GNPC> EmulateFindGNPC() => SpawnedGNPCs_GNPCType;
        public List<GameObject> createdObjects = new List<GameObject>();
        public UnityEngine.Audio.AudioMixer mainMixer;
        public GameObject HeadcrabCounterpart, SlowHeadcrabCounterpart, PoisonHeadcrabCounterpart, BabyHeadcrabCounterpart;
        public const string Root = "Assets/BundledAssets/GPhys/";
        public GameObject GrenadePrefab;
        public Zombie SpawnZombie(Vector3 p, Quaternion q, bool torso = false)
        {
            var obj = new GameObject("Zombie");
            obj.transform.SetPositionAndRotation(p, q);
            var ai = obj.AddComponent<Zombie>();
            ai.m_fIsTorso = torso;
            createdObjects.Add(obj);
            return ai;
        }
        public GNPC SpawnHeadcrab(Vector3 p, Quaternion q, HeadcrabType type)
        {
            string key = type == HeadcrabType.Poison ? "PoisonHeadcrab_P" : type == HeadcrabType.Fast ? "Headcrab_P" : "SlowHeadcrab_P";
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(Root + "Prefabs/" + key + ".prefab");
            var obj = Object.Instantiate(prefab, p, q);
            var ai = obj.AddComponent<Headcrab>();
            ai.rb = obj.GetComponent<Rigidbody>();
            ai.bodyCollider = obj.GetComponent<Collider>();
            ai.animator = obj.GetComponentInChildren<Animator>();
            if (!obj.TryGetComponent(out ai.audioSource)) ai.audioSource = obj.AddComponent<AudioSource>();
            ai.groundCheckPoint = obj.transform;
            ai.jumpCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);
            ai.headcrabType = type;
            ai.ApplyHeadcrab();
            createdObjects.Add(obj);
            return ai;
        }
    }
    public static class GSounds
    {
        public static AudioClip Get(string name) => UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(name);
    }
}
namespace GPhys.Types
{
    public class GConsole
    {
        public class ConVar
        {
            readonly float value;
            public ConVar(string name, string initial, string help) =>
                float.TryParse(initial, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out value);
            public bool GetBool() => value != 0;
            public float GetFloat() => value;
            public int GetInt() => (int)value;
        }
    }
    public class GTHealth : MonoBehaviour
    {
        public enum DamageType { Normal, Acid, Blast, Slash, Burn, Crush, Poison, Bullet, Drown }
        public static GTHealth Instance;
        public float currentHealth;
        public void Damage(float dmg, DamageType type, string name) {}
        public void DoLaunch(Vector3 v) {}
    }
    public static class RetroPlayerTargets
    {
        public static IEnumerable<Transform> RemoteHeads() { yield break; }
        public static bool IsPlayer(Transform t) => false;
        public static bool DamageRemote(Transform h, float dmg, string name, GNPC ai, DamageType type) => false;
        public static bool DamageTarget(Transform t, float dmg, DamageType type, string name, GNPC ai) => false;
        public static bool IsAttackCollider(Collider c) => c;
    }
    public static class BloodSystem { public static void SplashBlood(Vector3 p, float scale, float[] color) {} }
    public static class FlameManager
    {
        static readonly HashSet<GameObject> burning = new HashSet<GameObject>();
        public static bool IsEntityBurning(GameObject obj) => burning.Contains(obj);
        public static void IgniteEntity(GameObject obj, bool unused) => burning.Add(obj);
    }
}
namespace GPhys.Types.Gore
{
    public static class GoreFX { public static void DecalRay(Vector3 p, Vector3 dir, float d, float size, Transform ignore) {} }
}
namespace GPhys.Types.Achievements
{
    public class AchievementsManager
    {
        public static AchievementsManager Instance = new AchievementsManager();
        public void AddProgress(string name) {}
    }
}
namespace GPhys.Types.Objects
{
    public class PhysicObject : MonoBehaviour {}
    public class RetroZombie : GNPC {}
    public class CombineSoldier : GNPC {}
    public class Metropolice : GNPC {}
    public static class AGrunt
    {
        public static bool IsAlive(Transform t) => t && t.TryGetComponent<GNPC>(out var n) && n.CurrentHealth > 0;
        public static Vector3 AimPoint(Transform t) => t.GetComponent<GNPC>().WorldSpaceCenter();
        public static Transform HitTarget(Collider c) => c.GetComponentInParent<GNPC>()?.transform;
    }
}
namespace GPhys.Abstracts
{
    public class GNPC : MonoBehaviour
    {
        public virtual bool CanBeTargeted => true;
        public static System.Collections.Generic.List<GNPC> TargetableNPCs => global::GPhys.Plugin.SpawnedGNPCs_GNPCType;
        public static GNPC[] FindTargets() => TargetableNPCs.ToArray();
        public static GConsole.ConVar noTarget = new GConsole.ConVar("notarget","0","");
        public static Transform GlobalGorillaTransform;
        public bool IsNetworkReplica, disableThinking, isBeingMindControlled, deathCreatesRagdoll, fizzleWhenDead, wasHeadshotted;
        public bool isGrounded, isDead, IsDangerous, IsCombine, SuppressSourceIdleVoice;
        public bool IsDead => isDead;
        public LayerMask groundLayer => LayerMask.GetMask("Gorilla Object", "Default", "NoMirror");
        public bool globalDisableThinking, SourceMapBlocksThinking;
        internal float SourcePathSpeed => 0f;
        internal Vector3? SourcePathGoal => null;
        internal bool SourcePathRun => false;
        public SkinnedMeshRenderer[] skinnedMeshRenderers;
        public Vector3 fizzleVelocity;
        public System.Action<object> CustomRagdollManag;
        protected Vector3 TakeRagdollHit(out Vector3 point, out bool hasHit)
        {
            point = lastHitPoint;
            hasHit = hasLastHit && lastHitDamage > 0;
            var v = hasHit ? Ragdoll.HitVelocity(lastHitNormal, lastHitDamage) : Vector3.zero;
            hasLastHit = false;
            lastHitDamage = 0;
            return v;
        }
        public void KillWithVelocity(Vector3 v) => Die();
        public void TakeDamage(float amount, DamageType type, string attacker)
        { lastAttacker = attacker; TakeDamage(amount, type); }
        protected Transform PossessionAimVictim(Vector3 d, float r) => null;
        protected Vector3 PossessionAimPoint(Vector3 d, float r) => transform.position + d * r;
        public bool canThink => !isDead && !disableThinking;
        public System.Func<Transform,bool?> SourceMapCanTarget;
        public GameObject RagdollCounterpart;
        public Transform groundCheckPoint;
        public float maxHealth = 100, currentHealth, cameraDistance, cameraHeight;
        public float CurrentHealth => currentHealth;
        protected string lastAttacker;
        protected Vector3 lastHitPoint, lastHitNormal;
        protected float lastHitDamage;
        protected bool hasLastHit;
        public virtual bool CanBleed => true;
        public static bool IsFriendlyAlliance(GNPC n) => false;
        protected virtual void Start()
        {
            InitializeGNPC();
            Plugin.SpawnedGNPCs_GNPCType.Add(this);
            StartCoroutine(Thinking());
        }
        protected virtual void InitializeGNPC() => currentHealth = maxHealth;
        IEnumerator Thinking()
        {
            float next = 0;
            while (!isDead)
            {
                if (Time.time >= next) { if (canThink) Think(); next = Time.time + .1f; }
                yield return null;
            }
        }
        public virtual string NpcClass => "Target";
        public virtual Color GetBloodColor() => Color.red;
        public virtual Vector3 WorldSpaceCenter() => transform.position + Vector3.up * .55f;
        public virtual Vector3 EyePosition() => transform.position + Vector3.up * 1.1f;
        public virtual string GetCurrentState() => "";
        public virtual void HandleForceChangeState(string state) {}
        protected virtual void HandleStateChange() {}
        protected virtual void Think() {}
        protected virtual void Update() {}
        public virtual void FixedUpdate() {}
        protected virtual void OnDestroy() => Plugin.SpawnedGNPCs_GNPCType.Remove(this);
        public virtual void OnBleedEffect(Vector3 pos, float size = 1) {}
        public virtual void OnHitByObject(float mass, Vector3 point) {}
        public virtual Transform Look() => null;
        public virtual bool CanSee(Transform t) => true;
        public virtual bool CanTakeDamageOfType(DamageType type) => true;
        public virtual void TakeDamage(float amount) { hasLastHit = false; ApplyDamageAmount(amount, null); }
        public virtual void TakeDamage(float amount, DamageType type)
        {
            if (isDead || !CanTakeDamageOfType(type)) return;
            hasLastHit = false;
            ApplyDamageAmount(amount, null);
        }
        public virtual void TakeDamage(float amount, DamageType type, Vector3 p, Vector3 n)
        {
            if (isDead || !CanTakeDamageOfType(type)) return;
            lastHitPoint = p; lastHitNormal = n; lastHitDamage = amount; hasLastHit = true;
            ApplyDamageAmount(amount, null);
        }
        public void TakeDamage(float amount, DamageType type, Vector3 p, Vector3 n, string attacker)
        { lastAttacker = attacker; TakeDamage(amount, type, p, n); }
        protected virtual void ApplyDamageAmount(float amount, string context)
        {
            currentHealth -= amount;
            OnTakeDamage(amount);
            if (currentHealth <= 0) Die();
        }
        protected void Die() { if (!isDead) { isDead = true; OnDie(); } }
        protected virtual void OnTakeDamage(float damage) {}
        protected virtual void OnDie() {}
        public virtual void Gib() {}
        internal virtual void ReplayNpcVoice(string token, float value) {}
        protected internal virtual NavMeshAgent PossessedAgent => null;
        protected internal virtual bool UsesNativePossessedGait => false;
        protected internal virtual bool PossessedMovementLocked => false;
        protected internal virtual bool PossessedMoveExternally => false;
        protected internal virtual float PossessedAttackInterval => 1;
        protected internal virtual float PossessedGroundSpeed(float speed, bool sprint) => speed;
        protected internal virtual void UpdatePossessedMotion(Vector3 v) {}
        protected internal virtual bool TryPossessedJump(Vector3 v) => false;
        protected internal virtual bool PossessedCanMelee => false;
        protected internal virtual bool UsePossessedSecondary(Vector3 aim) => false;
        protected internal virtual void OnPossessed() { }
        protected internal virtual void OnPossessionEnded() { }
        protected internal virtual bool TryPossessedStep(Vector3 step, out Vector3 moved) { moved = default; return false; }
        protected internal virtual bool DrivePossessedGround(Vector3 input, bool sprint, bool jump) => false;
        protected internal virtual Vector3? PossessedEyePosition => null;
        protected Vector3 PossessionAimDirection => transform.forward;
        protected Vector3 PossessionViewDirection => transform.forward;
        protected bool DamageWhilePossessed(Transform victim, float damage, DamageType type) => false;
        protected internal virtual bool UsePossessedAbility(Vector3 aim, bool reload) => false;
    }
}

public static class HL2Props { public const float HU = .019f; }

public class VRRig : MonoBehaviour {}
public class ClassicBarneyCalhoun : GNPC {}
public class ClassicScientist : GNPC {}
public static class NpcPossession
{
    public sealed class Driver { public Vector3 Motion; }
    public static Driver Active => null;
    public static bool Controls(GNPC n) => false;
}
public static class EZBHaptic { public static class GPhysHaptics { public static void PlayEnvironmentalHaptic(string name) {} } }
public class FizzleManager
{
    public static FizzleManager Instance;
    public void FizzleObject(GameObject obj, float delay) {}
}
namespace GPhys.PhysNetwork
{
    public static class PhysNetworking
    {
        public static void MarkLocalOnly(GameObject o) {}
        public static void PublishNpcVoice(GNPC ai, string token, float value) {}
        public static bool PoisonPlayer(VRRig rig, float floor, string attacker, float bite = 0f) => false;
        public static bool RouteDamageToPossession(GNPC npc, float damage, DamageType type) => false;
    }
}
public static class GlobalEffects
{
    public class ScreenEffects
    {
        public static ScreenEffects Instance;
        public void INTERN_SCREENSHAKE(Vector3 p,float a,float b,float c,float d,bool e) {}
    }
}
public class HL2FXLibrary
{
    public static HL2FXLibrary Instance;
    public void Dust(Vector3 p, Vector3 n, int a, int b) {}
}
public static class DecalSystem { public static void ProjectBlood(RaycastHit h, Color c, float size, float angle) {} }
public static class ImpactSoundManager
{
    public enum ImpactType { ImpactHard, ImpactSoft }
    public static void PlayImpactSound(this RaycastHit h, ImpactType t, float v) {}
}
public static class ComponentExtensions
{
    public static void PlayBodySound(Vector3 p, ImpactSoundManager.ImpactType t, float v) {}
    public static void PlayStriderBodySound(Vector3 p, ImpactSoundManager.ImpactType t, float v) {}
}
public class TestTarget : GNPC
{
    public int ZombieHits, BlastHits;
    public float ZombieDamage;
    public override void TakeDamage(float amount, DamageType type)
    {
        if (type == DamageType.Blast) BlastHits++;
        base.TakeDamage(amount, type);
    }
    protected override void OnTakeDamage(float amount)
    {
        if (lastAttacker != "Zombie") return;
        ZombieHits++;
        ZombieDamage += amount;
    }
}


namespace GPhys.Types.Objects
{
    public static class HL2Grenade
    {
        public static AudioClip[] ExplosionClips = new AudioClip[0];
        public static void Apply(GameObject g) {}
    }
    public class ExplosionLibrary
    {
        public static ExplosionLibrary Instance;
        public class ExplosionData
        {
            public GameObject ParticlePrefab;
            public AudioClip[] BoomSFX;
            public float ExplosionForce, ExplosionRadius = 250 * .019f, DamageAmount = 200;
            public bool IsLethal, DamagePlayer;
        }
        public ExplosionData GetExplosionData(string name) => new ExplosionData();
    }
    public class ExplosiveObject : MonoBehaviour
    {
        public static int Explosions;
        public AudioSource source;
        public ParticleSystem effect;
        public GNPC ownerNpc;
        public bool Authoritative, destructOnTouch, hasExploded;
        public float explosionDelay = 3;
        public ExplosionLibrary.ExplosionData explosionData = new ExplosionLibrary.ExplosionData();
        void Start() => Invoke(nameof(Explode), explosionDelay);
        public void Explode()
        {
            if (hasExploded) return;
            hasExploded = true;
            Explosions++;
            Vector3 at = transform.position;
            float r = explosionData.ExplosionRadius;
            foreach (var npc in Plugin.SpawnedGNPCs_GNPCType.ToArray())
            {
                if (!npc || npc.IsDead) continue;
                float d = Vector3.Distance(npc.WorldSpaceCenter(), at);
                if (d < r) npc.TakeDamage(explosionData.DamageAmount * (1 - d / r), DamageType.Blast);
            }
            var flash = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.Destroy(flash.GetComponent<Collider>());
            flash.transform.position = at;
            flash.transform.localScale = Vector3.one * r * .8f;
            flash.GetComponent<Renderer>().material.color = new Color(1f, .7f, .2f);
            Object.Destroy(flash, .25f);
            Object.Destroy(gameObject);
        }
    }
}
