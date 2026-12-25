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
using GorillaLocomotion;
using GPhys.Abstracts;
using GPhys.Types.Maps;
using GPhys.Types.Patches;
using UnityEngine;

namespace GPhys.Types.GameModes
{
    public sealed class CaptureTheFlag : CGPhysGameMode
    {
        internal const int ScoreLimit = 3;
        internal static readonly Vector3 RedBase = new(-23f, 0f, 0f);
        internal static readonly Vector3 BlueBase = new(23f, 0f, 0f);
        private const float FlagRadius = 2.1f, ReturnTime = 15f, ReadyTimeout = 3f;
        [Serializable] internal sealed class Member
        {
            public string Id;
            public int Team;
            public Vector3 Position;
            [NonSerialized] public float Seen;
            [NonSerialized] public bool Unavailable;
        }
        [Serializable] internal sealed class Flag
        {
            public string Carrier;
            public Vector3 Position;
            public bool Dropped;
            [NonSerialized] public float ReturnAt;
        }
        [Serializable] internal sealed class State
        {
            public Member[] Players = Array.Empty<Member>();
            public Flag Red = new() { Position = RedBase };
            public Flag Blue = new() { Position = BlueBase };
            public int RedScore, BlueScore, Winner;
        }

        private readonly Dictionary<string, Member> players = new(StringComparer.Ordinal);
        private State state = new();
        private float nextStep;
        private int localTeam;
        private bool dropSent;

        public CaptureTheFlag() : base("CTF") { }
        internal bool LocalPlayerUnavailable => (GTHealth.Instance && GTHealth.Instance.currentHealth <= 0) ||
            (GTPlayer.Instance && GTPlayer.Instance.bodyCollider && GTPlayer.Instance.bodyCollider.transform.position.y < -3f);

        internal string MatchStatus
        {
            get
            {
                string score = $"Red {state.RedScore}   Blue {state.BlueScore}";
                if (state.Winner != 0) return score + (state.Winner == 1 ? "   Red wins" : "   Blue wins");
                if (localTeam == 0 || state.Players.Length < 2) return score + "   Waiting for players";
                return score + (localTeam == 1 ? "   Red team" : "   Blue team") +
                    "   Your flag: " + FlagStatus(localTeam == 1 ? state.Red : state.Blue) +
                    "   Enemy flag: " + FlagStatus(localTeam == 1 ? state.Blue : state.Red);
            }
        }

        private static string FlagStatus(Flag flag) => !string.IsNullOrEmpty(flag.Carrier) ? "Carried" :
            flag.Dropped ? "Dropped" : "Home";

        public override void OnGameStart()
        {
            nextStep = 0f;
            localTeam = 0;
        }

        internal void ResetMatch()
        {
            players.Clear();
            state = new State();
            localTeam = 0;
            dropSent = false;
        }

        internal void Ready(string id, bool unavailable)
        {
            if (!isGameActive) return;
            AddMember(id, Time.unscaledTime);
            if (!players.TryGetValue(id, out var member)) return;
            member.Unavailable = unavailable;
            if (unavailable) Drop(id);
        }

        internal void AddMember(string id, float now)
        {
            if (string.IsNullOrEmpty(id)) return;
            if (players.TryGetValue(id, out var member)) { member.Seen = now; return; }
            if (players.Count >= 24) return;
            int red = players.Values.Count(player => player.Team == 1);
            players[id] = new Member { Id = id, Team = red <= players.Count - red ? 1 : 2, Seen = now };
        }

        internal void Remove(string id)
        {
            Drop(id);
            players.Remove(id);
        }

        internal void Drop(string id)
        {
            DropFlag(state.Red);
            DropFlag(state.Blue);
            void DropFlag(Flag flag)
            {
                if (flag.Carrier != id) return;
                flag.Carrier = null;
                flag.Dropped = true;
                flag.Position.y = .15f;
                flag.ReturnAt = Time.unscaledTime + ReturnTime;
            }
        }

        public override void GameUpdate()
        {
            var manager = GameModeManager.Instance;
            var arena = MapManager.Instance?.CurrentMap as CaptureTheFlagArena;
            var network = NetworkSystem.Instance;
            string local = network?.LocalPlayer?.UserId;
            if (arena == null || string.IsNullOrEmpty(local)) return;
            if (manager.IsHost && Time.unscaledTime >= nextStep)
            {
                float now = Time.unscaledTime;
                nextStep = now + .1f;
                AddMember(local, now);
                foreach (var member in players.Values.ToArray())
                {
                    if (now - member.Seen > ReadyTimeout) { Remove(member.Id); continue; }
                    var position = PlayerPosition(member.Id, local);
                    if (position.HasValue) member.Position = position.Value;
                    else if (member.Id == local) Drop(member.Id);
                    if (!arena.Contains(member.Position)) Drop(member.Id);
                }
                Advance(now, id => !players[id].Unavailable && PlayerPosition(id, local).HasValue);
            }

            int assigned = state.Players.FirstOrDefault(member => member.Id == local)?.Team ?? 0;
            if (assigned != 0 && localTeam != assigned)
            {
                localTeam = assigned;
                TeleportPatch.TeleportGTPlayer(CaptureTheFlagArena.TeamSpawn(localTeam), true);
            }
            bool dead = GTHealth.Instance && GTHealth.Instance.currentHealth <= 0;
            bool fell = GTPlayer.Instance && GTPlayer.Instance.bodyCollider &&
                GTPlayer.Instance.bodyCollider.transform.position.y < -3f;
            if ((dead || fell) && !dropSent)
            {
                dropSent = true;
                if (manager.IsHost) Drop(local);
                else BroadcastGameModeEvent("drop");
                if (fell && localTeam != 0) TeleportPatch.TeleportGTPlayer(CaptureTheFlagArena.TeamSpawn(localTeam), true);
            }
            else if (!dead && !fell) dropSent = false;
            arena.DrawFlags(state, MatchStatus);
        }

        private static Vector3? PlayerPosition(string id, string local)
        {
            if (id == local)
            {
                if (GTHealth.Instance && GTHealth.Instance.currentHealth <= 0) return null;
                if (GTPlayer.Instance && GTPlayer.Instance.bodyCollider) return GTPlayer.Instance.bodyCollider.bounds.center;
                return Camera.main ? Camera.main.transform.position : null;
            }
            var member = Array.Find(NetworkSystem.Instance?.AllNetPlayers ?? Array.Empty<NetPlayer>(), player => player?.UserId == id);
            if (member == null) return GPhys.Types.Networking.GhostPlayers.HeadPosition(id);
            var rig = GorillaGameManager.StaticFindRigForPlayer(member);
            return rig && rig.isActiveAndEnabled && rig.headMesh ? rig.headMesh.transform.position : null;
        }

        internal void Advance(float now, Func<string, bool> present)
        {
            state.Players = players.Values.OrderBy(member => member.Id, StringComparer.Ordinal).ToArray();
            if (state.Winner != 0) return;
            TickFlag(state.Red, RedBase);
            TickFlag(state.Blue, BlueBase);
            if (players.Values.Select(player => player.Team).Distinct().Count() < 2) return;

            foreach (var member in state.Players)
            {
                if (!present(member.Id) || !CaptureTheFlagArena.IsInBounds(member.Position)) continue;
                var own = member.Team == 1 ? state.Red : state.Blue;
                var opponent = member.Team == 1 ? state.Blue : state.Red;
                var home = member.Team == 1 ? RedBase : BlueBase;
                if (own.Dropped && IsNear(member.Position, own.Position)) ReturnFlag(own, home);
                if (opponent.Carrier == member.Id && !own.Dropped && string.IsNullOrEmpty(own.Carrier) &&
                    IsNear(member.Position, home))
                {
                    ReturnFlag(opponent, member.Team == 1 ? BlueBase : RedBase);
                    int score = member.Team == 1 ? ++state.RedScore : ++state.BlueScore;
                    if (score == ScoreLimit) { state.Winner = member.Team; break; }
                }
                else if (string.IsNullOrEmpty(opponent.Carrier) && IsNear(member.Position, opponent.Position))
                {
                    opponent.Carrier = member.Id;
                    opponent.Dropped = false;
                    opponent.Position = member.Position;
                }
            }

            void TickFlag(Flag flag, Vector3 home)
            {
                if (!string.IsNullOrEmpty(flag.Carrier))
                {
                    if (!players.TryGetValue(flag.Carrier, out var carrier) || !present(carrier.Id) ||
                        !CaptureTheFlagArena.IsInBounds(carrier.Position)) ReturnFlag(flag, home);
                    else flag.Position = carrier.Position;
                }
                if (flag.Dropped && (now >= flag.ReturnAt || !CaptureTheFlagArena.IsInBounds(flag.Position)))
                    ReturnFlag(flag, home);
            }
        }

        private static bool IsNear(Vector3 position, Vector3 flag)
        {
            Vector3 delta = position - flag;
            return Mathf.Abs(delta.y) <= 3f && delta.x * delta.x + delta.z * delta.z <= FlagRadius * FlagRadius;
        }

        private static void ReturnFlag(Flag flag, Vector3 origin)
        {
            flag.Carrier = null;
            flag.Dropped = false;
            flag.Position = origin;
        }

        internal string WriteState() => Convert.ToBase64String(Encoding.UTF8.GetBytes(JsonUtility.ToJson(state)));

        internal bool ReadState(string data)
        {
            try
            {
                var snapshot = JsonUtility.FromJson<State>(Encoding.UTF8.GetString(Convert.FromBase64String(data)));
                if (snapshot?.Red == null || snapshot.Blue == null || snapshot.Players == null ||
                    snapshot.Players.Length > 24 || snapshot.RedScore is < 0 or > ScoreLimit ||
                    snapshot.BlueScore is < 0 or > ScoreLimit || snapshot.Winner is < 0 or > 2 ||
                    snapshot.Players.Any(player => player == null || string.IsNullOrWhiteSpace(player.Id) ||
                        player.Id.Length > 128 || player.Team is not (1 or 2))) return false;
                state = snapshot;
                return true;
            }
            catch (Exception error) when (error is FormatException or ArgumentException) { return false; }
        }

        internal State MatchState => state;
    }
}
