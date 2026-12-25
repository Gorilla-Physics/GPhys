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
using System.Text;
using GorillaLocomotion;
using GPhys;
using GPhys.Types;
using GPhys.Types.Choreo;
using GPhys.Types.Maps.GoldSrc;
using GPhys.Types.Maps.Source;
using GPhys.Types.Objects;
using GPhys.Types.Studio;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// plays d1_trainstation_01 from "new game" until the player is standing in the train, with the real g-man in it.
public static class SourceIntroFixture
{
    private const string Key = "SourceIntroFixture.Pending";
    private static string Output => Path.GetFullPath("SourceIntroOutput");

    private static void Require(bool valid, string failure)
    {
        if (!valid) throw new Exception(failure);
    }

    public static void Begin()
    {
        try
        {
            Directory.CreateDirectory(Output);
            Directory.CreateDirectory(StoryNpcFixture.OutputRoot);
            File.WriteAllText(Path.Combine(Output, "result.txt"), "FAIL\nnever finished");
            if (LayerMask.NameToLayer(GoldSrcEntityIO.PlayerTriggerLayer) < 0)
            {
                var tags = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
                var layers = tags.FindProperty("layers");
                Enumerable.Range(8, 21).Select(layers.GetArrayElementAtIndex).First(layer => layer.stringValue.Length == 0).stringValue =
                    GoldSrcEntityIO.PlayerTriggerLayer;
                tags.ApplyModifiedProperties();
                AssetDatabase.SaveAssets();
            }
            StoryNpcFixture.VerifyAssets();
            StoryNpcFixture.BuildFixtureBundle();
            SessionState.SetBool(Key, true);
            EditorApplication.EnterPlaymode();
        }
        catch (Exception failure)
        {
            Debug.LogException(failure);
            EditorApplication.Exit(1);
        }
    }

    [InitializeOnLoadMethod]
    private static void Listen() => EditorApplication.playModeStateChanged += state =>
    {
        if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Key, false)) return;
        SessionState.SetBool(Key, false);
        Verify();
    };

    private static async void Verify()
    {
        int exit = 1;
        var log = new StringBuilder();
        try
        {
            string verdict = await Play(log);
            File.WriteAllText(Path.Combine(Output, "result.txt"), "PASS\n" + verdict);
            Debug.Log(verdict);
            exit = 0;
        }
        catch (Exception failure)
        {
            Debug.LogException(failure);
            File.WriteAllText(Path.Combine(Output, "result.txt"), "FAIL\n" + failure);
        }
        File.WriteAllText(Path.Combine(Output, "timeline.txt"), log.ToString());
        EditorApplication.Exit(exit);
    }

    private static (Transform root, Camera eye, CapsuleCollider body) MakePlayer()
    {
        var root = new GameObject("Fixture player");
        var head = new GameObject("Head");
        head.transform.SetParent(root.transform, false);
        var headCollider = head.AddComponent<SphereCollider>();
        headCollider.radius = .1f;
        var body = root.AddComponent<CapsuleCollider>();
        body.height = .8f;
        body.radius = .15f;
        var rigidbody = root.AddComponent<Rigidbody>();
        rigidbody.isKinematic = true;
        var tagger = root.AddComponent<GorillaTagger>();
        tagger.bodyCollider = body;
        tagger.headCollider = headCollider;
        tagger.rigidbody = rigidbody;
        GorillaTagger.Instance = tagger;
        GTPlayer.Instance.transform = root.transform;
        GTPlayer.Instance.headCollider = headCollider;
        GTPlayer.Instance.bodyCollider = body;
        GTHealth.Instance = root.AddComponent<GTHealth>();
        HEVSuit.Instance = root.AddComponent<HEVSuit>();
        root.AddComponent<AudioListener>();
        ControllerInputPoller.instance = new ControllerInputPoller();
        var eye = head.AddComponent<Camera>();
        eye.tag = "MainCamera";
        eye.fieldOfView = 95f;
        eye.nearClipPlane = .02f;
        eye.farClipPlane = 1500f;
        eye.allowHDR = true;
        head.AddComponent<UniversalAdditionalCameraData>();
        return (root.transform, eye, body);
    }

    private static void Save(RenderTexture film, string name)
    {
        var small = RenderTexture.GetTemporary(film.width, film.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        Graphics.Blit(film, small);
        var before = RenderTexture.active;
        RenderTexture.active = small;
        var picture = new Texture2D(film.width, film.height, TextureFormat.RGB24, false);
        picture.ReadPixels(new Rect(0, 0, film.width, film.height), 0, 0);
        RenderTexture.active = before;
        RenderTexture.ReleaseTemporary(small);
        File.WriteAllBytes(Path.Combine(Output, name + ".jpg"), picture.EncodeToJPG(85));
        UnityEngine.Object.DestroyImmediate(picture);
    }

    private static async Awaitable<string> Play(StringBuilder log)
    {
        var bundle = AssetBundle.LoadFromFile(Path.Combine(StoryNpcFixture.OutputRoot, "gphys"));
        Require(bundle, "The packed gphys bundle did not load.");
        Plugin.Instance.NPCBundle = bundle;
        StudioAssets.Install(bundle);
        ChoreoAssets.Install(bundle);
        var map = SteamSourceMaps.Discover().First(entry => entry.Game.Equals("Half-Life 2", StringComparison.OrdinalIgnoreCase) &&
            Path.GetFileName(entry.Path) == "d1_trainstation_01.bsp");
        var bsp = map.Read();
        using var geometry = new SourceGeometry(bsp, map.Mounts, AssetDatabase.LoadAssetAtPath<Shader>(GoldSrcGeometry.GraphPath),
            AssetDatabase.LoadAssetAtPath<Shader>(SourceHdr.SurfaceAssetPath), AssetDatabase.LoadAssetAtPath<Shader>(SourceHdr.SkyAssetPath));
        var (root, eye, body) = MakePlayer();
        var io = geometry.Root.AddComponent<SourceEntityIO>();
        GMan gman = null;
        io.CreateNpc = entity =>
        {
            if (!SourceEntityIO.IsStoryActor(entity)) return null;
            var obj = new GameObject("GMan_P(Clone)");
            obj.transform.SetPositionAndRotation(entity.Position, Quaternion.Euler(0, entity.Keys.Rotation.eulerAngles.y, 0));
            gman = obj.AddComponent<GMan>();
            gman.VanishWhenUnseen = false;
            gman.StandAt = entity.Position;
            return gman;
        };
        io.Bind(bsp, geometry);
        RenderSettings.skybox = geometry.Skybox;
        var settings = NavMesh.GetSettingsByID(0);
        settings.agentRadius = .19f;
        settings.agentHeight = 1.14f;
        settings.agentClimb = .266f;
        settings.overrideVoxelSize = true;
        settings.voxelSize = .076f;
        Physics.SyncTransforms();
        using var nav = await PathFinder.BakeRuntimeMapAsync(geometry.Root.transform, settings, Array.Empty<BoxCollider>(), SourceCollision.Navigation);
        SourceNavigation.Install(nav, bsp, geometry.Root.transform);
        var (start, facing) = SourcePlayerSpawn.Find(bsp, geometry.Root.transform);
        root.SetPositionAndRotation(start, facing);
        var master = bsp.Entities.First(entity => entity.Kind == "info_player_start" && entity.HasFlag(1));
        Require(Vector3.Distance(start, master.Position) < 4f, "A new game did not start in the g-man's room.");
        geometry.Root.AddComponent<SourceHdr>().Activate(AssetDatabase.LoadAssetAtPath<Shader>(SourceHdr.AssetPath), io.ToneMap);

        var film = new RenderTexture(960, 960, 24, RenderTextureFormat.ARGBHalf);
        eye.targetTexture = film;
        SourceCameraRig.Mounts = SourceCameraRig.Dismounts = 0;
        GameBindings.LastTeleport = default;
        Time.captureFramerate = 20;
        io.StartMap();
        await Awaitable.NextFrameAsync();
        Require(gman, "The map's cycler_actor did not become the real g-man.");
        Require(io.Find("gman").Object.GetComponentsInChildren<Renderer>().All(part => !part.enabled), "The frozen g-man model is still standing inside the real one.");

        float begin = Time.time, face = 0f, lowest = 180f, aim = 0f, spoken = 0f;
        var modes = new List<int>();
        var shots = new List<string>();
        var gestures = new HashSet<string>();
        var spoke = new HashSet<string>();
        float freed = -1f, closed = -1f, teleported = -1f, next = 0f;
        SourceEntityIO.Intro intro = null;
        Vector3 mark = io.Find("gman").Entity.Position;
        float strayed = 0f;
        int watched = 0;
        float trainMoved = 0f, trainFastest = 0f, trainAt = -1f;
        Vector3? trainLast = null, trainFirst = null;
        // the scene's face only exists between the scene and the render, his resting face wipes it every update.
        void Face(ScriptableRenderContext context, List<Camera> cameras)
        {
            if (gman) foreach (float weight in gman.Body.Lip.SceneWeights) face = Mathf.Max(face, Mathf.Abs(weight));
        }
        RenderPipelineManager.beginContextRendering += Face;
        while (Time.time - begin < 80f)
        {
            float at = Time.time - begin;
            if (io.ViewControlActive)
            {
                var seat = SourceCameraRig.LastSeat;
                root.SetPositionAndRotation(seat.position, seat.rotation);
            }
            else if (GameBindings.LastTeleport.position != default)
            {
                if (teleported < 0f) teleported = at;
                var train = io.Find("intro_train_2");
                root.SetPositionAndRotation(GameBindings.LastTeleport.position + Vector3.up * .6f, GameBindings.LastTeleport.rotation);
                if (train != null) root.position += train.Object.transform.position - trainStart(train);
            }
            io.PollPlayer(body);
            await Awaitable.NextFrameAsync();
            if (io.Find("intro_train_2") is { Object: not null } ride)
            {
                var spot = ride.Object.transform.position;
                trainFirst ??= spot;
                float went = Vector3.Distance(spot, trainFirst.Value);
                // it gets put on its first corner at spawn, driving off only counts once he's on board.
                if (teleported >= 0f && trainLast.HasValue)
                {
                    trainFastest = Mathf.Max(trainFastest, Vector3.Distance(spot, trainLast.Value) / Mathf.Max(.0001f, Time.deltaTime));
                    trainMoved += Vector3.Distance(spot, trainLast.Value);
                    if (trainAt < 0f && trainMoved > .1f) trainAt = at;
                }
                else if (teleported < 0f && io.ViewControlActive) Require(went < .5f, $"The train left {went:0.0} m without the player at {at:0.0}.");
                trainLast = spot;
            }
            intro ??= io.ActiveIntro;
            if (io.ActiveIntro != null)
            {
                if (modes.Count == 0 || modes[^1] != intro.Mode) { modes.Add(intro.Mode); log.AppendLine($"{at:0.00} mode {intro.Mode}"); }
            }
            else if (intro != null && closed < 0f) closed = at;
            string shot = io.ViewControlActive ? io.Actors.First(actor => actor.Entity.Kind == "point_viewcontrol" && actor.Enabled &&
                Vector3.Distance(actor.Object.transform.position, io.ViewControlPose.position) < .0001f).Entity.Keys.Get("targetname") : "player";
            if (shots.Count == 0 || shots[^1] != shot)
            {
                shots.Add(shot);
                log.AppendLine($"{at:0.00} view {shot}, fov {io.PlayerFov:0.0}");
                if (shot == "player" && shots.Count > 2 && freed < 0f) freed = at;
            }
            lowest = Mathf.Min(lowest, io.PlayerFov);
            if (closed > 0f && at > closed + 8f) break;
            if (gman)
            {
                // the map deletes him once the train moves, so this has to be watched while he is there.
                watched++;
                strayed = Mathf.Max(strayed, Vector3.Distance(gman.transform.position, mark));
                foreach (var voice in gman.GetComponentsInChildren<AudioSource>())
                    if (voice.clip && voice.isPlaying && spoke.Add(voice.clip.name)) { spoken += voice.clip.length; log.AppendLine($"{at:0.00} says {voice.clip.name}, {voice.clip.length:0.0}s"); }
                string wanted = shot switch { "viewcontrol_left_eye" => "cameraeye", "viewcontrol_mouth" => "mouth_left", "viewcontrol_left_cheek" => "cheekbone_left", _ => null };
                if (wanted != null && gman.Body.Rig.Attachment(wanted, out var spot, out _))
                {
                    float off = Vector3.Angle(io.ViewControlPose.forward, spot - io.ViewControlPose.position);
                    if (off > aim) { aim = off; log.AppendLine($"{at:0.00} {shot} is {off:0.0} off {wanted}"); }
                }
            }
            if (at < next) continue;
            next += 1.5f;
            string name = $"{at:000.0}";
            Save(film, name);
            log.AppendLine($"{at:0.00} picture, view {shot}, fov {io.PlayerFov:0.0}, shot fov {intro?.ShotFov:0.0}, mode {intro?.Mode}->{intro?.NextMode} {intro?.Along:0.00}, fade {intro?.Fade}, exposure {io.ToneMap.Exposure:0.00}{Height()}");
        }

        RenderPipelineManager.beginContextRendering -= Face;
        string story = $"modes {string.Join(">", modes)}, views {string.Join(">", shots)}, tightest zoom {lowest:0.0}, face {face:0.00}, aim {aim:0.0}, " +
            $"spoke {spoken:0.0}s in {spoke.Count}, handed over at {freed:0.0}, teleported {teleported:0.0}, intro closed {closed:0.0}, train drove {trainMoved:0.0} m from {trainAt:0.0} at up to {trainFastest:0.0} m/s";
        Debug.Log("Intro: " + story);
        Require(intro != null, "script_intro never started. " + story);
        Require(string.Join(">", modes) == "0>1>0>6>3>6>3>6>5>1>6", "The blends came in the wrong order. " + story);
        Require(string.Join(">", shots) == "viewcontrol_black>viewcontrol_left_eye>viewcontrol_left_cheek>viewcontrol_mouth>viewcontrol_left_cheek>viewcontrol_final>player",
            "The cameras came in the wrong order. " + story);
        Require(lowest < 1.5f, "The opening shot never zoomed in. " + story);
        Require(face > .3f, "The g-man's face never moved. " + story);
        Require(watched > 1000 && strayed < .001f, $"The g-man wandered {strayed:0.000} m off his mark in {watched} frames. " + story);
        Require(aim < 12f, "A camera missed the g-man's face. " + story);
        Require(spoke.Count >= 4, "The g-man lost some of his lines. " + story);
        Require(freed > 0f && teleported > freed && teleported - freed < 1f, "The player never made it from the camera to the train. " + story);
        Require(trainMoved > 10f && trainFastest is > 2f and < 12f, "The train never took the player anywhere. " + story);
        Require(closed > teleported && closed - teleported < 6f, "script_intro never let go. " + story);
        return "Source intro verified: " + story;

        // where his eyes are over the spot the map put him on, in hammer units. gman_high's sit at 68.
        string Height()
        {
            if (!gman || !gman.Body.Rig.Attachment("eyes", out var eyes, out _)) return "";
            Vector3 stand = io.Find("gman").Entity.Position;
            var off = gman.transform.position - stand; off.y = 0f;
            return $", off his mark {off.magnitude / SourceBsp.Units:0.0} eyes {(eyes.y - stand.y) / SourceBsp.Units:0.0} feet {(gman.transform.position.y - stand.y) / SourceBsp.Units:0.0} camera {(io.ViewControlPose.position.y - stand.y) / SourceBsp.Units:0.0}";
        }

        Vector3 trainStart(SourceEntityIO.Actor train) => departure ??= train.Object.transform.position;
    }


    private static Vector3? departure;
}
