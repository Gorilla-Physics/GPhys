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
using System.Collections.Generic;
using GPhys.Abstracts;
using GPhys.Types.GameModes;
using UnityEngine;
using UnityEngine.SceneManagement;

public class NetPlayer { public string UserId, NickName; }
public sealed class NetworkSystem
{
    public static NetworkSystem Instance = new();
    public bool InRoom = true;
    public string RoomName = "CTF-FIXTURE";
    public NetPlayer LocalPlayer = new() { UserId = "host" };
    public NetPlayer[] AllNetPlayers = { new() { UserId = "host" }, new() { UserId = "guest" } };
}
public sealed class VRRig : MonoBehaviour { public static VRRig LocalRig; public GameObject headMesh; public bool isLocal; public NetPlayer Creator; }
public sealed class GlobalPlayerManager
{
    public static GlobalPlayerManager Instance = new();
    public static implicit operator bool(GlobalPlayerManager manager) => manager != null;
    public readonly List<VRRig> ActiveRigs = new();
}
public sealed class GorillaTagger : MonoBehaviour { public static GorillaTagger Instance; public VRRig offlineVRRig; }
public static class GorillaGameManager { public static VRRig StaticFindRigForPlayer(NetPlayer member) => null; }
public sealed class GorillaSurfaceOverride : MonoBehaviour { public int overrideIndex; }

namespace GPhys
{
    internal static class Log
    {
        internal static void Info(object message) => Debug.Log($"[GPhys] {message}");
        internal static void Warn(object message) => Debug.LogWarning($"[GPhys] {message}");
        internal static void Error(object message) => Debug.LogError($"[GPhys] {message}");
        internal static void Chatty(object message) => Debug.Log($"[GPhys] {message}");
    }
}
namespace GPhys
{
    public sealed class Plugin
    {
        public static Plugin Instance = new();
        public sealed class GPhysObject
        {
            public sealed class Data { public string NickName, ObjectType; }
            public Data Info;
            public GameObject Prefab;
            public Func<Vector3, Quaternion, GameObject> SpawnFunc;
            public Texture2D Icon;
        }
        public readonly List<GPhysObject> allPrefabs = new();
        public static implicit operator bool(Plugin plugin) => plugin != null;
        public List<GameObject> PhysicPrefabs { get; private set; } = new List<GameObject>();
        public List<GameObject> createdObjects { get; private set; } = new List<GameObject>();
        public GameObject PitdronePrefab;
        public AssetBundle MonsterBundle { get; private set; } = null;
        public T LoadAsset<T>(string name) where T : UnityEngine.Object => null;
        public GameObject SpawnPhysicObject(GameObject prefab, Vector3 position, Quaternion rotation)
        {
            var obj = UnityEngine.Object.Instantiate(prefab, position, rotation);
            createdObjects.Add(obj);
            return obj;
        }
        public GPhys.Abstracts.GNPC SpawnPitdrone(Vector3 position, Quaternion rotation) =>
            PitdronePrefab ? UnityEngine.Object.Instantiate(PitdronePrefab, position, rotation).GetComponent<GPhys.Abstracts.GNPC>() : null;
    }
}
namespace GPhys.Types.Monster
{
    internal sealed class ChainsawMonster : MonoBehaviour
    {
        internal bool Leaving { get; private set; }
        internal static ChainsawMonster BeginRound(VRRig rig) => rig ? rig.gameObject.AddComponent<ChainsawMonster>() : null;
        internal void Leave() => Leaving = true;
    }
}

namespace GorillaNetworking
{
    public sealed class GorillaComputer : MonoBehaviour
    {
        public static GorillaComputer instance;
        public readonly ModeSetting currentGameMode = new();
        public sealed class ModeSetting { public string Value = "CASUAL"; }
    }
}
namespace GorillaLocomotion
{
    public sealed class GTPlayer : MonoBehaviour { public static GTPlayer Instance; public Collider bodyCollider; }
}
namespace Photon.Pun
{
    public static class PhotonNetwork
    {
        public static bool InRoom = true;
        public static readonly Room CurrentRoom = new();
        public sealed class Room { public Dictionary<string, object> CustomProperties = new() { ["gameMode"] = "MODDED_CASUAL" }; }
    }
}
namespace GPhys.Types
{
    public sealed class GTHealth : MonoBehaviour
    {
        public enum DamageType { Normal, Slash, Bullet }
        public static GTHealth Instance;
        public float currentHealth = 100, maxHealth = 100;
        public float maxShield = 100f;
        public float currentShield = 100f;
        internal DamageType Pain;
        public void SetHealth(float value) => currentHealth = value;
        public void Damage(float amount, DamageType type, string attacker) { currentHealth -= amount; Pain = type; }
    }
    public enum BulletType { AR2 }
    public sealed class ShootLibrary : MonoBehaviour
    {
        public static ShootLibrary Instance;
        internal int Shots;
        internal void ReplayPossessionShot(BulletType type, Vector3 origin, Vector3 direction, Transform shooter, float damageMultiplier = 1f) => Shots++;
    }
    internal sealed class NpcPossession
    {
        internal enum Movement { Ground, Fly }
        internal static NpcPossession Active;
        internal GNPC ControlledActor;
        internal static bool Controls(GNPC npc) => npc && Active?.ControlledActor == npc;
        internal static Movement GetMovement(Type type) => type?.Name == "FixtureFlyer" ? Movement.Fly : Movement.Ground;
        internal void Release() { if (Active == this) Active = null; }
    }
    public class VRGUI : MonoBehaviour
    {
        public static VRGUI Instance;
        internal float Shield;
        public void UpdateShield(float shield) => Shield = shield;
    }
    public partial class PathFinder
    {
        internal static UnityEngine.AI.NavMeshDataInstance RegisterMapNavigation(UnityEngine.AI.NavMeshData data) =>
            UnityEngine.AI.NavMesh.AddNavMeshData(data);
    }
    internal sealed class UberShaderReplacement : MonoBehaviour
    {
        internal static Shader LoadRigShader() => null;
        internal static Material CreateRigMaterial(Material original, Shader shader) => original;
    }
    public static class DecalSystem
    {
        internal static GameObject ProjectMapBlood(Vector3 point, Vector3 normal, float size, float roll, int variant, Color32 tint) => null;
    }
    internal static class ModdingLockedMeasures { public static bool isInModdedLobby = true; }
    internal sealed class SpawnMenuMapPage
    {
        internal static void SetTabIcon(UnityEngine.UI.Button button, Texture2D texture) =>
            button.GetComponentInChildren<UnityEngine.UI.RawImage>(true).texture = texture;
    }
}
namespace GPhys.Types.Maps.Source
{
    internal sealed class SourceHdr : MonoBehaviour
    {
        internal static Shader LoadSurfaceShader() => Shader.Find("Standard");
    }
}
namespace GPhys.Types.Networking
{
    public sealed class GhostPlayers
    {
        internal sealed class Ghost { public NetPlayer Player; }
        internal static int Count => 0;
        internal static NetPlayer FindPlayer(string userId) => null;
        internal static Ghost FindGhost(string userId) => null;
        internal static bool TryDamageLocal(string userId, float damage, string source) => false;
        internal static void ReceiveHostModePacket(string[] packet) { }
        internal static Vector3? HeadPosition(string userId) => null;
    }
    internal sealed class GhostMonsterDriver : MonoBehaviour { }
    internal static class GhostRounds
    {
        internal static string PrepareHostedMonster(GhostPlayers.Ghost ghost, string session, BeTheMonster.Round round, float now) => null;
    }
    internal sealed class GhostMotion : MonoBehaviour
    {
        internal static UnityEngine.AI.NavMeshQueryFilter GroundNavigation => new() { agentTypeID = 0, areaMask = UnityEngine.AI.NavMesh.AllAreas };
        internal static bool TryRandomNavPoint(UnityEngine.AI.NavMeshTriangulation mesh, out UnityEngine.AI.NavMeshHit hit)
        {
            hit = default;
            if (mesh.indices == null || mesh.indices.Length < 3) return false;
            for (int attempt = 0; attempt < 8; attempt++)
            {
                int t = UnityEngine.Random.Range(0, mesh.indices.Length / 3) * 3;
                var a = mesh.vertices[mesh.indices[t]];
                var b = mesh.vertices[mesh.indices[t + 1]];
                var c = mesh.vertices[mesh.indices[t + 2]];
                float u = UnityEngine.Random.value, v = UnityEngine.Random.value;
                if (u + v > 1f) { u = 1f - u; v = 1f - v; }
                if (UnityEngine.AI.NavMesh.SamplePosition(a + (b - a) * u + (c - a) * v, out hit, 1f, GroundNavigation)) return true;
            }
            return false;
        }
    }
}
namespace UnityEngine.Rendering.Universal
{
    public enum AntialiasingMode { None, FastApproximateAntialiasing, SubpixelMorphologicalAntiAliasing, TemporalAntiAliasing }
    public enum CameraOverrideOption { Off, On, UsePipelineSettings }
    public sealed class UniversalAdditionalCameraData : MonoBehaviour
    {
        public bool renderShadows = true, renderPostProcessing, allowXRRendering = true;
        public AntialiasingMode antialiasing;
        public CameraOverrideOption requiresColorOption = CameraOverrideOption.UsePipelineSettings,
            requiresDepthOption = CameraOverrideOption.UsePipelineSettings;
    }
}
namespace GPhys.Types.Patches
{
    internal static class TeleportPatch
    {
        internal static Vector3 LastDestination;
        internal static void TeleportGTPlayer(Vector3 position, bool preserveRotation) => LastDestination = position;
    }
}
namespace GPhys.Abstracts
{
    public class GNPC : MonoBehaviour
    {
        public float CurrentHealth { get; private set; } = 100;
        public float maxHealth = 100;
        internal bool IsCombine = false, isMachineryOrPowerful = false;
        public bool isBeingMindControlled => GPhys.Types.NpcPossession.Controls(this) || ExternalDriver;
        internal UnityEngine.Object ExternalDriver;
        internal virtual void ReplayPossessionHornet(Vector3 origin, Vector3 direction) { }
        internal void Gib() => CurrentHealth = 0;
        internal void ApplyNetworkDamage(float amount, GPhys.Types.GTHealth.DamageType kind, string source, string context = null) => CurrentHealth -= amount;
        public bool IsDead => CurrentHealth <= 0;
        public void SetHealth(float value) => CurrentHealth = value;
        public void TakeDamage(float amount, GPhys.Types.GTHealth.DamageType kind, string source) => CurrentHealth -= amount;
        public bool TryPossess()
        {
            GPhys.Types.NpcPossession.Active = new() { ControlledActor = this };
            return true;
        }
    }
    public abstract class GMap
    {
        public GameObject MapObjectParent;
        public abstract string RoomSceneName { get; }
        public abstract string RoomSceneNameTrimmed { get; }
        public virtual string RoomDisplayName => "";
        internal virtual bool HasOwnNavigation => false;
        protected virtual bool CanSuspendRoom => true;
        protected virtual Vector3 GetSpawnPosition(Scene scene) => Vector3.zero;
        protected virtual System.Threading.Tasks.Task<Scene> LoadSceneAsync() => null;
        protected virtual System.Threading.Tasks.Task PrepareSceneAsync(Scene scene, Action<string> status) => null;
        protected abstract void OnRoomLoad();
        protected abstract void OnRoomUnload();
    }
}
namespace GPhys.Types.Maps
{
    public sealed class MapItem { public Type MapType; }
    public sealed class MapManager
    {
        public static readonly MapManager Instance = new();
        public static readonly MapItem[] Maps = { new() { MapType = typeof(CaptureTheFlagArena) },
        new() { MapType = typeof(MonsterFacilityArena) }, new() { MapType = typeof(MonsterMeatCavesArena) },
        new() { MapType = typeof(MonsterBackroomsArena) } };
        public bool CanChangeMap => true;
        public GMap CurrentMap;
        public static bool TryOpenMap(MapItem item)
        {
            if (item == null) return false;
            Instance.CurrentMap = (GMap)Activator.CreateInstance(item.MapType);
            return true;
        }
        public static void ExitMap() => Instance.CurrentMap = null;
        internal bool ShowOriginalMapWhileMonsterArenaRuns() => false;
    }
}
namespace GPhys.Types.GameModes
{
    internal sealed class CascadeArena : GMap
    {
        public override string RoomSceneName => "cascade";
        public override string RoomSceneNameTrimmed => "cascade";
        protected override void OnRoomLoad() { }
        protected override void OnRoomUnload() { }
    }
    internal sealed class Cascade : CGPhysGameMode { public Cascade() : base("Cascade") { } }
}
namespace GPhys.PhysNetwork
{
    public partial class PhysNetworking
    {
        private sealed class FixtureRelay
        {
            public static implicit operator bool(FixtureRelay relay) => relay != null;
            internal bool TrySendSnapshot(string packet)
            {
                Sent.Add(packet.Split("[/]"));
                return true;
            }
        }
        private static readonly FixtureRelay server = new();
        private static string FormatWeaponPacket(string command, params string[] fields) => command + "[/]" + string.Join("[/]", fields);
        private static string weaponRoom => NetworkSystem.Instance.RoomName;
        internal static readonly List<string[]> Sent = new();
        private static void SendCreateSync(GameObject obj, NetworkedObject owner, string id, string target) { }
        internal static void ObjectDestroyed(NetworkedObject owner) { }
        private static void SendWeaponPacket(string action, params string[] fields)
        {
            var packet = new List<string> { action };
            packet.AddRange(fields);
            Sent.Add(packet.ToArray());
        }
        private static NetPlayer FindRoomPlayer(string id) => Array.Find(NetworkSystem.Instance.AllNetPlayers, player => player.UserId == id);
        internal static readonly Dictionary<GameObject, string> SpawnedObjectAndIDs = new();
        internal static NetworkedObject SetObjectOwnership(GameObject obj, bool local)
        {
            var owner = obj.GetComponent<NetworkedObject>() ?? obj.AddComponent<NetworkedObject>();
            owner.isMine = local;
            return owner;
        }
        internal static string EnsureSpawnId(GameObject obj) => SpawnedObjectAndIDs[obj] = "created_obj_" + Guid.NewGuid().ToString("N");
        internal static string LocalNetworkId => NetworkSystem.Instance?.LocalPlayer?.UserId;
        internal static bool MapPropTransportReady => server && weaponRoom != null && !string.IsNullOrEmpty(LocalNetworkId);
        internal static void SendMapProps(string map, string payload, bool snapshot)
        {
            if (!MapPropTransportReady || string.IsNullOrEmpty(payload)) return;
            Sent.Add(new[] { "mapprops", weaponRoom, LocalNetworkId, map, payload });
        }
        private static int replicaSpawnDepth;
        internal static GameObject SpawnReplica(Func<GameObject> spawn)
        {
            replicaSpawnDepth++;
            try { return spawn(); }
            finally { replicaSpawnDepth--; }
        }
        internal static void SendNetwEvent(string type, params string[] fields) => SendWeaponPacket(type, fields);
        internal static void DeliverPossession(string[] packet)
        {
            if (!ReceivePossessionPacket(packet)) throw new InvalidOperationException("Possession packet was not routed.");
            UpdatePossessionNetworking();
        }
        internal static void Deliver(string[] packet)
        {
            if (!ReceiveGameModePacket(packet)) throw new InvalidOperationException("Mode packet was not routed.");
            UpdateGameModeNetworking();
        }
    }
}
