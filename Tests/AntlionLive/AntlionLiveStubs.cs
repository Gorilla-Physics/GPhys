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

// Only compiled in the isolated Unity test project. Physics, navmesh, animation and Antlion.cs are real;
// everything below stands in for the game and the rest of GPhys, and records what the antlions asked for.
global using static GPhys.Types.Usings;
#if GRUB_LIVE
global using System.Collections.Generic;
#endif
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Assembly-CSharp-Editor")]

public class VRRig : MonoBehaviour
{
    public class Head { public Transform rigTarget; }
    public bool isLocal;
    public Head head;
}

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
        static readonly Dictionary<string, AudioClip> cache = new();
        public static AudioClip Get(string name)
        {
            Played.Add(name);
            if (cache.TryGetValue(name, out var c)) return c;
#if UNITY_EDITOR
            foreach (var guid in UnityEditor.AssetDatabase.FindAssets(name + " t:AudioClip", new[] { "Assets/BundledAssets/GPhys/Audio" }))
            {
                var path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
                if (System.IO.Path.GetFileNameWithoutExtension(path) == name) { c = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(path); break; }
            }
#endif
            return cache[name] = c;
        }
    }

    public class Plugin : MonoBehaviour
    {
        public static Plugin Instance;
        public static List<Abstracts.GNPC> SpawnedGNPCs_GNPCType = new();
        public List<Material> antlionSkins = new();
        public List<GameObject> createdObjects = new();
        public List<Types.GPhysWaterVolume> allWaterVolumes = new();
        public GameObject AntlionPrefab, AntlionWorkerPrefab, AntlionCounterpart;
        public Abstracts.GNPC SpawnAntlion(Vector3 position, Quaternion rotation, bool startBurrowed = false)
        {
            var go = Instantiate(AntlionPrefab, position, rotation);
            var ai = go.AddComponent<Types.Objects.Antlion>();
            ai.unBorrowWhenSpawned = startBurrowed;
            createdObjects.Add(go);
            return ai;
        }
        public GameObject RollerMinePrefab, AntlionGrubPrefab;
        public Abstracts.GNPC SpawnRollerMine(Vector3 position, Quaternion rotation, bool buried = false)
        {
            var go = Instantiate(RollerMinePrefab, position, rotation);
            var ai = go.AddComponent<Types.Objects.RollerMine>();
            ai.m_bStartBuried = buried;
            createdObjects.Add(go);
            return ai;
        }
        public Abstracts.GNPC SpawnAntlionGrub(Vector3 position, Quaternion rotation)
        {
            var go = Instantiate(AntlionGrubPrefab, position + Vector3.up * (16f * Types.HL2Props.HU), rotation);
            var ai = go.AddComponent<Types.Objects.AntlionGrub>();
            createdObjects.Add(go);
            return ai;
        }
        public Abstracts.GNPC SpawnAntlionWorker(Vector3 position, Quaternion rotation, bool startBurrowed = false)
        {
            var go = Instantiate(AntlionWorkerPrefab, position, rotation);
            var ai = go.AddComponent<Types.Objects.Antlion>();
            ai.isWorker = true;
            ai.unBorrowWhenSpawned = startBurrowed;
            createdObjects.Add(go);
            return ai;
        }
    }
}

namespace GPhys.Types
{
    [AttributeUsage(AttributeTargets.All)] public sealed class ExtremelyDeprecatedAttribute : Attribute { }

    public static class Usings
    {
        public static readonly List<string> PointSounds = new();
        public static T PrecacheAsset<T>(string name) where T : UnityEngine.Object
        {
#if UNITY_EDITOR
            foreach (var guid in UnityEditor.AssetDatabase.FindAssets(name + " t:" + typeof(T).Name, new[] { "Assets/BundledAssets/GPhys" }))
            {
                var path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
                if (System.IO.Path.GetFileNameWithoutExtension(path) == name) return UnityEditor.AssetDatabase.LoadAssetAtPath<T>(path);
            }
#endif
            return null;
        }
        public static void EmitSound(Vector3 position, string clipName = null, float volume = 1f, float pitch = 1f) { PointSounds.Add(clipName); GSounds.Get(clipName); }
        public static int RandomInt(int min, int max) => UnityEngine.Random.Range(min, max + 1);
        public static float RandomFloat(float min, float max) => UnityEngine.Random.Range(min, max);
    }

    public static class ComponentExtensions
    {
        public static void DelayedAction(this MonoBehaviour mb, float delaySeconds, Action action) => mb.StartCoroutine(Delay(delaySeconds, action));
        static IEnumerator Delay(float s, Action a) { yield return new WaitForSeconds(s); a(); }
        public static Transform FindBone(this MonoBehaviour mb, string name, Transform targ = null) => mb.transform.FindBone(name, targ);
        public static Transform FindBone(this Transform transform, string name, Transform targ = null) =>
            (targ ? targ : transform).GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);
        public static void PlayBodySound(Vector3 at, ImpactSoundManager.ImpactType type, float volume) { }
        public static void PlayStriderBodySound(Vector3 at, ImpactSoundManager.ImpactType type, float volume) { }
        public static void ForEach<T>(this IEnumerable<T> e, Action<T> a) { foreach (var x in e) a(x); }
    }

    public static class GConsole
    {
        public class ConVar
        {
            public static readonly Dictionary<string, ConVar> All = new();
            public string value;
            public ConVar(string name, string initial, string help) { value = initial; All[name] = this; }
            public float GetFloat() => float.Parse(value, System.Globalization.CultureInfo.InvariantCulture);
            public int GetInt() => (int)GetFloat();
            public bool GetBool() => GetFloat() != 0;
        }
    }

    public class GTHealth : MonoBehaviour
    {
        public enum DamageType { Normal, Bullet, Slash, Crush, Blast, Burn, Shock, Fall, Drown, Acid, Sonic, NerveGas, Radiation, Poison, Freeze, Vehicle, EnergyBeam, SelfInflicted }
        public static GTHealth Instance;
        public float currentHealth = 100, maxHealth = 100;
        public readonly Dictionary<DamageType, float> Taken = new();
        public readonly List<Vector3> Launches = new();
        public void Damage(float amount, DamageType type, string attacker) { currentHealth -= amount; Taken[type] = Taken.TryGetValue(type, out var t) ? t + amount : amount; }
        public void DoLaunch(Vector3 vel) => Launches.Add(vel);
        public void Heal(float amount) => currentHealth = Mathf.Min(maxHealth, currentHealth + amount);
    }

    public static class ImpactSoundManager
    {
        public enum SurfaceType { Metal, Flesh, Wood, Concrete }
        public enum ImpactType { ImpactSoft, ImpactHard }
        public static void PlayImpactSound(this RaycastHit hit, ImpactType type, float volume) { }
    }

    public static class HL2Props
    {
        public const float HU = .019f;
        const string Root = "Assets/BundledAssets/GPhys/Models/HL2Props/";
        public static readonly List<string> Spawned = new();
        public static GameObject Model(string path) => PrecacheAssetAt<GameObject>(Root + path + ".obj");
        static T PrecacheAssetAt<T>(string full) where T : UnityEngine.Object =>
#if UNITY_EDITOR
            UnityEditor.AssetDatabase.LoadAssetAtPath<T>(full);
#else
            null;
#endif
        public static GameObject Spawn(string path, Vector3 position, Quaternion rotation, float mass, string name = null,
            ImpactSoundManager.SurfaceType surface = ImpactSoundManager.SurfaceType.Metal, bool debris = false)
        {
            var model = Model(path);
            if (!model) { Log.Warn($"[HL2Props] {path} isn't in the bundle yet"); return null; }
            var obj = UnityEngine.Object.Instantiate(model, position, rotation);
            obj.name = name ?? model.name;
            Spawned.Add(obj.name);
            foreach (var old in obj.GetComponentsInChildren<Collider>()) UnityEngine.Object.DestroyImmediate(old);
            foreach (var filter in obj.GetComponentsInChildren<MeshFilter>())
            {
                var mesh = filter.sharedMesh;
                if (!mesh) continue;
                if (!mesh.isReadable)
                {
                    var box = filter.gameObject.AddComponent<BoxCollider>();
                    box.center = mesh.bounds.center;
                    box.size = mesh.bounds.size;
                    Log.Warn($"[HL2Props] {path} isn't Read/Write enabled in the bundle; using a box collider.");
                    continue;
                }
                var collider = filter.gameObject.AddComponent<MeshCollider>();
                collider.sharedMesh = mesh;
                collider.convex = true;
            }
            var body = obj.AddComponent<Rigidbody>();
            body.mass = mass;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            return obj;
        }

        public sealed class HL2Gib : MonoBehaviour { public float lifetime = 25f; }
    }

    public static class CombineTurrets
    {
        public static AudioSource[] MakeChannels(Transform t)
        {
            var list = new AudioSource[5];
            for (int i = 0; i < 5; i++) { var g = new GameObject("Chan " + i); g.transform.SetParent(t, false); list[i] = g.AddComponent<AudioSource>(); list[i].spatialBlend = 1; }
            return list;
        }
        public static float SoundLevelRadius(float db) => db * 20f;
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
        public static GameObject Blob(Vector3 pos, float size, Color c, float life)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.position = pos;
            go.transform.localScale = Vector3.one * size;
            go.GetComponent<Renderer>().sharedMaterial = Unlit(c);
            UnityEngine.Object.Destroy(go, life);
            return go;
        }
    }

    public class HL2FXLibrary : MonoBehaviour
    {
        public static HL2FXLibrary Instance;
        public static bool Ready => Instance;
        public void GaussExplosion(Vector3 pos, Vector3 dir) { FxStand.Count("gauss"); FxStand.Blob(pos, .2f, new Color(.6f, .8f, 1f), .2f); }
        public void Dust(Vector3 origin, Vector3 dir, float size, float speed) { FxStand.Count("dust"); FxStand.Blob(origin, size * HL2Props.HU, new Color(.55f, .45f, .3f), .6f); }
    }

    public static class DecalSystem
    {
        public static void CreateBulletHole(RaycastHit hit, Vector3 dir) => FxStand.Count("bullethole");
        public static void ProjectBlood(RaycastHit hit, Color c, float size, float lifetime = 30f) { FxStand.Count("decal"); FxStand.Blob(hit.point, size * .3f, c, 3f); }
    }

    public static class BloodSystem
    {
        public static void SplashBlood(Vector3 pos, float size, float[] rgb) { FxStand.Count("blood"); FxStand.Blob(pos, .05f * size + .05f, new Color(rgb[0], rgb[1], rgb[2]), .4f); }
    }

    public static class GlobalEffects
    {
        public class ScreenEffects
        {
            public static ScreenEffects Instance = new();
            public void INTERN_SCREENSHAKE(Vector3 p, float a, float f, float d, float r, bool air) => FxStand.Count("shake");
        }
    }

    internal static class WaterEffects
    {
        internal static void Splash(Vector3 surface, float scale)
        {
            if (GTWaterSplashManager.Instance) GTWaterSplashManager.Instance.SpawnSplash(surface, Quaternion.identity, scale / 16f);
        }
    }

    internal static class FizzleManager { internal static void TeslaHitboxes(Renderer[] renderers, int beams) => FxStand.Count("zap"); }

    public class GTWaterSplashManager : MonoBehaviour
    {
        public static GTWaterSplashManager Instance;
        public void SpawnSplash(Vector3 pos, Quaternion rot, float scale, float a = 1, bool b = false) { FxStand.Count("splash"); FxStand.Blob(pos, .3f * scale, new Color(.6f, .8f, 1f), .5f); }
    }

    public class GPhysWaterVolume : MonoBehaviour
    {
        public Bounds bounds;
        public bool water => true;
        public float GetSurfaceY() => bounds.max.y;
        public bool IsPointInsideXZ(Vector3 p) => p.x > bounds.min.x && p.x < bounds.max.x && p.z > bounds.min.z && p.z < bounds.max.z;
    }

    public static class GPhysGorTag { public static bool isInVehicle; public static Objects.GVehicle Vehicle; }

    public class ExplosionLibrary : MonoBehaviour
    {
        public static ExplosionLibrary Instance;
        public void ExplodeVisualOnly(string kind, Vector3 pos) { FxStand.Count("explosion"); FxStand.Blob(pos, 1.2f, new Color(1f, .55f, .1f), .4f); }
    }

    public class ScentManager
    {
        public enum ScentType { Position }
        public enum Scents { Gunfire, Gib, SmellDanger }
        public static void CreateScent(ScentType t, Scents s, Vector3 p, float a, float b, bool c) => FxStand.Count("scent");
    }
}

namespace GPhys.Types.Objects
{
    using GPhys.Abstracts;

    public class DummyNPC : GNPC
    {
        public override string NpcClass => GetType().Name;
        protected override void Think() { }
        protected override void OnDie() { }
        protected override void HandleStateChange() { }
        public override string GetCurrentState() => isDead ? "dead" : "idle";
        public override void HandleForceChangeState(string s) { }
        public override Vector3 WorldSpaceCenter() => transform.position + Vector3.up * .9f;
    }
    public class AntlionGuard : DummyNPC { }
#if !GRUB_LIVE
    public class AntlionGrub : DummyNPC { }
#endif
    public class ClassicAntlion : DummyNPC { }
    public class Barnacle : DummyNPC { }
    public class Vortigaunt : DummyNPC { }

    public class Controller : MonoBehaviour
    {
        internal static MeshRenderer CreateSprite(string name, Material material, Vector3 position, float size)
        {
            if (material == null) return null;
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = name;
            quad.transform.position = position;
            quad.transform.localScale = Vector3.one * size;
            Destroy(quad.GetComponent<Collider>());
            var renderer = quad.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            OrientSprite(quad.transform);
            return renderer;
        }
        internal static void OrientSprite(Transform sprite) { var c = Camera.main; if (c) sprite.rotation = c.transform.rotation; }
    }
    public class GVehicle : MonoBehaviour { }

    public static class CombineMine
    {
        public static readonly List<(Vector3 pos, float dmg, float radius)> Blasts = new();
        public static void ExplosionCreate(GNPC owner, Vector3 pos, float damage, float radiusHU, string who)
        {
            Blasts.Add((pos, damage, radiusHU));
            foreach (var n in Plugin.SpawnedGNPCs_GNPCType.ToArray())
                if (n && n != owner && !n.IsDead && Vector3.Distance(n.WorldSpaceCenter(), pos) < radiusHU * HL2Props.HU)
                    n.TakeDamage(damage, GTHealth.DamageType.Blast, n.WorldSpaceCenter(), Vector3.up, who);
            var g = GNPC.GlobalGorillaTransform;
            if (g && Vector3.Distance(g.position, pos) < radiusHU * HL2Props.HU) GTHealth.Instance.Damage(damage, GTHealth.DamageType.Blast, who);
        }
    }

    public class CombineSoldier : DummyNPC
    {
        protected override void Start() { maxHealth = 50; isCombine = true; base.Start(); }
    }
#if GRUB_LIVE
    public class Antlion : DummyNPC { public bool isWorker, unBorrowWhenSpawned; }
    public class RollerMine : DummyNPC { public bool m_bStartBuried; }
#else
    public class Ragdoll : MonoBehaviour { }
#endif

    public class Hint : MonoBehaviour
    {
        public enum Hint_e { HINT_NONE = 0, HINT_ANTLION_BURROW_POINT = 400, HINT_ANTLION_THUMPER_FLEE_POINT = 401 }
        public static List<Hint> activeHints = new();
        public Hint_e hintType;
    }

    internal static class PhysGun
    {
        internal static bool IsPlayerCollider(Collider c) => c && GNPC.GlobalGorillaTransform && c.transform.IsChildOf(GNPC.GlobalGorillaTransform);
    }

    internal static class RetroPlayerTargets
    {
        internal static IEnumerable<Transform> RemoteHeads() { yield break; }
        internal static bool DamageRemote(Transform target, float damage, string attacker, GNPC source = null, GTHealth.DamageType type = GTHealth.DamageType.Normal) => false;
    }
}

namespace GPhys.Types.Objects.Healers
{
    public class Battery : MonoBehaviour
    {
        public const float SkBattery = 15f;
        public static int Pickups;
        bool used;
        public void OnTriggerEnter(Collider other) => TryPickup(other);
        public void OnTriggerStay(Collider other) => TryPickup(other);
        public void OnCollisionEnter(Collision collision) => TryPickup(collision.collider);
        void TryPickup(Collider other)
        {
            if (used || !IsLocalPlayer(other) || !MyTouch()) return;
            used = true;
            Pickups++;
            Destroy(gameObject);
        }
        protected virtual bool MyTouch() => true;
        internal static bool IsLocalPlayer(Collider other) => PhysGun.IsPlayerCollider(other);
        internal static void PlayPickup(string clipPath) => GSounds.Played.Add(System.IO.Path.GetFileNameWithoutExtension(clipPath));
    }
}

namespace Photon.Pun.UtilityScripts { public static class PunTeams { } }

namespace GPhys.Types.Studio
{
    public class StudioRig : MonoBehaviour { public class StudioFace { public string Key; } public StudioFace Face; }
}

namespace GPhys.PhysNetwork
{
    public static class PhysNetworking
    {
        public static readonly List<string> Effects = new();
        internal static void PublishNpcEffect(Abstracts.GNPC npc, string effect, Vector3 origin, Vector3 vector, Vector3 extra = default) => Effects.Add(effect);
        internal static void MarkLocalOnly(GameObject go) { }
        internal static bool DamageFromPossession(Abstracts.GNPC npc, VRRig rig, float damage, Types.GTHealth.DamageType type) => false;
    }
}

namespace GPhys.Abstracts
{
    using GPhys.Types;

    public class Squad
    {
        public class Member { public GNPC NPC; }
        public List<Member> SquadMembers = new();
    }

    public class NPCModelData
    {
        public class AttachPoint
        {
            public string Name, Bone; public Vector3 Pos, Rot;
            public AttachPoint(string name, string bone, Vector3 pos, Vector3 rot) { Name = name; Bone = bone; Pos = pos; Rot = rot; }
        }
        readonly AttachPoint[] points; readonly Transform model;
        public NPCModelData(string name, AttachPoint[] points, Transform modelTransform) { this.points = points; model = modelTransform; }
        public Vector3 GetPointPosition(string name)
        {
            var p = points.First(x => x.Name == name);
            var b = model.GetComponentsInChildren<Transform>(true).First(t => t.name == p.Bone);
            return b.TransformPoint(p.Pos);
        }
    }

    public abstract class GNPC : MonoBehaviour
    {
        public virtual bool CanBeTargeted => true;
        public static System.Collections.Generic.List<GNPC> TargetableNPCs => global::GPhys.Plugin.SpawnedGNPCs_GNPCType;
        public static GNPC[] FindTargets() => TargetableNPCs.ToArray();
        internal System.Func<Transform, bool?> SourceMapCanTarget;
        public interface INPCSkin { string Name { get; } void ApplyTo(GameObject npc); void RemoveFrom(GameObject npc); }

        public static Transform GlobalGorillaTransform { get; set; }
        public static bool globalDisableThinking;
        public LayerMask groundLayer = ~0;
        public float maxHealth = 100f;
        protected float currentHealth;
        protected bool isDead;
        public bool deathCreatesRagdoll = true;
        public GameObject RagdollCounterpart;
        public Action<GameObject> CustomRagdollManag;
        public Squad currentSquad;
        public bool isCombine, isMachineryOrPowerful;
        public virtual bool IsCombine => isCombine;
        public static Types.GConsole.ConVar noTarget = new("notarget", "0", "");
        public void ForceKill(string who) { if (!isDead) { currentHealth = 0; Die(); } }
        public void KillWithVelocity(Vector3 v) => ForceKill("velocity");
        protected Transform PossessionAimVictim(Vector3 aim, float range) => null;
        public bool disableThinking;
        public string lastAttacker = "";
        internal bool IsBarnacleCaptive { get; set; }
        public bool ExternalDriver;
        public bool isBeingMindControlled => ExternalDriver;
        protected internal bool IsNetworkReplica => false;
        protected List<INPCSkin> availableSkins = new();
        public NPCModelData NPCModelData;
        public bool IsDead => isDead;
        public float CurrentHealth => currentHealth;
        public abstract string NpcClass { get; }
        public GameObject LastRagdoll;
        float nextThink;

        protected virtual void Start()
        {
            if (currentHealth <= 0) currentHealth = maxHealth;
            Plugin.SpawnedGNPCs_GNPCType.Add(this);
        }
        protected virtual void Update()
        {
            if (isDead || globalDisableThinking) return;
            if (Time.time >= nextThink) { nextThink = Time.time + .1f; Think(); }
        }
        protected virtual void OnDestroy() => Plugin.SpawnedGNPCs_GNPCType.Remove(this);
        protected abstract void Think();

        internal void PlaceNavMeshAgent(bool reportFailure = true)
        {
            var agent = GetComponent<NavMeshAgent>();
            if (agent && agent.isActiveAndEnabled && !agent.isOnNavMesh && NavMesh.SamplePosition(transform.position, out var hit, 5f, NavMesh.AllAreas)) agent.Warp(hit.position);
        }

        public virtual void ApplySkin(INPCSkin skin) => skin.ApplyTo(gameObject);
        public NPCModelData CreateData(NPCModelData data) => NPCModelData = data;
        public static bool IsFriendlyAlliance(GNPC npc) => false;

        public virtual Vector3 WorldSpaceCenter() => transform.position;
        public virtual Vector3 EyePosition() => transform.position;
        public virtual Transform Look() => null;
        public virtual Color GetBloodColor() => Color.red;
        public virtual float GetBloodAlpha() => 1f;
        public virtual void OnBleedEffect(Vector3 point, float damage) { }
        public virtual bool CanBleed => true;
        public virtual bool DeflectProjectiles() => false;
        public virtual void FixedUpdate() { }
        public virtual void Gib() { }
        public virtual void OnHitByObject(float mass, Vector3 basePos) => TakeDamage(mass * 5f, GTHealth.DamageType.Crush);

        public virtual void TakeDamage(float damage) => TakeDamage(damage, GTHealth.DamageType.Normal);
        public virtual void TakeDamage(float damage, string damager) => TakeDamage(damage, GTHealth.DamageType.Normal, damager);
        public virtual void TakeDamage(float damage, GTHealth.DamageType type) { if (!isDead && CanTakeDamageOfType(type)) ApplyDamageAmount(damage, null); }
        public virtual void TakeDamage(float damage, GTHealth.DamageType type, string damager) { lastAttacker = damager ?? ""; TakeDamage(damage, type); }
        public virtual void TakeDamage(float damage, GTHealth.DamageType type, Vector3 hitPoint, Vector3 normalHit) { if (!isDead && CanTakeDamageOfType(type)) ApplyDamageAmount(damage, null); }
        public virtual void TakeDamage(float damage, GTHealth.DamageType type, Vector3 hitPoint, Vector3 normalHit, string damager) { lastAttacker = damager ?? ""; TakeDamage(damage, type, hitPoint, normalHit); }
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
            if (deathCreatesRagdoll && RagdollCounterpart)
            {
                LastRagdoll = Instantiate(RagdollCounterpart, transform.position, transform.rotation);
                CustomRagdollManag?.Invoke(LastRagdoll);
                foreach (var r in GetComponentsInChildren<Renderer>()) r.enabled = false;
            }
            OnDie();
        }
        protected abstract void OnDie();

        protected abstract void HandleStateChange();
        public abstract string GetCurrentState();
        public abstract void HandleForceChangeState(string newState);
        internal virtual void ReplayNpcEffect(string effect, Vector3 point, Vector3 direction, Vector3 extra) { }

        protected internal virtual bool UsesNativePossessedGait => false;
        protected internal virtual bool PossessedMovementLocked => false;
        protected internal virtual bool PossessedMoveExternally => false;
        protected internal virtual float PossessedAttackInterval => .4f;
        protected internal virtual float PossessedGroundSpeed(float speed, bool sprint) => speed;
        protected internal virtual bool UsePossessedAbility(Vector3 aim, bool reload) => false;
        protected internal virtual bool UsePossessedSecondary(Vector3 aim) => false;
        protected internal virtual void UpdatePossessedMotion(Vector3 localVelocity) { }
        protected internal virtual bool TryPossessedJump(Vector3 direction) => false;
        protected internal virtual bool PossessedCanMelee => false;
        protected internal virtual void OnPossessed() { }
        protected internal virtual void OnPossessionEnded() { }
        protected internal virtual bool TryPossessedStep(Vector3 step, out Vector3 moved) { moved = default; return false; }
        protected internal virtual bool DrivePossessedGround(Vector3 input, bool sprint, bool jump) => false;
        protected internal virtual Vector3? PossessedEyePosition => null;
        protected Vector3 PossessionAimDirection => transform.forward;
        protected bool DamageWhilePossessed(Transform victim, float damage, GTHealth.DamageType type) => false;
        protected Vector3 PossessionAimPoint(Vector3 aim, float range) => transform.position + aim.normalized * range;
    }
}

namespace GPhys.Types.Maps.Source
{
    internal static class SourceEntityIO
    {
        internal static bool AntlionGoalAllowed(Vector3 position) => true;
    }

    internal static class SourceGroundRoute
    {
        internal static bool Allows(GPhys.Abstracts.GNPC npc, Vector3 from, UnityEngine.AI.NavMeshPath path) => true;
        internal static bool Allows(GPhys.Abstracts.GNPC npc, Vector3 from, Vector3 to) => true;
    }
}
