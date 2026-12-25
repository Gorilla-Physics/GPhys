// just enough game around the real CombineBall.cs and HL2FXLibrary.cs to throw one about.
using System.Collections.Generic;
using UnityEngine;

namespace GorillaLocomotion
{
    public class GTPlayer : MonoBehaviour { public static GTPlayer Instance; public SphereCollider headCollider; }
}

namespace GPhys
{
    public class Plugin { public static readonly Plugin Instance = new(); public GameObject GunshipMachineProjectile_FleshHit; }
}

namespace GPhys.PhysNetwork
{
    public class NetworkedObject : MonoBehaviour { public bool isMine = true; }
}

namespace GPhys.Abstracts
{
    public class GNPC : MonoBehaviour
    {
        public static readonly List<GNPC> All = new();
        public static GNPC[] FindTargets() { All.RemoveAll(npc => !npc); return All.ToArray(); }
        public string NpcClass = "Zombie";
        public float maxHealth = 50f, Taken;
        public bool IsDead, CanBeTargeted = true, fizzleWhenDead;
        public Vector3 fizzleVelocity;
        public Vector3 WorldSpaceCenter() => transform.position;
        public void TakeDamage(float amount, string attacker)
        {
            Taken += amount;
            IsDead = true;
            GetComponent<Collider>().enabled = false;
        }
        void Awake() => All.Add(this);
    }
}

namespace GPhys.Types
{
    public class Billboard : MonoBehaviour { }
    public static class GSounds { public static AudioClip Get(string name) => null; }
    public static class ComponentExtensions { public static void PlayClipsAtPoint(this AudioClip[] clips, Vector3 at, float volume = 1f) { } }

    public class GTHealth
    {
        public enum DamageType { EnergyBeam }
        public static readonly GTHealth Instance = new();
        public float Taken;
        public void Damage(float amount, DamageType type, string who) => Taken += amount;
    }

    public class FizzleManager
    {
        public static readonly FizzleManager Instance = new();
        static readonly HashSet<GameObject> fizzling = new();
        public static bool IsFizzling(GameObject body) => fizzling.Contains(body);
        public void FizzleObject(GameObject body, float time) => fizzling.Add(body);
    }

    public class ExplosionLibrary
    {
        public static readonly ExplosionLibrary Instance = new();
        public readonly List<string> Booms = new();
        public string GetExplosionData(string name) => name;
        public void Explode(string data, Vector3 at, GPhys.Abstracts.GNPC shooter, bool authoritative) => Booms.Add(data);
    }
}

namespace GPhys.Types.Objects
{
    public class Hunter : GPhys.Abstracts.GNPC { }
    public class Strider : GPhys.Abstracts.GNPC { }
    public class Ragdoll : MonoBehaviour { }
}
