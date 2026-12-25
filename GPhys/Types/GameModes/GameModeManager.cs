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
using System.Linq;
using System.Text;
using GorillaNetworking;
using GPhys.Abstracts;
using GPhys.PhysNetwork;
using GPhys.Types.Maps;
using GPhys.Types.Networking;
using UnityEngine;

namespace GPhys.Types.GameModes
{
    internal sealed class GameModeManager : MonoBehaviour
    {
        internal sealed class Entry
        {
            internal readonly CGPhysGameMode Mode;
            internal readonly string Title, Description, Icon;
            internal readonly Type Map;
            internal readonly bool Networked;

            internal Entry(CGPhysGameMode mode, string title, string description, string icon, Type map, bool networked)
            {
                Mode = mode;
                Title = title;
                Description = description;
                Icon = icon;
                Map = map;
                Networked = networked;
            }
        }
        private readonly List<Entry> modes = new();
        private Entry selected;
        private string stockMode, computerValue, room, session, host, advertisedHost;
        private float nextPacket, lastHostPacket, lastAdvert;
        private bool pendingStart, mapRequested;
        private bool joinedRoomInProgress;
        private string status;
        private int revision, appliedRevision = -1;

        internal static GameModeManager Instance { get; private set; }
        internal IReadOnlyList<Entry> Modes => modes;
        internal Entry Selected => selected;
        internal bool IsHost => selected != null && (!selected.Networked || host == LocalId);
        internal bool HostsLocalMonsterRound => selected?.Mode is BeTheMonster && IsHost && session != null;
        internal string HostedMonsterSession => HostsLocalMonsterRound ? session : null;
        internal string Status => status ?? (selected?.Mode is BeTheMonster monster ? monster.Status : selected?.Mode is CaptureTheFlag ctf ? ctf.MatchStatus :
            selected?.Mode.isGameActive == true ? "Wave in progress" : "Choose a game mode.");
        internal string MenuStatus
        {
            get
            {
                if (selected?.Networked == true && !TransportReady && session == null)
                    return "Join a modded room to play multiplayer." + (string.IsNullOrEmpty(NativeRoomMode) ? "" : $" Room mode {NativeRoomMode}.");
                return Status;
            }
        }
        internal static string NativeRoomMode => Photon.Pun.PhotonNetwork.InRoom &&
            Photon.Pun.PhotonNetwork.CurrentRoom.CustomProperties.TryGetValue("gameMode", out var value)
            ? value?.ToString() ?? "" : "";
        private static string LocalId => NetworkSystem.Instance?.LocalPlayer?.UserId;
        private static string Room => NetworkSystem.Instance?.InRoom == true && ModdingLockedMeasures.isInModdedLobby
            ? NetworkSystem.Instance.RoomName : null;

        private void Awake()
        {
            Instance = this;
            /*Register(gameObject.AddComponent<CaptureTheFlag>(), "Capture the Flag",
                "Take the enemy flag to your base while your flag is home. First to three captures wins.",
                "flag_red", typeof(CaptureTheFlagArena), true);*/
            Register(gameObject.AddComponent<BeTheMonster>(), "Be The Monster",
                "Classic BTM",
                "monkey", null, true);
            /*Register(gameObject.AddComponent<Cascade>(), "Cascade", "Survive waves of enemies in the Cascade arena.",
            "controller", typeof(CascadeArena), false);*/
        }

        internal void Register(CGPhysGameMode mode, string title, string description, string icon, Type map, bool networked)
        {
            if (!mode || string.IsNullOrWhiteSpace(mode.Name) || mode.Name.Length > 48 || mode.Name.Contains("[/]") ||
                modes.Any(entry => string.Equals(entry.Mode.Name, mode.Name, StringComparison.OrdinalIgnoreCase)))
                throw new ArgumentException("Register a unique game mode with a valid name.", nameof(mode));
            modes.Add(new Entry(mode, title, description, icon, map, networked));
        }

        internal void Select(CGPhysGameMode mode)
        {
            var entry = modes.Find(item => item.Mode == mode);
            if (entry == null || entry == selected) return;
            Leave(true);
            selected = entry;
            room = Room;
            advertisedHost = null;
            joinedRoomInProgress = false;
            CGPhysGameMode.currentGameMode = mode;
            SyncComputer();
            status = entry.Networked ? "Host a match or join one from this room." : "Ready to start.";
        }

        private bool TransportReady => Room != null && !string.IsNullOrEmpty(LocalId) && PhysNetworking.GameModeTransportReady;
        internal bool CanHost => selected != null && (!selected.Networked || TransportReady &&
            (advertisedHost == null || Time.unscaledTime - lastAdvert > 3f));
        internal bool CanJoin => selected?.Networked == true && TransportReady;
        internal bool CanStart => selected != null && !pendingStart && session == null && !selected.Mode.isGameActive;

        internal void HostMatch()
        {
            if (!CanHost || pendingStart || session != null || selected.Mode.isGameActive) return;
            if (selected.Networked)
            {
                if (selected.Mode is CaptureTheFlag ctf) ctf.ResetMatch();
                host = LocalId;
                session = Guid.NewGuid().ToString("N");
                revision = 0;
            }
            pendingStart = true;
            mapRequested = false;
            status = "Loading arena…";
        }

        internal void JoinMatch()
        {
            if (!CanJoin || session != null) return;
            pendingStart = true;
            lastHostPacket = Time.unscaledTime;
            status = "Waiting for a host in this room…";
        }

        internal void Leave(bool exitArena)
        {
            if (selected == null) return;
            if (session != null && Room == room) Send(IsHost ? "end" : "leave", "");
            bool inArena = selected.Map != null && (ArenaReady || mapRequested && MapManager.Instance?.CanChangeMap == false);
            selected.Mode.ApplyRunning(false);
            if (selected.Mode is CaptureTheFlag ctf) ctf.ResetMatch();
            selected = null;
            CGPhysGameMode.currentGameMode = null;
            session = host = null;
            pendingStart = mapRequested = false;
            joinedRoomInProgress = false;
            appliedRevision = -1;
            status = null;
            RestoreComputer();
            if (exitArena && inArena) MapManager.ExitMap();
        }

        internal void SetRunning(CGPhysGameMode mode, bool running)
        {
            if (selected?.Mode != mode || !IsHost) return;
            if (running && !ArenaReady) return;
            mode.ApplyRunning(running);
            if (!running && session != null)
            {
                Send("end", "");
                session = host = null;
                status = "Match ended.";
            }
        }

        internal void StartSelected(CGPhysGameMode mode)
        {
            if (selected?.Mode == mode && CanStart) HostMatch();
        }

        private bool ArenaReady => selected.Map == null || MapManager.Instance?.CurrentMap?.GetType() == selected.Map;

        private void Update()
        {
            if (selected == null)
            {
                if (TryComputerMode(out var id) && id.StartsWith("GPHYS_", StringComparison.OrdinalIgnoreCase))
                {
                    var entry = modes.Find(item => string.Equals(id, "GPHYS_" + item.Mode.Name, StringComparison.OrdinalIgnoreCase));
                    if (entry != null)
                    {
                        Select(entry.Mode);
                        joinedRoomInProgress = selected != null;
                    }
                }
                return;
            }
            if (selected.Networked && room != Room) { Leave(true); return; }
            if (TryComputerMode(out var current) && computerValue != null && current != computerValue)
            {
                Leave(true);
                return;
            }
            SyncComputer();
            if (pendingStart && (!selected.Networked || session != null))
            {
                if (ArenaReady)
                {
                    pendingStart = false;
                    status = null;
                    if (IsHost) selected.Mode.ApplyRunning(true);
                    nextPacket = 0f;
                }
                else if (!mapRequested && MapManager.Instance?.CanChangeMap == true)
                {
                    var map = MapManager.Maps.FirstOrDefault(item => item.MapType == selected.Map);
                    mapRequested = MapManager.TryOpenMap(map);
                    if (!mapRequested) { Leave(false); status = "The arena could not be opened."; return; }
                }
                else if (mapRequested && MapManager.Instance?.CanChangeMap == true)
                {
                    Leave(false);
                    status = "The arena could not be loaded.";
                    return;
                }
            }
            if (selected.Mode.isGameActive && !ArenaReady) { Leave(false); return; }
            if (selected.Mode.isGameActive) selected.Mode.GameUpdate();
            else selected.Mode.IntermissionUpdate();
            if (!selected.Networked) return;
            if (pendingStart && !IsHost && Time.unscaledTime - lastHostPacket > 8f)
            {
                Leave(true);
                status = "No host responded.";
                return;
            }
            if (session == null) return;
            if (!IsHost && Time.unscaledTime - lastHostPacket > 8f) { Leave(true); status = "Host disconnected."; return; }
            if (Time.unscaledTime < nextPacket) return;
            nextPacket = Time.unscaledTime + .25f;
            if (IsHost)
            {
                var state = selected.Mode is BeTheMonster monster ? monster.WriteState() : selected.Mode is CaptureTheFlag ctf ? ctf.WriteState() : "";
                Send("state", (++revision).ToString() + ":" + (selected.Mode.isGameActive ? "1:" : "0:") + state);
            }
            else if (ArenaReady) Send("ready", selected.Mode is BeTheMonster monster ? monster.ReadyData : selected.Mode is CaptureTheFlag { LocalPlayerUnavailable: true } ? "1" : "");
        }

        internal void Receive(string[] packet)
        {
            if (selected?.Networked != true || room == null || packet[1] != room ||
                packet[2] == LocalId || packet[3] != selected.Mode.Name) return;
            string sender = packet[2], match = packet[4], action = packet[5], data = packet[6];
            if (action == "state")
            {
                if (session == null && !pendingStart)
                {
                    advertisedHost = sender;
                    lastAdvert = Time.unscaledTime;
                    if (joinedRoomInProgress && CanJoin)
                    {
                        JoinMatch();
                        if (session != null || !pendingStart) return;
                    }
                    else
                    {
                        status = "A match is available. Select Join Match.";
                        return;
                    }
                }
                bool yieldHost = IsHost && string.CompareOrdinal(sender, LocalId) < 0;
                if (IsHost && !yieldHost || !yieldHost && session != null && (host != sender || session != match)) return;
                var fields = data.Split(new[] { ':' }, 3);
                if (fields.Length != 3 || !int.TryParse(fields[0], out int version) || !yieldHost && version <= appliedRevision ||
                    fields[1] is not ("0" or "1")) return;
                if (yieldHost)
                {
                    selected.Mode.ApplyRunning(false);
                    if (selected.Mode is CaptureTheFlag prior) prior.ResetMatch();
                    session = null;
                    pendingStart = true;
                }
                if (selected.Mode is CaptureTheFlag ctf && !ctf.ReadState(fields[2])) return;
                if (selected.Mode is BeTheMonster monster && !monster.ReadState(fields[2])) return;
                if (session == null)
                {
                    session = match;
                    host = sender;
                    status = "Loading arena…";
                }
                appliedRevision = version;
                lastHostPacket = Time.unscaledTime;
                if (ArenaReady) selected.Mode.ApplyRunning(fields[1] == "1");
                return;
            }
            if (session != match) return;
            if (action == "end" && sender == host)
            {
                session = null;
                Leave(true);
            }
            else if (IsHost && selected.Mode is CaptureTheFlag ctf)
            {
                if (action == "ready")
                {
                    ctf.Ready(sender, data == "1");
                }
                if (action == "leave") ctf.Remove(sender);
                if (action == "event" && TryDecodeEvent(data, out var parts) && parts[0] == "drop") ctf.Drop(sender);
            }
            if (IsHost && selected.Mode is BeTheMonster monsterMode)
            {
                if (action == "ready") monsterMode.Ready(sender, data == "1");
                if (action == "leave") monsterMode.Remove(sender);
            }
            if (action == "event" && (sender == host || IsHost) && TryDecodeEvent(data, out var arguments))
                selected.Mode.OnNetworkGameModeEvent(arguments[0], sender, arguments.Skip(1).ToArray());
        }

        internal void SendEvent(CGPhysGameMode mode, string action, string[] args)
        {
            if (selected?.Mode != mode || session == null) return;
            var fields = new[] { action }.Concat(args).ToArray();
            Send("event", Convert.ToBase64String(Encoding.UTF8.GetBytes(JsonUtility.ToJson(new EventPayload { Fields = fields }))));
        }

        [Serializable] private sealed class EventPayload { public string[] Fields; }

        private static bool TryDecodeEvent(string data, out string[] fields)
        {
            fields = null;
            try { fields = JsonUtility.FromJson<EventPayload>(Encoding.UTF8.GetString(Convert.FromBase64String(data)))?.Fields; }
            catch (Exception e) when (e is FormatException or ArgumentException) { }
            return fields?.Length is > 0 and <= 32;
        }

        private void Send(string action, string data)
        {
            string sender = LocalId;
            if (room == null || session == null || string.IsNullOrEmpty(sender)) return;
            string mode = selected.Mode.Name;
            if (HostsLocalMonsterRound)
                GhostPlayers.ReceiveHostModePacket(new[] { "gphysmode", room, sender, mode, session, action, data });
            PhysNetworking.SendGameModePacket(room, sender, mode, session, action, data);
        }

        internal bool ReceiveLocalMonsterPacket(NetPlayer ghost, string channel, string match, string action, string data)
        {
            if (!HostsLocalMonsterRound || channel != room || Room != room || match != session ||
                !ReferenceEquals(ghost, GhostPlayers.FindPlayer(ghost.UserId))) return false;
            Receive(new[] { "gphysmode", room, ghost.UserId, selected.Mode.Name, session, action, data });
            return true;
        }

        private static bool TryComputerMode(out string mode)
        {
            mode = GorillaComputer.instance ? GorillaComputer.instance.currentGameMode.Value : null;
            return mode != null;
        }

        private void SyncComputer()
        {
            if (computerValue != null || !TryComputerMode(out var mode)) return;
            if (!mode.StartsWith("GPHYS_", StringComparison.OrdinalIgnoreCase)) stockMode = mode;
            computerValue = "GPHYS_" + selected.Mode.Name;
            if (mode != computerValue) GorillaComputer.instance.currentGameMode.Value = computerValue;
        }

        private void RestoreComputer()
        {
            if (computerValue != null && TryComputerMode(out var mode) && mode == computerValue)
                GorillaComputer.instance.currentGameMode.Value = stockMode ?? "CASUAL";
            computerValue = stockMode = null;
        }

        private void OnDestroy()
        {
            Leave(false);
            if (Instance == this) Instance = null;
        }
    }
}
