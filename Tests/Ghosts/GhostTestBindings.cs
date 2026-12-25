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
using UnityEngine.AI;
using UnityEngine.SceneManagement;

public sealed class VRMap { public Transform rigTarget; }
public sealed class VRRig : MonoBehaviour
{
    public static VRRig LocalRig;
    public VRMap head, leftHand, rightHand;
    public GameObject headMesh;
    public NetPlayer Creator;
    public bool isLocal;
}
public sealed class GlobalPlayerManager
{
    public static readonly GlobalPlayerManager Instance = new();
    public readonly List<VRRig> ActiveRigs = new();
}
public sealed class GorillaTagger : MonoBehaviour { public static GorillaTagger Instance; public Collider headCollider; }
public sealed class NetPlayer { public string UserId, NickName; public int ActorNumber; }
public sealed class NetworkSystem
{
    public static readonly NetworkSystem Instance = new();
    public bool InRoom = true;
    public NetPlayer LocalPlayer = new() { UserId = "host" };
    public NetPlayer[] AllNetPlayers = Array.Empty<NetPlayer>();
    public string RoomName = "fixture";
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
namespace Photon.Pun
{
    public static class PhotonNetwork
    {
        public static bool InRoom = true;
        public static readonly Room CurrentRoom = new();
        public sealed class Room { public readonly Dictionary<string, object> CustomProperties = new(); }
    }
}
public static class GorillaGameManager { public static VRRig StaticFindRigForPlayer(NetPlayer player) => null; }
public sealed class GorillaSurfaceOverride : MonoBehaviour { public int overrideIndex; }

namespace GorillaLocomotion
{
    public sealed class GTPlayer : MonoBehaviour { public static GTPlayer Instance; public Collider bodyCollider; }
}
namespace GPhys
{
    internal static class Log
    {
        internal static void Info(object message) => Debug.Log($"[GPhys] {message}");
        internal static void Warn(object message) => Debug.LogWarning($"[GPhys] {message}");
        internal static void Error(object message) => Debug.LogError($"[GPhys] {message}");
        internal static void Chatty(object message) => Debug.Log($"[GPhys] {message}");
    }
    public sealed class Plugin : MonoBehaviour
    {
        public static Plugin Instance;
        public GameObject PitdronePrefab;
        public readonly List<GPhysObject> allPrefabs = new();
        public static readonly List<GNPC> SpawnedGNPCs_GNPCType = new();
        internal int PitdronesSpawned;
        public GNPC SpawnPitdrone(Vector3 position, Quaternion rotation)
        {
            PitdronesSpawned++;
            return Instantiate(PitdronePrefab, position, rotation).AddComponent<GNPC>();
        }
        public sealed class GPhysObject
        {
            public sealed class Data { public string ObjectType, NickName; }
            public GameObject Prefab;
            public Data Info;
            public Func<Vector3, Quaternion, GameObject> SpawnFunc;
        }
    }
}
namespace GPhys.Abstracts
{
    public sealed class GNPC : MonoBehaviour
    {
        public static Transform GlobalGorillaTransform;
        public float CurrentHealth = 100;
        public float maxHealth = 100;
        internal bool IsCombine = false, isMachineryOrPowerful = false;
        internal bool IsNetworkReplica => TryGetComponent<GPhys.PhysNetwork.NetworkedObject>(out var state) && !state.isMine;
        internal void Gib() => CurrentHealth = 0;
        internal void ApplyNetworkDamage(float amount, GPhys.Types.GTHealth.DamageType kind, string source, string context = null) => CurrentHealth -= amount;
        public bool IsDead => CurrentHealth <= 0;
        internal UnityEngine.Object ExternalDriver;
        internal void OnPossessed() { }
        internal void OnPossessionEnded() { }
        internal bool isBeingMindControlled => GPhys.Types.NpcPossession.Controls(this) || ExternalDriver;
        internal int ReplayedHornets;
        public Vector3 WorldSpaceCenter() => transform.position + Vector3.up * .8f;
        internal void ReplayPossessionHornet(Vector3 origin, Vector3 direction) => ReplayedHornets++;
        public bool TryPossess()
        {
            GPhys.Types.NpcPossession.Active = new GPhys.Types.NpcPossession { ControlledActor = this };
            return true;
        }
        public void TakeDamage(float amount, GPhys.Types.GTHealth.DamageType kind, string owner) => CurrentHealth -= amount;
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
namespace GPhys.Types
{
    internal static class ModdingLockedMeasures { internal static bool isInModdedLobby = true; }
    public sealed class GTHealth : MonoBehaviour
    {
        public enum DamageType { Normal, Bullet, Slash }
        public static GTHealth Instance;
        public float currentHealth, maxHealth;
        public float currentShield, maxShield;
        public void SetHealth(float health) => currentHealth = health;
        public void Damage(float amount, DamageType type, string source) => currentHealth -= amount;
    }
    public sealed class VRGUI : MonoBehaviour
    {
        public static VRGUI Instance;
        public void UpdateShield(float amount) { }
    }
    internal static class DeathMGR
    {
        internal static Vector3? GetNormalSpawnPosition() => GPhys.Types.Maps.MapManager.Instance.OriginalLobbySpawn;
    }
    internal sealed class NpcPossession
    {
        internal static NpcPossession Active;
        internal GNPC ControlledActor;
        internal enum Movement { Ground }
        internal static Movement GetMovement(Type type) => Movement.Ground;
        internal static bool Controls(GNPC npc) => npc && Active?.ControlledActor == npc;
        internal void Release() => Active = null;
    }
    internal sealed class NpcPossessionRig
    {
        internal sealed class Arm { internal Quaternion[] CapturePose() => null; }
        internal Arm Left, Right;
    }
    internal enum BulletType { AR2 }
    internal sealed class ShootLibrary
    {
        internal static ShootLibrary Instance;
        internal int Shots;
        internal float LastMultiplier;
        internal void ReplayPossessionShot(BulletType type, Vector3 origin, Vector3 direction, Transform actor, float multiplier)
        {
            Shots++;
            LastMultiplier = multiplier;
        }
    }
    internal sealed class RemotePossessionView : MonoBehaviour
    {
        internal string Owner, ObjectId;
        internal bool Following;
        internal void StopFollowing() => Following = false;
        internal void Accept(GPhys.PhysNetwork.PhysNetworking.PossessionPose pose) => Following = true;
        internal void Bind(GNPC actor, string id, string owner) { ObjectId = id; Owner = owner; }
    }
    public partial class PathFinder
    {
        private static Vector3[] MeshVerts;
        private static int[] MeshIndecies;
        private static NavMeshDataInstance activeInstance;
        private static FixtureNavSurface surface;
        private static int _nodeGridCount;
        internal static List<PathNode> Nodes = new();
        internal sealed class PathNode { }
        private static void GenerateNodesFromMesh()
        {
            for (int i = 0; i < MeshIndecies.Length; i += 3) Nodes.Add(new PathNode());
        }
        private static void GenerateAirNodes() { }
        private sealed class FixtureNavSurface : MonoBehaviour
        {
            internal NavMeshData navMeshData;
            internal void RemoveData() { }
            internal void AddData() { }
        }
    }
}
namespace GPhys.Types.Maps
{
    public sealed class MapItem { public Type MapType; }
    public sealed class MapManager
    {
        public static readonly MapManager Instance = new();
        public GMap CurrentMap;
        public bool CanChangeMap = true;
        internal Vector3? OriginalLobbySpawn = new Vector3(-68.59f, 12.09f, -83.96f);
        internal int ShowsOriginal, Exits;
        public static MapItem[] Maps = Array.Empty<MapItem>();
        public static bool TryOpenMap(MapItem map) => false;
        public static void ExitMap() { Instance.Exits++; Instance.CurrentMap = null; }
        internal bool ShowOriginalMapWhileMonsterArenaRuns()
        {
            ShowsOriginal++;
            GPhys.Types.Patches.TeleportPatch.TeleportGTPlayer(OriginalLobbySpawn.Value, true);
            return true;
        }
    }
}
namespace GPhys.Types.Patches
{
    internal static class TeleportPatch
    {
        internal static Vector3 LastDestination;
        internal static void TeleportGTPlayer(Vector3 position, bool preserve) => LastDestination = position;
    }
}
namespace GPhys.Types.Maps.GoldSrc
{
    internal static class GameBindings
    {
        internal static bool IsPlayer(GameObject obj) =>
            GorillaLocomotion.GTPlayer.Instance && obj.transform.IsChildOf(GorillaLocomotion.GTPlayer.Instance.transform);
    }
}
namespace GPhys.Types.Objects
{
    internal static class AGrunt
    {
        internal static Transform HitTarget(Collider hit) => hit.GetComponentInParent<VRRig>()?.headMesh?.transform;
    }
}
namespace GPhys.Types.GameModes
{
    internal sealed class Cascade : CGPhysGameMode { public Cascade() : base("CASCADE") { } }
    internal sealed class CascadeArena : GMap
    {
        public override string RoomSceneName => "cascade";
        public override string RoomSceneNameTrimmed => RoomSceneName;
        protected override void OnRoomLoad() { }
        protected override void OnRoomUnload() { }
    }
    public class MonsterArena : GMap
    {
        public override string RoomSceneName => "fixture";
        public override string RoomSceneNameTrimmed => "fixture";
        internal static Vector3 MonsterSpawn = Vector3.zero;
        internal static Vector3 SurvivorSpawn(int index) => Vector3.right * index;
        protected override void OnRoomLoad() { }
        protected override void OnRoomUnload() { }
    }
    public sealed class MonsterFacilityArena : MonsterArena { }
    public sealed class MonsterMeatCavesArena : MonsterArena { }
    public sealed class MonsterBackroomsArena : MonsterArena { }
}
namespace GPhys.PhysNetwork
{
    internal sealed class NetworkedObject : MonoBehaviour
    {
        internal bool MonsterMatchObject, isMine, LegacyPublished;
        internal string OwnerId, SpawnPrefab;
    }
    public partial class PhysNetworking
    {
        private sealed class FixtureRelay
        {
            public static implicit operator bool(FixtureRelay relay) => relay != null;
            internal bool TrySendSnapshot(string packet) => true;
        }
        private static readonly FixtureRelay server = new();
        private static string FormatWeaponPacket(string command, params string[] fields) => command + "[/]" + string.Join("[/]", fields);
        private static string weaponRoom => NetworkSystem.Instance.RoomName;
        internal static bool GameModeTransportReady => true;
        internal static void SendGameModePacket(string room, string sender, string mode, string session, string action, string data) { }
        internal static Dictionary<GameObject, string> SpawnedObjectAndIDs = new();
        private static NetPlayer FindRoomPlayer(string id) =>
            Array.Find(NetworkSystem.Instance.AllNetPlayers, player => player.UserId == id) ?? GPhys.Types.Networking.GhostPlayers.FindPlayer(id);
        private static void SendWeaponPacket(string type, params string[] data) { }
        private static void SendCreateSync(GameObject obj, NetworkedObject owner, string id, string target) { }
        internal static void SendNetwEvent(string type, params string[] data)
        {
            if (type == "harmplayer") GPhys.Types.Networking.GhostPlayers.TryDamageLocal(data[0],
                float.Parse(data[1], System.Globalization.CultureInfo.InvariantCulture), data[2]);
        }
        internal static NetworkedObject SetObjectOwnership(GameObject obj, bool mine)
        {
            var ownership = obj.GetComponent<NetworkedObject>() ?? obj.AddComponent<NetworkedObject>();
            ownership.isMine = mine;
            return ownership;
        }
        internal static string EnsureSpawnId(GameObject obj)
        {
            if (!SpawnedObjectAndIDs.TryGetValue(obj, out var id))
                SpawnedObjectAndIDs[obj] = id = "created_obj_" + Guid.NewGuid().ToString("N");
            return id;
        }
    }
}
namespace GPhys.Types.Monster
{
    internal sealed class ChainsawMonster : MonoBehaviour
    {
        internal static ChainsawMonster Local;
        internal bool Leaving { get; private set; }

        internal static ChainsawMonster BeginRound(VRRig rig) => rig ? Local = rig.gameObject.AddComponent<ChainsawMonster>() : null;

        internal void Leave()
        {
            Leaving = true;
            if (Local == this) Local = null;
        }
    }
}

namespace GPhys.Types.Networking
{
    internal sealed class GhostMonsterDriver : MonoBehaviour { }
    internal sealed class GhostPlayers
    {
        internal static readonly GhostPlayers Instance = new();
        internal static readonly List<Ghost> All = new();
        internal static int Count => All.Count;
        public static implicit operator bool(GhostPlayers players) => players != null;
        internal sealed class Ghost
        {
            internal VRRig Rig;
            internal GhostMotion Motion;
            internal bool Dead;
            internal float Health = 100f;
            internal NetPlayer Player = new() { UserId = "ghost", NickName = "GHOST 1" };
            internal GhostMatch Match = new();
            internal FixtureSocket Socket = new();
        }
        internal sealed class FixtureSocket
        {
            internal readonly List<string> Packets = new();
            internal void Send(string data) => Packets.Add(data);
        }
        internal static Vector3? HeadPosition(string id) => null;
        internal static Ghost FindGhost(string id) => All.Find(ghost => ghost.Player.UserId == id);
        internal static NetPlayer FindPlayer(string id) => FindGhost(id)?.Player;
        internal static bool TryDamageLocal(string id, float amount, string source)
        {
            var ghost = All.Find(candidate => candidate.Player.UserId == id);
            if (ghost == null) return false;
            if (!ghost.Match.WaitingInLobby) ghost.Health -= amount;
            return true;
        }
        internal static void ReceiveHostModePacket(string[] packet)
        {
            foreach (var ghost in All) GhostRounds.Receive(ghost, packet);
        }
        internal void RespawnNow(Ghost ghost)
        {
            ghost.Match.HeldDown = ghost.Dead = false;
            ghost.Rig.gameObject.SetActive(true);
            var spawn = GhostRounds.SpawnPoint(ghost);
            ghost.Motion.PlaceAt(spawn ?? Vector3.zero, 0f);
        }
        internal void SendToLobby(Ghost ghost, Vector3 spawn)
        {
            ghost.Match.WaitingInLobby = true;
            ghost.Rig.gameObject.SetActive(true);
            ghost.Motion.PlaceAt(spawn, 0f, navigate: false);
        }
    }
}
