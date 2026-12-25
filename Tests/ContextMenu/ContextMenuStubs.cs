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


// just enough gphys for the real context menu files to compile and be clicked on.
using System;
using System.Collections.Generic;
using GPhys.Types;
using UnityEngine;
using UnityEngine.AI;

namespace GPhys
{
    public class MonoBehaviourish { public static implicit operator bool(MonoBehaviourish p) => p != null; }
    public static class Log
    {
        public static int Exceptions;
        public static void Exception(Exception e, string what = "") { Exceptions++; Debug.Log("EXCEPTION " + what + " " + e); }
        public static void Error(string s) => Debug.Log(s);
        public static void Warn(string s) => Debug.Log(s);
        public static void Info(string s) => Debug.Log(s);
    }

    public sealed class Plugin : MonoBehaviourish
    {
        public sealed class Info { public string NickName; }
        public sealed class Entry { public GameObject Prefab; public Func<Vector3, Quaternion, GameObject> SpawnFunc; }
        public static Plugin Instance = new Plugin();
        public bool menuEnabled;
        public int undone, redone, cleaned;
        public List<GameObject> createdObjects = new List<GameObject>();
        public List<Entry> allPrefabs = new List<Entry>();
        public Dictionary<string, GameObject> customSpawnables = new Dictionary<string, GameObject>();
        public void Undo() => undone++;
        public void Redo() => redone++;
        public void Cleanup() => cleaned++;
        public GameObject SpawnObjectWithName(string name, Vector3 at, Quaternion turn, bool approximate)
        {
            var made = allPrefabs.Find(p => p.Prefab.name == name).SpawnFunc(at, turn);
            createdObjects.Add(made);
            return made;
        }
    }
}

public class NetworkSystem { public static NetworkSystem Instance; public bool InRoom; }

namespace GPhys.PhysNetwork
{
    public class NetworkedObject : MonoBehaviour { public bool isMine = true; public string SpawnPrefab; }
    public interface IGPhysObservable
    {
        void OnGPhysSerializeView(Dictionary<string, object> data);
        void OnGPhysDeserializeView(Dictionary<string, object> data);
    }
    public static class PhysNetworking { public static string OwnerName(GameObject o) => "KLEINER"; }
}

namespace GPhys.Abstracts
{
    public class GNPC : MonoBehaviour
    {
        public interface INPCSkin { string Name { get; } void RemoveFrom(GameObject npc); }
        public sealed class TestSkin : INPCSkin { public string Name { get; set; } public void RemoveFrom(GameObject npc) { } }
        public class BodyGroup { public Renderer[] Renderers = new Renderer[0]; public Collider[] Colliders = new Collider[0]; }

        public static bool globalDisableThinking;
        public static GConsole.ConVar noTarget = new GConsole.ConVar("notarget", "0");
        public Dictionary<string, BodyGroup> BodyGroups = new Dictionary<string, BodyGroup>();
        public List<INPCSkin> skins = new List<INPCSkin>();
        private INPCSkin skin;
        public float maxHealth = 100f, CurrentHealth = 40f;
        public bool IsDead, disableThinking, isBeingMindControlled, gibbed, possessed;
        public NavMeshAgent PossessedAgent => null;
        public void SetBodyGroup(string name, bool on) { foreach (var r in BodyGroups[name].Renderers) r.enabled = on; }
        public IEnumerable<INPCSkin> GetAvailableSkins() => skins;
        public INPCSkin GetCurrentSkin() => skin;
        public void ApplySkin(INPCSkin s) => skin = s;
        public void SetHealth(float h) => CurrentHealth = h;
        public void MakeNotKillable() => maxHealth = CurrentHealth = float.MaxValue;
        public void ForceKill(string by = "") => IsDead = true;
        public virtual void Gib() => IsDead = gibbed = true;
        public bool TryPossess() => possessed = true;
    }
    public class GVehicle : MonoBehaviour { public bool EntranceLocked, entered; public void OnPlayerEnter() => entered = true; }
    public class GPhysHoldable : MonoBehaviour { }
}

namespace GPhys.Types.Objects
{
    public class Seat : GPhys.Abstracts.GVehicle { }
    public class RollerMine : GPhys.Abstracts.GNPC { public void Explode() => IsDead = true; }
    public class CeilingTurret : GPhys.Abstracts.GNPC { }
    public class CombineCamera : GPhys.Abstracts.GNPC { }
    public class FloorTurret : GPhys.Abstracts.GNPC { }
    public class GroundTurret : GPhys.Abstracts.GNPC { }
    public class CombineBall : MonoBehaviour { public void Explode() => Destroy(gameObject); }
    public class ExplosiveObject : MonoBehaviour { public bool hasExploded, WaitForNetworkDetonation; public void Explode() => hasExploded = true; }
    public class Ragdoll : MonoBehaviour { public static bool IsHelperBody(Transform root, Rigidbody rb) => rb.name == "helper"; }
    public static class PhysGun { public static bool IsPlayerCollider(Collider c) => c.name == "You"; }
    public class ToolGun : MonoBehaviour
    {
        public enum ToolGunMode { Spawning, Removing, ClearingAll, Teleporting }
        public ToolGunMode currentMode;
        public static IReadOnlyList<string> ToolNames = new[] { "Spawning", "Removing", "Clearing All", "Teleporting", "Weld Tool", "Rope Tool", "Reroute Sound Tool", "Spawn Microphone", "Balloon", "Thruster", "Grapple", "NPC Possession" };
    }
}

namespace GPhys.Types.Filmmaker { public static class FilmGPhysHost { public static bool InputBlocked; } }
namespace GPhys.Types.PlayerAnims
{
    public static class HEVThirdPerson { public static GConsole.ConVar Enabled = new GConsole.ConVar("tp", "0"); public static Pose? Outside; }
    public static class GModPlayerAnimator { public static GConsole.ConVar Enabled = new GConsole.ConVar("anims", "1"); }
}

namespace GPhys.Types
{
    public static class GConsole
    {
        public static ConVar gphys_debug = new ConVar("gphys_debug", "0");
        public sealed class ConVar
        {
            string value;
            public ConVar(string name, string value, string help = "") => this.value = value;
            public int GetInt() => int.Parse(value);
            public bool GetBool() => GetInt() != 0;
            public void SetInt(int v) => value = v.ToString();
        }
    }
    public class HEVSuit
    {
        public static HEVSuit Instance = new HEVSuit();
        public static bool IsDesktop = true;
        public GConsole.ConVar noclip = new GConsole.ConVar("noclip", "0");
        public GPhys.Abstracts.GPhysHoldable currentHoldable;
        public static implicit operator bool(HEVSuit s) => s != null;
    }
    public static class HudWeaponSelection { public static GConsole.ConVar crosshair = new GConsole.ConVar("c", "1"), gmod_drawhelp = new GConsole.ConVar("d", "1"), hud_fastswitch = new GConsole.ConVar("f", "0"); }
    public static class GTHealth { public static GConsole.ConVar godMode = new GConsole.ConVar("god", "0"); }
    public static class DeathMGR { public static bool alreadyDed; }
    public static class NpcPossession { public static bool Active; }
    public static class GPhysGorTag { public static bool isInVehicle; public static GPhys.Abstracts.GVehicle Vehicle; }
    public static class ModdingLockedMeasures { public static bool isInModdedLobby = true; }
    public static class DesktopMouse { public static int swallows; public static void Swallow() => swallows++; }
    public static class FlameManager
    {
        static readonly HashSet<GameObject> lit = new HashSet<GameObject>();
        public static bool IsEntityBurning(GameObject o) => lit.Contains(o);
        public static void IgniteEntity(GameObject o, bool player) => lit.Add(o);
        public static void ExtinguishEntity(GameObject o) => lit.Remove(o);
    }
    public class HL2FXLibrary { public static HL2FXLibrary Instance = new HL2FXLibrary(); public int sparks; public void Sparks(Vector3 p, int m, int t, Vector3 d) => sparks++; }
    public class NotificationSystem
    {
        public enum NotificationType { Error }
        public static NotificationSystem Instance = new NotificationSystem();
        public void ShowNotification(NotificationType t, string s, float d = 2f) => Debug.Log(s);
    }
}
