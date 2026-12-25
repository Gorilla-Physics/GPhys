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
using GPhys.Types.Maps.GoldSrc;
using GPhys.Types.Objects;
using GPhys.Types.Objects.FlyingNPCs;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using UnityEngine.SceneManagement;

namespace GPhys.Types.Maps.Source
{
    internal sealed class SourceRoom : GMap
    {
        private readonly SteamSourceMaps.Entry entry;
        private readonly SteamSourceMaps.Entry[] catalog;
        private readonly string landmark;
        private readonly Vector3? offset;
        private readonly Quaternion arrivalRotation;
        private SourceGeometry geometry;
        private SourceEntityIO entities;
        private PathFinder.RuntimeMapNavigation navigation;
        private SourceSky sky;
        private bool hdrLighting;
        private Dictionary<string, int> carried;
        private List<SourceEntityIO.Song> songs;
        private Vector3 playerOrigin;
        private Quaternion playerRotation;

        public static SourceHdr gtagHdr;

        public override string RoomSceneName => entry.Path;
        public override string RoomSceneNameTrimmed => entry.Scene;
        public override string RoomDisplayName => Path.GetFileNameWithoutExtension(entry.Path);
        public override Vector3 spawnPos => playerOrigin;
        internal override bool HasOwnNavigation => true;
        internal override bool HasBakedCubemaps => geometry?.HasMapCubemaps == true;
        protected override bool CanSuspendRoom => false;

        internal SourceRoom(SteamSourceMaps.Entry entry, SteamSourceMaps.Entry[] catalog, string landmark = null,
            Vector3? offset = null, Quaternion arrivalRotation = default)
        {
            this.entry = entry;
            this.catalog = catalog;
            this.landmark = landmark;
            this.offset = offset;
            this.arrivalRotation = arrivalRotation;
        }

        protected override Task<Scene> LoadSceneAsync() => Task.FromResult(SceneManager.CreateScene(entry.Scene));

        protected override async Task PrepareSceneAsync(Scene scene, Action<string> reportStatus)
        {
            reportStatus?.Invoke("Reading Source BSP");
            var bsp = await Task.Run(entry.Read);
            reportStatus?.Invoke("Building Source geometry, materials and sky");
            await Awaitable.NextFrameAsync();
            try
            {
                geometry = new SourceGeometry(bsp, entry.Mounts, GoldSrcGeometry.LoadShader(), SourceHdr.LoadSurfaceShader(),
                    SourceHdr.LoadSkyShader());
                geometry.Root.name = "mapparent";
                SceneManager.MoveGameObjectToScene(geometry.Root, scene);
                entities = geometry.Root.AddComponent<SourceEntityIO>();
                entities.CreateNpc = SpawnNpc;
                entities.ChangeLevel = Travel;
                entities.RegisterPhysicsObject = body =>
                {
                    if (!body.TryGetComponent<PhysicObject>(out var prop)) prop = body.gameObject.AddComponent<PhysicObject>();
                    prop.ImportedMapBody = true;
                    prop.rb = body;
                    if (entities.WaterPhysics?.IsMetal(body) == true) prop.surfaceType = ImpactSoundManager.SurfaceType.Metal;
                };
                if (carried != null) entities.CarryGlobals(carried);
                entities.Bind(bsp, geometry);
                if (GTPlayer.Instance) entities.PlayerObject = GTPlayer.Instance.gameObject;
                if (GTPlayer.Instance) entities.FilterContacts(GTPlayer.Instance.gameObject, SourceMask.Player);
                hdrLighting = bsp.HasHdrLighting;
                SourceReflections.Build(bsp, geometry);
                sky = geometry.Root.AddComponent<SourceSky>();
                sky.Configure(geometry.Skybox, geometry.SkyDistance);

                reportStatus?.Invoke("Baking Source map navigation");
                await Awaitable.NextFrameAsync();
                Physics.SyncTransforms();
                var settings = NavMesh.GetSettingsByID(0);
                settings.agentRadius = .19f;
                settings.agentHeight = 1.14f;
                settings.agentClimb = .266f;
                settings.overrideVoxelSize = true;
                settings.voxelSize = .076f;
                navigation = await PathFinder.BakeRuntimeMapAsync(geometry.Root.transform, settings, Array.Empty<BoxCollider>(), SourceCollision.Navigation);
                SourceNavigation.Install(navigation, bsp, geometry.Root.transform);
                var walk = geometry.Root.AddComponent<SourceNodeWalk>();
                walk.Bind(geometry.VisualContent.Read("maps/graphs/" + bsp.MapName + ".ain"), entities);
                Log.Chatty($"[Source] {walk.Graph?.Nodes ?? 0} valve nodes and {walk.Graph?.Links ?? 0} lines to walk on, {walk.OpenLines} of {walk.Count} also patching holes in the navmesh.");
                if (offset.HasValue && !string.IsNullOrEmpty(landmark) && entities.Find(landmark) is { } target &&
                    SourcePlayerSpawn.IsClear(bsp, geometry.Root.transform, target.Object.transform.position + offset.Value))
                {
                    playerOrigin = target.Object.transform.position + offset.Value;
                    playerRotation = arrivalRotation;
                }
                else
                    (playerOrigin, playerRotation) = SourcePlayerSpawn.Find(bsp, geometry.Root.transform);
                Log.Info($"[Source] {RoomDisplayName}: {bsp.Faces.Length} faces, {geometry.TextureCount} textures, " +
                    $"{geometry.LightmapCount} lightmap pages, {geometry.PropCount} prop models, {entities.Count} entities.");
            }
            catch
            {
                OnRoomUnload();
                throw;
            }
        }

        protected override void TeleportToSpawn(Scene scene)
        {
            if (GTPlayer.Instance) GTPlayer.Instance.TeleportTo(playerOrigin, playerRotation, false);
        }

        protected override void OnRoomLoad()
        {
            if(gtagHdr != null)
            {
                gtagHdr.Deactivate();
            }
            MapObjectParent = geometry.Root;
            sky.Activate();
            geometry.Ambient.Activate(TrackPlayerLighting);
            if (geometry.WaterSurfaceCount > 0 || geometry.NeedsSceneColor)
                geometry.Root.AddComponent<SourceWaterCamera>().Activate(geometry);
            if (geometry.WaterSurfaceCount > 0)
            {
                geometry.Root.AddComponent<SourceSwimming>().Register(geometry);
            }
            if (hdrLighting)
                geometry.Root.AddComponent<SourceHdr>().Activate(SourceHdr.LoadShader(), entities.ToneMap);
            // S_StopAllSounds, like any other level load. gphys doesn't get to dj in here.
            MusicPlayer.StopMusic();
            entities.RestartSongs(songs);
            entities.StartMap();
            geometry.Root.AddComponent<SourcePlayerInput>().Initialize(entities);
        }

        internal override void SetFilmVisible(bool visible)
        {
            if (geometry == null || sky == null) return;
            var hdr = geometry.Root.GetComponent<SourceHdr>();
            if (visible)
            {
                sky.Activate();
                geometry.Ambient.Activate(TrackPlayerLighting);
                if (hdrLighting && hdr) hdr.Activate(SourceHdr.LoadShader(), entities.ToneMap);
            }
            else
            {
                sky.Restore();
                if (hdr) hdr.Deactivate();
            }
        }

        private static void TrackPlayerLighting(SourceAmbientLighting lighting)
        {
            var local = GorillaTagger.Instance?.offlineVRRig;
            if (local) lighting.Track(local.gameObject);
            var held = HEVSuit.Instance?.currentHoldable;
            if (held) lighting.Track(held.gameObject);
            var players = GlobalPlayerManager.Instance;
            if (players != null)
                foreach (var rig in players.ActiveRigs)
                    if (rig) lighting.Track(rig.gameObject);
        }

        private bool Travel(SourceBsp.Entity trigger)
        {
            string name = Path.GetFileNameWithoutExtension(trigger.Keys.Get("map"));
            var matches = catalog.Where(map => Path.GetFileNameWithoutExtension(map.Path).Equals(name, StringComparison.OrdinalIgnoreCase));
            var next = matches.FirstOrDefault(map => map.Root == entry.Root) ?? matches.FirstOrDefault(map => map.Game == entry.Game);
            var manager = MapManager.Instance;
            if (next == null || next.Path == entry.Path || manager == null || !manager.CanChangeMap) return false;
            string mark = trigger.Keys.Get("landmark");
            var player = GTPlayer.Instance;
            var from = entities.Find(mark);
            Vector3? relative = from != null && player ? player.transform.position - from.Object.transform.position : null;
            return MapManager.OpenSourceTransition(new SourceRoom(next, catalog, mark, relative,
                player ? player.transform.rotation : Quaternion.identity) { carried = entities.SaveGlobals(), songs = entities.PlayingSongs() });
        }

        private GNPC SpawnNpc(SourceBsp.Entity entity)
        {
            var plugin = Plugin.Instance;
            var at = entity.Position;
            if (entity.HasFlag(4) && entity.Kind is not ("npc_manhack" or "npc_helicopter" or "npc_combinegunship" or
                "npc_combinedropship" or "npc_cscanner" or "npc_clawscanner" or "npc_barnacle" or "npc_ichthyosaur" or
                "npc_bullseye" or "bullseye_strider_focus") &&
                NavMesh.SamplePosition(at, out var land, .65f, NavMesh.AllAreas) && land.position.y <= at.y + .06f)
                at = land.position;
            var rotation = entity.Keys.Rotation;
            var npc = entity.Kind switch
            {
                "npc_headcrab" => plugin.SpawnHeadcrab(at, rotation, HeadcrabType.Normal),
                "npc_headcrab_fast" => plugin.SpawnHeadcrab(at, rotation, HeadcrabType.Fast),
                "npc_headcrab_poison" or "npc_headcrab_black" => plugin.SpawnHeadcrab(at, rotation, HeadcrabType.Poison),
                "npc_zombie" => plugin.SpawnZombie(at, rotation),
                "npc_zombie_torso" => plugin.SpawnZombie(at, rotation, true),
                "npc_poisonzombie" => plugin.SpawnPoisonZombie(at, rotation),
                "npc_fastzombie" => plugin.SpawnFastZombie(at, rotation),
                "npc_zombine" => plugin.SpawnZombine(at, rotation),
                "npc_fastzombie_torso" => plugin.SpawnFastZombie(at, rotation, true),
                "npc_barney" => plugin.SpawnBarneyCalhounNpc(at, rotation),
                "npc_alyx" => plugin.SpawnAlyxVanceNpc(at, rotation),
                "npc_eli" => plugin.SpawnEliVanceNpc(at, rotation),
                "npc_kleiner" => plugin.SpawnIsaacKleinerNpc(at, rotation),
                "npc_mossman" => plugin.SpawnJudithMossmanNpc(at, rotation),
                "npc_breen" => plugin.SpawnWallaceBreenNpc(at, rotation),
                "npc_gman" => plugin.SpawnGManNpc(at, rotation),
                "npc_magnusson" => plugin.SpawnArneMagnussonNpc(at, rotation),
                "npc_odessa" => plugin.SpawnOdessaCubbageNpc(at, rotation),
                "npc_monk" => plugin.SpawnMonkNpc(at, rotation),
                "npc_crow" => entity.Keys.Get("model").Contains("pigeon", System.StringComparison.OrdinalIgnoreCase)
                    ? plugin.SpawnPigeonNpc(at, rotation)
                    : entity.Keys.Get("model").Contains("seagull", System.StringComparison.OrdinalIgnoreCase)
                        ? plugin.SpawnSeagullNpc(at, rotation)
                        : plugin.SpawnCrowNpc(at, rotation),
                "npc_pigeon" => plugin.SpawnPigeonNpc(at, rotation),
                "npc_seagull" => plugin.SpawnSeagullNpc(at, rotation),
                "npc_stalker" => plugin.SpawnStalker(at, rotation),
                // valve checks the map name for this. streetwar scanners are all claw scanners.
                "npc_cscanner" => plugin.SpawnCityScanner(at, rotation, Path.GetFileName(entry.Path).StartsWith("d3_c17", StringComparison.OrdinalIgnoreCase)
                    ? CityScanner.ScannerType.ShieldScanner : CityScanner.ScannerType.CityScanner),
                "npc_clawscanner" => plugin.SpawnCityScanner(at, rotation, CityScanner.ScannerType.ShieldScanner),
                "npc_dog" => plugin.SpawnDog(at, rotation),
                "npc_combine_s" => plugin.SpawnCombineSoldier(at, rotation, CombineVariant(entity)),
                "npc_metropolice" => plugin.SpawnMetrocop(at, rotation, MetroWeapon(entity)),
                "npc_citizen" => plugin.SpawnCitizen(at, rotation, CitizenType(entity),
                    entity.HasFlag(131072), entity.HasFlag(524288), CitizenWeapon(entity), CitizenTemplate(entity)),
                "npc_antlion" => entity.HasFlag(262144)
                    ? plugin.SpawnAntlionWorker(at, rotation, entity.Keys.Number("startburrowed") != 0)
                    : plugin.SpawnAntlion(at, rotation, entity.Keys.Number("startburrowed") != 0),
                "npc_antlion_grub" => plugin.SpawnAntlionGrub(at, rotation),
                "npc_antlionguard" => entity.Keys.Number("cavernbreed") != 0 && plugin.AntlionGuardianPrefab
                    ? plugin.SpawnAntlionGuardian(at, rotation, false)
                    : plugin.SpawnAntlionGuard(at, rotation),
                "npc_rollermine" => entity.HasFlag(65536)
                    ? plugin.SpawnHackedRollerMine(at, rotation)
                    : entity.Keys.Number("startburied") != 0
                        ? plugin.SpawnBuriedRollerMine(at, rotation)
                        : plugin.SpawnRollerMine(at, rotation),
                "npc_ichthyosaur" => plugin.SpawnIchthyosaur(at, rotation),
                "npc_crabsynth" => plugin.SpawnCrabSynth(at, rotation),
                "npc_mortarsynth" => plugin.SpawnMortarSynth(at, rotation),
                "npc_missiledefense" => plugin.SpawnMissileDefense(at, rotation),
                "npc_barnacle" => plugin.SpawnBarnacle(at, rotation),
                "npc_vortigaunt" => plugin.SpawnVortigaunt(at, rotation),
                "npc_manhack" => plugin.SpawnManHack(at, rotation),
                "npc_strider" => plugin.SpawnStrider(at, rotation),
                "npc_hunter" => plugin.SpawnHunter(at, rotation),
                "npc_helicopter" => plugin.SpawnHunterChopper(at, rotation),
                "npc_combinedropship" => plugin.SpawnDropship(at, rotation),
                "npc_combinegunship" => plugin.SpawnGunship(at, rotation),
                "npc_turret_floor" => plugin.SpawnFloorTurret(at, rotation),
                "npc_turret_ceiling" => plugin.SpawnCeilingTurret(at, rotation, false),
                "npc_turret_ground" => plugin.SpawnGroundTurret(at, rotation),
                "npc_combine_camera" => plugin.SpawnCombineCamera(at, rotation, false),
                "combine_mine" or "bounce_bomb" or "combine_bouncemine" => plugin.SpawnHopperMine(at, rotation),
                "npc_bullseye" or "bullseye_strider_focus" => plugin.SpawnBullseye(at, rotation),
                _ => SourceEntityIO.IsStoryActor(entity) ? plugin.SpawnGManNpc(at, rotation) : null
            };
            if (!npc) return null;
            // the map decides when he leaves. he can straighten his tie about it.
            if (npc is GMan gman)
            {
                gman.VanishWhenUnseen = false;
                // the intro cameras hang 20 units off his nose, so he can't be a step to the left.
                if (SourceEntityIO.IsStoryActor(entity)) gman.StandAt = entity.Position;
            }
            if (npc is Barnacle barnacle)
            {
                barnacle.SpawnFlagsBits = (int)entity.SpawnFlags;
                barnacle.m_flRestUnitsAboveGround = entity.Keys.Number("RestDist", barnacle.m_flRestUnitsAboveGround);
            }
            if (npc is Crow crow)
            {
                crow.SetSpawnFlagsBits((int)entity.SpawnFlags);
                crow.Deaf = entity.Keys.Number("deaf", 0f) != 0f;
            }
            if (npc is CombineMine mine)
            {
                mine.m_bDisarmed = entity.Keys.Number("startdisarmed", 0f) != 0f;
                mine.m_bLockSilently = entity.Keys.Number("locksilently", 0f) != 0f;
                mine.m_flExplosionDelay = entity.Keys.Number("explosiondelay", mine.m_flExplosionDelay);
                mine.m_iModification = (int)entity.Keys.Number("modification", 0f);
            }
            if (npc is FloorTurret floorTurret) floorTurret.m_spawnflags = (int)entity.SpawnFlags;
            else if (npc is CeilingTurret ceilingTurret) ceilingTurret.m_spawnflags = (int)entity.SpawnFlags;
            else if (npc is CombineCamera camera)
            {
                camera.m_spawnflags = (int)entity.SpawnFlags;
                camera.m_nInnerRadius = (int)entity.Keys.Number("innerradius", 0f);
                camera.m_nOuterRadius = (int)entity.Keys.Number("outerradius", 0f);
            }
            if (entity.HasFlag(512)) npc.CustomRagdollManag += ragdoll => UnityEngine.Object.Destroy(ragdoll, 8f);
            var root = npc.transform.root.gameObject;
            if (root.scene != geometry.Root.scene) SceneManager.MoveGameObjectToScene(root, geometry.Root.scene);
            geometry.Ambient.Track(root);
            return npc;
        }

        private static CombineSoldier.Variant CombineVariant(SourceBsp.Entity entity)
        {
            string model = SourceContent.Normalize(entity.Keys.Get("model"));
            string gear = entity.Keys.Get("additionalequipment").ToLowerInvariant();
            if (model.Contains("super_soldier") || model.Contains("elite")) return CombineSoldier.Variant.Elite;
            bool prison = model.Contains("prisonguard");
            if (prison) return gear.Contains("ar2") ? CombineSoldier.Variant.PrisonRifleman :
                gear.Contains("shotgun") ? CombineSoldier.Variant.PrisonShotgunner : CombineSoldier.Variant.PrisonGuard;
            return gear.Contains("ar2") ? CombineSoldier.Variant.Rifleman :
                gear.Contains("shotgun") ? CombineSoldier.Variant.Shotgunner : CombineSoldier.Variant.StandardSoldier;
        }

        private static Metropolice.WeaponType MetroWeapon(SourceBsp.Entity entity)
        {
            string gear = entity.Keys.Get("additionalequipment").ToLowerInvariant();
            if (gear.Contains("stunstick")) return Metropolice.WeaponType.Stunstick;
            if (gear.Contains("smg1") || gear.Contains("shotgun")) return Metropolice.WeaponType.Smg1;
            return Metropolice.WeaponType.Pistol;
        }

        private static Citizen.CitizenType CitizenType(SourceBsp.Entity entity)
        {
            string value = entity.Keys.Get("citizentype").ToLowerInvariant();
            if (value == "4" || value == "unique") return Citizen.CitizenType.Unique;
            if (value == "3" || value == "rebel") return Citizen.CitizenType.Rebel;
            if (value == "2" || value == "refugee") return Citizen.CitizenType.Refugee;
            if (value == "1" || value == "downtrodden") return Citizen.CitizenType.Downtrodden;
            return Citizen.TypeForMap(SourceMapSpeech.Map);
        }

        private static string CitizenTemplate(SourceBsp.Entity entity)
        {
            string type = CitizenType(entity).ToString();
            if (entity.HasFlag(131072)) return "CitizenMedic_P";
            return type is "Rebel" or "Unique" ? "CitizenRebel_P" : type == "Refugee" ? "CitizenRefugee_P" : "Citizen_P";
        }

        private static GPlayerCompanion.WeaponKind CitizenWeapon(SourceBsp.Entity entity)
        {
            string gear = entity.Keys.Get("additionalequipment").ToLowerInvariant();
            if (gear.Contains("smg1")) return GPlayerCompanion.WeaponKind.Smg1;
            if (gear.Contains("ar2")) return GPlayerCompanion.WeaponKind.Ar2;
            if (gear.Contains("rpg")) return GPlayerCompanion.WeaponKind.Rpg;
            if (gear.Contains("pistol")) return GPlayerCompanion.WeaponKind.Pistol;
            return GPlayerCompanion.WeaponKind.None;
        }

        protected override void OnRoomUnload()
        {
            if (sky) sky.Restore();
            navigation?.Dispose();
            navigation = null;
            geometry?.Dispose();
            geometry = null;
        }
    }

    internal sealed class SourcePlayerInput : MonoBehaviour
    {
        private readonly Collider[] hands = new Collider[16];
        private SourceEntityIO entities;
        private bool leftPressed, rightPressed;

        private static SourcePlayerInput current;
        private readonly MapLadder climb = new();

        internal void Initialize(SourceEntityIO io)
        {
            entities = io;
            current = this;
        }

        private void OnDisable()
        {
            climb.Release();
            if (current == this) current = null;
        }

        private void OnEnable()
        {
            if (entities) current = this;
        }

        internal static bool TryClimb(Transform view, Vector2 move, bool jump, bool grounded, out Vector3 velocity, out bool consumed)
        {
            velocity = default;
            consumed = false;
            var player = GTPlayer.Instance;
            if (!current || !view || !player || !player.bodyCollider || !player.playerRigidBody) return false;
            var ladder = current.climb;
            var was = ladder.attached;
            bool moving = ladder.Step(current.entities.Ladders, player.bodyCollider, player.playerRigidBody,
                view.forward, view.right, move, jump, grounded, out velocity, out consumed, true,
                new MapLadder.DismountLookup(current.entities.LadderDismounts, view.position));
            current.entities.LadderChanged(was, ladder.attached, player.gameObject);
            return moving;
        }

        internal static void LeaveLadder()
        {
            if (!current) return;
            var was = current.climb.attached;
            current.climb.Release();
            if (was && GTPlayer.Instance) current.entities.LadderChanged(was, null, GTPlayer.Instance.gameObject);
        }

        private void FixedUpdate() => entities.PollPlayer(GameBindings.PlayerTriggerCollider(gameObject));

        private void Update()
        {
            var player = GTPlayer.Instance;
            if (!player || player.inOverlay || Plugin.Instance.menuEnabled) return;
            if (!XRSettings.isDeviceActive || HEVSuit.Instance?.isPCOrConsoleMode == true)
            {
                var camera = Camera.main;
                if (camera && Keyboard.current?.eKey.wasPressedThisFrame == true)
                    entities.UseRay(camera.transform.position, camera.transform.forward, player.gameObject);
                return;
            }
            var input = ControllerInputPoller.instance;
            var rig = GorillaTagger.Instance?.offlineVRRig;
            if (input == null || !rig) return;
            UseHand(input.leftControllerPrimaryButton, rig.leftHandTransform, player.gameObject, ref leftPressed);
            UseHand(input.rightControllerPrimaryButton, rig.rightHandTransform, player.gameObject, ref rightPressed);
        }

        private void UseHand(bool pressed, Transform hand, GameObject player, ref bool previous)
        {
            if (pressed && !previous && hand)
            {
                int count = Physics.OverlapSphereNonAlloc(hand.position, .35f, hands,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < count; i++) entities.TryUse(hands[i], player);
            }
            previous = pressed;
        }
    }

}
