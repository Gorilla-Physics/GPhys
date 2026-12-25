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

// Minimal game bindings for the isolated Unity regression. No BepInEx, networking or audio assets.
using System;
using System.Collections.Generic;
using GPhys.Abstracts;
using UnityEngine;
using DamageType = GPhys.Types.GTHealth.DamageType;

public class VRRig : MonoBehaviour { public bool isLocal; }
namespace GorillaLocomotion { public class GTPlayer : MonoBehaviour { } }
namespace GPhys.PhysNetwork
{
    public class NetworkedObject : MonoBehaviour { public bool isMine; }
    public static class PhysNetworking
    {
        public static void PublishNpcEffect(GNPC npc, string effect, Vector3 point, Vector3 data) { }
        public static bool DamageFromPossession(GNPC npc, VRRig rig, float damage, DamageType type) => false;
        public static readonly List<(VRRig rig, float floor)> Poisoned = new();
        public static void PoisonPlayer(VRRig rig, float floor, string attacker) => Poisoned.Add((rig, floor));
    }
}
namespace GPhys
{
    public class Plugin
    {
        public static Plugin Instance = new Plugin();
        public static List<GNPC> SpawnedGNPCs_GNPCType = new List<GNPC>();
        public GameObject AntlionGuardCounterpart;
        public GNPC SpawnAntlion(Vector3 p, Quaternion q, bool b) => throw new NotSupportedException();
    }
    public static class Log
    {
        public static void Warn(string message) => Debug.LogWarning(message);
        public static void Info(string message) => Debug.Log(message);
        public static void Chatty(string message) => Debug.Log(message);
    }
    public static class GSounds
    {
        public static Func<string, AudioClip> Load;
        public static AudioClip Get(string name) => Load?.Invoke(name);
    }
}
namespace GPhys.Types
{
    public class GTHealth : MonoBehaviour
    {
        public enum DamageType { Slash, Blast, Crush, Bullet, Poison }
        public static GTHealth Instance;
        public float currentHealth;
        public void Damage(float damage, DamageType type, string source) { currentHealth -= damage; Hits.Add((damage, type, source)); }
        public readonly List<(float damage, DamageType type, string source)> Hits = new();
        public void PoisonDown(float floor, string source) { if (currentHealth > floor) Damage(currentHealth - floor, DamageType.Poison, source); }
        public void DoLaunch(Vector3 force) { }
    }
    public static class HL2Props { public const float HU = .019f; }
    public class HL2FXLibrary
    {
        public static bool Ready => false;
        public static HL2FXLibrary Instance;
        public void HunterDamage(Vector3 point, Vector3 normal) { }
        public void Dust(Vector3 point, Vector3 direction, float size, float speed) { }
    }
    public static class GlobalEffects
    {
        public class ScreenEffects
        {
            public static ScreenEffects Instance;
            public void INTERN_SCREENSHAKE(Vector3 p, float a, float f, float d, float r, bool air) { }
            public void FlashScreen(float duration, Color color) { }
        }
    }
    public class GConsole
    {
        public class ConVar
        {
            readonly int value;
            public ConVar(string name, string initial, string help) => value = int.Parse(initial);
            public float GetFloat() => value;
            public bool GetBool() => value != 0;
            public int GetInt() => value;
        }
    }
    public class Antlion : GNPC { }
    public static class SoundEmitters { public static AudioSource AddEmitter(this GameObject owner) => owner.AddComponent<AudioSource>(); }
    public static class CombineTurrets { public static float SoundLevelRadius(float db) => 1000f / (db > 50f ? 20f / (db - 50f) : 4f); }
    public static class AntlionGrub
    {
        public static Material Glow;
        public static Material MakeGlowMaterial() => Glow ? new Material(Glow) : null;
    }
    public static class Controller
    {
        public static MeshRenderer CreateSprite(string name, Material material, Vector3 position, float size)
        {
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = name;
            quad.transform.position = position;
            quad.transform.localScale = Vector3.one * size;
            UnityEngine.Object.Destroy(quad.GetComponent<Collider>());
            quad.GetComponent<MeshRenderer>().sharedMaterial = material;
            return quad.GetComponent<MeshRenderer>();
        }
        public static void OrientSprite(Transform sprite) { if (Camera.main) sprite.rotation = Camera.main.transform.rotation; }
    }
    public static class RetroPlayerTargets
    {
        public static IEnumerable<Transform> RemoteHeads() => Array.Empty<Transform>();
        public static bool DamageRemote(Transform victim, float damage, string name, GNPC source, DamageType type) => true;
    }
}
namespace GPhys.Abstracts
{
    public class Squad
    {
        public class Member { public GNPC NPC; }
        public List<Member> SquadMembers = new List<Member>();
    }
    public class GNPC : MonoBehaviour
    {
        public virtual bool CanBeTargeted => true;
        public static System.Collections.Generic.List<GNPC> TargetableNPCs => global::GPhys.Plugin.SpawnedGNPCs_GNPCType;
        public static GNPC[] FindTargets() => TargetableNPCs.ToArray();
        public Action<GNPC> OnDeath;
        public bool IsNetworkReplica, isBeingMindControlled, canThink = true;
        public bool deathCreatesRagdoll;
        public GameObject RagdollCounterpart;
        public Action<GameObject> CustomRagdollManag;
        public GameObject LastRagdoll;
        public void CreateRagdoll(Vector3 velocity)
        {
            foreach (var col in GetComponentsInChildren<Collider>()) Destroy(col);
            LastRagdoll = Instantiate(RagdollCounterpart, transform.position, transform.rotation);
            foreach (var rb in LastRagdoll.GetComponentsInChildren<Rigidbody>()) rb.isKinematic = false;
            CustomRagdollManag.Invoke(LastRagdoll);
            LastRagdoll.AddComponent<GPhys.Types.Objects.Ragdoll>().Initialize();
        }
        public bool IsDead => currentHealth <= 0;
        public float maxHealth = 500, currentHealth = 500;
        public float CurrentHealth => currentHealth;
        public float GetHealthPercentage() => currentHealth / maxHealth;
        public Transform GlobalGorillaTransform;
        public Squad currentSquad;
        public LayerMask groundLayer = -1;
        public Func<Transform, bool?> SourceMapCanTarget;
        public virtual string NpcClass => "test";
        public virtual Vector3 EyePosition() => transform.position;
        public virtual Vector3 WorldSpaceCenter() => transform.position + Vector3.up;
        public virtual Vector3 GetHullMins() => default;
        public virtual Vector3 GetHullMaxs() => default;
        public virtual Color GetBloodColor() => default;
        public virtual Transform Look() => null;
        public bool CanSee(Transform t) => true;
        public void JoinSquad(Squad s) => currentSquad = s;
        public void ForceKill() => OnDie();
        protected virtual void Start() => currentHealth = maxHealth;
        protected virtual void Update() { }
        protected virtual void OnDestroy() { }
        public virtual void FixedUpdate() { }
        protected virtual void Think() { }
        protected virtual void OnDie() { }
        public virtual string GetCurrentState() => "";
        public virtual void HandleForceChangeState(string state) { }
        protected virtual void HandleStateChange() { }
        public virtual void TakeDamage(float damage) => currentHealth -= damage;
        public void TakeDamage(float damage, string source) => TakeDamage(damage);
        public virtual void TakeDamage(float damage, DamageType type) => TakeDamage(damage);
        public virtual void TakeDamage(float damage, DamageType type, Vector3 point, Vector3 normal) => currentHealth -= damage;
        public void TakeDamage(float damage, DamageType type, Vector3 point, Vector3 normal, string source) => TakeDamage(damage, type, point, normal);
        protected internal virtual bool UsesNativePossessedGait => false;
        protected internal virtual bool PossessedMovementLocked => false;
        protected internal virtual float PossessedAttackInterval => 0;
        protected internal virtual float PossessedGroundSpeed(float speed, bool sprint) => speed;
        protected internal virtual bool UsePossessedAbility(Vector3 aim, bool reload) => false;
        protected Transform PossessionAimVictim(Vector3 aim, float range) => null;
        internal virtual void ReplayNpcEffect(string effect, Vector3 point, Vector3 direction, Vector3 extra) { }
    }
}
namespace GPhys.Types.Studio { public class StudioRig : MonoBehaviour { public (string Key, int Id) Face; } }
namespace GPhys.Types
{
    public static class ImpactSoundManager
    {
        public enum ImpactType { ImpactHard, ImpactSoft }
        public static void PlayImpactSound(this RaycastHit hit, ImpactType type, float volume) { }
    }
    public static class ComponentExtensions
    {
        public static void PlayBodySound(Vector3 at, ImpactSoundManager.ImpactType type, float volume) { }
        public static void PlayStriderBodySound(Vector3 at, ImpactSoundManager.ImpactType type, float volume) { }
    }
}
