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
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using GPhys.Abstracts;
using GPhys.PhysNetwork;
using GPhys.Types.Maps;
using GPhys.Types.Maps.Source;
using GPhys.Types.Monster;
using GPhys.Types.Networking;
using GPhys.Types.Patches;
using GorillaLocomotion;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

namespace GPhys.Types.GameModes
{
    public sealed class BeTheMonster : CGPhysGameMode
    {
        internal const string ChainsawChoice = "chainsaw";
        internal enum Phase { Lobby, Voting, ChooseMonster, Hunt, Results }
        [Serializable] internal sealed class Member
        {
            public string Id;
            public int Vote = -1;
            public bool Alive = true, Loaded;
            [NonSerialized] internal float LastSeen;
        }
        [Serializable] internal sealed class Round
        {
            public Phase Phase;
            public int Map = -1;
            public string Monster, MonsterOwner, ObjectId, Result;
            public List<Member> Members = new();
            [NonSerialized] internal Dictionary<string, int> MonsterTurns;
            internal bool UsesChainsaw => ObjectId == ChainsawChoice;
        }

        internal static readonly string[] MapNames = { "Facility", "Meat Caves", "Backrooms" };
        private static readonly Type[] Arenas = { typeof(MonsterFacilityArena), typeof(MonsterMeatCavesArena), typeof(MonsterBackroomsArena) };
        internal static Type ArenaType(int map) => map >= 0 && map < Arenas.Length ? Arenas[map] : null;
        private Round round = new();
        private const float HumanChoiceTime = 20f;
        private readonly Dictionary<string, int> monsterTurns = new(StringComparer.Ordinal);
        private float deadline, nextRequest;
        private float autoPickAt = -1f, nextAutoSpawn;
        private int requestedMap = -1;
        private int pendingVote = -1;
        private GNPC monster;
        private ChainsawMonster chainsaw;
        private bool positioned, enteredArena, ending, localWasAlive, reportedDefeat, arenaOpenedForSelection, waitingInLobby;
        private string observedMonster;
        private string selectionError;
        internal static BeTheMonster Active => CGPhysGameMode.currentGameMode is BeTheMonster mode && mode.isGameActive ? mode : null;
        private static string Local => NetworkSystem.Instance?.LocalPlayer?.UserId;
        private bool Host => GameModeManager.Instance?.IsHost == true;
        private Member LocalMember => round.Members.Find(member => member.Id == Local);
        private bool ArenaReady => round.Map >= 0 && MapManager.Instance?.CanChangeMap == true &&
            MapManager.Instance.CurrentMap?.GetType() == Arenas[round.Map];
        internal bool CanVote => round.Phase == Phase.Voting && LocalMember != null;
        internal bool CanChoose => round.Phase == Phase.ChooseMonster && round.Monster == Local && ArenaReady &&
            LocalMember is { Alive: true } && string.IsNullOrEmpty(round.ObjectId) && !monster && !chainsaw;
        internal bool LocalChainsawChosen => chainsaw && !chainsaw.Leaving;
        internal bool InRound => round.Phase is Phase.ChooseMonster or Phase.Hunt;
        internal bool LocalWaiting => waitingInLobby || reportedDefeat || round.Phase == Phase.Hunt && LocalMember is { Alive: false };
        internal string MonsterId => round.Monster;
        internal string MonsterOwnerId => string.IsNullOrEmpty(round.MonsterOwner) ? round.Monster : round.MonsterOwner;
        internal string MonsterObjectId => round.ObjectId;
        internal GNPC LocalMonster => monster;
        internal string Status => round.Phase switch
        {
            Phase.Lobby => $"Waiting for players ({round.Members.Count}/2)",
            Phase.Voting => "Vote for an arena",
            Phase.ChooseMonster when !ArenaReady => $"Loading {MapNames[round.Map]}…",
            Phase.ChooseMonster when CanChoose => selectionError ??
                $"Choose your monster. Pitdrone in {(autoPickAt < 0 ? (int)HumanChoiceTime : Mathf.Max(0, Mathf.CeilToInt(autoPickAt - Time.unscaledTime)))}s.",
            Phase.ChooseMonster when string.IsNullOrEmpty(round.ObjectId) => "Waiting for the monster to spawn.",
            Phase.ChooseMonster when !round.Members.Exists(member => member.Id == round.Monster && member.Loaded) =>
                "The monster spawned. Waiting for it to be ready.",
            Phase.ChooseMonster => "The monster is ready. Waiting for players to enter.",
            Phase.Hunt when LocalWaiting => "Eliminated. Waiting in the lobby for the round to finish.",
            Phase.Hunt => Local == round.Monster ? "Hunt the survivors" : "Survive or defeat the monster",
            Phase.Results => round.Result ?? "Round ended",
            _ => ""
        };

        public BeTheMonster() : base("BETHEMONSTER") { }

        internal static bool IsMonsterOption(Plugin.GPhysObject item) => item?.Prefab && item.SpawnFunc != null &&
            item.Info?.ObjectType is "Alien" or "Allies" or "Black Ops" or "Combine" or "HECU" or "Nextbots" or "Race-X" or "Xen" &&
            (item.Prefab.GetComponent<NavMeshAgent>() ||
            item.Info.NickName is "Headcrab" or "Fast Headcrab" or "Poison Headcrab" or "Baby Headcrab" or "Roach") &&
            NpcPossession.GetMovement(item.Prefab.GetComponent<GNPC>() is GNPC npc ? npc.GetType() : null) == NpcPossession.Movement.Ground &&
            !item.Prefab.name.Contains("gunship", StringComparison.OrdinalIgnoreCase) &&
            !item.Prefab.name.Contains("chopper", StringComparison.OrdinalIgnoreCase);
        internal static IEnumerable<Plugin.GPhysObject> Options => (Plugin.Instance?.allPrefabs ??
            Enumerable.Empty<Plugin.GPhysObject>()).Where(IsMonsterOption);

        internal void Vote(int map)
        {
            if (!CanVote || map is < 0 or > 2) return;
            pendingVote = map;
            if (Host) SetVote(Local, map);
            else BroadcastGameModeEvent("vote", map.ToString());
        }

        private void SetVote(string id, int map)
        {
            if (round.Phase != Phase.Voting || map is < 0 or > 2) return;
            var member = round.Members.Find(item => item.Id == id);
            if (member != null) member.Vote = map;
        }

        internal void Choose(Plugin.GPhysObject item)
        {
            if (!CanChoose || !IsMonsterOption(item)) return;
            if (!TryFindMonsterFloor(out var floor))
            {
                ReportSelectionError("No walkable surface was found near the monster spawn.");
                return;
            }
            var obj = item.SpawnFunc(floor.position, Quaternion.Euler(0, 180, 0));
            if (!obj)
            {
                ReportSelectionError("The selected NPC could not spawn. Choose another monster.");
                return;
            }
            var npc = obj.GetComponent<GNPC>();
            if (!npc || NpcPossession.GetMovement(npc.GetType()) != NpcPossession.Movement.Ground)
            {
                Destroy(obj);
                ReportSelectionError("The selected NPC cannot play as the monster. Choose another.");
                return;
            }
            PlaceMonster(npc, floor.position);
            TryControlMonster(npc);
        }

        internal void ChooseChainsaw()
        {
            if (!CanChoose || !GTPlayer.Instance || !positioned) return;
            if (!TryFindMonsterFloor(out var floor))
            {
                ReportSelectionError("No walkable surface was found near the monster spawn.");
                return;
            }
            chainsaw = ChainsawMonster.BeginRound(VRRig.LocalRig);
            if (!chainsaw)
            {
                ReportSelectionError("The chainsaw monster could not load. Choose another monster.");
                return;
            }
            TeleportPatch.TeleportGTPlayer(floor.position + Vector3.up * 1.6f, true);
            AnnounceMonster(ChainsawChoice);
        }

        private void AnnounceMonster(string choice)
        {
            observedMonster = choice;
            selectionError = null;
            if (Host) AcceptMonster(Local, choice);
            else BroadcastGameModeEvent("monster", choice);
        }

        private bool TryControlMonster(GNPC npc)
        {
            monster = npc;
            string id = RegisterMonster(npc);
            if (!monster.TryPossess())
            {
                RemoveLocalMonster();
                ReportSelectionError("Could not take control of that NPC. Choose another monster.");
                return false;
            }
            AnnounceMonster(id);
            return true;
        }

        private void AutoPickPitdrone(float now)
        {
            if (autoPickAt < 0) autoPickAt = now + HumanChoiceTime;
            if (now < autoPickAt || now < nextAutoSpawn) return;
            nextAutoSpawn = now + 1f;
            var pitdrone = SpawnRoundPitdrone(out string failure);
            if (!pitdrone) { ReportSelectionError(failure); return; }
            if (TryControlMonster(pitdrone))
                Log.Info("[GPhys Be The Monster] The player did not choose an NPC. Selected Pitdrone.");
        }

        internal static GNPC SpawnRoundPitdrone(out string failure)
        {
            var plugin = Plugin.Instance;
            if (!plugin || !plugin.PitdronePrefab)
            {
                failure = "The Pitdrone prefab is unavailable.";
                return null;
            }
            if (!TryFindMonsterFloor(out var floor))
            {
                failure = "No walkable surface was found near the monster spawn.";
                return null;
            }
            var npc = plugin.SpawnPitdrone(floor.position, Quaternion.Euler(0, 180, 0));
            if (!npc) { failure = "The Pitdrone could not spawn."; return null; }
            PlaceMonster(npc, floor.position);
            failure = null;
            return npc;
        }

        internal static bool TryFindMonsterFloor(out NavMeshHit floor)
        {
            var spawn = MonsterArena.MonsterSpawn;
            var filter = GhostMotion.GroundNavigation;
            return NavMesh.SamplePosition(spawn, out floor, 5f, filter) ||
                NavMesh.SamplePosition(spawn, out floor, 25f, filter) ||
                GhostMotion.TryRandomNavPoint(NavMesh.CalculateTriangulation(), out floor);
        }

        internal static void PlaceMonster(GNPC npc, Vector3 floor)
        {
            if (!npc.TryGetComponent<NavMeshAgent>(out var agent) ||
                !NavMesh.SamplePosition(floor, out var nav, 5f,
                    new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask })) return;
            npc.transform.position = nav.position + Vector3.up * agent.baseOffset;
            agent.enabled = true;
            if (agent.isActiveAndEnabled) agent.Warp(npc.transform.position);
        }

        internal static string RegisterMonster(GNPC npc)
        {
            PhysNetworking.SetObjectOwnership(npc.gameObject, true).MonsterMatchObject = true;
            return PhysNetworking.EnsureSpawnId(npc.gameObject);
        }

        private void ReportSelectionError(string message)
        {
            if (selectionError == message) return;
            selectionError = message;
            Log.Warn($"[GPhys Be The Monster] {message}");
        }

        public override void GameUpdate()
        {
            if (Host)
            {
                Ready(Local, LocalReady);
                TickHost();
            }
            if (round.Phase == Phase.Voting && !Host && pendingVote >= 0 && LocalMember?.Vote != pendingVote && Time.unscaledTime >= nextRequest)
            {
                nextRequest = Time.unscaledTime + .5f;
                BroadcastGameModeEvent("vote", pendingVote.ToString());
            }
            if (round.Phase == Phase.Hunt && LocalMember is { Alive: true })
            {
                if (ArenaReady && localWasAlive && !LocalReady) ReportLocalDefeat();
                if (reportedDefeat && Time.unscaledTime >= nextRequest)
                {
                    nextRequest = Time.unscaledTime + .35f;
                    if (Host) Eliminate(Local);
                    else BroadcastGameModeEvent("out");
                }
            }
            if (round.Phase == Phase.Hunt && LocalWaiting)
            {
                RemoveLocalMonster();
                ReturnToLobby(keepArena: Host && GhostPlayers.Count > 0);
                return;
            }
            if (!InRound)
            {
                RemoveLocalMonster();
                if (round.Phase == Phase.Results && round.ObjectId != null && !round.UsesChainsaw)
                    PhysNetworking.RemoveMonsterReplica(round.ObjectId, MonsterOwnerId);
                if (round.Phase == Phase.Results && (enteredArena || positioned || LocalWaiting))
                    ReturnToLobby(keepArena: false);
                return;
            }
            if (!ArenaReady)
            {
                if (requestedMap != round.Map && MapManager.Instance?.CanChangeMap == true)
                {
                    var map = MapManager.Maps.FirstOrDefault(item => item.MapType == Arenas[round.Map]);
                    enteredArena = MapManager.TryOpenMap(map);
                    if (enteredArena) requestedMap = round.Map;
                }
                return;
            }
            if (!positioned && LocalMember != null && GTPlayer.Instance)
            {
                positioned = true;
                if (GTHealth.Instance) GTHealth.Instance.SetHealth(GTHealth.Instance.maxHealth);
                TeleportPatch.TeleportGTPlayer(MonsterArena.SurvivorSpawn(round.Members.IndexOf(LocalMember)), true);
            }
            if (positioned && CanChoose) AutoPickPitdrone(Time.unscaledTime);
            if (round.Phase == Phase.ChooseMonster && (monster || LocalChainsawChosen) && !Host && Time.unscaledTime >= nextRequest)
            {
                nextRequest = Time.unscaledTime + .5f;
                BroadcastGameModeEvent("monster", observedMonster);
            }
            localWasAlive |= LocalReady && round.Phase == Phase.Hunt;
        }

        private void ReturnToLobby(bool keepArena)
        {
            var maps = MapManager.Instance;
            if (maps?.CanChangeMap != true) return;
            if (maps.CurrentMap is MonsterArena)
            {
                if (keepArena)
                {
                    if (waitingInLobby || !maps.ShowOriginalMapWhileMonsterArenaRuns()) return;
                }
                else MapManager.ExitMap();
            }
            if (waitingInLobby) return;
            waitingInLobby = true;
            if (GTHealth.Instance)
            {
                GTHealth.Instance.SetHealth(GTHealth.Instance.maxHealth);
                GTHealth.Instance.currentShield = GTHealth.Instance.maxShield;
                if (VRGUI.Instance) VRGUI.Instance.UpdateShield(GTHealth.Instance.currentShield);
            }
        }

        internal bool AcceptsMonsterReplica(string owner, string id) =>
            InRound && ArenaReady && !round.UsesChainsaw && MonsterOwnerId == owner && round.ObjectId == id;

        internal bool AcceptsChainsawRig(string player) =>
            InRound && round.UsesChainsaw && ArenaReady && round.Monster == player;

        internal bool LocalChainsawCanAttack =>
            LocalChainsawChosen && !LocalWaiting && round.Phase == Phase.Hunt && AcceptsChainsawRig(Local);

        internal bool CanChainsawHit(string attacker, string victim) =>
            CanDamage(attacker, victim, ChainsawChoice, false) && CanTarget(victim);

        internal bool CanChainsawHitGhost(string attacker, string victim) =>
            CanDamage(attacker, victim, ChainsawChoice, false);

        internal bool AllowsPossession(GNPC npc) => !InRound || npc == monster;

        internal bool AllowsGhostMonsterAttacks(GNPC npc) => round.Phase == Phase.Hunt && ArenaReady &&
            round.ObjectId != null && PhysNetworking.SpawnedObjectAndIDs.TryGetValue(npc.gameObject, out var id) && id == round.ObjectId;

        internal void PossessionEnded(GNPC npc)
        {
            if (npc && npc == monster && round.Phase == Phase.Hunt) ReportLocalDefeat();
        }
        internal bool ReportLocalDefeat()
        {
            if (LocalWaiting) return true;
            if (round.Phase != Phase.Hunt || LocalMember is not { Alive: true }) return false;
            reportedDefeat = true;
            return true;
        }

        private bool HasPlayerHealth => GTHealth.Instance && GTHealth.Instance.currentHealth > 0f;
        private bool LocalReady => !LocalWaiting && ArenaReady && (Local != round.Monster ? HasPlayerHealth :
            LocalChainsawChosen ? HasPlayerHealth : monster && !monster.IsDead && NpcPossession.Controls(monster));

        internal string ReadyData => LocalReady ? "1" : "";
        internal void Ready(string id, bool loaded)
        {
            if (string.IsNullOrEmpty(id)) return;
            var member = round.Members.Find(item => item.Id == id);
            if (member == null && (round.Phase is Phase.Lobby or Phase.Voting) && round.Members.Count < 16)
            {
                member = new Member { Id = id };
                round.Members.Add(member);
            }
            if (member == null) return;
            member.LastSeen = Time.unscaledTime;
            member.Loaded = loaded;
        }

        internal void Remove(string id)
        {
            if (InRound) Eliminate(id);
            else round.Members.RemoveAll(item => item.Id == id);
        }

        private void TickHost()
        {
            float now = Time.unscaledTime;
            if (round.Phase != Phase.ChooseMonster)
                foreach (var member in round.Members.Where(item => now - item.LastSeen > 8f).ToArray()) Remove(member.Id);
            switch (round.Phase)
            {
                case Phase.Lobby when round.Members.Count >= 2:
                    round.Phase = Phase.Voting;
                    deadline = now + 15f;
                    break;
                case Phase.Voting when round.Members.Count < 2:
                    round.Phase = Phase.Lobby;
                    break;
                case Phase.Voting when now >= deadline || round.Members.All(item => item.Vote >= 0):
                    round.MonsterTurns = monsterTurns;
                    LockVote(round, max => UnityEngine.Random.Range(0, max));
                    arenaOpenedForSelection = false;
                    selectionError = null;
                    string chosen = round.Monster == Local ? "the local player" :
                        GhostPlayers.FindPlayer(round.Monster)?.NickName ?? "a remote player";
                    Log.Info($"[GPhys Be The Monster] {chosen} will play the monster in {MapNames[round.Map]}.");
                    deadline = now + 65f;
                    break;
                case Phase.ChooseMonster:
                    AdvanceMonsterSetup(now);
                    break;
                case Phase.Hunt when now >= deadline:
                    EndRound("The survivors win");
                    break;
            }
        }

        private void AdvanceMonsterSetup(float now)
        {
            if (!ArenaReady)
            {
                if (now >= deadline) EndSetup("The arena did not finish loading.");
                return;
            }
            if (!arenaOpenedForSelection)
            {
                arenaOpenedForSelection = true;
                deadline = now + 65f;
            }
            var chosen = round.Members.Find(member => member.Id == round.Monster);
            if (chosen == null || !chosen.Alive)
            {
                EndSetup("The selected monster left the match.");
                return;
            }

            if (GameModeManager.Instance?.HostedMonsterSession is { } session &&
                GhostPlayers.FindGhost(chosen.Id) is { } ghost)
            {
                round.ObjectId = GhostRounds.PrepareHostedMonster(ghost, session, round, now);
                round.MonsterOwner = Local;
                chosen.Loaded = round.ObjectId != null;
                chosen.LastSeen = now;
            }
            bool expired = now >= deadline;
            bool spawned = !string.IsNullOrEmpty(round.ObjectId);
            bool survivorReady = round.Members.Exists(member => member != chosen && member.Alive && member.Loaded);
            if (spawned && chosen.Loaded && survivorReady &&
                (expired || round.Members.TrueForAll(member => !member.Alive || member.Loaded)))
            {
                foreach (var member in round.Members)
                    if (!member.Loaded) member.Alive = false;
                round.Phase = Phase.Hunt;
                deadline = now + 180f;
                return;
            }
            if (expired)
                EndSetup(!spawned ? "The monster could not spawn before the round started." :
                    !chosen.Loaded ? "The monster spawned but did not become ready." : "No survivors were ready to start.");
        }

        private void EndSetup(string reason)
        {
            Log.Warn($"[GPhys Be The Monster] {reason} Arena ready: {ArenaReady}. Ready players: " +
                $"{round.Members.Count(member => member.Loaded)}/{round.Members.Count}.");
            EndRound(reason);
        }

        internal static void LockVote(Round state, Func<int, int> random)
        {
            var scores = Enumerable.Range(0, MapNames.Length)
                .Select(map => state.Members.Count(member => member.Vote == map)).ToArray();
            var tied = Enumerable.Range(0, scores.Length).Where(map => scores[map] == scores.Max()).ToArray();
            state.Map = tied[random(tied.Length)];
            var turns = state.MonsterTurns ??= new Dictionary<string, int>(StringComparer.Ordinal);
            int Turns(Member member) => turns.TryGetValue(member.Id, out int count) ? count : 0;
            int fewest = state.Members.Min(Turns);
            var candidates = state.Members.Where(member => Turns(member) == fewest).ToArray();
            state.Monster = candidates[random(candidates.Length)].Id;
            state.MonsterOwner = null;
            turns[state.Monster] = fewest + 1;
            state.Phase = Phase.ChooseMonster;
        }

        private void AcceptMonster(string sender, string id)
        {
            if (sender != round.Monster || round.Phase != Phase.ChooseMonster || !string.IsNullOrEmpty(round.ObjectId) ||
                !round.Members.Exists(member => member.Id == sender && member.Alive)) return;
            if (id == ChainsawChoice ? GhostPlayers.FindGhost(sender) == null :
                id != null && id.StartsWith("created_obj_", StringComparison.Ordinal) && Guid.TryParseExact(id.Substring(12), "N", out _))
                round.ObjectId = id;
        }

        private void Eliminate(string id)
        {
            var member = round.Members.Find(item => item.Id == id);
            if (member == null || !member.Alive || !InRound) return;
            member.Alive = false;
            if (id == round.Monster) EndRound("The survivors win");
            else if (!round.Members.Any(item => item.Alive && item.Id != round.Monster)) EndRound("The monster wins");
        }

        private void EndRound(string result)
        {
            round.Phase = Phase.Results;
            round.Result = result;
        }

        public override void OnNetworkGameModeEvent(string action, string senderId, params string[] args)
        {
            if (!Host) return;
            if (action == "vote" && args.Length == 1 && int.TryParse(args[0], out int map)) SetVote(senderId, map);
            if (action == "monster" && args.Length == 1) AcceptMonster(senderId, args[0]);
            if (action == "out" && round.Phase == Phase.Hunt) Eliminate(senderId);
        }

        internal bool CanTransportDamage(string sender, string target, string objectId, bool toMonster)
        {
            if (toMonster && target == MonsterOwnerId) target = round.Monster;
            if (!toMonster && sender == MonsterOwnerId) sender = round.Monster;
            return CanDamage(sender, target, objectId, toMonster);
        }

        internal bool CanTarget(string member) => member != round.Monster &&
            round.Members.Exists(candidate => candidate.Id == member && candidate.Alive && candidate.Loaded);

        internal bool CanDamage(string sender, string target, string objectId, bool toMonster)
        {
            if (round.Phase != Phase.Hunt || !ArenaReady || round.ObjectId != objectId) return false;
            if (!round.Members.Exists(member => member.Id == sender && member.Alive) ||
                !round.Members.Exists(member => member.Id == target && member.Alive)) return false;
            return toMonster ? target == round.Monster && sender != round.Monster : sender == round.Monster && target != round.Monster;
        }

        internal string WriteState() => Convert.ToBase64String(Encoding.UTF8.GetBytes(JsonUtility.ToJson(round)));
        internal bool ReadState(string data)
        {
            Round candidate;
            try { candidate = JsonUtility.FromJson<Round>(Encoding.UTF8.GetString(Convert.FromBase64String(data))); }
            catch (Exception e) when (e is ArgumentException or FormatException) { return false; }
            if (candidate?.Members == null || candidate.Members.Count > 16 || candidate.Map is < -1 or > 2 || candidate.MonsterOwner?.Length > 128 ||
                !Enum.IsDefined(typeof(Phase), candidate.Phase) ||
                candidate.Members.Any(member => member == null || string.IsNullOrEmpty(member.Id) || member.Id.Length > 128) ||
                candidate.Members.Select(member => member.Id).Distinct().Count() != candidate.Members.Count ||
                (candidate.Phase is Phase.ChooseMonster or Phase.Hunt) &&
                (candidate.Map < 0 || !candidate.Members.Exists(member => member.Id == candidate.Monster))) return false;
            round = candidate;
            return true;
        }

        internal void ResetMatch()
        {
            if (ending) return;
            ending = true;
            RemoveLocalMonster();
            bool closeArena = (enteredArena || waitingInLobby) && MapManager.Instance?.CurrentMap is MonsterArena;
            round = new Round();
            requestedMap = pendingVote = -1;
            autoPickAt = -1f;
            nextAutoSpawn = 0f;
            positioned = localWasAlive = reportedDefeat = arenaOpenedForSelection = waitingInLobby = false;
            selectionError = null;
            if (closeArena) MapManager.ExitMap();
            enteredArena = ending = false;
        }

        private void RemoveLocalMonster()
        {
            if (monster)
            {
                if (NpcPossession.Controls(monster)) NpcPossession.Active.Release();
                PhysNetworking.DespawnPossessed(monster);
                Destroy(monster.gameObject);
            }
            else if (observedMonster != null && observedMonster != ChainsawChoice) PhysNetworking.DespawnPossessed(observedMonster);
            if (chainsaw) chainsaw.Leave();
            chainsaw = null;
            monster = null;
            observedMonster = null;
        }

        public override void OnGameEnd() => ResetMatch();
    }

    public abstract class MonsterArena : GMap
    {
        internal const string AssetsBundle = "bethemonster", ScenesBundle = "bethemonsterscenes";

        protected abstract int Layout { get; }
        private protected abstract MonsterMap CreateBuilder(GameObject root);

        private MonsterMapData data;
        private MonsterMapAmbient ambient;
        private MonsterArenaRigLighting rigLighting;
        private MonsterArenaDressing dressing;
        private NavMeshDataInstance navigation;
        private readonly List<Object> owned = new();
        private readonly List<GameObject> props = new();
        private GameObject mapRoot;
        private (bool Enabled, FogMode Mode, Color Color, float Start, float End) savedFog;
        private (AmbientMode Mode, Color Sky, Color Equator, Color Ground, Color Flat, float Intensity, SphericalHarmonicsL2 Probe,
            DefaultReflectionMode Reflection, Texture Custom, float ReflectionIntensity) savedEnvironment;

        private static Shader MonitorShader()
        {
            var shader = Assets ? Assets.LoadAsset<Shader>("SecurityMonitor") : null;
            return shader && shader.isSupported ? shader : Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Texture");
        }

        private static MonsterArena Current => MapManager.Instance?.CurrentMap as MonsterArena;
        internal static Vector3 MonsterSpawn => Current?.data?.MonsterSpawn ?? new Vector3(0, .15f, 0);
        internal static Vector3 SurvivorSpawn(int index) => Current?.data?.Survivor(index) ?? Vector3.up * 1.6f;

        internal override bool HasOwnNavigation => true;
        public override string RoomSceneName => "gp_monster_" + Layout;
        public override string RoomSceneNameTrimmed => RoomSceneName;
        public override string RoomDisplayName => BeTheMonster.MapNames[Layout];
        protected override bool CanSuspendRoom => false;
        protected override Vector3 GetSpawnPosition(Scene scene) => data?.Survivor(0) ?? Vector3.up * 1.6f;

        private static AssetBundle Assets => Plugin.Instance?.MonsterBundle;
        private bool Baked => Assets && Application.CanStreamedLevelBeLoaded(RoomSceneName);

        protected override Task<Scene> LoadSceneAsync() =>
            Baked ? base.LoadSceneAsync() : Task.FromResult(SceneManager.CreateScene(RoomSceneName));

        protected override async Task PrepareSceneAsync(Scene scene, Action<string> reportStatus)
        {
            var surface = SourceHdr.LoadSurfaceShader();
            if (!surface || !surface.isSupported)
                throw new InvalidOperationException($"SourceSurface is unavailable, so {RoomDisplayName} cannot be shown.");

            NavMeshData navMesh;
            GameObject root;
            if (Baked && scene.rootCount > 0)
            {
                root = scene.GetRootGameObjects()[0];
                BindArenaSurface(root, surface);
                reportStatus?.Invoke($"Preparing {RoomDisplayName}");
                var bytes = Assets.LoadAsset<TextAsset>(RoomSceneName + "_data");
                navMesh = Assets.LoadAsset<NavMeshData>(RoomSceneName);
                if (!bytes || !navMesh) throw new InvalidOperationException($"The {AssetsBundle} bundle is missing data for {RoomDisplayName}.");
                data = MonsterMapData.Read(bytes.bytes);
                MonsterMapLights.Create(root, data.Lights);
                ambient = root.AddComponent<MonsterMapAmbient>();
                ambient.Initialize(data.Grid);
                owned.AddRange(MonsterMapGlows.Create(root.transform, surface, data.Glows));
            }
            else
            {
                root = new GameObject(RoomDisplayName);
                SceneManager.MoveGameObjectToScene(root, scene);
                reportStatus?.Invoke($"Building {RoomDisplayName}");
                var map = CreateBuilder(root);
                var build = map.Build(MapStage.Finished, surface, name => Plugin.Instance?.LoadAsset<GameObject>(name));
                while (build.MoveNext()) await Task.Yield();
                reportStatus?.Invoke($"Preparing {RoomDisplayName} navigation");
                navMesh = map.BakeNavigation();
                data = MonsterMapData.From(map);
                ambient = map.Ambient;
            }
            MapObjectParent = root;
            mapRoot = root;
            foreach (var collider in root.GetComponentsInChildren<Collider>())
                if (!collider.isTrigger && !collider.GetComponent<GorillaSurfaceOverride>())
                    collider.gameObject.AddComponent<GorillaSurfaceOverride>().overrideIndex = 0;

            navigation = PathFinder.RegisterMapNavigation(navMesh);
            savedFog = (RenderSettings.fog, RenderSettings.fogMode, RenderSettings.fogColor, RenderSettings.fogStartDistance, RenderSettings.fogEndDistance);
            savedEnvironment = (RenderSettings.ambientMode, RenderSettings.ambientSkyColor, RenderSettings.ambientEquatorColor,
                RenderSettings.ambientGroundColor, RenderSettings.ambientLight, RenderSettings.ambientIntensity, RenderSettings.ambientProbe,
                RenderSettings.defaultReflectionMode, RenderSettings.customReflectionTexture, RenderSettings.reflectionIntensity);
            rigLighting = root.AddComponent<MonsterArenaRigLighting>();
            rigLighting.Ambient = ambient;
            rigLighting.Props = props;
        }

        private void ApplyEnvironment()
        {
            if (data?.Grid is { } grid && grid.Cube.Length >= 6)
            {
                Color sky = Color.black, equator = Color.black, ground = Color.black;
                int count = 0;
                for (int i = 0; i + 5 < grid.Cube.Length; i += 6)
                {
                    float total = 0;
                    for (int f = 0; f < 6; f++) total += grid.Cube[i + f].maxColorComponent;
                    if (total < .001f) continue;
                    sky += grid.Cube[i + 4];
                    ground += grid.Cube[i + 5];
                    equator += (grid.Cube[i] + grid.Cube[i + 1] + grid.Cube[i + 2] + grid.Cube[i + 3]) * .25f;
                    count++;
                }
                if (count > 0)
                {
                    bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
                    Color Shown(Color c) { c /= count; c.a = 1; return linear ? c.gamma : c; }
                    RenderSettings.ambientMode = AmbientMode.Trilight;
                    RenderSettings.ambientIntensity = 1;
                    RenderSettings.ambientSkyColor = Shown(sky);
                    RenderSettings.ambientEquatorColor = Shown(equator);
                    RenderSettings.ambientGroundColor = Shown(ground);
                }
            }
            ReflectionProbe central = null;
            if (mapRoot)
            {
                var probes = mapRoot.GetComponentsInChildren<ReflectionProbe>();
                if (probes.Length > 0)
                {
                    var middle = probes.Aggregate(Vector3.zero, (sum, probe) => sum + probe.transform.position) / probes.Length;
                    central = probes.OrderBy(probe => (probe.transform.position - middle).sqrMagnitude).First();
                }
            }
            if (central && central.customBakedTexture)
            {
                RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
                RenderSettings.customReflectionTexture = central.customBakedTexture;
                RenderSettings.reflectionIntensity = 1;
            }
        }

        private void RestoreEnvironment()
        {
            var e = savedEnvironment;
            RenderSettings.ambientMode = e.Mode;
            RenderSettings.ambientSkyColor = e.Sky;
            RenderSettings.ambientEquatorColor = e.Equator;
            RenderSettings.ambientGroundColor = e.Ground;
            RenderSettings.ambientLight = e.Flat;
            RenderSettings.ambientIntensity = e.Intensity;
            RenderSettings.ambientProbe = e.Probe;
            RenderSettings.defaultReflectionMode = e.Reflection;
            RenderSettings.customReflectionTexture = e.Custom;
            RenderSettings.reflectionIntensity = e.ReflectionIntensity;
        }

        private void SpawnProps()
        {
            var plugin = Plugin.Instance;
            if (!plugin || data == null || !mapRoot) return;
            var loose = new List<GameObject>();
            foreach (var spot in data.Props)
            {
                var prefab = plugin.PhysicPrefabs.FirstOrDefault(candidate => candidate && candidate.name == spot.Name);
                if (!prefab) { Log.Warn($"[Be The Monster] {RoomDisplayName}: prop {spot.Name} is not available."); continue; }
                var basePoint = mapRoot.transform.TransformPoint(spot.Position);
                GameObject prop;
                try { prop = PhysNetworking.SpawnReplica(() => plugin.SpawnPhysicObject(prefab, basePoint, Quaternion.identity)); }
                catch (Exception error) { Log.Exception(error); continue; }
                if (!prop) continue;
                plugin.createdObjects.Remove(prop);
                if (prop.TryGetComponent<NetworkedObject>(out var network)) Object.Destroy(network);
                if (prop.scene != mapRoot.scene) SceneManager.MoveGameObjectToScene(prop, mapRoot.scene);

                var body = prop.GetComponent<Rigidbody>();
                if (spot.Fixed)
                {
                    if (body) body.isKinematic = true;
                    foreach (var collider in prop.GetComponentsInChildren<Collider>()) collider.enabled = false;
                    var natural = RendererBounds(prop);
                    prop.transform.localScale *= spot.Size / Mathf.Max(natural.size.x, natural.size.y, natural.size.z, .01f);
                }
                var bounds = RendererBounds(prop);
                prop.transform.position += new Vector3(basePoint.x - bounds.center.x, basePoint.y + .01f - bounds.min.y, basePoint.z - bounds.center.z);
                prop.transform.RotateAround(basePoint, Vector3.up, spot.Yaw + mapRoot.transform.eulerAngles.y);
                if (body && !body.isKinematic) body.Sleep();
                props.Add(prop);
                if (!spot.Fixed && body) loose.Add(prop);
            }
            Physics.SyncTransforms();
            mapRoot.AddComponent<MonsterMapPropSync>().Initialize(RoomSceneName, loose);
        }

        private void BindArenaSurface(GameObject root, Shader surface)
        {
            var replacements = new System.Collections.Generic.Dictionary<Material, Material>();
            foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                bool surfaceBatch = renderer.TryGetComponent<MeshFilter>(out var filter) && filter.sharedMesh &&
                    filter.sharedMesh.name.EndsWith(" batch", StringComparison.Ordinal);
                var materials = renderer.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < materials.Length; i++)
                {
                    var original = materials[i];
                    if (!original || original.shader == surface) continue;
                    if ((!original.shader || original.shader.name == "Hidden/InternalErrorShader")
                        ? !surfaceBatch : original.shader.name != surface.name) continue;
                    if (!replacements.TryGetValue(original, out var replacement))
                    {
                        replacement = new Material(original) { shader = surface };
                        foreach (var keyword in original.shaderKeywords)
                            replacement.EnableKeyword(keyword);
                        replacements.Add(original, replacement);
                        owned.Add(replacement);
                    }
                    materials[i] = replacement;
                    changed = true;
                }
                if (changed) renderer.sharedMaterials = materials;
            }
        }

        private static Bounds RendererBounds(GameObject obj)
        {
            var bounds = new Bounds(obj.transform.position, Vector3.zero);
            bool any = false;
            foreach (var renderer in obj.GetComponentsInChildren<Renderer>())
            {
                if (renderer is not (MeshRenderer or SkinnedMeshRenderer)) continue;
                if (!any) { bounds = renderer.bounds; any = true; }
                else bounds.Encapsulate(renderer.bounds);
            }
            return bounds;
        }

        protected override void OnRoomLoad()
        {
            if (data != null && data.FogMax > 0)
            {
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.Linear;
                RenderSettings.fogColor = data.FogColor;
                RenderSettings.fogStartDistance = data.FogStart;
                RenderSettings.fogEndDistance = data.FogStart + (data.FogEnd - data.FogStart) / Mathf.Max(.05f, data.FogMax);
            }
            ApplyEnvironment();
            SpawnProps();
            if (data != null && mapRoot && (data.Cameras.Count > 0 || data.Monitors.Count > 0 || data.Blood.Count > 0))
                dressing = MonsterArenaDressing.Create(mapRoot, data, MonitorShader(), owned);
            if (rigLighting) rigLighting.Apply(UberShaderReplacement.LoadRigShader());
        }

        internal void RestorePlayerRigLighting()
        {
            if (rigLighting) rigLighting.enabled = false;
        }

        protected override void OnRoomUnload()
        {
            RestorePlayerRigLighting();
            if (navigation.valid) navigation.Remove();
            if (mapRoot && mapRoot.scene == SceneManager.GetActiveScene())
            {
                RenderSettings.fog = savedFog.Enabled;
                RenderSettings.fogMode = savedFog.Mode;
                RenderSettings.fogColor = savedFog.Color;
                RenderSettings.fogStartDistance = savedFog.Start;
                RenderSettings.fogEndDistance = savedFog.End;
                RestoreEnvironment();
            }
            if (dressing) Object.Destroy(dressing);
            dressing = null;
            foreach (var prop in props) if (prop) Object.Destroy(prop);
            props.Clear();
            mapRoot = null;
            foreach (var asset in owned) if (asset) Object.Destroy(asset);
            owned.Clear();
            data = null;
            ambient = null;
        }
    }

    public sealed class MonsterFacilityArena : MonsterArena
    {
        protected override int Layout => 0;
        private protected override MonsterMap CreateBuilder(GameObject root) => root.AddComponent<MonsterMapFacility>();
    }

    public sealed class MonsterMeatCavesArena : MonsterArena
    {
        protected override int Layout => 1;
        private protected override MonsterMap CreateBuilder(GameObject root) => root.AddComponent<MonsterMapMeatCaves>();
    }

    public sealed class MonsterBackroomsArena : MonsterArena
    {
        protected override int Layout => 2;
        private protected override MonsterMap CreateBuilder(GameObject root) => root.AddComponent<MonsterMapBackrooms>();
    }

    internal sealed class MonsterArenaDressing : MonoBehaviour
    {
        private const int FeedWidth = 128, FeedHeight = 96;
        private const float FeedInterval = .16f, WatchRange = 28f;
        private static readonly int MainTex = Shader.PropertyToID("_MainTex"), BaseMap = Shader.PropertyToID("_BaseMap");
        private static readonly int Seed = Shader.PropertyToID("_Seed"), StaticAmount = Shader.PropertyToID("_Static");

        private sealed class Feed
        {
            internal Camera Camera;
            internal RenderTexture Texture;
            internal string Label;
            internal float Due;
        }

        private sealed class Screen
        {
            internal Vector3 Center;
            internal TextMesh Clock, Rec;
        }

        private readonly List<Feed> feeds = new();
        private readonly List<Screen> screens = new();
        private int next = -1, rendering = -1;
        private float nextClock;
        private bool recOn;

        internal static MonsterArenaDressing Create(GameObject root, MonsterMapData data, Shader monitor, List<Object> owned)
        {
            var dressing = root.AddComponent<MonsterArenaDressing>();
            try { dressing.BuildCameras(data, monitor, owned); }
            catch (Exception error) { Log.Exception(error); }
            if (data.Blood.Count > 0) dressing.StartCoroutine(dressing.SplatterBlood(data.Blood));
            return dressing;
        }

        private void BuildCameras(MonsterMapData data, Shader monitor, List<Object> owned)
        {
            int layers = ~0;
            foreach (string name in new[] { "UI", "MetaReportScreen" })
            {
                int layer = LayerMask.NameToLayer(name);
                if (layer >= 0) layers &= ~(1 << layer);
            }
            for (int i = 0; i < data.Cameras.Count; i++)
            {
                var spot = data.Cameras[i];
                var texture = new RenderTexture(FeedWidth, FeedHeight, 16, RenderTextureFormat.ARGB32)
                {
                    name = "Security feed " + spot.Label, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp,
                    useMipMap = false, antiAliasing = 1
                };
                texture.Create();
                owned.Add(texture);
                var holder = new GameObject("Security camera " + spot.Label);
                holder.transform.SetParent(transform, false);
                holder.transform.localPosition = spot.Position;
                holder.transform.localRotation = spot.Rotation;
                var camera = holder.AddComponent<Camera>();
                camera.enabled = false;
                camera.targetTexture = texture;
                camera.fieldOfView = spot.Fov;
                camera.nearClipPlane = .05f;
                camera.farClipPlane = 30f;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.black;
                camera.cullingMask = layers;
                camera.allowHDR = false;
                camera.allowMSAA = false;
                camera.depth = -60;
                camera.stereoTargetEye = StereoTargetEyeMask.None;
                camera.useOcclusionCulling = false;
                var urp = holder.AddComponent<UniversalAdditionalCameraData>();
                urp.renderShadows = false;
                urp.renderPostProcessing = false;
                urp.antialiasing = AntialiasingMode.None;
                urp.allowXRRendering = false;
                urp.requiresColorOption = CameraOverrideOption.Off;
                urp.requiresDepthOption = CameraOverrideOption.Off;
                feeds.Add(new Feed { Camera = camera, Texture = texture, Label = spot.Label, Due = i * FeedInterval / Mathf.Max(1, data.Cameras.Count) });
            }

            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            for (int i = 0; i < data.Monitors.Count; i++)
            {
                var spot = data.Monitors[i];
                var feed = spot.Camera >= 0 && spot.Camera < feeds.Count ? feeds[spot.Camera] : null;
                var normal = Vector3.Cross(spot.Up, spot.Right).normalized;
                var screen = new GameObject("Security monitor " + i);
                screen.transform.SetParent(transform, false);
                screen.transform.localPosition = spot.Center + normal * .004f;
                screen.transform.localRotation = Quaternion.LookRotation(-normal, spot.Up);
                float halfWidth = spot.Right.magnitude, halfHeight = spot.Up.magnitude;

                var mesh = new Mesh { name = "Security monitor screen" };
                mesh.SetVertices(new[]
                {
                    new Vector3(-halfWidth, -halfHeight, 0), new Vector3(halfWidth, -halfHeight, 0),
                    new Vector3(-halfWidth, halfHeight, 0), new Vector3(halfWidth, halfHeight, 0)
                });
                mesh.SetUVs(0, new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) });
                mesh.SetTriangles(new[] { 0, 2, 1, 2, 3, 1 }, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                owned.Add(mesh);
                var material = new Material(monitor) { name = "Security monitor" };
                owned.Add(material);
                material.SetFloat(Seed, i * 1.7f);
                material.SetFloat(StaticAmount, feed == null ? 1f : 0f);
                if (feed != null)
                {
                    if (material.HasProperty(MainTex)) material.SetTexture(MainTex, feed.Texture);
                    if (material.HasProperty(BaseMap)) material.SetTexture(BaseMap, feed.Texture);
                }
                screen.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = screen.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;

                var entry = new Screen { Center = screen.transform.position };
                float text = halfHeight * .0105f;
                Overlay(screen.transform, font, feed != null ? feed.Label : "NO SIGNAL", new Vector3(-halfWidth * .9f, halfHeight * .9f, -.002f),
                    TextAnchor.UpperLeft, text, owned);
                entry.Clock = Overlay(screen.transform, font, "", new Vector3(halfWidth * .9f, -halfHeight * .88f, -.002f), TextAnchor.LowerRight, text * .85f, owned);
                if (feed != null)
                    entry.Rec = Overlay(screen.transform, font, "● REC", new Vector3(halfWidth * .9f, halfHeight * .9f, -.002f), TextAnchor.UpperRight, text,
                        owned, new Color(1f, .25f, .2f, .9f));
                screens.Add(entry);
            }
        }

        private static TextMesh Overlay(Transform screen, Font font, string value, Vector3 position, TextAnchor anchor, float size,
            List<Object> owned, Color? color = null)
        {
            var holder = new GameObject("Overlay");
            holder.transform.SetParent(screen, false);
            holder.transform.localPosition = position;
            var text = holder.AddComponent<TextMesh>();
            text.font = font;
            text.text = value;
            text.anchor = anchor;
            text.fontSize = 48;
            text.characterSize = size;
            text.color = color ?? new Color(.9f, .95f, .9f, .85f);
            var renderer = holder.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = font.material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return text;
        }

        private void LateUpdate()
        {
            if (rendering >= 0 && rendering < feeds.Count && feeds[rendering].Camera) feeds[rendering].Camera.enabled = false;
            rendering = -1;
            if (feeds.Count == 0) return;

            float now = Time.time;
            if (now >= nextClock)
            {
                nextClock = now + .5f;
                recOn = !recOn;
                string clock = DateTime.Now.ToString("MM-dd-yyyy  HH:mm:ss");
                foreach (var screen in screens)
                {
                    if (screen.Clock) screen.Clock.text = clock;
                    if (screen.Rec) screen.Rec.gameObject.SetActive(recOn);
                }
            }

            var viewer = Camera.main;
            if (!viewer) return;
            bool watched = false;
            var eye = viewer.transform.position;
            foreach (var screen in screens)
                if ((screen.Center - eye).sqrMagnitude < WatchRange * WatchRange) { watched = true; break; }
            if (!watched) return;

            for (int tries = 0; tries < feeds.Count; tries++)
            {
                next = (next + 1) % feeds.Count;
                var feed = feeds[next];
                if (!feed.Camera || now < feed.Due) continue;
                feed.Due = now + FeedInterval;
                feed.Camera.enabled = true;
                rendering = next;
                break;
            }
        }

        private IEnumerator SplatterBlood(IReadOnlyList<MonsterMap.BloodSpot> spots)
        {
            yield return null;
            yield return null;
            var tint = new Color32(110, 10, 8, 235);
            for (int i = 0; i < spots.Count; i++)
            {
                var spot = spots[i];
                try
                {
                    DecalSystem.ProjectMapBlood(transform.TransformPoint(spot.Position), transform.TransformDirection(spot.Normal),
                        spot.Size, spot.Roll, spot.Variant, tint);
                }
                catch (Exception error) { Log.Exception(error); }
                if (i % 4 == 3) yield return null;
            }
        }

        private void OnDestroy()
        {
            foreach (var feed in feeds)
                if (feed.Camera) feed.Camera.targetTexture = null;
        }
    }

    internal sealed class MonsterArenaRigLighting : MonoBehaviour
    {
        private readonly Dictionary<Material, Material> replacements = new();
        private readonly Dictionary<Material, Material> originals = new();
        private readonly HashSet<Renderer> changed = new();
        private readonly List<Renderer> renderers = new();
        private readonly List<Material> materials = new();
        private Shader shader;
        private float nextScan;
        internal MonsterMapAmbient Ambient;
        internal List<GameObject> Props;

        internal void Apply(Shader target)
        {
            shader = target;
            if (!shader) { enabled = false; return; }
            Refresh();
        }

        private void Update()
        {
            if (!shader || Time.unscaledTime < nextScan) return;
            Refresh();
        }

        private void Refresh()
        {
            nextScan = Time.unscaledTime + .5f;
            if (GorillaTagger.Instance) ApplyTo(GorillaTagger.Instance.offlineVRRig);
            var players = GlobalPlayerManager.Instance;
            if (players)
                foreach (var rig in players.ActiveRigs) ApplyTo(rig);
            if (!Ambient) return;
            if (Props != null)
                foreach (var prop in Props)
                    TrackAmbient(prop, prop && prop.TryGetComponent<Rigidbody>(out var body) && body.isKinematic);
            var created = Plugin.Instance?.createdObjects;
            if (created != null) foreach (var obj in created) TrackAmbient(obj);
        }

        private void TrackAmbient(GameObject obj, bool fixedPosition = false)
        {
            if (!obj) return;
            obj.GetComponentsInChildren(true, renderers);
            foreach (var renderer in renderers)
                if (renderer is SkinnedMeshRenderer or MeshRenderer) Ambient.Track(renderer, fixedPosition);
        }

        internal void ApplyTo(Component rig)
        {
            if (!shader || !rig) return;
            rig.GetComponentsInChildren(true, renderers);
            foreach (var renderer in renderers)
            {
                if (!(renderer is SkinnedMeshRenderer || renderer is MeshRenderer)) continue;
                renderer.GetSharedMaterials(materials);
                bool updated = false;
                for (int i = 0; i < materials.Count; i++)
                {
                    var original = materials[i];
                    if (!original || original.shader == shader) continue;
                    if (!replacements.TryGetValue(original, out var replacement))
                    {
                        replacement = UberShaderReplacement.CreateRigMaterial(original, shader);
                        replacements.Add(original, replacement);
                        originals.Add(replacement, original);
                    }
                    materials[i] = replacement;
                    updated = true;
                }
                if (!updated) continue;
                renderer.SetSharedMaterials(materials);
                changed.Add(renderer);
                if (Ambient) Ambient.Track(renderer, false);
            }
        }

        private void OnDisable()
        {
            foreach (var renderer in changed)
            {
                if (!renderer) continue;
                if (Ambient) Ambient.Release(renderer);
                renderer.GetSharedMaterials(materials);
                for (int i = 0; i < materials.Count; i++)
                    if (materials[i] && originals.TryGetValue(materials[i], out var original))
                        materials[i] = original;
                renderer.SetSharedMaterials(materials);
            }
            changed.Clear();
            foreach (var replacement in originals.Keys)
                if (Application.isPlaying) Destroy(replacement); else DestroyImmediate(replacement);
            replacements.Clear();
            originals.Clear();
            renderers.Clear();
            materials.Clear();
        }
    }

    internal enum MapStage { Draft, Model, Materials, Props, Lighting, Finished }

    internal sealed class MapFinish
    {
        internal string Name, Texture;
        internal float Tile = 2f, TileV;
        internal bool Fit;
        internal Color Draft = new(.6f, .6f, .6f);
        internal float Reflect;
        internal Color ReflectTint = Color.white;
        internal float Fresnel = .2f, Contrast = .4f, Blur = 1.5f;
        internal bool GlossMask = true, Emissive, Shadow = true, NoFog;
        internal int Seed = 1, Size = 512;
        internal Color Albedo = new(.5f, .5f, .5f), Tint = Color.white;
        internal Texture2D Base, Normal;
        internal float V => TileV > 0 ? TileV : Tile;
    }

    internal enum LightKind { Point, Spot, Area }

    internal enum LightMotion { None, Flicker, Pulse, Beacon, Buzz }

    internal sealed class MapLight
    {
        internal LightKind Kind;
        internal Vector3 Position, Direction = Vector3.down, Right, Forward;
        internal Color Color = Color.white;
        internal float Intensity = 1, Range = 8, Angle = 100;
        internal bool Baked = true, Realtime;
        internal LightMotion Motion;
        internal float Phase, Speed = 1;
        internal Light Unity;
    }

    internal abstract class MonsterMap : MonoBehaviour
    {
        internal sealed class Chart
        {
            internal MapFinish Finish;
            internal int Cols, Rows, X, Y, Group;
            internal bool PerVertex;
            internal Vector3 Origin, U, V, Normal;
            internal Vector3[] Points, Normals;
            internal Vector4[] Tangents;
            internal Vector2[] Uv;
            internal bool[] Valid;
            internal int[] Triangles;
            internal Vector3 Center;
            internal int Luxel;
        }

        internal struct PropSpot
        {
            internal string Name;
            internal Vector3 Position;
            internal float Yaw, Size;
            internal bool Occlude, Fixed;
        }

        internal struct CameraSpot
        {
            internal string Label;
            internal Vector3 Position;
            internal Quaternion Rotation;
            internal float Fov;
        }

        internal struct MonitorSpot
        {
            internal Vector3 Center, Right, Up;
            internal int Camera;
        }

        internal struct BloodSpot
        {
            internal Vector3 Position, Normal;
            internal float Size, Roll;
            internal int Variant;
        }

        internal MapStage Stage { get; private set; }
        internal abstract string Title { get; }
        internal abstract Vector3 MonsterSpawn { get; }
        internal abstract Vector3 SurvivorSpawn(int index);
        internal float Ceiling = 5f, LuxelSize = .25f, Exposure = 1f, AmbientFloor;
        internal int IndirectRays = 48, ProbeResolution = 128;
        internal Color Miss = Color.black;
        internal Bounds Area = new(Vector3.zero, new Vector3(60, 8, 60));
        internal Color FogColor = Color.black;
        internal float FogStart = 20, FogEnd = 80, FogMax;
        internal string[] PlanHide = Array.Empty<string>();
        internal IReadOnlyList<Light> RealtimeLights => realtime;
        internal MonsterMapAmbient Ambient { get; private set; }
        internal AmbientGrid AmbientData { get; private set; }
        internal IReadOnlyList<(Vector3 Position, float Size, Color Color)> Glows => glows;
        internal bool Export;
        internal bool StaticProps;
        internal IReadOnlyList<PropSpot> Props => props;
        internal IReadOnlyList<CameraSpot> Cameras => cameras;
        internal IReadOnlyList<MonitorSpot> Monitors => monitors;
        internal IReadOnlyList<BloodSpot> BloodSpots => blood;
        private readonly List<CameraSpot> cameras = new();
        private readonly List<MonitorSpot> monitors = new();
        private readonly List<BloodSpot> blood = new();
        internal int PropParts { get; private set; }
        internal int LuxelCount { get; private set; }
        internal string Report { get; private set; } = "";

        internal readonly List<Chart> Charts = new();
        internal readonly List<MapLight> Lights = new();
        internal readonly List<Bounds> Occluders = new();
        private readonly List<MapFinish> finishes = new();
        private readonly List<Vector3> probes = new();
        private readonly List<PropSpot> props = new();
        private readonly List<(Vector3 Position, float Size, Color Color)> glows = new();
        private readonly List<Object> owned = new();
        private readonly List<Light> realtime = new();
        private readonly List<Renderer> world = new();
        private readonly List<Material> worldMaterials = new();
        private readonly List<int> worldGroups = new();
        private readonly List<Mesh> bakeMeshes = new();
        private readonly List<MapFinish> bakeFinishes = new();
        private readonly List<(Vector3 Center, Vector3 Size, Quaternion Rotation)> solids = new();
        private readonly List<Mesh> solidMeshes = new();
        private Transform collision;
        private Shader surface;
        private Func<string, GameObject> load;
        private Texture2D[] lightmaps;
        internal int AtlasWidth, AtlasHeight;

        protected abstract void Layout();
        protected virtual void Dress() { }

        internal IEnumerator Build(MapStage stage, Shader source, Func<string, GameObject> prefab)
        {
            Stage = stage;
            surface = source;
            load = prefab;
            var clock = Stopwatch.StartNew();
            var timings = new System.Text.StringBuilder();
            void Mark(string step) { timings.Append(step).Append('=').Append(clock.ElapsedMilliseconds).Append("ms "); clock.Restart(); }

            Layout();
            BuildCollision();
            Mark("layout");
            if (stage == MapStage.Draft)
            {
                BuildDraft();
                Report = timings.ToString();
                yield break;
            }

            foreach (var finish in finishes)
            {
                PaintFinish(finish);
                yield return null;
            }
            Mark("textures");
            Pack();
            BuildGroups();
            Mark("meshes");
            if (stage >= MapStage.Props) PlaceProps();

            var baker = new MonsterMapBaker(this, bakeMeshes, bakeFinishes, stage >= MapStage.Lighting);
            var bake = baker.Run();
            while (bake.MoveNext()) yield return null;
            lightmaps = baker.Lightmaps;
            foreach (var map in lightmaps) Own(map);
            Mark("bake");

            CreateRenderers();
            if (stage >= MapStage.Lighting) CreateRealtimeLights();
            if (stage >= MapStage.Materials)
            {
                var capture = CaptureProbes();
                while (capture.MoveNext()) yield return null;
                Mark("cubemaps");
            }

            if (stage >= MapStage.Props)
            {
                Ambient = gameObject.AddComponent<MonsterMapAmbient>();
                Ambient.Initialize(AmbientData = baker.BakeAmbientGrid(Area));
                foreach (var renderer in GetComponentsInChildren<Renderer>())
                    if (!world.Contains(renderer) && renderer.sharedMaterial && renderer.sharedMaterial.shader == surface)
                        Ambient.Track(renderer, true);
                Mark("ambient");
            }
            baker.Dispose();
            if (!Export) foreach (var mesh in bakeMeshes) mesh.UploadMeshData(true);
            if (stage >= MapStage.Finished)
            {
                Dress();
                BuildGlows();
            }
            Report = timings + $"luxels={LuxelCount} atlas={AtlasWidth}x{AtlasHeight} charts={Charts.Count}" +
                (missingProps.Count > 0 ? " missingProps=" + string.Join(",", missingProps) : "");
            Log.Info($"{Title} built: {Report}");
        }

        protected MapFinish Finish(string name, string texture, float tile, Color draft, int seed = 1)
        {
            var finish = new MapFinish { Name = name, Texture = texture, Tile = tile, Draft = draft, Seed = seed };
            finishes.Add(finish);
            return finish;
        }

        protected void Quad(Vector3 origin, Vector3 u, Vector3 v, MapFinish finish)
        {
            if (u.sqrMagnitude < 1e-6f || v.sqrMagnitude < 1e-6f) return;
            var normal = Vector3.Cross(v, u).normalized;
            float density = Stage >= MapStage.Model ? LuxelSize : LuxelSize * 2f;
            var chart = new Chart
            {
                Finish = finish,
                Origin = origin,
                U = u,
                V = v,
                Normal = normal,
                Cols = Mathf.Clamp(Mathf.CeilToInt(u.magnitude / density) + 1, 2, 1024),
                Rows = Mathf.Clamp(Mathf.CeilToInt(v.magnitude / density) + 1, 2, 1024),
                Center = origin + (u + v) * .5f
            };
            Charts.Add(chart);
        }

        [Flags] protected enum Faces { None = 0, Top = 1, Bottom = 2, Front = 4, Back = 8, Left = 16, Right = 32, All = 63, Sides = 60 }

        protected void Box(Vector3 center, Vector3 size, MapFinish finish, bool solid = false, Faces faces = Faces.All) =>
            Box(center, size, Quaternion.identity, finish, solid, faces);

        protected void Box(Vector3 center, Vector3 size, Quaternion rotation, MapFinish finish, bool solid = false, Faces faces = Faces.All)
        {
            if (solid) Solid(center, size, rotation);
            var h = size * .5f;
            Vector3 P(float x, float y, float z) => center + rotation * new Vector3(x, y, z);
            Vector3 D(float x, float y, float z) => rotation * new Vector3(x, y, z);
            bool axisAligned = rotation == Quaternion.identity;
            if ((faces & Faces.Top) != 0 && !(axisAligned && Mathf.Abs(center.y + h.y - Ceiling) < .002f))
                Quad(P(-h.x, h.y, -h.z), D(size.x, 0, 0), D(0, 0, size.z), finish);
            if ((faces & Faces.Bottom) != 0 && !(axisAligned && Mathf.Abs(center.y - h.y) < .002f))
                Quad(P(-h.x, -h.y, h.z), D(size.x, 0, 0), D(0, 0, -size.z), finish);
            if ((faces & Faces.Front) != 0) Quad(P(-h.x, -h.y, -h.z), D(size.x, 0, 0), D(0, size.y, 0), finish);
            if ((faces & Faces.Back) != 0) Quad(P(h.x, -h.y, h.z), D(-size.x, 0, 0), D(0, size.y, 0), finish);
            if ((faces & Faces.Left) != 0) Quad(P(-h.x, -h.y, h.z), D(0, 0, -size.z), D(0, size.y, 0), finish);
            if ((faces & Faces.Right) != 0) Quad(P(h.x, -h.y, -h.z), D(0, 0, size.z), D(0, size.y, 0), finish);
        }

        protected void Span(float x0, float y0, float z0, float x1, float y1, float z1, MapFinish finish, bool solid = false, Faces faces = Faces.All) =>
            Box(new Vector3((x0 + x1) * .5f, (y0 + y1) * .5f, (z0 + z1) * .5f),
                new Vector3(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0), Mathf.Abs(z1 - z0)), finish, solid, faces);

        protected void Grid(int cols, int rows, Vector3[] points, Vector2[] uv, bool[] valid, MapFinish finish, bool flip = false, Vector3[] given = null)
        {
            var normals = given ?? new Vector3[points.Length];
            if (given == null)
            for (int j = 0; j < rows; j++)
                for (int i = 0; i < cols; i++)
                {
                    int k = i + j * cols;
                    if (!valid[k]) continue;
                    Vector3 l = points[valid[Mathf.Max(i - 1, 0) + j * cols] ? Mathf.Max(i - 1, 0) + j * cols : k];
                    Vector3 r = points[valid[Mathf.Min(i + 1, cols - 1) + j * cols] ? Mathf.Min(i + 1, cols - 1) + j * cols : k];
                    Vector3 d = points[valid[i + Mathf.Max(j - 1, 0) * cols] ? i + Mathf.Max(j - 1, 0) * cols : k];
                    Vector3 u = points[valid[i + Mathf.Min(j + 1, rows - 1) * cols] ? i + Mathf.Min(j + 1, rows - 1) * cols : k];
                    var n = Vector3.Cross(u - d, r - l);
                    normals[k] = (flip ? -n : n).normalized;
                }
            var triangles = new List<int>();
            for (int j = 0; j < rows - 1; j++)
                for (int i = 0; i < cols - 1; i++)
                {
                    int a = i + j * cols, b = a + 1, c = a + cols, d = c + 1;
                    if (!valid[a] || !valid[b] || !valid[c] || !valid[d]) continue;
                    if (flip) { triangles.Add(a); triangles.Add(b); triangles.Add(d); triangles.Add(a); triangles.Add(d); triangles.Add(c); }
                    else { triangles.Add(a); triangles.Add(d); triangles.Add(b); triangles.Add(a); triangles.Add(c); triangles.Add(d); }
                }
            if (triangles.Count == 0) return;
            var center = Vector3.zero;
            int count = 0;
            for (int k = 0; k < points.Length; k++) if (valid[k]) { center += points[k]; count++; }
            Charts.Add(new Chart
            {
                Finish = finish,
                PerVertex = true,
                Cols = cols,
                Rows = rows,
                Points = points,
                Normals = normals,
                Tangents = ComputeTangents(points, normals, uv, triangles),
                Uv = uv,
                Valid = valid,
                Triangles = triangles.ToArray(),
                Center = center / Mathf.Max(1, count)
            });
        }

        protected void Lathe(Vector3 origin, Vector3 axis, IList<Vector2> profile, int segments, MapFinish finish, float wobble = 0, int seed = 0, float tile = 0)
        {
            axis.Normalize();
            var a = Vector3.Cross(axis, Mathf.Abs(axis.y) > .9f ? Vector3.right : Vector3.up).normalized;
            if (Mathf.Abs(axis.y) > .9f) a = Vector3.right;
            var b = Vector3.Cross(a, axis);
            int cols = segments + 1, rows = profile.Count;
            var points = new Vector3[cols * rows];
            var normals = new Vector3[cols * rows];
            var uv = new Vector2[cols * rows];
            var valid = new bool[cols * rows];
            float length = 0, circumference = 0;
            for (int j = 0; j < rows; j++) circumference = Mathf.Max(circumference, profile[j].y * Mathf.PI * 2f);
            for (int j = 0; j < rows; j++)
            {
                if (j > 0) length += Vector2.Distance(profile[j], profile[j - 1]);
                float slope = (profile[Mathf.Min(j + 1, rows - 1)].y - profile[Mathf.Max(j - 1, 0)].y) /
                    Mathf.Max(1e-4f, profile[Mathf.Min(j + 1, rows - 1)].x - profile[Mathf.Max(j - 1, 0)].x);
                for (int i = 0; i < cols; i++)
                {
                    float angle = (i % segments) * Mathf.PI * 2f / segments;
                    var radial = a * Mathf.Cos(angle) + b * Mathf.Sin(angle);
                    float noise = wobble * MonsterMapTextures.Perlin(i % segments + .5f, j * .73f + .31f, segments, 4096, seed);
                    float r = Mathf.Max(.004f, profile[j].y * (1f + noise));
                    int k = i + j * cols;
                    points[k] = origin + axis * profile[j].x + radial * r;
                    normals[k] = (radial - axis * slope).normalized;
                    float t = tile > 0 ? tile : finish.Tile;
                    uv[k] = new Vector2(i / (float)segments * Mathf.Max(circumference, .3f) / t, length / finish.V);
                    valid[k] = true;
                }
            }
            Grid(cols, rows, points, uv, valid, finish, false, normals);
        }

        protected void Solid(Vector3 center, Vector3 size) => solids.Add((center, size, Quaternion.identity));
        protected void Solid(Vector3 center, Vector3 size, Quaternion rotation) => solids.Add((center, size, rotation));
        protected void SolidSpan(float x0, float y0, float z0, float x1, float y1, float z1) =>
            Solid(new Vector3((x0 + x1) * .5f, (y0 + y1) * .5f, (z0 + z1) * .5f), new Vector3(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0), Mathf.Abs(z1 - z0)));
        protected void SolidMesh(Mesh mesh) => solidMeshes.Add(Own(mesh));

        protected MapLight AreaLight(Vector3 center, Vector3 halfRight, Vector3 halfForward, Vector3 facing, Color color, float intensity, float range)
        {
            var light = new MapLight
            {
                Kind = LightKind.Area,
                Position = center,
                Right = halfRight,
                Forward = halfForward,
                Direction = facing.normalized,
                Color = color,
                Intensity = intensity,
                Range = range
            };
            Lights.Add(light);
            return light;
        }

        protected MapLight PointLight(Vector3 position, Color color, float intensity, float range)
        {
            var light = new MapLight { Kind = LightKind.Point, Position = position, Color = color, Intensity = intensity, Range = range };
            Lights.Add(light);
            return light;
        }

        protected MapLight SpotLight(Vector3 position, Vector3 direction, float angle, Color color, float intensity, float range)
        {
            var light = new MapLight
            {
                Kind = LightKind.Spot,
                Position = position,
                Direction = direction.normalized,
                Angle = angle,
                Color = color,
                Intensity = intensity,
                Range = range
            };
            Lights.Add(light);
            return light;
        }

        protected MapLight Animated(MapLight light, LightMotion motion, float speed = 1, float phase = 0)
        {
            light.Baked = false;
            light.Realtime = true;
            light.Motion = motion;
            light.Speed = speed;
            light.Phase = phase;
            return light;
        }

        protected void Probe(Vector3 position) => probes.Add(position);
        protected void Prop(string name, Vector3 position, float yaw, float size, bool occlude = true, bool fixedInPlace = false) =>
            props.Add(new PropSpot { Name = name, Position = position, Yaw = yaw, Size = size, Occlude = occlude, Fixed = fixedInPlace });
        protected void Glow(Vector3 position, float size, Color color) => glows.Add((position, size, color));

        protected int SecurityCamera(string label, Vector3 position, float yaw, float pitch, float fov = 72f)
        {
            cameras.Add(new CameraSpot { Label = label, Position = position, Rotation = Quaternion.Euler(pitch, yaw, 0), Fov = fov });
            return cameras.Count - 1;
        }

        protected void Monitor(Vector3 center, Vector3 halfRight, Vector3 halfUp, int camera) =>
            monitors.Add(new MonitorSpot { Center = center, Right = halfRight, Up = halfUp, Camera = camera });

        protected void Blood(Vector3 position, Vector3 normal, float size, int seed) =>
            blood.Add(new BloodSpot
            {
                Position = position, Normal = normal.normalized, Size = size, Variant = seed,
                Roll = MonsterMapTextures.Rand(seed, 3, 77) * 360f
            });

        protected T Own<T>(T asset) where T : Object { owned.Add(asset); return asset; }

        internal void ReleaseAssets() => owned.Clear();

        private void BuildCollision()
        {
            collision = new GameObject("Collision").transform;
            collision.SetParent(transform, false);
            foreach (var (center, size, rotation) in solids)
            {
                var body = new GameObject("Solid");
                body.transform.SetParent(collision, false);
                body.transform.localPosition = center;
                body.transform.localRotation = rotation;
                body.AddComponent<BoxCollider>().size = size;
                body.isStatic = true;
            }
            foreach (var mesh in solidMeshes)
            {
                var body = new GameObject("Solid mesh");
                body.transform.SetParent(collision, false);
                body.AddComponent<MeshCollider>().sharedMesh = mesh;
                body.isStatic = true;
            }
        }

        private void BuildDraft()
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var materials = new Dictionary<MapFinish, Material>();
            var lists = new Dictionary<MapFinish, (List<Vector3> V, List<Vector3> N, List<int> T)>();
            foreach (var chart in Charts)
            {
                if (!lists.TryGetValue(chart.Finish, out var list))
                    lists.Add(chart.Finish, list = (new List<Vector3>(), new List<Vector3>(), new List<int>()));
                AppendGeometry(chart, list.V, list.N, null, null, null, list.T);
            }
            foreach (var (finish, list) in lists)
            {
                var material = Own(new Material(shader) { color = finish.Draft });
                if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", .1f);
                var mesh = Own(new Mesh { name = finish.Name + " draft", indexFormat = IndexFormat.UInt32 });
                mesh.SetVertices(list.V);
                mesh.SetNormals(list.N);
                mesh.SetTriangles(list.T, 0);
                var part = new GameObject(finish.Name + " blockout");
                part.transform.SetParent(transform, false);
                part.AddComponent<MeshFilter>().sharedMesh = mesh;
                part.AddComponent<MeshRenderer>().sharedMaterial = material;
            }
            foreach (var (pitch, yaw, power) in new[] { (55f, -35f, .95f), (35f, 145f, .45f), (-60f, 20f, .2f) })
            {
                var fill = new GameObject("Draft light").AddComponent<Light>();
                fill.transform.SetParent(transform, false);
                fill.transform.localRotation = Quaternion.Euler(pitch, yaw, 0f);
                fill.type = LightType.Directional;
                fill.intensity = power;
                fill.shadows = LightShadows.None;
            }
        }

        private void PaintFinish(MapFinish finish)
        {
            string texture = Stage == MapStage.Model ? "plain" : finish.Texture;
            if (Stage == MapStage.Model && finish.Emissive) texture = finish.Texture;
            var result = MonsterMapTextures.Create(texture, Stage == MapStage.Model ? 32 : finish.Size, finish.Seed);
            finish.Base = Own(result.Albedo);
            finish.Normal = Own(result.Normal);
            finish.Albedo = Stage == MapStage.Model ? new Color(.62f, .62f, .62f) : result.Average * finish.Tint.linear;
        }

        private void Pack()
        {
            int area = 0;
            foreach (var chart in Charts) area += (chart.Cols + 1) * (chart.Rows + 1);
            AtlasWidth = area > 600000 ? 4096 : area > 140000 ? 2048 : 1024;
            var order = new List<Chart>(Charts);
            order.Sort((a, b) => b.Rows != a.Rows ? b.Rows.CompareTo(a.Rows) : b.Cols.CompareTo(a.Cols));
            int x = 0, y = 0, shelf = 0;
            foreach (var chart in order)
            {
                if (chart.Cols + 1 > AtlasWidth) throw new InvalidOperationException($"{Title}: chart wider than the atlas.");
                if (x + chart.Cols + 1 > AtlasWidth) { x = 0; y += shelf; shelf = 0; }
                chart.X = x;
                chart.Y = y;
                x += chart.Cols + 1;
                shelf = Mathf.Max(shelf, chart.Rows + 1);
            }
            AtlasHeight = Mathf.Max(4, (y + shelf + 3) / 4 * 4);
            int luxel = 0;
            foreach (var chart in Charts) { chart.Luxel = luxel; luxel += chart.Cols * chart.Rows; }
            LuxelCount = luxel;
        }

        private int GroupOf(Chart chart)
        {
            if (probes.Count == 0)
                return Mathf.FloorToInt((chart.Center.x - Area.min.x) / 16f) * 64 + Mathf.FloorToInt((chart.Center.z - Area.min.z) / 16f);
            int best = 0;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < probes.Count; i++)
            {
                float d = (probes[i] - chart.Center).sqrMagnitude;
                if (d < bestDistance) { bestDistance = d; best = i; }
            }
            return best;
        }

        private void BuildGroups()
        {
            var lists = new Dictionary<(MapFinish, int), int>();
            var vertexLists = new List<(List<Vector3> V, List<Vector3> N, List<Vector4> T, List<Vector2> Uv, List<Vector2> L, List<int> I)>();
            foreach (var chart in Charts)
            {
                chart.Group = GroupOf(chart);
                var key = (chart.Finish, chart.Group);
                if (!lists.TryGetValue(key, out int index))
                {
                    lists.Add(key, index = vertexLists.Count);
                    vertexLists.Add((new List<Vector3>(), new List<Vector3>(), new List<Vector4>(), new List<Vector2>(), new List<Vector2>(), new List<int>()));
                    bakeFinishes.Add(chart.Finish);
                    worldGroups.Add(chart.Group);
                }
                var list = vertexLists[index];
                AppendGeometry(chart, list.V, list.N, list.T, list.Uv, list.L, list.I);
            }
            for (int i = 0; i < vertexLists.Count; i++)
            {
                var list = vertexLists[i];
                var mesh = Own(new Mesh { name = bakeFinishes[i].Name + " batch", indexFormat = list.V.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 });
                mesh.SetVertices(list.V);
                mesh.SetNormals(list.N);
                mesh.SetTangents(list.T);
                mesh.SetUVs(0, list.Uv);
                mesh.SetUVs(1, list.L);
                mesh.SetTriangles(list.I, 0);
                mesh.RecalculateBounds();
                bakeMeshes.Add(mesh);
            }
        }

        private void AppendGeometry(Chart chart, List<Vector3> v, List<Vector3> n, List<Vector4> t, List<Vector2> uv, List<Vector2> l, List<int> indices)
        {
            int start = v.Count;
            if (!chart.PerVertex)
            {
                var uAxis = chart.U.normalized;
                var vAxis = chart.V.normalized;
                var corners = new[] { Vector3.zero, chart.U, chart.U + chart.V, chart.V };
                var local = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
                for (int c = 0; c < 4; c++)
                {
                    var p = chart.Origin + corners[c];
                    v.Add(p);
                    n.Add(chart.Normal);
                    t?.Add(new Vector4(uAxis.x, uAxis.y, uAxis.z, -1f));
                    if (uv != null)
                        uv.Add(chart.Finish.Fit ? local[c] : new Vector2(Vector3.Dot(p, uAxis) / chart.Finish.Tile, Vector3.Dot(p, vAxis) / chart.Finish.V));
                    l?.Add(new Vector2((chart.X + .5f + local[c].x * (chart.Cols - 1)) / AtlasWidth,
                        (chart.Y + .5f + local[c].y * (chart.Rows - 1)) / AtlasHeight));
                }
                indices.Add(start); indices.Add(start + 2); indices.Add(start + 1);
                indices.Add(start); indices.Add(start + 3); indices.Add(start + 2);
                return;
            }
            var remap = new int[chart.Points.Length];
            for (int k = 0; k < chart.Points.Length; k++)
            {
                if (!chart.Valid[k]) { remap[k] = -1; continue; }
                remap[k] = v.Count;
                v.Add(chart.Points[k]);
                n.Add(chart.Normals[k]);
                t?.Add(chart.Tangents[k]);
                uv?.Add(chart.Uv[k]);
                l?.Add(new Vector2((chart.X + .5f + k % chart.Cols) / AtlasWidth, (chart.Y + .5f + k / chart.Cols) / AtlasHeight));
            }
            foreach (int index in chart.Triangles) indices.Add(remap[index]);
        }

        private void CreateRenderers()
        {
            bool textured = Stage >= MapStage.Materials;
            for (int i = 0; i < bakeMeshes.Count; i++)
            {
                var finish = bakeFinishes[i];
                var material = Own(new Material(surface) { name = finish.Name });
                material.SetTexture("_BaseMap", finish.Base);
                material.SetTexture("_BspLightMap", lightmaps[0]);
                material.SetTexture("_BumpLight1", lightmaps[0]);
                material.SetTexture("_BumpLight2", lightmaps[1]);
                material.SetTexture("_BumpLight3", lightmaps[2]);
                material.EnableKeyword("_SOURCE_BUMP");
                material.SetTexture("_NormalMap", finish.Normal);
                material.SetVector("_NormalFlags", new Vector4(textured ? 1 : 0, 0, 0, finish.GlossMask ? 1 : 0));
                material.SetFloat("_SelfIllum", finish.Emissive ? 1 : 0);
                if (textured) material.SetVector("_SourceTint", finish.Tint.linear);
                ApplyFog(material, finish.NoFog || Stage < MapStage.Lighting);
                var part = new GameObject(finish.Name + " " + worldGroups[i]);
                part.transform.SetParent(transform, false);
                part.AddComponent<MeshFilter>().sharedMesh = bakeMeshes[i];
                var renderer = part.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.lightProbeUsage = LightProbeUsage.Off;
                renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                part.isStatic = true;
                world.Add(renderer);
                worldMaterials.Add(material);
            }
        }

        internal void ApplyFog(Material material, bool disabled)
        {
            bool off = disabled || FogMax <= 0;
            material.SetFloat("_SourceNoFog", off ? 1 : 0);
            material.SetVector("_SourceFog", new Vector4(FogStart, FogEnd, FogMax, 0));
            material.SetVector("_FogPrimary", FogColor.linear);
            material.SetVector("_FogSecondary", FogColor.linear);
            material.SetVector("_FogDirection", new Vector4(0, 0, 1, 1));
        }

        private IEnumerator CaptureProbes()
        {
            if (probes.Count == 0) yield break;
            var cubes = new Cubemap[probes.Count];
            var camera = new GameObject("Monster map probe camera").AddComponent<Camera>();
            camera.transform.SetParent(transform, false);
            camera.enabled = false;
            camera.fieldOfView = 90f;
            camera.nearClipPlane = .05f;
            camera.farClipPlane = 120f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = FogMax > 0 ? FogColor : Color.black;
            camera.allowHDR = false;
            camera.allowMSAA = false;
            camera.stereoTargetEye = StereoTargetEyeMask.None;
            camera.cullingMask = 1 << gameObject.layer;
            int size = ProbeResolution;
            var target = new RenderTexture(size, size, 24, RenderTextureFormat.ARGB32) { name = "Monster map probe face" };
            var faces = new Texture2D[6];
            for (int f = 0; f < 6; f++) faces[f] = new Texture2D(size, size, TextureFormat.RGBA32, false, false);
            var axes = new[] { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            var ups = new[] { Vector3.up, Vector3.up, Vector3.back, Vector3.forward, Vector3.up, Vector3.up };
            var basis = new (Vector3 Right, Vector3 Up, Vector3 Forward)[6];
            for (int p = 0; p < probes.Count; p++)
            {
                for (int f = 0; f < 6; f++)
                {
                    camera.transform.SetPositionAndRotation(probes[p], Quaternion.LookRotation(axes[f], ups[f]));
                    basis[f] = (camera.transform.right, camera.transform.up, camera.transform.forward);
                    camera.targetTexture = target;
                    camera.Render();
                    var previous = RenderTexture.active;
                    RenderTexture.active = target;
                    faces[f].ReadPixels(new Rect(0, 0, size, size), 0, 0);
                    faces[f].Apply(false);
                    RenderTexture.active = previous;
                }
                camera.targetTexture = null;
                cubes[p] = Own(ResampleSourceCube(faces, basis, size, Export));
                yield return null;
            }
            Object.DestroyImmediate(target);
            foreach (var face in faces) Object.DestroyImmediate(face);
            Object.DestroyImmediate(camera.gameObject);
            CreateReflectionProbes(cubes);

            for (int i = 0; i < world.Count; i++)
            {
                var finish = bakeFinishes[i];
                if (finish.Reflect <= 0) continue;
                var material = worldMaterials[i];
                material.EnableKeyword("_SOURCE_REFLECTION");
                material.SetTexture("_Environment", cubes[Mathf.Clamp(worldGroups[i], 0, cubes.Length - 1)]);
                material.SetVector("_EnvTint", finish.ReflectTint * finish.Reflect);
                material.SetVector("_EnvResponse", new Vector4(finish.Contrast, .9f, finish.Fresnel, 0));
                material.SetFloat("_EnvMip", finish.Blur);
            }
        }

        private void CreateReflectionProbes(Cubemap[] cubes)
        {
            for (int p = 0; p < probes.Count; p++)
            {
                float nearest = 28f;
                for (int q = 0; q < probes.Count; q++)
                {
                    if (q == p) continue;
                    var d = probes[q] - probes[p];
                    d.y = 0;
                    nearest = Mathf.Min(nearest, d.magnitude);
                }
                float reach = Mathf.Clamp(nearest * .8f, 3f, 14f);
                var holder = new GameObject("Reflection probe " + p);
                holder.transform.SetParent(transform, false);
                holder.transform.localPosition = probes[p];
                var probe = holder.AddComponent<ReflectionProbe>();
                probe.mode = ReflectionProbeMode.Custom;
                probe.customBakedTexture = cubes[p];
                probe.size = new Vector3(reach * 2, 12f, reach * 2);
                probe.blendDistance = 1.5f;
                probe.boxProjection = false;
                probe.importance = 1;
            }
        }

        private static Cubemap ResampleSourceCube(Texture2D[] faces, (Vector3 Right, Vector3 Up, Vector3 Forward)[] basis, int size, bool readable)
        {
            var cube = new Cubemap(size, TextureFormat.RGBA32, true) { name = "Monster map cubemap", filterMode = FilterMode.Trilinear };
            var pixels = new Color[size * size];
            var sources = new Color[6][];
            for (int f = 0; f < 6; f++) sources[f] = faces[f].GetPixels();
            for (int face = 0; face < 6; face++)
            {
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float a = (x + .5f) * 2f / size - 1f, b = (y + .5f) * 2f / size - 1f;
                        Vector3 c = face switch
                        {
                            0 => new Vector3(1, -b, -a),
                            1 => new Vector3(-1, -b, a),
                            2 => new Vector3(a, 1, b),
                            3 => new Vector3(a, -1, -b),
                            4 => new Vector3(a, -b, 1),
                            _ => new Vector3(-a, -b, -1)
                        };
                        var w = new Vector3(c.x, c.z, c.y);
                        int best = 0;
                        float bestDot = -2;
                        for (int f = 0; f < 6; f++)
                        {
                            float d = Vector3.Dot(w, basis[f].Forward);
                            if (d > bestDot) { bestDot = d; best = f; }
                        }
                        var frame = basis[best];
                        float sx = Vector3.Dot(w, frame.Right) / bestDot, sy = Vector3.Dot(w, frame.Up) / bestDot;
                        float px = Mathf.Clamp((sx * .5f + .5f) * size - .5f, 0, size - 1.001f);
                        float py = Mathf.Clamp((sy * .5f + .5f) * size - .5f, 0, size - 1.001f);
                        int ix = (int)px, iy = (int)py;
                        float fx = px - ix, fy = py - iy;
                        var src = sources[best];
                        var top = Color.Lerp(src[ix + iy * size], src[ix + 1 + iy * size], fx);
                        var bottom = Color.Lerp(src[ix + (iy + 1) * size], src[ix + 1 + (iy + 1) * size], fx);
                        pixels[x + y * size] = Color.Lerp(top, bottom, fy);
                    }
                cube.SetPixels(pixels, (CubemapFace)face);
            }
            cube.Apply(true, !readable);
            return cube;
        }

        private void PlaceProps()
        {
            foreach (var spot in props)
            {
                var original = load?.Invoke(spot.Name);
                if (!original) { missingProps.Add(spot.Name); continue; }
                var root = new GameObject(spot.Name + " prop").transform;
                root.SetParent(transform, false);
                var filters = original.GetComponentsInChildren<MeshFilter>(true);
                var bounds = new Bounds();
                bool any = false;
                var parts = new List<(Mesh Mesh, Material[] Materials, Matrix4x4 Local)>();
                foreach (var filter in filters)
                {
                    if (!filter.sharedMesh || !filter.TryGetComponent<MeshRenderer>(out var source)) continue;
                    var local = original.transform.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                    parts.Add((filter.sharedMesh, source.sharedMaterials, local));
                    var meshBounds = filter.sharedMesh.bounds;
                    for (int c = 0; c < 8; c++)
                    {
                        var corner = meshBounds.center + Vector3.Scale(meshBounds.extents,
                            new Vector3((c & 1) == 0 ? -1 : 1, (c & 2) == 0 ? -1 : 1, (c & 4) == 0 ? -1 : 1));
                        var p = local.MultiplyPoint3x4(corner);
                        if (!any) { bounds = new Bounds(p, Vector3.zero); any = true; }
                        else bounds.Encapsulate(p);
                    }
                }
                if (!any) { missingProps.Add(spot.Name); Object.DestroyImmediate(root.gameObject); continue; }
                float scale = spot.Size / Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z, .01f);
                if (spot.Fixed && spot.Occlude)
                {
                    var extent = bounds.size * scale;
                    float footprint = Mathf.Max(extent.x, extent.z) * .8f;
                    Occluders.Add(new Bounds(spot.Position + Vector3.up * extent.y * .5f, new Vector3(footprint, extent.y * .95f, footprint)));
                }
                if (!StaticProps) { Object.DestroyImmediate(root.gameObject); continue; }
                var rotation = Quaternion.Euler(0, spot.Yaw, 0);
                var offset = new Vector3(-bounds.center.x, -bounds.min.y, -bounds.center.z) * scale;
                root.localPosition = spot.Position;
                root.localRotation = rotation;
                foreach (var (mesh, materials, local) in parts)
                {
                    var part = new GameObject(mesh.name);
                    part.transform.SetParent(root, false);
                    part.transform.localPosition = offset + (Vector3)local.GetColumn(3) * scale;
                    Vector3 cx = local.GetColumn(0), cy = local.GetColumn(1), cz = local.GetColumn(2);
                    var partRotation = Quaternion.LookRotation(cz, cy);
                    float mirror = Vector3.Dot(cx, partRotation * Vector3.right) < 0 ? -1f : 1f;
                    part.transform.localRotation = partRotation;
                    part.transform.localScale = new Vector3(cx.magnitude * mirror, cy.magnitude, cz.magnitude) * scale;
                    part.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var renderer = part.AddComponent<MeshRenderer>();
                    var converted = new Material[materials.Length];
                    for (int m = 0; m < materials.Length; m++) converted[m] = PropMaterial(materials[m]);
                    renderer.sharedMaterials = converted;
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                    PropParts++;
                }
            }
        }

        private readonly Dictionary<Material, Material> propMaterials = new();
        private readonly HashSet<string> missingProps = new();

        private Material PropMaterial(Material original)
        {
            if (!original) return null;
            if (propMaterials.TryGetValue(original, out var copy)) return copy;
            copy = Own(new Material(surface) { name = original.name + " (Source)" });
            Texture texture = null;
            string chosen = null;
            int best = -1;
            foreach (string property in original.GetTexturePropertyNames())
            {
                var candidate = original.GetTexture(property);
                if (!candidate) continue;
                string key = property.ToLowerInvariant();
                int score = key is "_basemap" or "_maintex" ? 3 : key.Contains("albedo") || key.Contains("diffuse") || key.Contains("base") ? 2 :
                    key.Contains("normal") || key.Contains("bump") || key.Contains("mask") || key.Contains("metal") || key.Contains("occlusion") ||
                    key.Contains("emission") || key.Contains("detail") ? -1 : 1;
                if (score > best) { best = score; texture = candidate; chosen = property; }
            }
            if (texture && best >= 0)
            {
                copy.SetTexture("_BaseMap", texture);
                copy.SetTextureScale("_BaseMap", original.GetTextureScale(chosen));
                copy.SetTextureOffset("_BaseMap", original.GetTextureOffset(chosen));
            }
            Color tint = Color.white;
            foreach (string property in new[] { "_BaseColor", "_Color" })
                if (original.HasProperty(property)) { tint = original.GetColor(property); break; }
            copy.SetVector("_SourceTint", new Vector4(tint.linear.r, tint.linear.g, tint.linear.b, 1));
            ApplyFog(copy, Stage < MapStage.Lighting);
            propMaterials.Add(original, copy);
            return copy;
        }

        private void CreateRealtimeLights()
        {
            var live = new List<MapLight>();
            foreach (var light in Lights) if (light.Realtime) live.Add(light);
            MonsterMapLights.Create(gameObject, live, realtime);
        }

        private void BuildGlows()
        {
            foreach (var asset in MonsterMapGlows.Create(transform, surface, glows)) Own(asset);
        }

        internal NavMeshData BakeNavigation()
        {
            var sources = new List<NavMeshBuildSource>();
            foreach (var box in collision.GetComponentsInChildren<BoxCollider>())
                sources.Add(new NavMeshBuildSource
                {
                    shape = NavMeshBuildSourceShape.Box,
                    size = box.size,
                    transform = box.transform.localToWorldMatrix * Matrix4x4.Translate(box.center)
                });
            foreach (var mesh in collision.GetComponentsInChildren<MeshCollider>())
                sources.Add(new NavMeshBuildSource
                {
                    shape = NavMeshBuildSourceShape.Mesh,
                    sourceObject = mesh.sharedMesh,
                    transform = mesh.transform.localToWorldMatrix
                });
            var bounds = new Bounds(transform.TransformPoint(Area.center), Area.size + Vector3.one);
            return Own(NavMeshBuilder.BuildNavMeshData(NavMesh.GetSettingsByID(0), sources, bounds, Vector3.zero, Quaternion.identity));
        }

        internal static Vector4[] ComputeTangents(Vector3[] v, Vector3[] n, Vector2[] uv, List<int> tris)
        {
            var tan = new Vector3[v.Length];
            var bit = new Vector3[v.Length];
            for (int i = 0; i < tris.Count; i += 3)
            {
                int a = tris[i], b = tris[i + 1], c = tris[i + 2];
                Vector3 e1 = v[b] - v[a], e2 = v[c] - v[a];
                Vector2 d1 = uv[b] - uv[a], d2 = uv[c] - uv[a];
                float r = d1.x * d2.y - d2.x * d1.y;
                if (Mathf.Abs(r) < 1e-9f) continue;
                r = 1f / r;
                var sdir = (e1 * d2.y - e2 * d1.y) * r;
                var tdir = (e2 * d1.x - e1 * d2.x) * r;
                tan[a] += sdir; tan[b] += sdir; tan[c] += sdir;
                bit[a] += tdir; bit[b] += tdir; bit[c] += tdir;
            }
            var result = new Vector4[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                var normal = n[i];
                var t = tan[i] - normal * Vector3.Dot(normal, tan[i]);
                if (t.sqrMagnitude < 1e-12f) t = Vector3.Cross(normal, Mathf.Abs(normal.y) < .9f ? Vector3.up : Vector3.right);
                t.Normalize();
                float w = Vector3.Dot(Vector3.Cross(normal, t), bit[i]) < 0 ? -1f : 1f;
                result[i] = new Vector4(t.x, t.y, t.z, w);
            }
            return result;
        }

        protected virtual void OnDestroy()
        {
            foreach (var asset in owned)
                if (asset)
                {
                    if (Application.isPlaying) Object.Destroy(asset);
                    else Object.DestroyImmediate(asset);
                }
            owned.Clear();
        }
    }

    internal sealed class MonsterMapData
    {
        private const int Magic = 0x4D544D42, Version = 3;
        internal const int SurvivorSlots = 24;

        internal string Title;
        internal Vector3 MonsterSpawn;
        internal Vector3[] Survivors = new Vector3[SurvivorSlots];
        internal Color FogColor;
        internal float FogStart, FogEnd, FogMax;
        internal readonly List<MapLight> Lights = new();
        internal readonly List<(Vector3 Position, float Size, Color Color)> Glows = new();
        internal readonly List<MonsterMap.PropSpot> Props = new();
        internal readonly List<MonsterMap.CameraSpot> Cameras = new();
        internal readonly List<MonsterMap.MonitorSpot> Monitors = new();
        internal readonly List<MonsterMap.BloodSpot> Blood = new();
        internal AmbientGrid Grid;

        internal Vector3 Survivor(int index) => Survivors[Mathf.Clamp(index, 0, Survivors.Length - 1)];

        internal static MonsterMapData From(MonsterMap map)
        {
            var data = new MonsterMapData
            {
                Title = map.Title,
                MonsterSpawn = map.MonsterSpawn,
                FogColor = map.FogColor,
                FogStart = map.FogStart,
                FogEnd = map.FogEnd,
                FogMax = map.FogMax,
                Grid = map.AmbientData
            };
            for (int i = 0; i < SurvivorSlots; i++) data.Survivors[i] = map.SurvivorSpawn(i);
            foreach (var light in map.Lights) if (light.Realtime) data.Lights.Add(light);
            data.Glows.AddRange(map.Glows);
            data.Props.AddRange(map.Props);
            data.Cameras.AddRange(map.Cameras);
            data.Monitors.AddRange(map.Monitors);
            data.Blood.AddRange(map.BloodSpots);
            return data;
        }

        internal byte[] Write()
        {
            using var stream = new MemoryStream();
            using var writer = new BinaryWriter(stream);
            void V(Vector3 v) { writer.Write(v.x); writer.Write(v.y); writer.Write(v.z); }
            void C(Color c) { writer.Write(c.r); writer.Write(c.g); writer.Write(c.b); writer.Write(c.a); }
            writer.Write(Magic);
            writer.Write(Version);
            writer.Write(Title ?? "");
            V(MonsterSpawn);
            writer.Write(Survivors.Length);
            foreach (var s in Survivors) V(s);
            C(FogColor);
            writer.Write(FogStart); writer.Write(FogEnd); writer.Write(FogMax);
            writer.Write(Lights.Count);
            foreach (var light in Lights)
            {
                writer.Write((int)light.Kind);
                V(light.Position); V(light.Direction); V(light.Right); V(light.Forward);
                C(light.Color);
                writer.Write(light.Intensity); writer.Write(light.Range); writer.Write(light.Angle);
                writer.Write((int)light.Motion); writer.Write(light.Phase); writer.Write(light.Speed);
            }
            writer.Write(Glows.Count);
            foreach (var (position, size, color) in Glows) { V(position); writer.Write(size); C(color); }
            writer.Write(Props.Count);
            foreach (var prop in Props)
            {
                writer.Write(prop.Name ?? "");
                V(prop.Position);
                writer.Write(prop.Yaw); writer.Write(prop.Size);
                writer.Write(prop.Occlude); writer.Write(prop.Fixed);
            }
            writer.Write(Cameras.Count);
            foreach (var camera in Cameras)
            {
                writer.Write(camera.Label ?? "");
                V(camera.Position);
                var q = camera.Rotation;
                writer.Write(q.x); writer.Write(q.y); writer.Write(q.z); writer.Write(q.w);
                writer.Write(camera.Fov);
            }
            writer.Write(Monitors.Count);
            foreach (var monitor in Monitors) { V(monitor.Center); V(monitor.Right); V(monitor.Up); writer.Write(monitor.Camera); }
            writer.Write(Blood.Count);
            foreach (var spot in Blood) { V(spot.Position); V(spot.Normal); writer.Write(spot.Size); writer.Write(spot.Roll); writer.Write(spot.Variant); }
            writer.Write(Grid != null);
            if (Grid != null)
            {
                V(Grid.Origin);
                writer.Write(Grid.Cell); writer.Write(Grid.Step);
                writer.Write(Grid.Width); writer.Write(Grid.Height); writer.Write(Grid.Depth);
                writer.Write(Grid.Cube.Length);
                foreach (var c in Grid.Cube) { writer.Write(c.r); writer.Write(c.g); writer.Write(c.b); }
            }
            writer.Flush();
            return stream.ToArray();
        }

        internal static MonsterMapData Read(byte[] bytes)
        {
            using var reader = new BinaryReader(new MemoryStream(bytes));
            Vector3 V() => new(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
            Color C() => new(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
            if (reader.ReadInt32() != Magic) throw new InvalidDataException("Not Be The Monster map data.");
            int version = reader.ReadInt32();
            if (version is not (2 or Version)) throw new InvalidDataException($"Unsupported Be The Monster map data version {version}.");
            var data = new MonsterMapData { Title = reader.ReadString(), MonsterSpawn = V() };
            data.Survivors = new Vector3[reader.ReadInt32()];
            for (int i = 0; i < data.Survivors.Length; i++) data.Survivors[i] = V();
            data.FogColor = C();
            data.FogStart = reader.ReadSingle(); data.FogEnd = reader.ReadSingle(); data.FogMax = reader.ReadSingle();
            int lights = reader.ReadInt32();
            for (int i = 0; i < lights; i++)
            {
                var light = new MapLight { Kind = (LightKind)reader.ReadInt32(), Position = V(), Direction = V(), Right = V(), Forward = V(), Color = C() };
                light.Intensity = reader.ReadSingle(); light.Range = reader.ReadSingle(); light.Angle = reader.ReadSingle();
                light.Motion = (LightMotion)reader.ReadInt32(); light.Phase = reader.ReadSingle(); light.Speed = reader.ReadSingle();
                light.Baked = false;
                light.Realtime = true;
                data.Lights.Add(light);
            }
            int glows = reader.ReadInt32();
            for (int i = 0; i < glows; i++) data.Glows.Add((V(), reader.ReadSingle(), C()));
            int props = reader.ReadInt32();
            for (int i = 0; i < props; i++)
                data.Props.Add(new MonsterMap.PropSpot
                {
                    Name = reader.ReadString(), Position = V(), Yaw = reader.ReadSingle(), Size = reader.ReadSingle(),
                    Occlude = reader.ReadBoolean(), Fixed = reader.ReadBoolean()
                });
            if (version >= 3)
            {
                int cameras = reader.ReadInt32();
                for (int i = 0; i < cameras; i++)
                    data.Cameras.Add(new MonsterMap.CameraSpot
                    {
                        Label = reader.ReadString(), Position = V(),
                        Rotation = new Quaternion(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle()),
                        Fov = reader.ReadSingle()
                    });
                int monitors = reader.ReadInt32();
                for (int i = 0; i < monitors; i++)
                    data.Monitors.Add(new MonsterMap.MonitorSpot { Center = V(), Right = V(), Up = V(), Camera = reader.ReadInt32() });
                int blood = reader.ReadInt32();
                for (int i = 0; i < blood; i++)
                    data.Blood.Add(new MonsterMap.BloodSpot
                    {
                        Position = V(), Normal = V(), Size = reader.ReadSingle(), Roll = reader.ReadSingle(), Variant = reader.ReadInt32()
                    });
            }
            if (reader.ReadBoolean())
            {
                var grid = new AmbientGrid { Origin = V(), Cell = reader.ReadSingle(), Step = reader.ReadSingle() };
                grid.Width = reader.ReadInt32(); grid.Height = reader.ReadInt32(); grid.Depth = reader.ReadInt32();
                grid.Cube = new Color[reader.ReadInt32()];
                for (int i = 0; i < grid.Cube.Length; i++) grid.Cube[i] = new Color(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), 1);
                data.Grid = grid;
            }
            return data;
        }
    }

    internal sealed class MonsterMapLights : MonoBehaviour
    {
        private const int Capacity = 16;
        private static readonly int Count = Shader.PropertyToID("_SourceDynamicCount");
        private static readonly int Positions = Shader.PropertyToID("_SourceLightPositions");
        private static readonly int Colors = Shader.PropertyToID("_SourceLightColors");
        private static readonly int Cones = Shader.PropertyToID("_SourceLightCones");
        private readonly List<MapLight> lights = new();
        private readonly List<(MapLight Light, float Distance)> sorted = new();
        private readonly Vector4[] positions = new Vector4[Capacity], colors = new Vector4[Capacity], cones = new Vector4[Capacity];

        internal void Add(MapLight light) => lights.Add(light);

        internal static MonsterMapLights Create(GameObject root, IEnumerable<MapLight> source, List<Light> created = null)
        {
            var binder = root.AddComponent<MonsterMapLights>();
            foreach (var light in source)
            {
                var unity = new GameObject("Realtime " + light.Kind).AddComponent<Light>();
                unity.transform.SetParent(root.transform, false);
                unity.transform.localPosition = light.Position;
                unity.transform.localRotation = Quaternion.LookRotation(light.Direction.sqrMagnitude > 0 ? light.Direction : Vector3.down,
                    Mathf.Abs(Vector3.Dot(light.Direction, Vector3.up)) > .9f ? Vector3.forward : Vector3.up);
                unity.type = light.Kind == LightKind.Spot ? LightType.Spot : LightType.Point;
                unity.range = light.Range;
                unity.spotAngle = light.Angle;
                unity.innerSpotAngle = light.Angle * .6f;
                unity.color = light.Color;
                unity.intensity = light.Intensity;
                unity.shadows = LightShadows.None;
                unity.renderMode = LightRenderMode.ForcePixel;
                light.Unity = unity;
                created?.Add(unity);
                binder.Add(light);
            }
            return binder;
        }

        private void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += Bind;
            RenderPipelineManager.endCameraRendering += Clear;
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= Bind;
            RenderPipelineManager.endCameraRendering -= Clear;
            Shader.SetGlobalFloat(Count, 0);
        }

        internal static float Level(MapLight light, float time)
        {
            float t = time * light.Speed + light.Phase;
            switch (light.Motion)
            {
                case LightMotion.Flicker:
                    {
                        int beat = Mathf.FloorToInt(t * 7f);
                        float roll = MonsterMapTextures.Rand(beat, 3, 17);
                        if (roll > .86f) return MonsterMapTextures.Rand(beat, Mathf.FloorToInt(t * 40f), 18) > .45f ? .08f : 1f;
                        return .92f + .08f * Mathf.PerlinNoise(t * 3f, 1.7f);
                    }
                case LightMotion.Pulse:
                    return .55f + .45f * Mathf.Pow(Mathf.Sin(t * Mathf.PI) * .5f + .5f, 2f);
                case LightMotion.Buzz:
                    return .9f + .1f * Mathf.PerlinNoise(t * 9f, .3f);
                default:
                    return 1f;
            }
        }

        private void Update()
        {
            float time = Application.isPlaying ? Time.time : 0f;
            foreach (var light in lights)
            {
                if (!light.Unity) continue;
                light.Unity.intensity = light.Intensity * Level(light, time);
                if (light.Motion == LightMotion.Beacon)
                    light.Unity.transform.localRotation = Quaternion.Euler(18f, (time * light.Speed * 220f + light.Phase * 360f) % 360f, 0f);
            }
        }

        internal void Bind(ScriptableRenderContext context, Camera camera)
        {
            sorted.Clear();
            var eye = camera.transform.position;
            foreach (var light in lights)
            {
                var unity = light.Unity;
                if (!unity || !unity.isActiveAndEnabled || unity.intensity <= 0) continue;
                float distance = (unity.transform.position - eye).sqrMagnitude;
                float limit = unity.range + 25f;
                if (distance < limit * limit) sorted.Add((light, distance));
            }
            sorted.Sort((a, b) => a.Distance.CompareTo(b.Distance));
            int count = Mathf.Min(Capacity, sorted.Count);
            for (int i = 0; i < count; i++)
            {
                var unity = sorted[i].Light.Unity;
                var at = unity.transform.position;
                var direction = unity.transform.forward;
                bool spot = unity.type == LightType.Spot;
                float outer = spot ? Mathf.Cos(unity.spotAngle * .5f * Mathf.Deg2Rad) : -1f;
                float inner = spot ? Mathf.Max(outer + .0001f, Mathf.Cos(unity.innerSpotAngle * .5f * Mathf.Deg2Rad)) : -1f;
                var color = unity.color.linear * unity.intensity;
                positions[i] = new Vector4(at.x, at.y, at.z, 1f / (unity.range * unity.range));
                colors[i] = new Vector4(color.r, color.g, color.b, inner);
                cones[i] = new Vector4(direction.x, direction.y, direction.z, outer);
            }
            Shader.SetGlobalFloat(Count, count);
            if (count == 0) return;
            Shader.SetGlobalVectorArray(Positions, positions);
            Shader.SetGlobalVectorArray(Colors, colors);
            Shader.SetGlobalVectorArray(Cones, cones);
        }

        private void Clear(ScriptableRenderContext context, Camera camera) => Shader.SetGlobalFloat(Count, 0);
    }

    internal sealed class MonsterMapAmbient : MonoBehaviour
    {
        private static readonly int[] SHFirst = { Shader.PropertyToID("unity_SHAr"), Shader.PropertyToID("unity_SHAg"), Shader.PropertyToID("unity_SHAb") };
        private static readonly int[] SHSecond = { Shader.PropertyToID("unity_SHBr"), Shader.PropertyToID("unity_SHBg"), Shader.PropertyToID("unity_SHBb") };
        private static readonly int SHThird = Shader.PropertyToID("unity_SHC");
        private static readonly int AmbientCube = Shader.PropertyToID("_SourceAmbientCube");
        private static readonly int ProbeWeight = Shader.PropertyToID("_SourceProbeWeight");
        private AmbientGrid grid;
        private MaterialPropertyBlock block;
        private readonly Vector4[] cube = new Vector4[6];
        private readonly Color[] colors = new Color[6];
        private readonly Dictionary<Renderer, (MaterialPropertyBlock Original, LightProbeUsage Usage, bool Fixed)> tracked = new();
        private readonly List<Renderer> expired = new();
        private float next;

        internal void Initialize(AmbientGrid data)
        {
            grid = data;
            block = new MaterialPropertyBlock();
        }

        internal void Sample(Vector3 world, Color[] result)
        {
            var local = transform.InverseTransformPoint(world) - grid.Origin;
            float fx = Mathf.Clamp(local.x / grid.Cell, 0, grid.Width - 1.001f);
            float fy = Mathf.Clamp(local.y / grid.Step, 0, grid.Height - 1.001f);
            float fz = Mathf.Clamp(local.z / grid.Cell, 0, grid.Depth - 1.001f);
            int x = (int)fx, y = (int)fy, z = (int)fz;
            fx -= x; fy -= y; fz -= z;
            int x1 = Mathf.Min(x + 1, grid.Width - 1), y1 = Mathf.Min(y + 1, grid.Height - 1), z1 = Mathf.Min(z + 1, grid.Depth - 1);
            for (int a = 0; a < 6; a++)
            {
                Color C(int px, int py, int pz) => grid.Cube[(px + (py + pz * grid.Height) * grid.Width) * 6 + a];
                var c00 = Color.Lerp(C(x, y, z), C(x1, y, z), fx);
                var c10 = Color.Lerp(C(x, y1, z), C(x1, y1, z), fx);
                var c01 = Color.Lerp(C(x, y, z1), C(x1, y, z1), fx);
                var c11 = Color.Lerp(C(x, y1, z1), C(x1, y1, z1), fx);
                result[a] = Color.Lerp(Color.Lerp(c00, c10, fy), Color.Lerp(c01, c11, fy), fz);
            }
        }

        internal void Track(Renderer renderer, bool fixedPosition)
        {
            if (!renderer || tracked.ContainsKey(renderer) || grid == null) return;
            var original = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(original);
            tracked.Add(renderer, (original, renderer.lightProbeUsage, fixedPosition));
            Apply(renderer);
        }

        internal void Apply(Renderer renderer)
        {
            if (grid == null || !renderer) return;
            Sample(renderer.bounds.center, colors);
            for (int i = 0; i < 6; i++) cube[i] = colors[i];
            renderer.GetPropertyBlock(block);
            block.SetVectorArray(AmbientCube, cube);
            block.SetFloat(ProbeWeight, 1);
            var difference = Vector4.zero;
            for (int channel = 0; channel < 3; channel++)
            {
                float x = (colors[0][channel] + colors[1][channel]) * .5f;
                float y = (colors[4][channel] + colors[5][channel]) * .5f;
                float z = (colors[2][channel] + colors[3][channel]) * .5f;
                float xy = (x + y) * .5f;
                block.SetVector(SHFirst[channel], new Vector4((colors[0][channel] - colors[1][channel]) * .5f,
                    (colors[4][channel] - colors[5][channel]) * .5f, (colors[2][channel] - colors[3][channel]) * .5f, xy));
                block.SetVector(SHSecond[channel], new Vector4(0f, 0f, z - xy, 0f));
                difference[channel] = (x - y) * .5f;
            }
            block.SetVector(SHThird, difference);
            renderer.lightProbeUsage = LightProbeUsage.CustomProvided;
            renderer.SetPropertyBlock(block);
        }

        private void Update()
        {
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + .1f;
            foreach (var pair in tracked)
            {
                if (!pair.Key) { expired.Add(pair.Key); continue; }
                if (!pair.Value.Fixed && pair.Key.isVisible) Apply(pair.Key);
            }
            foreach (var renderer in expired) tracked.Remove(renderer);
            expired.Clear();
        }

        internal void Release(Renderer renderer)
        {
            if (!renderer || !tracked.TryGetValue(renderer, out var state)) return;
            renderer.lightProbeUsage = state.Usage;
            renderer.SetPropertyBlock(state.Original);
            tracked.Remove(renderer);
        }

        private void OnDisable()
        {
            foreach (var pair in tracked)
                if (pair.Key)
                {
                    pair.Key.lightProbeUsage = pair.Value.Usage;
                    pair.Key.SetPropertyBlock(pair.Value.Original);
                }
            tracked.Clear();
        }
    }

    internal sealed class MonsterMapGlows : MonoBehaviour
    {
        private readonly List<Transform> glows = new();
        internal void Add(Transform glow) => glows.Add(glow);

        internal static List<Object> Create(Transform parent, Shader surface, IEnumerable<(Vector3 Position, float Size, Color Color)> source)
        {
            var assets = new List<Object>();
            var sprite = MonsterMapTextures.GlowSprite();
            assets.Add(sprite);
            var material = new Material(surface) { name = "Lamp glow" };
            assets.Add(material);
            material.SetTexture("_BaseMap", sprite);
            material.SetFloat("_SourceUnlit", 1);
            material.SetFloat("_SourceNoFog", 1);
            material.SetFloat("_SrcBlend", (float)BlendMode.One);
            material.SetFloat("_DstBlend", (float)BlendMode.One);
            material.SetFloat("_ZWrite", 0);
            material.SetFloat("_Cull", 0);
            material.renderQueue = (int)RenderQueue.Transparent;
            var quad = new Mesh { name = "Glow quad" };
            assets.Add(quad);
            quad.SetVertices(new List<Vector3> { new(-.5f, -.5f, 0), new(.5f, -.5f, 0), new(.5f, .5f, 0), new(-.5f, .5f, 0) });
            quad.SetUVs(0, new List<Vector2> { new(0, 0), new(1, 0), new(1, 1), new(0, 1) });
            quad.SetTriangles(new[] { 0, 2, 1, 0, 3, 2 }, 0);
            quad.RecalculateNormals();
            quad.bounds = new Bounds(Vector3.zero, Vector3.one * 2);
            var root = new GameObject("Glows");
            root.transform.SetParent(parent, false);
            var billboard = root.AddComponent<MonsterMapGlows>();
            var tints = new Dictionary<Color, Material>();
            foreach (var (position, size, color) in source)
            {
                if (!tints.TryGetValue(color, out var tinted))
                {
                    tinted = new Material(material);
                    assets.Add(tinted);
                    tinted.SetVector("_SourceTint", color);
                    tints.Add(color, tinted);
                }
                var glow = new GameObject("Glow");
                glow.transform.SetParent(root.transform, false);
                glow.transform.localPosition = position;
                glow.transform.localScale = Vector3.one * size;
                glow.AddComponent<MeshFilter>().sharedMesh = quad;
                var renderer = glow.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = tinted;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                billboard.Add(glow.transform);
            }
            return assets;
        }

        private void OnEnable() => RenderPipelineManager.beginCameraRendering += Face;
        private void OnDisable() => RenderPipelineManager.beginCameraRendering -= Face;

        private void Face(ScriptableRenderContext context, Camera camera)
        {
            var eye = camera.transform.position;
            var up = camera.transform.up;
            foreach (var glow in glows)
                if (glow) glow.rotation = Quaternion.LookRotation(glow.position - eye, up);
        }
    }

    internal sealed class MonsterMapPropSync : MonoBehaviour
    {
        private const float SendInterval = .1f, ResendInterval = 4f, OwnerTimeout = 3f, SettleTime = .75f, ArmDelay = 2.5f;
        private const float MoveDistance = .03f, MoveAngle = 4f;
        private static MonsterMapPropSync active;

        private sealed class Entry
        {
            internal GameObject Prop;
            internal Rigidbody Body;
            internal string Owner, LastMover;
            internal int Sequence;
            internal Vector3 RestPosition, Target, Velocity, LastPosition;
            internal Quaternion RestRotation, TargetRotation, LastRotation;
            internal float Heard, Still;
            internal bool WasKinematic, Following, Placed;
        }

        private readonly List<Entry> entries = new();
        private readonly StringBuilder moving = new(), settled = new();
        private string map;
        private float armed, nextSend, nextResend;
        private bool online;

        internal void Initialize(string mapKey, IEnumerable<GameObject> props)
        {
            map = mapKey;
            foreach (var prop in props)
                entries.Add(new Entry { Prop = prop, Body = prop ? prop.GetComponent<Rigidbody>() : null });
            armed = Time.time + ArmDelay;
            active = this;
        }

        private void OnDisable()
        {
            if (active == this) active = null;
            foreach (var entry in entries) StopFollowing(entry);
        }

        private static string Local => PhysNetworking.LocalNetworkId;

        private void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime, blend = 1f - Mathf.Exp(-18f * dt);
            foreach (var entry in entries)
            {
                if (!entry.Following || !entry.Body) continue;
                var predicted = entry.Target + entry.Velocity * Mathf.Min(Time.time - entry.Heard, .2f);
                entry.Body.MovePosition(Vector3.Lerp(entry.Body.position, predicted, blend));
                entry.Body.MoveRotation(Quaternion.Slerp(entry.Body.rotation, entry.TargetRotation, blend));
            }
        }

        private void Update()
        {
            bool ready = PhysNetworking.MapPropTransportReady;
            if (!ready)
            {
                if (online) foreach (var entry in entries) { StopFollowing(entry); entry.Owner = null; }
                online = false;
                return;
            }
            float now = Time.time;
            if (!online)
            {
                online = true;
                armed = Mathf.Max(armed, now + .5f);
            }
            if (now < armed) return;

            string local = Local;
            moving.Clear();
            settled.Clear();
            bool sendMoving = now >= nextSend, resend = now >= nextResend;
            if (sendMoving) nextSend = now + SendInterval;
            if (resend) nextResend = now + ResendInterval;

            for (int i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                if (!entry.Prop || !entry.Body) continue;
                var t = entry.Prop.transform;
                if (!entry.Placed)
                {
                    entry.Placed = true;
                    entry.RestPosition = entry.LastPosition = t.position;
                    entry.RestRotation = entry.LastRotation = t.rotation;
                }

                if (entry.Owner != null && entry.Owner != local)
                {
                    if (now - entry.Heard > OwnerTimeout) Release(entry, t.position, t.rotation, null);
                    continue;
                }

                if (entry.Owner == null)
                {
                    bool moved = (t.position - entry.RestPosition).sqrMagnitude > MoveDistance * MoveDistance ||
                        Quaternion.Angle(t.rotation, entry.RestRotation) > MoveAngle;
                    if (!moved)
                    {
                        if (resend && entry.LastMover == local) Append(settled, i, entry, t, true);
                        continue;
                    }
                    entry.Owner = local;
                    entry.LastMover = local;
                    entry.Sequence++;
                    entry.Still = 0;
                }

                bool still = (t.position - entry.LastPosition).sqrMagnitude < 2.5e-7f &&
                    Quaternion.Angle(t.rotation, entry.LastRotation) < .2f &&
                    (entry.Body.isKinematic || entry.Body.linearVelocity.sqrMagnitude < .001f && entry.Body.angularVelocity.sqrMagnitude < .01f);
                entry.LastPosition = t.position;
                entry.LastRotation = t.rotation;
                entry.Still = still ? entry.Still + Time.deltaTime : 0;
                if (entry.Still >= SettleTime)
                {
                    entry.Owner = null;
                    entry.RestPosition = t.position;
                    entry.RestRotation = t.rotation;
                    Append(settled, i, entry, t, true);
                }
                else if (sendMoving) Append(moving, i, entry, t, false);
            }
            if (moving.Length > 0) PhysNetworking.SendMapProps(map, moving.ToString(), true);
            if (settled.Length > 0) PhysNetworking.SendMapProps(map, settled.ToString(), false);
        }

        private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

        private static void Append(StringBuilder builder, int index, Entry entry, Transform t, bool rest)
        {
            if (builder.Length > 14000) return;
            if (builder.Length > 0) builder.Append(';');
            var p = t.position;
            var q = t.rotation;
            var v = rest || entry.Body.isKinematic ? Vector3.zero : entry.Body.linearVelocity;
            builder.Append(index.ToString(Invariant)).Append(',').Append(entry.Sequence.ToString(Invariant)).Append(',')
                .Append(rest ? '1' : '0');
            foreach (float value in new[] { p.x, p.y, p.z, q.x, q.y, q.z, q.w, v.x, v.y, v.z })
                builder.Append(',').Append(value.ToString("0.####", Invariant));
        }

        internal static void Receive(string sender, string mapKey, string payload)
        {
            if (!active || active.map != mapKey || Time.time < active.armed) return;
            foreach (string item in payload.Split(';'))
            {
                var fields = item.Split(',');
                if (fields.Length != 13 ||
                    !int.TryParse(fields[0], NumberStyles.Integer, Invariant, out int index) ||
                    index < 0 || index >= active.entries.Count ||
                    !int.TryParse(fields[1], NumberStyles.Integer, Invariant, out int sequence)) continue;
                var values = new float[10];
                bool valid = true;
                for (int f = 0; f < 10 && valid; f++)
                    valid = float.TryParse(fields[3 + f], NumberStyles.Float, Invariant, out values[f]) && !float.IsNaN(values[f]) &&
                        Mathf.Abs(values[f]) < 100000f;
                if (!valid) continue;
                active.Apply(active.entries[index], sender, sequence, fields[2] == "1",
                    new Vector3(values[0], values[1], values[2]), new Quaternion(values[3], values[4], values[5], values[6]),
                    new Vector3(values[7], values[8], values[9]));
            }
        }

        private void Apply(Entry entry, string sender, int sequence, bool rest, Vector3 position, Quaternion rotation, Vector3 velocity)
        {
            if (!entry.Prop || !entry.Body) return;
            if (sequence < entry.Sequence) return;
            string local = Local;
            if (sequence == entry.Sequence && entry.Owner == local && string.CompareOrdinal(sender, local) > 0) return;
            if (sequence == entry.Sequence && entry.Owner == null && rest && entry.LastMover == local && sender != local &&
                string.CompareOrdinal(sender, local) > 0) return;
            rotation = rotation.normalized;
            entry.Sequence = sequence;
            entry.LastMover = sender;
            if (rest)
            {
                Release(entry, position, rotation, sender);
                return;
            }
            entry.Owner = sender;
            entry.Heard = Time.time;
            entry.Target = position;
            entry.TargetRotation = rotation;
            entry.Velocity = velocity;
            if (!entry.Following)
            {
                entry.WasKinematic = entry.Body.isKinematic;
                entry.Body.isKinematic = true;
                entry.Following = true;
            }
        }

        private void Release(Entry entry, Vector3 position, Quaternion rotation, string mover)
        {
            StopFollowing(entry);
            entry.Owner = null;
            if (mover != null) entry.LastMover = mover;
            entry.Prop.transform.SetPositionAndRotation(position, rotation);
            entry.Body.position = position;
            entry.Body.rotation = rotation;
            if (!entry.Body.isKinematic)
            {
                entry.Body.linearVelocity = Vector3.zero;
                entry.Body.angularVelocity = Vector3.zero;
                entry.Body.Sleep();
            }
            entry.RestPosition = entry.LastPosition = position;
            entry.RestRotation = entry.LastRotation = rotation;
            entry.Placed = true;
            entry.Still = 0;
        }

        private static void StopFollowing(Entry entry)
        {
            if (!entry.Following) return;
            entry.Following = false;
            if (entry.Body) entry.Body.isKinematic = entry.WasKinematic;
        }
    }

    internal static class MonsterMapTextures
    {
        internal sealed class Canvas
        {
            internal readonly int Size;
            internal readonly Color[] Color;
            internal readonly float[] Height, Gloss, Glow;
            internal Canvas(int size)
            {
                Size = size;
                Color = new Color[size * size];
                Height = new float[size * size];
                Gloss = new float[size * size];
                Glow = new float[size * size];
            }
        }

        internal struct Result
        {
            internal Texture2D Albedo, Normal;
            internal Color Average;
        }

        private static readonly Vector2[] Gradients = BuildGradients();

        private static Vector2[] BuildGradients()
        {
            var table = new Vector2[256];
            for (int i = 0; i < table.Length; i++)
            {
                float angle = i * Mathf.PI * 2f / table.Length + .37f;
                table[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            }
            return table;
        }

        internal static uint Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1274126177);
                h = (h ^ (h >> 13)) * 1274126177u;
                return h ^ (h >> 16);
            }
        }

        internal static float Rand(int x, int y, int seed) => (Hash(x, y, seed) & 0xFFFFFF) / 16777216f;
        private static int Wrap(int value, int period) { int m = value % period; return m < 0 ? m + period : m; }
        private static float Fade(float t) => t * t * t * (t * (t * 6f - 15f) + 10f);

        internal static float Perlin(float x, float y, int px, int py, int seed)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            int ax = Wrap(x0, px), bx = Wrap(x0 + 1, px), ay = Wrap(y0, py), by = Wrap(y0 + 1, py);
            Vector2 g00 = Gradients[Hash(ax, ay, seed) & 255], g10 = Gradients[Hash(bx, ay, seed) & 255];
            Vector2 g01 = Gradients[Hash(ax, by, seed) & 255], g11 = Gradients[Hash(bx, by, seed) & 255];
            float n00 = g00.x * fx + g00.y * fy, n10 = g10.x * (fx - 1) + g10.y * fy;
            float n01 = g01.x * fx + g01.y * (fy - 1), n11 = g11.x * (fx - 1) + g11.y * (fy - 1);
            float u = Fade(fx), v = Fade(fy);
            return Mathf.Lerp(Mathf.Lerp(n00, n10, u), Mathf.Lerp(n01, n11, u), v) * 1.42f;
        }

        internal static float Fbm(float u, float v, int fx, int fy, int octaves, int seed, float gain = .5f)
        {
            float sum = 0, amplitude = 1, norm = 0;
            for (int o = 0; o < octaves; o++)
            {
                sum += amplitude * Perlin(u * fx, v * fy, fx, fy, seed + o * 1013);
                norm += amplitude;
                amplitude *= gain;
                fx *= 2;
                fy *= 2;
            }
            return sum / norm;
        }

        internal static float Ridge(float u, float v, int f, int octaves, int seed) =>
            1f - Mathf.Abs(Fbm(u, v, f, f, octaves, seed)) * 2.2f;

        internal static void Worley(float u, float v, int cells, int seed, out float f1, out float f2, out uint id)
        {
            float x = u * cells, y = v * cells;
            int cx = Mathf.FloorToInt(x), cy = Mathf.FloorToInt(y);
            f1 = f2 = 9f;
            id = 0;
            for (int j = -1; j <= 1; j++)
                for (int i = -1; i <= 1; i++)
                {
                    int gx = cx + i, gy = cy + j;
                    int wx = Wrap(gx, cells), wy = Wrap(gy, cells);
                    uint h = Hash(wx, wy, seed);
                    float px = gx + (h & 1023) / 1023f, py = gy + ((h >> 10) & 1023) / 1023f;
                    float d = Mathf.Sqrt((px - x) * (px - x) + (py - y) * (py - y));
                    if (d < f1) { f2 = f1; f1 = d; id = h; }
                    else if (d < f2) f2 = d;
                }
        }

        private static float Smooth(float a, float b, float t) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, t));
        private static Color Rgb(float r, float g, float b) => new(r, g, b, 1f);
        private static float EdgeDistance(float t) => Mathf.Min(t, 1f - t);

        internal static Result Create(string kind, int size, int seed)
        {
            var canvas = new Canvas(size);
            float strength = Paint(kind, canvas, seed);
            return Bake(kind, canvas, strength);
        }

        private delegate void Pixel(float u, float v, int x, int y, out Color color, out float height, out float gloss, out float glow);

        private static void Fill(Canvas canvas, Pixel pixel)
        {
            int n = canvas.Size;
            Parallel.For(0, n, y =>
            {
                for (int x = 0; x < n; x++)
                {
                    pixel((x + .5f) / n, (y + .5f) / n, x, y, out var color, out float height, out float gloss, out float glow);
                    int i = x + y * n;
                    canvas.Color[i] = color;
                    canvas.Height[i] = height;
                    canvas.Gloss[i] = gloss;
                    canvas.Glow[i] = glow;
                }
            });
        }

        private static float Paint(string kind, Canvas canvas, int s)
        {
            switch (kind)
            {
                case "concrete_floor":
                    Fill(canvas, (float u, float v, int x, int y, out Color c, out float h, out float g, out float e) =>
                    {
                        float broad = Fbm(u, v, 3, 3, 5, s), fine = Fbm(u, v, 40, 40, 3, s + 1);
                        Worley(u, v, 120, s + 2, out float f1, out _, out uint id);
                        float speck = Smooth(.32f, .05f, f1) * ((id & 255) / 255f - .45f);
                        float stain = Smooth(.12f, .42f, Fbm(u, v, 2, 2, 5, s + 3));
                        float trowel = Fbm(u + Fbm(u, v, 4, 4, 2, s + 9) * .06f, v, 6, 18, 3, s + 4);
                        float scuff = Smooth(.22f, .5f, Fbm(u, v, 5, 48, 3, s + 5)) * Smooth(0f, .3f, Fbm(u, v, 3, 3, 2, s + 6));
                        float joint = Mathf.Max(Smooth(.0045f, .0012f, EdgeDistance(u)), Smooth(.0045f, .0012f, EdgeDistance(v)));
                        float crack = Smooth(.02f, .0f, Mathf.Abs(Fbm(u, v, 7, 7, 4, s + 7))) * Smooth(.25f, .45f, Fbm(u, v, 2, 2, 3, s + 8));
                        float tone = .62f + broad * .1f + fine * .025f + speck * .08f + trowel * .035f - stain * .08f - scuff * .05f;
                        tone *= 1f - joint * .4f - crack * .14f;
                        c = Rgb(tone * 1.0f, tone * .995f, tone * .97f);
                        h = fine * .25f + speck * .6f + trowel * .15f - joint * 4f - crack * 1.5f;
                        g = Mathf.Clamp01(.62f + broad * .35f - stain * .2f - joint - scuff * .25f);
                        e = 0;
                    });
                    return 2.2f;

                case "concrete_wall":
                    Fill(canvas, (float u, float v, int x, int y, out Color c, out float h, out float g, out float e) =>
                    {
                        float cloud = Fbm(u, v, 3, 3, 5, s), fine = Fbm(u, v, 48, 48, 3, s + 1);
                        Worley(u, v, 70, s + 2, out float f1, out _, out uint id);
                        float pore = Smooth(.16f, .04f, f1) * ((id & 3) == 0 ? 1f : 0f);
                        float streak = Smooth(.05f, .45f, Fbm(u, v, 28, 2, 3, s + 3)) * (.5f + .5f * Smooth(-.2f, .3f, Fbm(u, v, 3, 2, 2, s + 4)));
                        float seam = Mathf.Max(Smooth(.003f, .0008f, EdgeDistance(u)), Smooth(.003f, .0008f, EdgeDistance((v * 2f) % 1f)));
                        float tie = 0;
                        for (int i = 0; i < 2; i++)
                            for (int j = 0; j < 4; j++)
                            {
                                float d = Mathf.Sqrt((u - (.25f + .5f * i)) * (u - (.25f + .5f * i)) + (v - (.125f + .25f * j)) * (v - (.125f + .25f * j)));
                                tie = Mathf.Max(tie, Smooth(.0075f, .0045f, d) + .35f * Smooth(.013f, .009f, d) * Smooth(.006f, .009f, d));
                            }
                        float panel = (Hash(Mathf.FloorToInt(u * 1f), Mathf.FloorToInt(v * 2f), s + 11) & 255) / 255f - .5f;
                        float tone = .52f + cloud * .11f + fine * .02f + panel * .035f - streak * .08f - pore * .18f;
                        tone *= 1f - seam * .32f - tie * .5f;
                        c = Rgb(tone, tone * 1.005f, tone * .985f);
                        h = fine * .3f - pore * 1.2f - seam * 1.4f - tie * 1.6f + cloud * .2f;
                        g = .25f + cloud * .1f;
                        e = 0;
                    });
                    return 2.4f;

                case "ceiling_slab":
                    Fill(canvas, (float u, float v, int x, int y, out Color c, out float h, out float g, out float e) =>
                    {
                        float cloud = Fbm(u, v, 3, 3, 4, s), fine = Fbm(u, v, 40, 40, 3, s + 1);
                        float seam = Smooth(.004f, .001f, EdgeDistance(v));
                        float water = Smooth(.2f, .5f, Fbm(u, v, 2, 2, 4, s + 2));
                        float tone = (.43f + cloud * .08f + fine * .02f - water * .07f) * (1f - seam * .45f);
                        c = Rgb(tone, tone, tone * .985f);
                        h = fine * .3f - seam * 2f;
                        g = .2f;
                        e = 0;
                    });
                    return 1.8f;

                case "steel_dark":
                    Fill(canvas, (float u, float v, int x, int y, out Color c, out float h, out float g, out float e) =>
                    {
                        float brushed = Fbm(u, v, 3, 90, 2, s), mottle = Fbm(u, v, 6, 6, 3, s + 1);
                        float chip = Smooth(.44f, .5f, Fbm(u, v, 14, 14, 4, s + 2));
                        float scratch = Smooth(.02f, 0f, Mathf.Abs(Fbm(u * .3f + v, v, 2, 30, 2, s + 3))) * Smooth(.15f, .4f, Fbm(u, v, 4, 4, 2, s + 4));
                        float paint = .1f + mottle * .02f + brushed * .01f;
                        float metal = .42f + brushed * .1f;
                        float tone = Mathf.Lerp(paint, metal, Mathf.Max(chip, scratch * .7f));
                        c = Rgb(tone * .97f, tone, tone * 1.04f);
                        h = -chip * .8f - scratch * .4f + brushed * .1f;
                        g = .45f + chip * .4f;
                        e = 0;
                    });
                    return 2.0f;

                case "rack_blue":
                    Fill(canvas, (float u, float v, int x, int y, out Color c, out float h, out float g, out float e) =>
                    {
                        float brushed = Fbm(u, v, 3, 70, 2, s), mottle = Fbm(u, v, 5, 5, 3, s + 1);
                        float chip = Smooth(.47f, .53f, Fbm(u, v, 16, 16, 4, s + 2));
                        float tone = .11f + mottle * .02f + brushed * .008f;
                        c = Color.Lerp(Rgb(tone * .85f, tone * .93f, tone * 1.12f), Rgb(.45f, .46f, .47f), chip);
                        h = -chip * .7f + brushed * .1f;
                        g = .5f + chip * .3f;
                        e = 0;
                    });
                    return 2.0f;

                case "wood_shelf":
                    Fill(canvas, (float u, float v, int x, int y, out Color c, out float h, out float g, out float e) =>
                    {
                        float board = Mathf.Floor(v * 4f);
                        float local = v * 4f - board;
                        float warp = Fbm(u, v, 2, 8, 3, s + (int)board * 7) * .6f;
                        float rings = Mathf.Sin((local * 9f + warp * 3f + Fbm(u, v, 3, 12, 2, s + 1) * 2f) * Mathf.PI * 2f) * .5f + .5f;
                        float grain = Fbm(u, v, 2, 160, 2, s + 2);
                        float boardTone = (Hash((int)board, 0, s + 3) & 255) / 255f - .5f;
                        Worley(u * 1f, v, 5, s + 4, out float knot, out _, out _);
                        float knots = Smooth(.13f, .04f, knot);
                        float gap = Smooth(.03f, .006f, EdgeDistance(local));
                        float dirt = Smooth(.1f, .45f, Fbm(u, v, 3, 3, 4, s + 5));
                        float tone = .62f + boardTone * .09f + rings * .07f + grain * .05f - knots * .25f - dirt * .1f;
                        c = Rgb(tone * 1.07f, tone * .66f, tone * .33f);
                        c = Color.Lerp(c, Rgb(.18f, .11f, .06f), gap * .85f);
                        h = rings * .25f + grain * .35f - gap * 3f - knots * .4f;
                        g = .12f;
                        e = 0;
                    });
                    return 2.4f;

                case "hazard":
                    Fill(canvas, (float u, float v, int x, int y, out Color c, out float h, out float g, out float e) =>
                    {
                        float t = (u + v) * 4f;
                        float stripe = Smooth(.47f, .53f, Mathf.Abs((t % 1f) - .5f) * 2f);
                        float wear = Smooth(.3f, .42f, Fbm(u, v, 6, 6, 5, s) + Fbm(u, v, 30, 30, 2, s + 1) * .25f);
                        float dirt = Smooth(-.1f, .4f, Fbm(u, v, 4, 4, 4, s + 2));
                        float scratch = Smooth(.015f, 0f, Mathf.Abs(Fbm(u, v * .2f, 3, 12, 2, s + 3))) * .7f;
                        Color paint = Color.Lerp(Rgb(.88f, .66f, .07f), Rgb(.055f, .055f, .05f), stripe);
                        Color metal = Rgb(.4f, .41f, .41f);
                        c = Color.Lerp(paint, metal, Mathf.Max(wear * .9f, scratch));
                        c *= 1f - dirt * .28f;
                        c.a = 1;
                        h = -wear * .6f - scratch * .4f;
                        g = .35f + wear * .3f;
                        e = 0;
                    });
                    return 1.6f;

                case "metal_panel":
                    Fill(canvas, (float u, float v, int x, int y, out Color c, out float h, out float g, out float e) =>
                    {
                        float brushed = Fbm(u, v, 2, 120, 2, s), smudge = Fbm(u, v, 4, 4, 4, s + 1);
                        float pu = (u * 2f) % 1f;
                        float seam = Mathf.Max(Smooth(.006f, .002f, EdgeDistance(pu)), Smooth(.006f, .002f, EdgeDistance(v)));
                        float rivet = 0;
                        float ru = Mathf.Min(pu, 1f - pu) - .025f;
                        float rv = (v * 20f) % 1f - .5f;
                        rivet = Smooth(.012f, .007f, Mathf.Sqrt(ru * ru * 400f + rv * rv) / 20f);
                        float panelTone = (Hash(Mathf.FloorToInt(u * 2f), 0, s + 2) & 255) / 255f - .5f;
                        float tone = .6f + brushed * .05f + smudge * .07f + panelTone * .04f;
                        tone *= 1f - seam * .55f;
                        tone += rivet * .12f;
                        c = Rgb(tone * .98f, tone, tone * 1.02f);
                        h = brushed * .15f - seam * 2.5f + rivet * 1.5f;
                        g = .55f + smudge * .3f - seam;
                        e = 0;
                    });
                    return 2.0f;

                case "beam_paint":
                    Fill(canvas, (float u, float v, int x, int y, out Color c, out float h, out float g, out float e) =>
                    {
                        float mottle = Fbm(u, v, 4, 4, 4, s), fine = Fbm(u, v, 40, 40, 2, s + 1);
                        float rust = Smooth(.38f, .5f, Fbm(u, v, 8, 8, 5, s + 2));
                        float tone = .31f + mottle * .05f + fine * .015f;
                        c = Color.Lerp(Rgb(tone * .92f, tone, tone * 1.08f), Rgb(.32f, .17f, .09f), rust);
                        h = fine * .2f - rust * .6f;
                        g = .35f - rust * .3f;
                        e = 0;
                    });
                    return 1.6f;

                case "rollup_door":
                    Fill(canvas, (float u, float v, int x, int y, out Color c, out float h, out float g, out float e) =>
                    {
                        float rib = Mathf.Sin(v * Mathf.PI * 2f * 16f);
                        float groove = Smooth(.92f, 1f, Mathf.Abs(rib));
                        float streak = Smooth(.0f, .4f, Fbm(u, v, 30, 3, 3, s));
                        float mottle = Fbm(u, v, 3, 3, 4, s + 1);
                        float tone = .43f + mottle * .05f - streak * .07f - groove * .05f;
                        c = Rgb(tone * .9f, tone * .98f, tone * 1.06f);
                        h = rib * .8f;
                        g = .4f;
                        e = 0;
                    });
                    return 1.4f;

                case "lamp":
                    Fill(canvas, (float u, float v, int x, int y, out Color c, out float h, out float g, out float e) =>
                    {
                        float frame = Mathf.Max(Smooth(.07f, .05f, EdgeDistance(u)), Smooth(.14f, .1f, EdgeDistance(v)));
                        float prism = .96f + .04f * Mathf.Sin(u * 120f) * Mathf.Sin(v * 60f);
                        c = Color.Lerp(Rgb(prism, prism, 1f), Rgb(.55f, .56f, .58f), frame);
                        h = frame;
                        g = 0;
                        e = 1f - frame;
                    });
                    return 1f;

                case "exit_sign":
                    Fill(canvas, (float u, float v, int x, int y, out Color c, out float h, out float g, out float e) =>
                    {
                        float border = Mathf.Max(Smooth(.06f, .04f, EdgeDistance(u)), Smooth(.12f, .08f, EdgeDistance(v)));
                        float glyph = Glyphs("EXIT", (u - .14f) / .72f, (v - .22f) / .56f);
                        c = border > .5f ? Rgb(.75f, .76f, .77f) : Color.Lerp(Rgb(.85f, .07f, .05f), Rgb(1f, .9f, .85f), glyph);
                        h = border;
                        g = 0;
                        e = border > .5f ? 0f : 1f;
                    });
                    return 1f;

                case "flesh_wall":
                    Fill(canvas, (float u, float v, int x, int y, out Color c, out float h, out float g, out float e) =>
                    {
                        float warp = Fbm(u, v, 3, 3, 3, s) * .07f;
                        float drip = Fbm(u + warp, v, 22, 3, 4, s + 1);
                        float rib = Mathf.Sin((u + Fbm(u, v, 2, 4, 3, s + 2) * .18f) * Mathf.PI * 2f * 7f);
                        Worley(u + warp, v + warp * .5f, 16, s + 3, out float f1, out float f2, out _);
                        float nodule = Smooth(.75f, .0f, f1);
                        float vein = Smooth(.045f, .0f, Mathf.Abs(Fbm(u + warp, v, 5, 5, 5, s + 4)));
                        float vein2 = Smooth(.025f, .0f, Mathf.Abs(Fbm(u, v - warp, 9, 9, 3, s + 5))) * .6f;
                        float tone = Fbm(u, v, 4, 4, 5, s + 6);
                        float crust = Smooth(.18f, .38f, Fbm(u + warp, v, 3, 6, 5, s + 7) + drip * .3f);
                        Color dark = Rgb(.17f, .07f, .055f), flesh = Rgb(.44f, .2f, .15f), pink = Rgb(.6f, .38f, .32f);
                        c = Color.Lerp(dark, flesh, Mathf.Clamp01(.55f + tone * 1.3f + drip * .5f));
                        c = Color.Lerp(c, pink, nodule * nodule * .3f);
                        c = Color.Lerp(c, Rgb(.74f, .64f, .54f), crust * .7f);
                        c = Color.Lerp(c, Rgb(.22f, .03f, .06f), Mathf.Max(vein, vein2) * .75f);
                        c.a = 1;
                        h = rib * .35f + nodule * .45f + drip * .6f + vein * .45f + vein2 * .25f + crust * .2f;
                        g = Mathf.Clamp01(.7f + tone * .5f - crust * .3f + vein * .2f);
                        e = 0;
                    });
                    return 3.2f;

                case "flesh_floor":
                    Fill(canvas, (float u, float v, int x, int y, out Color c, out float h, out float g, out float e) =>
                    {
                        float warp = Fbm(u, v, 3, 3, 3, s + 4) * .12f;
                        Worley(u + warp, v - warp, 5, s, out float f1, out float f2, out uint id);
                        float rim = Smooth(.07f, .0f, f2 - f1) * Smooth(-.2f, .25f, Fbm(u, v, 4, 4, 3, s + 5));
                        float mud = Fbm(u, v, 3, 3, 6, s + 1), fine = Fbm(u, v, 40, 40, 3, s + 2);
                        float ripple = Mathf.Sin((f1 * 9f + mud * 3f) * Mathf.PI * 2f) * .5f + .5f;
                        float height = rim * .35f + mud * .55f + ripple * .05f + fine * .1f;
                        float water = Smooth(-.14f, -.26f, mud + fine * .15f);
                        float vein = Smooth(.025f, .0f, Mathf.Abs(Fbm(u, v, 5, 5, 4, s + 3))) * (1f - water);
                        Color mudColor = Color.Lerp(Rgb(.18f, .085f, .06f), Rgb(.42f, .24f, .17f), Mathf.Clamp01(.5f + mud * 1.5f + fine * .3f));
                        mudColor = Color.Lerp(mudColor, Rgb(.6f, .48f, .38f), rim * .22f + ripple * .05f);
                        mudColor = Color.Lerp(mudColor, Rgb(.2f, .03f, .05f), vein * .6f);
                        c = Color.Lerp(mudColor, mudColor * .72f, water);
                        c.a = 1;
                        h = water > .5f ? -.2f : height;
                        g = Mathf.Lerp(.55f + mud * .3f, 1f, water);
                        e = 0;
                    });
                    return 2.6f;

                case "calcite":
                    Fill(canvas, (float u, float v, int x, int y, out Color c, out float h, out float g, out float e) =>
                    {
                        float band = Mathf.Sin((v * 14f + Fbm(u, v, 3, 3, 3, s) * 2.5f) * Mathf.PI * 2f) * .5f + .5f;
                        float ripple = Fbm(u, v, 12, 4, 3, s + 1);
                        float tone = .78f + ripple * .08f;
                        c = Color.Lerp(Rgb(tone, tone * .9f, tone * .78f), Rgb(.62f, .4f, .27f), band * .35f);
                        h = ripple * .6f + band * .2f;
                        g = .85f;
                        e = 0;
                    });
                    return 2f;

                case "pustule":
                    Fill(canvas, (float u, float v, int x, int y, out Color c, out float h, out float g, out float e) =>
                    {
                        Worley(u, v, 5, s, out float f1, out float f2, out _);
                        float sac = Smooth(.5f, .05f, f1);
                        float vein = Smooth(.035f, .0f, Mathf.Abs(Fbm(u, v, 6, 6, 4, s + 1))) * (1f - sac * .7f);
                        float mottle = Fbm(u, v, 14, 14, 3, s + 2);
                        c = Color.Lerp(Rgb(.55f, .2f, .1f), Rgb(1f, .78f, .36f), sac);
                        c = Color.Lerp(c, Rgb(.35f, .04f, .06f), vein * .8f);
                        c *= .9f + mottle * .2f;
                        h = sac * .8f + vein * .4f + mottle * .1f;
                        g = .9f;
                        e = Mathf.Clamp01(sac * 1.15f - vein * .6f);
                    });
                    return 2f;

                case "bulb":
                    Fill(canvas, (float u, float v, int x, int y, out Color c, out float h, out float g, out float e) =>
                    {
                        float hot = Smooth(.45f, .05f, Mathf.Abs(v - .5f));
                        float cage = Mathf.Max(Smooth(.035f, .015f, EdgeDistance((u * 6f) % 1f)), Smooth(.03f, .012f, EdgeDistance((v * 3f) % 1f)));
                        c = Color.Lerp(Rgb(1f, .86f, .62f), Rgb(.08f, .07f, .065f), cage);
                        h = cage;
                        g = .2f;
                        e = (.55f + hot * .45f) * (1f - cage);
                    });
                    return 1f;

                case "wallpaper":
                    Fill(canvas, (float u, float v, int x, int y, out Color c, out float h, out float g, out float e) =>
                    {
                        float strip = (u * 4f) % 1f;
                        float seam = Smooth(.004f, .001f, EdgeDistance(strip));
                        float cell = (u * 32f) % 1f, row = (v * 44f) % 1f;
                        float pin = Smooth(.06f, .02f, Mathf.Abs(cell - .5f) * 2f) * .6f;
                        float diamond = Smooth(.22f, .17f, Mathf.Abs(cell - .5f) + Mathf.Abs(row - .5f));
                        diamond *= Smooth(.1f, .14f, Mathf.Abs(cell - .5f) + Mathf.Abs(row - .5f));
                        float age = Fbm(u, v, 3, 3, 5, s);
                        float drip = Fbm(u, v, 18, 2, 3, s + 4) + (1f - v) * .1f;
                        float leak = Smooth(.15f, .32f, drip + Fbm(u, v, 2, 1, 3, s + 5) * .6f) * Smooth(.25f, .75f, v) * .7f;
                        float damp = Smooth(.3f, .02f, v + Fbm(u, v, 3, 1, 3, s + 1) * .22f);
                        float tide = Smooth(.04f, .0f, Mathf.Abs(v + Fbm(u, v, 3, 1, 3, s + 1) * .22f - .25f)) * .6f;
                        float paper = Fbm(u, v, 120, 160, 2, s + 3);
                        float tone = .8f + age * .06f + paper * .015f - pin * .04f - diamond * .03f;
                        c = Rgb(tone, tone * .9f, tone * .47f);
                        c = Color.Lerp(c, Rgb(.6f, .49f, .23f), damp * .1f + leak * .06f);
                        c = Color.Lerp(c, Rgb(.5f, .38f, .17f), tide * .05f);
                        c = Color.Lerp(c, c * .82f, seam);
                        c.a = 1;
                        h = paper * .3f - seam * 1.2f + diamond * .15f;
                        g = damp * .2f;
                        e = 0;
                    });
                    return 1.4f;

                case "carpet":
                    Fill(canvas, (float u, float v, int x, int y, out Color c, out float h, out float g, out float e) =>
                    {
                        float fiber = Rand(x, y, s) - .5f;
                        float tuft = Fbm(u, v, 120, 120, 2, s + 1);
                        float damp = Smooth(.08f, .38f, Fbm(u, v, 3, 3, 5, s + 2));
                        float wear = Smooth(.1f, .4f, Fbm(u, v, 2, 5, 4, s + 3));
                        float tone = .56f + fiber * .1f + tuft * .07f + wear * .04f;
                        c = Rgb(tone * 1.0f, tone * .86f, tone * .5f);
                        c = Color.Lerp(c, Rgb(.36f, .29f, .14f), damp * .09f);
                        c.a = 1;
                        h = fiber * .5f + tuft * .6f;
                        g = 0;
                        e = 0;
                    });
                    return 1.8f;

                case "ceiling_tile":
                    Fill(canvas, (float u, float v, int x, int y, out Color c, out float h, out float g, out float e) =>
                    {
                        float tu = (u * 2f) % 1f, tv = (v * 2f) % 1f;
                        float bar = Mathf.Max(Smooth(.016f, .011f, EdgeDistance(tu)), Smooth(.016f, .011f, EdgeDistance(tv)));
                        float bevel = Mathf.Max(Smooth(.035f, .016f, EdgeDistance(tu)), Smooth(.035f, .016f, EdgeDistance(tv)));
                        Worley(u, v, 90, s, out float f1, out _, out uint id);
                        float fissure = Smooth(.22f, .1f, f1) * ((id & 1) == 0 ? 1f : 0f);
                        float stain = Smooth(.24f, .4f, Fbm(u, v, 3, 3, 5, s + 1));
                        float tile = (Hash(Mathf.FloorToInt(u * 2f), Mathf.FloorToInt(v * 2f), s + 2) & 255) / 255f - .5f;
                        float tone = .8f + tile * .03f + Fbm(u, v, 30, 30, 2, s + 3) * .02f - fissure * .12f;
                        c = Rgb(tone, tone * .97f, tone * .8f);
                        c = Color.Lerp(c, Rgb(.62f, .5f, .3f), stain * .1f);
                        c = Color.Lerp(c, Rgb(.86f, .85f, .8f), bar);
                        c.a = 1;
                        h = bar * 1.5f - bevel * (1f - bar) * 1f - fissure * .5f;
                        g = 0;
                        e = 0;
                    });
                    return 2.2f;

                case "troffer":
                    Fill(canvas, (float u, float v, int x, int y, out Color c, out float h, out float g, out float e) =>
                    {
                        float frame = Mathf.Max(Smooth(.06f, .04f, EdgeDistance(u)), Smooth(.035f, .022f, EdgeDistance(v)));
                        float prism = .95f + .05f * Mathf.Abs(Mathf.Sin(u * 160f) * Mathf.Sin(v * 320f));
                        c = Color.Lerp(Rgb(prism, prism * .985f, prism * .9f), Rgb(.82f, .81f, .76f), frame);
                        h = frame;
                        g = 0;
                        e = 1f - frame;
                    });
                    return 1f;

                case "glow":
                    Fill(canvas, (float u, float v, int x, int y, out Color c, out float h, out float g, out float e) =>
                    {
                        float shimmer = .95f + .05f * Fbm(u, v, 4, 4, 3, s);
                        c = Rgb(shimmer, shimmer, shimmer);
                        h = 0; g = .3f; e = 1f;
                    });
                    return 0f;

                case "plain":
                    Fill(canvas, (float u, float v, int x, int y, out Color c, out float h, out float g, out float e) =>
                    {
                        c = Rgb(.72f, .72f, .72f);
                        h = 0; g = 0; e = 0;
                    });
                    return 0f;

                default:
                    throw new ArgumentException("Unknown monster map texture " + kind);
            }
        }

        private static readonly string[] Font =
        {
            "E", "11111,10000,11110,10000,11111",
            "X", "10001,01010,00100,01010,10001",
            "I", "11111,00100,00100,00100,11111",
            "T", "11111,00100,00100,00100,00100",
        };

        private static float Glyphs(string text, float u, float v)
        {
            if (u < 0 || u >= 1 || v < 0 || v >= 1) return 0;
            int index = Mathf.FloorToInt(u * text.Length);
            float local = u * text.Length - index;
            if (local < .12f || local > .88f) return 0;
            local = (local - .12f) / .76f;
            string rows = null;
            for (int i = 0; i < Font.Length; i += 2)
                if (Font[i][0] == text[index]) rows = Font[i + 1];
            if (rows == null) return 0;
            int column = Mathf.Clamp(Mathf.FloorToInt(local * 5), 0, 4), line = 4 - Mathf.Clamp(Mathf.FloorToInt(v * 5), 0, 4);
            return rows[line * 6 + column] == '1' ? 1 : 0;
        }

        private static Result Bake(string kind, Canvas canvas, float strength)
        {
            int n = canvas.Size;
            var albedo = new Color32[n * n];
            var normal = new Color32[n * n];
            Color sum = default;
            object gate = new();
            bool emissive = kind is "lamp" or "troffer" or "exit_sign" or "pustule" or "bulb";
            Parallel.For(0, n, () => default(Color), (y, _, local) =>
            {
                for (int x = 0; x < n; x++)
                {
                    int i = x + y * n;
                    var c = canvas.Color[i];
                    albedo[i] = new Color32(ToByte(c.r), ToByte(c.g), ToByte(c.b), ToByte(emissive ? canvas.Glow[i] : 1f));
                    local += c.linear;
                    float l = canvas.Height[(x + n - 1) % n + y * n], r = canvas.Height[(x + 1) % n + y * n];
                    float d = canvas.Height[x + (y + n - 1) % n * n], up = canvas.Height[x + (y + 1) % n * n];
                    var nrm = new Vector3((l - r) * strength, (d - up) * strength, 1f).normalized;
                    normal[i] = new Color32(ToByte(nrm.x * .5f + .5f), ToByte(nrm.y * .5f + .5f), ToByte(nrm.z * .5f + .5f), ToByte(canvas.Gloss[i]));
                }
                return local;
            }, local => { lock (gate) sum += local; });

            var albedoTexture = new Texture2D(n, n, TextureFormat.RGBA32, true, false)
            { name = kind + " albedo", wrapMode = TextureWrapMode.Repeat, anisoLevel = 8, filterMode = FilterMode.Trilinear };
            albedoTexture.SetPixels32(albedo);
            albedoTexture.Apply(true, false);
            var normalTexture = new Texture2D(n, n, TextureFormat.RGBA32, true, true)
            { name = kind + " normal", wrapMode = TextureWrapMode.Repeat, anisoLevel = 8, filterMode = FilterMode.Trilinear };
            normalTexture.SetPixels32(normal);
            normalTexture.Apply(true, false);
            float count = n * n;
            return new Result { Albedo = albedoTexture, Normal = normalTexture, Average = new Color(sum.r / count, sum.g / count, sum.b / count, 1) };
        }

        private static byte ToByte(float value) => (byte)Mathf.Clamp(Mathf.RoundToInt(value * 255f), 0, 255);

        internal static Texture2D GlowSprite()
        {
            const int n = 64;
            var pixels = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + .5f) / n * 2 - 1, dy = (y + .5f) / n * 2 - 1;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Pow(Mathf.Clamp01(1 - d), 2.4f);
                    pixels[x + y * n] = new Color32(ToByte(a), ToByte(a), ToByte(a), 255);
                }
            var texture = new Texture2D(n, n, TextureFormat.RGBA32, true, true) { name = "Monster map glow", wrapMode = TextureWrapMode.Clamp };
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return texture;
        }
    }

    internal sealed class AmbientGrid
    {
        internal Vector3 Origin;
        internal float Cell, Step;
        internal int Width, Height, Depth;
        internal Color[] Cube;
    }

    internal sealed class MonsterMapBaker : IDisposable
    {
        private static readonly Vector3 Basis0 = new(.8164966f, 0f, .5773503f);
        private static readonly Vector3 Basis1 = new(-.4082483f, .7071068f, .5773503f);
        private static readonly Vector3 Basis2 = new(-.4082483f, -.7071068f, .5773503f);
        private const float Root3 = 1.7320508f;
        private const float Lift = .02f;
        private const int Block = 4096;

        private readonly MonsterMap map;
        private readonly List<Mesh> meshes;
        private readonly List<MapFinish> finishes;
        private readonly bool full;
        private readonly List<MapLight> lights = new();
        internal Texture2D[] Lightmaps;

        private int layer = -1;
        private readonly bool[] ignored = new bool[32];
        private GameObject root;
        private readonly Dictionary<int, int> colliderMesh = new();
        private Vector2[][] meshLuxels;
        private int[][] meshTriangles;
        private PhysicsScene scene;

        private int count, width, height;
        private Vector3[] position, normal, b0, b1, b2;
        private bool[] valid;
        private int[] pixel, chartOf;
        private Color[] dFlat, d0, d1, d2, iFlat, i0, i1, i2;
        private Color[] sample;
        private List<int>[] lightCells;
        private Vector3 cellOrigin;
        private int cellsX, cellsY, cellsZ;
        private const float CellSize = 4f;

        internal MonsterMapBaker(MonsterMap map, List<Mesh> meshes, List<MapFinish> finishes, bool full)
        {
            this.map = map;
            this.meshes = meshes;
            this.finishes = finishes;
            this.full = full;
            if (full)
                foreach (var light in map.Lights)
                    if (light.Baked) lights.Add(light);
        }

        internal IEnumerator Run()
        {
            CreateColliders();
            yield return null;
            GenerateLuxels();
            BuildLightCells();
            var pass = Validity();
            while (pass.MoveNext()) yield return null;
            if (full)
            {
                pass = Direct();
                while (pass.MoveNext()) yield return null;
                Dilate(dFlat, d0, d1, d2);
            }
            CopyToSample(dFlat, null);
            pass = Indirect(full ? map.IndirectRays : Mathf.Max(24, map.IndirectRays / 2), iFlat, i0, i1, i2);
            while (pass.MoveNext()) yield return null;
            Denoise(iFlat, i0, i1, i2);
            if (full)
            {
                CopyToSample(dFlat, iFlat);
                Array.Clear(iFlat, 0, count); Array.Clear(i0, 0, count); Array.Clear(i1, 0, count); Array.Clear(i2, 0, count);
                pass = Indirect(Mathf.Max(16, map.IndirectRays / 2), iFlat, i0, i1, i2);
                while (pass.MoveNext()) yield return null;
                Denoise(iFlat, i0, i1, i2);
            }
            Dilate(iFlat, i0, i1, i2);
            CopyToSample(dFlat, iFlat);
            WriteLightmaps();
        }

        private void CreateColliders()
        {
            for (int i = 31; i >= 8 && layer < 0; i--)
                if (string.IsNullOrEmpty(LayerMask.LayerToName(i))) layer = i;
            if (layer < 0) layer = 31;
            for (int i = 0; i < 32; i++)
            {
                ignored[i] = Physics.GetIgnoreLayerCollision(layer, i);
                Physics.IgnoreLayerCollision(layer, i, true);
            }
            root = new GameObject("Monster map bake colliders") { layer = layer };
            root.transform.SetParent(map.transform, false);
            meshLuxels = new Vector2[meshes.Count][];
            meshTriangles = new int[meshes.Count][];
            for (int i = 0; i < meshes.Count; i++)
            {
                if (!finishes[i].Shadow) continue;
                var go = new GameObject("Bake " + i) { layer = layer };
                go.transform.SetParent(root.transform, false);
                var collider = go.AddComponent<MeshCollider>();
                collider.sharedMesh = meshes[i];
                colliderMesh[collider.GetInstanceID()] = i;
                meshLuxels[i] = meshes[i].uv2;
                meshTriangles[i] = meshes[i].triangles;
            }
            foreach (var bounds in map.Occluders)
            {
                var go = new GameObject("Bake occluder") { layer = layer };
                go.transform.SetParent(root.transform, false);
                go.transform.localPosition = bounds.center;
                var box = go.AddComponent<BoxCollider>();
                box.size = new Vector3(Mathf.Abs(bounds.size.x), Mathf.Abs(bounds.size.y), Mathf.Abs(bounds.size.z));
                colliderMesh[box.GetInstanceID()] = -1;
            }
            Physics.SyncTransforms();
            scene = Physics.defaultPhysicsScene;
        }

        private void GenerateLuxels()
        {
            count = map.LuxelCount;
            width = map.AtlasWidth;
            height = map.AtlasHeight;
            position = new Vector3[count]; normal = new Vector3[count];
            b0 = new Vector3[count]; b1 = new Vector3[count]; b2 = new Vector3[count];
            valid = new bool[count]; pixel = new int[count]; chartOf = new int[count];
            dFlat = new Color[count]; d0 = new Color[count]; d1 = new Color[count]; d2 = new Color[count];
            iFlat = new Color[count]; i0 = new Color[count]; i1 = new Color[count]; i2 = new Color[count];
            sample = new Color[width * height];
            var charts = map.Charts;
            Parallel.For(0, charts.Count, c =>
            {
                var chart = charts[c];
                for (int j = 0; j < chart.Rows; j++)
                    for (int i = 0; i < chart.Cols; i++)
                    {
                        int k = chart.Luxel + i + j * chart.Cols;
                        chartOf[k] = c;
                        pixel[k] = chart.X + i + (chart.Y + j) * width;
                        Vector3 p, n, t;
                        float w;
                        if (chart.PerVertex)
                        {
                            int v = i + j * chart.Cols;
                            if (!chart.Valid[v]) continue;
                            n = chart.Normals[v];
                            p = chart.Points[v] + n * Lift;
                            var tangent = chart.Tangents[v];
                            t = new Vector3(tangent.x, tangent.y, tangent.z);
                            w = tangent.w;
                        }
                        else
                        {
                            float lu = chart.U.magnitude, lv = chart.V.magnitude;
                            float eu = Mathf.Min(.3f, .025f / lu), ev = Mathf.Min(.3f, .025f / lv);
                            float s = Mathf.Clamp(i / (chart.Cols - 1f), eu, 1 - eu);
                            float r = Mathf.Clamp(j / (chart.Rows - 1f), ev, 1 - ev);
                            n = chart.Normal;
                            p = chart.Origin + chart.U * s + chart.V * r + n * Lift;
                            t = chart.U / lu;
                            w = -1;
                        }
                        var b = Vector3.Cross(n, t) * w;
                        position[k] = p;
                        normal[k] = n;
                        b0[k] = (t * Basis0.x + b * Basis0.y + n * Basis0.z).normalized;
                        b1[k] = (t * Basis1.x + b * Basis1.y + n * Basis1.z).normalized;
                        b2[k] = (t * Basis2.x + b * Basis2.y + n * Basis2.z).normalized;
                        valid[k] = true;
                    }
            });
        }

        private void BuildLightCells()
        {
            var area = map.Area;
            cellOrigin = area.min - Vector3.one;
            cellsX = Mathf.CeilToInt((area.size.x + 2) / CellSize);
            cellsY = Mathf.CeilToInt((area.size.y + 2) / CellSize);
            cellsZ = Mathf.CeilToInt((area.size.z + 2) / CellSize);
            lightCells = new List<int>[cellsX * cellsY * cellsZ];
            for (int l = 0; l < lights.Count; l++)
            {
                var light = lights[l];
                float reach = light.Range + light.Right.magnitude + light.Forward.magnitude;
                var min = Vector3Int.FloorToInt((light.Position - Vector3.one * reach - cellOrigin) / CellSize);
                var max = Vector3Int.FloorToInt((light.Position + Vector3.one * reach - cellOrigin) / CellSize);
                for (int z = Mathf.Max(0, min.z); z <= Mathf.Min(cellsZ - 1, max.z); z++)
                    for (int y = Mathf.Max(0, min.y); y <= Mathf.Min(cellsY - 1, max.y); y++)
                        for (int x = Mathf.Max(0, min.x); x <= Mathf.Min(cellsX - 1, max.x); x++)
                        {
                            int index = x + (y + z * cellsY) * cellsX;
                            (lightCells[index] ??= new List<int>()).Add(l);
                        }
            }
        }

        private List<int> LightsAt(Vector3 p)
        {
            var c = Vector3Int.FloorToInt((p - cellOrigin) / CellSize);
            if (c.x < 0 || c.y < 0 || c.z < 0 || c.x >= cellsX || c.y >= cellsY || c.z >= cellsZ) return null;
            return lightCells[c.x + (c.y + c.z * cellsY) * cellsX];
        }

        private static float Hash01(int a, int b, int c) => MonsterMapTextures.Rand(a, b, c);

        private static Vector3 Cosine(float r1, float r2)
        {
            float phi = r1 * Mathf.PI * 2f, s = Mathf.Sqrt(r2);
            return new Vector3(Mathf.Cos(phi) * s, Mathf.Sin(phi) * s, Mathf.Sqrt(Mathf.Max(0, 1 - r2)));
        }

        private void Frame(int k, out Vector3 t, out Vector3 b)
        {
            var n = normal[k];
            t = Vector3.Cross(n, Mathf.Abs(n.y) < .95f ? Vector3.up : Vector3.right).normalized;
            b = Vector3.Cross(n, t);
        }

        private int RayMask => 1 << layer;

        private IEnumerator Schedule(NativeArray<RaycastCommand> commands, NativeArray<RaycastHit> hits, int length)
        {
            var handle = RaycastCommand.ScheduleBatch(commands.GetSubArray(0, length), hits.GetSubArray(0, length), 128, 1);
            while (!handle.IsCompleted) yield return null;
            handle.Complete();
        }

        private IEnumerator Validity()
        {
            const int rays = 12;
            var query = new QueryParameters(RayMask, false, QueryTriggerInteraction.Ignore, true);
            var commands = new NativeArray<RaycastCommand>(Block * rays, Allocator.Persistent);
            var hits = new NativeArray<RaycastHit>(Block * rays, Allocator.Persistent);
            var buffer = new RaycastCommand[Block * rays];
            var scene = this.scene;
            try
            {
                for (int start = 0; start < count; start += Block)
                {
                    int end = Mathf.Min(count, start + Block);
                    Parallel.For(start, end, k =>
                    {
                        int o = (k - start) * rays;
                        Frame(k, out var t, out var b);
                        for (int r = 0; r < rays; r++)
                        {
                            var d = Cosine((r + Hash01(k, r, 3)) / rays, Hash01(k, r, 4) * .92f);
                            var dir = t * d.x + b * d.y + normal[k] * d.z;
                            buffer[o + r] = new RaycastCommand(scene, position[k], dir, query, 1.5f);
                        }
                    });
                    int length = (end - start) * rays;
                    NativeArray<RaycastCommand>.Copy(buffer, 0, commands, 0, length);
                    var job = Schedule(commands, hits, length);
                    while (job.MoveNext()) yield return null;
                    for (int k = start; k < end; k++)
                    {
                        if (!valid[k]) continue;
                        int back = 0;
                        for (int r = 0; r < rays; r++)
                        {
                            var hit = hits[(k - start) * rays + r];
                            if (hit.colliderInstanceID != 0 && Vector3.Dot(hit.normal, buffer[(k - start) * rays + r].direction) > 0) back++;
                        }
                        if (back > 2) valid[k] = false;
                    }
                }
            }
            finally
            {
                commands.Dispose();
                hits.Dispose();
            }
        }

        private struct Shadow
        {
            internal int Luxel, Light;
            internal float Weight;
        }

        private static float Window(float distance, float range)
        {
            float x = distance / range;
            if (x >= 1) return 0;
            float f = 1 - x * x * x * x;
            return f * f;
        }

        private int Samples(MapLight light) => light.Kind != LightKind.Area ? 1 :
            Mathf.Clamp(Mathf.CeilToInt((light.Right.magnitude + light.Forward.magnitude) * 2.4f), 2, 6);

        private IEnumerator Direct()
        {
            var query = new QueryParameters(RayMask, false, QueryTriggerInteraction.Ignore, true);
            var meta = new List<Shadow>(Block * 16);
            var buffer = new List<RaycastCommand>(Block * 16);
            NativeArray<RaycastCommand> commands = default;
            NativeArray<RaycastHit> hits = default;
            try
            {
                for (int start = 0; start < count; start += Block)
                {
                    int end = Mathf.Min(count, start + Block);
                    meta.Clear();
                    buffer.Clear();
                    for (int k = start; k < end; k++)
                    {
                        if (!valid[k]) continue;
                        var nearby = LightsAt(position[k]);
                        if (nearby == null) continue;
                        foreach (int l in nearby)
                        {
                            var light = lights[l];
                            int samples = Samples(light);
                            for (int s = 0; s < samples; s++)
                            {
                                Vector3 target = light.Position;
                                if (light.Kind == LightKind.Area)
                                {
                                    float a = (s + Hash01(k, l * 8 + s, 11)) / samples * 2 - 1;
                                    float c = Hash01(k, l * 8 + s, 12) * 2 - 1;
                                    bool longRight = light.Right.sqrMagnitude >= light.Forward.sqrMagnitude;
                                    target += longRight ? light.Right * a + light.Forward * c : light.Right * c + light.Forward * a;
                                }
                                var delta = target - position[k];
                                float distance = delta.magnitude;
                                if (distance < .001f || distance > light.Range) continue;
                                var dir = delta / distance;
                                if (Vector3.Dot(dir, normal[k]) <= 0) continue;
                                float weight = light.Intensity * Window(distance, light.Range) / Mathf.Max(distance * distance, .09f);
                                if (light.Kind == LightKind.Spot)
                                {
                                    float outer = Mathf.Cos(light.Angle * .5f * Mathf.Deg2Rad), inner = Mathf.Cos(light.Angle * .3f * Mathf.Deg2Rad);
                                    weight *= Mathf.SmoothStep(0, 1, Mathf.InverseLerp(outer, inner, Vector3.Dot(-dir, light.Direction)));
                                }
                                else if (light.Kind == LightKind.Area)
                                    weight *= Mathf.Max(0, Vector3.Dot(-dir, light.Direction)) / samples;
                                if (weight < 1e-4f) continue;
                                meta.Add(new Shadow { Luxel = k, Light = l, Weight = weight });
                                buffer.Add(new RaycastCommand(scene, position[k], dir, query, distance - .03f));
                            }
                        }
                    }
                    if (buffer.Count == 0) continue;
                    if (!commands.IsCreated || commands.Length < buffer.Count)
                    {
                        if (commands.IsCreated) { commands.Dispose(); hits.Dispose(); }
                        commands = new NativeArray<RaycastCommand>(buffer.Count * 2, Allocator.Persistent);
                        hits = new NativeArray<RaycastHit>(buffer.Count * 2, Allocator.Persistent);
                    }
                    for (int i = 0; i < buffer.Count; i++) commands[i] = buffer[i];
                    var job = Schedule(commands, hits, buffer.Count);
                    while (job.MoveNext()) yield return null;
                    for (int i = 0; i < meta.Count; i++)
                    {
                        if (hits[i].colliderInstanceID != 0) continue;
                        var m = meta[i];
                        var dir = buffer[i].direction;
                        var c = lights[m.Light].Color.linear * m.Weight;
                        int k = m.Luxel;
                        dFlat[k] += c * Mathf.Max(0, Vector3.Dot(dir, normal[k]));
                        d0[k] += c * (Root3 * Mathf.Max(0, Vector3.Dot(dir, b0[k])));
                        d1[k] += c * (Root3 * Mathf.Max(0, Vector3.Dot(dir, b1[k])));
                        d2[k] += c * (Root3 * Mathf.Max(0, Vector3.Dot(dir, b2[k])));
                    }
                }
            }
            finally
            {
                if (commands.IsCreated) { commands.Dispose(); hits.Dispose(); }
            }
        }

        private void CopyToSample(Color[] a, Color[] b)
        {
            Parallel.For(0, count, k => sample[pixel[k]] = b == null ? a[k] : a[k] + b[k]);
        }

        private Color Radiance(RaycastHit hit, Vector3 dir, out bool back)
        {
            back = false;
            if (hit.colliderInstanceID == 0) return full ? map.Miss.linear : new Color(.95f, .95f, .95f);
            if (Vector3.Dot(hit.normal, dir) > 0) { back = true; return Color.black; }
            if (!full) return new Color(.07f, .07f, .07f);
            if (!colliderMesh.TryGetValue(hit.colliderInstanceID, out int mesh) || mesh < 0) return new Color(.03f, .03f, .03f);
            var finish = finishes[mesh];
            var tris = meshTriangles[mesh];
            int t = hit.triangleIndex * 3;
            if (t < 0 || t + 2 >= tris.Length) return Color.black;
            var luxels = meshLuxels[mesh];
            var bary = hit.barycentricCoordinate;
            var uv = luxels[tris[t]] * bary.x + luxels[tris[t + 1]] * bary.y + luxels[tris[t + 2]] * bary.z;
            float px = uv.x * width - .5f, py = uv.y * height - .5f;
            int x0 = Mathf.Clamp((int)px, 0, width - 2), y0 = Mathf.Clamp((int)py, 0, height - 2);
            float fx = Mathf.Clamp01(px - x0), fy = Mathf.Clamp01(py - y0);
            var a = Color.Lerp(sample[x0 + y0 * width], sample[x0 + 1 + y0 * width], fx);
            var c = Color.Lerp(sample[x0 + (y0 + 1) * width], sample[x0 + 1 + (y0 + 1) * width], fx);
            var irradiance = Color.Lerp(a, c, fy);
            var radiance = finish.Albedo * irradiance;
            if (finish.Emissive) radiance += finish.Albedo * .55f;
            return radiance;
        }

        private IEnumerator Indirect(int rays, Color[] flat, Color[] o0, Color[] o1, Color[] o2)
        {
            int block = Mathf.Max(256, Block * 12 / rays);
            float reach = full ? 90f : 3f;
            var query = new QueryParameters(RayMask, false, QueryTriggerInteraction.Ignore, true);
            var commands = new NativeArray<RaycastCommand>(block * rays, Allocator.Persistent);
            var hits = new NativeArray<RaycastHit>(block * rays, Allocator.Persistent);
            var buffer = new RaycastCommand[block * rays];
            var results = new RaycastHit[block * rays];
            int strata = Mathf.Max(1, Mathf.RoundToInt(Mathf.Sqrt(rays)));
            var scene = this.scene;
            try
            {
                for (int start = 0; start < count; start += block)
                {
                    int end = Mathf.Min(count, start + block);
                    Parallel.For(start, end, k =>
                    {
                        int o = (k - start) * rays;
                        Frame(k, out var t, out var b);
                        float jx = Hash01(k, 1, 21), jy = Hash01(k, 2, 22);
                        for (int r = 0; r < rays; r++)
                        {
                            float r1 = ((r % strata) + Hash01(k, r, 23)) / strata;
                            float r2 = ((r / strata % strata) + Hash01(k, r, 24)) / strata;
                            var d = Cosine((r1 + jx) % 1f, Mathf.Min(.995f, (r2 + jy) % 1f));
                            var dir = t * d.x + b * d.y + normal[k] * d.z;
                            buffer[o + r] = new RaycastCommand(scene, position[k], dir, query, reach);
                        }
                    });
                    int length = (end - start) * rays;
                    NativeArray<RaycastCommand>.Copy(buffer, 0, commands, 0, length);
                    var job = Schedule(commands, hits, length);
                    while (job.MoveNext()) yield return null;
                    NativeArray<RaycastHit>.Copy(hits, 0, results, 0, length);
                    Parallel.For(start, end, k =>
                    {
                        if (!valid[k]) return;
                        int o = (k - start) * rays;
                        Color f = default, s0 = default, s1 = default, s2 = default;
                        var n = normal[k];
                        for (int r = 0; r < rays; r++)
                        {
                            var dir = buffer[o + r].direction;
                            var l = Radiance(results[o + r], dir, out _);
                            float cos = Mathf.Max(.2f, Vector3.Dot(dir, n));
                            f += l;
                            s0 += l * (Root3 * Mathf.Max(0, Vector3.Dot(dir, b0[k])) / cos);
                            s1 += l * (Root3 * Mathf.Max(0, Vector3.Dot(dir, b1[k])) / cos);
                            s2 += l * (Root3 * Mathf.Max(0, Vector3.Dot(dir, b2[k])) / cos);
                        }
                        float inv = 1f / rays;
                        flat[k] = f * inv; o0[k] = s0 * inv; o1[k] = s1 * inv; o2[k] = s2 * inv;
                    });
                }
            }
            finally
            {
                commands.Dispose();
                hits.Dispose();
            }
        }

        private void ForCharts(Action<MonsterMap.Chart> action) => Parallel.ForEach(map.Charts, action);

        private void Denoise(params Color[][] layers)
        {
            ForCharts(chart =>
            {
                int cols = chart.Cols, rows = chart.Rows, n = cols * rows;
                if (n < 9) return;
                var temp = new Color[n];
                var weights = new float[] { 1, 2, 3, 2, 1 };
                foreach (var data in layers)
                    for (int pass = 0; pass < 2; pass++)
                    {
                        bool horizontal = pass == 0;
                        for (int j = 0; j < rows; j++)
                            for (int i = 0; i < cols; i++)
                            {
                                Color sum = default;
                                float total = 0;
                                for (int o = -2; o <= 2; o++)
                                {
                                    int x = horizontal ? i + o : i, y = horizontal ? j : j + o;
                                    if (x < 0 || y < 0 || x >= cols || y >= rows) continue;
                                    int k = chart.Luxel + x + y * cols;
                                    if (!valid[k]) continue;
                                    sum += data[k] * weights[o + 2];
                                    total += weights[o + 2];
                                }
                                temp[i + j * cols] = total > 0 ? sum / total : data[chart.Luxel + i + j * cols];
                            }
                        for (int q = 0; q < n; q++)
                            if (valid[chart.Luxel + q]) data[chart.Luxel + q] = temp[q];
                    }
            });
        }

        private void Dilate(params Color[][] layers)
        {
            ForCharts(chart =>
            {
                int cols = chart.Cols, rows = chart.Rows, n = cols * rows;
                var filled = new bool[n];
                int known = 0;
                for (int q = 0; q < n; q++) if (filled[q] = valid[chart.Luxel + q]) known++;
                if (known == n) return;
                if (known == 0) return;
                var next = new bool[n];
                for (int pass = 0; pass < 64 && known < n; pass++)
                {
                    Array.Copy(filled, next, n);
                    for (int j = 0; j < rows; j++)
                        for (int i = 0; i < cols; i++)
                        {
                            int q = i + j * cols;
                            if (filled[q]) continue;
                            int neighbours = 0;
                            var sums = new Color[layers.Length];
                            for (int y = Mathf.Max(0, j - 1); y <= Mathf.Min(rows - 1, j + 1); y++)
                                for (int x = Mathf.Max(0, i - 1); x <= Mathf.Min(cols - 1, i + 1); x++)
                                {
                                    int p = x + y * cols;
                                    if (!filled[p]) continue;
                                    neighbours++;
                                    for (int l = 0; l < layers.Length; l++) sums[l] += layers[l][chart.Luxel + p];
                                }
                            if (neighbours == 0) continue;
                            for (int l = 0; l < layers.Length; l++) layers[l][chart.Luxel + q] = sums[l] / neighbours;
                            next[q] = true;
                            known++;
                        }
                    Array.Copy(next, filled, n);
                }
            });
        }

        private void WriteLightmaps()
        {
            var layers = new[] { new Color32[width * height], new Color32[width * height], new Color32[width * height] };
            float exposure = map.Exposure, floor = map.AmbientFloor;
            Parallel.For(0, count, k =>
            {
                int p = pixel[k];
                layers[0][p] = Encode((d0[k] + i0[k]) * exposure, floor);
                layers[1][p] = Encode((d1[k] + i1[k]) * exposure, floor);
                layers[2][p] = Encode((d2[k] + i2[k]) * exposure, floor);
            });
            Lightmaps = new Texture2D[3];
            for (int i = 0; i < 3; i++)
            {
                var texture = new Texture2D(width, height, TextureFormat.RGBA32, false, true)
                {
                    name = $"{map.Title} bumped lightmap {i}",
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear
                };
                texture.SetPixels32(layers[i]);
                texture.Apply(false, !map.Export);
                Lightmaps[i] = texture;
            }
        }

        private static Color32 Encode(Color c, float floor)
        {
            byte B(float v) => (byte)Mathf.Clamp(Mathf.RoundToInt((v + floor) * 255f), 0, 255);
            return new Color32(B(c.r), B(c.g), B(c.b), 255);
        }

        internal AmbientGrid BakeAmbientGrid(Bounds area)
        {
            var grid = new AmbientGrid { Cell = 1.5f, Step = 1.25f };
            grid.Origin = new Vector3(area.min.x, area.min.y + .6f, area.min.z);
            grid.Width = Mathf.Max(1, Mathf.CeilToInt(area.size.x / grid.Cell) + 1);
            grid.Depth = Mathf.Max(1, Mathf.CeilToInt(area.size.z / grid.Cell) + 1);
            grid.Height = Mathf.Clamp(Mathf.CeilToInt((Mathf.Min(area.size.y, map.Ceiling + 1) - 1f) / grid.Step), 1, 5);
            int probes = grid.Width * grid.Height * grid.Depth;
            grid.Cube = new Color[probes * 6];
            const int rays = 64;
            var directions = new Vector3[rays];
            for (int r = 0; r < rays; r++)
            {
                float y = 1 - (r + .5f) / rays * 2, radius = Mathf.Sqrt(1 - y * y), phi = r * 2.39996323f;
                directions[r] = new Vector3(Mathf.Cos(phi) * radius, y, Mathf.Sin(phi) * radius);
            }
            var axes = new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back, Vector3.up, Vector3.down };
            var query = new QueryParameters(RayMask, false, QueryTriggerInteraction.Ignore, true);
            var positions = new Vector3[probes];
            for (int z = 0; z < grid.Depth; z++)
                for (int y = 0; y < grid.Height; y++)
                    for (int x = 0; x < grid.Width; x++)
                        positions[x + (y + z * grid.Height) * grid.Width] = grid.Origin + new Vector3(x * grid.Cell, y * grid.Step, z * grid.Cell);

            var commands = new NativeArray<RaycastCommand>(probes * rays, Allocator.Persistent);
            var hits = new NativeArray<RaycastHit>(probes * rays, Allocator.Persistent);
            var good = new bool[probes];
            try
            {
                for (int p = 0; p < probes; p++)
                    for (int r = 0; r < rays; r++)
                        commands[p * rays + r] = new RaycastCommand(scene, positions[p], directions[r], query, 90f);
                RaycastCommand.ScheduleBatch(commands, hits, 128, 1).Complete();
                var results = hits.ToArray();
                Parallel.For(0, probes, p =>
                {
                    int back = 0;
                    var cube = new Color[6];
                    for (int r = 0; r < rays; r++)
                    {
                        var l = Radiance(results[p * rays + r], directions[r], out bool isBack);
                        if (isBack) back++;
                        for (int a = 0; a < 6; a++) cube[a] += l * (Mathf.Max(0, Vector3.Dot(directions[r], axes[a])) * 4f / rays);
                    }
                    good[p] = back < rays / 5;
                    for (int a = 0; a < 6; a++) grid.Cube[p * 6 + a] = cube[a];
                });
            }
            finally
            {
                commands.Dispose();
                hits.Dispose();
            }

            if (full && lights.Count > 0)
            {
                var meta = new List<(int Probe, int Light, Vector3 Dir, float Weight)>();
                var list = new List<RaycastCommand>();
                for (int p = 0; p < probes; p++)
                {
                    if (!good[p]) continue;
                    var nearby = LightsAt(positions[p]);
                    if (nearby == null) continue;
                    foreach (int l in nearby)
                    {
                        var light = lights[l];
                        var delta = light.Position - positions[p];
                        float distance = delta.magnitude;
                        if (distance < .01f || distance > light.Range) continue;
                        var dir = delta / distance;
                        float weight = light.Intensity * Window(distance, light.Range) / Mathf.Max(distance * distance, .09f);
                        if (light.Kind == LightKind.Area) weight *= Mathf.Max(0, Vector3.Dot(-dir, light.Direction));
                        if (light.Kind == LightKind.Spot)
                        {
                            float outer = Mathf.Cos(light.Angle * .5f * Mathf.Deg2Rad), inner = Mathf.Cos(light.Angle * .3f * Mathf.Deg2Rad);
                            weight *= Mathf.SmoothStep(0, 1, Mathf.InverseLerp(outer, inner, Vector3.Dot(-dir, light.Direction)));
                        }
                        if (weight < 1e-4f) continue;
                        meta.Add((p, l, dir, weight));
                        list.Add(new RaycastCommand(scene, positions[p], dir, query, distance - .05f));
                    }
                }
                if (list.Count > 0)
                {
                    var shadowCommands = new NativeArray<RaycastCommand>(list.ToArray(), Allocator.Persistent);
                    var shadowHits = new NativeArray<RaycastHit>(list.Count, Allocator.Persistent);
                    try
                    {
                        RaycastCommand.ScheduleBatch(shadowCommands, shadowHits, 128, 1).Complete();
                        for (int i = 0; i < meta.Count; i++)
                        {
                            if (shadowHits[i].colliderInstanceID != 0) continue;
                            var (p, l, dir, weight) = meta[i];
                            var c = lights[l].Color.linear * weight;
                            for (int a = 0; a < 6; a++) grid.Cube[p * 6 + a] += c * Mathf.Max(0, Vector3.Dot(dir, axes[a]));
                        }
                    }
                    finally
                    {
                        shadowCommands.Dispose();
                        shadowHits.Dispose();
                    }
                }
            }

            for (int pass = 0; pass < 6; pass++)
            {
                var next = (bool[])good.Clone();
                for (int p = 0; p < probes; p++)
                {
                    if (good[p]) continue;
                    int x = p % grid.Width, y = p / grid.Width % grid.Height, z = p / (grid.Width * grid.Height);
                    var sum = new Color[6];
                    int n = 0;
                    foreach (var (dx, dy, dz) in new[] { (1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1) })
                    {
                        int nx = x + dx, ny = y + dy, nz = z + dz;
                        if (nx < 0 || ny < 0 || nz < 0 || nx >= grid.Width || ny >= grid.Height || nz >= grid.Depth) continue;
                        int q = nx + (ny + nz * grid.Height) * grid.Width;
                        if (!good[q]) continue;
                        for (int a = 0; a < 6; a++) sum[a] += grid.Cube[q * 6 + a];
                        n++;
                    }
                    if (n == 0) continue;
                    for (int a = 0; a < 6; a++) grid.Cube[p * 6 + a] = sum[a] / n;
                    next[p] = true;
                }
                good = next;
            }
            for (int i = 0; i < grid.Cube.Length; i++) grid.Cube[i] = grid.Cube[i] * map.Exposure + new Color(map.AmbientFloor, map.AmbientFloor, map.AmbientFloor);
            return grid;
        }

        public void Dispose()
        {
            if (root)
            {
                if (Application.isPlaying) Object.Destroy(root); else Object.DestroyImmediate(root);
                root = null;
            }
            if (layer >= 0)
                for (int i = 0; i < 32; i++) Physics.IgnoreLayerCollision(layer, i, ignored[i]);
            layer = -1;
        }
    }

    internal sealed class MonsterMapFacility : MonsterMap
    {
        private const float Half = 9.6f, Front = 10f, Back = -46f, Divider = -26f, Top = 6f, Lid = 5.5f;
        private const float T = .15f, BandTop = 1.1f, StripeTop = 1.25f;
        private const float West = -62f, East = 62f, North = 22f, South = -92.15f;

        private sealed class Style
        {
            internal MapFinish Wall, Band, Stripe, Frame;
        }

        private sealed class Room
        {
            internal string Name;
            internal float X0, Z0, X1, Z1, H;
            internal Style Style;
            internal MapFinish Floor, Top;
        }

        private sealed class Opening
        {
            internal bool AlongX;
            internal float At, Center, Width, Bottom, Top;
            internal MapFinish Frame;
            internal bool Trimmed = true, Barred;
            internal float C0 => Center - Width * .5f;
            internal float C1 => Center + Width * .5f;
        }

        private readonly List<Room> rooms = new();
        private readonly List<Opening> openings = new();
        private MapFinish floor, wall, band, ceiling, beam, rack, steel, wood, hazard, metal, rollup, lamp, exit;
        private MapFinish slate, plaster, greenBand, greenStripe, officeFloor, carpet, tile, troffer, deadTroffer, officeTrim, fabric;
        private MapFinish labWall, blueBand, blueStripe, labFloor, doorSteel, fluid, plastic, screen, whiteboard, beige, cardboard, deadLamp;
        private MapFinish glowGreen, glowRed, glowAmber, glowBlue;
        private MapFinish[] crates;
        private Style storage, office, containment;
        private MapFinish frame;
        private int bloodSeed, lightSeed;
        private readonly Opening[] cellWindows = new Opening[6];
        private Opening controlWindow;

        internal override string Title => "Facility";
        internal override Vector3 MonsterSpawn => new(51f, .15f, -57.5f);
        internal override Vector3 SurvivorSpawn(int index) => new((index % 6 - 2.5f) * 1.5f, 1.6f, 5.6f + index / 6 * 1.4f);

        private bool Detail => Stage >= MapStage.Model;
        private static float Rand(int a, int b, int c) => MonsterMapTextures.Rand(a, b, c);

        protected override void Layout()
        {
            rooms.Clear();
            openings.Clear();
            bloodSeed = lightSeed = 0;
            Ceiling = 8f;
            LuxelSize = .25f;
            Exposure = 1.3f;
            AmbientFloor = .012f;
            IndirectRays = 48;
            Area = new Bounds(new Vector3(0, 4.25f, (North + South) * .5f), new Vector3(East - West + 1, 8.5f, North - South + 1));
            FogColor = new Color(.16f, .17f, .18f);
            FogStart = 18;
            FogEnd = 70;
            FogMax = .35f;
            PlanHide = new[] { "Drop ceiling", "Ceiling slab", "Troffer", "Dead troffer" };

            Finishes();
            Plan();
            BuildRooms();
            Storage();
            Office();
            Containment();
            Surveillance();
            if (Stage >= MapStage.Props) Dressing();
        }

        private void Finishes()
        {
            floor = Finish("Polished concrete", "concrete_floor", 4f, new Color(.42f, .47f, .52f), 3);
            floor.Reflect = .3f; floor.Fresnel = .1f; floor.Contrast = .55f; floor.Blur = 1.1f;
            wall = Finish("Cast concrete", "concrete_wall", 3f, new Color(.72f, .66f, .58f), 5);
            band = Finish("Painted concrete band", "concrete_wall", 3f, new Color(.4f, .45f, .45f), 6);
            band.Tint = new Color(.62f, .68f, .68f);
            ceiling = Finish("Ceiling slab", "ceiling_slab", 3f, new Color(.55f, .55f, .58f), 7);
            beam = Finish("Painted steel beam", "beam_paint", 2f, new Color(.35f, .38f, .42f), 8);
            beam.Reflect = .06f; beam.Blur = 2.5f;
            rack = Finish("Rack steel", "rack_blue", 1f, new Color(.18f, .2f, .26f), 9);
            rack.Reflect = .14f; rack.Blur = 2f; rack.Size = 256;
            steel = Finish("Dark steel", "steel_dark", 1f, new Color(.2f, .2f, .22f), 10);
            steel.Reflect = .12f; steel.Blur = 2f; steel.Size = 256;
            wood = Finish("Shelf decking", "wood_shelf", 1.2f, new Color(.78f, .48f, .2f), 11);
            hazard = Finish("Hazard paint", "hazard", 1f, new Color(.85f, .7f, .1f), 12);
            hazard.Reflect = .05f; hazard.Blur = 2.5f;
            metal = Finish("Header plating", "metal_panel", 2f, new Color(.6f, .62f, .64f), 13);
            metal.Reflect = .2f; metal.Blur = 1.4f;
            rollup = Finish("Roller door", "rollup_door", 2f, new Color(.4f, .45f, .5f), 14);
            rollup.Reflect = .08f; rollup.Blur = 2f;
            lamp = Finish("Fluorescent lens", "lamp", 1f, new Color(1f, 1f, 1f), 15);
            lamp.Fit = true; lamp.Emissive = true; lamp.Size = 128; lamp.NoFog = true;
            exit = Finish("Exit sign", "exit_sign", 1f, new Color(1f, .2f, .2f), 16);
            exit.Fit = true; exit.Emissive = true; exit.Size = 128; exit.NoFog = true;

            slate = Finish("Slate stripe", "plain", 1f, new Color(.3f, .34f, .38f), 17);
            slate.Tint = new Color(.42f, .48f, .54f);
            plaster = Finish("Painted plaster", "concrete_wall", 3f, new Color(.8f, .84f, .78f), 18);
            plaster.Tint = new Color(1.2f, 1.28f, 1.16f);
            greenBand = Finish("Green wainscot", "concrete_wall", 3f, new Color(.4f, .56f, .44f), 19);
            greenBand.Tint = new Color(.62f, .9f, .68f);
            greenStripe = Finish("Green stripe", "plain", 1f, new Color(.2f, .62f, .32f), 20);
            greenStripe.Tint = new Color(.28f, 1f, .48f);
            carpet = Finish("Office carpet", "carpet", 4f, new Color(.34f, .4f, .36f), 21);
            carpet.Tint = new Color(.6f, .82f, 1.25f); carpet.Reflect = .03f; carpet.Blur = 3f; carpet.GlossMask = false;
            tile = Finish("Drop ceiling", "ceiling_tile", 1.2f, new Color(.8f, .8f, .76f), 22);
            tile.Tint = new Color(1f, 1.02f, 1.18f);
            troffer = Finish("Troffer", "troffer", 1f, Color.white, 23);
            troffer.Fit = true; troffer.Emissive = true; troffer.Size = 128; troffer.NoFog = true; troffer.Shadow = false;
            deadTroffer = Finish("Dead troffer", "troffer", 1f, new Color(.5f, .5f, .48f), 24);
            deadTroffer.Fit = true; deadTroffer.Size = 128; deadTroffer.Tint = new Color(.45f, .45f, .42f);
            officeFloor = Finish("Office vinyl", "concrete_floor", 4f, new Color(.5f, .55f, .5f), 25);
            officeFloor.Tint = new Color(.92f, 1f, .92f); officeFloor.Reflect = .22f; officeFloor.Fresnel = .1f; officeFloor.Contrast = .5f; officeFloor.Blur = 1.4f;
            officeTrim = Finish("Painted door frame", "beam_paint", 1f, new Color(.45f, .5f, .46f), 26);
            officeTrim.Tint = new Color(.7f, .82f, .72f); officeTrim.Size = 128;
            fabric = Finish("Partition fabric", "carpet", 1.5f, new Color(.42f, .46f, .5f), 27);
            fabric.Tint = new Color(.7f, .85f, 1.25f); fabric.GlossMask = false; fabric.Size = 256;

            labWall = Finish("Sealed concrete", "concrete_wall", 3f, new Color(.74f, .78f, .84f), 28);
            labWall.Tint = new Color(1.12f, 1.18f, 1.28f);
            blueBand = Finish("Blue wainscot", "concrete_wall", 3f, new Color(.4f, .48f, .62f), 29);
            blueBand.Tint = new Color(.62f, .78f, 1.05f);
            blueStripe = Finish("Blue stripe", "plain", 1f, new Color(.18f, .4f, .8f), 30);
            blueStripe.Tint = new Color(.25f, .6f, 1.3f);
            labFloor = Finish("Sealed floor", "concrete_floor", 4f, new Color(.42f, .48f, .56f), 31);
            labFloor.Tint = new Color(.85f, .95f, 1.1f); labFloor.Reflect = .32f; labFloor.Fresnel = .1f; labFloor.Contrast = .55f; labFloor.Blur = 1.1f;
            doorSteel = Finish("Blast door", "metal_panel", 1.5f, new Color(.42f, .46f, .52f), 32);
            doorSteel.Tint = new Color(.8f, .88f, 1f); doorSteel.Reflect = .18f; doorSteel.Blur = 1.6f;
            fluid = Finish("Specimen fluid", "glow", 1f, new Color(.3f, .85f, .9f), 33);
            fluid.Tint = new Color(.35f, .95f, 1f); fluid.Emissive = true; fluid.NoFog = true; fluid.Size = 128;
            plastic = Finish("Dark plastic", "plain", 1f, new Color(.12f, .12f, .13f), 34);
            plastic.Tint = new Color(.22f, .22f, .24f); plastic.Reflect = .08f; plastic.Blur = 2f; plastic.Size = 128;
            screen = Finish("Dead screen", "plain", 1f, new Color(.04f, .05f, .05f), 35);
            screen.Tint = new Color(.07f, .08f, .08f); screen.Reflect = .35f; screen.Fresnel = .3f; screen.Blur = .6f; screen.Size = 128;
            whiteboard = Finish("Whiteboard", "plain", 1f, new Color(.9f, .9f, .9f), 36);
            whiteboard.Tint = new Color(1.3f, 1.3f, 1.3f); whiteboard.Reflect = .15f; whiteboard.Size = 128;
            beige = Finish("Beige plastic", "plain", 1f, new Color(.75f, .72f, .64f), 37);
            beige.Tint = new Color(1.12f, 1.06f, .92f); beige.Reflect = .05f; beige.Size = 128;
            cardboard = Finish("Cardboard", "plain", 1f, new Color(.55f, .42f, .28f), 38);
            cardboard.Tint = new Color(.95f, .72f, .45f); cardboard.Size = 128;
            deadLamp = Finish("Dead lens", "lamp", 1f, new Color(.4f, .4f, .42f), 39);
            deadLamp.Fit = true; deadLamp.Size = 128; deadLamp.Tint = new Color(.4f, .4f, .42f);
            glowGreen = GlowFinish("Green indicator", new Color(.3f, 1f, .45f), 40);
            glowRed = GlowFinish("Red indicator", new Color(1f, .22f, .16f), 41);
            glowAmber = GlowFinish("Amber indicator", new Color(1f, .62f, .15f), 42);
            glowBlue = GlowFinish("Blue panel", new Color(.4f, .66f, 1f), 43);
            crates = new MapFinish[4];
            var tints = new[] { new Color(.78f, .38f, .26f), new Color(.32f, .46f, .72f), new Color(.36f, .58f, .4f), new Color(.6f, .6f, .62f) };
            for (int i = 0; i < crates.Length; i++)
            {
                crates[i] = Finish("Container " + i, "rollup_door", 2.4f, tints[i], 44 + i);
                crates[i].Tint = tints[i] * 1.4f; crates[i].Reflect = .06f; crates[i].Blur = 2f;
            }

            storage = new Style { Wall = wall, Band = band, Stripe = slate, Frame = steel };
            office = new Style { Wall = plaster, Band = greenBand, Stripe = greenStripe, Frame = officeTrim };
            containment = new Style { Wall = labWall, Band = blueBand, Stripe = blueStripe, Frame = steel };
        }

        private MapFinish GlowFinish(string name, Color color, int seed)
        {
            var finish = Finish(name, "glow", 1f, color, seed);
            finish.Tint = color; finish.Emissive = true; finish.Fit = true; finish.NoFog = true; finish.Size = 128; finish.Shadow = false;
            return finish;
        }

        private void Plan()
        {
            frame = steel;
            R("core", -9.75f, -46.15f, 9.75f, 10.15f, Top, storage, floor, ceiling);
            R("lobby", -14.25f, 10.15f, 14.25f, North, 4.5f, storage, floor, ceiling);
            R("connector", -14.25f, -46.15f, -9.75f, 10.15f, 4.5f, storage, floor, ceiling);
            R("connector", 9.75f, -46.15f, 14.25f, 10.15f, 4.5f, storage, floor, ceiling);
            R("freight", -14.25f, -86.15f, 14.25f, -46.15f, 8f, storage, floor, ceiling);
            R("tunnel", West, South, East, -86.15f, 4.2f, storage, floor, ceiling);
            foreach (float x in new[] { -9.75f, 9.75f })
            {
                GapZ(x, 4.6f, 2.2f, 2.6f);
                GapZ(x, -12f, 2f, 2.6f);
                GapZ(x, -42.4f, 2.4f, 2.6f);
            }
            GapX(10.15f, -5f, 3.6f, 3.9f);
            GapX(10.15f, 5f, 3.6f, 3.9f);
            GapX(-46.15f, 0f, 3.4f, 3.9f);
            foreach (int s in new[] { -1, 1 })
            {
                GapX(10.15f, s * 12f, 4.2f, 4.5f).Trimmed = false;
                GapX(-46.15f, s * 12f, 4.2f, 4.5f).Trimmed = false;
            }
            GapX(-86.15f, 0f, 4f, 4f);
            GapX(-86.15f, -9f, 1.4f, 2.3f);
            GapX(-86.15f, 9f, 1.4f, 2.3f);

            frame = officeTrim;
            R("office-spine", -40f, -86.15f, -36f, North, 3.6f, office, officeFloor, tile);
            R("reception", -36f, 8f, -14.25f, North, 3.6f, office, carpet, tile);
            R("office-corridor", -36f, 4f, -14.25f, 8f, 3.2f, office, officeFloor, tile);
            R("cubicles", -36f, -26f, -14.25f, 4f, 3.2f, office, carpet, tile);
            R("security", -36f, -40f, -14.25f, -26f, 3.2f, office, carpet, tile);
            R("office-corridor", -36f, -44f, -14.25f, -40f, 3.2f, office, officeFloor, tile);
            R("conference", -36f, -62f, -14.25f, -44f, 3.2f, office, carpet, tile);
            R("break", -36f, -86.15f, -14.25f, -62f, 3.2f, office, officeFloor, tile);
            R("archive", West, 0f, -40f, North, 3.2f, office, carpet, tile);
            for (int i = 0; i < 3; i++)
            {
                float z1 = -i * 10f, z0 = z1 - 10f;
                R("office", -51f, z0, -40f, z1, 3.2f, office, carpet, tile);
                R("office", West, z0, -51f, z1, 3.2f, office, carpet, tile);
                GapZ(-51f, z0 + 5f, 1.2f, 2.3f);
                GapZ(-40f, z0 + 5f, 1.2f, 2.3f);
            }
            R("server", West, -52f, -40f, -30f, 3.2f, office, metal, tile);
            R("copy", West, -66f, -40f, -52f, 3.2f, office, officeFloor, tile);
            R("office-storage", West, -86.15f, -40f, -66f, 3.2f, office, officeFloor, tile);
            GapZ(-14.25f, 16f, 3f, 2.7f);
            GapZ(-14.25f, 6f, 2f, 2.4f);
            GapZ(-14.25f, -11f, 1.8f, 2.4f);
            GapZ(-14.25f, -33f, 1.2f, 2.3f);
            GapZ(-14.25f, -42f, 2f, 2.4f);
            GapZ(-14.25f, -74f, 1.4f, 2.3f);
            GapZ(-36f, 15f, 2.4f, 2.6f);
            GapZ(-36f, 6f, 3.7f, 3.2f).Trimmed = false;
            GapZ(-36f, -5f, 1.8f, 2.3f);
            GapZ(-36f, -19f, 1.8f, 2.3f);
            GapZ(-36f, -33f, 1.4f, 2.3f);
            GapZ(-36f, -42f, 3.7f, 3.2f).Trimmed = false;
            GapZ(-36f, -53f, 1.8f, 2.3f);
            GapZ(-36f, -74f, 1.6f, 2.3f);
            GapX(4f, -25f, 2.4f, 2.3f);
            GapX(-44f, -25f, 1.8f, 2.3f);
            GapZ(-40f, 11f, 1.4f, 2.3f);
            GapZ(-40f, -41f, 1.4f, 2.3f);
            GapZ(-40f, -59f, 1.4f, 2.3f);
            GapZ(-40f, -76f, 1.6f, 2.3f);
            GapX(-86.15f, -38f, 3.7f, 3.6f).Trimmed = false;
            GapX(-86.15f, -51f, 1.4f, 2.3f);
            GapX(-86.15f, -17f, 1.4f, 2.3f);

            frame = steel;
            R("containment-spine", 36f, -86.15f, 40f, North, 4.2f, containment, labFloor, ceiling);
            R("airlock", 14.25f, 10f, 24f, North, 4.2f, containment, labFloor, ceiling);
            R("decon", 24f, 10f, 36f, North, 4.2f, containment, labFloor, ceiling);
            R("lab", 14.25f, -12f, 36f, 10f, 4.2f, containment, labFloor, ceiling);
            R("containment-corridor", 14.25f, -16f, 36f, -12f, 4.2f, containment, labFloor, ceiling);
            R("control", 14.25f, -36f, 36f, -16f, 4.2f, containment, labFloor, ceiling);
            R("cryo", 14.25f, -62f, 36f, -36f, 5f, containment, labFloor, ceiling);
            R("generator", 14.25f, -86.15f, 36f, -62f, 6f, containment, labFloor, ceiling);
            for (int i = 0; i < 6; i++)
            {
                float z1 = North - i * 12f, z0 = z1 - 12f, zc = z1 - 6f;
                R("cell", 40f, z0, East, z1, 5f, containment, labFloor, ceiling);
                GapZ(40f, zc + 2.5f, 1.8f, 2.6f);
                var window = GapZ(40f, zc - 2.5f, 3f, 2.3f, 1.1f);
                window.Barred = true;
                cellWindows[i] = window;
            }
            R("breach", 40f, -86.15f, East, -50f, 7f, containment, labFloor, ceiling);
            GapZ(14.25f, 16f, 2.4f, 2.7f);
            GapZ(24f, 16f, 2f, 2.6f);
            GapZ(36f, 16f, 2f, 2.6f);
            GapZ(14.25f, 4f, 1.6f, 2.4f);
            GapZ(14.25f, -14f, 2.2f, 2.6f);
            GapZ(14.25f, -28f, 1.4f, 2.3f);
            GapZ(14.25f, -55f, 2.2f, 2.6f);
            GapZ(14.25f, -74f, 1.4f, 2.3f);
            GapZ(36f, -4f, 1.8f, 2.6f);
            GapZ(36f, -14f, 3.7f, 4.2f).Trimmed = false;
            GapZ(36f, -26f, 1.8f, 2.6f);
            controlWindow = GapZ(36f, -31f, 3f, 2.2f, 1.1f);
            controlWindow.Barred = true;
            GapZ(36f, -42f, 1.8f, 2.6f);
            GapZ(36f, -56f, 1.8f, 2.6f);
            GapZ(36f, -74f, 2.2f, 2.6f);
            GapZ(40f, -68f, 4f, 4f);
            GapX(-86.15f, 38f, 3.7f, 4.2f).Trimmed = false;
            GapX(-86.15f, 25f, 1.4f, 2.3f);
            GapX(-86.15f, 51f, 2.2f, 2.8f);
        }

        private Room R(string name, float x0, float z0, float x1, float z1, float height, Style style, MapFinish floorFinish, MapFinish top)
        {
            var room = new Room
            {
                Name = name, X0 = x0 + T, Z0 = z0 + T, X1 = x1 - T, Z1 = z1 - T, H = height, Style = style, Floor = floorFinish, Top = top
            };
            rooms.Add(room);
            return room;
        }

        private Opening GapX(float at, float center, float width, float top, float bottom = 0) => Gap(true, at, center, width, top, bottom);
        private Opening GapZ(float at, float center, float width, float top, float bottom = 0) => Gap(false, at, center, width, top, bottom);

        private Opening Gap(bool alongX, float at, float center, float width, float top, float bottom)
        {
            var gap = new Opening { AlongX = alongX, At = at, Center = center, Width = width, Top = top, Bottom = bottom, Frame = frame };
            openings.Add(gap);
            return gap;
        }

        private void BuildRooms()
        {
            foreach (var room in rooms)
            {
                Flat(room.X0, room.Z0, room.X1, room.Z1, 0, room.Floor, true);
                Flat(room.X0, room.Z0, room.X1, room.Z1, room.H, room.Top, false);
                SolidSpan(room.X0 - T, room.H, room.Z0 - T, room.X1 + T, room.H + .5f, room.Z1 + T);
                RoomWall(room, true, room.Z1, 1, room.X0, room.X1);
                RoomWall(room, true, room.Z0, -1, room.X0, room.X1);
                RoomWall(room, false, room.X1, 1, room.Z0, room.Z1);
                RoomWall(room, false, room.X0, -1, room.Z0, room.Z1);

                float lx = room.X1 - room.X0, lz = room.Z1 - room.Z0;
                int count = Mathf.Max(1, Mathf.RoundToInt(Mathf.Max(lx, lz) / 16f));
                if (room.Name == "core") continue;
                for (int i = 0; i < count; i++)
                {
                    float f = (i + .5f) / count;
                    Probe(lx >= lz
                        ? new Vector3(Mathf.Lerp(room.X0, room.X1, f), 1.7f, (room.Z0 + room.Z1) * .5f + (room.Name == "freight" ? 3f : 0f))
                        : new Vector3((room.X0 + room.X1) * .5f + (room.Name == "freight" ? 3f : 0f), 1.7f, Mathf.Lerp(room.Z0, room.Z1, f)));
                }
            }
            foreach (var gap in openings) Reveal(gap);

            SolidSpan(West - 1, -1, South - 1, East + 1, 0, North + 1);
            SolidSpan(West - 1, 8.5f, South - 1, East + 1, 9.5f, North + 1);
            SolidSpan(West - 1, 0, South - 1, West, 8.5f, North + 1);
            SolidSpan(East, 0, South - 1, East + 1, 8.5f, North + 1);
            SolidSpan(West, 0, North, East, 8.5f, North + 1);
            SolidSpan(West, 0, South - 1, East, 8.5f, South);
        }

        private void RoomWall(Room room, bool alongX, float face, int outward, float from, float to)
        {
            float centre = face + outward * T;
            var normal = alongX ? new Vector3(0, 0, -outward) : new Vector3(-outward, 0, 0);
            Vector3 P(float t) => alongX ? new Vector3(t, 0, face) : new Vector3(face, 0, t);
            void Piece(float t0, float t1, float y0, float y1)
            {
                if (t1 - t0 < .001f || y1 - y0 < .001f) return;
                Layered(P(t0), P(t1), y0, Mathf.Min(y1, room.H), normal, room.Style);
                float s0 = t0 <= from + .001f ? t0 - T : t0, s1 = t1 >= to - .001f ? t1 + T : t1;
                float top = y1 >= room.H - .001f ? room.H + .5f : y1;
                float a = Mathf.Min(face, centre), b = Mathf.Max(face, centre);
                if (alongX) SolidSpan(s0, y0, a, s1, top, b);
                else SolidSpan(a, y0, s0, b, top, s1);
            }
            float t = from;
            foreach (var gap in openings
                         .Where(g => g.AlongX == alongX && Mathf.Abs(g.At - centre) < .1f && g.C1 > from + .01f && g.C0 < to - .01f)
                         .OrderBy(g => g.Center))
            {
                float h0 = Mathf.Max(from, gap.C0), h1 = Mathf.Min(to, gap.C1);
                Piece(t, h0, 0, room.H);
                if (gap.Top < room.H) Piece(h0, h1, gap.Top, room.H);
                if (gap.Bottom > 0) Piece(h0, h1, 0, gap.Bottom);
                t = Mathf.Max(t, h1);
            }
            Piece(t, to, 0, room.H);
        }

        private void Reveal(Opening gap)
        {
            float a = gap.At - T, b = gap.At + T;
            var along = gap.AlongX ? Vector3.right : Vector3.forward;
            Face(Along(gap, gap.C0, 0, -T), Along(gap, gap.C0, 0, T), gap.Bottom, gap.Top, along, gap.Frame);
            Face(Along(gap, gap.C1, 0, -T), Along(gap, gap.C1, 0, T), gap.Bottom, gap.Top, -along, gap.Frame);
            var p0 = Along(gap, gap.C0, 0, -T);
            var p1 = Along(gap, gap.C1, 0, T);
            Flat(p0.x, p0.z, p1.x, p1.z, gap.Top, gap.Frame, false);
            Flat(p0.x, p0.z, p1.x, p1.z, gap.Bottom, gap.Bottom > 0 ? gap.Frame : steel, true);
            if (gap.Barred)
            {
                if (gap.AlongX) SolidSpan(gap.C0, gap.Bottom, a, gap.C1, gap.Top, b);
                else SolidSpan(a, gap.Bottom, gap.C0, b, gap.Top, gap.C1);
            }
            if (!gap.Trimmed || !Detail) return;
            foreach (int side in new[] { -1, 1 })
            {
                float s0 = side * T, s1 = side * (T + .045f);
                float low = gap.Bottom > 0 ? gap.Bottom - .1f : 0f;
                FrameStrip(gap, gap.C0 - .1f, gap.C0, low, gap.Top + .1f, s0, s1);
                FrameStrip(gap, gap.C1, gap.C1 + .1f, low, gap.Top + .1f, s0, s1);
                FrameStrip(gap, gap.C0, gap.C1, gap.Top, gap.Top + .1f, s0, s1);
                if (gap.Bottom > 0) FrameStrip(gap, gap.C0, gap.C1, gap.Bottom - .1f, gap.Bottom, s0, s1);
            }
        }

        private void FrameStrip(Opening gap, float t0, float t1, float y0, float y1, float s0, float s1)
        {
            var a = Along(gap, t0, y0, s0);
            var b = Along(gap, t1, y1, s1);
            Span(a.x, a.y, a.z, b.x, b.y, b.z, gap.Frame);
        }

        private static Vector3 Along(Opening gap, float t, float y, float offset) =>
            gap.AlongX ? new Vector3(t, y, gap.At + offset) : new Vector3(gap.At + offset, y, t);

        private void Face(Vector3 a, Vector3 b, float y0, float y1, Vector3 normal, MapFinish finish)
        {
            if (y1 - y0 < .005f || (b - a).sqrMagnitude < 1e-5f) return;
            a.y = b.y = 0;
            var u = b - a;
            if (Vector3.Dot(Vector3.Cross(Vector3.up, u), normal) < 0) { a = b; u = -u; }
            Quad(a + Vector3.up * y0, u, Vector3.up * (y1 - y0), finish);
        }

        private void Layered(Vector3 a, Vector3 b, float y0, float y1, Vector3 normal, Style style)
        {
            Face(a, b, y0, Mathf.Min(y1, BandTop), normal, style.Band);
            Face(a, b, Mathf.Max(y0, BandTop), Mathf.Min(y1, StripeTop), normal, style.Stripe);
            Face(a, b, Mathf.Max(y0, StripeTop), y1, normal, style.Wall);
        }

        private void Flat(float x0, float z0, float x1, float z1, float y, MapFinish finish, bool up)
        {
            if (x1 < x0) (x0, x1) = (x1, x0);
            if (z1 < z0) (z0, z1) = (z1, z0);
            if (x1 - x0 < .005f || z1 - z0 < .005f) return;
            if (up) Quad(new Vector3(x0, y, z0), new Vector3(x1 - x0, 0, 0), new Vector3(0, 0, z1 - z0), finish);
            else Quad(new Vector3(x0, y, z1), new Vector3(x1 - x0, 0, 0), new Vector3(0, 0, z0 - z1), finish);
        }

        private void Rod(Vector3 a, Vector3 b, float thickness, MapFinish finish, bool solid = false)
        {
            var d = b - a;
            if (d.sqrMagnitude < 1e-6f) return;
            Box((a + b) * .5f, new Vector3(thickness, d.magnitude, thickness), Quaternion.FromToRotation(Vector3.up, d), finish, solid);
        }

        private void Storage()
        {
            SolidSpan(-Half, Lid, Back, Half, Top, Front);
            CoreDivider();
            Span(-Half, 5.3f, 1.75f, Half, Top, 2.25f, wall, true, Faces.Front | Faces.Back | Faces.Bottom);
            Racks();
            Headers();
            if (Detail)
            {
                Ceilings();
                Doors();
                Fixtures();
                Trim();
            }
            Lobby();
            Connectors();
            Freight();
            Tunnel();
            foreach (float z in new[] { 6f, -3f, -12f, -20f, -29f, -36f, -43f }) Probe(new Vector3(0, 1.7f, z));
            foreach (int s in new[] { -1, 1 })
                foreach (float z in new[] { -6f, -18f, -34f }) Probe(new Vector3(s * 6.3f, 1.7f, z));
        }

        private void CoreDivider()
        {
            const float z0 = Divider - .6f, z1 = Divider;
            var sides = Faces.Front | Faces.Back | Faces.Bottom;
            Span(-Half, 0, z0, -7.3f, Top, z1, wall, true, Faces.Front | Faces.Back | Faces.Right);
            Span(-5.3f, 0, z0, -3f, Top, z1, wall, true, Faces.Front | Faces.Back | Faces.Left | Faces.Right);
            Span(3f, 0, z0, 5.3f, Top, z1, wall, true, Faces.Front | Faces.Back | Faces.Left | Faces.Right);
            Span(7.3f, 0, z0, Half, Top, z1, wall, true, Faces.Front | Faces.Back | Faces.Left);
            Span(-7.3f, 2.6f, z0, -5.3f, Top, z1, wall, true, sides);
            Span(5.3f, 2.6f, z0, 7.3f, Top, z1, wall, true, sides);
            Span(-3f, 3.6f, z0, 3f, Top, z1, wall, true, sides);
        }

        private void Racks()
        {
            int seed = 0;
            foreach (int side in new[] { -1, 1 })
            {
                foreach (var (z0, z1) in new[] { (-23.6f, -13.5f), (-10.5f, -.4f), (-39.6f, -29.4f) })
                {
                    Rack(side, 3.4f, 4.8f, z0, z1, 4, ++seed, true);
                    Rack(side, 7.8f, 9.2f, z0, z1, 4, ++seed, false);
                }
            }
        }

        private void Rack(int side, float near, float far, float z0, float z1, int bays, int seed, bool open)
        {
            float xa = Mathf.Min(side * near, side * far), xb = Mathf.Max(side * near, side * far);
            SolidSpan(!open && side < 0 ? -Half : xa, 0, z0, !open && side > 0 ? Half : xb, Lid, z1);
            if (Stage == MapStage.Draft)
            {
                Span(xa, 0, z0, xb, 4f, z1, wood);
                return;
            }
            const float height = 4f;
            float[] levels = { .12f, 1.08f, 2.04f, 3f, 3.9f };
            float bay = (z1 - z0) / bays;
            for (int k = 0; k <= bays; k++)
            {
                float z = Mathf.Clamp(z0 + k * bay, z0 + .045f, z1 - .045f);
                Span(xa, 0, z - .045f, xa + .09f, height, z + .045f, rack);
                Span(xb - .09f, 0, z - .045f, xb, height, z + .045f, rack);
                Span(xa - .03f, 0, z - .08f, xa + .12f, .02f, z + .08f, steel, false, Faces.Top | Faces.Sides);
                Span(xb - .12f, 0, z - .08f, xb + .03f, .02f, z + .08f, steel, false, Faces.Top | Faces.Sides);
                float width = xb - xa - .18f;
                float y = .25f;
                Span(xa + .09f, y - .02f, z - .015f, xb - .09f, y + .02f, z + .015f, rack, false, Faces.Top | Faces.Bottom | Faces.Front | Faces.Back);
                for (int b = 0; b < 4; b++)
                {
                    float y0 = .25f + b * .9f, y1 = y0 + .9f;
                    float dx = b % 2 == 0 ? width : -width, dy = y1 - y0;
                    var center = new Vector3((xa + xb) * .5f, (y0 + y1) * .5f, z);
                    float angle = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;
                    Box(center, new Vector3(Mathf.Sqrt(dx * dx + dy * dy), .035f, .025f), Quaternion.Euler(0, 0, angle), rack, false,
                        Faces.Top | Faces.Bottom | Faces.Front | Faces.Back);
                }
            }
            for (int k = 0; k < bays; k++)
            {
                float za = z0 + k * bay + .045f, zb = z0 + (k + 1) * bay - .045f;
                foreach (float level in levels)
                {
                    Span(xa, level - .06f, za, xa + .055f, level + .06f, zb, steel, false, Faces.Top | Faces.Bottom | Faces.Left | Faces.Right);
                    Span(xb - .055f, level - .06f, za, xb, level + .06f, zb, steel, false, Faces.Top | Faces.Bottom | Faces.Left | Faces.Right);
                    Span(xa + .055f, level + .035f, za + .01f, xb - .055f, level + .065f, zb - .01f, wood, false, Faces.Top | Faces.Bottom);
                }
            }
            if (Stage < MapStage.Props) return;
            for (int k = 0; k < bays; k++)
                for (int l = 0; l < levels.Length - 1; l++)
                {
                    float roll = Rand(seed, k * 8 + l, 41);
                    if (roll < .32f) continue;
                    float zc = z0 + (k + .5f) * bay;
                    float deck = levels[l] + .065f;
                    float x = (xa + xb) * .5f;
                    string name = roll switch
                    {
                        < .46f => "Wheel_P",
                        < .6f => l == 0 ? "OilDrum_P" : "TungstenCube",
                        < .7f => l == 0 ? "Barrel_P" : "Wheel_P",
                        < .82f => "TungstenCube",
                        < .9f => "LightTube_P",
                        _ => "OilDrum_P"
                    };
                    float size = name switch { "TungstenCube" => .5f, "LightTube_P" => 1.2f, "OilDrum_P" or "Barrel_P" => .82f, _ => .72f };
                    float yaw = Rand(seed, k * 8 + l, 42) * 24f - 12f + (name == "LightTube_P" ? 0f : side > 0 ? 90 : -90);
                    Prop(name, new Vector3(x, deck, zc - .55f), yaw, size, true, true);
                    if (name is "Wheel_P" or "TungstenCube" && Rand(seed, k * 8 + l, 43) > .4f)
                        Prop(name, new Vector3(x, deck, zc + .55f), yaw + 9f, size * .95f, true, true);
                }
        }

        private void Headers()
        {
            SolidSpan(-Half, 4.4f, 1.6f, Half, Lid + 1, 2.4f);
            Span(-Half, 4.45f, 1.7f, Half, 5.3f, 2.3f, metal, false, Faces.Front | Faces.Back | Faces.Bottom);
            foreach (int s in new[] { -1, 1 })
            {
                SolidSpan(s * 9.05f, 0, 1.6f, s * Half, 4.45f, 2.4f);
                Span(Mathf.Min(s * 9.05f, s * Half), 0, 1.65f, Mathf.Max(s * 9.05f, s * Half), 4.45f, 2.35f, steel, false,
                    Faces.Front | Faces.Back | (s > 0 ? Faces.Left : Faces.Right));
            }
            if (Stage == MapStage.Draft) return;
            Span(-Half, 5.18f, 1.62f, Half, 5.32f, 2.38f, steel, false, Faces.Front | Faces.Back | Faces.Bottom);
            Span(-Half, 4.36f, 1.66f, Half, 4.46f, 2.34f, steel, false, Faces.Front | Faces.Back | Faces.Bottom);
            Span(-Half, 0f, 1.75f, Half, .006f, 2.25f, hazard, false, Faces.Top);
            foreach (int s in new[] { -1, 1 })
            {
                Span(Mathf.Min(s * 9.03f, s * Half), 0, 1.63f, Mathf.Max(s * 9.03f, s * Half), 1.1f, 2.37f, hazard, false,
                    Faces.Front | Faces.Back | (s > 0 ? Faces.Left : Faces.Right));
                HeaderFace(2f + s * .3f, s, Half, 4.46f, 5.18f, new[] { -6.2f, 0f, 6.2f }, new[] { -8.5f, -3.1f, 3.1f, 8.5f });
            }

            Span(-3f, 3.6f, Divider - .75f, 3f, 4.25f, Divider + .15f, metal, true, Faces.Front | Faces.Back | Faces.Bottom);
            foreach (int s in new[] { -1, 1 })
            {
                Span(Mathf.Min(s * 2.85f, s * 3f), 0, Divider - .65f, Mathf.Max(s * 2.85f, s * 3f), 3.6f, Divider + .05f, steel, false,
                    Faces.Front | Faces.Back | (s > 0 ? Faces.Left : Faces.Right));
                Span(Mathf.Min(s * 2.83f, s * 3f), 0, Divider - .67f, Mathf.Max(s * 2.83f, s * 3f), 1f, Divider + .07f, hazard, false,
                    Faces.Front | Faces.Back | (s > 0 ? Faces.Left : Faces.Right));
                HeaderFace(Divider - .3f + s * .45f, s, 3f, 3.6f, 4.25f, new[] { 0f }, new[] { -2.1f, 2.1f });
            }
            Span(-3f, 0f, Divider - .55f, 3f, .006f, Divider - .05f, hazard, false, Faces.Top);
        }

        private void HeaderFace(float z, int s, float half, float bottom, float top, float[] panels, float[] lamps)
        {
            float d = s * .03f;
            float mid = (bottom + top) * .5f;
            Span(-half, top - .1f, z, half, top - .06f, z + s * .02f, steel, false, Faces.All);
            foreach (float x in panels)
                Span(x - 1.3f, mid - .2f, z, x + 1.3f, mid + .16f, z + d, hazard, false, Faces.All);
            foreach (float x in lamps)
            {
                Span(x - .42f, mid - .14f, z, x + .42f, mid + .12f, z + s * .045f, steel, false, Faces.All);
                Span(x - .34f, mid - .08f, z + s * .045f, x + .34f, mid + .06f, z + s * .05f, lamp, false, s > 0 ? Faces.Back : Faces.Front);
                PointLight(new Vector3(x, mid - .1f, z + s * .35f), new Color(.9f, .95f, 1f), .5f, 4.5f);
                Glow(new Vector3(x, mid - .01f, z + s * .09f), .9f, new Color(.32f, .36f, .4f));
            }
            for (float x = -half + .6f; x < half - .3f; x += 1.2f)
            {
                bool blocked = false;
                foreach (float p in panels) blocked |= Mathf.Abs(x - p) < 1.45f;
                foreach (float l in lamps) blocked |= Mathf.Abs(x - l) < .55f;
                if (!blocked) Span(x - .04f, bottom + .02f, z, x + .04f, top - .1f, z + s * .04f, steel, false, Faces.All);
            }
        }

        private void Ceilings()
        {
            for (float z = Front - 3f; z > Back + 1f; z -= 5f)
            {
                if (Mathf.Abs(z - 2f) < 1f || Mathf.Abs(z - Divider) < 1.5f) continue;
                Span(-Half, Lid, z - .14f, Half, Top, z + .14f, beam, false, Faces.Bottom | Faces.Front | Faces.Back);
                Span(-Half, Lid - .02f, z - .2f, Half, Lid + .03f, z + .2f, beam, false, Faces.Bottom | Faces.Front | Faces.Back);
            }
            foreach (float x in new[] { -6.3f, -1.7f, 1.7f, 6.3f })
                Span(x - .08f, Top - .22f, Back, x + .08f, Top, Front, beam, false, Faces.Bottom | Faces.Left | Faces.Right);
        }

        private void Doors()
        {
            foreach (float x in new[] { -5f, 5f })
            {
                RollerDoor(x, Front, -1, 3.6f, 3.9f, true);
                Exit(new Vector3(x, 4.85f, Front), -1);
            }
            RollerDoor(-5.6f, Back, 1, 3.4f, 3.9f, false);
            RollerDoor(0f, Back, 1, 3.4f, 3.9f, true);
            RollerDoor(5.6f, Back, 1, 3.4f, 3.9f, false);
            foreach (int s in new[] { -1, 1 })
            {
                Span(s * 5.3f - .08f, 0, Divider - .66f, s * 5.3f + .08f, 2.6f, Divider + .06f, steel, false, Faces.Front | Faces.Back);
                Span(s * 7.3f - .08f, 0, Divider - .66f, s * 7.3f + .08f, 2.6f, Divider + .06f, steel, false, Faces.Front | Faces.Back);
                Span(s * 5.3f - .08f, 2.6f, Divider - .66f, s * 7.3f + .08f, 2.74f, Divider + .06f, steel, false, Faces.Front | Faces.Back | Faces.Bottom);
                Exit(new Vector3(s * 6.3f, 3.05f, Divider + .06f), 1);
                Exit(new Vector3(s * 6.3f, 3.05f, Divider - .66f), -1);
            }
        }

        private void Exit(Vector3 at, int facing)
        {
            Span(at.x - .34f, at.y - .14f, at.z, at.x + .34f, at.y + .14f, at.z + facing * .09f, steel, false, Faces.All);
            Span(at.x - .3f, at.y - .11f, at.z + facing * .09f, at.x + .3f, at.y + .11f, at.z + facing * .095f, exit, false,
                facing > 0 ? Faces.Back : Faces.Front);
            PointLight(at + new Vector3(0, -.15f, facing * .45f), new Color(1f, .16f, .1f), .55f, 4f);
            Glow(at + new Vector3(0, 0, facing * .14f), .8f, new Color(.4f, .04f, .03f));
        }

        private void RollerDoor(float x, float z, int facing, float width, float height, bool raised)
        {
            float w = width * .5f;
            float f = facing * .06f;
            var face = facing > 0 ? Faces.Back : Faces.Front;
            Span(x - w, raised ? height - .22f : 0, Mathf.Min(z, z + f), x + w, height, Mathf.Max(z, z + f), rollup, false,
                face | Faces.Left | Faces.Right | (raised ? Faces.Bottom : Faces.None));
            Span(x - w - .2f, height, Mathf.Min(z, z + facing * .6f), x + w + .2f, height + .55f, Mathf.Max(z, z + facing * .6f), steel, false,
                face | Faces.Left | Faces.Right | Faces.Bottom);
            foreach (int s in new[] { -1, 1 })
            {
                float gx = x + s * (w + .1f);
                Span(gx - .1f, 0, Mathf.Min(z, z + facing * .16f), gx + .1f, height, Mathf.Max(z, z + facing * .16f), steel, false,
                    face | Faces.Left | Faces.Right);
                Span(gx - .14f, 0, Mathf.Min(z, z + facing * .22f), gx + .14f, 1.2f, Mathf.Max(z, z + facing * .22f), hazard, false,
                    face | Faces.Left | Faces.Right | Faces.Top);
            }
            Span(x - w - .3f, 0, Mathf.Min(z, z + facing * .75f), x + w + .3f, .006f, Mathf.Max(z, z + facing * .75f), hazard, false, Faces.Top);
        }

        private void PersonnelDoor(float x, float z, int facing)
        {
            var face = facing > 0 ? Faces.Back : Faces.Front;
            Span(x - .6f, 0, z, x + .6f, 2.25f, z + facing * .06f, steel, false, face | Faces.Left | Faces.Right | Faces.Top);
            Span(x - .48f, 0, z + facing * .06f, x + .48f, 2.13f, z + facing * .08f, metal, false, face | Faces.Left | Faces.Right | Faces.Top);
            Span(x + .3f, 1.0f, z + facing * .08f, x + .38f, 1.06f, z + facing * .14f, steel, false, Faces.All);
        }

        private void Fixtures()
        {
            var cool = new Color(.84f, .92f, 1f);
            void Tube(float x, float z, bool baked = true)
            {
                Span(x - .12f, 4.95f, z - .68f, x + .12f, 5.05f, z + .68f, metal, false, Faces.All);
                Span(x - .09f, 4.94f, z - .62f, x + .09f, 4.95f, z + .62f, lamp, false, Faces.Bottom);
                foreach (int e in new[] { -1, 1 })
                    Span(x - .012f, 5.05f, z + e * .5f - .012f, x + .012f, Lid, z + e * .5f + .012f, steel, false, Faces.Sides);
                var light = AreaLight(new Vector3(x, 4.92f, z), new Vector3(0, 0, .58f), new Vector3(.07f, 0, 0), Vector3.down, cool, 9f, 12f);
                if (!baked) Animated(light, LightMotion.Flicker, 1f, x * .37f + z);
                else AreaLight(new Vector3(x, 5.07f, z), new Vector3(0, 0, .6f), new Vector3(.1f, 0, 0), Vector3.up, cool, 1.6f, 6f);
                Glow(new Vector3(x, 4.9f, z), 1.6f, new Color(.22f, .25f, .28f));
            }
            for (float z = 6f; z > Back + 2f; z -= 4.2f)
            {
                if (Mathf.Abs(z - 2f) < 1.2f || Mathf.Abs(z - Divider) < 1.6f) continue;
                Tube(-1.7f, z);
                Tube(1.7f, z);
            }
            foreach (int s in new[] { -1, 1 })
                foreach (float z in new[] { 6f, -2.5f, -7.5f, -12f, -16.5f, -21f, -31f, -35.5f, -40f, -44f })
                    Tube(s * 6.3f, z, !(s > 0 && Mathf.Approximately(z, -16.5f)));

            Span(-2.6f, 4.42f, Back + .02f, -2.36f, 4.62f, Back + .3f, steel, false, Faces.All);
            Animated(SpotLight(new Vector3(-2.48f, 4.38f, Back + .25f), new Vector3(0, -.3f, 1), 46f, new Color(1f, .5f, .08f), 7f, 15f),
                LightMotion.Beacon, .9f);
            Glow(new Vector3(-2.48f, 4.34f, Back + .2f), .7f, new Color(.6f, .28f, .03f));
        }

        private void Trim()
        {
            foreach (int s in new[] { -1, 1 })
                for (float z = Front - 3f; z > Back + 1f; z -= 5f)
                {
                    if (Mathf.Abs(z - 2f) < 1f || Mathf.Abs(z - Divider) < 1.5f) continue;
                    if (Mathf.Abs(z - 4.6f) < 1.8f || Mathf.Abs(z + 12f) < 1.8f || Mathf.Abs(z + 42.4f) < 1.8f) continue;
                    float x0 = s * Half, x1 = s * (Half - .32f);
                    Span(Mathf.Min(x0, x1), 0, z - .3f, Mathf.Max(x0, x1), Lid, z + .3f, wall, true,
                        Faces.Front | Faces.Back | (s > 0 ? Faces.Left : Faces.Right));
                }
            foreach (int s in new[] { -1, 1 })
            {
                Span(s * 3.05f - .05f, 0, -23.6f, s * 3.05f + .05f, .004f, 1.3f, hazard, false, Faces.Top);
                Span(s * 3.05f - .05f, 0, -39.6f, s * 3.05f + .05f, .004f, -27f, hazard, false, Faces.Top);
            }
        }

        private void HangingTube(float x, float z, float ceilingY, float y, Color color, bool alongZ, bool flicker = false, float intensity = 7f,
            bool uplight = false)
        {
            float hx = alongZ ? .12f : .68f, hz = alongZ ? .68f : .12f;
            float lx = alongZ ? .09f : .62f, lz = alongZ ? .62f : .09f;
            var right = alongZ ? new Vector3(0, 0, .58f) : new Vector3(.58f, 0, 0);
            var forward = alongZ ? new Vector3(.07f, 0, 0) : new Vector3(0, 0, .07f);
            if (Detail)
            {
                Span(x - hx, y, z - hz, x + hx, y + .1f, z + hz, metal, false, Faces.All);
                Span(x - lx, y - .01f, z - lz, x + lx, y, z + lz, lamp, false, Faces.Bottom);
                foreach (int e in new[] { -1, 1 })
                {
                    float ex = alongZ ? x : x + e * .5f, ez = alongZ ? z + e * .5f : z;
                    Span(ex - .012f, y + .1f, ez - .012f, ex + .012f, ceilingY, ez + .012f, steel, false, Faces.Sides);
                }
            }
            var light = AreaLight(new Vector3(x, y - .03f, z), right, forward, Vector3.down, color, intensity, 11f);
            if (flicker && Stage >= MapStage.Lighting) Animated(light, LightMotion.Flicker, 1f, x * .37f + z);
            else if (flicker) light.Intensity *= .6f;
            if (uplight) AreaLight(new Vector3(x, y + .12f, z), right, forward, Vector3.up, color, intensity * .18f, 6f);
            Glow(new Vector3(x, y - .05f, z), 1.5f, new Color(.22f, .25f, .28f));
        }

        private void Lobby()
        {
            var cool = new Color(.86f, .92f, 1f);
            foreach (float x in new[] { -9f, -3f, 3f, 9f })
                foreach (float z in new[] { 13.6f, 18.6f })
                    HangingTube(x, z, 4.5f, 3.9f, cool, false);
            if (!Detail) return;

            RollerDoor(0f, 21.85f, -1, 5f, 3.6f, false);
            foreach (int s in new[] { -1, 1 })
            {
                PersonnelDoor(s * 5.4f, 21.85f, -1);
                Exit(new Vector3(s * 5.4f, 2.62f, 21.85f), -1);
            }
            Span(-1.6f, 0, 14.6f, 1.6f, 1.05f, 16.2f, metal, true);
            Span(-1.7f, 1.05f, 14.5f, 1.7f, 1.1f, 16.3f, wood);
            Span(-1.6f, 1.1f, 15.9f, 1.6f, 2.4f, 16.2f, steel, true);
            Span(-1.7f, 2.4f, 14.5f, 1.7f, 2.5f, 16.3f, steel);
            Span(-14.1f, 2.85f, 14.4f, -14.06f, 3.2f, 17.6f, greenStripe, false, Faces.Right | Faces.Top | Faces.Bottom | Faces.Front | Faces.Back);
            Span(14.06f, 2.85f, 14.6f, 14.1f, 3.2f, 17.4f, blueStripe, false, Faces.Left | Faces.Top | Faces.Bottom | Faces.Front | Faces.Back);
            Span(-14.1f, 0, 15.88f, -1.9f, .004f, 16.12f, greenStripe, false, Faces.Top);
            Span(1.9f, 0, 15.88f, 14.1f, .004f, 16.12f, blueStripe, false, Faces.Top);
            Span(-5.5f, 0, 10.3f, -5.26f, .004f, 15.88f, greenStripe, false, Faces.Top);
            Span(5.26f, 0, 10.3f, 5.5f, .004f, 15.88f, blueStripe, false, Faces.Top);
            foreach (int s in new[] { -1, 1 })
            {
                float x0 = s * 9f, x1 = s * 13f;
                Span(Mathf.Min(x0, x1), .38f, 20.9f, Mathf.Max(x0, x1), .45f, 21.5f, wood, true);
                foreach (float x in new[] { x0 + s * .3f, x1 - s * .3f })
                    Span(x - .04f, 0, 21f, x + .04f, .38f, 21.4f, steel);
            }
        }

        private void Connectors()
        {
            var cool = new Color(.86f, .92f, 1f);
            foreach (int s in new[] { -1, 1 })
            {
                float xc = s * 12f;
                int i = 0;
                for (float z = 6.5f; z > -45f; z -= 6.5f, i++)
                    HangingTube(xc, z, 4.5f, 4.05f, cool, true, s > 0 && i == 5);
                if (!Detail) continue;
                float xp = s * 13.92f;
                foreach (float y in new[] { 3.7f, 3.95f })
                    Span(xp - .08f, y, -46f, xp + .08f, y + .14f, 10f, steel, false, Faces.Bottom | Faces.Top | Faces.Left | Faces.Right);
                Span(xc - .1f, 0, -45.9f, xc + .1f, .004f, 10.25f, s < 0 ? greenStripe : blueStripe, false, Faces.Top);
            }
        }

        private void Freight()
        {
            Container(-14.02f, -60f, -11.58f, -53.94f, 2, 0);
            Container(-14.02f, -68f, -11.58f, -61.94f, 1, 1);
            Container(-14.02f, -85.9f, -11.58f, -79.84f, 2, 2);
            Container(11.58f, -68.5f, 14.02f, -62.44f, 2, 3);
            Container(11.58f, -85.9f, 14.02f, -79.84f, 1, 0);
            Container(-6f, -67.22f, .06f, -64.78f, 1, 1);
            Container(4.2f, -80f, 6.64f, -73.94f, 1, 2);
            var warm = new Color(1f, .93f, .82f);
            foreach (float x in new[] { -6.5f, 6.5f })
                foreach (float z in new[] { -54f, -66f, -78f })
                {
                    if (Detail)
                    {
                        Span(x - .35f, 7.4f, z - .35f, x + .35f, 7.7f, z + .35f, metal, false, Faces.Bottom | Faces.Sides);
                        Span(x - .28f, 7.39f, z - .28f, x + .28f, 7.4f, z + .28f, lamp, false, Faces.Bottom);
                        Rod(new Vector3(x, 7.7f, z), new Vector3(x, 8f, z), .04f, steel);
                    }
                    AreaLight(new Vector3(x, 7.36f, z), new Vector3(.26f, 0, 0), new Vector3(0, 0, .26f), Vector3.down, warm, 16f, 17f);
                    Glow(new Vector3(x, 7.34f, z), 1.8f, new Color(.32f, .29f, .24f));
                }
            PointLight(new Vector3(-13.6f, 3.2f, -74f), warm, .8f, 6f);
            PointLight(new Vector3(13.6f, 3.2f, -55f), warm, .8f, 6f);
            PointLight(new Vector3(13.6f, 3.2f, -74f), warm, .8f, 6f);
            if (!Detail) return;

            foreach (int s in new[] { -1, 1 })
            {
                float a = s * 13.55f, b = s * 14.1f;
                Span(Mathf.Min(a, b), 6.4f, -86f, Mathf.Max(a, b), 6.75f, -46.3f, beam, false,
                    Faces.Bottom | Faces.Top | (s > 0 ? Faces.Left : Faces.Right));
                for (float z = -50f; z > -86f; z -= 8f)
                    Span(Mathf.Min(s * 13.75f, b), 5.9f, z - .18f, Mathf.Max(s * 13.75f, b), 6.4f, z + .18f, beam, false,
                        Faces.Bottom | Faces.Front | Faces.Back | (s > 0 ? Faces.Left : Faces.Right));
            }
            Span(-13.55f, 6.75f, -63.5f, 13.55f, 7.25f, -62.5f, hazard, false, Faces.All);
            Span(1.2f, 6.5f, -63.7f, 2.8f, 6.75f, -62.3f, steel);
            Rod(new Vector3(1.8f, 6.5f, -63f), new Vector3(1.8f, 3.9f, -63f), .03f, steel);
            Rod(new Vector3(2.2f, 6.5f, -63f), new Vector3(2.2f, 3.9f, -63f), .03f, steel);
            Span(1.55f, 3.4f, -63.35f, 2.45f, 3.9f, -62.65f, hazard);
            Rod(new Vector3(2f, 3.4f, -63f), new Vector3(2f, 3f, -63f), .09f, steel);
            foreach (var (x, z) in new[] { (-7.5f, -51.5f), (-4.8f, -51.5f), (7.8f, -57f), (-8f, -76f), (8.5f, -70f) })
            {
                Span(x - .6f, 0, z - .5f, x + .6f, .14f, z + .5f, wood, true);
                Span(x - .55f, .14f, z - .45f, x + .55f, .9f, z + .45f, cardboard, true);
            }
            foreach (int s in new[] { -1, 1 })
                Span(s * 2.6f - .05f, 0, -86f, s * 2.6f + .05f, .004f, -47f, hazard, false, Faces.Top);
            RollerDoor(0f, -86f, 1, 4f, 4f, true);
        }

        private void Container(float x0, float z0, float x1, float z1, int levels, int tint)
        {
            const float height = 2.59f;
            for (int l = 0; l < levels; l++)
            {
                float y = l * height;
                Span(x0, y, z0, x1, y + height, z1, crates[(tint + l) % crates.Length], true);
                if (!Detail) continue;
                foreach (float cx in new[] { x0, x1 })
                    foreach (float cz in new[] { z0, z1 })
                        Span(cx - .07f, y, cz - .07f, cx + .07f, y + height, cz + .07f, steel);
            }
        }

        private void Tunnel()
        {
            int i = 0;
            for (float x = -58f; x < 60f; x += 7f, i++)
                HangingTube(x, -89.15f, 4.2f, 3.75f, new Color(.86f, .92f, 1f), false, i == 4 || i == 13, 6.5f);
            if (!Detail) return;
            foreach (float y in new[] { 3.05f, 3.4f })
                Span(-61.85f, y, -92f, 61.85f, y + .22f, -91.74f, steel, false, Faces.Back | Faces.Top | Faces.Bottom);
            for (float x = -60f; x < 61f; x += 6f)
                Span(x - .05f, 2.95f, -92f, x + .05f, 3.75f, -91.68f, steel, false, Faces.Back | Faces.Left | Faces.Right | Faces.Bottom);
            Span(-61.85f, 0, -89.25f, 61.85f, .004f, -89.05f, hazard, false, Faces.Top);
        }

        private void Office()
        {
            var white = new Color(.95f, 1f, .96f);
            foreach (var room in rooms)
            {
                if (room.Style != office || room.Name == "security") continue;
                float w = room.X1 - room.X0, d = room.Z1 - room.Z0;
                int nx = Mathf.Max(1, Mathf.RoundToInt(w / 4.2f)), nz = Mathf.Max(1, Mathf.RoundToInt(d / 4.2f));
                for (int i = 0; i < nx; i++)
                    for (int j = 0; j < nz; j++)
                    {
                        float roll = Rand(++lightSeed, 5, 91);
                        Troffer(room.X0 + (i + .5f) * w / nx, room.Z0 + (j + .5f) * d / nz, room.H, white, roll < .05f ? 2 : roll < .065f ? 1 : 0);
                    }
            }
            Reception();
            Cubicles();
            Conference();
            BreakRoom();
            Archive();
            foreach (var room in rooms.Where(r => r.Name == "office")) OfficeRoom(room);
            ServerRoom();
            CopyRoom();
            OfficeStorage();
        }

        private void Troffer(float x, float z, float h, Color color, int mode)
        {
            Flat(x - .3f, z - .6f, x + .3f, z + .6f, h - .012f, mode == 2 ? deadTroffer : troffer, false);
            if (mode == 2) return;
            var light = AreaLight(new Vector3(x, h - .03f, z), new Vector3(.3f, 0, 0), new Vector3(0, 0, .6f), Vector3.down, color, 2.6f, 7f);
            if (mode == 1 && Stage >= MapStage.Lighting) Animated(light, LightMotion.Flicker, .8f + Rand(lightSeed, 1, 92) * .6f, Rand(lightSeed, 2, 93));
            else if (mode == 1) light.Intensity *= .6f;
            Glow(new Vector3(x, h - .04f, z), 1.1f, new Color(.2f, .21f, .2f));
        }

        private void Reception()
        {
            Span(-24f, 0, 12f, -18.2f, 1.05f, 12.8f, officeTrim, true);
            Span(-24.05f, 1.05f, 11.95f, -18.15f, 1.1f, 12.85f, wood);
            Span(-19f, 0, 12.8f, -18.2f, 1.05f, 15f, officeTrim, true);
            Span(-19.05f, 1.05f, 12.8f, -18.15f, 1.1f, 15.05f, wood);
            if (!Detail) return;
            Crt(-21.5f, 1.1f, 12.4f, 1, .17f);
            Span(-27f, 1.5f, 21.81f, -17f, 2.7f, 21.85f, greenStripe, false, Faces.Front | Faces.Top | Faces.Bottom | Faces.Left | Faces.Right);
            Span(-26.6f, 1.75f, 21.79f, -17.4f, 1.85f, 21.81f, whiteboard, false, Faces.Front);
            Span(-26.6f, 2.35f, 21.79f, -17.4f, 2.45f, 21.81f, whiteboard, false, Faces.Front);
            foreach (float x0 in new[] { -34.5f, -31f })
            {
                Span(x0, .4f, 20.95f, x0 + 2.8f, .46f, 21.55f, plastic, true);
                Span(x0 + .1f, 0, 21.05f, x0 + .18f, .4f, 21.45f, steel);
                Span(x0 + 2.62f, 0, 21.05f, x0 + 2.7f, .4f, 21.45f, steel);
            }
        }

        private void Cubicles()
        {
            int seed = 200;
            foreach (float cx in new[] { -29.5f, -20.8f })
                foreach (float cz in new[] { -1f, -10.5f, -20f })
                    Pod(cx, cz, ++seed);
        }

        private void Pod(float cx, float cz, int seed)
        {
            const float half = 2.6f, height = 1.45f, thick = .03f;
            bool knocked = seed == 206;
            Span(cx - half, 0, cz - thick, cx + half, height, cz + thick, fabric, true);
            if (knocked)
                Box(new Vector3(cx + 1.4f, .95f, cz - 1.1f), new Vector3(.06f, 1.45f, 2.5f), Quaternion.Euler(0, 8f, 62f), fabric);
            else Span(cx - thick, 0, cz - half, cx + thick, height, cz, fabric, true);
            Span(cx - thick, 0, cz, cx + thick, height, cz + half, fabric, true);
            if (!Detail) return;
            Span(cx - half, height, cz - thick - .01f, cx + half, height + .03f, cz + thick + .01f, officeTrim);
            foreach (int qx in new[] { -1, 1 })
                foreach (int qz in new[] { -1, 1 })
                {
                    float dx = cx + qx * 1.32f, dz = cz + qz * .42f;
                    Span(dx - 1.1f, .72f, dz - .38f, dx + 1.1f, .76f, dz + .38f, wood, false, Faces.All);
                    SolidSpan(dx - 1.1f, 0, dz - .38f, dx + 1.1f, .76f, dz + .38f);
                    foreach (int e in new[] { -1, 1 })
                        Span(dx + e * 1.06f - .02f, 0, dz - .36f, dx + e * 1.06f + .02f, .72f, dz + .36f, officeTrim);
                    if (Rand(seed, qx + qz * 3, 81) > .2f) Crt(dx + qx * .45f, .76f, cz + qz * .35f, qz, .16f);
                    Span(dx - .3f, .76f, cz + qz * .62f - .09f, dx + .2f, .78f, cz + qz * .62f + .09f, beige);
                }
        }

        private void Crt(float x, float y, float z, int facing, float size)
        {
            float w = size * 1.25f, h = size * 2.05f;
            Span(x - w, y, z - .19f, x + w, y + h, z + .19f, beige, false, Faces.All);
            Span(x - w * .62f, y + .06f, z - facing * .19f - .12f * facing, x + w * .62f, y + h - .06f, z - facing * .19f, beige, false,
                Faces.Top | Faces.Left | Faces.Right | (facing > 0 ? Faces.Front : Faces.Back));
            float sz = z + facing * .19f;
            Span(x - size, y + .09f, Mathf.Min(sz, sz + facing * .004f), x + size, y + h - .07f, Mathf.Max(sz, sz + facing * .004f), screen, false,
                facing > 0 ? Faces.Back : Faces.Front);
        }

        private void Conference()
        {
            SolidSpan(-30f, 0, -54f, -20f, .78f, -52f);
            Span(-30f, .72f, -54f, -20f, .78f, -52f, wood, false, Faces.All);
            if (!Detail) return;
            Span(-29.4f, .25f, -53.04f, -20.6f, .72f, -52.96f, officeTrim);
            foreach (float x in new[] { -29.6f, -20.4f })
                foreach (float z in new[] { -53.7f, -52.3f })
                    Span(x - .04f, 0, z - .04f, x + .04f, .72f, z + .04f, steel);
            Span(-14.45f, 1f, -57f, -14.4f, 2.2f, -49f, whiteboard, false, Faces.Left | Faces.Top | Faces.Bottom | Faces.Front | Faces.Back);
            Span(-14.52f, .97f, -57f, -14.4f, 1f, -49f, steel);
            Span(-28f, 1.1f, -61.85f, -22f, 2.7f, -61.81f, whiteboard, false, Faces.Back | Faces.Left | Faces.Right | Faces.Bottom);
            Span(-28.1f, 2.7f, -61.85f, -21.9f, 2.82f, -61.7f, steel);
            Span(-25.2f, 2.85f, -53.3f, -24.8f, 3f, -52.7f, plastic);
            Rod(new Vector3(-25f, 3f, -53f), new Vector3(-25f, 3.2f, -53f), .04f, steel);
        }

        private void BreakRoom()
        {
            Span(-34f, 0, -86f, -22f, .9f, -85.35f, officeTrim, true, Faces.Back | Faces.Top | Faces.Left | Faces.Right);
            Span(-35.7f, 0, -86f, -34.9f, 1.9f, -85.25f, whiteboard, true, Faces.Back | Faces.Top | Faces.Left | Faces.Right);
            foreach (float z in new[] { -66.6f, -67.9f })
            {
                Span(-35.85f, 0, z - .6f, -35f, 1.9f, z + .6f, plastic, true, Faces.Right | Faces.Top | Faces.Front | Faces.Back);
                if (Detail)
                {
                    Span(-35.02f, .9f, z - .45f, -35f, 1.8f, z + .45f, glowBlue, false, Faces.Right);
                    Glow(new Vector3(-34.9f, 1.35f, z), 1.2f, new Color(.08f, .14f, .26f));
                }
            }
            PointLight(new Vector3(-34.4f, 1.4f, -67.25f), new Color(.5f, .7f, 1f), .5f, 4f);
            foreach (float x in new[] { -29f, -22f })
                foreach (float z in new[] { -71f, -79f })
                {
                    SolidSpan(x - .55f, 0, z - .55f, x + .55f, .74f, z + .55f);
                    Span(x - .55f, .7f, z - .55f, x + .55f, .74f, z + .55f, whiteboard, false, Faces.All);
                    Span(x - .05f, 0, z - .05f, x + .05f, .7f, z + .05f, steel);
                }
            if (!Detail) return;
            Span(-34.05f, .9f, -86f, -21.95f, .95f, -85.3f, whiteboard, false, Faces.Back | Faces.Top | Faces.Left | Faces.Right);
            Span(-34f, 1.6f, -86f, -22f, 2.3f, -85.65f, officeTrim, false, Faces.Back | Faces.Bottom | Faces.Left | Faces.Right);
            Span(-29.4f, .9f, -85.95f, -28.6f, .91f, -85.5f, steel, false, Faces.Top);
            Span(-25.6f, .95f, -85.9f, -25.1f, 1.25f, -85.5f, plastic);
        }

        private void Archive()
        {
            int seed = 300;
            foreach (float z in new[] { 2.6f, 5.8f, 9f, 12.2f, 15.4f, 18.6f })
                Shelving(-60.6f, -45f, z, ++seed);
        }

        private void Shelving(float x0, float x1, float z, int seed)
        {
            const float depth = .3f, height = 2.2f;
            SolidSpan(x0, 0, z - depth, x1, height, z + depth);
            int bays = Mathf.Max(1, Mathf.RoundToInt((x1 - x0) / 1.5f));
            float bay = (x1 - x0) / bays;
            float[] levels = { .1f, .75f, 1.4f, 2.05f };
            if (!Detail)
            {
                Span(x0, 0, z - depth, x1, height, z + depth, wood);
                return;
            }
            for (int k = 0; k <= bays; k++)
            {
                float x = x0 + k * bay;
                Span(x - .03f, 0, z - depth, x + .03f, height, z - depth + .05f, steel);
                Span(x - .03f, 0, z + depth - .05f, x + .03f, height, z + depth, steel);
            }
            foreach (float y in levels)
                Span(x0, y, z - depth, x1, y + .04f, z + depth, wood, false, Faces.Top | Faces.Bottom | Faces.Front | Faces.Back);
            for (int k = 0; k < bays; k++)
                for (int l = 0; l < 3; l++)
                {
                    float roll = Rand(seed, k * 4 + l, 61);
                    if (roll < .25f) continue;
                    int n = roll > .7f ? 3 : 2;
                    float slot = (bay - .16f) / n;
                    for (int b = 0; b < n; b++)
                    {
                        float bw = slot * (.72f + Rand(seed, k * 16 + l * 4 + b, 62) * .2f);
                        float bh = .26f + Rand(seed, k * 16 + l * 4 + b, 63) * .14f;
                        float bx = x0 + k * bay + .08f + (b + .5f) * slot;
                        Span(bx - bw * .5f, levels[l] + .04f, z - .25f, bx + bw * .5f, levels[l] + .04f + bh, z + .25f, cardboard, false,
                            Faces.Top | Faces.Front | Faces.Back | Faces.Left | Faces.Right);
                    }
                }
        }

        private void OfficeRoom(Room room)
        {
            float cx = (room.X0 + room.X1) * .5f, dz = room.Z0 + 2.4f;
            SolidSpan(cx - .8f, 0, dz - .4f, cx + .8f, .76f, dz + .4f);
            Span(cx - .8f, .72f, dz - .4f, cx + .8f, .76f, dz + .4f, wood, false, Faces.All);
            Span(cx - .78f, 0, dz - .38f, cx - .3f, .72f, dz + .38f, officeTrim, false, Faces.Sides);
            Span(cx + .74f, 0, dz - .38f, cx + .78f, .72f, dz + .38f, officeTrim, false, Faces.Sides);
            Span(room.X0 + .3f, 0, room.Z1 - .65f, room.X0 + .8f, 1.32f, room.Z1, steel, true, Faces.Top | Faces.Front | Faces.Left | Faces.Right);
            Span(room.X1 - 3.4f, 0, room.Z1 - .36f, room.X1 - 1.4f, 1.9f, room.Z1, officeTrim, true, Faces.Top | Faces.Front | Faces.Left | Faces.Right);
            if (!Detail) return;
            Crt(cx + .3f, .76f, dz - .05f, 1, .15f);
            for (int l = 0; l < 4; l++)
            {
                float y = .3f + l * .42f;
                Span(room.X1 - 3.35f, y, room.Z1 - .38f, room.X1 - 1.45f, y + .02f, room.Z1, wood, false, Faces.Top | Faces.Front);
            }
            for (int d = 0; d < 3; d++)
                Span(room.X0 + .34f, .1f + d * .42f, room.Z1 - .66f, room.X0 + .76f, .44f + d * .42f, room.Z1 - .65f, metal, false, Faces.Front);
        }

        private void ServerRoom()
        {
            foreach (float z in new[] { -36.5f, -45.5f })
            {
                SolidSpan(-58.5f, 0, z - .5f, -44.7f, 2.1f, z + .5f);
                if (!Detail) { Span(-58.5f, 0, z - .5f, -44.7f, 2.1f, z + .5f, steel); continue; }
                for (int k = 0; k < 23; k++)
                {
                    float x = -58.5f + k * .6f;
                    Span(x + .01f, 0, z - .5f, x + .59f, 2.1f, z + .5f, steel, false, Faces.Top | Faces.Front | Faces.Back |
                        (k == 0 ? Faces.Left : Faces.None) | (k == 22 ? Faces.Right : Faces.None));
                    foreach (int side in new[] { -1, 1 })
                    {
                        float fz = z + side * .5f;
                        for (int l = 0; l < 3; l++)
                        {
                            float roll = Rand(k * 7 + l, (int)z + side * 3, 51);
                            if (roll < .35f) continue;
                            var finish = roll < .75f ? glowGreen : roll < .9f ? glowBlue : glowAmber;
                            float y = .5f + l * .5f;
                            Span(x + .1f, y, Mathf.Min(fz, fz + side * .004f), x + .32f, y + .03f, Mathf.Max(fz, fz + side * .004f), finish, false,
                                side > 0 ? Faces.Back : Faces.Front);
                        }
                    }
                }
                Span(-58.5f, 2.7f, z - .2f, -44.7f, 2.75f, z + .2f, steel, false, Faces.Bottom | Faces.Top | Faces.Front | Faces.Back);
                foreach (float x in new[] { -56f, -51.6f, -47.2f })
                    Glow(new Vector3(x, 1.2f, z + .56f), .6f, new Color(.03f, .12f, .05f));
            }
            Span(-61.85f, 0, -42.5f, -61f, 2.2f, -39.5f, beige, true, Faces.Right | Faces.Top | Faces.Front | Faces.Back);
            if (Detail) Span(-61.02f, .3f, -42.2f, -61f, 1.9f, -39.8f, screen, false, Faces.Right);
            PointLight(new Vector3(-51f, 2.4f, -41f), new Color(.6f, .8f, 1f), .7f, 9f);
        }

        private void CopyRoom()
        {
            foreach (float z in new[] { -61.4f, -57.6f })
            {
                Span(-61.85f, 0, z - .65f, -60.75f, 1f, z + .65f, beige, true, Faces.Right | Faces.Top | Faces.Front | Faces.Back);
                if (Detail) Span(-61.7f, 1f, z - .55f, -60.9f, 1.06f, z + .55f, plastic, false, Faces.Top | Faces.Sides);
            }
            SolidSpan(-53f, 0, -60.2f, -47f, .9f, -57.8f);
            Span(-53f, .86f, -60.2f, -47f, .9f, -57.8f, wood, false, Faces.All);
            Shelving(-58f, -55f, -65.5f, 360);
        }

        private void OfficeStorage()
        {
            Shelving(-60.6f, -44f, -69.2f, 370);
            Shelving(-60.6f, -44f, -72.6f, 371);
            Shelving(-60.6f, -52.6f, -79.4f, 372);
            Shelving(-49.4f, -44f, -79.4f, 373);
            Shelving(-60.6f, -52.6f, -82.8f, 374);
            Shelving(-49.4f, -44f, -82.8f, 375);
        }

        private void Containment()
        {
            var cold = new Color(.8f, .9f, 1f);
            foreach (var room in rooms)
            {
                if (room.Style != containment || room.Name is "cell" or "breach") continue;
                float w = room.X1 - room.X0, d = room.Z1 - room.Z0;
                int nx = Mathf.Max(1, Mathf.RoundToInt(w / 5.5f)), nz = Mathf.Max(1, Mathf.RoundToInt(d / 5.5f));
                bool spine = room.Name == "containment-spine";
                for (int i = 0; i < nx; i++)
                    for (int j = 0; j < nz; j++)
                    {
                        float roll = Rand(++lightSeed, 7, 95);
                        int mode = spine ? (roll < .14f ? 2 : roll < .24f ? 1 : 0) : roll < .08f ? 2 : roll < .12f ? 1 : 0;
                        Strip(room.X0 + (i + .5f) * w / nx, room.Z0 + (j + .5f) * d / nz, room.H, cold, mode, room.Name == "cryo" ? 3.5f : 6f);
                    }
            }
            for (int i = 0; i < 6; i++)
            {
                float z1 = North - i * 12f;
                Cell(i, z1 - 12f, z1);
            }
            Breach();
            Airlock();
            Lab();
            Control();
            Cryo();
            Generator();
            Gore();
        }

        private void Strip(float x, float z, float h, Color color, int mode, float intensity)
        {
            if (Detail)
            {
                Span(x - .12f, h - .09f, z - .72f, x + .12f, h, z + .72f, metal, false, Faces.Bottom | Faces.Sides);
                Span(x - .08f, h - .1f, z - .64f, x + .08f, h - .09f, z + .64f, mode == 2 ? deadLamp : lamp, false, Faces.Bottom);
            }
            if (mode == 2) return;
            var light = AreaLight(new Vector3(x, h - .13f, z), new Vector3(0, 0, .6f), new Vector3(.06f, 0, 0), Vector3.down, color, intensity, 11f);
            if (mode == 1 && Stage >= MapStage.Lighting) Animated(light, LightMotion.Flicker, .9f + Rand(lightSeed, 3, 96) * .5f, Rand(lightSeed, 4, 97));
            else if (mode == 1) light.Intensity *= .6f;
            Glow(new Vector3(x, h - .14f, z), 1.4f, new Color(.2f, .23f, .27f));
        }

        private void Cell(int index, float z0, float z1)
        {
            float zc = (z0 + z1) * .5f, door = zc + 2.5f;
            const float x0 = 40.15f, x1 = 61.85f;
            Span(57.4f, 0, zc - 1.2f, x1, .55f, zc + 1.2f, wall, true, Faces.Top | Faces.Front | Faces.Back | Faces.Left);
            foreach (float z in new[] { zc - 1.45f, zc + 1.45f })
                Span(56.9f, 0, z - .06f, 57.02f, 2.4f, z + .06f, steel, true);
            Span(56.9f, 2.3f, zc - 1.51f, 57.02f, 2.42f, zc + 1.51f, steel);
            if (Detail)
            {
                Span(50.6f, 0, zc - .3f, 51.4f, .005f, zc + .3f, steel, false, Faces.Top);
                Span(x0, 0, door - 1.15f, x0 + .5f, .005f, door + 1.15f, hazard, false, Faces.Top);
                Span(39.35f, 0, door - 1.15f, 39.85f, .005f, door + 1.15f, hazard, false, Faces.Top);
                Span(50.7f, 4.82f, zc - .3f, 51.3f, 5f, zc + .3f, metal, false, Faces.Bottom | Faces.Sides);
                Span(50.76f, 4.81f, zc - .24f, 51.24f, 4.82f, zc + .24f, index == 4 ? deadLamp : lamp, false, Faces.Bottom);
                foreach (float z in new[] { zc - .7f, zc + .7f })
                {
                    var top = new Vector3(56.85f, 2.3f, z);
                    if (index == 0) Rod(top, new Vector3(56.85f, 1.1f, z), .04f, steel);
                    else
                    {
                        Rod(top, new Vector3(56.7f, 1.6f, z + .1f), .04f, steel);
                        Rod(new Vector3(55.4f, .03f, z - .4f), new Vector3(56.3f, .03f, z + .2f), .04f, steel);
                    }
                }
            }
            if (index != 4)
            {
                var light = PointLight(new Vector3(51f, 4.5f, zc), new Color(.8f, .88f, 1f), index == 0 ? .9f : 1.6f, 12f);
                if (index == 2 && Stage >= MapStage.Lighting) Animated(light, LightMotion.Flicker, 1.3f, zc);
                Glow(new Vector3(51f, 4.75f, zc), 1.2f, new Color(.2f, .23f, .27f));
            }
            CellDoor(door, index);
            if (Detail) Bars(cellWindows[index], index == 4 ? .28f : index == 2 ? .12f : 0f, 600 + index);
        }

        private void CellDoor(float door, int state)
        {
            float z0 = door - .9f, z1 = door + .9f;
            const float h = 2.65f;
            switch (state)
            {
                case 0:
                    DoorSlab(new Vector3(40f, h * .5f, door), 1.9f, h, Quaternion.identity);
                    break;
                case 1:
                    DoorSlab(new Vector3(40f, h * .5f, (z0 + 1f + z1) * .5f), z1 - z0 - 1f, h, Quaternion.identity);
                    break;
                case 2:
                    DoorSlab(new Vector3(38f, .17f, door - .5f), 1.9f, h, Quaternion.Euler(0, 28f, 0) * Quaternion.Euler(0, 0, 86f));
                    if (Detail) Rod(new Vector3(39.75f, 0, z1 + .05f), new Vector3(39.2f, 2.4f, z1 + .3f), .1f, steel);
                    break;
                case 3:
                    DoorSlab(new Vector3(40f, .85f, (z0 + .9f + z1) * .5f), z1 - z0 - .9f, 1.7f, Quaternion.identity);
                    DoorSlab(new Vector3(40f - Mathf.Sin(40f * Mathf.Deg2Rad) * .48f, 1.7f + Mathf.Cos(40f * Mathf.Deg2Rad) * .48f, (z0 + .9f + z1) * .5f),
                        z1 - z0 - .9f, .95f, Quaternion.Euler(0, 0, 40f), false);
                    break;
                case 4:
                    DoorSlab(new Vector3(40f, h * .5f, (z0 + .65f + z1) * .5f), z1 - z0 - .65f, h, Quaternion.identity);
                    break;
                case 5:
                    DoorSlab(new Vector3(36.15f + .07f + Mathf.Sin(12f * Mathf.Deg2Rad) * h * .5f, Mathf.Cos(12f * Mathf.Deg2Rad) * h * .5f, -37.6f), 1.9f, h,
                        Quaternion.Euler(0, 6f, 0) * Quaternion.Euler(0, 0, 12f));
                    if (Detail) Rod(new Vector3(39.75f, 0, z0 - .05f), new Vector3(39.1f, 2.5f, z0 - .4f), .1f, steel);
                    break;
            }
        }

        private void DoorSlab(Vector3 center, float width, float height, Quaternion rotation, bool solid = true)
        {
            Box(center, new Vector3(.12f, height, width), rotation, doorSteel, solid);
            if (!Detail) return;
            if (height > 1.2f) Box(center + rotation * new Vector3(0, -height * .5f + .25f, 0), new Vector3(.14f, .3f, width * .98f), rotation, hazard);
            if (height > 2f && width > .9f)
                Box(center + rotation * new Vector3(0, height * .5f - .7f, 0), new Vector3(.135f, .22f, .5f), rotation, screen);
        }

        private void Bars(Opening gap, float bend, int seed)
        {
            int count = Mathf.RoundToInt(gap.Width / .15f);
            float mid = (gap.Bottom + gap.Top) * .5f;
            for (int i = 1; i < count; i++)
            {
                float t = gap.C0 + i * gap.Width / count;
                var bottom = Along(gap, t, gap.Bottom, 0);
                var top = Along(gap, t, gap.Top, 0);
                float k = bend * Mathf.Sin(Mathf.PI * i / count) * (.6f + .4f * Rand(seed, i, 71));
                if (k > .01f)
                {
                    var middle = Along(gap, t + (Rand(seed, i, 72) - .5f) * .12f, mid, -k);
                    Rod(bottom, middle, .03f, steel);
                    Rod(middle, top, .03f, steel);
                }
                else Rod(bottom, top, .03f, steel);
            }
            foreach (float f in new[] { .3f, .7f })
            {
                float y = Mathf.Lerp(gap.Bottom, gap.Top, f);
                if (bend > 0)
                {
                    Rod(Along(gap, gap.C0, y, 0), Along(gap, gap.C0 + gap.Width * .32f, y, -bend * .4f), .035f, steel);
                    Rod(Along(gap, gap.C1, y, 0), Along(gap, gap.C1 - gap.Width * .32f, y, -bend * .4f), .035f, steel);
                }
                else Rod(Along(gap, gap.C0, y, 0), Along(gap, gap.C1, y, 0), .035f, steel);
            }
        }

        private void Breach()
        {
            Span(46f, 0, -73f, 56f, .3f, -63f, metal, true, Faces.Top | Faces.Sides);
            var pylons = new[] { new Vector3(46.5f, .3f, -72.5f), new Vector3(55.5f, .3f, -72.5f), new Vector3(46.5f, .3f, -63.5f), new Vector3(55.5f, .3f, -63.5f) };
            foreach (var p in pylons) Span(p.x - .3f, .3f, p.z - .3f, p.x + .3f, 3.6f, p.z + .3f, steel, true);

            var lean = Quaternion.Euler(0, 0, 20f);
            var slab = new Vector3(36.3f + Mathf.Sin(20f * Mathf.Deg2Rad) * 2.05f, Mathf.Cos(20f * Mathf.Deg2Rad) * 2.05f, -68f);
            Box(slab, new Vector3(.3f, 4.1f, 4.3f), lean, doorSteel, true);
            if (Detail)
            {
                Box(slab + lean * new Vector3(0, -1.6f, 0), new Vector3(.32f, .5f, 4.2f), lean, hazard);
                Box(new Vector3(40.25f, 3.72f, -66.6f), new Vector3(.3f, .6f, 1.3f), Quaternion.Euler(8f, 0, -28f), doorSteel);
                Rod(new Vector3(39.75f, 0, -70.05f), new Vector3(39.3f, 3.6f, -70.4f), .12f, steel);
                Rod(new Vector3(40.3f, 0, -65.95f), new Vector3(41.1f, 3.8f, -65.6f), .12f, steel);
            }
            Box(new Vector3(51.4f, .15f, -89.3f), new Vector3(.12f, 2.85f, 2.3f), Quaternion.Euler(0, 64f, 0) * Quaternion.Euler(0, 0, 87f), doorSteel, true);

            var high = new Vector3(60.9f, 3.4f, -53.2f);
            var low = new Vector3(58.4f, .12f, -65.5f);
            var along = Quaternion.LookRotation(low - high);
            Box((high + low) * .5f, new Vector3(1.1f, .08f, (low - high).magnitude), along, metal, true);
            Span(60.75f, 3.36f, -53.2f, East - T, 3.44f, -50.15f, metal, true);
            Span(60.75f, 3.44f, -53.2f, 60.8f, 4.4f, -50.15f, steel);
            if (Detail)
            {
                var side = along * Vector3.right * .52f;
                foreach (int s in new[] { -1, 1 })
                {
                    var rail = Vector3.up * .95f + side * s;
                    Rod(high + rail, low + rail + new Vector3(0, -.2f, 0), .05f, steel);
                    for (float f = .1f; f < 1f; f += .22f)
                    {
                        var foot = Vector3.Lerp(high, low, f) + side * s;
                        Rod(foot, foot + Vector3.up * .95f, .04f, steel);
                    }
                }
                int c = 0;
                foreach (var p in pylons)
                {
                    var toward = (new Vector3(51f, .3f, -68f) - p).normalized;
                    var hang = p + new Vector3(0, 2.2f, 0) + toward * .32f;
                    var drop = p + toward * 1.6f + new Vector3(0, .03f, 0);
                    var end = p + toward * 2.6f + Vector3.Cross(toward, Vector3.up) * (Rand(c, 1, 31) - .5f) + new Vector3(0, .03f, 0);
                    Rod(hang, drop, .07f, steel);
                    Rod(drop, end, .07f, steel);
                    Span(end.x - .14f, .3f, end.z - .14f, end.x + .14f, .42f, end.z + .14f, steel);
                    c++;
                }
                foreach (int s in new[] { -1, 1 })
                {
                    Span(46f, .3f, s < 0 ? -73f : -63.3f, 56f, .306f, s < 0 ? -72.7f : -63f, hazard, false, Faces.Top);
                    Span(s < 0 ? 46f : 55.7f, .3f, -72.7f, s < 0 ? 46.3f : 56f, .306f, -63.3f, hazard, false, Faces.Top);
                }
                for (int g = 0; g < 4; g++)
                    Box(new Vector3(40.16f, 2.4f - g * .1f, -62.6f - g * .28f), new Vector3(.012f, 1.9f, .06f), Quaternion.Euler(28f, 0, 0), screen);
                for (int r = 0; r < 7; r++)
                {
                    float size = .25f + Rand(r, 2, 33) * .45f;
                    var at = new Vector3(42f + Rand(r, 3, 33) * 4f, size * .4f, -73f + Rand(r, 4, 33) * 10f);
                    Box(at, Vector3.one * size, Quaternion.Euler(Rand(r, 5, 33) * 40f, Rand(r, 6, 33) * 360f, Rand(r, 7, 33) * 30f), wall, true);
                }
            }

            var cold = new Color(.75f, .85f, 1f);
            Strip(51f, -57f, 7f, cold, 0, 6.5f);
            Strip(51f, -79f, 7f, cold, 1, 6.5f);
            Strip(44f, -68f, 7f, cold, 2, 6.5f);
            Strip(58f, -68f, 7f, cold, 0, 5f);
            foreach (float x in new[] { 44f, 58f })
            {
                Span(x - .15f, 5.05f, -50.15f - .3f, x + .15f, 5.35f, -50.15f, steel, false, Faces.All);
                var beacon = SpotLight(new Vector3(x, 5f, -50.6f), new Vector3(0, -.35f, -1), 50f, new Color(1f, .1f, .06f), 6f, 22f);
                if (Stage >= MapStage.Lighting) Animated(beacon, LightMotion.Beacon, .7f + (x - 44f) * .02f);
                else beacon.Intensity *= .3f;
                Glow(new Vector3(x, 4.98f, -50.5f), .9f, new Color(.5f, .04f, .02f));
            }
            PointLight(new Vector3(41f, 3.8f, -68f), new Color(1f, .15f, .08f), .9f, 8f);
            PointLight(new Vector3(51f, 3f, -84.5f), new Color(1f, .15f, .08f), .6f, 7f);
        }

        private void Airlock()
        {
            if (!Detail) return;
            for (float z = 11f; z < 21.5f; z += .8f)
            {
                Span(14.4f, 0, z, 23.85f, .004f, z + .4f, hazard, false, Faces.Top);
            }
            foreach (float x in new[] { 17f, 21f })
                foreach (float z in new[] { 13f, 19f })
                {
                    Span(x - .15f, 4.05f, z - .15f, x + .15f, 4.2f, z + .15f, steel, false, Faces.Bottom | Faces.Sides);
                    Span(x - .08f, 4.04f, z - .08f, x + .08f, 4.05f, z + .08f, steel, false, Faces.Bottom);
                }
            var amber = SpotLight(new Vector3(19f, 4.05f, 21.6f), new Vector3(0, -.4f, -1), 60f, new Color(1f, .55f, .1f), 3f, 12f);
            if (Stage >= MapStage.Lighting) Animated(amber, LightMotion.Beacon, .6f);
            Span(18.85f, 4.05f, 21.6f, 19.15f, 4.2f, 21.85f, steel);
            for (float x = 25f; x < 34.5f; x += .55f)
            {
                Span(x, 0, 21.3f, x + .53f, 1.9f, 21.85f, metal, true, Faces.Front | Faces.Top | Faces.Left | Faces.Right);
                Span(x + .2f, 1.5f, 21.29f, x + .34f, 1.6f, 21.3f, screen, false, Faces.Front);
            }
            Span(26f, .42f, 19.6f, 34f, .48f, 20.1f, wood, true);
            foreach (float x in new[] { 26.3f, 33.7f }) Span(x - .04f, 0, 19.7f, x + .04f, .42f, 20f, steel);
        }

        private void Lab()
        {
            foreach (float z in new[] { -5.4f, 2.6f })
            {
                Span(18f, 0, z - .6f, 30f, .88f, z + .6f, steel, true, Faces.Top | Faces.Sides);
                Span(17.95f, .88f, z - .65f, 30.05f, .92f, z + .65f, metal, false, Faces.All);
            }
            Tank(32.5f, -9.5f, true, 500);
            Tank(32.5f, 7.2f, false, 501);
            if (!Detail) return;
            Span(16f, 1.5f, 9.5f, 30f, 2.4f, 9.85f, metal, false, Faces.Front | Faces.Bottom | Faces.Left | Faces.Right);
            Span(14.4f, 0, -11.85f, 16.2f, 2.3f, -10.9f, steel, true, Faces.Back | Faces.Top | Faces.Right);
            Span(14.4f, 1f, -10.92f, 16.1f, 1.9f, -10.9f, glowAmber, false, Faces.Back);
            for (int i = 0; i < 6; i++)
            {
                float x = 19f + i * 2f;
                Span(x - .12f, .92f, 2.4f, x + .12f, 1.25f, 2.6f, beige);
                Span(x - .2f, .92f, -5.6f, x + .2f, 1.05f, -5.2f, plastic);
            }
        }

        private void Tank(float x, float z, bool broken, int seed)
        {
            int segments = Detail ? 16 : 8;
            var at = new Vector3(x, 0, z);
            Lathe(at, Vector3.up, new[] { new Vector2(0, .95f), new Vector2(.5f, .95f), new Vector2(.501f, .02f) }, segments, steel);
            float level = broken ? .7f : 2f;
            Lathe(at + Vector3.up * .5f, Vector3.up, new[] { new Vector2(0, .7f), new Vector2(level, .7f), new Vector2(level + .001f, .02f) }, segments, fluid);
            SolidSpan(x - .8f, 0, z - .8f, x + .8f, broken ? 1.2f : 3f, z + .8f);
            if (!broken)
            {
                Lathe(at + Vector3.up * 2.5f, Vector3.up, new[] { new Vector2(0, .72f), new Vector2(.001f, .95f), new Vector2(.4f, .95f), new Vector2(.401f, .02f) },
                    segments, steel);
                PointLight(at + new Vector3(0, 1.5f, 0) + (new Vector3(25f, 0, z) - at).normalized * 1.2f, new Color(.35f, .9f, 1f), 1.1f, 5f);
                Glow(at + new Vector3(0, 1.5f, 0), 2.2f, new Color(.05f, .2f, .22f));
            }
            else PointLight(at + new Vector3(0, .9f, 0) + (new Vector3(25f, 0, z) - at).normalized * 1.1f, new Color(.35f, .9f, 1f), .5f, 3.5f);
            if (!Detail) return;
            for (int i = 0; i < 4; i++)
            {
                float angle = (i + .5f) * Mathf.PI * .5f;
                var dir = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                float top = broken ? .9f + Rand(seed, i, 21) * 1.6f : 2.5f;
                Rod(at + dir * .76f + Vector3.up * .5f, at + dir * .76f + Vector3.up * top, .05f, steel);
                if (broken)
                    Rod(at + dir * .74f + Vector3.up * 1.2f, at + dir * (.8f + Rand(seed, i, 22) * .15f) + Vector3.up * (1.5f + Rand(seed, i, 23) * .4f), .02f, screen);
            }
            if (broken)
            {
                var cap = at + new Vector3(1.4f, 0, -1.1f);
                Lathe(cap, new Vector3(.25f, 1f, .1f), new[] { new Vector2(0, .02f), new Vector2(.001f, .95f), new Vector2(.4f, .95f), new Vector2(.401f, .02f) },
                    segments, steel);
            }
            else Rod(at + Vector3.up * 2.9f, new Vector3(x, 5f, z), .14f, steel);
        }

        private void Control()
        {
            Span(33.6f, 0, -33.2f, 35.85f, .8f, -28.8f, steel, true, Faces.Top | Faces.Left | Faces.Front | Faces.Back);
            Span(22.2f, 0, -16.75f, 27.8f, 2.25f, -16.15f, steel, true, Faces.Front | Faces.Top | Faces.Left | Faces.Right);
            Span(21.6f, 0, -18.2f, 28.4f, .74f, -17.3f, steel, true, Faces.Top | Faces.Sides);
            if (!Detail) return;
            Span(21.55f, .74f, -18.25f, 28.45f, .78f, -17.25f, plastic);
            var tilt = Quaternion.Euler(0, 0, 18f);
            Box(new Vector3(34.3f, .9f, -31f), new Vector3(.9f, .06f, 4.4f), tilt, plastic);
            for (int i = 0; i < 7; i++)
            {
                float z = -32.8f + i * .6f;
                var finish = i % 5 == 0 ? glowRed : i % 3 == 0 ? glowAmber : glowGreen;
                Box(new Vector3(34.3f, .94f, z) + tilt * new Vector3(Rand(i, 1, 29) * .4f - .2f, 0, 0), new Vector3(.08f, .03f, .08f), tilt, finish);
            }
            Bars(controlWindow, 0, 650);
            PointLight(new Vector3(25f, 1.6f, -17.6f), new Color(.7f, .8f, 1f), .5f, 5f);
        }

        private void Cryo()
        {
            int seed = 520;
            foreach (float x in new[] { 20f, 30f })
                for (int i = 0; i < 5; i++)
                {
                    float z = -39.5f - i * 5f;
                    Tank(x, z, (x < 25f && i == 2) || (x > 25f && i == 4), ++seed);
                }
            if (!Detail) return;
            foreach (float x in new[] { 20f, 30f })
                Span(x - .12f, 4.7f, -61.85f, x + .12f, 4.95f, -36.15f, steel, false, Faces.Bottom | Faces.Left | Faces.Right);
        }

        private void Generator()
        {
            foreach (float x0 in new[] { 18f, 27f })
            {
                Span(x0, 0, -80f, x0 + 6f, .3f, -70f, hazard, true, Faces.Top | Faces.Sides);
                Span(x0 + .3f, .3f, -79.6f, x0 + 5.7f, 2.6f, -70.4f, steel, true, Faces.Top | Faces.Sides);
                if (!Detail) continue;
                Span(x0 + .8f, 2.6f, -78f, x0 + 2.2f, 3.4f, -72f, metal, true, Faces.Top | Faces.Sides);
                foreach (float z in new[] { -77f, -73f })
                    Rod(new Vector3(x0 + 4.5f, 2.6f, z), new Vector3(x0 + 4.5f, 6f, z), .3f, steel);
                Span(x0 + 5.7f, 1f, -76f, x0 + 5.75f, 1.8f, -74.5f, glowGreen, false, Faces.Right);
                Span(x0 + .25f, 1f, -76f, x0 + .3f, 1.8f, -74.5f, glowAmber, false, Faces.Left);
            }
            var beacon = SpotLight(new Vector3(25.5f, 5.6f, -62.6f), new Vector3(0, -.5f, -1), 55f, new Color(1f, .55f, .08f), 5f, 18f);
            if (Stage >= MapStage.Lighting) Animated(beacon, LightMotion.Beacon, .8f);
            else beacon.Intensity *= .3f;
            if (Detail) Span(25.35f, 5.6f, -62.45f, 25.65f, 5.85f, -62.15f, steel);
        }

        private void Splat(float x, float y, float z, Vector3 normal, float size) => Blood(new Vector3(x, y, z), normal, size, ++bloodSeed * 7 + 3);

        private void Trail(Vector3 from, Vector3 to, int count, float size)
        {
            for (int i = 0; i < count; i++)
            {
                var p = Vector3.Lerp(from, to, i / Mathf.Max(1f, count - 1f));
                float jitter = (Rand(bloodSeed, i, 88) - .5f) * .5f;
                Splat(p.x + jitter, p.y, p.z + jitter * .6f, Vector3.up, size * (.7f + Rand(bloodSeed, i, 89) * .6f));
            }
        }

        private void Gore()
        {
            var up = Vector3.up;
            Splat(55f, 0, 16f, up, 1.4f);
            Splat(40.15f, 1.3f, 11.4f, Vector3.right, .9f);
            Splat(40.07f, 1.25f, 18.6f, Vector3.right, .5f);
            Splat(42f, 0, 6f, up, 1.8f);
            Splat(39.93f, 1f, 6.75f, Vector3.left, .7f);
            Trail(new Vector3(38.9f, 0, 6.1f), new Vector3(37.4f, 0, 3.2f), 3, .45f);
            Splat(44f, 0, -6f, up, 2.2f);
            Splat(47f, 1.8f, -2.15f, Vector3.back, 1.6f);
            Splat(52f, 1.2f, -13.85f, Vector3.forward, 1.3f);
            Trail(new Vector3(39.6f, 0, -5.6f), new Vector3(36.4f, 0, -4.1f), 5, .55f);
            Trail(new Vector3(35.4f, 0, -4.2f), new Vector3(30.8f, 0, -1.2f), 4, .5f);
            Splat(39.85f, 1.4f, -19.6f, Vector3.left, .9f);
            Splat(38.5f, 0, -18.5f, up, 1.2f);
            Splat(40.8f, 0, -30f, up, 1f);
            Splat(39.93f, 1.3f, -29.1f, Vector3.left, .45f);
            Splat(39.93f, .9f, -28.9f, Vector3.left, .4f);
            Splat(36.62f, 1.2f, -37.6f, Vector3.right, .8f);
            Trail(new Vector3(38.5f, 0, -41.5f), new Vector3(38.2f, 0, -62f), 8, .55f);
            Splat(49f, .3f, -66f, up, 2.4f);
            Splat(53f, .3f, -70f, up, 2f);
            Splat(45f, 0, -60f, up, 1.8f);
            Splat(58f, 0, -76f, up, 2.2f);
            Splat(43f, 0, -80f, up, 1.5f);
            Splat(East - T, 2.2f, -64f, Vector3.left, 2.4f);
            Splat(East - T, 1.1f, -72f, Vector3.left, 1.6f);
            Splat(50f, 1.8f, -86f, Vector3.forward, 2f);
            Splat(40.15f, 2.5f, -61.8f, Vector3.right, 1.8f);
            Splat(40.15f, 1.2f, -73f, Vector3.right, 1.4f);
            Splat(47f, 2f, -50.15f, Vector3.back, 1.5f);
            Splat(51f, 7f, -68f, Vector3.down, 2f);
            Splat(51f, 0, -84f, up, 1.2f);
            Splat(37.6f, 1.6f, -67f, Vector3.right, 1.1f);
            Splat(38f, 0, 10f, up, .7f);
            Splat(37.5f, 0, -12f, up, .6f);
            Splat(38.8f, 0, -25f, up, .9f);
            Splat(38.5f, 0, -64.5f, up, 1.6f);
            Splat(37f, 0, -73f, up, 1f);
            Splat(36.15f, 1.3f, -65.5f, Vector3.right, .5f);
            Splat(51f, 0, -88f, up, 1.4f);
            Trail(new Vector3(48f, 0, -89f), new Vector3(40.5f, 0, -89.3f), 4, .5f);
            Splat(25f, 0, -8f, up, 1f);
            Splat(20f, 0, -25f, up, .8f);
            Splat(30.6f, 0, -57.2f, up, .9f);
        }

        private void Surveillance()
        {
            int staging = Cctv("CAM 01 STAGING", new Vector3(-8.9f, 5.1f, 9.3f), 160f, 18f, Top);
            int aisle = Cctv("CAM 02 DOCK", new Vector3(8.9f, 5.1f, -27.4f), 200f, 16f, Top);
            int freight = Cctv("CAM 03 FREIGHT", new Vector3(13.55f, 7.4f, -47f), 205f, 24f, 8f);
            int lobby = Cctv("CAM 04 LOBBY", new Vector3(13.55f, 4.1f, 21.3f), 230f, 24f, 4.5f);
            int cubes = Cctv("CAM 05 OFFICE", new Vector3(-14.95f, 2.8f, 3.3f), 210f, 20f, 3.2f);
            int westHall = Cctv("CAM 06 WEST HALL", new Vector3(-38f, 3.2f, 21.3f), 180f, 8f, 3.6f);
            int servers = Cctv("CAM 07 SERVERS", new Vector3(-40.7f, 2.8f, -30.7f), 235f, 18f, 3.2f);
            int eastHall = Cctv("CAM 08 EAST HALL", new Vector3(38f, 3.8f, -48f), 0f, 7f, 4.2f);
            int cell3 = Cctv("CAM 09 CELL 3", new Vector3(61.3f, 4.6f, -2.7f), 225f, 26f, 5f);
            int lab = Cctv("CAM 10 LAB", new Vector3(14.95f, 3.8f, 9.3f), 135f, 20f, 4.2f);
            int cryo = Cctv("CAM 11 CRYO", new Vector3(35.3f, 4.6f, -36.7f), 225f, 22f, 5f);
            int breach = Cctv("CAM 12 BREACH", new Vector3(61.3f, 6.5f, -50.7f), 220f, 26f, 7f);
            int tunnel = Cctv("CAM 13 TUNNEL", new Vector3(-61.3f, 3.8f, -89.2f), 90f, 6f, 4.2f);
            int security = Cctv("CAM 14 SECURITY", new Vector3(-14.95f, 2.85f, -39.3f), 310f, 14f, 3.2f);
            int generator = Cctv("CAM 15 GENERATOR", new Vector3(35.3f, 5.6f, -62.7f), 225f, 24f, 6f);
            int cell1 = Cctv("CAM 16 CELL 1", new Vector3(61.3f, 4.6f, 21.3f), 225f, 26f, 5f);
            int blast = Cctv("CAM 17 BLAST DOOR", new Vector3(39.4f, 3.8f, -82f), 350f, 12f, 4.2f);

            const float face = -26.75f;
            Span(-28.3f, 0, face, -21.7f, 2.62f, -26.15f, steel, true, Faces.Front | Faces.Top | Faces.Left | Faces.Right);
            Span(-30.2f, 0, -28.4f, -19.8f, .74f, -27.5f, steel, true, Faces.Top | Faces.Sides);
            Span(-30.25f, .74f, -28.45f, -19.75f, .79f, -27.45f, plastic);
            int[,] wallFeeds =
            {
                { cell1, cell3, breach, -1, aisle, -1, tunnel },
                { tunnel, security, lab, eastHall, blast, cryo, generator },
                { staging, aisle, freight, lobby, cubes, westHall, servers },
            };
            for (int row = 0; row < 3; row++)
                for (int col = 0; col < 7; col++)
                    CrtMonitor(-25f + (col - 3) * .78f, 1.14f + row * .57f, face - .04f, .27f, .2f, 0f, wallFeeds[row, col]);
            CrtMonitor(-29.2f, .79f + .06f + .24f, -28.25f, .32f, .24f, .5f, breach);
            CrtMonitor(-20.8f, .79f + .06f + .24f, -28.25f, .32f, .24f, .5f, staging);

            int[] controlFeeds = { eastHall, cell3, cell1, blast, cryo, breach, generator, -1 };
            for (int i = 0; i < 8; i++)
                CrtMonitor(25f + (i % 4 - 1.5f) * .78f, 1.3f + i / 4 * .57f, -16.75f - .04f, .27f, .2f, 0f, controlFeeds[i]);

            if (Detail)
            {
                var tilt = Quaternion.Euler(-18f, 0, 0);
                var panel = new Vector3(-25f, .86f, -27.85f);
                Box(panel, new Vector3(5.6f, .05f, .5f), tilt, plastic);
                for (int i = 0; i < 18; i++)
                {
                    var finish = i % 7 == 3 ? glowRed : i % 4 == 0 ? glowAmber : glowGreen;
                    Box(panel + tilt * new Vector3(-2.55f + i * .3f, .035f, (i % 2) * .16f - .08f), new Vector3(.06f, .025f, .06f), tilt, finish);
                }
                for (float z = -38.8f; z < -34.2f; z += .55f)
                    Span(-35.85f, 0, z, -35.3f, 1.9f, z + .53f, metal, true, Faces.Right | Faces.Top | Faces.Front | Faces.Back);
                Span(-15f, 0, -30f, -14.4f, 1.32f, -29.4f, steel, true, Faces.Left | Faces.Top | Faces.Front | Faces.Back);
                Span(-15f, 0, -38.2f, -14.6f, 1.05f, -37.8f, beige, true);
                Lathe(new Vector3(-14.8f, 1.05f, -38f), Vector3.up, new[] { new Vector2(0, .14f), new Vector2(.32f, .14f), new Vector2(.4f, .05f), new Vector2(.401f, .01f) },
                    10, glowBlue);
            }
            Troffer(-31f, -33f, 3.2f, new Color(.95f, 1f, .96f), 0);
            Troffer(-18.5f, -33f, 3.2f, new Color(.95f, 1f, .96f), 1);
            PointLight(new Vector3(-29.8f, 1.15f, -28f), new Color(1f, .78f, .5f), .55f, 4f);
            PointLight(new Vector3(-25f, 1.7f, -27.6f), new Color(.75f, .85f, .8f), .6f, 5.5f);
            Glow(new Vector3(-25f, 1.7f, -26.9f), 3.5f, new Color(.07f, .08f, .075f));
        }

        private int Cctv(string label, Vector3 lens, float yaw, float pitch, float ceilingY, float fov = 70f)
        {
            var rotation = Quaternion.Euler(pitch, yaw, 0);
            var forward = rotation * Vector3.forward;
            if (Detail)
            {
                Box(lens - forward * .17f, new Vector3(.14f, .13f, .32f), rotation, plastic);
                Box(lens - forward * .17f + rotation * Vector3.up * .08f, new Vector3(.18f, .02f, .34f), rotation, metal);
                var mount = lens - forward * .26f + rotation * Vector3.up * .065f;
                Rod(mount, new Vector3(mount.x, ceilingY, mount.z), .035f, steel);
                Glow(lens - forward * .02f + rotation * new Vector3(.05f, .045f, 0), .06f, new Color(.6f, .02f, .02f));
            }
            return SecurityCamera(label, lens, yaw, pitch, fov);
        }

        private void CrtMonitor(float x, float y, float z, float hw, float hh, float depth, int camera)
        {
            const float m = .06f, lip = .035f;
            if (Detail)
            {
                Span(x - hw - m, y - hh - m, z - lip, x - hw, y + hh + m, z, plastic);
                Span(x + hw, y - hh - m, z - lip, x + hw + m, y + hh + m, z, plastic);
                Span(x - hw, y + hh, z - lip, x + hw, y + hh + m, z, plastic);
                Span(x - hw, y - hh - m, z - lip, x + hw, y - hh, z, plastic);
                Glow(new Vector3(x + hw * .85f, y - hh - m * .5f, z - lip - .005f), .05f, new Color(.05f, .4f, .08f));
            }
            if (depth > 0)
            {
                Span(x - hw - m, y - hh - m, z, x + hw + m, y + hh + m, z + depth * .45f, plastic, true, Faces.Top | Faces.Bottom | Faces.Left | Faces.Right);
                Span(x - hw * .72f, y - hh * .75f, z + depth * .45f, x + hw * .72f, y + hh * .8f, z + depth, plastic, true, Faces.All & ~Faces.Front);
            }
            Monitor(new Vector3(x, y, z), new Vector3(hw, 0, 0), new Vector3(0, hh, 0), camera);
        }

        private void Dressing()
        {
            Prop("TungstenCube", new Vector3(-8.7f, 0, -44.9f), 8f, .7f);
            Prop("OilDrum_P", new Vector3(8.6f, 0, -45f), 0f, .9f);
            Prop("Barrel_P", new Vector3(8.7f, 0, -43.9f), 30f, .9f);
            Prop("Wheel_P", new Vector3(.4f, 0, -27.8f), 12f, .7f);
            Prop("Chair_Office", new Vector3(-8.6f, 0, 8.9f), 140f, 1f);
            Prop("OilDrum_P", new Vector3(8.7f, 0, 9.1f), 0f, .9f);
            Prop("Chair_Plastic", new Vector3(.4f, 0, 14.1f), 170f, 1f);
            foreach (var (x, z, yaw) in new[] { (-12.9f, -50f, 0f), (-12.6f, -51.1f, 40f), (12.8f, -71f, 0f), (13f, -72.2f, 0f), (-2f, -84.5f, 15f), (6.5f, -60f, 70f) })
                Prop("OilDrum_P", new Vector3(x, 0, z), yaw, .9f);
            Prop("Barrel_P", new Vector3(-9.6f, 0, -66f), 20f, .9f);
            Prop("Barrel_P", new Vector3(10.4f, 0, -50.5f), 75f, .9f);
            Prop("Wheel_P", new Vector3(-3.6f, 0, -58f), 50f, .7f);
            Prop("Wheel_P", new Vector3(3f, 0, -78f), 10f, .7f);
            Prop("TungstenCube", new Vector3(-7.5f, .9f, -51.5f), 12f, .6f);
            Prop("TungstenCube", new Vector3(7.8f, .9f, -57f), 40f, .6f);
            Prop("LightTube_P", new Vector3(-20f, 0, -88.4f), 85f, 1.2f);
            Prop("Barrel_P", new Vector3(-44f, 0, -91.2f), 0f, .9f);
            Prop("Barrel_P", new Vector3(30f, 0, -91.3f), 0f, .9f);

            Prop("Chair_Office", new Vector3(-21f, 0, 11.3f), 180f, 1f);
            foreach (float x in new[] { -32.5f, -30.8f, -29.1f })
                Prop("Chair_Plastic", new Vector3(x, 0, 19.6f), 180f + (x + 30f) * 9f, 1f);
            int seed = 200;
            foreach (float cx in new[] { -29.5f, -20.8f })
                foreach (float cz in new[] { -1f, -10.5f, -20f })
                {
                    seed++;
                    foreach (int qx in new[] { -1, 1 })
                        foreach (int qz in new[] { -1, 1 })
                            if (Rand(seed, qx * 2 + qz, 82) > .3f)
                                Prop("Chair_Office", new Vector3(cx + qx * 1.32f, 0, cz + qz * 1.3f), (qz > 0 ? 180f : 0f) + (Rand(seed, qx * 2 + qz, 83) - .5f) * 70f, 1f);
                }
            foreach (float x in new[] { -28.5f, -26f, -23.5f, -21f })
            {
                Prop("Chair_Office", new Vector3(x, 0, -54.75f), (x + 25f) * 4f, 1f);
                Prop("Chair_Office", new Vector3(x + .3f, 0, -51.25f), 180f + (x + 25f) * 5f, 1f);
            }
            foreach (float x in new[] { -29f, -22f })
                foreach (float z in new[] { -71f, -79f })
                {
                    Prop("Chair_Plastic", new Vector3(x - 1f, 0, z + .2f), 90f + x * 7f, 1f);
                    Prop("Chair_Plastic", new Vector3(x + 1f, 0, z - .2f), 270f + z * 5f, 1f);
                }
            Prop("Chair_Office", new Vector3(-26.4f, 0, -29.2f), 10f, 1f);
            Prop("Chair_Office", new Vector3(-23.4f, 0, -29.4f), -25f, 1f);
            foreach (var room in rooms.Where(r => r.Name == "office"))
                Prop("Chair_Office", new Vector3((room.X0 + room.X1) * .5f + .1f, 0, room.Z0 + 3.4f), 180f + room.Z0 * 3f, 1f);
            Prop("Chair_Office", new Vector3(-50f, 0, -59f), 30f, 1f);

            Prop("Doll_P", new Vector3(59f, .55f, 16.2f), 250f, .45f, true, true);
            Prop("Chair_Office", new Vector3(24f, 0, -19f), 160f, 1f);
            Prop("Chair_Office", new Vector3(26.4f, 0, -18.9f), 200f, 1f);
            Prop("Chair_Office", new Vector3(32.6f, 0, -29f), 95f, 1f);
            Prop("LightTube_P", new Vector3(22f, .92f, 2.6f), 5f, 1.2f, true, true);
            Prop("OilDrum_P", new Vector3(15.4f, 0, -64f), 0f, .9f);
            Prop("OilDrum_P", new Vector3(16.5f, 0, -64.3f), 0f, .9f);
            Prop("OilDrum_P", new Vector3(34.8f, 0, -84.8f), 0f, .9f);
            Prop("Wheel_P", new Vector3(44.5f, 0, -57f), 30f, .7f);
            Prop("OilDrum_P", new Vector3(58.5f, 0, -82f), 0f, .9f);
            Prop("Barrel_P", new Vector3(43f, 0, -84.5f), 60f, .9f);
        }
    }

    internal sealed class MonsterMapMeatCaves : MonsterMap
    {
        private const float MinX = -34f, MaxX = 34f, MinZ = -30f, MaxZ = 30f;
        private const float Cove = .55f, Band = -.6f, Union = .9f, Blend = 2.6f;

        private sealed class Feature
        {
            internal Vector2[] Path;
            internal Vector2 Radius;
            internal float Width, Floor, Height, Wall;
            internal bool Chamber => Path.Length == 1;
        }

        private static readonly Feature[] Features =
        {
            Room(-24, 18, 7, 6, .35f, 4.8f),
            Room(0, 0, 11, 8, 0f, 7.6f, 3.4f),
            Room(24, -16, 7, 7, -.9f, 6.6f),
            Room(22, 16, 8, 4.5f, .3f, 4.5f),
            Room(-22, -16, 6, 5, .15f, 4.2f),
            Tunnel(2.2f, .2f, 4.4f, -24, 18, -14, 12, -6, 6),
            Tunnel(2.4f, -.4f, 4.6f, 6, -5, 14, -10, 24, -16),
            Tunnel(2f, .2f, 4.2f, 8, 5, 15, 12, 22, 16),
            Tunnel(1.9f, -.2f, 4.1f, 28, 10, 31, 0, 28, -10),
            Tunnel(2f, .25f, 4.2f, -27, 12, -29, 0, -24, -12),
            Tunnel(2.2f, .1f, 4.4f, -18, -14, -10, -9, -5, -4),
            Tunnel(1.8f, -.3f, 4.0f, -18, -20, -4, -24, 10, -24, 20, -20),
            Tunnel(1.6f, .4f, 3.9f, -24, 18, -18, 26),
        };

        private static Feature Room(float x, float z, float rx, float rz, float floor, float height, float wall = 3f) =>
            new() { Path = new[] { new Vector2(x, z) }, Radius = new Vector2(rx, rz), Floor = floor, Height = height, Wall = wall };

        private static Feature Tunnel(float width, float floor, float height, params float[] points)
        {
            var path = new Vector2[points.Length / 2];
            for (int i = 0; i < path.Length; i++) path[i] = new Vector2(points[i * 2], points[i * 2 + 1]);
            return new Feature { Path = path, Width = width, Floor = floor, Height = height, Wall = width * .95f };
        }

        private struct Sample
        {
            internal float Depth, Base, Height, Floor, Roof;
        }

        private MapFinish ground, roof, calcite, column, drip, pustule, bulb, cable;
        private float step;
        private int nx, nz;
        private Sample[] field;
        private Vector3[] floorPoints, roofPoints, floorNormals, roofNormals;
        private bool[] inside;

        internal override string Title => "Meat Caves";
        internal override Vector3 MonsterSpawn => At(24f, -16f, .15f);
        internal override Vector3 SurvivorSpawn(int index) =>
            At(-24.6f + (index % 6 - 2.5f) * 1.3f, 17.4f + index / 6 * 1.4f, 1.6f);

        private static Vector3 At(float x, float z, float lift) => new(x, Evaluate(x, z).Floor + lift, z);

        private static float Noise(float x, float z, float scale, int seed) =>
            MonsterMapTextures.Perlin(x / scale + 512.37f, z / scale + 512.71f, 4096, 4096, seed);

        private static Sample Evaluate(float x, float z)
        {
            var p = new Vector2(x, z);
            float union = 0, weightSum = 0, floor = 0, height = 0, walls = 0, ribs = 0, ribWeight = 0;
            for (int i = 0; i < Features.Length; i++)
            {
                var feature = Features[i];
                float depth, rib;
                if (feature.Chamber)
                {
                    var q = p - feature.Path[0];
                    var n = new Vector2(q.x / feature.Radius.x, q.y / feature.Radius.y);
                    depth = (1f - n.magnitude) * Mathf.Sqrt(feature.Radius.x * feature.Radius.y);
                    float around = (Mathf.Atan2(q.y, q.x) + Mathf.PI) / (Mathf.PI * 2f);
                    float circumference = Mathf.PI * (feature.Radius.x + feature.Radius.y);
                    int n1 = Mathf.Max(3, Mathf.RoundToInt(circumference / 1.15f)), n2 = Mathf.Max(5, Mathf.RoundToInt(circumference / .45f));
                    rib = MonsterMapTextures.Perlin(around * n1, depth * .3f + 64f, n1, 4096, 40 + i) +
                        .5f * MonsterMapTextures.Perlin(around * n2, depth * .45f + 64f, n2, 4096, 60 + i);
                }
                else
                {
                    float best = float.MaxValue, run = 0, at = 0, side = 0;
                    for (int s = 0; s + 1 < feature.Path.Length; s++)
                    {
                        Vector2 a = feature.Path[s], b = feature.Path[s + 1], ab = b - a;
                        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                        float distance = (p - (a + ab * t)).magnitude;
                        if (distance < best) { best = distance; at = run + t * ab.magnitude; side = ab.x * (p.y - a.y) - ab.y * (p.x - a.x) >= 0 ? 1 : -1; }
                        run += ab.magnitude;
                    }
                    depth = feature.Width - best;
                    rib = Noise(at, depth * .35f + side * 37f, 1.15f, 40 + i) + .5f * Noise(at, depth * .5f + side * 37f, .45f, 60 + i);
                }
                float e = Mathf.Exp(Mathf.Clamp(depth / Union, -60f, 60f));
                union += e;
                float w = Mathf.Exp(Mathf.Clamp(depth / Blend, -60f, 60f));
                weightSum += w;
                floor += feature.Floor * w;
                height += feature.Height * w;
                walls += feature.Wall * w;
                ribs += rib * e;
                ribWeight += e;
            }
            var sample = new Sample();
            float d = Union * Mathf.Log(Mathf.Max(union, 1e-30f));
            d += .55f * Noise(x, z, 7f, 3) + .25f * Noise(x, z, 3f, 4);
            float width = walls / weightSum;
            float wall = 1f - Mathf.Clamp01(d / width);
            d += .32f * (ribs / Mathf.Max(ribWeight, 1e-30f)) * (.35f + wall * .65f);
            sample.Depth = d;
            sample.Base = floor / weightSum + .28f * Noise(x, z, 5.5f, 7) + .07f * Noise(x, z, 1.6f, 8);
            sample.Height = height / weightSum;
            float tw = Mathf.Clamp01(d / width);
            float sw = Mathf.Pow(Mathf.Sin(tw * Mathf.PI * .5f), .9f);
            float sf = Mathf.Pow(Mathf.Sin(Mathf.Clamp01(d / 1.1f) * Mathf.PI * .5f), .7f);
            float dome = Mathf.Clamp01(d / (width * 3f));
            float cove = Cove * (1f + .75f * Noise(x, z, 3.2f, 13));
            sample.Floor = sample.Base + cove * (1f - sf);
            float lumps = .45f * Noise(x, z, 2.4f, 11) + .2f * Noise(x, z, .9f, 12);
            sample.Roof = sample.Base + cove + (sample.Height - cove) * sw * (.86f + .14f * dome) + lumps * sw;
            return sample;
        }

        private Sample Field(float x, float z) => Evaluate(x, z);

        private int Index(int i, int j) => i + j * nx;

        private void BuildField()
        {
            step = Stage == MapStage.Draft ? .4f : .2f;
            nx = Mathf.RoundToInt((MaxX - MinX) / step) + 1;
            nz = Mathf.RoundToInt((MaxZ - MinZ) / step) + 1;
            field = new Sample[nx * nz];
            floorPoints = new Vector3[nx * nz];
            roofPoints = new Vector3[nx * nz];
            inside = new bool[nx * nz];
            System.Threading.Tasks.Parallel.For(0, nz, j =>
            {
                for (int i = 0; i < nx; i++)
                {
                    float x = MinX + i * step, z = MinZ + j * step;
                    var sample = Evaluate(x, z);
                    int k = i + j * nx;
                    field[k] = sample;
                    inside[k] = sample.Depth > Band;
                    floorPoints[k] = new Vector3(x, sample.Floor, z);
                    roofPoints[k] = new Vector3(x, sample.Roof, z);
                }
            });
            floorNormals = Normals(floorPoints, false);
            roofNormals = Normals(roofPoints, true);
        }

        private Vector3[] Normals(Vector3[] points, bool down)
        {
            var normals = new Vector3[points.Length];
            for (int j = 0; j < nz; j++)
                for (int i = 0; i < nx; i++)
                {
                    int k = Index(i, j);
                    if (!inside[k]) continue;
                    int l = inside[Index(Mathf.Max(i - 1, 0), j)] ? Index(Mathf.Max(i - 1, 0), j) : k;
                    int r = inside[Index(Mathf.Min(i + 1, nx - 1), j)] ? Index(Mathf.Min(i + 1, nx - 1), j) : k;
                    int b = inside[Index(i, Mathf.Max(j - 1, 0))] ? Index(i, Mathf.Max(j - 1, 0)) : k;
                    int f = inside[Index(i, Mathf.Min(j + 1, nz - 1))] ? Index(i, Mathf.Min(j + 1, nz - 1)) : k;
                    var n = Vector3.Cross(points[f] - points[b], points[r] - points[l]).normalized;
                    normals[k] = down ? -n : n;
                    if (field[k].Depth < .02f)
                    {
                        float gx = Depth(i + 1, j) - Depth(i - 1, j), gz = Depth(i, j + 1) - Depth(i, j - 1);
                        var inward = new Vector3(gx, 0, gz);
                        if (inward.sqrMagnitude > 1e-8f) normals[k] = inward.normalized;
                    }
                }
            return normals;
        }

        private float Depth(int i, int j) => field[Index(Mathf.Clamp(i, 0, nx - 1), Mathf.Clamp(j, 0, nz - 1))].Depth;

        protected override void Layout()
        {
            Ceiling = 9f;
            LuxelSize = .2f;
            Exposure = 1.55f;
            AmbientFloor = .01f;
            IndirectRays = 48;
            Area = new Bounds(new Vector3(0, 3.5f, 0), new Vector3(MaxX - MinX + 2, 13, MaxZ - MinZ + 2));
            FogColor = new Color(.11f, .045f, .035f);
            FogStart = 6;
            FogEnd = 42;
            FogMax = .55f;
            PlanHide = new[] { "Cave roof", "Calcite", "Flesh drip", "Cave bulb", "Bulb cable" };

            ground = Finish("Cave floor", "flesh_floor", 3.6f, new Color(.42f, .2f, .14f), 21);
            ground.Reflect = .38f; ground.Fresnel = .3f; ground.Contrast = .7f; ground.Blur = 1f;
            roof = Finish("Cave roof", "flesh_wall", 3.2f, new Color(.55f, .25f, .18f), 22);
            roof.Reflect = .4f; roof.Fresnel = .35f; roof.Contrast = .65f; roof.Blur = .9f;
            calcite = Finish("Calcite", "calcite", 1.2f, new Color(.85f, .78f, .68f), 23);
            calcite.Reflect = .3f; calcite.Fresnel = .3f; calcite.Blur = 1.1f; calcite.Size = 256;
            column = Finish("Flowstone column", "calcite", 1.6f, new Color(.78f, .66f, .55f), 24);
            column.Reflect = .28f; column.Fresnel = .3f; column.Blur = 1.1f; column.Size = 256;
            column.Tint = new Color(.9f, .78f, .68f);
            drip = Finish("Flesh drip", "flesh_wall", 1f, new Color(.4f, .12f, .1f), 25);
            drip.Reflect = .3f; drip.Size = 256; drip.Tint = new Color(.7f, .45f, .42f);
            pustule = Finish("Pustule", "pustule", .5f, new Color(1f, .7f, .3f), 26);
            pustule.Emissive = true; pustule.Shadow = false; pustule.Size = 128; pustule.NoFog = true;
            pustule.Reflect = .2f;
            bulb = Finish("Cave bulb", "bulb", .25f, new Color(1f, .85f, .6f), 27);
            bulb.Emissive = true; bulb.Shadow = false; bulb.Size = 64; bulb.NoFog = true;
            cable = Finish("Bulb cable", "steel_dark", .5f, new Color(.1f, .1f, .1f), 28);
            cable.Size = 64; cable.Shadow = false;

            BuildField();
            Shell();
            Columns();
            if (Stage >= MapStage.Model)
            {
                Stalactites();
                Drips();
                Pustules();
                Bulbs();
            }
            Probes();
            if (Stage >= MapStage.Props) Dressing();
        }

        private void Shell()
        {
            const int tile = 28;
            for (int j0 = 0; j0 < nz - 1; j0 += tile)
                for (int i0 = 0; i0 < nx - 1; i0 += tile)
                {
                    int cols = Mathf.Min(tile, nx - 1 - i0) + 1, rows = Mathf.Min(tile, nz - 1 - j0) + 1;
                    Patch(i0, j0, cols, rows, floorPoints, floorNormals, ground, false);
                    Patch(i0, j0, cols, rows, roofPoints, roofNormals, roof, true);
                }
            SolidMesh(CollisionMesh(floorPoints, false));
            SolidMesh(CollisionMesh(roofPoints, true));
        }

        private void Patch(int i0, int j0, int cols, int rows, Vector3[] source, Vector3[] normals, MapFinish finish, bool flip)
        {
            int count = cols * rows;
            var points = new Vector3[count];
            var n = new Vector3[count];
            var uv = new Vector2[count];
            var valid = new bool[count];
            bool any = false;
            for (int j = 0; j < rows; j++)
                for (int i = 0; i < cols; i++)
                {
                    int k = Index(i0 + i, j0 + j), c = i + j * cols;
                    points[c] = source[k];
                    n[c] = normals[k];
                    valid[c] = inside[k];
                    any |= valid[c];
                    var p = source[k];
                    uv[c] = new Vector2(p.x / finish.Tile, p.z / finish.V);
                }
            if (any) Grid(cols, rows, points, uv, valid, finish, flip, n);
        }

        private Mesh CollisionMesh(Vector3[] points, bool flip)
        {
            var vertices = new List<Vector3>();
            var remap = new int[points.Length];
            for (int k = 0; k < points.Length; k++)
            {
                remap[k] = inside[k] ? vertices.Count : -1;
                if (inside[k]) vertices.Add(points[k]);
            }
            var triangles = new List<int>();
            for (int j = 0; j < nz - 1; j++)
                for (int i = 0; i < nx - 1; i++)
                {
                    int a = remap[Index(i, j)], b = remap[Index(i + 1, j)], c = remap[Index(i, j + 1)], d = remap[Index(i + 1, j + 1)];
                    if (a < 0 || b < 0 || c < 0 || d < 0) continue;
                    if (flip) triangles.AddRange(new[] { a, b, d, a, d, c });
                    else triangles.AddRange(new[] { a, d, b, a, c, d });
                }
            var mesh = new Mesh { name = flip ? "Cave roof collision" : "Cave floor collision", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private void Columns()
        {
            foreach (var (x, z, r) in new[] { (-4.5f, 2.2f, 1f), (4.2f, -2.4f, 1.15f), (.6f, 4.6f, .85f) })
            {
                var s = Field(x, z);
                float bottom = s.Floor - .3f, top = s.Roof + .4f, h = top - bottom;
                var profile = new List<Vector2>();
                for (int k = 0; k <= 16; k++)
                {
                    float t = k / 16f;
                    float flare = Mathf.Pow(1f - t, 4f) * .9f + Mathf.Pow(t, 4f) * 1.1f;
                    profile.Add(new Vector2(t * h, r * (.6f + flare + .1f * Mathf.Sin(t * 23f + x) + .06f * Mathf.Sin(t * 51f))));
                }
                Lathe(new Vector3(x, bottom, z), Vector3.up, profile, Stage == MapStage.Draft ? 8 : 18, column, .22f, 70 + (int)(x * 3));
                Solid(new Vector3(x, (bottom + top) * .5f, z), new Vector3(r * 1.1f, h, r * 1.1f), Quaternion.Euler(0, 45f, 0));
            }
        }

        private void Stalactites()
        {
            var random = new System.Random(911);
            int placed = 0;
            for (int attempt = 0; attempt < 6000 && placed < 190; attempt++)
            {
                float x = MinX + (float)random.NextDouble() * (MaxX - MinX);
                float z = MinZ + (float)random.NextDouble() * (MaxZ - MinZ);
                var s = Field(x, z);
                float room = s.Roof - s.Floor;
                if (s.Depth < 1.5f || room < 3.3f) continue;
                float reach = room - 2.6f;
                if (reach < .3f) continue;
                bool straws = random.NextDouble() < .35;
                int cluster = straws ? 4 + random.Next(4) : 1 + random.Next(3);
                for (int c = 0; c < cluster && placed < 190; c++)
                {
                    float ox = x + (float)(random.NextDouble() - .5) * (straws ? .7f : 1.1f);
                    float oz = z + (float)(random.NextDouble() - .5) * (straws ? .7f : 1.1f);
                    var o = Field(ox, oz);
                    float limit = o.Roof - o.Floor - 2.6f;
                    if (limit < .25f) continue;
                    float length = Mathf.Min(limit, straws ? .25f + (float)random.NextDouble() * .5f : .5f + (float)random.NextDouble() * 1.5f);
                    float radius = straws ? .025f + (float)random.NextDouble() * .02f : length * (.13f + (float)random.NextDouble() * .08f);
                    var profile = new List<Vector2>();
                    int rings = straws ? 3 : 6;
                    for (int k = 0; k <= rings; k++)
                    {
                        float t = k / (float)rings;
                        float r = straws ? radius * (1.4f - .5f * t) : radius * (1.35f * Mathf.Pow(1f - t, 1.4f) + .04f) * (k == 0 ? 1.35f : 1f);
                        profile.Add(new Vector2(-.25f + t * (length + .25f), Mathf.Max(.006f, r)));
                    }
                    Lathe(new Vector3(ox, o.Roof, oz), Vector3.down, profile, straws ? 5 : 8, calcite, straws ? 0 : .18f, placed);
                    placed++;
                }
            }
        }

        private void Drips()
        {
            var random = new System.Random(57);
            int placed = 0;
            for (int attempt = 0; attempt < 4000 && placed < 40; attempt++)
            {
                float x = MinX + (float)random.NextDouble() * (MaxX - MinX);
                float z = MinZ + (float)random.NextDouble() * (MaxZ - MinZ);
                var s = Field(x, z);
                if (s.Depth < 1.6f || s.Depth > 3.4f) continue;
                float limit = s.Roof - s.Floor - 2.5f;
                if (limit < .6f) continue;
                float length = Mathf.Min(limit, .7f + (float)random.NextDouble() * 1.6f), radius = .05f + (float)random.NextDouble() * .05f;
                var profile = new List<Vector2>();
                for (int k = 0; k <= 7; k++)
                {
                    float t = k / 7f;
                    float bulge = 1f + .45f * Mathf.Sin(t * Mathf.PI * (2.5f + placed % 3));
                    profile.Add(new Vector2(-.2f + t * (length + .2f), Mathf.Max(.008f, radius * bulge * (1.2f - t * .75f) * (k == 7 ? .25f : 1f))));
                }
                Lathe(new Vector3(x, s.Roof, z), Vector3.down, profile, 6, drip, .2f, 300 + placed);
                placed++;
            }
        }

        private void Pustules()
        {
            var random = new System.Random(4242);
            var clusters = new List<Vector3>();
            for (int attempt = 0; attempt < 20000 && clusters.Count < 26; attempt++)
            {
                int i = random.Next(1, nx - 1), j = random.Next(1, nz - 1), k = Index(i, j);
                if (!inside[k]) continue;
                var s = field[k];
                if (s.Depth < .1f || s.Depth > .55f) continue;
                var n = roofNormals[k];
                if (Mathf.Abs(n.y) > .55f) continue;
                var at = roofPoints[k];
                if (at.y - s.Floor < .5f || at.y - s.Floor > 2.4f) continue;
                bool crowded = false;
                foreach (var c in clusters) if ((c - at).sqrMagnitude < 36f) { crowded = true; break; }
                if (crowded) continue;
                clusters.Add(at);
                int count = 3 + random.Next(5);
                for (int c = 0, tries = 0; c < count && tries < 60; tries++)
                {
                    int ci = Mathf.Clamp(i + random.Next(-3, 4), 0, nx - 1), cj = Mathf.Clamp(j + random.Next(-3, 4), 0, nz - 1), ck = Index(ci, cj);
                    if (!inside[ck] || field[ck].Depth < .05f || Mathf.Abs(roofNormals[ck].y) > .7f) continue;
                    c++;
                    var cn = roofNormals[ck];
                    float r = .07f + (float)random.NextDouble() * .15f;
                    var origin = roofPoints[ck] - cn * (r * .35f);
                    var profile = new List<Vector2>();
                    for (int q = 0; q <= 5; q++)
                    {
                        float a = q / 5f * Mathf.PI * .5f;
                        profile.Add(new Vector2(Mathf.Sin(a) * r * 1.1f, Mathf.Max(.006f, Mathf.Cos(a) * r)));
                    }
                    Lathe(origin, cn, profile, 8, pustule, .08f, 500 + clusters.Count * 10 + c, .5f);
                }
                var glow = at + n * .45f;
                PointLight(glow, new Color(1f, .55f, .18f), .9f, 4.5f);
                if (Stage >= MapStage.Lighting)
                    Animated(PointLight(glow, new Color(1f, .5f, .15f), .55f, 4f), LightMotion.Pulse, .45f + (float)random.NextDouble() * .4f, (float)random.NextDouble());
                Glow(at + n * .12f, .9f, new Color(.5f, .26f, .07f));
            }
        }

        private static readonly Vector2[] ChamberBulbs =
        {
            new(-24, 18), new(-21, 20.5f), new(-26.5f, 15), new(-3, -1), new(5, 2), new(0, -5), new(-6, 3.5f),
            new(19, 16), new(25.5f, 15.5f), new(-22, -16), new(-19.5f, -18)
        };

        private static List<Vector2> BulbSpots()
        {
            var spots = new List<Vector2>(ChamberBulbs);
            foreach (var feature in Features)
            {
                if (feature.Chamber) continue;
                float carry = 3.5f;
                for (int s = 0; s + 1 < feature.Path.Length; s++)
                {
                    Vector2 a = feature.Path[s], b = feature.Path[s + 1];
                    float length = (b - a).magnitude;
                    float t = carry;
                    for (; t < length; t += 7f)
                    {
                        var p = Vector2.Lerp(a, b, t / length);
                        bool near = false;
                        foreach (var q in spots) if ((q - p).sqrMagnitude < 16f) { near = true; break; }
                        if (!near) spots.Add(p);
                    }
                    carry = t - length;
                }
            }
            return spots;
        }

        private void Bulbs()
        {
            var spots = BulbSpots();
            for (int b = 0; b < spots.Count; b++)
            {
                var spot = spots[b];
                var s = Field(spot.x, spot.y);
                if (s.Roof - s.Floor < 3f) { Log.Warn($"Meat Caves bulb {b} has no headroom"); continue; }
                float y = Mathf.Min(s.Floor + 3.05f, s.Roof - .45f);
                var at = new Vector3(spot.x, y, spot.y);
                var profile = new List<Vector2>();
                for (int q = 0; q <= 6; q++)
                {
                    float a = q / 6f * Mathf.PI;
                    profile.Add(new Vector2(-Mathf.Cos(a) * .1f, Mathf.Max(.004f, Mathf.Sin(a) * .075f)));
                }
                Lathe(at, Vector3.up, profile, 8, bulb, 0, 0, .3f);
                float top = s.Roof + .15f;
                Lathe(at + Vector3.up * .08f, Vector3.up, new[] { new Vector2(0, .012f), new Vector2(top - y - .08f, .012f) }, 4, cable);
                Lathe(at + Vector3.up * .06f, Vector3.up, new[] { new Vector2(0, .045f), new Vector2(.07f, .03f) }, 6, cable);
                bool flicker = b == 6 || b == 17 || b == 26;
                var color = new Color(1f, .76f, .52f);
                if (flicker && Stage >= MapStage.Lighting)
                    Animated(PointLight(at - Vector3.up * .12f, color, 4f, 10f), LightMotion.Flicker, 1f, b * .37f);
                else
                    PointLight(at - Vector3.up * .12f, color, 4f, 10f);
                Glow(at, .55f, new Color(.55f, .36f, .18f));
            }
            var pit = Field(24, -16);
            PointLight(new Vector3(24, pit.Floor + .6f, -16), new Color(.95f, .14f, .07f), 6.5f, 12f);
            PointLight(new Vector3(24, pit.Roof - 1.2f, -16), new Color(.8f, .2f, .1f), 1.6f, 9f);
            if (Stage >= MapStage.Lighting)
                Animated(PointLight(new Vector3(24, pit.Floor + .8f, -16), new Color(1f, .1f, .05f), 3.5f, 11f), LightMotion.Pulse, .7f);
        }

        private void Probes()
        {
            for (float x = MinX + 2f; x <= MaxX - 2f; x += 5.5f)
                for (float z = MinZ + 2f; z <= MaxZ - 2f; z += 5.5f)
                {
                    var best = new Vector2(float.NaN, 0);
                    float deepest = 1.2f;
                    for (float ox = -1.5f; ox <= 1.5f; ox += 1.5f)
                        for (float oz = -1.5f; oz <= 1.5f; oz += 1.5f)
                        {
                            var s = Field(x + ox, z + oz);
                            if (s.Depth > deepest && s.Roof - s.Floor > 2.6f) { deepest = s.Depth; best = new Vector2(x + ox, z + oz); }
                        }
                    if (!float.IsNaN(best.x)) Probe(At(best.x, best.y, 1.6f));
                }
        }

        private void Dressing()
        {
            Prop("OilDrum_P", At(-29.2f, 20.6f, 0), 10f, .9f);
            Prop("Barrel_P", At(-28.4f, 21.8f, 0), 40f, .85f);
            Prop("Chair_Wood", At(-21.2f, 22.1f, 0), 200f, .95f);
            Prop("Torch_P", At(-21.9f, 21.2f, 0), 70f, .35f, false);
            Prop("LightTube_P", At(-27.6f, 14.2f, 0), 20f, 1.1f, false);
            Prop("Doll_P", At(-23.2f, -17.6f, 0), 150f, .45f, false);
            Prop("Wheel_P", At(25.8f, 18.3f, 0), 30f, .75f);
            Prop("Camera_P", At(18.4f, 14.6f, 0), -60f, .4f, false);
            Prop("OilDrum_P", At(-1.8f, -6.2f, 0), 0f, .9f);
            Prop("Barrel_P", At(29.6f, -2f, 0), 80f, .85f);
        }
    }

    internal sealed class MonsterMapBackrooms : MonsterMap
    {
        private const float Half = 26f, Cell = 4f, Height = 2.9f, Thick = .2f;
        private const int Cells = 13;

        private MapFinish carpet, paper, tile, troffer, dead, trim;
        private readonly List<(Vector3 Center, Vector3 Size)> walls = new();

        private readonly int[,] vertical = new int[Cells + 1, Cells];
        private readonly int[,] horizontal = new int[Cells, Cells + 1];
        private readonly float[,] verticalGap = new float[Cells + 1, Cells];
        private readonly float[,] horizontalGap = new float[Cells, Cells + 1];

        private static readonly RectInt[] Halls =
        {
            new(0, 0, 3, 3),
            new(10, 10, 3, 3),
            new(5, 5, 3, 4),
            new(9, 1, 3, 2),
            new(1, 9, 2, 3),
        };

        internal override string Title => "Backrooms";
        internal override Vector3 MonsterSpawn => new(20f, .15f, 20f);
        internal override Vector3 SurvivorSpawn(int index) => new(-21.5f + index % 6 * 1.3f, 1.6f, -21f + index / 6 * 1.4f);

        private static bool InHall(int c, int r)
        {
            foreach (var hall in Halls) if (hall.Contains(new Vector2Int(c, r))) return true;
            return false;
        }

        private void Plan()
        {
            var random = new System.Random(1999);
            int Pick()
            {
                double roll = random.NextDouble();
                return roll < .5 ? 0 : roll < .76 ? 1 : 2;
            }
            float Gap() => .5f + (float)random.NextDouble() * (Cell - 1.4f - 1f);
            for (int c = 0; c <= Cells; c++)
                for (int r = 0; r < Cells; r++)
                {
                    bool outer = c == 0 || c == Cells;
                    bool inside = !outer && InHall(c - 1, r) && InHall(c, r);
                    vertical[c, r] = outer ? 1 : inside ? 0 : Pick();
                    verticalGap[c, r] = Gap();
                }
            for (int c = 0; c < Cells; c++)
                for (int r = 0; r <= Cells; r++)
                {
                    bool outer = r == 0 || r == Cells;
                    bool inside = !outer && InHall(c, r - 1) && InHall(c, r);
                    horizontal[c, r] = outer ? 1 : inside ? 0 : Pick();
                    horizontalGap[c, r] = Gap();
                }

            var parent = new int[Cells * Cells];
            for (int i = 0; i < parent.Length; i++) parent[i] = i;
            int Find(int i) { while (parent[i] != i) i = parent[i] = parent[parent[i]]; return i; }
            bool Union(int a, int b) { a = Find(a); b = Find(b); if (a == b) return false; parent[a] = b; return true; }
            for (int c = 1; c < Cells; c++)
                for (int r = 0; r < Cells; r++)
                    if (vertical[c, r] != 1) Union(c - 1 + r * Cells, c + r * Cells);
            for (int c = 0; c < Cells; c++)
                for (int r = 1; r < Cells; r++)
                    if (horizontal[c, r] != 1) Union(c + (r - 1) * Cells, c + r * Cells);
            var candidates = new List<(bool Vertical, int C, int R)>();
            for (int c = 1; c < Cells; c++) for (int r = 0; r < Cells; r++) if (vertical[c, r] == 1) candidates.Add((true, c, r));
            for (int c = 0; c < Cells; c++) for (int r = 1; r < Cells; r++) if (horizontal[c, r] == 1) candidates.Add((false, c, r));
            for (int i = candidates.Count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                (candidates[i], candidates[j]) = (candidates[j], candidates[i]);
            }
            foreach (var (isVertical, c, r) in candidates)
            {
                int a = isVertical ? c - 1 + r * Cells : c + (r - 1) * Cells, b = c + r * Cells;
                if (!Union(a, b)) continue;
                if (isVertical) vertical[c, r] = 2; else horizontal[c, r] = 2;
            }
        }

        protected override void Layout()
        {
            Ceiling = Height;
            LuxelSize = .25f;
            Exposure = 1.35f;
            AmbientFloor = .015f;
            IndirectRays = 48;
            Area = new Bounds(new Vector3(0, Height * .5f, 0), new Vector3(Half * 2 + 1, Height + 1, Half * 2 + 1));
            FogColor = new Color(.42f, .38f, .22f);
            FogStart = 10;
            FogEnd = 46;
            FogMax = .32f;
            PlanHide = new[] { "Drop ceiling", "Troffer", "Dead troffer" };

            carpet = Finish("Damp carpet", "carpet", 4f, new Color(.6f, .52f, .3f), 31);
            carpet.Reflect = .03f; carpet.Blur = 3f; carpet.GlossMask = false; carpet.Size = 1024;
            paper = Finish("Yellow wallpaper", "wallpaper", 2.12f, new Color(.82f, .74f, .38f), 32);
            paper.TileV = Height; paper.Size = 1024; paper.Reflect = .04f; paper.Blur = 3f; paper.GlossMask = false;
            tile = Finish("Drop ceiling", "ceiling_tile", 1.2f, new Color(.8f, .78f, .66f), 33);
            troffer = Finish("Troffer", "troffer", 1f, Color.white, 34);
            troffer.Fit = true; troffer.Emissive = true; troffer.Size = 128; troffer.NoFog = true; troffer.Shadow = false;
            dead = Finish("Dead troffer", "troffer", 1f, new Color(.5f, .5f, .48f), 35);
            dead.Fit = true; dead.Size = 128; dead.Tint = new Color(.45f, .45f, .42f);
            trim = Finish("Baseboard", "beam_paint", 1f, new Color(.5f, .42f, .26f), 36);
            trim.Tint = new Color(.82f, .7f, .48f); trim.Size = 128;

            Plan();
            Shell();
            Walls();
            Pillars();
            if (Stage >= MapStage.Model)
            {
                Baseboards();
                Lights();
            }
            Probes();
            if (Stage >= MapStage.Props) Dressing();
        }

        private void Shell()
        {
            Quad(new Vector3(-Half, 0, -Half), new Vector3(Half * 2, 0, 0), new Vector3(0, 0, Half * 2), carpet);
            Quad(new Vector3(-Half, Height, Half), new Vector3(Half * 2, 0, 0), new Vector3(0, 0, -Half * 2), tile);
            SolidSpan(-Half - .5f, -1, -Half - .5f, Half + .5f, 0, Half + .5f);
            SolidSpan(-Half - .5f, Height, -Half - .5f, Half + .5f, Height + 1, Half + .5f);
        }

        private static void AddInterval(List<Vector2> list, float a, float b) => list.Add(new Vector2(a, b));

        private static List<Vector2> Merge(List<Vector2> intervals)
        {
            intervals.Sort((a, b) => a.x.CompareTo(b.x));
            var merged = new List<Vector2>();
            foreach (var interval in intervals)
            {
                if (merged.Count > 0 && interval.x <= merged[^1].y + .001f)
                    merged[^1] = new Vector2(merged[^1].x, Mathf.Max(merged[^1].y, interval.y));
                else merged.Add(interval);
            }
            return merged;
        }

        private void Walls()
        {
            Quad(new Vector3(-Half, 0, -Half), new Vector3(0, 0, Half * 2), new Vector3(0, Height, 0), paper);
            Quad(new Vector3(Half, 0, Half), new Vector3(0, 0, -Half * 2), new Vector3(0, Height, 0), paper);
            Quad(new Vector3(-Half, 0, Half), new Vector3(Half * 2, 0, 0), new Vector3(0, Height, 0), paper);
            Quad(new Vector3(Half, 0, -Half), new Vector3(-Half * 2, 0, 0), new Vector3(0, Height, 0), paper);
            foreach (var (a, b) in new[] { (-1f, 0f), (1f, 0f), (0f, -1f), (0f, 1f) })
                Solid(new Vector3(a * (Half + .5f), Height * .5f, b * (Half + .5f)),
                    new Vector3(a != 0 ? 1 : Half * 2 + 2, Height, b != 0 ? 1 : Half * 2 + 2));

            for (int line = 1; line < Cells; line++)
            {
                var vx = new List<Vector2>();
                var hz = new List<Vector2>();
                for (int k = 0; k < Cells; k++)
                {
                    float start = -Half + k * Cell;
                    Segment(vx, vertical[line, k], verticalGap[line, k], start);
                    Segment(hz, horizontal[k, line], horizontalGap[k, line], start);
                }
                float at = -Half + line * Cell;
                foreach (var s in Merge(vx)) Wall(new Vector3(at, Height * .5f, (s.x + s.y) * .5f), new Vector3(Thick, Height, s.y - s.x + Thick));
                foreach (var s in Merge(hz)) Wall(new Vector3((s.x + s.y) * .5f, Height * .5f, at), new Vector3(s.y - s.x + Thick, Height, Thick));
            }
        }

        private static void Segment(List<Vector2> list, int state, float gap, float start)
        {
            if (state == 1) AddInterval(list, start, start + Cell);
            else if (state == 2)
            {
                AddInterval(list, start, start + gap);
                AddInterval(list, start + gap + 1.4f, start + Cell);
            }
        }

        private void Wall(Vector3 center, Vector3 size)
        {
            float x0 = Mathf.Max(center.x - size.x * .5f, -Half), x1 = Mathf.Min(center.x + size.x * .5f, Half);
            float z0 = Mathf.Max(center.z - size.z * .5f, -Half), z1 = Mathf.Min(center.z + size.z * .5f, Half);
            if (x1 - x0 < .05f || z1 - z0 < .05f) return;
            var faces = Faces.Top | Faces.Bottom | Faces.Front | Faces.Back | Faces.Left | Faces.Right;
            if (x0 <= -Half + .001f) faces &= ~Faces.Left;
            if (x1 >= Half - .001f) faces &= ~Faces.Right;
            if (z0 <= -Half + .001f) faces &= ~Faces.Front;
            if (z1 >= Half - .001f) faces &= ~Faces.Back;
            Span(x0, 0, z0, x1, Height, z1, paper, true, faces);
            walls.Add((new Vector3((x0 + x1) * .5f, Height * .5f, (z0 + z1) * .5f), new Vector3(x1 - x0, Height, z1 - z0)));
        }

        private bool CornerFree(int c, int r)
        {
            bool Wall(int value) => value != 0;
            return !(c > 0 && Wall(horizontal[c - 1, r])) && !(c < Cells && Wall(horizontal[c, r])) &&
                   !(r > 0 && Wall(vertical[c, r - 1])) && !(r < Cells && Wall(vertical[c, r]));
        }

        private void Pillars()
        {
            var random = new System.Random(77);
            for (int c = 1; c < Cells; c++)
                for (int r = 1; r < Cells; r++)
                {
                    if (!CornerFree(c, r)) continue;
                    bool hall = InHall(c - 1, r - 1) && InHall(c, r - 1) && InHall(c - 1, r) && InHall(c, r);
                    bool spawn = (c <= 3 && r <= 3) || (c >= 10 && r >= 10);
                    if (spawn || (!hall && random.NextDouble() > .35)) continue;
                    float x = -Half + c * Cell, z = -Half + r * Cell;
                    Span(x - .35f, 0, z - .35f, x + .35f, Height, z + .35f, paper, true, Faces.Sides);
                    walls.Add((new Vector3(x, Height * .5f, z), new Vector3(.7f, Height, .7f)));
                }
        }

        private void Baseboards()
        {
            const float h = .09f, d = .014f;
            foreach (var (center, size) in walls)
            {
                float x0 = center.x - size.x * .5f, x1 = center.x + size.x * .5f, z0 = center.z - size.z * .5f, z1 = center.z + size.z * .5f;
                if (size.z > .15f && x0 > -Half + .01f) Span(x0 - d, 0, z0, x0, h, z1, trim, false, Faces.Left | Faces.Top);
                if (size.z > .15f && x1 < Half - .01f) Span(x1, 0, z0, x1 + d, h, z1, trim, false, Faces.Right | Faces.Top);
                if (size.x > .15f && z0 > -Half + .01f) Span(x0, 0, z0 - d, x1, h, z0, trim, false, Faces.Front | Faces.Top);
                if (size.x > .15f && z1 < Half - .01f) Span(x0, 0, z1, x1, h, z1 + d, trim, false, Faces.Back | Faces.Top);
            }
            Span(-Half, 0, -Half, -Half + d, h, Half, trim, false, Faces.Right | Faces.Top);
            Span(Half - d, 0, -Half, Half, h, Half, trim, false, Faces.Left | Faces.Top);
            Span(-Half, 0, -Half, Half, h, -Half + d, trim, false, Faces.Back | Faces.Top);
            Span(-Half, 0, Half - d, Half, h, Half, trim, false, Faces.Front | Faces.Top);
        }

        private bool Blocked(Vector3 center, Vector3 half)
        {
            foreach (var (c, s) in walls)
                if (Mathf.Abs(c.x - center.x) < s.x * .5f + half.x && Mathf.Abs(c.z - center.z) < s.z * .5f + half.z) return true;
            return false;
        }

        private void Lights()
        {
            var random = new System.Random(4096);
            var color = new Color(1f, .96f, .84f);
            int index = 0;
            static float Snap(float value) => Mathf.Round(value / .6f) * .6f;
            for (int c = 0; c < Cells; c++)
                for (int r = 0; r < Cells; r++)
                    foreach (float side in new[] { -1f, 1f })
                {
                    float x = Snap(-Half + (c + .5f) * Cell - .3f), z = Snap(-Half + (r + .5f) * Cell + side * .95f - .6f);
                    var center = new Vector3(x + .3f, Height - .004f, z + .6f);
                    if (Blocked(center, new Vector3(.45f, 0, .75f))) continue;
                    index++;
                    double roll = random.NextDouble();
                    bool off = roll < .09, flicker = !off && roll < .13;
                    Quad(new Vector3(x, Height - .004f, z + 1.2f), new Vector3(.6f, 0, 0), new Vector3(0, 0, -1.2f), off ? dead : troffer);
                    if (off) continue;
                    var light = AreaLight(center - Vector3.up * .02f, new Vector3(.3f, 0, 0), new Vector3(0, 0, .6f), Vector3.down, color, 2.7f, 7f);
                    if (flicker && Stage >= MapStage.Lighting)
                        Animated(light, index % 2 == 0 ? LightMotion.Flicker : LightMotion.Buzz, .8f + (float)random.NextDouble() * .6f, (float)random.NextDouble());
                    else if (flicker) light.Intensity *= .6f;
                    Glow(center - Vector3.up * .03f, 1.1f, new Color(.2f, .19f, .14f));
                }
        }

        private void Probes()
        {
            for (float x = -Half + 3f; x < Half; x += 6f)
                for (float z = -Half + 3f; z < Half; z += 6f)
                {
                    var at = new Vector3(x, 1.6f, z);
                    for (int t = 0; t < 4 && Blocked(at, new Vector3(.4f, 0, .4f)); t++) at += new Vector3(t % 2 == 0 ? .9f : -1.8f, 0, t < 2 ? .9f : -1.8f);
                    if (!Blocked(at, new Vector3(.3f, 0, .3f))) Probe(at);
                }
        }

        private void Dressing()
        {
            Prop("Chair_Office", new Vector3(-17.2f, 0, -24.6f), 200f, 1f);
            Prop("Chair_Plastic", new Vector3(5.6f, 0, 8.4f), 35f, .85f);
            Prop("Chair_Plastic", new Vector3(6.4f, 0, 8.9f), 150f, .85f, false);
            Prop("Camera_P", new Vector3(13.9f, 0, -21.2f), 80f, .4f, false);
            Prop("Doll_P", new Vector3(-24.9f, 0, 22.8f), 120f, .45f, false);
            Prop("Torch_P", new Vector3(11.4f, 0, 2.3f), 30f, .35f, false);
            Prop("Chair_Office", new Vector3(22.6f, 0, -14.3f), 70f, 1f);
        }
    }
}
