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
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using GPhys.Types.Maps;
using GPhys.Types.Maps.GoldSrc;
using GorillaLocomotion;
using UnityEngine;
using UnityEngine.AI;
using Object = UnityEngine.Object;

internal static class GoldSrcCampaignVideo
{
    internal static async Task Record(SteamGoldSrcMaps install, string output)
    {
        Directory.CreateDirectory(output);
        await RecordEffects(install, Path.Combine(output, "effects"));
        await RecordTram(install, Path.Combine(output, "tram"));
    }

    private static async Task RecordTram(SteamGoldSrcMaps install, string output)
    {
        using var video = new Frames(output);
        string source = install.Maps.First(path => Path.GetFileNameWithoutExtension(path) == "c0a0");
        var room = (GoldSrcRoom)MapManager.FindFixtureMap(source).CreateMap();
        var scene = await room.LoadFixture(null);
        float scale = Time.timeScale;
        int capture = Time.captureFramerate;
        Time.captureFramerate = 20;
        Time.timeScale = 6f;
        try
        {
            var sequence = new[] { "c0a0", "c0a0a", "c0a0b", "c0a0c", "c0a0d", "c0a0e" };
            AudioSource carriedMusic = null;
            for (int chapter = 0; chapter < sequence.Length; chapter++)
            {
                Ensure(room.RoomDisplayName == sequence[chapter], $"The tram reached {room.RoomDisplayName} out of order.");
                var start = GTPlayer.Instance.Spawn;
                var io = scene.GetRootGameObjects().Select(root => root.GetComponent<GoldSrcEntityIO>()).First(value => value);
                var rail = io.Find("train");
                Ensure(rail && rail.IsRailTransport, $"{room.RoomDisplayName} did not spawn its authored tram.");
                var bounds = rail.PlayerVolume.bounds;
                bounds.Expand(.3f);
                Ensure(bounds.Contains(start), $"{room.RoomDisplayName} placed its player outside the tram. Spawn {start}, bounds {bounds}.");
                if (chapter == 1)
                {
                    Ensure(io.IsGlobalOn("fixture_opening_flag") && carriedMusic && carriedMusic.isPlaying &&
                        carriedMusic.transform.IsChildOf(io.Audio.transform), "The incoming map lost its carried state or playing audio source.");
                    Debug.Log($"Campaign recording kept the same playing '{carriedMusic.clip.name}' audio source across c0a0 to c0a0a.");
                }
                var rider = new GameObject("Fixture tram passenger").AddComponent<CapsuleCollider>();
                rider.radius = .15f;
                rider.height = .65f;
                rider.transform.SetParent(io.transform, true);
                Vector3 seat = rail.transform.InverseTransformPoint(start);
                var railBody = rail.GetComponent<Rigidbody>();
                var initial = rail.transform.position;
                GameBindings.LastExit = null;
                bool last = chapter + 1 == sequence.Length;
                int frameLimit = last ? 48 : 610;
                int stepLimit = Mathf.CeilToInt(frameLimit * Time.timeScale / (Time.captureFramerate * Time.fixedDeltaTime));
                int previousFrame = -1;
                for (int step = 0; step < stepLimit && !GameBindings.LastExit; step++)
                {
                    rider.transform.position = railBody.position + railBody.rotation * seat;
                    rider.transform.rotation = Quaternion.LookRotation(railBody.rotation * Vector3.left);
                    Physics.SyncTransforms();
                    io.PollPlayerVolumes(rider);
                    if (Time.frameCount != previousFrame)
                    {
                        previousFrame = Time.frameCount;
                        video.Capture(rider.transform.position, rider.transform.rotation);
                    }
                    await Awaitable.FixedUpdateAsync();
                }
                if (last)
                {
                    await WalkIntoReception(io, rider, video);
                    var receptionExit = GameBindings.LastExit;
                    Ensure(receptionExit && receptionExit.Entity.Get("map") == "c1a0", "The station did not send the player into reception.");
                    var reception = room.NextRoom(receptionExit.Entity, rider.transform.position, rider.transform.rotation);
                    room.SaveTransition();
                    await room.UnloadFixture(scene);
                    room = reception;
                    scene = await room.LoadFixture(null);
                    for (int i = 0; i < 50; i++)
                    {
                        video.Capture(GTPlayer.Instance.Spawn, GTPlayer.Instance.Rotation);
                        await Awaitable.NextFrameAsync();
                    }
                    Debug.Log("Campaign recording entered c1a0 from the tram station on foot.");
                    break;
                }
                Ensure(Vector3.Distance(initial, rail.transform.position) > 4f,
                    $"{room.RoomDisplayName}'s opening tram stopped at {rail.transform.position}." +
                    (rail.RouteBlocker ? $" Blocked by {rail.RouteBlocker.name}." : ""));
                var exit = GameBindings.LastExit;
                string stoppedVehicles = exit ? "" : string.Join(", ", io.Actors.Where(actor => actor.IsRailTransport && actor != rail)
                    .Select(actor => $"{actor.Entity.Get("targetname")} at {actor.transform.position} on={actor.IsOn}" +
                        (actor.RouteBlocker ? $" ({actor.RouteBlocker.name} {actor.RouteBlocker.GetComponent<GoldSrcActor>()?.Entity.Get("targetname")} {actor.RouteBlocker.bounds})" : "")));
                Ensure(exit && exit.Entity.Get("map") == sequence[chapter + 1],
                    $"{room.RoomDisplayName} did not fire the exit to {sequence[chapter + 1]}. Train stopped at {rail.transform.position}." +
                    (rail.RouteBlocker ? $" Blocked by {rail.RouteBlocker.name}." : "") + " " + stoppedVehicles);
                if (chapter == 0)
                {
                    io.SetGlobal("fixture_opening_flag", 1);
                    Time.timeScale = 0f;
                    GPhys.Types.MusicPlayer.UseNamedTracks = false;
                    io.Audio.PlayTrack(11);
                    GPhys.Types.MusicPlayer.UseNamedTracks = true;
                    float deadline = Time.realtimeSinceStartup + 6f;
                    while (!carriedMusic && Time.realtimeSinceStartup < deadline)
                    {
                        carriedMusic = io.Audio.GetComponentsInChildren<AudioSource>().FirstOrDefault(source => source.isPlaying &&
                            source.clip && source.clip.name == "Valve Theme [Extended]");
                        await Awaitable.NextFrameAsync();
                    }
                    Ensure(carriedMusic, "The installed Half-Life music cue never started.");
                    Time.timeScale = 6f;
                }
                var next = room.NextRoom(exit.Entity, rider.transform.position, rider.transform.rotation);
                room.SaveTransition();
                Debug.Log($"Campaign recording rode {room.RoomDisplayName} to {next.RoomDisplayName}.");
                await room.UnloadFixture(scene);
                room = next;
                scene = await room.LoadFixture(null);
            }
        }
        finally
        {
            Time.captureFramerate = capture;
            Time.timeScale = scale;
            await room.UnloadFixture(scene);
        }
    }

    private static async Task WalkIntoReception(GoldSrcEntityIO io, CapsuleCollider rider, Frames video)
    {
        Ensure(io.Find("barney1")?.BoundNpc, "The guard who opens the tram did not persist into c0a0e.");
        var door = io.Find("traindoor");
        Ensure(door, "The station has no tram door.");
        var train = io.Find("train");
        Ensure(train && Mathf.Abs(Vector3.Dot(train.transform.right, door.transform.right)) > .99f,
            "The station tram door was rotated across the side of the tram.");
        var closed = door.transform.position;
        var stationMarker = io.Find("barnwalk1");
        Vector3 platform = stationMarker.transform.position + Vector3.up * .65f;
        Quaternion looking = Quaternion.LookRotation(platform - rider.transform.position);
        for (int i = 0; i < 160 && Vector3.Distance(door.transform.position, closed) < .2f; i++)
        {
            video.Capture(rider.transform.position, looking);
            await Awaitable.NextFrameAsync();
        }
        Ensure(Vector3.Distance(door.transform.position, closed) >= .2f, "The guard's map sequence did not move the tram door.");
        var doorTrack = io.Find("traindoor1").transform.position;
        float level = rider.transform.position.y;
        await Move(new Vector3(rider.transform.position.x, level, doorTrack.z));
        await Move(new Vector3(platform.x, level, doorTrack.z));
        await Move(platform);
        var unlock = io.Actors.First(actor => actor.Entity.ClassName == "trigger_once" && actor.Entity.Get("target") == "barnwalk3");
        var mainDoor = io.Find("doors");
        var resting = mainDoor.transform.position;
        await WalkToTrigger(unlock);
        for (int i = 0; i < 130 && Vector3.Distance(mainDoor.transform.position, resting) < .5f; i++)
        {
            video.Capture(rider.transform.position, rider.transform.rotation);
            await Awaitable.NextFrameAsync();
        }
        Ensure(Vector3.Distance(mainDoor.transform.position, resting) >= .5f, "The station's second guard sequence did not open the lobby door.");
        var portal = io.Actors.First(actor => actor.Entity.ClassName == "trigger_once" && actor.Entity.Get("target") == "changetoc1a0mm");
        await WalkToTrigger(portal, corridor: true);
        for (int i = 0; i < 40 && !GameBindings.LastExit; i++)
        {
            io.PollPlayerVolumes(rider);
            video.Capture(rider.transform.position, rider.transform.rotation);
            await Awaitable.NextFrameAsync();
        }

        async Task WalkToTrigger(GoldSrcActor trigger, bool corridor = false)
        {
            var destination = trigger.PlayerVolume.bounds.center;
            var nav = new NavMeshPath();
            if (NavMesh.SamplePosition(rider.transform.position, out var start, 2f, NavMesh.AllAreas) &&
                NavMesh.SamplePosition(destination, out var end, 3f, NavMesh.AllAreas) &&
                NavMesh.CalculatePath(start.position, end.position, NavMesh.AllAreas, nav) && nav.status == NavMeshPathStatus.PathComplete)
            {
                foreach (var corner in nav.corners) await Move(corner + Vector3.up * .65f);
                if (!trigger.Removed) await Move(destination);
            }
            else
            {
                Ensure(corridor, $"No connected floor route led to '{trigger.Entity.Get("target")}' from {rider.transform.position}.");
                destination.y = rider.transform.position.y;
                await Move(destination, checkFloor: true);
            }
            Ensure(trigger.Removed, $"Walking through '{trigger.Entity.Get("target")}' did not fire.");
        }

        async Task Move(Vector3 destination, bool checkFloor = false)
        {
            string blockedBy = null;
            for (int i = 0; i < 100 && !GameBindings.LastExit && Vector3.Distance(rider.transform.position, destination) > .05f; i++)
            {
                Vector3 delta = destination - rider.transform.position;
                Vector3 horizontal = Vector3.ProjectOnPlane(delta, Vector3.up);
                if (horizontal.sqrMagnitude > .001f) rider.transform.rotation = Quaternion.LookRotation(horizontal);
                var step = Vector3.ClampMagnitude(delta, 1.6f * Time.deltaTime);
                if (Physics.CapsuleCast(rider.transform.position - Vector3.up * .15f, rider.transform.position + Vector3.up * .15f,
                        .11f, step.normalized, out var hit, step.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    blockedBy = hit.collider.name;
                else if (checkFloor && !Physics.Raycast(rider.transform.position + step, Vector3.down, 1.1f,
                             Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    blockedBy = "a gap in the walkable floor";
                else
                    rider.transform.position += step;
                Physics.SyncTransforms();
                io.PollPlayerVolumes(rider);
                video.Capture(rider.transform.position, rider.transform.rotation);
                await Awaitable.NextFrameAsync();
            }
            Ensure(GameBindings.LastExit || Vector3.Distance(rider.transform.position, destination) <= .05f,
                $"The station walk was blocked by {blockedBy} between {rider.transform.position} and {destination}.");
        }
    }

    private static async Task RecordEffects(SteamGoldSrcMaps install, string output)
    {
        using var video = new Frames(output);
        string path = install.Maps.First(file => Path.GetFileNameWithoutExtension(file) == "c0a0c");
        var room = (GoldSrcRoom)MapManager.FindFixtureMap(path).CreateMap();
        var scene = await room.LoadFixture(null);
        try
        {
            var io = scene.GetRootGameObjects().Select(root => root.GetComponent<GoldSrcEntityIO>()).First(value => value);
            var bsp = GoldSrcBsp.Load(path, install.AssetDirectories(path));
            GoldSrcActor light = null;
            var point = Vector3.zero;
            var look = Quaternion.identity;
            var model = bsp.Models[0];
            foreach (var face in bsp.Surfaces.Skip(model.FirstFace).Take(model.FaceCount).OrderByDescending(f => f.Points.Length))
            {
                var candidate = io.Actors.FirstOrDefault(actor => GoldSrcLightmaps.IsLight(actor.Entity) &&
                    Enumerable.Range(0, 4).Any(n => ((face.Styles >> (8 * n)) & 255) == actor.Entity.Number("style")));
                if (!candidate || face.LightOffset < 0 || Mathf.Abs(face.Normal.y) > .55f) continue;
                var centre = face.Points.Aggregate(Vector3.zero, (sum, vertex) => sum + vertex) / face.Points.Length;
                point = centre + face.Normal * 2.5f;
                if (Physics.Linecast(centre + face.Normal * .06f, point, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    continue;
                light = candidate;
                look = Quaternion.LookRotation(-face.Normal);
                break;
            }
            Ensure(light, "No visible named-light face was available in the authored map.");

            var spark = new GameObject("Video spark emitter").AddComponent<GoldSrcActor>();
            spark.transform.SetParent(io.transform, false);
            spark.transform.position = point + look * new Vector3(-.65f, -.1f, 1.85f);
            spark.Configure(io, new MapEntity { ["classname"] = "env_spark", ["targetname"] = "video-sparks", ["spawnflags"] = "32", ["maxdelay"] = ".45" });

            int clock = Time.captureFramerate;
            Time.captureFramerate = 20;
            try
            {
                light.Receive(GoldSrcUse.Off, null, null);
                io.Lightmaps.Refresh(0);
                for (int i = 0; i < 26; i++)
                {
                    video.Capture(point, look);
                    await Awaitable.NextFrameAsync();
                }
                byte[] off = video.Pixels.ToArray();
                light.Receive(GoldSrcUse.On, null, null);
                io.Lightmaps.Refresh(0);
                video.Capture(point, look);
                int lit = video.Pixels.Zip(off, (a, b) => Math.Abs(a - b)).Count(value => value > 18);
                Ensure(lit > 500, "Changing the BSP light style did not change the rendered pixels.");
                io.Send("video-sparks", GoldSrcUse.On, null);
                var particles = spark.GetComponentInChildren<ParticleSystem>();
                bool sawParticles = false;
                for (int i = 0; i < 64; i++)
                {
                    video.Capture(point, look);
                    sawParticles |= particles && particles.particleCount > 0;
                    if (i == 38) light.Receive(GoldSrcUse.Off, null, null);
                    await Awaitable.NextFrameAsync();
                }
                Ensure(sawParticles, "The map I/O did not emit particles.");
                io.Send("video-sparks", GoldSrcUse.Off, null);
                Debug.Log($"Effects recording rendered a lightmap change across {lit} colour channels and live sparks.");
            }
            finally { Time.captureFramerate = clock; }
        }
        finally { await room.UnloadFixture(scene); }
    }

    private static void Ensure(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    internal sealed class Frames : IDisposable
    {
        private readonly string output;
        private readonly Camera camera;
        private readonly RenderTexture target;
        private readonly Texture2D texture;
        private int frame;
        internal byte[] Pixels { get; private set; }
        internal Camera CaptureCamera => camera;

        internal Frames(string directory, float farClip = 420f, bool skybox = false, int width = 640, int height = 360)
        {
            output = directory;
            Directory.CreateDirectory(directory);
            camera = new GameObject("Campaign test capture").AddComponent<Camera>();
            Object.DontDestroyOnLoad(camera.gameObject);
            camera.enabled = false;
            camera.cullingMask = 1;
            camera.nearClipPlane = .035f;
            camera.farClipPlane = farClip;
            camera.fieldOfView = 70f;
            camera.clearFlags = skybox ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            target = new RenderTexture(width, height, 24);
            camera.targetTexture = target;
            texture = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
        }

        internal void Capture(Vector3 position, Quaternion rotation)
        {
            camera.transform.SetPositionAndRotation(position, rotation);
            camera.Render();
            var previous = RenderTexture.active;
            RenderTexture.active = target;
            texture.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            Pixels = texture.GetRawTextureData();
            File.WriteAllBytes(Path.Combine(output, $"{frame++:D4}.jpg"), texture.EncodeToJPG(86));
            RenderTexture.active = previous;
        }

        public void Dispose()
        {
            Object.Destroy(camera.gameObject);
            Object.Destroy(target);
            Object.Destroy(texture);
        }
    }
}
