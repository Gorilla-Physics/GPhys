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
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using GorillaLocomotion;
using GPhys.PhysNetwork;
using GPhys.Types;
using GPhys.Types.Networking;
using GPhys.Types.Objects;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

internal sealed class NetPlayer { public string UserId; }

public sealed class VRRig : MonoBehaviour
{
    public Transform rightHandTransform, leftHandTransform;
    internal Transform bodyTransform;
    internal MeshRenderer headMesh;
    internal float scaleFactor = 1f;
    public bool isLocal;
    internal NetPlayer OwningNetPlayer;
    internal NetPlayer Creator;
    public string playerNameVisible;
}

internal sealed class GorillaTagger : MonoBehaviour
{
    internal static GorillaTagger Instance;
    public VRRig offlineVRRig;
}

internal sealed class NetworkSystem
{
    internal static readonly NetworkSystem Instance = new();
    internal event Action OnJoinedRoomEvent;
    internal string RoomName = "room-a";
    internal bool InRoom => RoomName != null;
    internal readonly NetPlayer LocalPlayer = new() { UserId = "local" };
    internal readonly NetPlayer Remote = new() { UserId = "remote" };
    internal bool RemotePresent = true;
    internal NetPlayer[] AllNetPlayers => RemotePresent ? new[] { LocalPlayer, Remote } : new[] { LocalPlayer };
    internal void Joined() => OnJoinedRoomEvent?.Invoke();
}

internal sealed class GorillaGameManager
{
    internal static readonly GorillaGameManager instance = new();
    internal VRRig Rig;

    internal static VRRig StaticFindRigForPlayer(NetPlayer player) => instance.Rig != null &&
        instance.Rig.Creator == player ? instance.Rig : null;
}

namespace GPhys
{
    internal sealed class Plugin
    {
        internal static readonly Plugin Instance = new();
        private static GameObject Spawn<T>(Transform parent) where T : Component
        {
            var weapon = new GameObject(typeof(T).Name, typeof(T), typeof(GPhysHoldable));
            var grip = new GameObject("Grip").transform;
            grip.SetParent(weapon.transform, false);
            weapon.GetComponent<GPhysHoldable>().Setup(new[] { new GPhysHoldable.HoldPoint { point = grip } }, parent);
            return weapon;
        }
        internal GPhysHoldable SpawnToolGun(Transform parent) => Spawn<GPhys.Abstracts.GWeapon>(parent).GetComponent<GPhysHoldable>();
        internal GameObject SpawnPistol(Transform parent) => Spawn<GPhys.Abstracts.GWeapon>(parent);
        internal GameObject SpawnAR2(Transform parent) => Spawn<AR2>(parent);
        internal GameObject SpawnGravGun(Transform parent) => Spawn<GravGun>(parent);
        internal GameObject SpawnPhysGun(Transform parent) => Spawn<GPhys.Abstracts.GWeapon>(parent);
        internal static bool OldBundle;
        internal GameObject SpawnTauCannon(Transform parent) => OldBundle ? null : Spawn<TauCannon>(parent);
        internal GameObject SpawnRocketLauncher(Transform parent) => Spawn<RocketLauncher>(parent);
        internal GameObject SpawnSMG(Transform parent) => Spawn<SMG>(parent);
        internal GameObject SpawnDisplacerCannon(Transform parent) => Spawn<DisplacerCannon>(parent);
        internal GameObject SpawnStasisCannon(Transform parent) => Spawn<GPhys.Abstracts.GWeapon>(parent);
        internal GameObject SpawnBugbait(Transform parent) => Spawn<GPhys.Abstracts.GWeapon>(parent);
        internal GameObject SpawnShotgun(Transform parent) => Spawn<HLVRWeaponBase>(parent);
        internal GameObject SpawnRevolver(Transform parent) => Spawn<HLVRWeaponBase>(parent);
        internal GameObject SpawnSniperRifle(Transform parent) => Spawn<HLVRWeaponBase>(parent);
        internal GameObject SpawnPortalGun(Transform parent) => Spawn<PortalGun>(parent);
        internal GameObject SpawnCrossbow(Transform parent) => OldBundle ? throw new ArgumentException("The Object you want to instantiate is null.") : Spawn<HLVRWeaponBase>(parent);
        internal GameObject SpawnCrowbarEquipped(Transform parent) => Spawn<Crowbar>(parent);
        internal GameObject SpawnFists(Transform parent) => Spawn<Fists>(parent);
    }
}

namespace GorillaLocomotion
{
    internal sealed class GTPlayer : MonoBehaviour
    {
        internal static GTPlayer Instance;
        internal Rigidbody playerRigidBody;
        internal CapsuleCollider bodyCollider;
        internal bool disableMovement;
    }
}

namespace GPhys.Types
{
    internal static class GPhysGorTag { internal static bool isInVehicle; }
    internal static class ModdingLockedMeasures { internal static bool isInModdedLobby = true; }

    internal enum BulletType { Pistol, AR2, Tau }

    internal sealed class HEVSuit
    {
        internal static readonly HEVSuit Instance = new();
        internal GPhysHoldable[] allHoldables;
    }

    internal sealed class ShootLibrary
    {
        internal static readonly ShootLibrary Instance = new();
        internal readonly List<(BulletType Bullet, Vector3 Origin, Vector3 Direction, Transform Shooter, float Multiplier)> Shots = new();
        internal object GetBulletConfig(BulletType bullet) => this;
        internal void ReplayNetworkShot(BulletType bullet, Vector3 origin, Vector3 direction, Transform shooter, float multiplier) =>
            Shots.Add((bullet, origin, direction, shooter, multiplier));
    }
}

namespace GPhys.Abstracts
{
    public class GWeapon : MonoBehaviour
    {
        public int Effects, Reloads;
        internal void PlayNetworkShotEffects() => Effects++;
        internal void StartReload() => Reloads++;
    }
}

namespace GPhys.Types.Networking
{
    internal static class GhostPlayers
    {
        internal static NetPlayer FindPlayer(string id) => null;
    }
}

namespace GPhys.Types.Objects
{
    internal sealed class AR2 : GPhys.Abstracts.GWeapon
    {
        internal void PlayAltChargeEffects() { }
        internal void ReplayAltFire(string payload) { }
    }
    internal sealed class SMG : GPhys.Abstracts.GWeapon
    {
        internal int Launches, Detonations;
        internal Vector3 LaunchOrigin, LaunchVelocity, Impact;
        internal void ReplayLaunch(string sender, PhysNetworking.ExplosiveLaunch launch)
        {
            Launches++;
            LaunchOrigin = launch.Origin;
            LaunchVelocity = launch.Velocity;
            var grenade = new GameObject("Fixture grenade");
            PhysNetworking.TrackExplosiveReplica(sender, launch, grenade, point =>
            {
                Detonations++;
                Impact = point;
                Destroy(grenade);
            });
        }
    }
    internal sealed class HLVRWeaponBase : GPhys.Abstracts.GWeapon
    {
        internal readonly List<string> Steps = new();
        internal void ReplayReloadStep(string step) => Steps.Add(step);
    }
    internal sealed class Crowbar : MonoBehaviour
    {
        internal int Swings;
        internal string Ric;
        internal void ReplaySwing() => Swings++;
        internal void ReplayRic(string payload) => Ric = payload;
    }
    internal sealed class Fists : MonoBehaviour
    {
        internal int Swings, Hits;
        internal void ReplaySwing() => Swings++;
        internal void ReplayHit() => Hits++;
    }
    internal sealed class RocketLauncher : MonoBehaviour
    {
        internal float launchCooldownTime = 1f;
        internal void ReplayLaunch(string sender, PhysNetworking.ExplosiveLaunch launch) { }
    }
    internal sealed class TauCannon : MonoBehaviour
    {
        internal void StartCharging() { }
        internal void StopCharging() { }
        internal void PlayNetworkShotEffects() { }
        internal void PlayNetworkOvercharge() { }
    }
    internal sealed class DisplacerCannon : MonoBehaviour
    {
        internal void PlayChargeEffects() { }
        internal void ReplayLaunch(string sender, PhysNetworking.ExplosiveLaunch launch) { }
    }
    internal sealed class GravGun : MonoBehaviour
    {
        internal void OpenClaws() { }
        internal void CloseClaws() { }
        internal readonly List<string> Beams = new();
        internal void ReplayHold(bool holding) => Beams.Add(holding ? "hold" : "drop");
        internal void ReplayLaunch(string payload) => Beams.Add("launch " + payload);
    }
    internal sealed class PhysGun : MonoBehaviour
    {
        internal Transform gunPoint;
        internal float maxDistance;
        internal void ReplayClaw(bool open) { }
    }
    internal sealed class PortalGun : MonoBehaviour
    {
        internal readonly List<string> Actions = new();
        internal void ReplayAction(string action, string payload) => Actions.Add(action + " " + payload);
    }
    internal sealed class StasisCannon : MonoBehaviour
    {
        internal Transform gunPoint;
        internal float maxDistance;
    }
    internal sealed class Bugbait : MonoBehaviour
    {
        internal void ReplayThrow(string payload) { }
    }
}

namespace GPhys
{
    internal static class Log
    {
        internal static void Info(object message) => Debug.Log($"[GPhys] {message}");
        internal static void Warn(object message) => Debug.LogWarning($"[GPhys] {message}");
        internal static void Error(object message) => Debug.LogError($"[GPhys] {message}");
        internal static void Chatty(object message) => Debug.Log($"[GPhys] {message}");
        internal static void Exception(Exception e, string what = null) => Debug.LogWarning($"[GPhys] {what}: {e.Message}");
    }
}

namespace GPhys.PhysNetwork
{
    public partial class PhysNetworking
    {
        private const string BlobCommand = "gphysblob";
        private static void ResetObjectLifetime() { }
        private static string ObjectSceneKey() => "fixture-scene";
        internal static string LocalNetworkId => NetworkSystem.Instance.LocalPlayer.UserId;
        internal static bool TryParseNetworkFloat(string value, out float result) =>
            float.TryParse(value.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out result) &&
            float.IsFinite(result);
        private static bool SpendCommandBudget(string sender, string command, float burst, float refill) => true;
        private static GPhysNetworkWS server;
        internal static readonly Dictionary<string, GPhysNetworkPlayer> players = new();

        internal static void StartFixture(GPhysNetworkWS client)
        {
            server = client;
            server.onMessage += NetwEventReceived;
            StartWeaponNetworking();
        }
        internal static void UpdateFixture()
        {
            UpdateWeaponNetworking();
            UpdatePlayerGrabNetworking();
        }
        internal static bool HasIncomingGrab => incomingGrab != null;
        internal static int FixtureGrabPackets;
        internal static void StopFixture() => StopWeaponNetworking();
        private static void NetwEventReceived(string message)
        {
            var fields = message.Split("[/]");
            if (ReceivePlayerGrabPacket(fields)) FixtureGrabPackets++;
            else ReceiveWeaponMessage(fields);
        }
    }
}

[InitializeOnLoad]
public static class WeaponNetworkingRegressionSetup
{
    internal const string Result = "weapon-networking-result.txt";
    private const string SessionKey = "WeaponNetworkingRegression";

    static WeaponNetworkingRegressionSetup()
    {
        if (SessionState.GetBool(SessionKey, false)) EditorApplication.update += Monitor;
    }

    public static void Run()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        new GameObject("Weapon networking regression").AddComponent<WeaponNetworkingRegression>();
        EditorSceneManager.SaveScene(scene, "Assets/WeaponNetworkingRegression.unity");
        SessionState.SetBool(SessionKey, true);
        EditorApplication.EnterPlaymode();
    }

    private static void Monitor()
    {
        if (!EditorApplication.isPlaying || !File.Exists(Result)) return;
        SessionState.SetBool(SessionKey, false);
        EditorApplication.update -= Monitor;
        EditorApplication.Exit(File.ReadAllText(Result) == "PASS" ? 0 : 1);
    }
}

public sealed class WeaponNetworkingRegression : MonoBehaviour
{
    private bool running;

    private async void Start()
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var relay = new TcpListener(IPAddress.Loopback, 0);
        var previousCulture = CultureInfo.CurrentCulture;
        relay.Start();
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
            var client = GPhysNetworkWS.Instance;
            var localHand = new GameObject("Local hand").transform;
            var tagger = new GameObject("Local tagger").AddComponent<GorillaTagger>();
            tagger.offlineVRRig = new GameObject("Local rig").AddComponent<VRRig>();
            tagger.offlineVRRig.rightHandTransform = localHand;
            GorillaTagger.Instance = tagger;
            GPhys.Plugin.OldBundle = true;
            var partial = GPhysNetworkPlayer.CreateLocalHoldables();
            GPhys.Plugin.OldBundle = false;
            if (partial.Length != 18 || partial[5] || partial[13] || Array.FindAll(partial, h => h).Length != 16)
                throw new Exception("two broken weapons should only cost you those two");
            foreach (var h in partial) if (h) UnityEngine.Object.DestroyImmediate(h.gameObject);
            Debug.Log("WEAPON_NETWORK_PASS a weapon that won't spawn doesn't take the others with it");
            var weapons = GPhysNetworkPlayer.CreateLocalHoldables();
            HEVSuit.Instance.allHoldables = weapons;
            weapons[2].OnSelect();
            PhysNetworking.SetLocalWeaponSelection(weapons[2], weapons);
            int port = ((IPEndPoint)relay.LocalEndpoint).Port;
            typeof(GPhysNetworkWS).GetField("serverUrl", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(client, $"ws://127.0.0.1:{port}");

            var accepting = AcceptWebSocket(relay);
            PhysNetworking.StartFixture(client);
            running = true;

            Vector3 origin = new(125.25f, 20.5f, -750.75f);
            Vector3 direction = new Vector3(.6f, 0f, .8f);
            for (int i = 0; i < 8; i++)
            {
                PhysNetworking.SendWeaponAction(weapons[2], "shoot");
                PhysNetworking.SendWeaponShot(BulletType.AR2, origin, direction, 1.25f);
            }

            Require(await Task.WhenAny(accepting, Task.Delay(Timeout.Infinite, deadline.Token)) == accepting,
                "The client did not connect to the loopback relay.");
            using var peer = await accepting;
            Require(await Read(peer, deadline.Token) == "connect;room-a", "Messages were sent before joining the room.");
            Require(await Read(peer, deadline.Token) == "requestweaponstate[/]local", "The client did not request current selections.");
            Require(await Read(peer, deadline.Token) == "createrequest[/]room-a[/]local[/]fixture-scene",
                "The join handshake omitted the object replay request.");
            Require(await Read(peer, deadline.Token) == "selectweapon[/]local[/]2", "Joining did not publish the equipped AR2 before firing.");
            Require(await Read(peer, deadline.Token) == "playergrabcap[/]room-a[/]local", "The client did not advertise player grabs.");
            Require(await Read(peer, deadline.Token) == "gphysblob[/]room-a[/]local[/]fixture-scene[/]request[/][/]0[/]",
                "The join handshake omitted the blobulator replay request.");

            string shot = $"shootprojectile[/]{WeaponNetworkMessage.FormatVector(origin)}[/]{WeaponNetworkMessage.FormatVector(direction)}[/]AR2[/]1.25[/]local";
            for (int i = 0; i < 8; i++)
            {
                Require(await Read(peer, deadline.Token) == "holdableaction[/]2[/]shoot[/]local",
                    "An automatic-fire action was missing or out of order.");
                string fired = await Read(peer, deadline.Token);
                Require(fired == shot, $"A projectile was missing, reordered, or formatted with the host locale: got {fired}, wanted {shot}.");
            }
            Debug.Log("WEAPON_NETWORK_PASS room handshake and ordered automatic fire over WebSocket");

            await Send(peer, "selectweapon[/]remote[/]2", deadline.Token, split: 12);
            await Send(peer, "holdableaction[/]2[/]shoot[/]remote", deadline.Token);
            await Send(peer, shot.Replace("[/]local", "[/]remote"), deadline.Token);
            await Send(peer, shot, deadline.Token);
            await Send(peer, "shootprojectile[/]0;0;0[/]NaN;0;1[/]AR2[/]1[/]remote", deadline.Token);
            await NextFrame(deadline.Token);
            Require(PhysNetworking.players.Count == 0, "Network actions created a weapon without a ready rig.");

            var remote = SpawnRemoteRig();

            await Until(() => PhysNetworking.players.TryGetValue("remote", out var player) &&
                player.currentHoldable != null && player.currentHoldable.GetComponent<AR2>().Effects == 1 &&
                ShootLibrary.Instance.Shots.Count == 1, deadline.Token);
            var remotePlayer = PhysNetworking.players["remote"];
            var ar2 = remotePlayer.currentHoldable;
            var replay = ShootLibrary.Instance.Shots[0];
            Require(ar2.transform.parent == remote.rightHandTransform && !ar2.isMine && ar2.owner == remotePlayer,
                "The selected model was not attached to the remote rig as a replica.");
            Require(replay.Origin == origin && replay.Direction == direction && replay.Shooter == remote.transform &&
                replay.Bullet == BulletType.AR2 && replay.Multiplier == 1.25f,
                "The projectile replay lost the world origin, original direction, shooter, or damage.");
            Require(remote.OwningNetPlayer == null && remote.Creator != null,
                "The rig must use Creator while the deprecated owner field is unavailable.");
            Debug.Log("WEAPON_NETWORK_PASS fragmented selection, Creator identity, delayed rig, exact trajectory, and self-echo rejection");

            await Send(peer, "requestweaponstate[/]remote", deadline.Token);
            Require(await Read(peer, deadline.Token) == "selectweapon[/]local[/]2", "A late joiner did not receive the equipped weapon.");
            Require(await Read(peer, deadline.Token) == "playergrabcap[/]room-a[/]local", "A late joiner did not receive grab capability.");
            await Send(peer, "selectweapon[/]remote[/]7", deadline.Token);
            await Send(peer, "holdableaction[/]2[/]shoot[/]remote", deadline.Token);
            await Send(peer, "holdableaction[/]7[/]reload[/]remote", deadline.Token);
            await Until(() => remotePlayer.currentHoldable != null &&
                remotePlayer.currentHoldable.TryGetComponent<SMG>(out var smg) && smg.Reloads == 1, deadline.Token);
            Require(!ar2.gameObject.activeSelf && ar2.GetComponent<AR2>().Effects == 1,
                "Switching weapons left the old weapon active or replayed a stale shot.");
            var grenadeWeapon = remotePlayer.currentHoldable.GetComponent<SMG>();
            var launchOrigin = new Vector3(2.25f, 5f, 7f);
            var launchVelocity = new Vector3(0f, 4.5f, 10f);
            var impact = new Vector3(9.5f, 0f, 13.25f);
            string launch = "holdableaction[/]7[/]shootgrenade[/]remote[/]" +
                WeaponNetworkMessage.FormatVector(launchOrigin) + ";" + WeaponNetworkMessage.FormatVector(launchVelocity) + ";17";
            string detonation = "holdableaction[/]7[/]detonate[/]remote[/]17;" + WeaponNetworkMessage.FormatVector(impact);
            await Send(peer, detonation, deadline.Token);
            await Send(peer, launch, deadline.Token);
            await Send(peer, detonation, deadline.Token);
            await Send(peer, launch, deadline.Token);
            await Until(() => grenadeWeapon.Detonations == 1, deadline.Token);
            await NextFrame(deadline.Token);
            Require(grenadeWeapon.Launches == 1 && grenadeWeapon.Detonations == 1 &&
                grenadeWeapon.LaunchOrigin == launchOrigin && grenadeWeapon.LaunchVelocity == launchVelocity &&
                grenadeWeapon.Impact == impact, "The grenade lost exact launch state or replayed the detonation.");
            Debug.Log("WEAPON_NETWORK_PASS explosive launch and reordered detonation are exact and idempotent");
            for (int slot = 11; slot <= 13; slot++)
            {
                int at = slot;
                await Send(peer, $"selectweapon[/]remote[/]{slot}", deadline.Token);
                await Send(peer, $"holdableaction[/]{slot}[/]shoot[/]remote", deadline.Token);
                await Send(peer, $"holdableaction[/]{slot}[/]reloadstep[/]remote[/]pumpback", deadline.Token);
                await Until(() => remotePlayer.currentHoldable != null && remotePlayer.currentHoldable == remotePlayer.allHoldables[at] &&
                    remotePlayer.currentHoldable.TryGetComponent<HLVRWeaponBase>(out var gun) && gun.Effects == 1 && gun.Steps.Count == 1, deadline.Token);
                Require(remotePlayer.currentHoldable.GetComponent<HLVRWeaponBase>().Steps[0] == "pumpback", "A reload step lost its name.");
            }
            await Send(peer, "selectweapon[/]remote[/]14", deadline.Token);
            await Send(peer, "holdableaction[/]14[/]swing[/]remote", deadline.Token);
            await Send(peer, "holdableaction[/]14[/]swingric[/]remote[/]1;2;3", deadline.Token);
            await Until(() => remotePlayer.currentHoldable != null && remotePlayer.currentHoldable.TryGetComponent<Crowbar>(out var bar) &&
                bar.Swings == 1 && bar.Ric == "1;2;3", deadline.Token);
            await Until(() => remotePlayer.currentHoldable != null && remotePlayer.currentHoldable == remotePlayer.allHoldables[14], deadline.Token);
            await Send(peer, $"selectweapon[/]remote[/]{GPhysNetworkPlayer.GravityGunSlot}", deadline.Token);
            await Send(peer, $"holdableaction[/]{GPhysNetworkPlayer.GravityGunSlot}[/]gravhold[/]remote[/]1", deadline.Token);
            await Send(peer, $"holdableaction[/]{GPhysNetworkPlayer.GravityGunSlot}[/]gravlaunch[/]remote[/]1;2;3", deadline.Token);
            await Send(peer, $"holdableaction[/]{GPhysNetworkPlayer.GravityGunSlot}[/]gravhold[/]remote[/]0", deadline.Token);
            await Until(() => remotePlayer.currentHoldable != null && remotePlayer.currentHoldable.TryGetComponent<GravGun>(out var gravity) &&
                string.Join(",", gravity.Beams) == "hold,launch 1;2;3,drop", deadline.Token);
            await Send(peer, $"selectweapon[/]remote[/]{GPhysNetworkPlayer.FistsSlot}", deadline.Token);
            await Send(peer, $"holdableaction[/]{GPhysNetworkPlayer.FistsSlot}[/]punch[/]remote", deadline.Token);
            await Send(peer, $"holdableaction[/]{GPhysNetworkPlayer.FistsSlot}[/]punchhit[/]remote", deadline.Token);
            await Until(() => remotePlayer.currentHoldable != null && remotePlayer.currentHoldable.TryGetComponent<Fists>(out var fists) &&
                fists.Swings == 1 && fists.Hits == 1, deadline.Token);
            Debug.Log("WEAPON_NETWORK_PASS shotgun, revolver, crossbow, crowbar and fists: select, shots, reload steps and punches");
            const string hole = "1;1;0.5;1.25;8;0;0;-1;0;1;0";
            await Send(peer, $"selectweapon[/]remote[/]{GPhysNetworkPlayer.PortalGunSlot}", deadline.Token);
            await Send(peer, $"holdableaction[/]{GPhysNetworkPlayer.PortalGunSlot}[/]portalfire[/]remote[/]{hole}", deadline.Token);
            await Send(peer, $"holdableaction[/]{GPhysNetworkPlayer.PortalGunSlot}[/]portalclaws[/]remote[/]1", deadline.Token);
            await Send(peer, $"holdableaction[/]{GPhysNetworkPlayer.PortalGunSlot}[/]portalset[/]remote[/]{hole}", deadline.Token);
            await Send(peer, $"holdableaction[/]{GPhysNetworkPlayer.PortalGunSlot}[/]portalclear[/]remote", deadline.Token);
            await Until(() => remotePlayer.currentHoldable != null && remotePlayer.currentHoldable.TryGetComponent<PortalGun>(out var portals) && portals.Actions.Count == 4, deadline.Token);
            var heard = remotePlayer.currentHoldable.GetComponent<PortalGun>().Actions;
            Require(heard[0] == "portalfire " + hole && heard[1] == "portalclaws 1" && heard[2] == "portalset " + hole && heard[3].Trim() == "portalclear", "The portal gun's actions got mangled: " + string.Join(" | ", heard));
            var otherHand = remotePlayer.ParentVRRig.leftHandTransform;
            var spot = new GameObject("HoldPointLeft").transform;
            spot.SetParent(remotePlayer.currentHoldable.transform, false);
            remotePlayer.currentHoldable.PutInHand(true);
            await Send(peer, $"selectweapon[/]remote[/]{GPhysNetworkPlayer.PortalGunSlot}", deadline.Token);
            await Send(peer, $"holdableaction[/]{GPhysNetworkPlayer.PortalGunSlot}[/]portalclaws[/]remote[/]0", deadline.Token);
            await Until(() => heard.Count == 5, deadline.Token);
            Require(remotePlayer.currentHoldable.transform.parent == otherHand, "Selecting it again put it back in the right hand.");
            Debug.Log("WEAPON_NETWORK_PASS portal gun: slot, portals, claws and staying in the left hand");
            await Send(peer, "selectweapon[/]remote[/]999", deadline.Token);
            await Until(() => remotePlayer.currentHoldable == null, deadline.Token);
            Debug.Log("WEAPON_NETWORK_PASS late join snapshots, weapon switching, reload, and holster");

            await Send(peer, "selectweapon[/]remote[/]2", deadline.Token);
            await Until(() => remotePlayer.currentHoldable == ar2, deadline.Token);
            remote.gameObject.SetActive(false);
            var replacement = SpawnRemoteRig();
            await Until(() => PhysNetworking.players.TryGetValue("remote", out var rebound) && rebound.ParentVRRig == replacement &&
                rebound.currentHoldable != null && rebound.currentHoldable.transform.parent == replacement.rightHandTransform, deadline.Token);
            Require(!ar2.gameObject.activeSelf, "The old rig still had a visible weapon.");
            Debug.Log("WEAPON_NETWORK_PASS selection survives rig replacement without another equip packet");
            await TestPlayerGrabs(peer, weapons, replacement, deadline.Token);

            NetworkSystem.Instance.RoomName = "room-b";
            NetworkSystem.Instance.Joined();
            Require(await ReadMatching(peer, packet => packet == "connect;room-b", deadline.Token) == "connect;room-b" &&
                PhysNetworking.players.Count == 0,
                "Switching rooms retained the previous room's weapons or sent on the old channel.");
            Debug.Log("WEAPON_NETWORK_PASS room changes clear remote state");

            Require(await Read(peer, deadline.Token) == "requestweaponstate[/]local" &&
                await Read(peer, deadline.Token) == "createrequest[/]room-b[/]local[/]fixture-scene" &&
                await Read(peer, deadline.Token) == "selectweapon[/]local[/]2" &&
                await Read(peer, deadline.Token) == "playergrabcap[/]room-b[/]local" &&
                await Read(peer, deadline.Token) == "gphysblob[/]room-b[/]local[/]fixture-scene[/]request[/][/]0[/]",
                "Changing rooms did not repeat the weapon handshake.");
            var reconnecting = AcceptWebSocket(relay);
            await peer.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "fixture reconnect", deadline.Token);
            Require(await Task.WhenAny(reconnecting, Task.Delay(Timeout.Infinite, deadline.Token)) == reconnecting,
                "The client did not reconnect after the relay disconnected it.");
            using var reconnected = await reconnecting;
            Require(await Read(reconnected, deadline.Token) == "connect;room-b" &&
                await Read(reconnected, deadline.Token) == "requestweaponstate[/]local" &&
                await Read(reconnected, deadline.Token) == "createrequest[/]room-b[/]local[/]fixture-scene" &&
                await Read(reconnected, deadline.Token) == "selectweapon[/]local[/]2" &&
                await Read(reconnected, deadline.Token) == "playergrabcap[/]room-b[/]local" &&
                await Read(reconnected, deadline.Token) == "gphysblob[/]room-b[/]local[/]fixture-scene[/]request[/][/]0[/]",
                "Reconnecting did not restore the current room and weapon state.");
            Debug.Log("WEAPON_NETWORK_PASS reconnect restores the channel and weapon state");
            File.WriteAllText(WeaponNetworkingRegressionSetup.Result, "PASS");
        }
        catch (Exception ex)
        {
            Debug.LogException(ex);
            File.WriteAllText(WeaponNetworkingRegressionSetup.Result, $"FAIL {ex}");
        }
        finally
        {
            if (running) PhysNetworking.StopFixture();
            relay.Stop();
            running = false;
            CultureInfo.CurrentCulture = previousCulture;
        }
    }

    private static VRRig SpawnRemoteRig()
    {
        var rig = new GameObject("Remote rig").AddComponent<VRRig>();
        rig.transform.position = new Vector3(0, 1, 3);
        rig.rightHandTransform = new GameObject("Remote right hand").transform;
        rig.rightHandTransform.SetParent(rig.transform, false);
        rig.rightHandTransform.position = new Vector3(0, 1, 3);
        rig.leftHandTransform = new GameObject("Remote left hand").transform;
        rig.leftHandTransform.SetParent(rig.transform, false);
        rig.bodyTransform = new GameObject("Remote torso").transform;
        rig.bodyTransform.SetParent(rig.transform, false);
        rig.bodyTransform.position = new Vector3(0, 1, 3);
        rig.Creator = NetworkSystem.Instance.Remote;
        GorillaGameManager.instance.Rig = rig;
        return rig;
    }

    private static async Task TestPlayerGrabs(WebSocket peer, GPhysHoldable[] weapons, VRRig rig, CancellationToken deadline)
    {
        var player = new GameObject("Grabbed local player").AddComponent<GTPlayer>();
        GTPlayer.Instance = player;
        player.transform.position = new Vector3(0, 1, 0);
        var body = player.playerRigidBody = player.gameObject.AddComponent<Rigidbody>();
        body.useGravity = false;
        player.bodyCollider = player.gameObject.AddComponent<CapsuleCollider>();
        Physics.simulationMode = SimulationMode.Script;

        const int gravity = GPhysNetworkPlayer.GravityGunSlot;
        const int physics = GPhysNetworkPlayer.PhysicsGunSlot;
        var aim = new Ray(player.transform.position, Vector3.forward);
        string tag = Guid.NewGuid().ToString("N");
        string Request(string action, Vector3 value) => "playergrab[/]room-a[/]remote[/]local[/]" +
            tag + "[/]" + action + "[/]" + WeaponNetworkMessage.FormatVector(value);
        await SelectRemote(gravity);
        weapons[gravity].OnSelect();
        Require(!PhysNetworking.TryGrabPlayer(weapons[gravity], aim, 6, 1.75f, default),
            "A remote player without the GPhys capability was a grab target.");
        await SendDelivered(Request("grab", new Vector3(0, 1, 2)));
        Require(!PhysNetworking.HasIncomingGrab, "A client without grab capability moved the player.");
        await SendDelivered("playergrabcap[/]room-a[/]remote");

        var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        wall.transform.position = new Vector3(0, 1, 1.5f);
        wall.transform.localScale = new Vector3(4f, 3f, .2f);
        Physics.SyncTransforms();
        Require(Physics.Raycast(aim, out var wallHit, 6), "The wall fixture did not obstruct the aim ray.");
        Require(!PhysNetworking.TryGrabPlayer(weapons[gravity], aim, 6, 1.75f, wallHit),
            "An obstructed aim ray grabbed a player.");
        await SendDelivered(Request("grab", new Vector3(0, 1, 2)));
        Require(!PhysNetworking.HasIncomingGrab, "An incoming grab passed through a wall.");
        wall.SetActive(false);
        Physics.SyncTransforms();

        ModdingLockedMeasures.isInModdedLobby = false;
        await SendDelivered(Request("grab", new Vector3(0, 1, 2)));
        Require(!PhysNetworking.HasIncomingGrab && !PhysNetworking.TryGrabPlayer(weapons[gravity], aim, 6, 1.75f, default),
            "Player grabs must respect the modded-room rule.");
        ModdingLockedMeasures.isInModdedLobby = true;

        foreach (int slot in new[] { gravity, physics })
        {
            await SelectRemote(slot);
            tag = Guid.NewGuid().ToString("N");
            body.position = new Vector3(0, 1, 0);
            body.linearVelocity = Vector3.zero;
            Physics.SyncTransforms();
            await Send(peer, Request("grab", new Vector3(0, 1, 2)), deadline);
            await ReadMatching(peer, packet => packet.Contains(tag + "[/]ack[/]"), deadline);
            for (int i = 0; i < 15; i++)
            {
                PhysNetworking.ApplyNetworkPlayerGrab(player);
                Physics.Simulate(.02f);
            }
            Require(body.position.z > .65f && body.linearVelocity.magnitude < 8.5f && !body.isKinematic,
                "The recipient must move smoothly using its own rigidbody.");
            await SendDelivered(Request("hold", new Vector3(1, 1, 2)));
            Vector3 before = body.position;
            for (int i = 0; i < 15; i++)
            {
                PhysNetworking.ApplyNetworkPlayerGrab(player);
                Physics.Simulate(.02f);
            }
            Require(body.position.x > before.x + .20f, "The recipient did not follow a new hold point.");
            await Send(peer, Request("release", Vector3.zero), deadline);
            await Until(() => !PhysNetworking.HasIncomingGrab, deadline);
            Require(!body.isKinematic && !body.useGravity, "Ending a grab changed the original rigidbody settings.");

            weapons[slot].OnSelect();
            Require(PhysNetworking.TryGrabPlayer(weapons[slot], aim, 6, 1.75f, default), "An eligible remote rig was not grabbed.");
            string outgoing = await ReadMatching(peer, packet => packet.Contains("[/]remote[/]") &&
                packet.Contains("[/]grab[/]"), deadline);
            string id = outgoing.Split("[/]")[4];
            await Send(peer, $"playergrab[/]room-a[/]remote[/]local[/]{id}[/]ack[/]0;0;0", deadline);
            await Until(() => PhysNetworking.UpdateGrabbedPlayer(weapons[slot], aim.GetPoint(1.75f), out _), deadline);
            string hold = await ReadMatching(peer, packet => packet.Contains(id + "[/]hold[/]"),
                deadline, () => PhysNetworking.UpdateGrabbedPlayer(weapons[slot], aim.GetPoint(1.75f), out _));
            Require(hold.EndsWith("[/]0;1;1.75", StringComparison.Ordinal), "The weapon sent an incorrect hold point.");
            PhysNetworking.ReleaseGrabbedPlayer(weapons[slot], Vector3.forward);
            await ReadMatching(peer, packet => packet.Contains(id + "[/]throw[/]"), deadline);
            weapons[slot].OnDeselect();
        }
        tag = Guid.NewGuid().ToString("N");
        await Send(peer, Request("grab", new Vector3(0, 1, 2)), deadline);
        await ReadMatching(peer, packet => packet.Contains(tag + "[/]ack[/]"), deadline);
        await Task.Delay(1300, deadline);
        PhysNetworking.ApplyNetworkPlayerGrab(player);
        Require(!PhysNetworking.HasIncomingGrab, "The recipient stayed grabbed after the lease expired.");
        Debug.Log("WEAPON_NETWORK_PASS both gun slots, capability checks, wall and room checks, player-body physics, hold, launch, release and expiry");

        async Task SendDelivered(string packet)
        {
            int previous = PhysNetworking.FixtureGrabPackets;
            await Send(peer, packet, deadline);
            await Until(() => PhysNetworking.FixtureGrabPackets > previous, deadline);
        }

        async Task SelectRemote(int slot)
        {
            await Send(peer, $"selectweapon[/]remote[/]{slot}", deadline);
            await Until(() => PhysNetworking.players.TryGetValue("remote", out var remote) &&
                remote.ParentVRRig == rig && remote.currentHoldable != null &&
                remote.currentHoldable == remote.allHoldables[slot], deadline);
        }
    }

    private void Update()
    {
        if (running) PhysNetworking.UpdateFixture();
    }

    private static async Task<WebSocket> AcceptWebSocket(TcpListener listener)
    {
        var connection = await listener.AcceptTcpClientAsync();
        var stream = connection.GetStream();
        using var reader = new StreamReader(stream, Encoding.ASCII, false, 1024, leaveOpen: true);
        string key = null;
        while (true)
        {
            string header = await reader.ReadLineAsync();
            if (string.IsNullOrEmpty(header)) break;
            const string name = "Sec-WebSocket-Key:";
            if (header.StartsWith(name, StringComparison.OrdinalIgnoreCase)) key = header.Substring(name.Length).Trim();
        }
        Require(key != null, "The loopback connection did not request a WebSocket upgrade.");
        using var sha = SHA1.Create();
        byte[] digest = sha.ComputeHash(Encoding.ASCII.GetBytes(key + "258EAFA5-E914-47DA-95CA-C5AB0DC85B11"));
        byte[] response = Encoding.ASCII.GetBytes("HTTP/1.1 101 Switching Protocols\r\n" +
            "Connection: Upgrade\r\nUpgrade: websocket\r\nSec-WebSocket-Accept: " + Convert.ToBase64String(digest) + "\r\n\r\n");
        await stream.WriteAsync(response, 0, response.Length);
        return WebSocket.CreateFromStream(stream, isServer: true, subProtocol: null, keepAliveInterval: TimeSpan.Zero);
    }

    private static async Task<string> Read(WebSocket socket, CancellationToken token)
    {
        var buffer = new byte[1024];
        using var message = new MemoryStream();
        WebSocketReceiveResult frame;
        do
        {
            frame = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), token);
            Require(frame.MessageType == WebSocketMessageType.Text, "Expected a gameplay text message.");
            message.Write(buffer, 0, frame.Count);
        } while (!frame.EndOfMessage);
        return Encoding.UTF8.GetString(message.ToArray());
    }

    private static async Task<string> ReadMatching(WebSocket socket, Func<string, bool> accepts, CancellationToken token, Action tick = null)
    {
        while (true)
        {
            var read = Read(socket, token);
            while (!read.IsCompleted)
            {
                tick?.Invoke();
                await Task.Yield();
            }
            string packet = await read;
            if (accepts(packet)) return packet;
        }
    }

    private static async Task Send(WebSocket socket, string message, CancellationToken token, int split = 0)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(message);
        if (split > 0)
            await socket.SendAsync(new ArraySegment<byte>(bytes, 0, split), WebSocketMessageType.Text, false, token);
        await socket.SendAsync(new ArraySegment<byte>(bytes, split, bytes.Length - split), WebSocketMessageType.Text, true, token);
    }

    private static async Task NextFrame(CancellationToken token)
    {
        int frame = Time.frameCount;
        await Until(() => Time.frameCount != frame, token);
    }

    private static async Task Until(Func<bool> condition, CancellationToken token)
    {
        while (!condition())
        {
            token.ThrowIfCancellationRequested();
            await Task.Yield();
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
