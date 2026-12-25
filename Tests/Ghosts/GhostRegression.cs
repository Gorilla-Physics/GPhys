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
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using GPhys;
using GPhys.Abstracts;
using GPhys.PhysNetwork;
using GPhys.Types;
using GPhys.Types.GameModes;
using GPhys.Types.Maps;
using GPhys.Types.Networking;
using GPhys.Types.Objects;
using GPhys.Types.Patches;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

public sealed class GhostRegression : MonoBehaviour
{
    private const string Key = "GPhys.GhostRegression";

    public static void Begin()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        SessionState.SetBool(Key, true);
        EditorApplication.EnterPlaymode();
    }

    [RuntimeInitializeOnLoadMethod]
    private static void InPlayMode()
    {
        if (!SessionState.GetBool(Key, false)) return;
        SessionState.EraseBool(Key);
        new GameObject("Ghost fixture").AddComponent<GhostRegression>().StartCoroutine(Check());
    }

    private static IEnumerator Check()
    {
        var tests = Run();
        for (;;)
        {
            bool next;
            try { next = tests.MoveNext(); }
            catch (Exception error)
            {
                Debug.LogException(error);
                File.WriteAllText("ghost-result.txt", error.ToString());
                EditorApplication.Exit(1);
                yield break;
            }
            if (!next) break;
            yield return tests.Current;
        }
        File.WriteAllText("ghost-result.txt", "PASS");
        EditorApplication.Exit(0);
    }

    private static IEnumerator Run()
    {
        var history = new Dictionary<string, int>();
        var roster = new[] { "ghost", "host", "guest" };
        var choices = new List<string>();
        for (int i = 0; i < 6; i++)
        {
            var vote = new BeTheMonster.Round { MonsterTurns = history };
            vote.Members.AddRange(roster.Select(id => new BeTheMonster.Member { Id = id, Vote = 1 }));
            BeTheMonster.LockVote(vote, _ => 0);
            choices.Add(vote.Monster);
            Require(vote.Map == 1 && vote.Phase == BeTheMonster.Phase.ChooseMonster, "Voting changed while rotating the role.");
        }
        Require(roster.All(id => choices.Count(choice => id == choice) == 2) && choices.Distinct().Count() == 3 &&
            choices.Take(3).Distinct().Count() == 3, "A player repeated before the local and remote players had a turn.");
        Debug.Log("PASS monster selection rotates across fresh rounds with a deterministic random selector.");

        var mapManager = MapManager.Instance;
        var ghost = CreateGhost();
        ghost.Motion.PlaceAt(Vector3.zero, 0f);
        var agent = ghost.Rig.GetComponent<NavMeshAgent>();
        Require(!agent.enabled, "Agent enabled without navigation.");
        ghost.Motion.Goal = Vector3.right * 3f;
        yield return new WaitForSeconds(.5f);
        Require(ghost.Motion.Ground == Vector3.zero && !agent.enabled, "A ghost moved without navigation.");

        var arena = new CaptureTheFlagArena();
        Invoke(arena, "PrepareSceneAsync", SceneManager.GetActiveScene(), null);
        mapManager.CurrentMap = arena;
        var ctf = new GameObject("CTF host").AddComponent<CaptureTheFlag>();
        ctf.ApplyRunning(true);
        ctf.Ready("ghost", true);
        ctf.Advance(Time.unscaledTime, _ => false);
        mapManager.CanChangeMap = false;
        GhostRounds.Receive(ghost, StatePacket("CTF", "flags", ctf.WriteState()));
        GhostRounds.Tick(ghost);
        Require(!ghost.Match.Positioned, "Ghost teleported before CTF was ready.");
        mapManager.CanChangeMap = true;
        GhostRounds.Tick(ghost);
        Require(ghost.Match.Team == 1 && ghost.Match.Positioned && agent.isOnNavMesh &&
            Mathf.Abs(ghost.Motion.Ground.x - CaptureTheFlagArena.TeamSpawn(1).x) < .3f &&
            Mathf.Abs(ghost.Motion.Ground.y) < .15f, "Ghost did not join CTF on the team's ground-level spawn.");
        Require(PathFinder.Nodes.Count > 0, "The CTF build did not publish navigation nodes.");

        ghost.Motion.PlaceAt(new Vector3(-20, 0, 5.2f), 0f);
        ghost.Motion.Speed = 5f;
        ghost.Motion.Goal = new Vector3(-9.6f, 0, 5.2f);
        bool movedLaterally = false, usedVelocity = false;
        float timeout = Time.time + 9f;
        while (!ghost.Motion.Arrived && Time.time < timeout)
        {
            movedLaterally |= Mathf.Abs(ghost.Motion.Ground.z - 5.2f) > 1.15f;
            usedVelocity |= agent.velocity.sqrMagnitude > .5f;
            Require(agent.isOnNavMesh && Mathf.Abs(ghost.Motion.Ground.y) < .27f &&
                Mathf.Abs(ghost.Rig.transform.position.y - ghost.Motion.Ground.y - .7f) < .15f,
                "The displayed rig and agent drifted apart.");
            yield return null;
        }
        Require(usedVelocity && movedLaterally && ghost.Motion.Arrived &&
            Vector3.Distance(ghost.Motion.Ground, ghost.Motion.Goal.Value) < .75f, "Ghost did not route around the CTF container.");
        ghost.Rig.gameObject.SetActive(false);
        ghost.Rig.gameObject.SetActive(true);
        ghost.Motion.PlaceAt(CaptureTheFlagArena.TeamSpawn(2), 0f);
        Require(agent.isOnNavMesh && ghost.Motion.Ground.x > 27f && !agent.hasPath, "Respawn did not reset and warp the agent.");
        Debug.Log("PASS CTF ghost team assignment, spawn, navigation around cover, and respawn.");

        Invoke(arena, "OnRoomUnload");
        Require(!NavMesh.SamplePosition(CaptureTheFlagArena.TeamSpawn(1), out _, 2f, GhostMotion.GroundNavigation),
            "The CTF NavMesh stayed registered after unload.");

        var imported = GameObject.CreatePrimitive(PrimitiveType.Quad);
        imported.transform.SetPositionAndRotation(new Vector3(39f, 0, 0), Quaternion.Euler(90, 0, 0));
        imported.transform.localScale = Vector3.one * 12f;
        Physics.SyncTransforms();
        var bake = PathFinder.BakeRuntimeMapAsync(imported.transform, NavMesh.GetSettingsByID(0), Array.Empty<BoxCollider>());
        while (!bake.IsCompleted) yield return null;
        using var navigation = bake.GetAwaiter().GetResult();
        Require(PathFinder.Nodes.Count > 0 &&
            NavMesh.SamplePosition(imported.transform.position, out _, 1f, GhostMotion.GroundNavigation),
            "The imported map navigation path did not register data and nodes.");
        Debug.Log("PASS runtime NavMesh build and node publication shared by GoldSrc and Source.");

        var plugin = new GameObject("GPhys fixture").AddComponent<Plugin>();
        Plugin.Instance = plugin;
        plugin.PitdronePrefab = new GameObject("Pitdrone fixture");
        mapManager.CurrentMap = new MonsterFacilityArena();
        var round = new BeTheMonster.Round { Map = 0, Phase = BeTheMonster.Phase.ChooseMonster, Monster = "ghost" };
        round.Members.Add(new BeTheMonster.Member { Id = "ghost" });
        string payload = Convert.ToBase64String(Encoding.UTF8.GetBytes(JsonUtility.ToJson(round)));
        GhostRounds.Receive(ghost, StatePacket("BETHEMONSTER", "monster", payload));
        GhostRounds.Tick(ghost);
        Require(ghost.Match.Monster && ghost.Match.Monster.transform.position.x > 29f &&
            !ghost.Rig.gameObject.activeSelf && ghost.Match.MonsterId != null, "Monster failed to spawn using the random NavMesh fallback.");
        Require(ghost.Socket.Packets.Any(packet => packet.Contains("[/]event[/]")), "Ghost monster did not report its spawn.");
        Debug.Log("PASS ghost monster spawns on a distant NavMesh and reports its ID.");

        VerifyHostRound();
        VerifyHumanMonsterChoice();
        VerifyGhostRoster();
        VerifyCombatAndEscape();
        VerifyPossessionShots();
        VerifyEliminatedPlayersReturnToMainMap();
    }

    private static void VerifyGhostRoster()
    {
        string[] roster = { "Shock Trooper", "Retro Bullsquid", "Retro Headcrab", "Alien Grunt", "Voltigore",
            "Voltigore (Baby)", "Retro Houndeye", "Hunter", "Pitdrone" };
        var spawn = typeof(GhostRounds).GetMethod("SpawnGhostNpc", BindingFlags.Static | BindingFlags.NonPublic);
        var plugin = Plugin.Instance;
        foreach (string title in roster)
        {
            var prefab = new GameObject(title + " prefab");
            plugin.allPrefabs.Add(new Plugin.GPhysObject
            {
                Prefab = prefab,
                Info = new Plugin.GPhysObject.Data { NickName = title },
                SpawnFunc = (position, rotation) =>
                {
                    var actor = new GameObject(title);
                    actor.transform.SetPositionAndRotation(position, rotation);
                    actor.AddComponent<GNPC>();
                    return actor;
                }
            });
            object[] args = { null, null };
            var actor = (GNPC)spawn.Invoke(null, args);
            Require(actor && actor.name == title && (string)args[0] == title, $"The ghost roster could not spawn {title}.");
            Destroy(actor.gameObject);
            Destroy(prefab);
            plugin.allPrefabs.Clear();
        }
        Debug.Log("PASS all nine ghost-monster roster entries resolve their registered spawn functions.");
    }

    private static void VerifyOwnerDamage()
    {
        var apply = typeof(PhysNetworking).GetMethod("ApplyLegacyNpcDamage", BindingFlags.Static | BindingFlags.NonPublic);
        var npc = new GameObject("Owner damage target").AddComponent<GNPC>();
        npc.CurrentHealth = 20000;
        var owner = PhysNetworking.SetObjectOwnership(npc.gameObject, true);
        var id = PhysNetworking.EnsureSpawnId(npc.gameObject);
        NetworkSystem.Instance.AllNetPlayers = new[] { new NetPlayer { UserId = "damage-sender" } };
        string type = ((int)GTHealth.DamageType.Normal).ToString();
        apply.Invoke(null, new object[] { new[] { "harm", npc.name, "8", "owner" } });
        apply.Invoke(null, new object[] { new[] { "harm", npc.name, "8", "owner", id, "outsider", type } });
        apply.Invoke(null, new object[] { new[] { "harm", npc.name, "NaN", "owner", id, "damage-sender", type } });
        Require(npc.CurrentHealth == 20000, "A name-only, non-member or non-finite hit was accepted.");
        apply.Invoke(null, new object[] { new[] { "harm", npc.name, "8,5", "owner", id, "damage-sender", type } });
        Require(npc.CurrentHealth == 19991.5f, "The owner's final amount or decimal comma was lost.");
        owner.isMine = false;
        apply.Invoke(null, new object[] { new[] { "harm", npc.name, "10", "owner", id, "damage-sender", type } });
        Require(npc.CurrentHealth == 19991.5f, "A replica consumed owner-only damage.");
        owner.isMine = true;
        apply.Invoke(null, new object[] { new[] { "harm", npc.name, "50000", "owner", id, "damage-sender", type } });
        Require(npc.CurrentHealth == 9991.5f, "The legacy NPC damage cap was not enforced.");
        PhysNetworking.SpawnedObjectAndIDs.Remove(npc.gameObject);
        Destroy(npc.gameObject);
        Debug.Log("PASS legacy NPC damage rejects invalid senders and applies capped damage only to the owner.");
    }

    private static void VerifyPossessionShots()
    {
        const BindingFlags methods = BindingFlags.Static | BindingFlags.NonPublic;
        var receive = typeof(PhysNetworking).GetMethod("ReceivePossessionPacket", methods);
        var update = typeof(PhysNetworking).GetMethod("UpdatePossessionNetworking", methods);
        VerifyOwnerDamage();
        var shooting = ShootLibrary.Instance = new ShootLibrary();
        NetworkSystem.Instance.AllNetPlayers = new[] { new NetPlayer { UserId = "shot-owner" } };
        const string id = "fixture-possession-shot";
        Send("shot", "0|0;0;0|0;0;1|1.5");
        Require(shooting.Shots == 0, "The visual shot was replayed without resolving the actor's ownership.");
        var npc = new GameObject("Remote visual").AddComponent<GNPC>();
        PhysNetworking.SpawnedObjectAndIDs[npc.gameObject] = id;
        PhysNetworking.SetObjectOwnership(npc.gameObject, false).OwnerId = "shot-owner";
        update.Invoke(null, null);
        Require(shooting.Shots == 1 && shooting.LastMultiplier == 1.5f,
            "A shot arriving before its replica was lost or its damage multiplier changed.");
        Send("shot", "0|0;0;0|0;0;1");
        Require(shooting.Shots == 2 && shooting.LastMultiplier == 1f, "Legacy shot payload did not replay.");
        Send("hornet", "0;0;0|0;0;1");
        Require(npc.ReplayedHornets == 1 && npc.CurrentHealth == 100, "Hornet visual did not replay.");
        Debug.Log("PASS possession shot buffering, legacy shot payloads, shot multipliers, and Alien Grunt hornet replay.");

        void Send(string kind, string data)
        {
            var fields = new[] { "gphyspossess", NetworkSystem.Instance.RoomName, "shot-owner", id, kind, data };
            receive.Invoke(null, new object[] { fields });
            update.Invoke(null, null);
        }
    }

    private static void VerifyHumanMonsterChoice()
    {
        var manager = GameModeManager.Instance;
        var mode = manager.GetComponent<BeTheMonster>();
        var arena = new MonsterFacilityArena();
        MapManager.Instance.CurrentMap = arena;
        int initialPitdrones = Plugin.Instance.PitdronesSpawned;
        BeginChoice();
        Require(mode.CanChoose && mode.Status.Contains("Pitdrone in 20s") && Plugin.Instance.PitdronesSpawned == initialPitdrones,
            "A human did not get the full choice window before automatic selection.");

        var prefab = new GameObject("Manual ground NPC prefab");
        prefab.SetActive(false);
        prefab.AddComponent<NavMeshAgent>();
        var manual = new Plugin.GPhysObject
        {
            Prefab = prefab,
            Info = new Plugin.GPhysObject.Data { NickName = "Manual ground NPC", ObjectType = "Race-X" },
            SpawnFunc = (position, rotation) => new GameObject("Manually chosen NPC").AddComponent<GNPC>().gameObject
        };
        mode.Choose(manual);
        var chosen = NpcPossession.Active?.ControlledActor;
        ExpireChoice();
        mode.GameUpdate();
        Require(chosen && chosen.name == "Manually chosen NPC" && NpcPossession.Controls(chosen) &&
            mode.MonsterObjectId != null && Plugin.Instance.PitdronesSpawned == initialPitdrones,
            "Automatic selection overwrote a human's NPC choice.");
        manager.Leave(false);

        BeginChoice();
        ExpireChoice();
        mode.GameUpdate();
        mode.GameUpdate();
        Require(Plugin.Instance.PitdronesSpawned == initialPitdrones + 1 &&
            NpcPossession.Active?.ControlledActor?.name.StartsWith(Plugin.Instance.PitdronePrefab.name) == true &&
            mode.MonsterObjectId != null,
            "The human timeout did not spawn and register one possessed Pitdrone.");
        manager.Leave(false);
        Debug.Log("PASS manual NPC choice for a human and automatic possession of a Pitdrone when the choice times out.");

        var previousRig = VRRig.LocalRig;
        VRRig.LocalRig = new GameObject("Human monster rig").AddComponent<VRRig>();
        VRRig.LocalRig.Creator = NetworkSystem.Instance.LocalPlayer;
        BeginChoice();
        mode.OnNetworkGameModeEvent("monster", "survivor", BeTheMonster.ChainsawChoice);
        Require(string.IsNullOrEmpty(mode.MonsterObjectId), "A survivor registered the chainsaw as the monster.");
        mode.ChooseChainsaw();
        var chainsaw = GPhys.Types.Monster.ChainsawMonster.Local;
        Require(chainsaw && chainsaw.gameObject == VRRig.LocalRig.gameObject && mode.ReadyData == "1" &&
            mode.MonsterObjectId == BeTheMonster.ChainsawChoice && !mode.CanChoose && !mode.LocalMonster &&
            !mode.LocalChainsawCanAttack && NpcPossession.Active == null,
            "Choosing the chainsaw did not transform and ready the local player for setup.");
        ExpireChoice();
        mode.GameUpdate();
        Require(mode.LocalChainsawCanAttack && mode.CanChainsawHit("host", "survivor") &&
            !mode.CanChainsawHit("survivor", "host") && !mode.CanChainsawHit("host", "outsider") &&
            !mode.AcceptsMonsterReplica("host", BeTheMonster.ChainsawChoice) &&
            Plugin.Instance.PitdronesSpawned == initialPitdrones + 1,
            "The chainsaw hunt did not start with the correct authority and no spawned NPC.");
        mode.ReportLocalDefeat();
        mode.GameUpdate();
        Require(chainsaw.Leaving && !mode.LocalChainsawCanAttack && !mode.CanChainsawHit("host", "survivor"),
            "A defeated chainsaw monster kept its transformation or combat access.");
        manager.Leave(false);
        UnityEngine.Object.Destroy(VRRig.LocalRig.gameObject);
        VRRig.LocalRig = previousRig;
        Debug.Log("PASS the human chainsaw choice starts the hunt, filters targets and clears on defeat.");

        var ghost = CreateGhost();
        ghost.Player.UserId = "chainsaw-choice-ghost";
        GhostPlayers.All.Add(ghost);
        BeginChoice(ghost.Player.UserId, advance: false);
        mode.OnNetworkGameModeEvent("monster", ghost.Player.UserId, BeTheMonster.ChainsawChoice);
        Require(string.IsNullOrEmpty(mode.MonsterObjectId) && !mode.CanChoose, "A hosted ghost was allowed to choose the chainsaw.");
        manager.Leave(false);
        GhostPlayers.All.Remove(ghost);
        UnityEngine.Object.Destroy(ghost.Rig.gameObject);
        MapManager.Instance.CurrentMap = arena;
        Debug.Log("PASS hosted ghosts cannot register the chainsaw choice.");

        void BeginChoice(string selected = "host", bool advance = true)
        {
            manager.Select(mode);
            manager.HostMatch();
            mode.ApplyRunning(true);
            var round = new BeTheMonster.Round { Map = 0, Phase = BeTheMonster.Phase.ChooseMonster, Monster = selected };
            round.Members.Add(new BeTheMonster.Member { Id = selected });
            round.Members.Add(new BeTheMonster.Member { Id = "survivor" });
            Require(mode.ReadState(Convert.ToBase64String(Encoding.UTF8.GetBytes(JsonUtility.ToJson(round)))), "The human choice round was rejected.");
            mode.Ready("survivor", true);
            if (advance) mode.GameUpdate();
        }

        void ExpireChoice() => typeof(BeTheMonster).GetField("autoPickAt", Private).SetValue(mode, Time.unscaledTime);
    }

    private static void VerifyEliminatedPlayersReturnToMainMap()
    {
        var manager = GameModeManager.Instance;
        var mode = manager.GetComponent<BeTheMonster>();
        var maps = MapManager.Instance;
        var arena = new MonsterFacilityArena();
        maps.CurrentMap = arena;
        var ghost = CreateGhost();
        ghost.Player.UserId = "eliminated-ghost";
        GhostPlayers.All.Add(ghost);
        manager.Select(mode);
        manager.HostMatch();
        mode.ApplyRunning(true);
        var round = new BeTheMonster.Round { Map = 0, Phase = BeTheMonster.Phase.Hunt, Monster = "monster" };
        foreach (string id in new[] { "host", "monster", "other-survivor", ghost.Player.UserId })
            round.Members.Add(new BeTheMonster.Member { Id = id, Loaded = true });
        Require(mode.ReadState(Convert.ToBase64String(Encoding.UTF8.GetBytes(JsonUtility.ToJson(round)))), "The elimination fixture round was rejected.");
        foreach (var member in round.Members) mode.Ready(member.Id, true);
        typeof(BeTheMonster).GetField("deadline", Private).SetValue(mode, Time.unscaledTime + 100f);

        string session = (string)typeof(GameModeManager).GetField("session", Private).GetValue(manager);
        GhostRounds.Receive(ghost, StatePacket("BETHEMONSTER", session, mode.WriteState()));
        ghost.Dead = true;
        ghost.Rig.gameObject.SetActive(false);
        GhostRounds.Tick(ghost);
        Vector3 mainMapSpawn = maps.OriginalLobbySpawn.Value;
        Require(ghost.Match.WaitingInLobby && ghost.Rig.gameObject.activeSelf && ghost.Motion.Goal == null &&
            !ghost.Rig.GetComponent<NavMeshAgent>().enabled && Vector3.Distance(ghost.Motion.Ground, mainMapSpawn) < 3f &&
            !GhostRounds.MayRespawn(ghost) && mode.InRound, "An eliminated ghost did not wait at the main map spawn.");

        int previousShows = maps.ShowsOriginal, previousExits = maps.Exits;
        Require(mode.ReportLocalDefeat(), "The round did not handle the local host's defeat.");
        mode.GameUpdate();
        mode.GameUpdate();
        Require(mode.LocalWaiting && mode.InRound && maps.CurrentMap == arena && maps.ShowsOriginal == previousShows + 1 &&
            maps.Exits == previousExits && TeleportPatch.LastDestination == mainMapSpawn,
            "The eliminated host did not return to the main map with the arena still running.");

        var ghostMonster = CreateGhost();
        ghostMonster.Player.UserId = "monster";
        GhostPlayers.All.Add(ghostMonster);
        GhostRounds.Receive(ghostMonster, StatePacket("BETHEMONSTER", session, mode.WriteState()));
        ghostMonster.Match.Monster = new GameObject("Defeated ghost monster").AddComponent<GNPC>();
        ghostMonster.Match.Monster.CurrentHealth = 0;
        ghostMonster.Rig.gameObject.SetActive(false);
        GhostRounds.Tick(ghostMonster);
        mode.GameUpdate();
        Require(ghostMonster.Match.WaitingInLobby && ghostMonster.Rig.gameObject.activeSelf &&
            !mode.InRound && maps.Exits == previousExits + 1 && maps.CurrentMap == null,
            "The defeated ghost monster did not return to the main map and end the round.");
        manager.Leave(false);
        Require(GhostRounds.MayRespawn(ghost) && !ghost.Match.WaitingInLobby &&
            GhostRounds.MayRespawn(ghostMonster) && !ghostMonster.Match.WaitingInLobby,
            "The wait state leaked into the next match.");
        Debug.Log("PASS eliminated players and ghost rigs return to the main map while the active match retains its arena.");
    }

    private static void VerifyCombatAndEscape()
    {
        var manager = GameModeManager.Instance;
        var mode = manager.GetComponent<BeTheMonster>();
        manager.Select(mode);
        mode.ApplyRunning(true);
        var ghost = CreateGhost();
        ghost.Player.UserId = "runner";
        GhostPlayers.All.Add(ghost);
        ghost.Motion.PlaceAt(new Vector3(37, 0, 0), 0);

        var actor = new GameObject("Controlled monster").AddComponent<GNPC>();
        actor.transform.position = new Vector3(35, 0, 0);
        string objectId = PhysNetworking.EnsureSpawnId(actor.gameObject);
        NpcPossession.Active = new NpcPossession { ControlledActor = actor };
        var round = new BeTheMonster.Round { Map = 0, Phase = BeTheMonster.Phase.ChooseMonster, Monster = "host", ObjectId = objectId };
        round.Members.Add(new BeTheMonster.Member { Id = "host", Loaded = true });
        round.Members.Add(new BeTheMonster.Member { Id = ghost.Player.UserId, Loaded = true });
        LoadRound();

        var trigger = new GameObject("Map trigger").AddComponent<BoxCollider>();
        trigger.isTrigger = true;
        trigger.transform.position = new Vector3(36, .7f, 0);
        Physics.SyncTransforms();
        var struck = Physics.SphereCastAll(new Vector3(35, .7f, 0), .1f, Vector3.right, 4f, Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Collide).Where(hit => RetroPlayerTargets.IsAttackCollider(hit.collider))
            .OrderBy(hit => hit.distance).First().collider;
        Require(struck.GetComponentInParent<VRRig>() == ghost.Rig, "A world trigger blocked the ghost hitbox.");
        RetroPlayerTargets.DamageHit(struck, 15f, GTHealth.DamageType.Slash, "Fixture", actor);
        Require(ghost.Health == 100, "A monster hit a ghost before the hunt began.");

        round.Phase = BeTheMonster.Phase.Hunt;
        LoadRound();
        Require(RetroPlayerTargets.DamageHit(struck, 15f, GTHealth.DamageType.Slash, "Fixture", actor) &&
            ghost.Health == 85 && ghost.Socket.Packets.Count == 0,
            "A possessed monster's hit did not damage its local ghost target exactly once.");

        GhostRounds.Receive(ghost, StatePacket("BETHEMONSTER", "escape", EncodeRound()));
        GhostRounds.Tick(ghost);
        ghost.Motion.PlaceAt(new Vector3(37, 0, 0), 0);
        var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        wall.transform.position = new Vector3(36, 1.05f, 0);
        Physics.SyncTransforms();
        ghost.Match.NextEscape = 0;
        ghost.Match.DangerUntil = 0f;
        GhostRounds.Tick(ghost);
        Require(!ghost.Match.Fleeing && ghost.Motion.Goal.HasValue && ghost.Motion.OnNavigation,
            "A ghost that could not see the monster did not patrol on the NavMesh.");
        wall.SetActive(false);
        Physics.SyncTransforms();
        ghost.Match.NextEscape = 0;
        GhostRounds.Tick(ghost);
        Require(ghost.Motion.Goal is { } fleeTarget && fleeTarget.x > 39f && ghost.Motion.Speed == 5f,
            "The survivor did not pick an escape route away from the registered monster.");

        var follower = CreateGhost();
        follower.Player.ActorNumber = ghost.Player.ActorNumber + 1;
        follower.Match.Session = ghost.Match.Session;
        follower.Match.LastDanger = ghost.Match.LastDanger;
        follower.Motion.PlaceAt(new Vector3(37, 0, 1), 0);
        float now = Time.unscaledTime;
        var group = typeof(GhostRounds).GetMethod("TryWalkWithPartner", BindingFlags.Static | BindingFlags.NonPublic);
        Require((bool)group.Invoke(null, new object[] { follower, true, now }) &&
            follower.Match.Partner == ghost && follower.Match.GroupUntil > now &&
            follower.Motion.Goal is { } groupGoal && (groupGoal - ghost.Motion.Goal.Value).sqrMagnitude > .5f,
            "An escaping follower did not form a group with a separate reachable destination.");
        Destroy(follower.Rig.gameObject);

        round.Monster = "remote";
        round.Members[1].Id = "remote";
        LoadRound();
        var packet = new[] { "gphyspossess", NetworkSystem.Instance.RoomName, "remote", objectId, "hit", "host;12;2;0;1" };
        var apply = typeof(PhysNetworking).GetMethod("ApplyPossessionHit", BindingFlags.Static | BindingFlags.NonPublic);
        apply.Invoke(null, new object[] { packet });
        apply.Invoke(null, new object[] { packet });
        Require(GTHealth.Instance.currentHealth == 88f, "A validated remote hit was dropped or double applied.");
        round.Monster = "ghost-monster";
        round.MonsterOwner = "remote";
        round.Members[1].Id = round.Monster;
        LoadRound();
        Require(mode.AcceptsMonsterReplica("remote", objectId) && !mode.AcceptsMonsterReplica("ghost-monster", objectId),
            "The host's ghost replica was not attributed to its actual connection.");
        Require(mode.CanTransportDamage("host", "remote", objectId, true) &&
            !mode.CanTransportDamage("host", "remote", "different-object", true),
            "A survivor's attack was not restricted to the hosted ghost's actual NPC.");
        packet[5] = "host;8;2;0;2";
        apply.Invoke(null, new object[] { packet });
        apply.Invoke(null, new object[] { packet });
        Require(GTHealth.Instance.currentHealth == 80f, "The hosted ghost's hit was dropped or double applied.");

        round.MonsterOwner = "host";
        round.Members.Add(new BeTheMonster.Member { Id = "remote", Loaded = true });
        LoadRound();
        PhysNetworking.SetObjectOwnership(actor.gameObject, true);
        packet[5] = "host;7;2;1;3";
        apply.Invoke(null, new object[] { packet });
        apply.Invoke(null, new object[] { packet });
        Require(actor.CurrentHealth == 93f && GTHealth.Instance.currentHealth == 80f,
            "A survivor's hit did not resolve to the host-owned ghost monster exactly once.");
        manager.Leave(false);
        Debug.Log("PASS ghost hurtboxes, local hits, survivor escape, and deduplicated damage from human and hosted ghost monsters.");

        string EncodeRound() => Convert.ToBase64String(Encoding.UTF8.GetBytes(JsonUtility.ToJson(round)));
        void LoadRound() => Require(mode.ReadState(EncodeRound()), "Fixture round did not validate.");
    }

    private static void VerifyHostRound()
    {
        var manager = new GameObject("Game mode host").AddComponent<GameModeManager>();
        var mode = manager.GetComponent<BeTheMonster>();
        var local = new GameObject("Local player");
        GorillaLocomotion.GTPlayer.Instance = local.AddComponent<GorillaLocomotion.GTPlayer>();
        GTHealth.Instance = local.AddComponent<GTHealth>();
        GTHealth.Instance.currentHealth = GTHealth.Instance.maxHealth = 100;
        var ghost = CreateGhost();
        GhostPlayers.All.Add(ghost);
        manager.Select(mode);
        manager.HostMatch();
        PumpHost();
        GhostRounds.Tick(ghost);
        Require(ghost.Match.Round != null && ghost.Socket.Packets.Count == 0, "Hosted ghost depended on a websocket for lobby setup.");

        mode.Ready("late-survivor", false);
        var turns = (Dictionary<string, int>)typeof(BeTheMonster).GetField("monsterTurns", Private).GetValue(mode);
        turns[NetworkSystem.Instance.LocalPlayer.UserId] = 1;
        turns["late-survivor"] = 1;
        PumpHost();
        Require(ghost.Match.Round.Phase == BeTheMonster.Phase.Voting, "The host did not receive the ghost's lobby readiness.");
        mode.Vote(0);
        typeof(BeTheMonster).GetField("deadline", Private).SetValue(mode, Time.unscaledTime);

        var maps = MapManager.Instance;
        maps.CurrentMap = null;
        maps.CanChangeMap = false;
        PumpHost();
        Require(ghost.Match.Round.Monster == ghost.Player.UserId && mode.Status.StartsWith("Loading"), "The host did not announce the elected ghost.");
        typeof(BeTheMonster).GetField("deadline", Private).SetValue(mode, Time.unscaledTime - .5f);
        maps.CurrentMap = new MonsterFacilityArena();
        maps.CanChangeMap = true;
        PumpHost(publish: false);
        Require(ghost.Match.Round.Phase == BeTheMonster.Phase.ChooseMonster && ghost.Match.Monster &&
            mode.MonsterObjectId == ghost.Match.MonsterId,
            "The host did not spawn and register a Pitdrone for its ghost before publishing the round.");
        var pitdrone = ghost.Match.Monster;
        ghost.Match.NextReady = ghost.Match.NextEvent = 0;
        GhostRounds.Tick(ghost);
        Require(ghost.Match.Monster == pitdrone && mode.MonsterObjectId == ghost.Match.MonsterId,
            "The ghost tick destroyed or replaced the Pitdrone assigned directly by the host.");
        ghost.Match.NextReady = 0;
        GhostRounds.Tick(ghost);
        PumpHost();
        Require(ghost.Match.Round.Phase == BeTheMonster.Phase.ChooseMonster &&
            mode.Status == "The monster is ready. Waiting for players to enter." &&
            ghost.Match.Round.Members.Find(member => member.Id == ghost.Player.UserId).Loaded,
            "The host did not distinguish the monster handshake from late survivors.");

        typeof(BeTheMonster).GetField("deadline", Private).SetValue(mode, Time.unscaledTime);
        PumpHost();
        Require(ghost.Match.Round.Phase == BeTheMonster.Phase.Hunt &&
            !ghost.Match.Round.Members.Find(member => member.Id == "late-survivor").Alive,
            "A late survivor canceled a round with a ready monster and survivor.");
        manager.Leave(false);
        Require(ghost.Match.Session == null && ghost.Rig.gameObject.activeSelf, "Ending a local match did not clean up its ghost.");
        Debug.Log("PASS host and ghost complete a Be The Monster round setup without websocket delivery, including a late survivor.");

        void PumpHost(bool publish = true)
        {
            typeof(GameModeManager).GetField("nextPacket", Private).SetValue(manager, publish ? -1f : float.PositiveInfinity);
            typeof(GameModeManager).GetMethod("Update", Private).Invoke(manager, null);
        }
    }

    private static GhostPlayers.Ghost CreateGhost()
    {
        var body = new GameObject("Ghost");
        body.SetActive(false);
        var ghost = new GhostPlayers.Ghost
        {
            Rig = body.AddComponent<VRRig>(),
            Motion = body.AddComponent<GhostMotion>()
        };
        ghost.Motion.Initialize(ghost.Rig, 0);
        ghost.Rig.Creator = ghost.Player;
        ghost.Rig.headMesh = new GameObject("Ghost head");
        ghost.Rig.headMesh.transform.SetParent(body.transform, false);
        GhostMotion.AddDamageHitbox(body.transform);
        body.SetActive(true);
        return ghost;
    }

    private static string[] StatePacket(string mode, string session, string payload) =>
        new[] { "gphysmode", NetworkSystem.Instance.RoomName, "host", mode, session, "state", "1:1:" + payload };

    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    private static void Invoke(CaptureTheFlagArena arena, string name, params object[] args)
    {
        var result = typeof(CaptureTheFlagArena).GetMethod(name, Private).Invoke(arena, args);
        if (result is Task task) task.GetAwaiter().GetResult();
    }

    private static void Require(bool condition, string reason)
    {
        if (!condition) throw new InvalidOperationException(reason);
    }
}
