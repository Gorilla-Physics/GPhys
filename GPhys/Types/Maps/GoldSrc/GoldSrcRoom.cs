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
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using GorillaLocomotion;
using GPhys.Abstracts;
using GPhys.Types.Objects;
using GPhys.Types.Objects.BossNPCs;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace GPhys.Types.Maps.GoldSrc
{
    internal sealed class GoldSrcRoom : GMap
    {
        internal const string ScenePrefix = "hl_";
        internal const string ReadStatus = "Reading Half-Life map and textures";
        internal const string BuildStatus = "Building geometry and lightmaps";
        internal const string NavStatus = "Baking navigation";

        private readonly string[] gameDirectories;
        private readonly SteamGoldSrcMaps install;
        private readonly List<MapEntity> npcEntities = new();
        private readonly Dictionary<MapEntity, GoldSrcActor> actors = new();
        private readonly Dictionary<MapEntity, int> entityIds = new();
        private readonly RaycastHit[] npcFloorHits = new RaycastHit[24];
        private GoldSrcEntityIO io;
        private GoldSrcGeometry geometry;
        private PathFinder.RuntimeMapNavigation navigation;
        private Vector3 playerOrigin;
        private Quaternion playerRotation;
        private int worldMusic;
        private GoldSrcCampaign campaign = new();
        private GoldSrcCampaign.Arrival arrival;
        private MapEntity stationGuard;

        public override string RoomSceneName { get; }
        public override string RoomSceneNameTrimmed => install.SceneName(RoomSceneName);
        public override string RoomDisplayName { get; }
        public override Vector3 spawnPos => playerOrigin;
        internal override bool HasOwnNavigation => true;
        protected override bool CanSuspendRoom => false;

        internal GoldSrcRoom(string path, SteamGoldSrcMaps install)
        {
            RoomSceneName = path;
            RoomDisplayName = Path.GetFileNameWithoutExtension(path);
            this.install = install;
            gameDirectories = install.AssetDirectories(path);
        }

        internal string TransitionTo(string destination) => install.Transition(RoomSceneName, destination);

        internal GoldSrcRoom NextRoom(MapEntity exit, Vector3 position, Quaternion rotation)
        {
            string file = TransitionTo(exit.Get("map"));
            if (file == null) return null;
            string landmark = exit.Get("landmark");
            var from = FindLandmark(landmark);
            var next = new GoldSrcRoom(file, install)
            {
                campaign = campaign,
                arrival = new GoldSrcCampaign.Arrival
                {
                    PreviousMap = RoomDisplayName,
                    Landmark = landmark,
                    SourceLandmark = from ? from.transform.position : null,
                    Offset = from ? position - from.transform.position : Vector3.zero,
                    Rotation = rotation
                }
            };
            foreach (var actor in io.Actors)
            {
                if (!actor || actor.Removed || !actor.IsRailTransport || !actor.PlayerVolume) continue;
                string name = actor.Entity.Get("globalname");
                if (name.Length == 0) continue;
                var bounds = actor.PlayerVolume.bounds;
                bounds.Expand(.4f);
                if (!bounds.Contains(position)) continue;
                next.arrival.Train = name;
                next.arrival.TrainOffset = actor.transform.InverseTransformPoint(position);
                next.arrival.TrainRotation = Quaternion.Inverse(actor.transform.rotation) * rotation;
                break;
            }
            if (from)
            {
                var zones = io.Actors.Where(actor => actor && !actor.Removed && actor.Entity.ClassName == "trigger_transition" &&
                    actor.Entity.Get("targetname").Equals(landmark, StringComparison.OrdinalIgnoreCase) && actor.PlayerVolume)
                    .Select(actor => actor.PlayerVolume.bounds).ToArray();
                foreach (var actor in io.Actors)
                {
                    var npc = actor.BoundNpc;
                    if (!npc || npc.IsDead || npc is BigMama || actor.Removed || actor.Entity.Get("targetname").Length == 0) continue;
                    bool inZone = zones.Any(zone => zone.Contains(npc.transform.position));
                    if (zones.Length != 0 && !inZone) continue;
                    next.arrival.Npcs.Add(new GoldSrcCampaign.TravelingNpc
                    {
                        Entity = actor.Entity, Offset = npc.transform.position - from.transform.position,
                        Rotation = npc.transform.rotation, Health = npc.CurrentHealth, InTransitionVolume = inZone
                    });
                }
            }
            return next;
        }

        private GoldSrcActor FindLandmark(string name) => name.Length == 0 ? null :
            io.Actors.FirstOrDefault(actor => actor && !actor.Removed && actor.Entity.ClassName == "info_landmark" &&
                actor.Entity.Get("targetname").Equals(name, StringComparison.OrdinalIgnoreCase));

        private GoldSrcActor FindArrivalLandmark()
        {
            var named = FindLandmark(arrival.Landmark);
            if (named || !arrival.SourceLandmark.HasValue) return named;
            Vector3 origin = arrival.SourceLandmark.Value;
            return io.Actors.FirstOrDefault(actor => actor && !actor.Removed && actor.Entity.ClassName == "info_landmark" &&
                (actor.transform.position - origin).sqrMagnitude < .05f * .05f);
        }

        internal bool Travel(MapEntity exit, Vector3 position, Quaternion rotation)
        {
            var next = NextRoom(exit, position, rotation);
            if (next == null || string.Equals(RoomSceneName, next.RoomSceneName, StringComparison.OrdinalIgnoreCase)) return false;
            if (MapManager.Instance == null || !MapManager.Instance.CanChangeMap) return false;
            SaveTransition();
            return MapManager.OpenGoldSrcTransition(next);
        }

        internal void DiscardPendingMusic() => campaign.DiscardMusic();

        internal void SaveTransition()
        {
            var stored = new Dictionary<int, (bool Removed, bool On)>();
            campaign.EntitiesByMap[RoomSceneName] = stored;
            foreach (var pair in actors)
            {
                var actor = pair.Value;
                if ((actor.Removed || actor.HasPersistentPose) && entityIds.TryGetValue(pair.Key, out int index))
                    stored[index] = (actor.Removed, actor.IsOn);
                string name = pair.Key.Get("globalname");
                if (name.Length > 0 && !actor.IsRailTransport)
                    campaign.SharedEntities[name] = (actor.Removed, actor.IsOn);
            }
            io.Audio.DetachMusic(campaign);
        }

        protected override Task<Scene> LoadSceneAsync() => Task.FromResult(SceneManager.CreateScene(RoomSceneNameTrimmed));

        protected override async Task PrepareSceneAsync(Scene scene, Action<string> reportStatus)
        {
            reportStatus?.Invoke(ReadStatus);
            var (bsp, sentences, guard) = await Task.Run(() =>
                (GoldSrcBsp.Load(RoomSceneName, gameDirectories), GoldSrcAudio.ReadSentences(gameDirectories), ReadStationGuard()));
            stationGuard = guard;
            reportStatus?.Invoke(BuildStatus);
            await Awaitable.NextFrameAsync();
            geometry = GoldSrcGeometry.Build(bsp, gameDirectories, GoldSrcGeometry.LoadShader());
            SceneManager.MoveGameObjectToScene(geometry.Root, scene);
            geometry.Root.AddComponent<GoldSrcLighting>().Initialize(geometry);
            geometry.AddMapDecals(bsp, gameDirectories);
            AttachIo(bsp, sentences);
            if (bsp.MissingTextures.Count != 0)
                Log.Warn($"[GoldSrc] {RoomDisplayName} references missing textures: {string.Join(", ", bsp.MissingTextures)}");

            npcEntities.Clear();
            foreach (var entity in bsp.Entities)
                if (entity.ClassName.StartsWith("monster_", StringComparison.Ordinal) && entity.ClassName != "monster_maker" &&
                    entity.TryGetOrigin(out _))
                    npcEntities.Add(entity);

            reportStatus?.Invoke(NavStatus);
            await Awaitable.NextFrameAsync();
            Physics.SyncTransforms();
            var settings = NavMesh.GetSettingsByID(0);
            settings.agentRadius = 10f * GoldSrcBsp.UnitsToMetres;
            settings.agentHeight = 60f * GoldSrcBsp.UnitsToMetres;
            settings.agentClimb = 14f * GoldSrcBsp.UnitsToMetres;
            settings.overrideVoxelSize = true;
            settings.voxelSize = 4f * GoldSrcBsp.UnitsToMetres;
            var monsterClips = geometry.Brushes.Where(brush => brush.Key.ClassName == "func_monsterclip")
                .Select(brush => brush.Value.GetComponent<BoxCollider>());
            navigation = await PathFinder.BakeRuntimeMapAsync(geometry.Root.transform, settings, monsterClips);
            SetPlayerSpawn(bsp);
        }

        private MapEntity ReadStationGuard()
        {
            if (!RoomDisplayName.Equals("c0a0e", StringComparison.OrdinalIgnoreCase) || install.Collection(RoomSceneName) != "Half-Life")
                return null;
            string previous = TransitionTo("c0a0d");
            if (previous == null) return null;
            return GoldSrcBsp.ReadEntities(previous).FirstOrDefault(entity =>
                entity.ClassName == "monster_barney" && entity.Get("targetname") == "barney1");
        }

        private void SetPlayerSpawn(GoldSrcBsp bsp)
        {
            bool useChamberEntrance = string.Equals(RoomDisplayName, "c1a0c", StringComparison.OrdinalIgnoreCase) &&
                string.Equals(install.Collection(RoomSceneName), "Half-Life", StringComparison.Ordinal);
            if (arrival != null)
            {
                foreach (var actor in io.Actors)
                    if (arrival.Train != null && actor.IsRailTransport &&
                        actor.Entity.Get("globalname").Equals(arrival.Train, StringComparison.OrdinalIgnoreCase) &&
                        TryPlaceNear(actor.transform.TransformPoint(arrival.TrainOffset), actor.transform.rotation * arrival.TrainRotation))
                        return;
                var landmark = FindArrivalLandmark();
                if (landmark)
                {
                    var position = landmark.transform.position + arrival.Offset;
                    if (useChamberEntrance && landmark.Entity.Get("targetname") == "c1a0etoc" &&
                        TryFloorBelow(position, arrival.Rotation)) return;
                    if (TryPlaceNear(position, arrival.Rotation) ||
                        TryNearbyFloor(position, arrival.Rotation) ||
                        TryNearbyFloor(landmark.transform.position, arrival.Rotation))
                        return;
                }
            }
            if (useChamberEntrance &&
                FindLandmark("c1a0etoc") is GoldSrcActor entrance && entrance &&
                TryFloorBelow(entrance.transform.position, entrance.transform.rotation))
                return;
            var starts = bsp.Entities.Where(entity => entity.ClassName is "info_player_start" or "info_player_deathmatch" or "info_player_coop")
                .OrderBy(entity => entity.ClassName != "info_player_start");
            foreach (var start in starts)
                if (start.TryGetOrigin(out var spawn) && TryPlaceNear(GoldSrcBsp.ToWorld(spawn), start.Rotation))
                    return;
            foreach (var landmark in bsp.Entities.Where(entity => entity.ClassName == "info_landmark").Concat(starts))
            {
                if (landmark.TryGetOrigin(out var point) && TryNearbyFloor(GoldSrcBsp.ToWorld(point), landmark.Rotation)) return;
            }
            throw new InvalidDataException("This Half-Life map has no clear player start or transition landmark.");

            bool TryNearbyFloor(Vector3 position, Quaternion rotation) =>
                NavMesh.SamplePosition(position, out var landing, 3f, NavMesh.AllAreas) &&
                TryPlaceNear(landing.position + Vector3.up * .75f, rotation);

            bool TryPlaceNear(Vector3 position, Quaternion rotation)
            {
                if (TryPlace(position, rotation)) return true;
                foreach (float height in new[] { 0f, .08f, -.08f, .16f, -.16f, .28f, -.28f })
                {
                    var centre = position + Vector3.up * height;
                    if (height != 0f && TryPlace(centre, rotation)) return true;
                    foreach (var side in new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back })
                        if (TryPlace(centre + side * .14f, rotation) || TryPlace(centre + side * .28f, rotation)) return true;
                }
                return false;
            }

            bool TryFloorBelow(Vector3 position, Quaternion rotation)
            {
                foreach (var offset in new[] { Vector3.zero, Vector3.back * .55f, Vector3.forward * .55f,
                             Vector3.left * .55f, Vector3.right * .55f })
                {
                    int count = Physics.RaycastNonAlloc(position + offset, Vector3.down, npcFloorHits, 20f,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                    float closest = float.PositiveInfinity;
                    Vector3 floor = default;
                    for (int i = 0; i < count; i++)
                    {
                        var hit = npcFloorHits[i];
                        if (hit.distance >= closest || hit.normal.y < .55f || !geometry.ProbeFaces.ContainsKey(hit.collider)) continue;
                        closest = hit.distance;
                        floor = hit.point;
                    }
                    if (closest < float.PositiveInfinity && TryPlace(floor + Vector3.up * .72f, rotation)) return true;
                }
                return false;
            }

            bool TryPlace(Vector3 position, Quaternion rotation)
            {
                if (bsp.IsSolid(position)) return false;
                const float radius = PlayerHull.Radius - .025f;
                const float halfCore = PlayerHull.StandingHeight * .5f - PlayerHull.Radius;
                int count = Physics.OverlapCapsuleNonAlloc(position - Vector3.up * halfCore, position + Vector3.up * halfCore,
                    radius, spawnObstructions, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < count; i++)
                    if (spawnObstructions[i].transform.IsChildOf(geometry.Root.transform)) return false;
                playerOrigin = position;
                playerRotation = Quaternion.Euler(0f, rotation.eulerAngles.y, 0f);
                return true;
            }
        }

        private readonly Collider[] spawnObstructions = new Collider[24];

        protected override void TeleportToSpawn(Scene scene) =>
            GTPlayer.Instance.TeleportTo(playerOrigin, playerRotation, false);

        protected override void OnRoomLoad()
        {
            bool hasBigMama = false;
            foreach (var entity in npcEntities)
            {
                if (actors.TryGetValue(entity, out var bound) && bound.Removed) continue;
                var npc = SpawnNpc(entity);
                if (npc && actors.TryGetValue(entity, out var actor)) actor.BindNpc(npc);
                hasBigMama |= npc is BigMama;
            }
            if (!hasBigMama) SpawnBigMamaContinuation();
            RestoreTravelingNpcs();
            if (stationGuard != null && !io.Find("barney1") && io.Find("barnwalk") &&
                stationGuard.TryGetOrigin(out var guardOrigin))
                BindTravelingNpc(stationGuard, GoldSrcBsp.ToWorld(guardOrigin), stationGuard.Rotation);
            foreach (var actor in actors.Values)
                if (!actor.Removed) actor.Begin();
            io.Audio.PlayTrack(worldMusic);
            io.PlayerContactsEnabled = true;
        }

        private void RestoreTravelingNpcs()
        {
            if (arrival == null || FindArrivalLandmark() is not GoldSrcActor landmark || !landmark) return;
            foreach (var saved in arrival.Npcs)
            {
                string name = saved.Entity.Get("targetname");
                if (io.Actors.Any(actor => actor.BoundNpc && name.Equals(actor.Entity.Get("targetname"), StringComparison.OrdinalIgnoreCase)))
                    continue;
                bool scriptedHere = io.Actors.Any(actor => GoldSrcNpcScripts.IsScript(actor.Entity.ClassName) &&
                    (name.Equals(actor.Entity.Get("m_iszEntity"), StringComparison.OrdinalIgnoreCase) ||
                     name.Equals(actor.Entity.Get("entity"), StringComparison.OrdinalIgnoreCase)));
                if (!saved.InTransitionVolume && !scriptedHere) continue;
                var npc = BindTravelingNpc(saved.Entity, landmark.transform.position + saved.Offset, saved.Rotation);
                if (npc) io.Schedule(.05f, () => { if (npc && !npc.IsDead) npc.SetHealth(saved.Health); });
            }
        }

        private GNPC BindTravelingNpc(MapEntity entity, Vector3 position, Quaternion rotation)
        {
            var npc = SpawnNpc(entity, position, rotation);
            if (!npc) return null;
            var binding = new GameObject(entity.Get("targetname") + " transition binding");
            binding.transform.SetParent(geometry.Root.transform, false);
            var actor = binding.AddComponent<GoldSrcActor>();
            actor.Configure(io, entity);
            actor.BindNpc(npc);
            return npc;
        }

        private void AttachIo(GoldSrcBsp bsp, Dictionary<string, string> sentences)
        {
            io = geometry.Root.AddComponent<GoldSrcEntityIO>();
            io.Campaign = campaign;
            io.InitialReverseMap = arrival?.PreviousMap;
            io.Lightmaps = geometry.Lightmaps;
            io.PlayerClips = bsp.PlayerClips;
            if (io.PlayerClips != null)
            {
                var clips = new GameObject("BSP player clip hull");
                clips.transform.SetParent(geometry.Root.transform, false);
                GoldSrcEntityIO.AssignPlayerTriggerLayer(clips);
            }
            io.SpawnNpc = SpawnNpc;
            io.Audio = geometry.Root.AddComponent<GoldSrcAudio>();
            io.Audio.Initialize(gameDirectories, sentences);
            io.Audio.AttachMusic(campaign);
            io.Scripts = geometry.Root.AddComponent<GoldSrcNpcScripts>();
            io.Scripts.Initialize(io);
            io.Visuals = geometry.Root.AddComponent<GoldSrcVisualEffects>();
            io.Visuals.Initialize(io, gameDirectories, GoldSrcGeometry.LoadShader());
            worldMusic = (int)bsp.World.Number("sounds");
            GameBindings.AttachPlayerInput(geometry.Root);
            for (int index = 0; index < bsp.Entities.Count; index++)
            {
                var entity = bsp.Entities[index];
                entityIds.Add(entity, index);
                string kind = entity.ClassName;
                if (kind.StartsWith("func_", StringComparison.Ordinal) && !GoldSrcActor.FuncClasses.Contains(kind)) continue;
                bool pickup = GameBindings.HasPickup(kind);
                if (!geometry.Brushes.TryGetValue(entity, out var obj))
                {
                    bool actorNeeded = kind.StartsWith("monster_", StringComparison.Ordinal) || GoldSrcNpcScripts.IsScript(kind);
                    if (!(pickup || actorNeeded || GoldSrcVisualEffects.Handles(kind) || entity.Get("targetname").Length != 0 || entity.Get("target").Length != 0 ||
                        entity.Get("TriggerTarget").Length != 0 || kind is "trigger_auto" or "ambient_generic" or "speaker" or "target_cdaudio"))
                        continue;
                    obj = new GameObject(kind);
                    obj.transform.SetParent(geometry.Root.transform, false);
                    if (entity.TryGetOrigin(out var origin)) obj.transform.localPosition = GoldSrcBsp.ToWorld(origin);
                    obj.transform.localRotation = entity.Rotation;
                    if (pickup) GameBindings.AddPickupCollider(obj, kind);
                    if (kind == "target_cdaudio" && entity.Number("radius") > 0f)
                    {
                        var radius = obj.AddComponent<SphereCollider>();
                        radius.isTrigger = true;
                        radius.radius = entity.Number("radius") * GoldSrcBsp.UnitsToMetres;
                    }
                }
                else if (kind is "func_wall" or "func_illusionary" && entity.Get("targetname").Length == 0) continue;
                var actor = obj.AddComponent<GoldSrcActor>();
                actor.Configure(io, entity);
                actors.Add(entity, actor);
            }
            campaign.EntitiesByMap.TryGetValue(RoomSceneName, out var stored);
            foreach (var pair in actors)
            {
                if (campaign.SharedEntities.TryGetValue(pair.Key.Get("globalname"), out var state) ||
                    stored?.TryGetValue(entityIds[pair.Key], out state) == true)
                    pair.Value.RestoreState(state.Removed, state.On);
            }
            foreach (var actor in actors.Values)
                actor.PrepareControls();
            foreach (var actor in actors.Values)
            {
                actor.PreparePath();
                io.FindMaster(actor.Entity.Get("target"))?.AddMasterSource(actor);
                if (actor.Entity.ClassName != "multi_manager") continue;
                foreach (var field in actor.Entity.Keys)
                    io.FindMaster(field.Split('#')[0])?.AddMasterSource(actor);
            }
        }

        private GNPC SpawnNpc(MapEntity entity)
        {
            if (!entity.TryGetOrigin(out var origin)) return null;
            return SpawnNpc(entity, GoldSrcBsp.ToWorld(origin), entity.Rotation);
        }

        private GNPC SpawnNpc(MapEntity entity, Vector3 position, Quaternion rotation)
        {
            var plugin = Plugin.Instance;
            string kind = entity.ClassName switch
            {
                "monster_maker" => entity.Get("monstertype").ToLowerInvariant(),
                "monster_generic" => entity.Get("model").Replace('\\', '/').ToLowerInvariant() switch
                {
                    "models/barney.mdl" => "monster_barney",
                    "models/scientist.mdl" => "monster_scientist",
                    _ => "monster_generic"
                },
                _ => entity.ClassName
            };
            if (kind is "monster_scientist" or "monster_sitting_scientist" or "monster_scientist_dead" or
                "monster_barney" or "monster_barney_dead" or "monster_human_grunt" or "monster_human_assassin" or "monster_alien_grunt" or
                "monster_alien_slave" or "monster_bullchicken" or "monster_houndeye" or "monster_headcrab" or
                "monster_babycrab" or "monster_zombie" or "monster_gargantua" or "monster_cockroach" or "monster_snark")
                position = DropNpcToFloor(position);
            try
            {
                _ = int.TryParse(entity.Get("pose"), out int pose);
                GNPC npc = kind switch
                {
                    "monster_scientist" => plugin.SpawnScientist(position, rotation),
                    "monster_sitting_scientist" => plugin.SpawnScientist(position, rotation, true),
                    "monster_scientist_dead" => plugin.SpawnScientist(position, rotation, false,
                        (Scientist.CorpsePose)Mathf.Clamp(pose, 0, 6)),
                    "monster_barney" => plugin.SpawnBarney(position, rotation),
                    "monster_barney_dead" => plugin.SpawnBarney(position, rotation, (Barney.CorpsePose)Mathf.Clamp(pose, 0, 2)),
                    "monster_human_grunt" => plugin.SpawnHumanGrunt(position, rotation),
                    "monster_human_assassin" => plugin.SpawnHassasin(position, rotation),
                    "monster_alien_grunt" => plugin.SpawnAlienGrunt(position, rotation),
                    "monster_alien_slave" => (GNPC)plugin.SpawnRetroISlave(position, rotation) ?? plugin.SpawnVortigaunt(position, rotation),
                    "monster_alien_controller" => plugin.SpawnAlienController(position, rotation),
                    "monster_bullchicken" => plugin.SpawnRetroBullsquid(position, rotation),
                    "monster_houndeye" => (GNPC)plugin.SpawnRetroHoundeye(position, rotation) ?? plugin.SpawnHoundeye(position, rotation),
                    "monster_headcrab" => plugin.SpawnRetroHeadcrab(position, rotation) as GNPC ??
                        plugin.SpawnHeadcrab(position, rotation, HeadcrabType.Normal),
                    "monster_babycrab" => plugin.SpawnHeadcrab(position, rotation, HeadcrabType.Baby),
                    "monster_zombie" => (GNPC)plugin.SpawnRetroZombie(position, rotation) ?? plugin.SpawnZombie(position, rotation),
                    "monster_gargantua" => plugin.SpawnGargauntua(position, rotation),
                    "monster_tentacle" => plugin.SpawnTentacle(position, rotation),
                    "monster_bigmomma" => plugin.SpawnBigMama(position, rotation),
                    "monster_nihilanth" => plugin.SpawnNihilanth(position, rotation),
                    "monster_barnacle" => (GNPC)plugin.SpawnRetroBarnacle(position, rotation) ?? plugin.SpawnBarnacle(position, rotation),
                    "monster_ichthyosaur" => plugin.SpawnIchthyosaur(position, rotation),
                    "monster_leech" => plugin.SpawnLeech(position, rotation),
                    "monster_turret" => plugin.SpawnTurret(position, rotation),
                    "monster_miniturret" => plugin.SpawnMiniTurret(position, rotation),
                    "monster_sentry" => plugin.SpawnSentry(position, rotation),
                    "monster_flyer" or "monster_flyer_flock" or "monster_aflock" => SpawnRetroFlock(entity, kind, position, rotation),
                    "monster_apache" => plugin.SpawnRetroApache(position, rotation),
                    "monster_osprey" => (GNPC)plugin.SpawnRetroOsprey(position, rotation) ?? plugin.SpawnOsprey(position, rotation),
                    "monster_cockroach" => plugin.SpawnRoach(position, rotation),
                    "monster_snark" => plugin.SpawnSnark(position, rotation, null),
                    _ => null
                };
                if (npc)
                {
                    if (npc is Scientist scientist)
                        scientist.AuthoredHead = (int)entity.Number("body");
                    if (npc is GPhys.Types.Objects.Insect.Roach roach)
                        roach.ConfigureMapLighting(geometry.Root.GetComponent<GoldSrcLighting>());
                    if (npc is RetroISlave slave) slave.ConfigureMap(entity);
                    if (npc is RetroApache apache) apache.ConfigureMap(io, entity);
                    if (npc is RetroOsprey osprey) osprey.ConfigureMap(io, entity);
                    if (npc is RetroBullsquid squid)
                        squid.ConfigureMap(entity.ClassName == "monster_bullchicken" && entity.HasFlag(16));
                    var root = npc.transform.root.gameObject;
                    if (root.scene != geometry.Root.scene) SceneManager.MoveGameObjectToScene(root, geometry.Root.scene);
                    if (npc is BigMama boss && io.Find(entity.Get("netname")) is GoldSrcActor first && first)
                        geometry.Root.AddComponent<GoldSrcBigMamaEncounter>().Begin(io, boss, first);
                    if (entity.ClassName == "monster_maker" && entity.Get("netname").Length != 0)
                    {
                        var child = new MapEntity { ["classname"] = kind, ["targetname"] = entity.Get("netname") };
                        var childActor = npc.gameObject.AddComponent<GoldSrcActor>();
                        childActor.Configure(io, child);
                        childActor.BindNpc(npc);
                    }
                }
                return npc;
            }
            catch (Exception error)
            {
                Log.Warn($"[GoldSrc] Could not spawn {kind} in {RoomDisplayName}: {error.Message}");
                return null;
            }
        }

        private RetroFlockingFlyer SpawnRetroFlock(MapEntity entity, string kind, Vector3 position, Quaternion rotation)
        {
            bool alternate = kind == "monster_aflock" || entity.Get("model").Replace('\\', '/')
                .Equals("models/aflock.mdl", StringComparison.OrdinalIgnoreCase);
            int count = kind == "monster_flyer_flock" ? Mathf.Clamp((int)entity.Number("iFlockSize"), 0, 64) : 1;
            float radius = Mathf.Max(0f, entity.Number("flFlockRadius")) * GoldSrcBsp.UnitsToMetres;
            RetroFlockingFlyer leader = null;
            for (int i = 0; i < count; i++)
            {
                Vector3 offset = kind == "monster_flyer_flock" ? new Vector3(UnityEngine.Random.Range(-radius, radius),
                    UnityEngine.Random.Range(0f, 16f * GoldSrcBsp.UnitsToMetres), UnityEngine.Random.Range(-radius, radius)) : Vector3.zero;
                var at = Physics.CheckSphere(position + offset, .1f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                    ? position : position + offset;
                RetroFlockingFlyer flyer = alternate ? Plugin.Instance.SpawnRetroAFlock(at, rotation) : Plugin.Instance.SpawnRetroBoid(at, rotation);
                if (!flyer) break;
                flyer.WaitForMapPlayer();
                if (flyer.gameObject.scene != geometry.Root.scene) SceneManager.MoveGameObjectToScene(flyer.gameObject, geometry.Root.scene);
                if (leader) flyer.JoinFlock(leader);
                else leader = flyer;
            }
            return leader;
        }

        private void SpawnBigMamaContinuation()
        {
            string entry = RoomDisplayName switch { "c4a2a" => "goose5", "c4a2b" => "goose8b", _ => null };
            if (entry == null || io.Find(entry) is not GoldSrcActor first || !first) return;
            var entity = new MapEntity
            {
                ["classname"] = "monster_bigmomma",
                ["targetname"] = "big_momma",
                ["netname"] = entry,
                ["origin"] = first.Entity.Get("origin"),
                ["angle"] = first.Entity.Get("angle")
            };
            var npc = SpawnNpc(entity);
            if (!npc) return;
            var actor = io.Find("big_momma");
            if (!actor)
            {
                var binding = new GameObject("Big Mama map targets");
                binding.transform.SetParent(geometry.Root.transform, false);
                actor = binding.AddComponent<GoldSrcActor>();
                actor.Configure(io, entity);
            }
            actor.BindNpc(npc);
        }

        private Vector3 DropNpcToFloor(Vector3 position)
        {
            float unit = GoldSrcBsp.UnitsToMetres;
            int count = Physics.RaycastNonAlloc(position + Vector3.up * unit, Vector3.down, npcFloorHits, 256f * unit,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float closest = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                var hit = npcFloorHits[i];
                if (hit.distance >= closest || hit.normal.y < .5f || !geometry.ProbeFaces.ContainsKey(hit.collider)) continue;
                closest = hit.distance;
                position.y = hit.point.y;
            }
            return position;
        }

        protected override void OnRoomUnload()
        {
            navigation?.Dispose();
            geometry?.Dispose();
            navigation = null;
            geometry = null;
            actors.Clear();
            entityIds.Clear();
            io = null;
            npcEntities.Clear();
        }
    }
}
