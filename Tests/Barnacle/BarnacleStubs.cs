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

// Only compiled in the isolated Unity test project. Physics, animation, and Barnacle.cs are real.
using System.Collections;
using UnityEngine;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Assembly-CSharp-Editor")]

namespace GorillaLocomotion
{
    public class GTPlayer : MonoBehaviour
    {
        public static GTPlayer Instance;
        public Transform turnParent;
        public LayerMask locomotionEnabledLayers;
        public Vector3 lastHeadPosition;
    }
}
public class GorillaTagger : MonoBehaviour
{
    public static GorillaTagger Instance;
    public Collider bodyCollider, headCollider;
}
public static class EZBHaptic
{
    public static class GPhysHaptics { public static void PlayNPCHaptic(string name, string action) {} }
}
namespace GPhys.Types
{
    public static class GPhysGorTag { public static bool isInVehicle; }
    public static class GConsole
    {
        public class ConVar
        {
            readonly float value;
            public ConVar(string name, string initial, string help) => value = float.Parse(initial);
            public float GetFloat() => value;
            public bool GetBool() => value != 0;
        }
    }
    public class GTHealth : MonoBehaviour
    {
        public enum DamageType { Normal, Acid, Slash, Crush }
        public static GTHealth Instance;
        public float currentHealth = 100;
        public void DoLaunch(Vector3 v) {}
        public void Damage(float amount, DamageType type, string attacker) => currentHealth -= amount;
    }
    public static class GSounds
    {
        public static AudioClip Get(string name) => UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(
            "Assets/BundledAssets/GPhys/Audio/Barnacle/" + name + ".wav");
    }
    public static class HL2Props
    {
        public const float HU = .019f;
        public static int Count;
        public static void SpawnSpecificGibs(Bounds bounds, Vector3 dir, float min, float max, string[] names)
        {
            foreach (string name in names)
            {
                string root = "Assets/BundledAssets/GPhys/Models/HL2Props/";
                var model = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(root + name + ".obj");
                var gib = Object.Instantiate(model, bounds.center, Random.rotation);
                var mat = name == "Gibs/hgibs" ? "skull1" : name.Substring(name.LastIndexOf('_') + 1);
                gib.GetComponentInChildren<Renderer>().sharedMaterial =
                    UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(root + "Gibs/" + mat + ".mat");
                gib.AddComponent<Rigidbody>().linearVelocity = Random.insideUnitSphere * min * HU;
                Count++;
            }
        }
    }
    public static class BloodSystem { public static void SplashBlood(Vector3 p, float scale, float[] color) {} }
    public static class DecalSystem { public static void ProjectBlood(RaycastHit h, Color c, float scale) {} }
    public static class Delay
    {
        public static void DelayedAction(this MonoBehaviour host, float delay, System.Action action)
        {
            IEnumerator Later() { yield return new WaitForSeconds(delay); action(); }
            host.StartCoroutine(Later());
        }
    }
}
namespace GPhys.Abstracts
{
    using GPhys.Types;
    public class GNPC : MonoBehaviour
    {
        public virtual bool CanBeTargeted => true;
        internal System.Func<Transform, bool?> SourceMapCanTarget;
        public static GConsole.ConVar noTarget = new GConsole.ConVar("notarget","0","");
        public bool IsDead, IsNetworkReplica, isMachineryOrPowerful, disableThinking, IsBarnacleCaptive, destroyRagdoll, deathCreatesRagdoll;
        public GameObject RagdollCounterpart;
        public float maxHealth = 100, CurrentHealth;
        protected string lastAttacker;
        float next;
        protected virtual void Start() { InitializeGNPC(); StartCoroutine(Thinking()); }
        protected virtual void InitializeGNPC() => CurrentHealth = maxHealth;
        IEnumerator Thinking()
        {
            while (!IsDead)
            {
                if (!disableThinking && !IsNetworkReplica && Time.time >= next) { Think(); next = Time.time + .1f; }
                yield return null;
            }
        }
        protected void SetNextThink(float delay) => next = Time.time + delay;
        public Transform TryFindTorsoOrPelvisFromRagdoll(Transform root) => root;
        public GameObject CreateRagdoll(Vector3 velocity) => Instantiate(RagdollCounterpart, transform.position, transform.rotation);
        public virtual string NpcClass => "Test";
        public virtual Color GetBloodColor() => Color.red;
        public virtual Vector3 WorldSpaceCenter() => transform.position;
        public virtual Vector3 EyePosition() => transform.position + Vector3.up * .1f;
        public virtual string GetCurrentState() => "";
        public virtual void HandleForceChangeState(string state) {}
        protected virtual void HandleStateChange() {}
        protected virtual void Think() {}
        public virtual void FixedUpdate() {}
        protected virtual void OnDestroy() {}
        public virtual void OnBleedEffect(Vector3 pos, float size) {}
        protected internal virtual bool UsePossessedAbility(Vector3 aim, bool reload) => false;
        public void TakeDamage(float amount, GTHealth.DamageType type, string attacker = null)
        {
            lastAttacker = attacker;
            ApplyDamageAmount(amount, null);
        }
        public void TakeDamage(float amount, GTHealth.DamageType type, Vector3 p, Vector3 n, string attacker) =>
            TakeDamage(amount, type, attacker);
        protected virtual void ApplyDamageAmount(float amount, string context)
        {
            CurrentHealth -= amount;
            if (!IsDead && CurrentHealth <= 0) { IsDead = true; OnDie(); }
        }
        protected virtual void OnDie() {}
    }
}
namespace GPhys.Types.Objects
{
    public enum HeadcrabType { Normal, Poison }
    public class Headcrab : GPhys.Abstracts.GNPC { public HeadcrabType headcrabType; }
    public class Antlion : GPhys.Abstracts.GNPC { public bool isWorker; }
    public class RetroBarnacle : GPhys.Abstracts.GNPC {}
}
public static class DeathMGR { public static void KillPlayer() {} }


