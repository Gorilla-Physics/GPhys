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

// Only compiled in the isolated Unity test project. Physics, animation and the turret sources are real;
// everything below stands in for the game and the rest of GPhys, and records what the turrets asked for.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Assembly-CSharp-Editor")]

public class VRRig : MonoBehaviour { public bool isLocal; }

namespace GPhys
{
    public static class Log
    {
        public static readonly List<string> Lines = new();
        static void Add(string level, string m) { Lines.Add(level + " " + m); Debug.Log("[gphys " + level + "] " + m); }
        public static void Chatty(string m) => Add("chatty", m);
        public static void Info(string m) => Add("info", m);
        public static void Warn(string m) => Add("warn", m);
        public static void Error(string m) => Add("error", m);
        public static void Exception(Exception e) => Add("exception", e.ToString());
    }

    public static class GSounds
    {
        public static readonly List<string> Played = new();
        static readonly string[] Folders = { "FloorTurret", "CombineCamera" };
        public static AudioClip Get(string name)
        {
            Played.Add(name);
            foreach (var f in Folders)
            {
                var c = Load("Assets/BundledAssets/GPhys/Audio/" + f + "/" + name + ".wav");
                if (c) return c;
            }
            return null;
        }
        static AudioClip Load(string path) =>
#if UNITY_EDITOR
            UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(path);
#else
            null;
#endif
    }

    public class Plugin : MonoBehaviour
    {
        public static Plugin Instance;
        public UnityEngine.Audio.AudioMixer mainMixer;
        public static List<string> SpawnedGNPCs = new();
        public static List<Abstracts.GNPC> SpawnedGNPCs_GNPCType = new();
    }
}

namespace GPhys.Types
{
    public static class Usings
    {
        public static T PrecacheAsset<T>(string name) where T : UnityEngine.Object =>
#if UNITY_EDITOR
            UnityEditor.AssetDatabase.LoadAssetAtPath<T>(name);
#else
            null;
#endif
    }

    public static class ComponentExtensions
    {
        public static void PlayClipAtPoint(AudioClip clip, Vector3 position, float volume = 1f, float pitch = 1f) { }
    }

    public static class GConsole
    {
        public class ConVar
        {
            public static readonly Dictionary<string, ConVar> All = new();
            public string value;
            public ConVar(string name, string initial, string help) { value = initial; All[name] = this; }
            public float GetFloat() => float.Parse(value, System.Globalization.CultureInfo.InvariantCulture);
            public bool GetBool() => GetFloat() != 0;
        }
    }

    public class GTHealth : MonoBehaviour
    {
        public enum DamageType { Normal, Bullet, Slash, Crush, Blast, Acid, Fire, Shock }
        public static GTHealth Instance;
        public float currentHealth = 100;
        public void Damage(float amount, DamageType type, string attacker) => currentHealth -= amount;
    }

    internal sealed class NpcPossession : MonoBehaviour
    {
        public static Abstracts.GNPC Possessed;
        internal static bool Controls(Abstracts.GNPC npc) => npc && npc == Possessed;
    }

    public class ScentManager
    {
        public enum ScentType { Position }
        public enum Scents { Gunfire, Gib }
        public static void CreateScent(ScentType t, Scents s, Vector3 p, float a, float b, bool c) { }
    }

    public static class FxStand
    {
        public static readonly Dictionary<string, int> Counts = new();
        public static void Count(string what) => Counts[what] = Counts.TryGetValue(what, out var n) ? n + 1 : 1;

        static Material unlit;
        public static Material Unlit(Color c)
        {
            unlit ??= new Material(Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color"));
            var m = new Material(unlit) { color = c };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            return m;
        }

        public static GameObject Blob(Vector3 pos, float size, Color c, float life, Transform parent = null)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, true);
            go.transform.position = pos;
            go.transform.localScale = Vector3.one * size;
            go.GetComponent<Renderer>().sharedMaterial = Unlit(c);
            go.AddComponent<FxLife>().until = Time.time + life;
            return go;
        }

        public static void Line(Vector3 a, Vector3 b, float width, Color c, float life)
        {
            var go = new GameObject("FxLine");
            var lr = go.AddComponent<LineRenderer>();
            lr.positionCount = 2;
            lr.SetPosition(0, a);
            lr.SetPosition(1, b);
            lr.startWidth = lr.endWidth = width;
            lr.sharedMaterial = Unlit(c);
            go.AddComponent<FxLife>().until = Time.time + life;
        }
    }

    public sealed class FxLife : MonoBehaviour
    {
        public float until;
        void Update() { if (Time.time >= until) Destroy(gameObject); }
    }

    public class ExplosionLibrary : MonoBehaviour
    {
        public static ExplosionLibrary Instance;
        public void ExplodeVisualOnly(string kind, Vector3 pos) { FxStand.Count("explosion"); FxStand.Blob(pos, .8f, new Color(1f, .55f, .1f), .3f); }
    }

    public class HL2FXLibrary : MonoBehaviour
    {
        public static HL2FXLibrary Instance;
        public static bool Ready => Instance;

        public class SmokeTrail
        {
            public Transform follow;
            public float spawnRate = 48f, particleLifetime = 2.5f;
            public Color startColor = new Color(0.25f, 0.25f, 0.25f);
            public float startSize = 24f, endSize = 128f, spawnRadius = 4f;
            public float minSpeed = 8f, maxSpeed = 64f, opacity = 0.2f;
            public float stopEmitTime;
            public bool Removed { get; internal set; }
            public void SetLifetime(float lifetime) => stopEmitTime = lifetime < 0f ? 0f : Time.time + lifetime;
            public void Remove() => Removed = true;
        }

        readonly List<(SmokeTrail trail, float next)> trails = new();

        void Awake()
        {
            foreach (var bucket in new[] { "light_glow02_add_noz", "bluelaser1" })
            {
                var b = new GameObject("HL2FX " + bucket);
                b.transform.SetParent(transform, false);
                b.AddComponent<MeshRenderer>().sharedMaterial = FxStand.Unlit(Color.white);
                b.SetActive(false);
            }
        }

        public void Sparks(Vector3 pos, int mag, int trail, Vector3 dir)
        {
            FxStand.Count("sparks");
            for (int i = 0; i < 4; i++)
                FxStand.Line(pos, pos + (dir.normalized + UnityEngine.Random.insideUnitSphere * .6f).normalized * .15f * mag, .01f, new Color(1f, .9f, .4f), .15f);
        }

        public void Explosion(Vector3 pos, float magnitude) { FxStand.Count("explosion"); FxStand.Blob(pos, .4f + magnitude * .005f, new Color(1f, .55f, .1f), .3f); }
        public void Smoke(Vector3 origin, float scale = 2.5f, int numParticles = 4) { FxStand.Count("smoke"); FxStand.Blob(origin, .3f, new Color(.35f, .35f, .35f), 1f); }

        public void CombineMuzzleFlashNPC(Transform attachment)
        {
            FxStand.Count("muzzle");
            if (attachment) FxStand.Blob(attachment.position + attachment.forward * .05f, .12f, new Color(.6f, .85f, 1f), .05f, attachment);
        }

        public SmokeTrail CreateSmokeTrail(Transform follow)
        {
            FxStand.Count("smoketrail");
            var t = new SmokeTrail { follow = follow };
            trails.Add((t, 0f));
            return t;
        }

        void Update()
        {
            for (int i = trails.Count - 1; i >= 0; i--)
            {
                var (t, next) = trails[i];
                if (t.Removed || !t.follow || (t.stopEmitTime > 0f && Time.time > t.stopEmitTime)) { trails.RemoveAt(i); continue; }
                if (Time.time < next) continue;
                FxStand.Blob(t.follow.position + UnityEngine.Random.insideUnitSphere * t.spawnRadius * HL2Props.HU, t.startSize * HL2Props.HU, t.startColor, t.particleLifetime * .5f);
                trails[i] = (t, Time.time + 1f / Mathf.Max(1f, t.spawnRate));
            }
        }
    }

    public static class HL2Props
    {
        public const float HU = .019f;
        public static readonly string[] FloorTurretGibs = { "Gibs/floor_turret_gib1", "Gibs/floor_turret_gib2", "Gibs/floor_turret_gib3", "Gibs/floor_turret_gib4", "Gibs/floor_turret_gib5" };
        public static readonly string[] MetalChunks = { "Gibs/metal_gib1", "Gibs/metal_gib2", "Gibs/metal_gib3", "Gibs/metal_gib4", "Gibs/metal_gib5" };
        public static int Count;
        public static List<GameObject> SpawnSpecificGibs(Bounds victim, Vector3 attackDir, float minVelocity, float maxVelocity,
            IEnumerable<string> models, Vector3 inheritVelocity = default, float lifetime = 25f)
        {
            var list = new List<GameObject>();
            foreach (var name in models)
            {
                Count++;
                var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
                g.name = name;
                g.transform.position = victim.center + UnityEngine.Random.insideUnitSphere * victim.extents.magnitude * .5f;
                g.transform.localScale = Vector3.one * .08f;
                g.GetComponent<Renderer>().sharedMaterial = FxStand.Unlit(new Color(.3f, .32f, .35f));
                g.AddComponent<Rigidbody>().linearVelocity = inheritVelocity + UnityEngine.Random.onUnitSphere * UnityEngine.Random.Range(minVelocity, maxVelocity) * HU;
                list.Add(g);
            }
            return list;
        }
    }

    public enum BulletType { Pistol, Rifle, Shotgun, ChainGun, Turret }

    public class ShootLibrary : MonoBehaviour
    {
        public class BulletConfig { public float damage = 1f; }
        public static ShootLibrary Instance;
        public static int Shots;
        public static readonly Dictionary<string, int> Hits = new();
        readonly BulletConfig config = new();
        public BulletConfig GetBulletConfig(BulletType t) => config;

        public bool FireShot(BulletType bulletType, Vector3 shootOrigin, Vector3 targetPosition,
            Transform shooterTransform, Action<Transform, float, Vector3> onHit = null,
            float damageMultiplier = 1f, List<Transform> ignoreTransforms = null, bool networkShot = false)
        {
            Shots++;
            var dir = (targetPosition - shootOrigin).normalized;
            Vector3 end = shootOrigin + dir * 60f;
            foreach (var h in Physics.RaycastAll(shootOrigin, dir, 60f, ~0, QueryTriggerInteraction.Ignore).OrderBy(x => x.distance))
            {
                if (shooterTransform && h.collider.transform.IsChildOf(shooterTransform)) continue;
                end = h.point;
                string key = h.collider.transform.root.name + "/" + h.collider.name;
                Hits[key] = Hits.TryGetValue(key, out var hn) ? hn + 1 : 1;
                var npc = h.collider.GetComponentInParent<Abstracts.GNPC>();
                if (npc) npc.TakeDamage(config.damage * damageMultiplier, GTHealth.DamageType.Bullet, h.point, h.normal);
                else onHit?.Invoke(h.collider.transform, config.damage * damageMultiplier, h.point);
                break;
            }
            FxStand.Line(shootOrigin, end, .012f, new Color(1f, .95f, .6f), .04f);
            return true;
        }
    }
}

namespace GPhys.Types.Objects
{
    internal static class AGrunt
    {
        internal static Vector3 AimPoint(Transform target) =>
            target.GetComponentInChildren<Collider>() is Collider c ? c.bounds.center : target.position;
        internal static bool IsAlive(Transform target) =>
            target && target.gameObject.activeInHierarchy && !(target.GetComponentInParent<Abstracts.GNPC>() is Abstracts.GNPC n && n.IsDead);
        internal static Transform HitTarget(Collider hit) => hit ? hit.transform.root : null;
    }

    internal static class RetroPlayerTargets
    {
        internal static IEnumerable<Transform> RemoteHeads() { yield break; }
        internal static bool IsPlayer(Transform target) => target && target == Abstracts.GNPC.GlobalGorillaTransform;
        public static float PlayerDamage;
        internal static bool DamageRemote(Transform target, float damage, string attacker, Abstracts.GNPC source = null,
            GTHealth.DamageType type = GTHealth.DamageType.Normal)
        {
            if (IsPlayer(target) || (target && Abstracts.GNPC.GlobalGorillaTransform && target.IsChildOf(Abstracts.GNPC.GlobalGorillaTransform)))
                PlayerDamage += damage;
            return true;
        }
    }
}

namespace GPhys.PhysNetwork
{
    public static class PhysNetworking
    {
        public static readonly List<string> Effects = new();
        internal static void PublishNpcEffect(Abstracts.GNPC npc, string effect, Vector3 origin, Vector3 vector, Vector3 extra = default) => Effects.Add(effect);
    }
}

namespace GPhys.Abstracts
{
    using GPhys.Types;

    public abstract class GNPC : MonoBehaviour
    {
        public virtual bool CanBeTargeted => true;
        public static System.Collections.Generic.List<GNPC> TargetableNPCs => global::GPhys.Plugin.SpawnedGNPCs_GNPCType;
        public static GNPC[] FindTargets() => TargetableNPCs.ToArray();
        internal System.Func<Transform, bool?> SourceMapCanTarget;
        public static Transform GlobalGorillaTransform { get; set; }
        public float maxHealth = 100f;
        protected float currentHealth;
        protected bool isDead;
        public bool deathCreatesRagdoll = true;
        protected internal bool IsNetworkReplica => false;
        public bool IsDead => isDead;
        public float CurrentHealth => currentHealth;
        public abstract string NpcClass { get; }
        public virtual bool CanBleed => true;

        protected virtual void Start()
        {
            currentHealth = maxHealth;
            Plugin.SpawnedGNPCs_GNPCType.Add(this);
        }

        protected virtual void Update() { if (!isDead) Think(); }
        public virtual void FixedUpdate() { }
        protected abstract void Think();

        public virtual Vector3 WorldSpaceCenter() => transform.position;
        public virtual Vector3 EyePosition() => transform.position;
        public virtual Transform Look() => null;
        public virtual void Gib() { }

        public virtual void TakeDamage(float damage) => TakeDamage(damage, GTHealth.DamageType.Normal);
        public virtual void TakeDamage(float damage, string damager) => TakeDamage(damage, GTHealth.DamageType.Normal, damager);
        public virtual void TakeDamage(float damage, GTHealth.DamageType type) { if (CanTakeDamageOfType(type)) ApplyDamageAmount(damage, null); }
        public virtual void TakeDamage(float damage, GTHealth.DamageType type, string damager) => TakeDamage(damage, type);
        public virtual void TakeDamage(float damage, GTHealth.DamageType type, Vector3 hitPoint, Vector3 normalHit) => TakeDamage(damage, type);
        public virtual void TakeDamage(float damage, GTHealth.DamageType type, Vector3 hitPoint, Vector3 normalHit, string damager) => TakeDamage(damage, type, hitPoint, normalHit);
        protected virtual void ApplyDamageAmount(float amount, string context)
        {
            currentHealth -= amount;
            OnTakeDamage(amount);
            if (currentHealth <= 0f) Die();
        }
        protected virtual void OnTakeDamage(float damage) { }
        public virtual bool CanTakeDamageOfType(GTHealth.DamageType type) => true;

        protected void Die()
        {
            if (isDead) return;
            isDead = true;
            Plugin.SpawnedGNPCs.Remove(gameObject.name);
            OnDie();
        }
        protected abstract void OnDie();

        public void ForceChangeState(string newState) => HandleForceChangeState(newState);
        protected abstract void HandleStateChange();
        public abstract string GetCurrentState();
        public abstract void HandleForceChangeState(string newState);
        protected internal virtual bool UsePossessedAbility(Vector3 aim, bool reload) => false;
        internal virtual void ReplayNpcEffect(string effect, Vector3 point, Vector3 direction, Vector3 extra) { }
        protected internal virtual float PossessedAttackInterval => .4f;
    }
}
