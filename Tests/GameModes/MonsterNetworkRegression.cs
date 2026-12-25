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
using System.Linq;
using System.IO;
using System.Net;
using System.Net.Sockets;
using UnityEditor;
using UnityEngine.UI;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Concurrent;
using GPhys;
using GPhys.Abstracts;
using GPhys.PhysNetwork;
using GPhys.Types;
using GPhys.Types.GameModes;
using GPhys.Types.Maps;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using Object = UnityEngine.Object;

internal static class MonsterNetworkRegression
{
    [Serializable] private sealed class EventData { public string[] Fields; }
    private sealed class FixtureFlyer : GNPC { }
    private static readonly BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    internal static void Run(Func<GameModeManager> create, Action<GameModeManager> tick,
        Action<Camera, string, int, int> capture)
    {
        using var link = new LoopbackLink();
        NetworkSystem.Instance.LocalPlayer = NetworkSystem.Instance.AllNetPlayers[0];
        var host = create();
        var rules = host.Modes.Select(item => item.Mode).OfType<BeTheMonster>().Single();
        host.Select(rules);
        host.HostMatch();
        tick(host);
        var lobby = Latest();
        Require(rules.isGameActive && Read(lobby).Phase == BeTheMonster.Phase.Lobby, "Host did not advertise the lobby.");
        var ready = (string[])lobby.Clone();
        ready[2] = "guest";
        ready[5] = "ready";
        ready[6] = "";
        PhysNetworking.Deliver(link.Cross(ready));
        SendState(host);
        var voting = Latest();
        Require(Read(voting).Phase == BeTheMonster.Phase.Voting, "Joining the lobby did not start voting.");
        rules.Vote(1);
        var vote = (string[])ready.Clone();
        vote[5] = "event";
        vote[6] = Pack(JsonUtility.ToJson(new EventData { Fields = new[] { "vote", "1" } }));
        PhysNetworking.Deliver(link.Cross(vote));
        SendState(host);
        var selection = Latest();
        var elected = Read(selection);
        Require(elected.Map == 1 && elected.Phase == BeTheMonster.Phase.ChooseMonster &&
            elected.Members.Any(member => member.Id == elected.Monster), "Host failed to lock the map and elect one participant.");

        host.Leave(true);
        Object.DestroyImmediate(host.gameObject);
        NetworkSystem.Instance.LocalPlayer = NetworkSystem.Instance.AllNetPlayers[1];
        var guest = create();
        var guestMode = guest.Modes.Select(item => item.Mode).OfType<BeTheMonster>().Single();
        guest.Select(guestMode);
        guest.JoinMatch();
        PhysNetworking.Deliver(link.Cross(voting));
        Require(guestMode.CanVote, "The guest never received voting controls.");
        tick(guest);
        CaptureVote(guest, capture);
        PhysNetworking.Deliver(link.Cross(selection));
        tick(guest);
        Require(MapManager.Instance.CurrentMap is MonsterMeatCavesArena, "Guest did not load the elected map.");
        Require(!guestMode.CanVote && guestMode.MonsterId == elected.Monster, "Guests disagreed on the monster.");

        var ground = new GameObject("Ground NPC prefab");
        ground.AddComponent<NavMeshAgent>();
        ground.AddComponent<GNPC>();
        var flyer = new GameObject("Flying NPC prefab");
        flyer.AddComponent<NavMeshAgent>();
        flyer.AddComponent<FixtureFlyer>();
        Require(BeTheMonster.IsMonsterOption(Option(ground)) && !BeTheMonster.IsMonsterOption(Option(flyer)),
            "The monster spawnlist included a flyer or excluded a ground NPC.");
        Object.DestroyImmediate(flyer);
        Object.DestroyImmediate(ground);

        elected.ObjectId = "created_obj_" + Guid.NewGuid().ToString("N");
        elected.Phase = BeTheMonster.Phase.Hunt;
        var hunt = (string[])selection.Clone();
        hunt[6] = "100:1:" + Pack(JsonUtility.ToJson(elected));
        PhysNetworking.Deliver(hunt);
        string survivor = elected.Members.Single(member => member.Id != elected.Monster).Id;
        string monster = elected.Monster;
        string id = elected.ObjectId;
        NetworkSystem.Instance.LocalPlayer = NetworkSystem.Instance.AllNetPlayers.Single(member => member.UserId == survivor);

        var remote = Actor("Monster replica", out var arm);
        PhysNetworking.SetObjectOwnership(remote.gameObject, false).OwnerId = monster;
        PhysNetworking.SpawnedObjectAndIDs[remote.gameObject] = id;
        var remoteRig = new GameObject("Monster player's gorilla").AddComponent<VRRig>();
        remoteRig.Creator = NetworkSystem.Instance.AllNetPlayers.Single(member => member.UserId == monster);
        var visibleRig = GameObject.CreatePrimitive(PrimitiveType.Cube).GetComponent<Renderer>();
        visibleRig.transform.SetParent(remoteRig.transform);
        GlobalPlayerManager.Instance.ActiveRigs.Add(remoteRig);
        var rotation = Quaternion.Euler(22f, 48f, -12f);
        var pose = new PhysNetworking.PossessionPose
        {
            Position = remote.transform.position, Rotation = Quaternion.identity, Health = 100,
            Left = new[] { rotation, Quaternion.identity, Quaternion.identity },
            Right = new[] { Quaternion.Inverse(rotation), Quaternion.identity, Quaternion.identity }
        };
        var posePacket = Packet(monster, id, "pose", Pack(JsonUtility.ToJson(pose)));
        PhysNetworking.DeliverPossession(link.Cross(posePacket));
        var view = remote.GetComponent<RemotePossessionView>();
        Step(view);
        Require(view.Following && Quaternion.Angle(arm.localRotation, rotation) < .01f && visibleRig.forceRenderingOff,
            "The replica ignored arm pose or drew the gorilla through the NPC.");
        var health = GTHealth.Instance = new GameObject("Survivor health").AddComponent<GTHealth>();
        var hit = Packet(monster, id, "hit", survivor + ";12;1;0;1");
        var wrongRoomHit = (string[])hit.Clone();
        wrongRoomHit[1] = "wrong room";
        PhysNetworking.DeliverPossession(link.Cross(wrongRoomHit));
        Require(health.currentHealth == 100, "Another room could apply a hit.");
        PhysNetworking.DeliverPossession(link.Cross(hit));
        PhysNetworking.DeliverPossession(link.Cross(hit));
        Require(health.currentHealth == 88 && health.Pain == GTHealth.DamageType.Slash, "Pain did not arrive exactly once.");
        var shot = ShootLibrary.Instance = new GameObject("Visual bullet receiver").AddComponent<ShootLibrary>();
        PhysNetworking.DeliverPossession(Packet(monster, id, "shot", "0|0;0;0|0;0;1"));
        Require(shot.Shots == 1, "The replica did not replay the monster's shot.");
        Require(PhysNetworking.RouteDamageToPossession(remote, 19f, GTHealth.DamageType.Bullet), "Survivor could not hit the replica.");
        var returnHit = PhysNetworking.Sent.Last(packet => packet[4] == "hit");
        var owner = Actor("Monster owner", out _);
        NetworkSystem.Instance.LocalPlayer = remoteRig.Creator;
        NpcPossession.Active = new() { ControlledActor = owner };
        PhysNetworking.SpawnedObjectAndIDs.Remove(remote.gameObject);
        PhysNetworking.SetObjectOwnership(owner.gameObject, true).OwnerId = monster;
        PhysNetworking.SpawnedObjectAndIDs[owner.gameObject] = id;
        PhysNetworking.DeliverPossession(link.Cross(returnHit));
        PhysNetworking.DeliverPossession(link.Cross(returnHit));
        Require(owner.CurrentHealth == 81, "The owner did not receive exactly one survivor hit.");
        PhysNetworking.SpawnedObjectAndIDs.Remove(owner.gameObject);
        PhysNetworking.SpawnedObjectAndIDs[remote.gameObject] = id;
        NetworkSystem.Instance.LocalPlayer = NetworkSystem.Instance.AllNetPlayers.Single(member => member.UserId == survivor);
        Record(elected, capture, remote, arm, view, pose, monster, survivor, id, health, link);
        PhysNetworking.DeliverPossession(Packet(monster, id, "end", ""));
        Require(!view.Following && !visibleRig.forceRenderingOff, "Possession release left the remote gorilla hidden.");
        NpcPossession.Active = null;
        guest.Leave(true);
        Debug.Log("MONSTER_NETWORK_PASS lobby, vote, map, role, arms, hits both ways, duplicate damage and release.");


        string[] Latest() => PhysNetworking.Sent.Last(packet => packet[0] == "gphysmode" && packet[5] == "state");
        void SendState(GameModeManager manager)
        {
            typeof(GameModeManager).GetField("nextPacket", Private).SetValue(manager, -1f);
            tick(manager);
        }
    }

    private static void Record(BeTheMonster.Round elected, Action<Camera, string, int, int> capture,
        GNPC remote, Transform arm, RemotePossessionView view, PhysNetworking.PossessionPose pose,
        string monsterId, string survivorId, string id, GTHealth health, LoopbackLink link)
    {
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        var previousArena = GameObject.Find("Switchyard");
        if (previousArena) Object.DestroyImmediate(previousArena);
        for (int i = 0; i < 3; i++)
        {
            MonsterArena arena = i == 0 ? new MonsterFacilityArena() : i == 1 ? new MonsterMeatCavesArena() : new MonsterBackroomsArena();
            Prepare(arena, scene);
            VerifyNavigation(arena);
            var overview = new GameObject("Arena preview").AddComponent<Camera>();
            overview.transform.position = new Vector3(0, 39, -31);
            overview.transform.LookAt(Vector3.zero);
            overview.clearFlags = CameraClearFlags.SolidColor;
            overview.backgroundColor = new Color(.16f, .22f, .28f);
            capture(overview, $"monster-arena-{i}.png", 1000, 600);
            Object.DestroyImmediate(arena.MapObjectParent);
            Object.DestroyImmediate(overview.gameObject);
        }
        MonsterArena chosen = elected.Map == 0 ? new MonsterFacilityArena() :
            elected.Map == 1 ? new MonsterMeatCavesArena() : new MonsterBackroomsArena();
        Prepare(chosen, scene);
        remote.transform.position = new Vector3(0, 1f, 4f);
        pose.Position = remote.transform.position;
        var marker = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        marker.transform.SetParent(remote.transform, false);
        marker.GetComponent<Renderer>().sharedMaterial = Colored(new Color(.63f, .22f, .16f));
        var markerArm = GameObject.CreatePrimitive(PrimitiveType.Cube);
        markerArm.transform.SetParent(arm, false);
        markerArm.transform.localPosition = new Vector3(-.35f, .15f, 0);
        markerArm.transform.localScale = new Vector3(.9f, .25f, .25f);
        markerArm.GetComponent<Renderer>().sharedMaterial = marker.GetComponent<Renderer>().sharedMaterial;
        var survivor = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        var healthy = Colored(new Color(.17f, .46f, .77f));
        var hurt = Colored(new Color(.9f, .18f, .13f));
        survivor.GetComponent<Renderer>().sharedMaterial = healthy;
        survivor.transform.position = new Vector3(0f, 1f, -4f);
        var hostCamera = new GameObject("Monster client").AddComponent<Camera>();
        var guestCamera = new GameObject("Survivor client").AddComponent<Camera>();
        hostCamera.transform.position = new Vector3(3, 2.25f, 8);
        guestCamera.transform.position = new Vector3(-3, 2.25f, -8);
        hostCamera.transform.LookAt(survivor.transform);
        guestCamera.transform.LookAt(marker.transform);
        foreach (var camera in new[] { hostCamera, guestCamera })
        {
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.16f, .22f, .28f);
        }
        for (int frame = 0; frame < 30; frame++)
        {
            pose.Left[0] = Quaternion.Euler(0f, 12f, Mathf.Sin(frame * .25f) * 70f);
            PhysNetworking.DeliverPossession(link.Cross(Packet(monsterId, id, "pose", Pack(JsonUtility.ToJson(pose)))));
            Step(view);
            if (frame == 14) PhysNetworking.DeliverPossession(link.Cross(Packet(monsterId, id, "hit", survivorId + ";12;1;0;50")));
            survivor.GetComponent<Renderer>().sharedMaterial = health.currentHealth < 88 && frame < 21 ? hurt : healthy;
            capture(hostCamera, $"monster-host-{frame:000}.png", 640, 360);
            capture(guestCamera, $"monster-guest-{frame:000}.png", 640, 360);
        }
        Require(health.currentHealth == 76, "The recorded client did not receive the pain event.");

        static Material Colored(Color color) => new(Shader.Find("Standard")) { color = color };
    }

    internal static void Prepare(MonsterArena arena, UnityEngine.SceneManagement.Scene scene)
    {
        var previous = SynchronizationContext.Current;
        var pump = new PumpContext();
        SynchronizationContext.SetSynchronizationContext(pump);
        try
        {
            var task = (Task)typeof(MonsterArena).GetMethod("PrepareSceneAsync", Private).Invoke(arena, new object[] { scene, null });
            var deadline = DateTime.UtcNow.AddMinutes(2);
            while (!task.IsCompleted)
            {
                if (DateTime.UtcNow > deadline) throw new TimeoutException("Preparing " + arena.RoomDisplayName + " never finished.");
                pump.RunOne(50);
            }
            task.GetAwaiter().GetResult();
        }
        finally { SynchronizationContext.SetSynchronizationContext(previous); }
    }

    private sealed class PumpContext : SynchronizationContext
    {
        private readonly BlockingCollection<(SendOrPostCallback Callback, object State)> queue = new();
        public override void Post(SendOrPostCallback callback, object state) => queue.Add((callback, state));
        public override void Send(SendOrPostCallback callback, object state) => callback(state);
        internal void RunOne(int timeout)
        {
            if (queue.TryTake(out var item, timeout)) item.Callback(item.State);
        }
    }

    private static void VerifyNavigation(MonsterArena arena)
    {
        var data = (MonsterMapData)typeof(MonsterArena).GetField("data", Private).GetValue(arena);
        var field = typeof(MonsterArena).GetField("navigation", Private);
        var navigation = (NavMeshDataInstance)field.GetValue(arena);
        Require(data != null && navigation.valid, "No baked NavMesh in " + arena.RoomDisplayName);
        var path = new NavMeshPath();
        bool ok = NavMesh.SamplePosition(data.MonsterSpawn, out var monster, 2f, NavMesh.AllAreas) &&
            NavMesh.SamplePosition(data.Survivor(0), out var player, 2f, NavMesh.AllAreas) &&
            NavMesh.CalculatePath(monster.position, player.position, NavMesh.AllAreas, path) &&
            path.status == NavMeshPathStatus.PathComplete;
        navigation.Remove();
        field.SetValue(arena, default(NavMeshDataInstance));
        Require(ok, "Missing NavMesh route in " + arena.RoomDisplayName);
    }

    private static void CaptureVote(GameModeManager manager, Action<Camera, string, int, int> capture)
    {
        const string path = "Assets/BundledAssets/GPhys/";
        var root = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path + "Prefabs/SpawnMenu_P.prefab"));
        var page = new SpawnMenuGameModePage(root.transform, manager.Modes,
            icon => AssetDatabase.LoadAssetAtPath<Texture2D>(path + "Icons/spawn/materials/icon16/" + icon + ".png"),
            entry => manager.Select(entry.Mode), () => manager.Selected, manager.HostMatch, manager.JoinMatch,
            () => manager.Leave(true), () => manager.CanHost, () => manager.CanJoin, () => manager.MenuStatus);
        page.SetVisible(true);
        var body = root.transform.Find("Canvas/BaseUI");
        foreach (Transform panel in body)
            if (panel.name.EndsWith("Page") && panel.gameObject != page.Page) panel.gameObject.SetActive(false);
        foreach (var label in BeTheMonster.MapNames)
            Require(page.Page.GetComponentsInChildren<Button>().Any(button => button.name == label), "Missing vote option " + label);
        var camera = new GameObject("Vote preview").AddComponent<Camera>();
        var canvas = root.GetComponentInChildren<Canvas>();
        canvas.enabled = true;
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        canvas.transform.localScale = Vector3.one;
        Canvas.ForceUpdateCanvases();
        var rect = (RectTransform)page.Page.transform;
        camera.transform.position = rect.TransformPoint(rect.rect.center) + new Vector3(0f, 35f, -1000f);
        camera.orthographic = true;
        camera.orthographicSize = 535f;
        camera.farClipPlane = 2000f;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Color.white;
        capture(camera, "monster-vote.png", 1220, 1070);
        Object.DestroyImmediate(root);
        Object.DestroyImmediate(camera.gameObject);
    }

    internal sealed class LoopbackLink : IDisposable
    {
        private readonly TcpClient sender = new(), receiver;
        private readonly BinaryWriter writer;
        private readonly BinaryReader reader;

        internal LoopbackLink()
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            try
            {
                sender.Connect((IPEndPoint)listener.LocalEndpoint);
                receiver = listener.AcceptTcpClient();
            }
            finally { listener.Stop(); }
            receiver.ReceiveTimeout = 3000;
            writer = new BinaryWriter(sender.GetStream());
            reader = new BinaryReader(receiver.GetStream());
        }

        internal string[] Cross(string[] packet)
        {
            writer.Write(string.Join("[/]", packet));
            writer.Flush();
            return reader.ReadString().Split(new[] { "[/]" }, StringSplitOptions.None);
        }

        public void Dispose()
        {
            writer.Dispose();
            reader.Dispose();
            sender.Dispose();
            receiver.Dispose();
        }
    }

    private static GNPC Actor(string name, out Transform arm)
    {
        var root = new GameObject(name);
        Bone(root.transform, "leftupleg", Vector3.left);
        Bone(root.transform, "rightupleg", Vector3.right);
        arm = MakeArm("left", Vector3.left);
        MakeArm("right", Vector3.right);
        return root.AddComponent<GNPC>();

        Transform MakeArm(string side, Vector3 direction)
        {
            var upper = Bone(root.transform, side + "arm", direction);
            var lower = Bone(upper, side + "forearm", direction * .5f);
            Bone(lower, side + "hand", direction * .5f);
            return upper;
        }
    }

    private static Transform Bone(Transform parent, string name, Vector3 offset)
    {
        var bone = new GameObject(name).transform;
        bone.SetParent(parent, false);
        bone.localPosition = offset;
        return bone;
    }

    private static GPhys.Plugin.GPhysObject Option(GameObject prefab) => new()
    {
        Prefab = prefab, SpawnFunc = (_, _) => prefab, Info = new() { NickName = prefab.name, ObjectType = "Xen" }
    };
    private static void Step(RemotePossessionView view) =>
        typeof(RemotePossessionView).GetMethod("LateUpdate", Private).Invoke(view, null);
    private static string[] Packet(string sender, string id, string command, string payload) =>
        new[] { "gphyspossess", NetworkSystem.Instance.RoomName, sender, id, command, payload };
    private static BeTheMonster.Round Read(string[] state) =>
        JsonUtility.FromJson<BeTheMonster.Round>(Encoding.UTF8.GetString(Convert.FromBase64String(state[6].Split(':')[2])));
    private static string Pack(string value) => Convert.ToBase64String(Encoding.UTF8.GetBytes(value));
    private static void Require(bool ok, string error) { if (!ok) throw new InvalidOperationException(error); }
}
