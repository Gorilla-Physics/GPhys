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
using GPhys.Types;
using GPhys.Types.Networking;
using GPhys.Types.Objects;
using UnityEngine;

namespace GPhys.PhysNetwork
{
    public partial class PhysNetworking
    {
        private static readonly List<(WeaponNetworkMessage Message, float Expires)> pendingWeapons = new();
        private static readonly HashSet<string> waitingWeaponSenders = new();
        private static readonly Dictionary<string, int> remoteWeaponSlots = new();
        private static readonly List<string> departedWeaponPlayers = new();
        private static float nextWeaponHeartbeat, nextWeaponRefresh;
        private static string weaponRoom;
        private static int localWeaponSlot = WeaponNetworkMessage.Holstered;

        private static void StartWeaponNetworking()
        {
            server.CreateChannelJoinMessages = CreateWeaponJoinMessages;
            NetworkSystem.Instance.OnJoinedRoomEvent += RefreshWeaponRoom;
            RefreshWeaponRoom();
        }

        private static void StopWeaponNetworking()
        {
            server.onMessage -= NetwEventReceived;
            server.CreateChannelJoinMessages = null;
            if (NetworkSystem.Instance != null) NetworkSystem.Instance.OnJoinedRoomEvent -= RefreshWeaponRoom;
            SetWeaponRoom(null);
        }

        private static void RefreshWeaponRoom()
        {
            var network = NetworkSystem.Instance;
            SetWeaponRoom(network?.InRoom == true ? network.RoomName : null);
        }

        private static void SetWeaponRoom(string room)
        {
            if (weaponRoom == room) return;
            weaponRoom = room;
            ResetObjectLifetime();
            pendingWeapons.Clear();
            remoteWeaponSlots.Clear();
            nextWeaponHeartbeat = Time.unscaledTime + 4f;
            nextWeaponRefresh = 0f;
            CleanupExplosiveReplicas(reset: true);
            ResetPlayerGrabNetworking();
            foreach (var player in players.Values)
            {
                if (player == null) continue;
                player.NoHoldable();
                UnityEngine.Object.Destroy(player);
            }
            players.Clear();
            server.ConnectToChannel(room);
        }

        private static string[] CreateWeaponJoinMessages()
        {
            var user = NetworkSystem.Instance?.LocalPlayer?.UserId;
            if (string.IsNullOrEmpty(user)) return Array.Empty<string>();
            return new[]
            {
                FormatWeaponPacket(WeaponNetworkMessage.Request, user),
                FormatWeaponPacket("createrequest", weaponRoom, user, ObjectSceneKey()),
                FormatWeaponPacket(WeaponNetworkMessage.Selection, user, WeaponNetworkMessage.FormatSlot(localWeaponSlot)),
                FormatWeaponPacket(PlayerGrabMessage.Capability, weaponRoom, user),
                FormatWeaponPacket(BlobCommand, weaponRoom, user, ObjectSceneKey(), "request", "", "0", "")
            };
        }

        internal static void SetLocalWeaponSelection(GPhysHoldable selected, GPhysHoldable[] available)
        {
            int slot = selected != null && selected.isMine && available != null ? Array.IndexOf(available, selected) : -1;
            localWeaponSlot = slot < GPhysNetworkPlayer.SlotCount ? slot : WeaponNetworkMessage.Holstered;
            PublishWeaponSelection();
        }

        private static void PublishWeaponSelection()
        {
            var user = NetworkSystem.Instance?.LocalPlayer?.UserId;
            if (string.IsNullOrEmpty(user)) return;

            SendWeaponPacket(WeaponNetworkMessage.Selection, user, WeaponNetworkMessage.FormatSlot(localWeaponSlot));
        }

        private static int GetWeaponSlot(GPhysHoldable holdable)
        {
            if (holdable == null || !holdable.isMine || !holdable.isHeld || HEVSuit.Instance?.allHoldables == null)
                return WeaponNetworkMessage.Holstered;
            int slot = Array.IndexOf(HEVSuit.Instance.allHoldables, holdable);
            return slot < GPhysNetworkPlayer.SlotCount ? slot : WeaponNetworkMessage.Holstered;
        }

        internal static void SendWeaponAction(GPhysHoldable holdable, string action, string payload = null)
        {
            if (NetworkSystem.Instance?.InRoom != true || server == null) return;
            int slot = GetWeaponSlot(holdable);
            var user = NetworkSystem.Instance.LocalPlayer?.UserId;
            if (slot < 0 || string.IsNullOrEmpty(user)) return;
            if (payload == null) SendWeaponPacket(WeaponNetworkMessage.Action, WeaponNetworkMessage.FormatSlot(slot), action, user);
            else SendWeaponPacket(WeaponNetworkMessage.Action, WeaponNetworkMessage.FormatSlot(slot), action, user, payload);
        }

        internal static void SendWeaponShot(BulletType bullet, Vector3 origin, Vector3 direction, float multiplier)
        {
            var user = NetworkSystem.Instance?.LocalPlayer?.UserId;
            if (string.IsNullOrEmpty(user)) return;
            SendWeaponPacket(WeaponNetworkMessage.Shot, WeaponNetworkMessage.FormatVector(origin),
                WeaponNetworkMessage.FormatVector(direction), bullet.ToString(),
                WeaponNetworkMessage.FormatFloat(multiplier), user);
        }

        private static void SendWeaponPacket(string command, params string[] fields)
        {
            if (server == null) return;
            RefreshWeaponRoom();
            if (weaponRoom != null) server.SendMessage(FormatWeaponPacket(command, fields));
        }

        internal static void SendUtilityBeam(GPhysHoldable holdable, string action, Vector3? target)
        {
            if (!server || weaponRoom == null || string.IsNullOrEmpty(LocalNetworkId)) return;
            int slot = GetWeaponSlot(holdable);
            if (slot < 0) return;
            var fields = new[] { WeaponNetworkMessage.FormatSlot(slot), action, LocalNetworkId,
                target.HasValue ? WeaponNetworkMessage.FormatVector(target.Value) : "" };
            string packet = FormatWeaponPacket(WeaponNetworkMessage.Action, fields);
            if (target.HasValue) server.TrySendSnapshot(packet);
            else server.SendMessage(packet);
        }

        private static string FormatWeaponPacket(string command, params string[] fields) =>
            command + "[/]" + string.Join("[/]", fields);

        private static void ReceiveWeaponMessage(string[] fields)
        {
            RefreshWeaponRoom();
            if (weaponRoom == null || pendingWeapons.Count >= 256) return;
            if (!WeaponNetworkMessage.TryRead(fields, LocalNetworkId, GPhysNetworkPlayer.SlotCount, out var message) ||
                !SpendCommandBudget(message.Sender, message.Command, 48f, 32f)) return;
            int senderCount = 0;
            foreach (var queued in pendingWeapons)
                if (queued.Message.Sender == message.Sender && ++senderCount >= 32) return;

            float ttl = message.Command == WeaponNetworkMessage.Action && message.ActionName is not
                ("shootgrenade" or "launchrocket" or "displacershoot" or "detonate") ? .4f : 4f;
            pendingWeapons.Add((message, Time.unscaledTime + ttl));
        }

        private static void UpdateWeaponNetworking()
        {
            RefreshWeaponRoom();
            if (weaponRoom == null) return;
            float now = Time.unscaledTime;
            if (now >= nextWeaponHeartbeat)
            {
                nextWeaponHeartbeat = now + 4f;
                CleanupExplosiveReplicas();
                PublishWeaponSelection();
                PublishPlayerGrabCapability();
            }

            bool refresh = remoteWeaponSlots.Count != 0 && now >= nextWeaponRefresh;
            if (pendingWeapons.Count == 0 && !refresh) return;
            var members = NetworkSystem.Instance.AllNetPlayers;
            if (members == null) return;
            if (refresh)
            {
                nextWeaponRefresh = now + .3f;
                RefreshWeaponViews(members);
            }

            waitingWeaponSenders.Clear();
            int keep = 0;
            for (int i = 0; i < pendingWeapons.Count; i++)
            {
                var pending = pendingWeapons[i];
                if (pending.Expires <= Time.unscaledTime) continue;
                bool ordered = pending.Message.Command == WeaponNetworkMessage.Action &&
                    pending.Message.ActionName is not ("detonate" or "rocketaim" or "physbeam" or "stasisbeam");
                if ((ordered && waitingWeaponSenders.Contains(pending.Message.Sender)) || !TryDispatchWeaponMessage(pending.Message, members))
                {
                    if (ordered) waitingWeaponSenders.Add(pending.Message.Sender);
                    pendingWeapons[keep++] = pending;
                }
            }
            pendingWeapons.RemoveRange(keep, pendingWeapons.Count - keep);
        }

        private static bool TryDispatchWeaponMessage(WeaponNetworkMessage message, NetPlayer[] members)
        {
            var member = Array.Find(members, player => player?.UserId == message.Sender);
            if (member == null) return false;

            try
            {
                if (message.Command == WeaponNetworkMessage.Request)
                {
                    PublishWeaponSelection();
                    PublishPlayerGrabCapability();
                    return true;
                }

                if (message.Command == WeaponNetworkMessage.Selection)
                {
                    remoteWeaponSlots[message.Sender] = message.Slot;
                    ApplyWeaponSelection(member, message.Slot);
                    return true;
                }

                if (message.Command == WeaponNetworkMessage.Action && message.ActionName is "detonate" or "rocketaim")
                {
                    ReplayExplosiveEvent(message);
                    return true;
                }

                var rig = FindRemoteRig(member);
                if (!rig) return false;

                if (message.Command == WeaponNetworkMessage.Shot)
                {
                    var library = ShootLibrary.Instance;
                    if (library == null || library.GetBulletConfig(message.Bullet) == null) return false;
                    library.ReplayNetworkShot(message.Bullet, message.Origin, message.Direction, rig.transform,
                        message.DamageMultiplier);
                    return true;
                }

                if (!players.TryGetValue(message.Sender, out var remote) || !remote || remote.ParentVRRig != rig)
                    return !remoteWeaponSlots.ContainsKey(message.Sender);

                if (remote.SelectionFrame == Time.frameCount) return false;
                if (remote.allHoldables != null && message.Slot < remote.allHoldables.Length &&
                    remote.currentHoldable != null && remote.currentHoldable.isHeld &&
                    remote.allHoldables[message.Slot] == remote.currentHoldable)
                    ReplayWeaponAction(remote.currentHoldable, message);
                return true;
            }
            catch (Exception ex)
            {
                Log.Warn($"[NETW] {message.Command} from {message.Sender} failed: {ex}");
                return true;
            }
        }

        private static VRRig FindRemoteRig(NetPlayer member)
        {
            if (member == null) return null;
            var rig = GorillaGameManager.StaticFindRigForPlayer(member);
            return rig && !rig.isLocal && rig.isActiveAndEnabled && rig.Creator?.UserId == member.UserId ? rig : null;
        }

        private static void ApplyWeaponSelection(NetPlayer member, int slot)
        {
            string id = member.UserId;
            var rig = FindRemoteRig(member);
            players.TryGetValue(id, out var remote);
            if (!rig || !rig.rightHandTransform)
            {
                if (remote) remote.NoHoldable();
                return;
            }

            if (remote && remote.ParentVRRig != rig)
            {
                remote.NoHoldable();
                UnityEngine.Object.Destroy(remote);
                players.Remove(id);
                remote = null;
            }
            if (slot == WeaponNetworkMessage.Holstered)
            {
                if (remote) remote.NoHoldable();
                return;
            }
            if (!remote)
            {
                remote = rig.gameObject.AddComponent<GPhysNetworkPlayer>();
                remote.ParentVRRig = rig;
                players[id] = remote;
            }
            try
            {
                remote.SelectSlot(slot);
            }
            catch (Exception error)
            {
                Log.Warn($"[NETW] Could not display weapon slot {slot} for {id}: {error.Message}");
            }
        }

        private static void RefreshWeaponViews(NetPlayer[] members)
        {
            departedWeaponPlayers.Clear();
            foreach (var entry in remoteWeaponSlots)
            {
                var member = Array.Find(members, player => player?.UserId == entry.Key);
                if (member != null) ApplyWeaponSelection(member, entry.Value);
                else departedWeaponPlayers.Add(entry.Key);
            }
            foreach (string id in departedWeaponPlayers)
            {
                remoteWeaponSlots.Remove(id);
                playerGrabPeers.Remove(id);
                if (!players.Remove(id, out var remote) || !remote) continue;
                remote.NoHoldable();
                UnityEngine.Object.Destroy(remote);
            }
        }

        internal static void ReplayWeaponAction(GPhysHoldable holdable, WeaponNetworkMessage message)
        {
            var obj = holdable.gameObject;
            switch (message.ActionName)
            {
                case "shoot" when obj.TryGetComponent<GWeapon>(out var gun):
                    gun.PlayNetworkShotEffects();
                    break;
                case "reload" when obj.TryGetComponent<GWeapon>(out var reload):
                    reload.StartReload();
                    break;
                case "reloadstep" when obj.TryGetComponent<HLVRWeaponBase>(out var hlvr):
                    hlvr.ReplayReloadStep(message.ActionPayload);
                    break;
                case "shootgrenade" when obj.TryGetComponent<SMG>(out var smg):
                    if (ReadExplosiveLaunch(message, out var smgLaunch) &&
                        SpendCommandBudget(message.Sender, "shootgrenade", 2f, 1f))
                        smg.ReplayLaunch(message.Sender, smgLaunch);
                    break;
                case "ar2charge" when obj.TryGetComponent<AR2>(out var ar2Charge):
                    ar2Charge.PlayAltChargeEffects();
                    break;
                case "ar2fire" when obj.TryGetComponent<AR2>(out var ar2Fire):
                    ar2Fire.ReplayAltFire(message.ActionPayload);
                    break;
                case "launchrocket" when obj.TryGetComponent<RocketLauncher>(out var launcher):
                    if (ReadExplosiveLaunch(message, out var launcherLaunch) &&
                        SpendCommandBudget(message.Sender, "launchrocket", 2f, 1f / Mathf.Max(.05f, launcher.launchCooldownTime * .5f)))
                        launcher.ReplayLaunch(message.Sender, launcherLaunch);
                    break;
                case "taucharge" when obj.TryGetComponent<TauCannon>(out var tauCharge):
                    tauCharge.StartCharging();
                    break;
                case "taurelease" when obj.TryGetComponent<TauCannon>(out var tauRelease):
                    tauRelease.StopCharging();
                    break;
                case "taufire" when obj.TryGetComponent<TauCannon>(out var tau):
                    tau.PlayNetworkShotEffects();
                    break;
                case "tauovercharge" when obj.TryGetComponent<TauCannon>(out var tauOvercharge):
                    tauOvercharge.PlayNetworkOvercharge();
                    break;
                case "punch" when obj.TryGetComponent<Fists>(out var fists):
                    fists.ReplaySwing();
                    break;
                case "punchhit" when obj.TryGetComponent<Fists>(out var landed):
                    landed.ReplayHit();
                    break;
                case "swing" when obj.TryGetComponent<Crowbar>(out var crowbar):
                    crowbar.ReplaySwing();
                    break;
                case "swingric" when obj.TryGetComponent<Crowbar>(out var struck):
                    if (SpendCommandBudget(message.Sender, "swingric", 5f, 5f)) struck.ReplayRic(message.ActionPayload);
                    break;
                case "gravclaws" when obj.TryGetComponent<GravGun>(out var gravity):
                    if (message.ActionPayload == "1") gravity.OpenClaws();
                    else if (message.ActionPayload == "0") gravity.CloseClaws();
                    break;
                case "gravlaunch" when obj.TryGetComponent<GravGun>(out var gravLaunch):
                    if (SpendCommandBudget(message.Sender, "gravlaunch", 3f, 3f)) gravLaunch.ReplayLaunch(message.ActionPayload);
                    break;
                case "gravhold" when obj.TryGetComponent<GravGun>(out var gravHold):
                    gravHold.ReplayHold(message.ActionPayload == "1");
                    break;
                case "portalfire" or "portalset" or "portalclear" or "portalclaws" or "portalhand" when obj.TryGetComponent<PortalGun>(out var portals):
                    portals.ReplayAction(message.ActionName, message.ActionPayload);
                    break;
                case "physclaws" when obj.TryGetComponent<PhysGun>(out var phys):
                    phys.ReplayClaw(message.ActionPayload == "1");
                    break;
                case "physbeam" when obj.TryGetComponent<PhysGun>(out var physBeam):
                    holdable.ReadUtilityBeam(message.ActionPayload, physBeam.gunPoint, physBeam.maxDistance);
                    break;
                case "stasisbeam" when obj.TryGetComponent<StasisCannon>(out var stasisBeam):
                    holdable.ReadUtilityBeam(message.ActionPayload, stasisBeam.gunPoint, stasisBeam.maxDistance);
                    break;
                case "bugbaitthrow" when obj.TryGetComponent<Bugbait>(out var bait):
                    bait.ReplayThrow(message.ActionPayload);
                    break;
                case "displacercharge" when obj.TryGetComponent<DisplacerCannon>(out var charge):
                    charge.PlayChargeEffects();
                    break;
                case "displacershoot" when obj.TryGetComponent<DisplacerCannon>(out var displacer):
                    if (ReadExplosiveLaunch(message, out var displacerLaunch) &&
                        SpendCommandBudget(message.Sender, "displacershoot", 2f, 1f / 1.2f))
                        displacer.ReplayLaunch(message.Sender, displacerLaunch);
                    break;
            }
        }
    }
}
