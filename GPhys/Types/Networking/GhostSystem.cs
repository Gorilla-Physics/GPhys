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
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.WebSockets;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using GPhys.Abstracts;
using GPhys.PhysNetwork;
using GPhys.Types.GameModes;
using GPhys.Types.Gore;
using GPhys.Types.Maps;
using GPhys.Types.Monster;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace GPhys.Types.Networking
{
    public sealed class GhostPlayers : Singleton<GhostPlayers>
    {
        internal const float MaxHealth = 100f;
        private const float RespawnDelay = 4f;

        private static readonly List<Ghost> ghosts = new();
        private static readonly HashSet<string> DisabledBehaviours = new(StringComparer.Ordinal)
        {
            "HandLink", "PhotonVoiceView", "Speaker", "VRRigSerializer", "NetworkView", "LoudSpeakerNetwork",
            "LCKSocialCameraFollower", "GorillaSpeakerLoudness", "GorillaMouthFlap"
        };
        private static readonly FieldInfo RigTemplateField =
            typeof(VRRigCache).GetField("rigTemplate", BindingFlags.Instance | BindingFlags.NonPublic);

        private string blockedReason;
        private object lastMap;
        private float respawnAllAt = -1;
        private NavMeshTriangulation? navigation;

        internal static IReadOnlyList<Ghost> All => ghosts;
        internal static int Count => ghosts.Count;

        internal static NetPlayer FindPlayer(string userId)
        {
            return FindGhost(userId)?.Player;
        }

        internal static Ghost FindGhost(string userId) => string.IsNullOrEmpty(userId) ? null :
            ghosts.Find(ghost => ghost.Player.UserId == userId);

        internal static bool TryDamageLocal(string userId, float damage, string source)
        {
            var ghost = FindGhost(userId);
            if (ghost == null) return false;
            Damage(ghost, damage, source);
            return true;
        }

        internal static bool TryPoisonLocal(string userId, float floor, string source)
        {
            var ghost = FindGhost(userId);
            if (ghost == null) return false;
            Damage(ghost, ghost.Health - floor, source);
            return true;
        }

        internal static void ReceiveHostModePacket(string[] packet)
        {
            foreach (var ghost in ghosts) GhostRounds.Receive(ghost, packet);
        }

        internal static Vector3? HeadPosition(string userId)
        {
            foreach (var ghost in ghosts)
                if (ghost.Player.UserId == userId)
                    return !ghost.Dead && !ghost.Match.WaitingInLobby && ghost.Rig && ghost.Rig.gameObject.activeSelf && ghost.Rig.headMesh
                        ? ghost.Rig.headMesh.transform.position : null;
            return null;
        }

        internal static void AppendRigs(List<VRRig> rigs)
        {
            foreach (var ghost in ghosts)
                if (!ghost.Match.WaitingInLobby && ghost.Rig && ghost.Rig.gameObject.activeSelf) rigs.Add(ghost.Rig);
        }

        internal static void SettingsChanged() => _ = Instance;

        protected override void Awake()
        {
            base.Awake();
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            RemoveAll();
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode) => ScheduleRespawn();

        private void ScheduleRespawn()
        {
            navigation = null;
            respawnAllAt = Time.time + 1.5f;
        }

        private void Update()
        {
            int wanted = GhostCount();
            string reason = wanted > 0 ? Blocked() : null;
            if (reason != blockedReason)
            {
                blockedReason = reason;
                if (reason != null) Log($"Ghost players are off: {reason}.");
            }
            if (reason != null) wanted = 0;

            while (ghosts.Count > wanted) Remove(ghosts[ghosts.Count - 1]);
            while (ghosts.Count < wanted && Spawn(ghosts.Count) is { } ghost) ghosts.Add(ghost);
            if (ghosts.Count == 0) return;

            var map = MapManager.Instance?.CurrentMap;
            if (!ReferenceEquals(map, lastMap))
            {
                lastMap = map;
                ScheduleRespawn();
            }
            if (respawnAllAt > 0 && Time.time >= respawnAllAt)
            {
                respawnAllAt = -1;
                foreach (var ghost in ghosts)
                    if (!ghost.Match.Positioned && GhostRounds.MayRespawn(ghost)) Respawn(ghost);
            }

            string room = NetworkSystem.Instance?.RoomName;
            foreach (var ghost in ghosts)
            {
                ghost.Socket.Tick(room);
                while (ghost.Socket.TryRead(out var message)) Receive(ghost, message);
                GhostRounds.Tick(ghost);
                if (ghost.Dead && Time.time >= ghost.RespawnAt)
                {
                    if (GhostRounds.MayRespawn(ghost)) Respawn(ghost);
                    else ghost.Match.HeldDown = true;
                }
                if (ghost.Match.Session == null && !ghost.Dead && !ghost.Match.WaitingInLobby)
                    GhostInstincts.Tick(ghost);
            }
        }

        internal static void AddGhost()
        {
            GConsole.gphys_ghosts.SetValue("1");
            GConsole.gphys_ghost_count.SetValue((GhostCount() + 1).ToString());
        }

        internal static void RemoveAllGhosts() => GConsole.gphys_ghost_count.SetValue("0");

        private static int GhostCount() =>
            GConsole.gphys_ghosts.GetBool() ? Mathf.Max(0, GConsole.gphys_ghost_count.GetInt()) : 0;

        private static string Blocked()
        {
            var network = NetworkSystem.Instance;
            if (network == null || !network.InRoom) return "you are not in a lobby";
            if (!VRRigCache.Instance || RigTemplateField == null) return "the rig template is unavailable";
            return null;
        }

        private Ghost Spawn(int index)
        {
            try
            {
                var template = RigTemplateField.GetValue(VRRigCache.Instance) as GameObject;
                if (!template) { blockedReason = "the rig template is unavailable"; return null; }
                bool wasActive = template.activeSelf;
                if (wasActive) template.SetActive(false);
                var body = Instantiate(template);
                if (wasActive) template.SetActive(true);
                body.name = $"GPhys Ghost {index + 1}";

                var rig = body.GetComponent<VRRig>();
                var container = body.GetComponent<RigContainer>();
                if (!rig || !container) { Destroy(body); return null; }
                rig.enabled = false;
                foreach (var behaviour in body.GetComponentsInChildren<Behaviour>(true))
                    if (behaviour && DisabledBehaviours.Contains(behaviour.GetType().Name)) behaviour.enabled = false;
                int tagLayer = (int)UnityLayer.GorillaTagCollider;
                foreach (var collider in body.GetComponentsInChildren<Collider>(true))
                    if (collider.gameObject.layer == tagLayer) collider.gameObject.layer = 0;

                body.transform.SetParent(null, false);
                DontDestroyOnLoad(body);
                rig.BuildInitialize();
                string id = NewUserId();
                var player = new GhostNetPlayer(id, $"GHOST {index + 1}", -100 - index);
                container.Creator = player;
                var motion = body.AddComponent<GhostMotion>();
                motion.Initialize(rig, index);
                GhostMotion.AddDamageHitbox(body.transform);
                body.SetActive(true);
                if (rig.bodyRenderer) rig.bodyRenderer.SetDefaults();
                rig.ReactivateAllRenderers();

                var color = Color.HSVToRGB(Random.value, .55f + Random.value * .35f, .75f + Random.value * .25f);
                rig.InitializeNoobMaterialLocal(color.r, color.g, color.b);
                rig.playerNameVisible = player.NickName;
                rig.SetNameTagText(player.NickName);

                var ghost = new Ghost
                {
                    Rig = rig, Player = player, Health = MaxHealth, Socket = new GhostSocket(id),
                    Motion = motion
                };
                Place(ghost);
                Log($"Spawned {player.NickName} ({id}).");
                return ghost;
            }
            catch (Exception error)
            {
                GPhys.Log.Exception(error);
                blockedReason = "a ghost failed to spawn (see the log)";
                return null;
            }
        }

        private static string NewUserId()
        {
            var bytes = Guid.NewGuid().ToByteArray();
            var text = new StringBuilder("6057");
            for (int i = 0; i < 6; i++) text.Append(bytes[i].ToString("X2"));
            return text.ToString();
        }

        private void Remove(Ghost ghost)
        {
            ghosts.Remove(ghost);
            ghost.Socket.Dispose();
            if (!ghost.Rig) return;
            var authenticator = GorillaNetworking.PlayFabAuthenticator.instance;
            if (authenticator) authenticator.OnSafetyUpdate -= ghost.Rig.UpdateNameSafeAccount;
            Destroy(ghost.Rig.gameObject);
        }

        private void RemoveAll()
        {
            while (ghosts.Count > 0) Remove(ghosts[ghosts.Count - 1]);
        }

        internal void RespawnNow(Ghost ghost) => Respawn(ghost);

        internal void SendToLobby(Ghost ghost, Vector3 spawn)
        {
            if (!ghost.Rig || !ghost.Motion) return;
            ghost.Match.WaitingInLobby = true;
            GorillaGibber.Deactivate(ghost.Rig, broadcast: false);
            ghost.Rig.gameObject.SetActive(true);
            ghost.Rig.SetNameTagText(ghost.Player.NickName);
            Vector3 ground = Physics.Raycast(spawn + Vector3.up, Vector3.down, out var hit, 8f, ~0, QueryTriggerInteraction.Ignore)
                ? hit.point : spawn - Vector3.up * .7f;
            ghost.Motion.PlaceAt(ground, ghost.Rig.transform.eulerAngles.y, navigate: false);
        }

        private void Respawn(Ghost ghost)
        {
            ghost.Match.HeldDown = false;
            ghost.Dead = false;
            ghost.Health = MaxHealth;
            if (!ghost.Rig) return;
            GorillaGibber.Deactivate(ghost.Rig, broadcast: false);
            ghost.Rig.gameObject.SetActive(true);
            ghost.Rig.SetNameTagText(ghost.Player.NickName);
            Place(ghost);
        }

        private void Place(Ghost ghost)
        {
            if (!ghost.Motion) return;
            var spawn = GhostRounds.SpawnPoint(ghost);
            var ground = !spawn.HasValue ? PickGround() :
                NavMesh.SamplePosition(spawn.Value, out var floor, 2f, GhostMotion.GroundNavigation)
                    ? floor.position : Ground(spawn.Value);
            ghost.Motion.PlaceAt(ground, Random.Range(0f, 360f));
        }

        private Vector3 PickGround()
        {
            if (MapManager.Instance?.CurrentMap is MonsterArena)
                return Ground(MonsterArena.SurvivorSpawn(Random.Range(0, MonsterMapData.SurvivorSlots)) + Random.insideUnitSphere * .4f);
            var mesh = navigation ?? NavMesh.CalculateTriangulation();
            if (mesh.indices is { Length: >= 3 }) navigation = mesh;
            if (GhostMotion.TryRandomNavPoint(mesh, out var hit)) return hit.position;
            var origin = GorillaTagger.Instance ? GorillaTagger.Instance.transform.position : Vector3.zero;
            var offset = Random.insideUnitCircle.normalized * Random.Range(2f, 6f);
            return Ground(origin + new Vector3(offset.x, 1f, offset.y));
        }

        private static Vector3 Ground(Vector3 point) =>
            Physics.Raycast(point + Vector3.up, Vector3.down, out var hit, 8f, ~0, QueryTriggerInteraction.Ignore) ? hit.point : point;

        private static void Receive(Ghost ghost, string message)
        {
            var args = message.Split("[/]");
            if (args[0] == "gphysmode")
            {
                if (GameModeManager.Instance?.HostsLocalMonsterRound != true)
                    GhostRounds.Receive(ghost, args);
                return;
            }
            if (args.Length >= 3 && args[0] == "harmplayer" && args[1] == ghost.Player.UserId &&
                float.TryParse(args[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float damage))
                Damage(ghost, damage, args.Length > 3 ? args[3] : "unknown");
            else if (args.Length == 6 && args[0] == "gphyspossess" && args[4] == "hit")
            {
                var data = args[5].Split(';');
                if (data.Length == 5 && data[0] == ghost.Player.UserId && data[3] == "0" &&
                    float.TryParse(data[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float hit))
                    Damage(ghost, hit, "possessed NPC");
            }
        }

        internal static void Damage(Ghost ghost, float damage, string source, Action<bool> onDamage = null)
        {
            if (!ghost.CanTakeDamage || !(damage > 0f) || float.IsInfinity(damage)) return;
            ghost.Health = Mathf.Max(0f, ghost.Health - Mathf.Min(damage, 500f));
            ghost.Match.LastHitAt = Time.unscaledTime;
            Log($"{ghost.Player.NickName} took {damage:0.#} from {source} ({ghost.Health:0} left).");
            onDamage?.Invoke(ghost.Health <= 0f);
            if (ghost.Health > 0f)
            {
                ghost.Rig.SetNameTagText($"{ghost.Player.NickName} {ghost.Health:0}");
                if (ghost.Motion) ghost.Motion.Flinch();
                return;
            }
            ghost.Dead = true;
            ghost.RespawnAt = Time.time + RespawnDelay;
            try { GorillaGibber.DropGhostCorpse(ghost.Rig); }
            finally { ghost.Rig.gameObject.SetActive(false); }
            Log(GhostRounds.MayRespawn(ghost) ? $"{ghost.Player.NickName} died; respawning in {RespawnDelay:0} s." :
                $"{ghost.Player.NickName} died; returning to the lobby.");
        }

        private static void Log(string message)
        {
            GPhys.Log.Info("[GPhys Ghosts] " + message);
            if (GConsole.Instance) GConsole.Instance.Log(message);
        }

        internal sealed class Ghost
        {
            internal VRRig Rig;
            internal GhostNetPlayer Player;
            internal GhostSocket Socket;
            internal GhostMotion Motion;
            internal readonly GhostMatch Match = new();
            internal float Health, RespawnAt;
            internal bool Dead;
            internal bool CanTakeDamage => !Dead && !Match.WaitingInLobby && Rig && Rig.gameObject.activeInHierarchy;
        }
    }

    internal sealed class GhostNetPlayer : NetPlayer
    {
        private readonly string userId, name;
        private readonly int actor;

        internal GhostNetPlayer(string userId, string name, int actor)
        {
            this.userId = userId;
            this.name = name;
            this.actor = actor;
        }

        public override bool IsValid => true;
        public override int ActorNumber => actor;
        public override string UserId => userId;
        public override string MothershipId { get; protected set; } = string.Empty;
        public override string Platform { get; protected set; } = "GHOST";
        public override bool IsMasterClient => false;
        public override bool IsLocal => false;
        public override bool IsNull => false;
        public override string NickName => name;
        public override string DefaultName => name;
        public override bool InRoom => false;
        public override bool Equals(NetPlayer myPlayer, NetPlayer other) => ReferenceEquals(myPlayer, other);
    }

    internal sealed class GhostSocket : IDisposable
    {
        private readonly string user;
        private readonly CancellationTokenSource lifetime = new();
        private readonly ConcurrentQueue<string> inbox = new();
        private ClientWebSocket socket;
        private string channel;
        private DateTime nextAttempt;
        private volatile bool connecting, joined;
        private readonly SemaphoreSlim sendGate = new(1, 1);
        private int pendingSends;

        internal GhostSocket(string user) => this.user = user;

        internal void Tick(string room)
        {
            if (room != channel)
            {
                channel = room;
                Close();
                nextAttempt = DateTime.MinValue;
            }
            if (channel == null || connecting || socket?.State == WebSocketState.Open || DateTime.UtcNow < nextAttempt) return;
            _ = Connect(channel);
        }

        internal bool TryRead(out string message) => inbox.TryDequeue(out message);

        internal void Send(string message)
        {
            var target = socket;
            if (!joined || target?.State != WebSocketState.Open || pendingSends > 64) return;
            Interlocked.Increment(ref pendingSends);
            _ = SendAsync(target, message);
        }

        private async Task SendAsync(ClientWebSocket target, string message)
        {
            await sendGate.WaitAsync();
            try
            {
                if (target.State == WebSocketState.Open && !lifetime.IsCancellationRequested)
                    await target.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(message)), WebSocketMessageType.Text, true, lifetime.Token);
            }
            catch (Exception swallowed) { Log.Chatty($"GhostSocket.SendAsync shrugged off {swallowed.GetType().Name}: {swallowed.Message}"); }
            finally
            {
                sendGate.Release();
                Interlocked.Decrement(ref pendingSends);
            }
        }

        private async Task Connect(string room)
        {
            connecting = true;
            nextAttempt = DateTime.UtcNow.AddSeconds(3);
            try
            {
                Close();
                var created = new ClientWebSocket();
                socket = created;
                await created.ConnectAsync(new Uri(GPhysNetworkWS.ServerUrl), lifetime.Token);
                var join = Encoding.UTF8.GetBytes("connect;" + room);
                await sendGate.WaitAsync();
                try { await created.SendAsync(new ArraySegment<byte>(join), WebSocketMessageType.Text, true, lifetime.Token); }
                finally { sendGate.Release(); }
                joined = true;
                Log.Info($"[GPhys Ghosts] {user} joined the GPhys channel for {room}.");
                _ = ReceiveLoop(created);
            }
            catch (Exception error)
            {
                if (!lifetime.IsCancellationRequested) Log.Warn($"[GPhys Ghosts] {user} could not connect: {error.Message}");
            }
            finally
            {
                connecting = false;
            }
        }

        private async Task ReceiveLoop(ClientWebSocket from)
        {
            var buffer = new byte[4096];
            using var message = new MemoryStream();
            try
            {
                while (from.State == WebSocketState.Open)
                {
                    var result = await from.ReceiveAsync(new ArraySegment<byte>(buffer), lifetime.Token);
                    if (result.MessageType == WebSocketMessageType.Close) break;
                    message.Write(buffer, 0, result.Count);
                    if (message.Length > 4 * 1024 * 1024) { from.Abort(); break; }
                    if (!result.EndOfMessage) continue;
                    if (result.MessageType == WebSocketMessageType.Text && inbox.Count < 512)
                        inbox.Enqueue(Encoding.UTF8.GetString(message.GetBuffer(), 0, (int)message.Length));
                    message.SetLength(0);
                }
            }
            catch (Exception) when (lifetime.IsCancellationRequested || from != socket) { }
            catch (Exception error) { Log.Warn($"[GPhys Ghosts] {user} lost its connection: {error.Message}"); }
        }

        private void Close()
        {
            joined = false;
            var old = socket;
            socket = null;
            try { old?.Abort(); old?.Dispose(); } catch (Exception swallowed) { Log.Chatty($"GhostSocket.Close shrugged off {swallowed.GetType().Name}: {swallowed.Message}"); }
        }

        public void Dispose()
        {
            lifetime.Cancel();
            Close();
        }
    }

    internal sealed class GhostMonsterDriver : MonoBehaviour
    {
        private const float StrikeSpeed = 1.35f, StrikeCooldown = .28f, HandDamage = 15f, SwingRange = 1.6f;

        private sealed class Hand
        {
            internal readonly float Side;
            internal Hand(float side) => Side = side;
            internal NpcPossessionRig.Arm Arm;
            internal Vector3 Offset, From, To;
            internal Quaternion Wrist = Quaternion.identity, FromWrist, ToWrist;
            internal int Stage;
            internal float StageStart, StageLength, NextStrike;
            internal bool Valid;
            internal Vector3 LastRelative, LocalWrist;
        }

        private GNPC npc;
        private NavMeshAgent agent;
        private Animator animator;
        private NpcPossessionRig rig;
        private readonly Hand left = new(-1f), right = new(1f);
        private readonly RaycastHit[] hits = new RaycastHit[48];
        private Vector3 stableEye, lastTarget, target;
        private bool hasTarget, eyeReady, nextLeft;
        private float nextNetworkPose, nextNetworkAnnouncement;
        private float nextPath, nextSwing, nextAbility, reactAt, strafe, distance, headYaw, gait, seed, abilityRange;
        private int locomotionState;
        private Transform targetBody;
        private bool hasArms;

        private void Start()
        {
            npc = GetComponent<GNPC>();
            agent = npc ? npc.PossessedAgent : null;
            if (!npc) { Destroy(this); return; }
            npc.ExternalDriver = this;
            npc.currentTargetLookAt = Vector3.zero;
            if (agent) agent.updateRotation = false;
            animator = npc.GetComponentInChildren<Animator>(true);
            if (animator)
            {
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }
            rig = new NpcPossessionRig(npc.transform, animator);
            left.Arm = rig.Left;
            right.Arm = rig.Right;
            abilityRange = npc.GetType().Name switch
            {
                "BabyVoltigore" => 2.4f,
                "RetroHeadcrab" => 5.5f,
                "RetroHoundeye" => 4f,
                _ => 22f
            };
            hasArms = left.Arm != null && right.Arm != null &&
                npc.GetType().Name is not ("RetroHeadcrab" or "RetroHoundeye" or "RetroBullsquid" or "Hunter");
            headYaw = npc.transform.eulerAngles.y;
            strafe = Random.value < .5f ? -1f : 1f;
            seed = Random.value * 100f;
            left.Offset = Guard(left, 0f);
            right.Offset = Guard(right, 0f);
            npc.OnPossessed();
        }

        private void OnDestroy()
        {
            if (!npc || npc.ExternalDriver != this) return;
            npc.ExternalDriver = null;
            PhysNetworking.EndPossession(npc);
            if (!npc.IsDead) npc.OnPossessionEnded();
        }

        private void Update()
        {
            if (!npc || npc.IsDead) return;
            if (BeTheMonster.Active is { } match && !match.AllowsGhostMonsterAttacks(npc)) { Halt(); return; }
            hasTarget = Closest(out target);
            if (!hasTarget) { Halt(); return; }
            float now = Time.time, dt = Time.deltaTime;
            var toTarget = target - npc.transform.position;
            var flat = new Vector3(toTarget.x, 0, toTarget.z);
            distance = flat.magnitude;

            if (flat.sqrMagnitude > .01f)
            {
                float want = Quaternion.LookRotation(flat).eulerAngles.y + (Mathf.PerlinNoise(seed, now * .7f) - .5f) * 24f;
                headYaw = Mathf.MoveTowardsAngle(headYaw, want, 900f * dt);
            }
            npc.transform.rotation = Quaternion.RotateTowards(npc.transform.rotation, Quaternion.Euler(0, headYaw, 0), 450f * dt);

            bool locked = npc.PossessedMovementLocked;
            if (!agent) agent = npc.PossessedAgent;
            bool onNavMesh = agent && agent.isActiveAndEnabled && agent.isOnNavMesh;
            bool running = distance > 4f;
            if (onNavMesh)
            {
                agent.isStopped = locked;
                agent.speed = npc.PossessedGroundSpeed(running ? 4f : 2f, running);
                if (!locked && (now >= nextPath || (target - lastTarget).sqrMagnitude > 1f))
                {
                    nextPath = now + .2f;
                    lastTarget = target;
                    var side = Vector3.Cross(Vector3.up, flat.normalized) * (distance < 3f ? strafe * .5f : 0f);
                    var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
                    if (NavMesh.SamplePosition(target - flat.normalized * .5f + side, out var floor, 3f, filter))
                        agent.SetDestination(floor.position);
                }
            }
            var velocity = onNavMesh ? agent.velocity : Vector3.zero;
            gait += velocity.magnitude * dt * 3.2f;
            npc.UpdatePossessedMotion(npc.transform.InverseTransformDirection(velocity) / Mathf.Max(.01f, onNavMesh ? agent.speed : 1f));
            if (!locked && !npc.UsesNativePossessedGait)
                NpcPossession.PlayLocomotion(animator, velocity.sqrMagnitude > .01f, running, ref locomotionState);

            if (!locked && now >= nextAbility && distance <= abilityRange)
            {
                var aim = (target - npc.EyePosition()).normalized;
                nextAbility = now + Mathf.Max(.22f, npc.PossessedAttackInterval);
                if (AimVictim(aim, abilityRange + 1f))
                {
                    if (distance > 2.2f || Random.value < .45f || !npc.UsePossessedSecondary(aim))
                        npc.UsePossessedAbility(aim, false);
                }
            }

            if (hasArms && distance < SwingRange)
            {
                if (reactAt <= 0f) reactAt = now + Random.Range(.12f, .3f);
                if (now >= reactAt && now >= nextSwing) Swing(now);
            }
            else reactAt = 0f;

            Advance(left, now);
            Advance(right, now);
        }

        internal Transform AimVictim(Vector3 aim, float range)
        {
            if (!targetBody) return null;
            Vector3 toTarget = target - npc.EyePosition();
            float distance = toTarget.magnitude;
            Vector3 direction = toTarget.normalized;
            if (distance > range || Vector3.Dot(aim.normalized, direction) < .7f) return null;
            if (!Sweep(npc.EyePosition(), direction, distance, .03f, out var hit) ||
                hit.collider.transform.IsChildOf(targetBody) ||
                hit.collider.GetComponentInParent<VRRig>() is { } rigTarget && targetBody.IsChildOf(rigTarget.transform) ||
                GPhys.Types.Maps.GoldSrc.GameBindings.IsPlayer(hit.collider.gameObject) &&
                    targetBody == GNPC.GlobalGorillaTransform)
                return targetBody;
            return null;
        }

        private void Swing(float now)
        {
            var first = nextLeft ? left : right;
            nextLeft = !nextLeft;
            float windUp = Random.Range(.18f, .3f);
            StartSwing(first, now, windUp);
            if (Random.value < .2f) StartSwing(first == left ? right : left, now + .02f, windUp + Random.Range(.05f, .12f));
            nextSwing = now + windUp + Random.Range(.3f, .6f);
            if (Random.value < .3f) strafe = -strafe;
        }

        private void StartSwing(Hand hand, float now, float windUp)
        {
            if (hand.Stage is 1 or 2) return;
            hand.Stage = 1;
            hand.StageStart = now;
            hand.StageLength = windUp;
            hand.From = hand.Offset;
            hand.FromWrist = hand.Wrist;
            hand.To = new Vector3(hand.Side * .34f, .06f + Random.Range(-.04f, .08f), .02f);
            hand.ToWrist = Quaternion.Euler(-55f, hand.Side * 20f, hand.Side * -35f);
        }

        private void Advance(Hand hand, float now)
        {
            if (hand.Stage == 0 || now - hand.StageStart < hand.StageLength) return;
            hand.StageStart = now;
            hand.From = hand.To;
            hand.FromWrist = hand.ToWrist;
            switch (hand.Stage)
            {
                case 1:
                    hand.Stage = 2;
                    hand.StageLength = Random.Range(.1f, .14f);
                    hand.To = AimOffset(target) + new Vector3(-hand.Side * .18f, -.16f, .14f);
                    hand.ToWrist = Quaternion.Euler(45f, -hand.Side * 25f, hand.Side * 40f);
                    break;
                case 2:
                    hand.Stage = 3;
                    hand.StageLength = Random.Range(.25f, .4f);
                    hand.To = Guard(hand, now + hand.StageLength);
                    hand.ToWrist = Quaternion.identity;
                    break;
                default:
                    hand.Stage = 0;
                    break;
            }
        }

        private void LateUpdate()
        {
            if (!npc || npc.IsDead) return;
            if (BeTheMonster.Active is { } mode && !mode.AllowsGhostMonsterAttacks(npc)) return;
            if (hasArms && hasTarget) DriveArms(Time.time);
            float now = Time.unscaledTime;
            if (!PhysNetworking.CanPublishPossession || now < nextNetworkPose) return;
            nextNetworkPose = now + .05f;
            bool announce = now >= nextNetworkAnnouncement;
            if (announce) nextNetworkAnnouncement = now + 2f;
            PhysNetworking.PublishPossession(npc, rig, animator, hasArms, announce);
        }

        private void DriveArms(float now)
        {
            if (!eyeReady)
            {
                var eye = rig.Head ? rig.Head.position + npc.transform.forward * .2f : npc.EyePosition();
                stableEye = npc.transform.InverseTransformPoint(eye);
                eyeReady = true;
            }
            var eyeWorld = npc.transform.TransformPoint(stableEye);
            var facing = Quaternion.Euler(0, headYaw, 0);
            PoseHand(left, now);
            PoseHand(right, now);
            DriveHand(left, eyeWorld, facing, now);
            DriveHand(right, eyeWorld, facing, now);
        }

        private void PoseHand(Hand hand, float now)
        {
            if (hand.Stage == 0)
            {
                hand.Offset = Guard(hand, now);
                hand.Wrist = Quaternion.Slerp(hand.Wrist, Quaternion.identity, .2f);
                return;
            }
            float u = Mathf.Clamp01((now - hand.StageStart) / Mathf.Max(.01f, hand.StageLength));
            float k = hand.Stage == 2 ? u * u * (3f - 2f * u) : Mathf.SmoothStep(0f, 1f, u);
            var to = hand.Stage == 3 ? Guard(hand, now) : hand.To;
            hand.Offset = Vector3.Lerp(hand.From, to, k);
            hand.Wrist = Quaternion.Slerp(hand.FromWrist, hand.ToWrist, k);
        }

        private Vector3 Guard(Hand hand, float now)
        {
            float step = Mathf.Sin(gait + (hand.Side > 0 ? Mathf.PI : 0f));
            var noise = new Vector3(Mathf.PerlinNoise(seed + hand.Side * 7f, now * 1.3f) - .5f,
                Mathf.PerlinNoise(seed + 3f, now * 1.1f + hand.Side) - .5f, Mathf.PerlinNoise(seed + 5f, now * .9f - hand.Side) - .5f) * .05f;
            var guard = new Vector3(hand.Side * .2f, -.28f + Mathf.Abs(step) * .04f, .3f + step * .06f) + noise;
            if (!hasTarget || distance > 4f) return guard;
            return Vector3.Lerp(guard, AimOffset(target) * .5f + new Vector3(hand.Side * .15f, -.1f, 0f), Mathf.InverseLerp(4f, 1f, distance) * .4f);
        }

        private Vector3 AimOffset(Vector3 point)
        {
            var arm = right.Arm ?? left.Arm;
            float scale = Mathf.Max(.05f, arm.Reach / .65f);
            var offset = Quaternion.Inverse(Quaternion.Euler(0, headYaw, 0)) * (point - npc.transform.TransformPoint(stableEye)) / scale;
            return Vector3.ClampMagnitude(offset, .75f);
        }

        private void DriveHand(Hand hand, Vector3 eye, Quaternion facing, float now)
        {
            var relative = facing * hand.Offset;
            var previous = npc.transform.TransformPoint(hand.LocalWrist);
            hand.Arm.Drive(hand.Offset, hand.Wrist, eye, facing);
            var swing = relative - hand.LastRelative;
            var travel = hand.Arm.Position - previous;
            float dt = Time.deltaTime;
            if (hand.Valid && now >= hand.NextStrike && dt > 0f && swing.magnitude / dt >= StrikeSpeed &&
                travel.sqrMagnitude > .0001f && Vector3.Dot(swing, travel) > 0f &&
                Sweep(previous, travel.normalized, travel.magnitude, .10f, out var hit) && Strike(hit, travel.normalized))
                hand.NextStrike = now + StrikeCooldown;
            hand.Valid = true;
            hand.LastRelative = relative;
            hand.LocalWrist = npc.transform.InverseTransformPoint(hand.Arm.Position);
        }

        private bool Strike(RaycastHit hit, Vector3 direction)
        {
            var victim = hit.collider.GetComponentInParent<GPhys.Abstracts.GNPC>();
            if (victim)
            {
                if (victim.IsDead || victim == npc) return false;
                npc.HitWithPossessedMelee(victim, hit.point, direction);
                return true;
            }
            return GPhys.Types.Objects.RetroPlayerTargets.DamageHit(hit.collider, HandDamage, GTHealth.DamageType.Slash, npc.name, npc);
        }

        private bool Sweep(Vector3 start, Vector3 direction, float length, float extent, out RaycastHit nearest)
        {
            nearest = default;
            float depth = float.PositiveInfinity;
            int count = Physics.SphereCastNonAlloc(start, extent, direction, hits, length, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
            for (int i = 0; i < count; i++)
            {
                var hit = hits[i];
                if (hit.distance >= depth || !GPhys.Types.Objects.RetroPlayerTargets.IsAttackCollider(hit.collider) ||
                    hit.collider.transform.IsChildOf(npc.transform)) continue;
                nearest = hit;
                depth = hit.distance;
            }
            return nearest.collider;
        }

        private void Halt()
        {
            if (agent && agent.isActiveAndEnabled && agent.isOnNavMesh) agent.isStopped = true;
        }

        private bool Closest(out Vector3 found)
        {
            float best = float.MaxValue;
            Vector3 point = default;
            Transform body = null;
            var here = npc.transform.position;
            void Consider(Vector3 candidate, Transform victim)
            {
                float d = (candidate - here).sqrMagnitude;
                if (victim && d < best) { best = d; point = candidate; body = victim; }
            }
            var mode = BeTheMonster.Active;
            if (mode?.LocalWaiting != true && GorillaTagger.Instance &&
                (!GTHealth.Instance || GTHealth.Instance.currentHealth > 0f))
                Consider(GorillaTagger.Instance.bodyCollider.bounds.center, GNPC.GlobalGorillaTransform);
            var players = GlobalPlayerManager.Instance;
            if (players != null)
                foreach (var other in players.ActiveRigs)
                    if (other && !other.isLocal && other.gameObject.activeInHierarchy && other.headMesh &&
                        (mode == null || mode.CanTarget(other.Creator?.UserId)))
                        Consider(other.headMesh.transform.position, other.headMesh.transform);
            targetBody = body;
            found = point;
            return best < float.MaxValue;
        }
    }

    internal sealed class GhostMatch
    {
        internal string Mode, Session;
        internal float LastState, NextReady, NextEvent, NextSpawn, NextEscape, NextWander, DangerUntil, SeparateUntil, GroupUntil,
            NextShot, ReloadUntil, HideUntil, LastHitAt;
        internal int Ammo;
        internal GhostPlayers.Ghost Partner;
        internal Vector3 LastDanger;
        internal GNPC Threat;
        internal BeTheMonster.Round Round;
        internal CaptureTheFlag.State Flags;
        internal int PendingVote = -1, Team;
        internal GNPC Monster;
        internal string MonsterId, MonsterSpawnBlock;
        internal CaptureTheFlagArena FlagArena;
        internal bool Positioned, HeldDown, Fleeing, Hidden, WaitingInLobby;
    }

    internal static class GhostRounds
    {
        private const string MonsterMode = "BETHEMONSTER", FlagMode = "CTF";

        [Serializable] private sealed class EventPayload { public string[] Fields; }

        internal static void Receive(GhostPlayers.Ghost ghost, string[] packet)
        {
            if (packet.Length != 7 || packet[1] != NetworkSystem.Instance?.RoomName || packet[2] == ghost.Player.UserId) return;
            var match = ghost.Match;
            string mode = packet[3], session = packet[4], action = packet[5], data = packet[6];
            if (mode is not (MonsterMode or FlagMode)) return;
            if (action == "end" && session == match.Session) { Leave(ghost); return; }
            if (action != "state") return;
            var fields = data.Split(new[] { ':' }, 3);
            if (fields.Length != 3) return;
            BeTheMonster.Round round = null;
            CaptureTheFlag.State flags = null;
            try
            {
                string json = Encoding.UTF8.GetString(Convert.FromBase64String(fields[2]));
                if (mode == MonsterMode)
                {
                    round = JsonUtility.FromJson<BeTheMonster.Round>(json);
                    if (round?.Members == null) return;
                }
                else
                {
                    flags = JsonUtility.FromJson<CaptureTheFlag.State>(json);
                    if (flags?.Players == null || flags.Red == null || flags.Blue == null) return;
                }
            }
            catch (Exception error) when (error is FormatException or ArgumentException) { return; }
            if (match.Session != session || match.Mode != mode)
            {
                Leave(ghost);
                match.Mode = mode;
                match.Session = session;
            }
            match.Round = round;
            match.Flags = flags;
            match.LastState = Time.unscaledTime;
        }

        internal static void Tick(GhostPlayers.Ghost ghost)
        {
            var match = ghost.Match;
            if (match.Session == null) return;
            float now = Time.unscaledTime;
            if (now - match.LastState > 8f) { Leave(ghost); return; }
            if (match.Mode == MonsterMode) TickMonster(ghost, match, now);
            else TickFlags(ghost, match, now);
        }

        internal static bool MayRespawn(GhostPlayers.Ghost ghost)
        {
            var match = ghost.Match;
            if (match.WaitingInLobby) return false;
            if (match.Session == null || match.Mode != MonsterMode || match.Round == null) return true;
            if (match.Round.Phase is not (BeTheMonster.Phase.ChooseMonster or BeTheMonster.Phase.Hunt)) return true;
            var me = Member(ghost);
            return me == null || me.Alive && match.Round.Monster != ghost.Player.UserId &&
                (match.Round.Phase != BeTheMonster.Phase.Hunt || !ghost.Dead);
        }

        internal static Vector3? SpawnPoint(GhostPlayers.Ghost ghost)
        {
            var match = ghost.Match;
            if (match.Session != null && match.Mode == FlagMode && match.Team != 0 && MapManager.Instance?.CurrentMap is CaptureTheFlagArena)
                return CaptureTheFlagArena.TeamSpawn(match.Team) + new Vector3(0, 0, Random.Range(-3f, 3f));
            if (match.Session != null && match.Mode == MonsterMode && match.Round?.Members is { } members &&
                MapManager.Instance?.CurrentMap is MonsterArena)
            {
                int index = members.FindIndex(member => member.Id == ghost.Player.UserId);
                if (index >= 0) return MonsterArena.SurvivorSpawn(index);
            }
            return null;
        }

        private static BeTheMonster.Member Member(GhostPlayers.Ghost ghost) =>
            ghost.Match.Round?.Members?.Find(member => member.Id == ghost.Player.UserId);

        internal static string PrepareHostedMonster(GhostPlayers.Ghost ghost, string session, BeTheMonster.Round round, float now)
        {
            var match = ghost.Match;
            if (match.Session != session || match.Mode != MonsterMode)
            {
                Leave(ghost);
                match.Mode = MonsterMode;
                match.Session = session;
            }
            match.Round = round;
            match.LastState = now;
            return EnsureMonster(ghost, now);
        }

        private static void TickMonster(GhostPlayers.Ghost ghost, GhostMatch match, float now)
        {
            var round = match.Round;
            if (round == null) return;
            string id = ghost.Player.UserId;
            var me = Member(ghost);
            bool inRound = round.Phase is BeTheMonster.Phase.ChooseMonster or BeTheMonster.Phase.Hunt;
            bool isMonster = inRound && round.Monster == id;
            var arenaType = BeTheMonster.ArenaType(round.Map);
            bool arenaReady = arenaType != null && MapManager.Instance?.CanChangeMap == true &&
                MapManager.Instance.CurrentMap?.GetType() == arenaType;

            bool ready = arenaReady && !match.WaitingInLobby && me is not { Alive: false } &&
                (isMonster ? match.Monster && !match.Monster.IsDead : !ghost.Dead && match.Positioned && ghost.Motion && ghost.Motion.OnNavigation);
            if (now >= match.NextReady)
            {
                match.NextReady = now + .25f;
                Send(ghost, "ready", ready ? "1" : "");
            }

            bool eliminated = me != null && (!me.Alive || ghost.Dead || isMonster && (!match.Monster || match.Monster.IsDead));
            if (me != null && (round.Phase == BeTheMonster.Phase.Results ||
                round.Phase == BeTheMonster.Phase.Hunt && eliminated))
            {
                if (round.Phase == BeTheMonster.Phase.Hunt && me.Alive && now >= match.NextEvent)
                {
                    match.NextEvent = now + .35f;
                    SendEvent(ghost, "out");
                }
                RemoveMonster(match);
                if (!match.WaitingInLobby)
                {
                    var maps = MapManager.Instance;
                    var spawn = maps?.OriginalLobbySpawn;
                    if (!spawn.HasValue && maps?.CanChangeMap == true && maps.CurrentMap == null)
                        spawn = DeathMGR.GetNormalSpawnPosition();
                    if (spawn.HasValue)
                    {
                        int index = round.Members.IndexOf(me);
                        GhostPlayers.Instance.SendToLobby(ghost, spawn.Value + new Vector3((index % 5 - 2) * .8f, 0f, 1f + index / 5 * .8f));
                    }
                }
                return;
            }

            if (!inRound)
            {
                RemoveMonster(match);
                match.Positioned = false;
                if (match.HeldDown) GhostPlayers.Instance.RespawnNow(ghost);
                if (ghost.Motion) ghost.Motion.Goal = null;
            }

            if (round.Phase == BeTheMonster.Phase.Voting && me != null)
            {
                if (match.PendingVote < 0) match.PendingVote = Random.Range(0, BeTheMonster.MapNames.Length);
                if (me.Vote != match.PendingVote && now >= match.NextEvent)
                {
                    match.NextEvent = now + .5f;
                    SendEvent(ghost, "vote", match.PendingVote.ToString());
                }
            }
            else if (round.Phase != BeTheMonster.Phase.Voting) match.PendingVote = -1;

            if (!inRound || me == null) return;
            if (!arenaReady)
            {
                if (isMonster && round.Phase == BeTheMonster.Phase.ChooseMonster)
                    ReportMonsterSpawnBlock(ghost, "arena not ready");
                return;
            }

            if (isMonster)
            {
                if (round.Phase == BeTheMonster.Phase.ChooseMonster && GameModeManager.Instance?.HostsLocalMonsterRound != true &&
                    EnsureMonster(ghost, now) is { } idForHost && round.ObjectId != idForHost && now >= match.NextEvent)
                {
                    match.NextEvent = now + .5f;
                    SendEvent(ghost, "monster", idForHost);
                }
                return;
            }

            if (!match.Positioned && !ghost.Dead)
            {
                match.Positioned = true;
                GhostPlayers.Instance.RespawnNow(ghost);
            }
            if (round.Phase == BeTheMonster.Phase.Hunt && !ghost.Dead && ghost.Motion) Survive(ghost);
        }

        private static bool FindThreat(GhostMatch match, out Transform transform, out Vector3 center)
        {
            transform = null;
            center = default;
            var round = match.Round;
            if (round.UsesChainsaw)
            {
                var rig = round.Monster == NetworkSystem.Instance?.LocalPlayer?.UserId ? VRRig.LocalRig :
                    GlobalPlayerManager.Instance?.ActiveRigs.Find(other => other && other.Creator?.UserId == round.Monster);
                if (!rig || !rig.gameObject.activeInHierarchy || !rig.headMesh) return false;
                transform = rig.transform;
                center = rig.headMesh.transform.position;
                return true;
            }

            if (!match.Threat)
            {
                match.Threat = GhostPlayers.FindGhost(round.Monster)?.Match.Monster;
                if (!match.Threat && BeTheMonster.Active is { } mode && mode.MonsterId == round.Monster)
                    match.Threat = mode.LocalMonster;
                if (!match.Threat && round.ObjectId != null)
                    match.Threat = PhysNetworking.SpawnedObjectAndIDs.FirstOrDefault(entry => entry.Value == round.ObjectId)
                        .Key?.GetComponent<GNPC>();
            }
            var npc = match.Threat;
            if (!npc || npc.IsDead || !npc.gameObject.activeInHierarchy) return false;
            transform = npc.transform;
            center = npc.WorldSpaceCenter();
            return true;
        }

        private static void Survive(GhostPlayers.Ghost ghost)
        {
            var motion = ghost.Motion;
            var match = ghost.Match;
            float now = Time.unscaledTime;
            if (now < match.NextEscape || !motion.OnNavigation) return;
            match.NextEscape = now + Random.Range(.3f, .48f);
            Transform threatT = null;
            Vector3 threatC = default;
            if (FindThreat(match, out var threat, out var center) && motion.CanSee(threat, center))
            {
                threatT = threat;
                threatC = center;
                match.LastDanger = threat.position;
                match.DangerUntil = now + 2f;
            }
            bool flee = now < match.DangerUntil;
            if (flee && motion.SharpTurn) match.SeparateUntil = now + 2f;
            if (now >= match.GroupUntil || now < match.SeparateUntil || flee != match.Fleeing)
                match.Partner = null;
            bool tryGroup = now >= match.SeparateUntil && (match.Partner != null || Random.value < (flee ? .48f : .35f));
            bool grouped = tryGroup && TryWalkWithPartner(ghost, flee, now);
            if (!grouped) match.Partner = null;
            if (flee)
            {
                if (!grouped)
                {
                    if (threatT && motion.TakeCover(threatT, threatC))
                    {
                        match.Hidden = true;
                        motion.Crouched = motion.IsShielded(threatT, threatC);
                    }
                    else if (match.Hidden)
                    {
                        motion.Goal = null;
                        motion.Crouched = true;
                    }
                    else
                    {
                        motion.Crouched = false;
                        motion.Flee(match.LastDanger, now < match.SeparateUntil ? (ghost.Player.ActorNumber % 2 == 0 ? 42f : -42f) : 0f);
                    }
                }
                motion.Speed = 5f;
            }
            else if (match.Fleeing || !motion.Goal.HasValue || motion.Arrived)
            {
                match.Hidden = false;
                motion.Crouched = false;
                if (!grouped) motion.Patrol();
                motion.Speed = 2.4f;
            }
            match.Fleeing = flee;
        }

        private static bool TryWalkWithPartner(GhostPlayers.Ghost ghost, bool fleeing, float now)
        {
            var match = ghost.Match;
            foreach (var partner in GhostPlayers.All)
            {
                var other = partner.Match;
                if (match.Partner != null && partner != match.Partner ||
                    partner.Player.ActorNumber >= ghost.Player.ActorNumber || other.Session != match.Session ||
                    !other.Positioned || partner.Dead || other.WaitingInLobby || other.Fleeing != fleeing ||
                    !partner.Motion || !partner.Motion.OnNavigation || partner.Motion.Goal is not { } goal ||
                    (partner.Motion.Ground - ghost.Motion.Ground).sqrMagnitude > 8f * 8f) continue;
                if (partner.Motion.SharpTurn)
                {
                    if (!fleeing) continue;
                    match.SeparateUntil = now + 2f;
                    return false;
                }
                var side = Vector3.Cross(Vector3.up, (goal - partner.Motion.Ground).normalized);
                if (fleeing && (goal - ghost.Match.LastDanger).sqrMagnitude <=
                    (ghost.Motion.Ground - ghost.Match.LastDanger).sqrMagnitude) continue;
                if (!ghost.Motion.TryFollow(goal + side * (ghost.Player.ActorNumber % 2 == 0 ? 1.25f : -1.25f))) continue;
                if (match.Partner != partner) match.GroupUntil = now + Random.Range(2f, 5f);
                match.Partner = partner;
                return true;
            }
            return false;
        }

        private static string EnsureMonster(GhostPlayers.Ghost ghost, float now)
        {
            var match = ghost.Match;
            if (match.Monster && !match.Monster.IsDead) return match.MonsterId;
            if (now < match.NextSpawn) return null;
            if (match.Monster) RemoveMonster(match);
            match.NextSpawn = now + 1f;
            var npc = SpawnGhostNpc(out string selection, out string failure);
            if (!npc)
            {
                ReportMonsterSpawnBlock(ghost, failure);
                return null;
            }
            npc.gameObject.AddComponent<GhostMonsterDriver>();
            match.Monster = npc;
            match.MonsterId = BeTheMonster.RegisterMonster(npc);
            match.MonsterSpawnBlock = null;
            if (ghost.Rig)
            {
                ghost.Rig.gameObject.SetActive(false);
                match.HeldDown = true;
            }
            Log.Info($"[GPhys Ghosts] {ghost.Player.NickName} is playing as {selection}.");
            return match.MonsterId;
        }

        private static readonly string[] GhostMonsters =
        {
            "Pitdrone", "Shock Trooper", "Retro Bullsquid", "Retro Headcrab", "Alien Grunt",
            "Voltigore", "Voltigore (Baby)", "Retro Houndeye", "Hunter"
        };

        private static GNPC SpawnGhostNpc(out string selection, out string failure)
        {
            selection = "Pitdrone";
            if (!BeTheMonster.TryFindMonsterFloor(out var floor))
            {
                failure = "No walkable surface was found near the monster spawn.";
                return null;
            }
            var plugin = Plugin.Instance;
            if (plugin)
            {
                int first = Random.Range(0, GhostMonsters.Length);
                for (int i = 0; i < GhostMonsters.Length; i++)
                {
                    string name = GhostMonsters[(first + i) % GhostMonsters.Length];
                    var entry = plugin.allPrefabs.Find(item => item?.Info?.NickName == name && item.Prefab && item.SpawnFunc != null);
                    if (entry == null) continue;
                    var body = entry.SpawnFunc(floor.position, Quaternion.Euler(0f, 180f, 0f));
                    if (body && body.TryGetComponent<GNPC>(out var npc))
                    {
                        BeTheMonster.PlaceMonster(npc, floor.position);
                        selection = name;
                        failure = null;
                        return npc;
                    }
                    if (body) Object.Destroy(body);
                }
            }
            return BeTheMonster.SpawnRoundPitdrone(out failure);
        }

        private static void ReportMonsterSpawnBlock(GhostPlayers.Ghost ghost, string reason)
        {
            if (ghost.Match.MonsterSpawnBlock == reason) return;
            ghost.Match.MonsterSpawnBlock = reason;
            Log.Info($"[GPhys Ghosts] {ghost.Player.NickName} cannot spawn its monster. {reason}");
        }

        private static void RemoveMonster(GhostMatch match)
        {
            if (match.Monster) Object.Destroy(match.Monster.gameObject);
            match.Monster = null;
            match.MonsterId = null;
            match.MonsterSpawnBlock = null;
            match.NextSpawn = 0;
        }

        private static void TickFlags(GhostPlayers.Ghost ghost, GhostMatch match, float now)
        {
            var flags = match.Flags;
            if (flags == null) return;
            string id = ghost.Player.UserId;
            var maps = MapManager.Instance;
            var arena = maps?.CanChangeMap == true ? maps.CurrentMap as CaptureTheFlagArena : null;
            if (now >= match.NextReady)
            {
                match.NextReady = now + .25f;
                Send(ghost, "ready", arena == null || match.FlagArena != arena || !match.Positioned || ghost.Dead ? "1" : "");
            }
            if (arena == null) return;
            int team = Array.Find(flags.Players, player => player?.Id == id)?.Team ?? 0;
            if (team != match.Team || match.FlagArena != arena)
            {
                match.Team = team;
                match.FlagArena = arena;
                match.Positioned = false;
            }
            var motion = ghost.Motion;
            if (team == 0 || !motion || !ghost.Rig) return;
            if (ghost.Dead) return;
            if (!match.Positioned)
            {
                GhostPlayers.Instance.RespawnNow(ghost);
                match.Positioned = true;
                Log.Info($"[GPhys Ghosts] {ghost.Player.NickName} joined CTF on {(team == 1 ? "red" : "blue")} team.");
                return;
            }
            if (motion.Ground.y < -3f) { GhostPlayers.Instance.RespawnNow(ghost); return; }

            var own = team == 1 ? flags.Red : flags.Blue;
            var enemy = team == 1 ? flags.Blue : flags.Red;
            var home = team == 1 ? CaptureTheFlag.RedBase : CaptureTheFlag.BlueBase;
            motion.Speed = 3.6f;
            if (flags.Winner != 0) motion.Goal = null;
            else if (enemy.Carrier == id) motion.Goal = home;
            else if (own.Dropped) motion.Goal = own.Position;
            else if (string.IsNullOrEmpty(enemy.Carrier)) motion.Goal = enemy.Position;
            else motion.Goal = home + new Vector3(team == 1 ? 6f : -6f, 0, 0);
        }

        private static void Leave(GhostPlayers.Ghost ghost)
        {
            var match = ghost.Match;
            bool returnGhost = match.HeldDown || match.WaitingInLobby;
            RemoveMonster(match);
            match.Session = match.Mode = null;
            match.Round = null;
            match.Flags = null;
            match.Team = 0;
            match.FlagArena = null;
            match.PendingVote = -1;
            match.Positioned = false;
            match.WaitingInLobby = false;
            match.Fleeing = false;
            match.DangerUntil = match.SeparateUntil = match.GroupUntil = 0;
            match.Partner = null;
            match.Threat = null;
            match.NextEscape = 0;
            match.NextReady = match.NextEvent = 0;
            if (ghost.Motion) ghost.Motion.Goal = null;
            if (returnGhost && GhostPlayers.Instance) GhostPlayers.Instance.RespawnNow(ghost);
        }

        private static void Send(GhostPlayers.Ghost ghost, string action, string data)
        {
            var match = ghost.Match;
            string room = NetworkSystem.Instance?.RoomName;
            if (room == null || match.Session == null) return;
            if (match.Mode == MonsterMode &&
                GameModeManager.Instance?.ReceiveLocalMonsterPacket(ghost.Player, room, match.Session, action, data) == true)
                return;
            ghost.Socket.Send(string.Join("[/]", "gphysmode", room, ghost.Player.UserId, match.Mode, match.Session, action, data));
        }

        private static void SendEvent(GhostPlayers.Ghost ghost, string action, params string[] args) =>
            Send(ghost, "event", Convert.ToBase64String(Encoding.UTF8.GetBytes(
                JsonUtility.ToJson(new EventPayload { Fields = new[] { action }.Concat(args).ToArray() }))));
    }

    internal sealed class GhostMotion : MonoBehaviour
    {
        internal Vector3? Goal;
        internal float Speed = 3f;
        internal Vector3? Aim;
        internal bool Crouched, Shooting;
        private float crouch;
        internal Vector3 Ground { get; private set; }
        internal bool Arrived => !Goal.HasValue || OnNavigation && !agent.pathPending &&
            routedGoal.HasValue && (routedGoal.Value - Goal.Value).sqrMagnitude <= .25f * .25f &&
            (!agent.hasPath || agent.remainingDistance <= ArrivalDistance || Time.time - lastProgress > 1.25f);
        internal static NavMeshQueryFilter GroundNavigation => new() { agentTypeID = 0, areaMask = NavMesh.AllAreas };

        private const float ArrivalDistance = .6f;
        private VRRig rig;
        private NavMeshAgent agent;
        private bool mayNavigate = true;
        internal bool OnNavigation => agent && agent.isActiveAndEnabled && agent.isOnNavMesh;
        private const float GroundOffset = .7f;
        private float seed, yaw, flinch, stride, nextPath, nextBind, lastProgress;
        private Vector3 headLocal = new(0, .3f, 0), velocity;
        internal Vector3 Velocity => velocity;
        private Vector3? routedGoal;
        private readonly RaycastHit[] sightHits = new RaycastHit[24];
        private NavMeshPath candidatePath;
        private Vector3 progressPosition;
        private static readonly float[] EscapeAngles = { 0f, 36f, -36f, 72f, -72f, 110f, -110f, 150f, -150f };
        private static readonly float[] EscapeDistances = { 9f, 4f };

        internal bool SharpTurn
        {
            get
            {
                if (!OnNavigation || !agent.hasPath) return false;
                Vector3 forward = Flat(velocity), turn = Flat(agent.steeringTarget - Ground);
                return forward.sqrMagnitude > .36f && turn.sqrMagnitude > .16f &&
                    Vector3.Dot(forward.normalized, turn.normalized) < .5f;
            }
        }

        internal static CapsuleCollider AddDamageHitbox(Transform rig)
        {
            var hitbox = new GameObject("Ghost damage hitbox");
            hitbox.transform.SetParent(rig, false);
            var capsule = hitbox.AddComponent<CapsuleCollider>();
            capsule.isTrigger = true;
            capsule.radius = .34f;
            capsule.height = 1.35f;
            return capsule;
        }

        internal void Flee(Vector3 danger, float turnBias = 0f)
        {
            if (!OnNavigation) return;
            var away = Flat(Ground - danger);
            float distance = away.magnitude;
            var direction = distance > .01f ? away / distance : transform.forward;
            Speed = 5f;
            foreach (float step in EscapeDistances)
            {
                foreach (float angle in EscapeAngles)
                {
                    var aim = Ground + Quaternion.Euler(0, angle + turnBias, 0) * direction * step;
                    if (NavMesh.SamplePosition(aim, out var candidate, 2.2f, GroundNavigation) &&
                        Flat(candidate.position - danger).sqrMagnitude > (distance + .55f) * (distance + .55f) &&
                        TrySetRoute(candidate.position)) return;
                }
            }
            if (Arrived || Goal is { } goal && Flat(goal - danger).sqrMagnitude <= distance * distance)
                Patrol();
        }

        internal void Patrol()
        {
            if (!OnNavigation) return;
            for (int i = 0; i < 8; i++)
            {
                Vector2 offset = Random.insideUnitCircle.normalized * Random.Range(4f, 16f);
                if (TryFollow(Ground + new Vector3(offset.x, 0f, offset.y))) return;
            }
            if (TryRandomNavPoint(NavMesh.CalculateTriangulation(), out var floor)) TrySetRoute(floor.position);
        }

        internal bool TryFollow(Vector3 point) => OnNavigation &&
            NavMesh.SamplePosition(point, out var floor, 3f, GroundNavigation) && TrySetRoute(floor.position);

        private bool TrySetRoute(Vector3 point)
        {
            if ((point - Ground).sqrMagnitude < 1f) return false;
            if (!Arrived && routedGoal is { } goal && (goal - point).sqrMagnitude < .5f) return true;
            candidatePath ??= new NavMeshPath();
            if (!agent.CalculatePath(point, candidatePath) || candidatePath.status != NavMeshPathStatus.PathComplete ||
                !agent.SetPath(candidatePath)) return false;
            Goal = routedGoal = point;
            progressPosition = Ground;
            lastProgress = Time.time;
            return true;
        }

        internal bool CanSee(Transform target, Vector3 point)
        {
            Vector3 eye = Ground + Vector3.up * .95f;
            Vector3 delta = point - eye;
            float distance = delta.magnitude;
            if (distance > 22f) return false;
            int count = Physics.RaycastNonAlloc(eye, delta.normalized, sightHits, distance, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var hit = sightHits[i].collider;
                if (hit && !hit.transform.IsChildOf(transform) && !hit.transform.IsChildOf(target) &&
                    !hit.GetComponentInParent<VRRig>()) return false;
            }
            return true;
        }

        internal void Initialize(VRRig target, int index)
        {
            rig = target;
            seed = index * 7.31f + Random.value * 10f;
            var local = VRRig.LocalRig;
            if (local && local.head?.rigTarget)
            {
                var head = local.head.rigTarget.localPosition;
                if (head.sqrMagnitude > .0001f && head.sqrMagnitude < 1f) headLocal = head;
            }
            agent = gameObject.AddComponent<NavMeshAgent>();
            agent.enabled = false;
            agent.agentTypeID = 0;
            agent.radius = .3f;
            agent.height = 1.2f;
            agent.baseOffset = 0f;
            agent.speed = Speed;
            agent.acceleration = 14f;
            agent.stoppingDistance = .45f;
            agent.updateRotation = false;
            agent.updateUpAxis = false;
            agent.updatePosition = false;
        }

        internal void PlaceAt(Vector3 ground, float facing, bool navigate = true)
        {
            mayNavigate = navigate;
            yaw = facing;
            Goal = null;
            routedGoal = null;
            nextPath = 0f;
            velocity = Vector3.zero;
            BindAgent(ground);
            transform.SetPositionAndRotation(Ground + Vector3.up * GroundOffset, Quaternion.Euler(0, yaw, 0));
        }

        private void OnDisable()
        {
            if (agent) agent.enabled = false;
            routedGoal = null;
            nextBind = nextPath = 0f;
        }

        private void BindAgent(Vector3 point)
        {
            nextBind = Time.time + .5f;
            Ground = point;
            if (!mayNavigate || !isActiveAndEnabled || !agent ||
                (!NavMesh.SamplePosition(point, out var floor, 3f, GroundNavigation) &&
                 !NavMesh.SamplePosition(point, out floor, 12f, GroundNavigation) &&
                 !TryRandomNavPoint(NavMesh.CalculateTriangulation(), out floor)))
            {
                if (agent) agent.enabled = false;
                return;
            }
            transform.position = floor.position;
            agent.enabled = true;
            if (!agent.Warp(transform.position))
            {
                agent.enabled = false;
                return;
            }
            agent.ResetPath();
            Ground = agent.nextPosition;
        }

        internal static bool TryRandomNavPoint(NavMeshTriangulation mesh, out NavMeshHit hit)
        {
            hit = default;
            if (mesh.indices == null || mesh.indices.Length < 3) return false;
            for (int attempt = 0; attempt < 8; attempt++)
            {
                int t = Random.Range(0, mesh.indices.Length / 3) * 3;
                var a = mesh.vertices[mesh.indices[t]];
                var b = mesh.vertices[mesh.indices[t + 1]];
                var c = mesh.vertices[mesh.indices[t + 2]];
                float u = Random.value, v = Random.value;
                if (u + v > 1f) { u = 1f - u; v = 1f - v; }
                if (NavMesh.SamplePosition(a + (b - a) * u + (c - a) * v, out hit, 1f, GroundNavigation)) return true;
            }
            return false;
        }

        internal void Flinch() => flinch = 1f;

        internal bool IsShielded(Transform threat, Vector3 center) => Shielded(threat, center, Ground);

        internal bool TakeCover(Transform threat, Vector3 center, float minDistance = 2.5f, float maxDistance = 9f)
        {
            if (!OnNavigation) return false;
            if (Shielded(threat, center, Ground) && Arrived) return true;
            Vector3 here = Ground;
            for (int i = 0; i < 10; i++)
            {
                float angle = Random.Range(0f, 360f), distance = Random.Range(minDistance, maxDistance);
                var aim = here + Quaternion.Euler(0, angle, 0) * Vector3.forward * distance;
                if (!NavMesh.SamplePosition(aim, out var spot, 2f, GroundNavigation)) continue;
                if (Flat(spot.position - center).sqrMagnitude < minDistance * minDistance) continue;
                if (!Shielded(threat, center, spot.position)) continue;
                if (TrySetRoute(spot.position)) return true;
            }
            return false;
        }

        private bool Shielded(Transform threat, Vector3 center, Vector3 spot)
        {
            Vector3 eye = spot + Vector3.up * .95f;
            Vector3 delta = center - eye;
            float distance = delta.magnitude;
            if (distance < .05f) return false;
            int count = Physics.RaycastNonAlloc(eye, delta / distance, sightHits, distance, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var hit = sightHits[i].collider;
                if (hit && !hit.transform.IsChildOf(transform) && !(threat && hit.transform.IsChildOf(threat)) &&
                    !hit.GetComponentInParent<VRRig>()) return true;
            }
            return false;
        }

        private static Vector3 Flat(Vector3 v) => new(v.x, 0, v.z);

        private void Update()
        {
            if (!rig) return;
            float dt = Time.deltaTime, t = Time.time + seed;
            Walk();
            stride += Flat(velocity).magnitude * dt * 4.5f;

            var viewer = GorillaTagger.Instance ? GorillaTagger.Instance.headCollider.transform.position : transform.position + transform.forward;
            var facing = Shooting && Aim.HasValue ? Aim.Value - transform.position :
                velocity.sqrMagnitude > .04f ? velocity : viewer - transform.position;
            facing.y = 0;
            if (facing.sqrMagnitude > .01f)
                yaw = Mathf.MoveTowardsAngle(yaw, Quaternion.LookRotation(facing).eulerAngles.y, (velocity.sqrMagnitude > .04f ? 240f : 90f) * dt);
            flinch = Mathf.MoveTowards(flinch, 0f, dt * 3f);
            float speed = Flat(velocity).magnitude;
            float bounce = speed > .1f ? Mathf.Abs(Mathf.Sin(stride)) * .04f : 0f;
            transform.SetPositionAndRotation(Ground + Vector3.up * (GroundOffset + bounce),
                Quaternion.Euler(-flinch * 12f + Mathf.Min(speed, 4f) * 3f, yaw, 0));

            crouch = Mathf.MoveTowards(crouch, Crouched ? 1f : 0f, dt * 3f);
            if (rig.head?.rigTarget)
            {
                var watch = Aim.HasValue ? Aim.Value : velocity.sqrMagnitude > .04f ? transform.position + velocity : viewer;
                var look = watch - rig.head.rigTarget.position;
                var lookLocal = transform.InverseTransformDirection(look);
                var head = lookLocal.sqrMagnitude > .01f ? Quaternion.LookRotation(lookLocal) : Quaternion.identity;
                rig.head.rigTarget.localPosition = headLocal + Vector3.down * (crouch * .42f);
                rig.head.rigTarget.localRotation = Quaternion.Slerp(rig.head.rigTarget.localRotation, head, dt * 6f);
            }

            float hand = -GroundOffset + .06f - crouch * .18f;
            if (Shooting && Aim.HasValue)
            {
                SetHand(rig.rightHand, new Vector3(.2f, hand + .3f, .34f), -1);
                SetHand(rig.leftHand, new Vector3(-.12f, hand + .24f, .44f), 1);
            }
            else if (speed > .1f)
            {
                float reach = Mathf.Clamp(speed * .12f, .12f, .45f);
                float left = Mathf.Sin(stride), right = Mathf.Sin(stride + Mathf.PI);
                SetHand(rig.leftHand, new Vector3(-.3f, hand + Mathf.Max(0, left) * .22f, .2f + left * reach), 1);
                SetHand(rig.rightHand, new Vector3(.3f, hand + Mathf.Max(0, right) * .22f, .2f + right * reach), -1);
            }
            else
            {
                SetHand(rig.leftHand, new Vector3(-.28f, hand + Mathf.Max(0, Mathf.Sin(t * .9f)) * .05f, .22f + Mathf.Sin(t * .6f) * .03f), 1);
                SetHand(rig.rightHand, new Vector3(.28f, hand + Mathf.Max(0, Mathf.Sin(t * .9f + 2.1f)) * .05f, .22f + Mathf.Sin(t * .6f + 1.3f) * .03f), -1);
            }
        }

        private void Walk()
        {
            if (mayNavigate && !OnNavigation && Time.time >= nextBind)
            {
                routedGoal = null;
                BindAgent(Ground);
            }
            if (OnNavigation)
            {
                FollowPath();
                Ground = agent.nextPosition;
                velocity = agent.velocity;
                if ((Ground - progressPosition).sqrMagnitude > .08f * .08f)
                {
                    progressPosition = Ground;
                    lastProgress = Time.time;
                }
                return;
            }
            velocity = Vector3.zero;
        }

        private void FollowPath()
        {
            agent.speed = Speed;
            if (Goal is not { } goal)
            {
                if (routedGoal.HasValue) agent.ResetPath();
                routedGoal = null;
                nextPath = 0f;
                return;
            }
            if (Time.time < nextPath || routedGoal.HasValue && (routedGoal.Value - goal).sqrMagnitude <= .25f * .25f &&
                !agent.isPathStale && (agent.pathPending || agent.pathStatus != NavMeshPathStatus.PathInvalid)) return;
            nextPath = Time.time + .25f;
            if (NavMesh.SamplePosition(goal, out var target, 3f, GroundNavigation) && agent.SetDestination(target.position))
            {
                routedGoal = goal;
                lastProgress = Time.time;
                progressPosition = Ground;
            }
            else
            {
                agent.ResetPath();
                routedGoal = null;
            }
        }

        private static void SetHand(VRMap map, Vector3 local, float side)
        {
            if (map?.rigTarget == null) return;
            map.rigTarget.localPosition = Vector3.Lerp(map.rigTarget.localPosition, local, .5f);
            map.rigTarget.localRotation = Quaternion.Euler(0, 0, side * 90f);
        }
    }

    internal static class GhostInstincts
    {
        internal const int Magazine = 8;
        internal const float LowHealth = 40f, ShotDamage = 9f, ShotHitChance = .7f, ShotInterval = .65f, ReloadTime = 1.8f,
            RegenPerDecision = .9f, FightRange = 24f, ShootRange = 14f, KeepDistance = 10f,
            MonsterSightRange = 18f, MonsterNearRange = 6f, DangerHold = 2.5f, HideHold = 3f;

        private struct Foe
        {
            internal Transform Transform;
            internal Vector3 Center;
            internal GNPC Npc;
            internal bool Monster;
            internal float Distance;
        }

        internal static void Tick(GhostPlayers.Ghost ghost)
        {
            var motion = ghost.Motion;
            var match = ghost.Match;
            if (!motion || !motion.OnNavigation) return;
            float now = Time.unscaledTime;
            if (now < match.NextEscape) return;
            match.NextEscape = now + Random.Range(.3f, .48f);

            if (match.Ammo == 0 && now >= match.ReloadUntil) match.Ammo = Magazine;

            if (Scan(motion, out var foe))
            {
                if (foe.Monster) RunFromMonster(match, motion, foe, now);
                else FightNpc(ghost, match, motion, foe, now);
                return;
            }

            motion.Aim = null;
            motion.Shooting = false;
            if (now < match.DangerUntil)
            {
                motion.Crouched = false;
                motion.Speed = 5f;
                motion.Flee(match.LastDanger);
                match.Fleeing = true;
                return;
            }

            if (now < match.HideUntil && (ghost.Health < LowHealth || match.Ammo <= 2))
            {
                motion.Goal = null;
                motion.Crouched = true;
                if (match.Ammo > 0 && now >= match.ReloadUntil)
                {
                    match.Ammo = 0;
                    match.ReloadUntil = now + ReloadTime;
                }
                Regenerate(ghost, match, now);
                return;
            }
            motion.Crouched = false;
            Regenerate(ghost, match, now);

            if (match.Fleeing)
            {
                match.Fleeing = false;
                match.NextWander = 0f;
            }
            if (now < match.NextWander && !motion.Arrived) return;
            match.NextWander = now + Random.Range(4f, 9f);
            motion.Speed = 2.4f;
            motion.Patrol();
        }

        private static void FightNpc(GhostPlayers.Ghost ghost, GhostMatch match, GhostMotion motion, Foe foe, float now)
        {
            match.HideUntil = now + HideHold;
            match.LastDanger = foe.Center;
            match.DangerUntil = now + DangerHold;
            bool hurt = ghost.Health < LowHealth;
            bool shielded = motion.IsShielded(foe.Transform, foe.Center);

            if (hurt || match.Ammo <= 2)
            {
                motion.Aim = null;
                motion.Shooting = false;
                motion.Speed = 4.5f;
                if (shielded)
                {
                    motion.Goal = null;
                    motion.Crouched = true;
                }
                else if (motion.TakeCover(foe.Transform, foe.Center))
                {
                    motion.Crouched = false;
                }
                else
                {
                    motion.Crouched = false;
                    motion.Flee(foe.Center);
                }
                return;
            }

            motion.Crouched = false;
            motion.Aim = foe.Center;
            motion.Shooting = true;
            motion.Speed = 2.6f;
            if (foe.Distance > ShootRange)
            {
                var toFoe = foe.Center - ghost.Motion.Ground;
                toFoe.y = 0f;
                var point = ghost.Motion.Ground + toFoe.normalized * (foe.Distance - KeepDistance);
                motion.TryFollow(point);
            }
            else
            {
                motion.Goal = null;
            }

            if (now >= match.NextShot && foe.Distance <= ShootRange) Fire(match, foe, now);
        }

        private static void Fire(GhostMatch match, Foe foe, float now)
        {
            match.NextShot = now + ShotInterval;
            match.Ammo--;
            if (match.Ammo == 0) match.ReloadUntil = now + ReloadTime;
            if (foe.Npc && !foe.Npc.IsDead && !foe.Npc.IsNetworkReplica && Random.value < ShotHitChance)
                foe.Npc.TakeDamage(ShotDamage, GTHealth.DamageType.Bullet, "Survivor ghost");
        }

        private static void RunFromMonster(GhostMatch match, GhostMotion motion, Foe foe, float now)
        {
            motion.Aim = null;
            motion.Shooting = false;
            match.LastDanger = foe.Center;
            match.DangerUntil = now + DangerHold;
            match.HideUntil = now + HideHold;
            motion.Speed = 5f;

            if (motion.IsShielded(foe.Transform, foe.Center) && foe.Distance > MonsterNearRange)
            {
                motion.Goal = null;
                motion.Crouched = true;
                return;
            }
            if (foe.Distance > MonsterNearRange && motion.TakeCover(foe.Transform, foe.Center, 3f, 12f))
            {
                motion.Crouched = false;
                return;
            }
            motion.Crouched = false;
            motion.Flee(foe.Center);
        }

        private static bool Scan(GhostMotion motion, out Foe foe)
        {
            foe = default;
            Vector3 from = motion.Ground;
            bool monsterFound = false, npcFound = false;
            Foe monsterFoe = default, npcFoe = default;

            foreach (var monster in ChainsawMonster.All)
            {
                if (!monster || monster.Leaving || !monster.isActiveAndEnabled) continue;
                var center = monster.transform.position + Vector3.up;
                float distance = Vector3.Distance(from, center);
                if (distance > MonsterSightRange) continue;
                if (distance > MonsterNearRange && !motion.CanSee(monster.transform, center)) continue;
                if (!monsterFound || distance < monsterFoe.Distance)
                {
                    monsterFound = true;
                    monsterFoe = new Foe { Transform = monster.transform, Center = center, Monster = true, Distance = distance };
                }
            }
            if (monsterFound)
            {
                foe = monsterFoe;
                return true;
            }

            var npcs = Plugin.SpawnedGNPCs_GNPCType;
            for (int i = 0; i < npcs.Count; i++)
            {
                var npc = npcs[i];
                if (!npc || npc.IsDead || !npc.gameObject.activeInHierarchy || !IsHostileClass(npc.NpcClass)) continue;
                var center = npc.WorldSpaceCenter();
                float distance = Vector3.Distance(from, center);
                if (distance > FightRange || !motion.CanSee(npc.transform, center)) continue;
                if (!npcFound || distance < npcFoe.Distance)
                {
                    npcFound = true;
                    npcFoe = new Foe { Transform = npc.transform, Center = center, Npc = npc, Distance = distance };
                }
            }
            if (npcFound)
            {
                foe = npcFoe;
                return true;
            }
            return false;
        }

        private static void Regenerate(GhostPlayers.Ghost ghost, GhostMatch match, float now)
        {
            if (ghost.Health >= GhostPlayers.MaxHealth || now - match.LastHitAt < 6f) return;
            ghost.Health = Mathf.Min(GhostPlayers.MaxHealth, ghost.Health + RegenPerDecision);
        }

        private static bool IsHostileClass(string npcClass)
        {
            if (string.IsNullOrEmpty(npcClass)) return false;
            string type = npcClass.ToLowerInvariant();
            return type is "hostile" or "machine" or "friendlybuthostile" || type.StartsWith("xen", System.StringComparison.Ordinal);
        }
    }
}
